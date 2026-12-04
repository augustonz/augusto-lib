using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace AugustoLib
{
    /// <summary>
    /// Runs work on Unity's main thread from any thread. Work queued before Unity finishes booting is kept
    /// and executed on the first frame. Ticks through the PlayerLoop, so no GameObject is required.
    /// </summary>
    public static class MainThreadDispatcher
    {
        struct Delayed
        {
            public float DueTime;
            public Action Action;
        }

        static readonly ConcurrentQueue<Action> _queue = new();
        static readonly List<Delayed> _delayed = new();
        static readonly object _delayedLock = new();
        static int _mainThreadId = -1;

        public static bool IsMainThread => Thread.CurrentThread.ManagedThreadId == _mainThreadId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Initialize()
        {
            _mainThreadId = Thread.CurrentThread.ManagedThreadId;
            lock (_delayedLock) _delayed.Clear();
            PlayerLoopUtility.Insert<UnityEngine.PlayerLoop.Update>(typeof(MainThreadDispatcher), Tick, atEnd: false);
        }

        /// <summary>Queues <paramref name="action"/> to run on the next main-thread tick.</summary>
        public static void Enqueue(Action action)
        {
            if (action != null)
                _queue.Enqueue(action);
        }

        /// <summary>Runs immediately when already on the main thread, otherwise queues.</summary>
        public static void Run(Action action)
        {
            if (action == null) return;
            if (IsMainThread) action();
            else _queue.Enqueue(action);
        }

        /// <summary>Runs <paramref name="action"/> after <paramref name="seconds"/> of unscaled time.</summary>
        public static void RunAfter(float seconds, Action action)
        {
            if (action == null) return;
            Enqueue(() =>
            {
                lock (_delayedLock)
                    _delayed.Add(new Delayed { DueTime = Time.realtimeSinceStartup + seconds, Action = action });
            });
        }

        public static Task RunAsync(Action action)
        {
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Run(() =>
            {
                try
                {
                    action();
                    tcs.SetResult(true);
                }
                catch (Exception e)
                {
                    tcs.SetException(e);
                }
            });
            return tcs.Task;
        }

        public static Task<T> RunAsync<T>(Func<T> func)
        {
            var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            Run(() =>
            {
                try
                {
                    tcs.SetResult(func());
                }
                catch (Exception e)
                {
                    tcs.SetException(e);
                }
            });
            return tcs.Task;
        }

        static void Tick()
        {
            // Bound the work done per frame to what was queued before this tick started.
            var count = _queue.Count;
            while (count-- > 0 && _queue.TryDequeue(out var action))
                Invoke(action);

            if (_delayed.Count == 0)
                return;

            List<Action> due = null;
            var now = Time.realtimeSinceStartup;
            lock (_delayedLock)
            {
                for (var i = _delayed.Count - 1; i >= 0; i--)
                {
                    if (_delayed[i].DueTime > now) continue;
                    (due ??= new List<Action>()).Add(_delayed[i].Action);
                    _delayed.RemoveAt(i);
                }
            }

            if (due == null) return;
            for (var i = due.Count - 1; i >= 0; i--)
                Invoke(due[i]);
        }

        static void Invoke(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
    }
}
