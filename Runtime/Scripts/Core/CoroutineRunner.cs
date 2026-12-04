using System;
using System.Collections;
using UnityEngine;

namespace AugustoLib
{
    /// <summary>
    /// Lets plain C# classes run coroutines and delayed calls. A hidden, persistent host object is created
    /// on first use.
    /// </summary>
    public static class CoroutineRunner
    {
        sealed class Host : MonoBehaviour { }

        static Host _host;

        static Host GetHost()
        {
            if (_host)
                return _host;

            if (BaseSingleton.IsQuitting || !Application.isPlaying)
                return null;

            var go = new GameObject("[AugustoLib.CoroutineRunner]") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            _host = go.AddComponent<Host>();
            return _host;
        }

        public static Coroutine Start(IEnumerator routine)
        {
            var host = GetHost();
            return host && routine != null ? host.StartCoroutine(routine) : null;
        }

        public static void Stop(Coroutine coroutine)
        {
            if (_host && coroutine != null)
                _host.StopCoroutine(coroutine);
        }

        public static void StopAll()
        {
            if (_host)
                _host.StopAllCoroutines();
        }

        /// <summary>Invokes <paramref name="action"/> after a delay. Uses unscaled time when <paramref name="realtime"/> is true.</summary>
        public static Coroutine Delay(float seconds, Action action, bool realtime = true) =>
            Start(DelayRoutine(seconds, action, realtime));

        /// <summary>Invokes <paramref name="action"/> on the next frame.</summary>
        public static Coroutine NextFrame(Action action) => Start(NextFrameRoutine(action));

        /// <summary>Invokes <paramref name="action"/> at the end of the current frame (after rendering).</summary>
        public static Coroutine EndOfFrame(Action action) => Start(EndOfFrameRoutine(action));

        static IEnumerator DelayRoutine(float seconds, Action action, bool realtime)
        {
            if (realtime) yield return new WaitForSecondsRealtime(seconds);
            else yield return new WaitForSeconds(seconds);
            action?.Invoke();
        }

        static IEnumerator NextFrameRoutine(Action action)
        {
            yield return null;
            action?.Invoke();
        }

        static IEnumerator EndOfFrameRoutine(Action action)
        {
            yield return new WaitForEndOfFrame();
            action?.Invoke();
        }
    }
}
