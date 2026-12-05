using System;
using System.Collections.Generic;


namespace MergeTown.Core.DI
{
    public sealed class GameContext
    {
        private readonly Dictionary<Type,object> _services=new Dictionary<Type,object>(16);

        public int Count=>_services.Count;

        public void Register<T>(T service)where T : class
        {
            if(service==null)throw new ArgumentNullException(nameof(service));

            Type type=typeof(T);
            if(_services.ContainsKey(type))
            {
                throw new InvalidOperationException($"服务器重复注册：{type.Name}");
            }
            _services.Add(type,service);
        }

        public T Get<T>()where T : class
        {
            if(_services.TryGetValue(typeof(T),out object raw)&&raw is T service)
            {
                return service;
            }

            throw new InvalidOperationException($"未注册的服务：{typeof(T).Name}");
        }

        public bool TryGet<T>(out T service)where T : class
        {
            if(_services.TryGetValue(typeof(T),out object raw)&&raw is T typed)
            {
                service=typed;
                return true;
            }
            service=null;
            return false;
        }

        public bool Contains<T>()where T:class=>_services.ContainsKey(typeof(T));

        public void Clear()=>_services.Clear();
    }
}

