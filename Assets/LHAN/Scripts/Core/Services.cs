using System;
using System.Collections.Generic;

namespace LHAN.Core
{
    public sealed class Services
    {
        private static Services instance;
        private readonly Dictionary<Type, object> services = new Dictionary<Type, object>();

        public static Services Instance
        {
            get
            {
                if (instance == null) instance = new Services();
                return instance;
            }
        }

        public void Register<T>(T service)
        {
            services[typeof(T)] = service;
        }

        public T Get<T>()
        {
            if (services.TryGetValue(typeof(T), out var service))
                return (T)service;
            return default;
        }

        public bool Has<T>()
        {
            return services.ContainsKey(typeof(T));
        }

        public void Clear()
        {
            services.Clear();
        }
    }
}
