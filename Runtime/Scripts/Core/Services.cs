using System;
using System.Collections.Generic;
using UnityEngine;

namespace AugustoLib
{
    /// <summary>
    /// Minimal service locator. Register implementations at boot (usually by interface) and resolve them
    /// anywhere. Cleared automatically when entering play mode.
    /// </summary>
    public static class Services
    {
        static readonly Dictionary<Type, object> _services = new();
        static readonly Dictionary<Type, Func<object>> _factories = new();

        public static event Action<Type> Registered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState() => Clear();

        public static void Register<T>(T instance) where T : class
        {
            if (instance == null) throw new ArgumentNullException(nameof(instance));
            _services[typeof(T)] = instance;
            Registered?.Invoke(typeof(T));
        }

        /// <summary>Registers a factory invoked on first resolve. The created instance is cached.</summary>
        public static void RegisterLazy<T>(Func<T> factory) where T : class
        {
            if (factory == null) throw new ArgumentNullException(nameof(factory));
            _services.Remove(typeof(T));
            _factories[typeof(T)] = factory;
        }

        public static void Unregister<T>() where T : class
        {
            _services.Remove(typeof(T));
            _factories.Remove(typeof(T));
        }

        /// <summary>Unregisters only if <paramref name="instance"/> is the one registered.</summary>
        public static void Unregister<T>(T instance) where T : class
        {
            if (_services.TryGetValue(typeof(T), out var current) && ReferenceEquals(current, instance))
                _services.Remove(typeof(T));
        }

        public static bool IsRegistered<T>() where T : class =>
            _services.ContainsKey(typeof(T)) || _factories.ContainsKey(typeof(T));

        public static T Get<T>() where T : class
        {
            if (TryGet<T>(out var service))
                return service;

            throw new InvalidOperationException($"Service {typeof(T).Name} is not registered.");
        }

        public static bool TryGet<T>(out T service) where T : class
        {
            if (_services.TryGetValue(typeof(T), out var obj))
            {
                service = (T)obj;
                return true;
            }

            if (_factories.TryGetValue(typeof(T), out var factory))
            {
                service = (T)factory();
                _factories.Remove(typeof(T));
                if (service != null)
                    _services[typeof(T)] = service;
                return service != null;
            }

            service = null;
            return false;
        }

        public static void Clear()
        {
            _services.Clear();
            _factories.Clear();
        }
    }
}
