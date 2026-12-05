using System;
using System.IO;
using MergeTown.Core.Save;
using MergeTown.Data.Save;
using NUnit.Framework;

namespace MergeTown.Tests.Core
{
    public sealed class SaveServiceTests
    {
        private string _dir;
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MergeTownSaveTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _path = Path.Combine(_dir, "save.json");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private JsonSaveService CreateService(int currentVersion = 1,
                                              params ISaveMigration[] migrations)
        {
            return new JsonSaveService(_path, currentVersion, migrations);
        }

        // 1. 保存后重新 Load，字段一致
        [Test]
        public void Save_Then_Load_RoundTrips_Fields()
        {
            var service = CreateService();
            var data = new PlayerSave
            {
                Version = 1,
                PlayerName = "Alice",
                Gold = 42,
                Stamina = 7,
            };

            service.Save(data);
            var loaded = service.Load<PlayerSave>();

            Assert.AreEqual("Alice", loaded.PlayerName);
            Assert.AreEqual(42, loaded.Gold);
            Assert.AreEqual(7, loaded.Stamina);
            Assert.AreEqual(1, loaded.Version);
        }

        // 2. 文件不存在 → 返回默认实例，不抛异常
        [Test]
        public void Load_Missing_File_Returns_Default()
        {
            var service = CreateService();

            var loaded = service.Load<PlayerSave>();

            Assert.IsNotNull(loaded);
            Assert.AreEqual(1, loaded.Version);
            Assert.AreEqual("Player", loaded.PlayerName);
            Assert.AreEqual(0, loaded.Gold);
        }

        // 3. v1 JSON + 假 migration → Load 出 v2 数据
        [Test]
        public void Load_V1_JSON_Migrates_To_V2()
        {
            File.WriteAllText(_path, "{\"Version\":1,\"PlayerName\":\"Old\"}");

            var service = CreateService(2, new V1ToV2Migration());
            var loaded = service.Load<PlayerSave>();

            Assert.AreEqual(2, loaded.Version);
            Assert.AreEqual("Old", loaded.PlayerName);
            Assert.AreEqual(100, loaded.Gold, "migration 新增的 Gold 应该有值");
        }

        // 4. 缺 migration → 抛带版本号的异常
        [Test]
        public void Load_Missing_Migration_Throws()
        {
            File.WriteAllText(_path, "{\"Version\":1,\"PlayerName\":\"Old\"}");

            var service = CreateService(2);
            var ex = Assert.Throws<InvalidOperationException>(() => service.Load<PlayerSave>());

            StringAssert.Contains("v1", ex.Message);
        }

        // 5. JSON 损坏 → 抛异常，不会产生半截文件
        [Test]
        public void Load_Corrupted_Json_Throws()
        {
            File.WriteAllText(_path, "{ this is not json");

            var service = CreateService();
            Assert.Throws<InvalidDataException>(() => service.Load<PlayerSave>());
            Assert.IsFalse(File.Exists(_path + ".tmp"));
        }

        // 6. 手改 JSON → 校验失败
        [Test]
        public void Load_Checksum_Mismatch_Throws()
        {
            var service = CreateService();
            service.Save(new PlayerSave { Version = 1, PlayerName = "Alice" });

            string text = File.ReadAllText(_path);
            File.WriteAllText(_path, text.Replace("Alice", "Bob"));

            Assert.Throws<InvalidDataException>(() => service.Load<PlayerSave>());
        }

        // 7. Save 写入 Version/Checksum，且不残留 .tmp
        [Test]
        public void Save_Writes_Version_And_Checksum_Without_Tmp()
        {
            var service = CreateService();
            service.Save(new PlayerSave { Version = 1, PlayerName = "Alice" });

            string text = File.ReadAllText(_path);
            StringAssert.Contains("\"Version\"", text);
            StringAssert.Contains("\"Checksum\"", text);
            Assert.IsFalse(File.Exists(_path + ".tmp"));
        }

        // 8. 连续 Save 覆盖写入，无 .tmp 残留
        [Test]
        public void Save_Twice_Overwrites_Without_Tmp()
        {
            var service = CreateService();

            service.Save(new PlayerSave { Version = 1, PlayerName = "A" });
            service.Save(new PlayerSave { Version = 1, PlayerName = "B" });

            Assert.AreEqual("B", service.Load<PlayerSave>().PlayerName);
            Assert.IsFalse(File.Exists(_path + ".tmp"));
        }

        // 9. Delete 删除存档，之后 Load 返回默认
        [Test]
        public void Delete_Removes_File()
        {
            var service = CreateService();
            service.Save(new PlayerSave { Version = 1, PlayerName = "Alice" });

            service.Delete();

            Assert.IsFalse(File.Exists(_path));
            Assert.AreEqual("Player", service.Load<PlayerSave>().PlayerName);
        }

        // 10. Save 成功触发 Saved
        [Test]
        public void Save_Raises_Saved_Event()
        {
            var service = CreateService();
            ISaveData captured = null;
            service.Saved += data => captured = data;

            var data = new PlayerSave { Version = 1, PlayerName = "Alice" };
            service.Save(data);

            Assert.AreSame(data, captured);
        }

        // 11. 存档版本高于当前客户端 → 拒绝
        [Test]
        public void Load_Newer_Version_Throws()
        {
            File.WriteAllText(_path, "{\"Version\":99,\"PlayerName\":\"Future\"}");

            var service = CreateService(1);
            Assert.Throws<NotSupportedException>(() => service.Load<PlayerSave>());
        }

        // 12. 保存非当前版本 → 拒绝
        [Test]
        public void Save_Rejects_Wrong_Version()
        {
            var service = CreateService(1);
            Assert.Throws<InvalidOperationException>(
                () => service.Save(new PlayerSave { Version = 2 }));
        }

        /// <summary>测试专用：固定输出 v2，只验证迁移链被调用。</summary>
        private sealed class V1ToV2Migration : ISaveMigration
        {
            public int FromVersion => 1;
            public int ToVersion => 2;

            public string Migrate(string json)
            {
                return "{\"Version\":2,\"PlayerName\":\"Old\",\"Gold\":100}";
            }
        }
    }
}
