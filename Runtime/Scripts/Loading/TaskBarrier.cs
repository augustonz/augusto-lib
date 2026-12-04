using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AugustoLib.Loading
{
    /// <summary>
    /// Joins named tasks: add the tasks you are waiting for, mark them done from anywhere, and get notified once all
    /// are done. Useful to sync systems that finish at different times (e.g. "audio", "localization", "save").
    /// </summary>
    public sealed class TaskBarrier
    {
        readonly HashSet<string> _pending = new();
        readonly HashSet<string> _done = new();
        readonly List<Action> _completions = new();
        TaskCompletionSource<bool> _tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public string Name { get; }
        public bool IsComplete => _pending.Count == 0;
        public IReadOnlyCollection<string> PendingTasks => _pending;
        public IReadOnlyCollection<string> CompletedTasks => _done;

        /// <summary>Fraction of tasks done, usable as loading progress.</summary>
        public ILoadProgress AsProgress() => new BarrierProgress(this);

        public TaskBarrier(string name = "barrier", params string[] tasks)
        {
            Name = name;
            foreach (var task in tasks)
                AddTask(task);
        }

        public void AddTask(string task)
        {
            if (string.IsNullOrEmpty(task) || _done.Contains(task))
                return;

            if (_pending.Count == 0 && _tcs.Task.IsCompleted)
                _tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            _pending.Add(task);
        }

        public void TaskDone(string task)
        {
            if (!_pending.Remove(task))
                return;

            _done.Add(task);
            if (_pending.Count == 0)
                Complete();
        }

        /// <summary>Invoked when every task is done (immediately if already complete).</summary>
        public void AddCompletion(Action callback)
        {
            if (callback == null) return;
            if (IsComplete && _done.Count > 0)
            {
                callback();
                return;
            }
            _completions.Add(callback);
        }

        /// <summary>Awaitable that completes when every task is done.</summary>
        public Task WhenComplete() => IsComplete && _done.Count > 0 ? Task.CompletedTask : _tcs.Task;

        void Complete()
        {
            var callbacks = _completions.ToArray();
            _completions.Clear();
            foreach (var callback in callbacks)
            {
                try { callback(); }
                catch (Exception e) { UnityEngine.Debug.LogException(e); }
            }
            _tcs.TrySetResult(true);
        }

        public override string ToString() =>
            $"{Name}: {_done.Count}/{_done.Count + _pending.Count} done" +
            (_pending.Count > 0 ? $" (waiting: {string.Join(", ", _pending.OrderBy(t => t))})" : string.Empty);

        sealed class BarrierProgress : ILoadProgress
        {
            readonly TaskBarrier _barrier;
            public BarrierProgress(TaskBarrier barrier) => _barrier = barrier;
            public string Name => _barrier.Name;

            public float Progress
            {
                get
                {
                    var total = _barrier._done.Count + _barrier._pending.Count;
                    return total == 0 ? 1f : (float)_barrier._done.Count / total;
                }
            }
        }
    }
}
