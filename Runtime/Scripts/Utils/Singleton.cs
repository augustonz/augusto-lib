using System.Collections;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace AugustoLib
{
	public abstract class BaseSingleton : MonoBehaviour
    {
        protected static bool _quitting;

#if UNITY_EDITOR
        /// See https://docs.unity3d.com/Manual/DomainReloading.html.
        [InitializeOnEnterPlayMode]
        static void ResetState()
        {
            Debug.Log("[AutoLoadSingleton] Resetting state.");
            _quitting = false;
        }
#endif
    }

	/// <summary>
	/// Simple singleton, automatically find a instance and caches it
	/// Implementors should make all public methods and properties as static and access Instance
	/// </summary>
	public abstract class Singleton<T> : BaseSingleton where T: MonoBehaviour {
		static T _instance;
        static protected bool ShouldPersist = true;

		public static T Instance
        {
            get
            {
                if (_instance)
                    return _instance;

                _instance = FindObjectOfType(typeof(T)) as T;
                if (ShouldPersist) DontDestroyOnLoad(_instance);

                if (_instance)
                    return _instance;

                return null;
            }

            set
            {
                _instance = value;
            }
        }

		protected virtual void OnDestroy () {
			if (_instance == this) {
				Clear ();
			}
		}

		public void Clear () {
			_instance = null;
		}

		/// <summary>
		/// Reset the instance of the single. WARNING: avoid using this in your game: It uses DestroyImmediate and is not recommended.
		/// </summary>
		public void Reset () {
			if (_instance != null) {
				DestroyImmediate (_instance.gameObject);
			}
		}

		public static bool IsValid {
			get { return _instance != null; }
		}
	}

	/// <summary>
	/// Singleton that allows auto loading of the instance from resources, use when serialization is required
	/// </summary>
	public abstract class AutoLoadSingleton<T> : Singleton<T> where T: MonoBehaviour
	{
		public static IEnumerator CreateAsync()
	    {
	        var fullName = typeof(T).FullName ?? "empty";
	        var resourceRequest = Resources.LoadAsync(fullName);
	        yield return resourceRequest;
	        var prefab = (GameObject)resourceRequest.asset;
	        var component = prefab.GetComponent<T>();
	        var instance = Instantiate(component);
	        instance.name = fullName;
            if (ShouldPersist) DontDestroyOnLoad(instance);
	        Singleton<T>.Instance = instance;
	    }

		public static void Create () {
			if (_quitting || Singleton<T>.Instance != null)
				return;

			var prefab = Resources.Load (typeof(T).FullName) as GameObject;
			if (prefab != null) {
				var component = prefab.GetComponent<T> ();

				if (component != null) {
					var instance = Instantiate (component) as T;
					if (instance) {
						instance.name = typeof(T).FullName;
                        if (ShouldPersist) DontDestroyOnLoad(instance);
						Singleton<T>.Instance = instance;
					}
				}
			}
		}

		public new static T Instance {
			get {
				var instance = Singleton<T>.Instance;
				if (instance)
					return instance;

				Create ();

				return Singleton<T>.Instance;
			}
		}

		protected virtual void OnApplicationQuit () {
			_quitting = true;
		}
	}

	/// <summary>
	/// Singleton that allows auto creation (not loading) of the instance, use when no serialization is needed
	/// </summary>
	public abstract class AutoCreateSingleton<T> : Singleton<T> where T: MonoBehaviour
	{
		public static void Create () {
			if (_quitting || Singleton<T>.Instance != null)
				return;

			var go = new GameObject (typeof(T).FullName);
            if (ShouldPersist) DontDestroyOnLoad(go);
			Singleton<T>.Instance = go.AddComponent<T> ();;
		}

		public new static T Instance {
			get {
				var instance = Singleton<T>.Instance;
				if (instance)
					return instance;

				Create ();

				return Singleton<T>.Instance;
			}
		}

		protected virtual void OnApplicationQuit () {
			_quitting = true;
		}
	}
}
