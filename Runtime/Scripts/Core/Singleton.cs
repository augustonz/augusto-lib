using System.Collections;
using UnityEngine;

namespace AugustoLib
{
    /// <summary>
    /// Non-generic base shared by every singleton so the "application is quitting" flag is global.
    /// </summary>
    public abstract class BaseSingleton : MonoBehaviour
    {
        protected static bool _quitting;

        public static bool IsQuitting => _quitting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            // Required when "Enter Play Mode Options" disables domain reload.
            _quitting = false;
            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
        }

        static void OnQuitting() => _quitting = true;
    }

    /// <summary>
    /// Scene singleton. The instance is the first object of type <typeparamref name="T"/> that wakes up
    /// (or that is found in the loaded scenes when <see cref="Instance"/> is accessed first).
    /// Duplicates are destroyed.
    /// <para>
    /// Subclasses that need Awake / OnDestroy must override them and call the base implementation.
    /// Override <see cref="PersistAcrossScenes"/> to keep the object alive between scene loads.
    /// </para>
    /// </summary>
    public abstract class Singleton<T> : BaseSingleton where T : Singleton<T>
    {
        static T _instance;

        /// <summary>When true the singleton's root object is marked DontDestroyOnLoad.</summary>
        protected virtual bool PersistAcrossScenes => true;

        public static T Instance
        {
            get
            {
                if (_instance)
                    return _instance;

                if (_quitting)
                    return null;

                var found = FindFirstObjectByType<T>(FindObjectsInactive.Exclude);
                if (found)
                    found.Adopt();

                return _instance;
            }
            protected set => _instance = value;
        }

        /// <summary>True when an instance currently exists (never creates or searches).</summary>
        public static bool IsValid => _instance != null;

        /// <summary>Returns the instance without searching the scene or creating one.</summary>
        public static bool TryGetInstance(out T instance)
        {
            instance = _instance;
            return instance != null;
        }

        /// <summary>True when this object was a duplicate and is being destroyed. Check it after base.Awake().</summary>
        protected bool IsDuplicate { get; private set; }

        protected virtual void Awake()
        {
            if (_instance && _instance != this)
            {
                IsDuplicate = true;
                Debug.LogWarning($"[Singleton] Duplicate {typeof(T).Name} on '{name}' destroyed.", this);
                Destroy(gameObject);
                return;
            }

            Adopt();
        }

        void Adopt()
        {
            _instance = (T)this;
            if (PersistAcrossScenes && Application.isPlaying)
                DontDestroyOnLoad(transform.root.gameObject);
        }

        protected virtual void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }

        /// <summary>Clears the cached instance if it is this object.</summary>
        public void Clear()
        {
            if (_instance == this)
                _instance = null;
        }
    }

    /// <summary>
    /// Singleton that instantiates itself from a prefab in a Resources folder when first accessed.
    /// The prefab must be at <c>Resources/&lt;full type name&gt;</c> (override <see cref="ResourcePath"/> via
    /// <see cref="ResourcePathAttribute"/>). Use it when the singleton needs serialized references.
    /// </summary>
    public abstract class AutoLoadSingleton<T> : Singleton<T> where T : AutoLoadSingleton<T>
    {
        static string ResourcePath
        {
            get
            {
                var attr = (ResourcePathAttribute)System.Attribute.GetCustomAttribute(typeof(T), typeof(ResourcePathAttribute));
                return attr != null ? attr.Path : typeof(T).FullName;
            }
        }

        public static IEnumerator CreateAsync()
        {
            if (_quitting || IsValid)
                yield break;

            var request = Resources.LoadAsync<GameObject>(ResourcePath);
            yield return request;

            if (IsValid || request.asset == null)
                yield break;

            var go = Instantiate((GameObject)request.asset);
            go.name = typeof(T).Name;
        }

        public static void Create()
        {
            if (_quitting || IsValid || !Application.isPlaying)
                return;

            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null)
            {
                Debug.LogError($"[AutoLoadSingleton] No prefab found at Resources/{ResourcePath} for {typeof(T).Name}.");
                return;
            }

            var go = Instantiate(prefab);
            go.name = typeof(T).Name;
        }

        public new static T Instance
        {
            get
            {
                var instance = Singleton<T>.Instance;
                if (instance)
                    return instance;

                Create();
                return Singleton<T>.Instance;
            }
        }
    }

    /// <summary>
    /// Singleton that creates an empty GameObject with the component when first accessed.
    /// Use it when no serialized data is needed.
    /// </summary>
    public abstract class AutoCreateSingleton<T> : Singleton<T> where T : AutoCreateSingleton<T>
    {
        public static void Create()
        {
            if (_quitting || IsValid || !Application.isPlaying)
                return;

            var go = new GameObject(typeof(T).Name);
            go.AddComponent<T>(); // Awake adopts the instance.
        }

        public new static T Instance
        {
            get
            {
                var instance = Singleton<T>.Instance;
                if (instance)
                    return instance;

                Create();
                return Singleton<T>.Instance;
            }
        }
    }

    /// <summary>Overrides the Resources path used by <see cref="AutoLoadSingleton{T}"/>.</summary>
    [System.AttributeUsage(System.AttributeTargets.Class)]
    public sealed class ResourcePathAttribute : System.Attribute
    {
        public string Path { get; }
        public ResourcePathAttribute(string path) => Path = path;
    }
}
