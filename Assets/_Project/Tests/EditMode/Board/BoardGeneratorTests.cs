using System.Collections.Generic;
using MergeTown.Config;
using MergeTown.Data.Events;
using MergeTown.Data.Models;
using MergeTown.Gameplay.Board;
using NUnit.Framework;

namespace MergeTown.Tests.Board
{
    public sealed class BoardGeneratorTests
    {
        private sealed class FakeClock : IClock
        {
            public double Now { get; set; }
        }

        private BoardModel _model;
        private Dictionary<int, ItemConfig> _items;
        private Dictionary<int, GeneratorConfig> _generators;
        private FakeClock _clock;
        private BoardService _service;

        [SetUp]
        public void SetUp()
        {
            _model = new BoardModel(7, 9);
            _items = new Dictionary<int, ItemConfig>
            {
                { 1, Item(1, 1, 2) },
                { 2, Item(2, 2, 0) },
            };
            _generators = new Dictionary<int, GeneratorConfig>
            {
                {
                    100,
                    new GeneratorConfig
                    {
                        Id = 100,
                        DropItemIds = new[] { 1, 2 },
                        DropWeights = new[] { 1, 1 },
                        CooldownSec = 5,
                        MaxCharges = 2,
                    }
                },
            };
            _clock = new FakeClock();
            _service = new BoardService(
                _model,
                id => _items.TryGetValue(id, out var item) ? item : null,
                id => _generators.TryGetValue(id, out var gen) ? gen : null,
                _clock,
                new BufferedRandom(42));

            _model.SetCell(3, 3, new CellModel(100, 0, CellState.Generator));
        }

        private static ItemConfig Item(int id, int level, int nextId)
        {
            return new ItemConfig { Id = id, Level = level, NextId = nextId, NextCount = 1 };
        }

        // 1. 生成器在相邻空格生成物品，并启动冷却
        [Test]
        public void Spawn_When_Ready_Creates_Item_And_Starts_Cooldown()
        {
            bool success = _service.TrySpawnFromGenerator(3, 3);

            Assert.IsTrue(success);
            Assert.AreEqual(5.0, _service.GetCell(3, 3).GeneratorReadyAt);

            int spawnedCount = 0;
            for (int y = 0; y < _model.Height; y++)
            {
                for (int x = 0; x < _model.Width; x++)
                {
                    if (x == 3 && y == 3) continue;
                    if (!_service.GetCell(x, y).IsEmpty) spawnedCount++;
                }
            }
            Assert.AreEqual(1, spawnedCount);
        }

        // 2. 充能耗尽后，冷却未到不能生成；冷却到点恢复
        [Test]
        public void Spawn_Respects_Charges_And_Cooldown()
        {
            Assert.IsTrue(_service.TrySpawnFromGenerator(3, 3));   // charges 1
            Assert.IsTrue(_service.TrySpawnFromGenerator(3, 3));   // charges 0
            Assert.IsFalse(_service.TrySpawnFromGenerator(3, 3));  // no charges, now 0

            _clock.Now = 5;
            Assert.IsTrue(_service.TrySpawnFromGenerator(3, 3));   // recovered 1
        }

        // 3. 没有空位 → false
        [Test]
        public void Spawn_Fails_When_No_Empty_Neighbor()
        {
            _model.SetCell(4, 3, new CellModel(1, 1, CellState.Occupied));
            _model.SetCell(3, 4, new CellModel(1, 1, CellState.Occupied));
            _model.SetCell(2, 3, new CellModel(1, 1, CellState.Occupied));
            _model.SetCell(3, 2, new CellModel(1, 1, CellState.Occupied));

            Assert.IsFalse(_service.TrySpawnFromGenerator(3, 3));
        }

        // 4. 格子不是生成器 → false
        [Test]
        public void Spawn_Fails_When_Cell_Is_Not_Generator()
        {
            _model.SetCell(0, 0, new CellModel(1, 1, CellState.Occupied));

            Assert.IsFalse(_service.TrySpawnFromGenerator(0, 0));
        }

        // 5. 生成器配置缺失 → false
        [Test]
        public void Spawn_Fails_When_Generator_Config_Missing()
        {
            _generators.Clear();

            Assert.IsFalse(_service.TrySpawnFromGenerator(3, 3));
        }

        // 6. 掉落物品配置缺失 → false，且不扣充能
        [Test]
        public void Spawn_Fails_When_Item_Config_Missing()
        {
            _items.Clear();

            var before = _service.GetSnapshot();
            Assert.IsFalse(_service.TrySpawnFromGenerator(3, 3));
            Assert.IsTrue(before.Equals(_service.GetSnapshot()));
        }

        // 7. 生成事件带生成器格 + 目标格两个变化
        [Test]
        public void Spawn_Raises_Event_With_Two_Changes()
        {
            var changes = new List<CellChange>();
            _service.Changed += evt => changes.AddRange(evt.ChangedCells);

            _service.TrySpawnFromGenerator(3, 3);

            Assert.AreEqual(2, changes.Count);
            Assert.AreEqual(3, changes[0].X);
            Assert.AreEqual(3, changes[0].Y);
            Assert.IsTrue(changes[0].Cell.State == CellState.Generator);
        }

        // 8. 同种子两次生成结果一致
        [Test]
        public void Same_Seed_Produces_Same_Board()
        {
            var modelA = new BoardModel(7, 9);
            var modelB = new BoardModel(7, 9);
            modelA.SetCell(3, 3, new CellModel(100, 0, CellState.Generator));
            modelB.SetCell(3, 3, new CellModel(100, 0, CellState.Generator));

            var a = new BoardService(modelA, id => _items[id], id => _generators[id],
                new FakeClock(), new BufferedRandom(42));
            var b = new BoardService(modelB, id => _items[id], id => _generators[id],
                new FakeClock(), new BufferedRandom(42));

            a.TrySpawnFromGenerator(3, 3);
            b.TrySpawnFromGenerator(3, 3);

            Assert.IsTrue(a.GetSnapshot().Equals(b.GetSnapshot()));
        }
    }
}
