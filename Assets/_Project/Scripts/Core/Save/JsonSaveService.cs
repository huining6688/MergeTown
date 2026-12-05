using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Codice.Client.Common.FsNodeReaders;
using GluonGui.WorkspaceWindow.Views.WorkspaceExplorer.Explorer;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PlasticGui.Configuration;
using UnityEngine.UIElements;

namespace MergeTown.Core.Save
{
    public sealed class JsonSaveService:ISaveService
    {
        private readonly string _path;
        private readonly int _currentVersion;
        private readonly List<ISaveMigration> _migrations;

        public JsonSaveService(string path,int currentVersion=1,IEnumerable<ISaveMigration> migrations=null)
        {
            if(string.IsNullOrEmpty(path))
                throw new ArgumentNullException(nameof(path));
            
            if(currentVersion<=0)
                throw new ArgumentOutOfRangeException(nameof(currentVersion));
            
            _path=path;
            _currentVersion=currentVersion;
            _migrations=(migrations??Array.Empty<ISaveMigration>())
                .OrderBy(m=>m.FromVersion).ToList();
        }

        public event Action<ISaveData> Saved;
        //版本文件更新好后，要执行方法的委托

        public T Load<T>() where T:class,ISaveData,new()
        {
            if(!File.Exists(_path))return new T();

            string json=File.ReadAllText(_path);
            JObject root=Parse(json);

            int version=ReadVersion(root);
            if(version>_currentVersion)
            {
                throw new NotSupportedException($"存档版本 v{version} 高于当前客户端支持的版本");
            }

            VerifyChecksum(root);

            while(version<_currentVersion)
            {
                ISaveMigration migration=_migrations.FirstOrDefault(m=>m.FromVersion==version);

                if(migration==null)
                {
                    throw new InvalidOperationException($"缺少v{version}的存档迁移。");
                }

                json=migration.Migrate(json);
                root=Parse(json);

                int newVersion=ReadVersion(root);
                if(newVersion<=version||newVersion!=migration.ToVersion)
                {
                    throw new InvalidOperationException(
                        $"v{version}的迁移结果非法。期望v{migration.ToVersion}，实际v{newVersion}。"
                    );
                }
                version=newVersion;
            }

            if(version>_currentVersion)
            {
                throw new NotSupportedException(
                    $"迁移后的版本v{version}超过当前支持的v{_currentVersion}."
                );
            }

            try
            {
                var data=JsonConvert.DeserializeObject<T>(json);
                //把json转换为需要类型的序列

                if(data==null)
                {
                    throw new InvalidDataException("存档反序列化结果为空");
                }
                return data;
            }
            catch(JsonException ex)
            {
                throw new InvalidDataException("存档反序列化失败。",ex);
            }
        }

        public void Save(ISaveData data)
        {
            if(data==null)throw new ArgumentNullException(nameof(data));

            if(data.Version!=_currentVersion)
            {
                throw new InvalidOperationException($"只能保存当前版本v{_currentVersion}的存档，实际的版本v{data.Version}");
            }

            string json=JsonConvert.SerializeObject(data,Formatting.Indented);

            JObject root=Parse(json);

            root.Remove("Checksum");
            root["Checksum"]=Crc32.ComputeHex(root.ToString(Formatting.None));

            string directory=Path.GetDirectoryName(_path);
            if(!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tmp=_path+".tmp";
            File.WriteAllText(tmp,root.ToString(Formatting.Indented));

            if(File.Exists(_path))File.Replace(tmp,_path,null);
            else File.Move(tmp,_path);

            Saved?.Invoke(data);
        }

        public void Delete()
        {
            if(File.Exists(_path))File.Delete(_path);

            string tmp=_path+".tmp";
            if(File.Exists(tmp))File.Delete(tmp);
        }

        private static JObject Parse(string json)
        {
            try
            {
                return JObject.Parse(json);
            }
            catch(JsonException ex)
            {
                throw new InvalidDataException("存档json损坏",ex);
            }
        }

        private static int ReadVersion(JObject root)
        {
            JToken token=root["Version"];
            if(token==null||token.Type!=JTokenType.Integer)
            {
                throw new InvalidDataException("存档缺少Version字段或字段类型不合法");
            }

            return token.Value<int>();
        }

        public static void VerifyChecksum(JObject root)
        {
            JToken token=root["Checksum"];
            if(token==null||token.Type!=JTokenType.String)
            {
                return;
            }

            string excepted=token.Value<string>();
            var clone=(JObject)root.DeepClone();
            clone.Remove("Checksum");
            string actual=Crc32.ComputeHex(clone.ToString(Formatting.None));

            if(!string.Equals(excepted,actual,StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("存档校验失败，文件可能已被修改或损坏");
            }
        }
    }
}

