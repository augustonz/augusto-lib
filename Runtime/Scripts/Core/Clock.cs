using System;
using UnityEngine;

namespace AugustoLib
{
    /// <summary>
    /// Abstraction over time so gameplay code (cooldowns, daily rewards, timers) can be tested and faked.
    /// </summary>
    public interface IClock
    {
        DateTime UtcNow { get; }
        DateTime Now { get; }

        /// <summary>Scaled game time in seconds (Time.time).</summary>
        float Time { get; }

        /// <summary>Real time in seconds since startup, unaffected by Time.timeScale.</summary>
        float UnscaledTime { get; }
    }

    /// <summary>Default clock backed by the system clock and UnityEngine.Time.</summary>
    public sealed class SystemClock : IClock
    {
        public static readonly SystemClock Instance = new();

        public DateTime UtcNow => DateTime.UtcNow;
        public DateTime Now => DateTime.Now;
        public float Time => UnityEngine.Time.time;
        public float UnscaledTime => UnityEngine.Time.realtimeSinceStartup;
    }

    /// <summary>Clock whose values are set manually. Useful in tests.</summary>
    public sealed class ManualClock : IClock
    {
        public DateTime UtcNow { get; set; } = DateTime.UtcNow;
        public DateTime Now => UtcNow.ToLocalTime();
        public float Time { get; set; }
        public float UnscaledTime { get; set; }

        public void Advance(TimeSpan delta)
        {
            UtcNow += delta;
            Time += (float)delta.TotalSeconds;
            UnscaledTime += (float)delta.TotalSeconds;
        }
    }

    /// <summary>Global clock access. Replace <see cref="Current"/> in tests.</summary>
    public static class GameClock
    {
        static IClock _current = SystemClock.Instance;

        public static IClock Current
        {
            get => _current;
            set => _current = value ?? SystemClock.Instance;
        }

        public static DateTime UtcNow => _current.UtcNow;

        public static long ToUnixSeconds(this DateTime utc) => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeSeconds();
        public static DateTime FromUnixSeconds(long seconds) => DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime;
    }

    /// <summary>
    /// Simple countdown/stopwatch that can be polled. Use <see cref="Tick"/> from Update, or use
    /// <see cref="UnscaledTimer"/> for real-time measurement.
    /// </summary>
    [Serializable]
    public sealed class CountdownTimer
    {
        [SerializeField] float duration;
        float _elapsed;
        bool _running;

        public event Action Completed;

        public CountdownTimer(float duration) => this.duration = duration;

        public float Duration { get => duration; set => duration = Mathf.Max(0f, value); }
        public float Elapsed => _elapsed;
        public float Remaining => Mathf.Max(0f, duration - _elapsed);
        public float Progress => duration <= 0f ? 1f : Mathf.Clamp01(_elapsed / duration);
        public bool IsRunning => _running;
        public bool IsComplete => _elapsed >= duration;

        public void Start()
        {
            _elapsed = 0f;
            _running = true;
        }

        public void Stop() => _running = false;
        public void Resume() => _running = true;

        public void Tick(float deltaTime)
        {
            if (!_running) return;
            _elapsed += deltaTime;
            if (_elapsed < duration) return;
            _running = false;
            Completed?.Invoke();
        }
    }

    /// <summary>Measures real elapsed time without any per-frame updates.</summary>
    public readonly struct UnscaledTimer
    {
        readonly float _start;

        UnscaledTimer(float start) => _start = start;

        public static UnscaledTimer StartNew() => new(UnityEngine.Time.realtimeSinceStartup);
        public float Elapsed => UnityEngine.Time.realtimeSinceStartup - _start;
    }
}
