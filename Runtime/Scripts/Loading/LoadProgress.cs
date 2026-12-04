using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace AugustoLib.Loading
{
    /// <summary>
    /// A source of loading progress in [0, 1]. Sources compose: weighted groups, sequential phases, clamped ranges...
    /// The loading screen polls <see cref="Progress"/> every frame.
    /// </summary>
    public interface ILoadProgress
    {
        string Name { get; }
        float Progress { get; }
    }

    public static class LoadProgress
    {
        public static readonly ILoadProgress Completed = new Constant("completed", 1f);
        public static readonly ILoadProgress Zero = new Constant("zero", 0f);

        public static bool IsDone(this ILoadProgress progress) => progress == null || progress.Progress >= 1f;

        /// <summary>Remaps a source into [min, max].</summary>
        public static ILoadProgress Clamp(this ILoadProgress source, float min, float max) => new ClampedProgress(source, min, max);

        sealed class Constant : ILoadProgress
        {
            public string Name { get; }
            public float Progress { get; }

            public Constant(string name, float value)
            {
                Name = name;
                Progress = value;
            }
        }

        sealed class ClampedProgress : ILoadProgress
        {
            readonly ILoadProgress _source;
            readonly float _min;
            readonly float _max;

            public ClampedProgress(ILoadProgress source, float min, float max)
            {
                _source = source;
                _min = min;
                _max = max;
            }

            public string Name => _source.Name;
            public float Progress => Mathf.Lerp(_min, _max, Mathf.Clamp01(_source.Progress));
        }
    }

    /// <summary>Progress reported by code. Also usable as <see cref="IProgress{T}"/> for async APIs.</summary>
    public sealed class ManualProgress : ILoadProgress, IProgress<float>
    {
        float _value;

        public string Name { get; }
        public float Progress => _value;

        public ManualProgress(string name = "manual") => Name = name;

        public void Report(float value) => _value = Mathf.Clamp01(value);
        public void Complete() => _value = 1f;
        public void Reset() => _value = 0f;
    }

    /// <summary>
    /// Wraps an <see cref="AsyncOperation"/>. Scene loads with <c>allowSceneActivation = false</c> stop at 0.9;
    /// that point is treated as fully loaded.
    /// </summary>
    public sealed class AsyncOperationProgress : ILoadProgress
    {
        readonly AsyncOperation _operation;
        readonly bool _treatPointNineAsDone;

        public string Name { get; }

        public AsyncOperationProgress(AsyncOperation operation, string name = "operation", bool treatPointNineAsDone = true)
        {
            _operation = operation;
            _treatPointNineAsDone = treatPointNineAsDone;
            Name = name;
        }

        public float Progress
        {
            get
            {
                if (_operation == null || _operation.isDone) return 1f;
                return _treatPointNineAsDone ? Mathf.Clamp01(_operation.progress / 0.9f) : _operation.progress;
            }
        }
    }

    /// <summary>0 until the task completes, then 1. Optionally reports intermediate values from a <see cref="ManualProgress"/>.</summary>
    public sealed class TaskProgress : ILoadProgress
    {
        readonly Task _task;
        readonly ILoadProgress _inner;

        public string Name { get; }

        public TaskProgress(Task task, string name = "task", ILoadProgress inner = null)
        {
            _task = task;
            _inner = inner;
            Name = name;
        }

        public float Progress => _task == null || _task.IsCompleted ? 1f : Mathf.Min(_inner?.Progress ?? 0f, 0.99f);
    }

    /// <summary>
    /// Fake progress that fills over <c>duration</c> seconds (unscaled), easing out. Useful for work that cannot
    /// report progress. It never reaches 1 by itself unless <c>completesItself</c> is true; call <see cref="Complete"/>.
    /// </summary>
    public sealed class TimedProgress : ILoadProgress
    {
        readonly float _start = Time.realtimeSinceStartup;
        readonly float _duration;
        readonly bool _completesItself;
        bool _completed;

        public string Name { get; }

        public TimedProgress(float duration, string name = "timed", bool completesItself = false)
        {
            _duration = Mathf.Max(0.01f, duration);
            _completesItself = completesItself;
            Name = name;
        }

        public void Complete() => _completed = true;

        public float Progress
        {
            get
            {
                if (_completed) return 1f;
                var t = Mathf.Clamp01((Time.realtimeSinceStartup - _start) / _duration);
                var eased = 1f - (1f - t) * (1f - t);
                return _completesItself ? eased : Mathf.Min(eased, 0.95f);
            }
        }
    }

    /// <summary>Weighted average of several sources. Sources can be added or swapped while loading.</summary>
    public sealed class WeightedProgress : ILoadProgress
    {
        readonly List<(ILoadProgress source, float weight)> _items = new();

        public string Name { get; }

        public WeightedProgress(string name = "group") => Name = name;

        public WeightedProgress Add(ILoadProgress source, float weight = 1f)
        {
            if (source != null && weight > 0f)
                _items.Add((source, weight));
            return this;
        }

        public bool Remove(ILoadProgress source) => _items.RemoveAll(i => i.source == source) > 0;

        /// <summary>Replaces the first source named <paramref name="name"/>, keeping its weight.</summary>
        public bool Replace(string name, ILoadProgress replacement)
        {
            for (var i = 0; i < _items.Count; i++)
            {
                if (_items[i].source.Name != name) continue;
                _items[i] = (replacement, _items[i].weight);
                return true;
            }
            return false;
        }

        public void Clear() => _items.Clear();

        public int Count => _items.Count;

        public float Progress
        {
            get
            {
                if (_items.Count == 0) return 1f;

                float total = 0f, sum = 0f;
                foreach (var (source, weight) in _items)
                {
                    total += weight;
                    sum += weight * Mathf.Clamp01(source.Progress);
                }
                return total <= 0f ? 1f : sum / total;
            }
        }
    }

    /// <summary>
    /// Ordered phases with weights, e.g. ("Loading scene", 0.7), ("Preparing world", 0.3).
    /// The reported value never goes backwards.
    /// </summary>
    public sealed class SequentialProgress : ILoadProgress
    {
        readonly List<(string name, float weight)> _phases = new();
        readonly float _totalWeight;
        int _current = -1;
        ILoadProgress _currentSource;
        float _last;

        public string Name { get; }
        public string CurrentPhase => _current >= 0 && _current < _phases.Count ? _phases[_current].name : null;

        public SequentialProgress(string name, params (string name, float weight)[] phases)
        {
            Name = name;
            foreach (var phase in phases)
            {
                if (phase.weight <= 0f) continue;
                _phases.Add(phase);
                _totalWeight += phase.weight;
            }
        }

        /// <summary>Starts a phase (all earlier phases count as complete). <paramref name="source"/> reports the phase's own progress.</summary>
        public void BeginPhase(string phase, ILoadProgress source = null)
        {
            var index = _phases.FindIndex(p => p.name == phase);
            if (index < 0)
            {
                Debug.LogWarning($"[SequentialProgress] Unknown phase '{phase}'.");
                return;
            }

            _current = index;
            _currentSource = source ?? LoadProgress.Zero;
        }

        public void SetPhaseSource(ILoadProgress source) => _currentSource = source ?? LoadProgress.Zero;

        public void Complete()
        {
            _current = _phases.Count;
            _currentSource = null;
        }

        public float Progress
        {
            get
            {
                if (_totalWeight <= 0f || _current >= _phases.Count) return _last = 1f;
                if (_current < 0) return _last;

                var done = 0f;
                for (var i = 0; i < _current; i++)
                    done += _phases[i].weight;

                var phaseProgress = Mathf.Clamp01(_currentSource?.Progress ?? 0f);
                var value = (done + _phases[_current].weight * phaseProgress) / _totalWeight;
                _last = Mathf.Max(_last, value);
                return _last;
            }
        }
    }

    /// <summary>
    /// Display helper: eases toward a source so the bar moves smoothly, never goes backwards and only shows
    /// 100% when the source is really done. Call <see cref="Tick"/> once per frame.
    /// </summary>
    public sealed class SmoothedProgress
    {
        ILoadProgress _source;
        float _display;

        /// <summary>Fraction of the remaining distance covered per second.</summary>
        public float Sharpness = 6f;

        /// <summary>Minimum fill speed (per second) so the bar never looks frozen.</summary>
        public float MinimumSpeed = 0.05f;

        public float Display => _display;
        public bool IsComplete => _display >= 0.999f;

        public SmoothedProgress(ILoadProgress source = null) => _source = source;

        public void SetSource(ILoadProgress source, bool reset = false)
        {
            _source = source;
            if (reset) _display = 0f;
        }

        public void Reset() => _display = 0f;

        public float Tick(float unscaledDeltaTime)
        {
            var target = Mathf.Clamp01(_source?.Progress ?? 1f);
            if (target < 1f)
            {
                // Creep slowly ahead of the target, but never show "done" before the source is done.
                target = Mathf.Min(Mathf.Max(target, _display + MinimumSpeed * unscaledDeltaTime), 0.99f);
            }

            var next = Mathf.Lerp(_display, target, MathExtensions.SmoothFactor(Sharpness, unscaledDeltaTime));
            if (target >= 1f && 1f - next < 0.005f) next = 1f;
            _display = Mathf.Max(_display, next);
            return _display;
        }
    }
}
