using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AugustoLib
{
    public enum LogLevel
    {
        Verbose = 0,
        Debug = 1,
        Info = 2,
        Warning = 3,
        Error = 4,
        Fatal = 5,
        None = 6,
    }

    public readonly struct LogEntry
    {
        public readonly DateTime TimeUtc;
        public readonly LogLevel Level;
        public readonly string Tag;
        public readonly string Message;
        public readonly Exception Exception;
        public readonly Object Context;

        public LogEntry(LogLevel level, string tag, string message, Exception exception, Object context)
        {
            TimeUtc = DateTime.UtcNow;
            Level = level;
            Tag = tag;
            Message = message;
            Exception = exception;
            Context = context;
        }

        public override string ToString()
        {
            var text = string.IsNullOrEmpty(Tag) ? Message : $"[{Tag}] {Message}";
            return Exception != null ? $"{text}\n{Exception}" : text;
        }
    }

    /// <summary>Receives log entries from <see cref="Log"/> (e.g. an in-game console or a custom file).</summary>
    public interface ILogSink
    {
        void Write(in LogEntry entry);
    }

    /// <summary>
    /// Static logging facade with levels, tags and pluggable sinks.
    /// <para>
    /// <see cref="Verbose"/> and <see cref="Debug"/> calls are stripped from release builds (they only compile in the
    /// Editor, development builds or when AUGUSTOLIB_LOGS_VERBOSE / AUGUSTOLIB_LOGS_DEBUG is defined).
    /// </para>
    /// </summary>
    public static class Log
    {
        static readonly List<ILogSink> _sinks = new() { new UnityConsoleSink() };
        static readonly object _lock = new();

        /// <summary>Entries below this level are discarded.</summary>
        public static LogLevel MinimumLevel { get; set; } =
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            LogLevel.Debug;
#else
            LogLevel.Info;
#endif

        public static void AddSink(ILogSink sink)
        {
            if (sink == null) return;
            lock (_lock)
            {
                if (!_sinks.Contains(sink))
                    _sinks.Add(sink);
            }
        }

        public static void RemoveSink(ILogSink sink)
        {
            lock (_lock) _sinks.Remove(sink);
        }

        public static void ClearSinks()
        {
            lock (_lock) _sinks.Clear();
        }

        public static bool IsEnabled(LogLevel level) => level >= MinimumLevel && level != LogLevel.None;

        /// <summary>Creates a logger that prefixes every message with <paramref name="tag"/>.</summary>
        public static TaggedLog For(string tag) => new(tag);

        /// <summary>Creates a logger tagged with the type name.</summary>
        public static TaggedLog For<T>() => new(typeof(T).Name);

        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional("AUGUSTOLIB_LOGS_VERBOSE")]
        public static void Verbose(string message, Object context = null) => Write(LogLevel.Verbose, null, message, null, context);

        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional("AUGUSTOLIB_LOGS_DEBUG"), Conditional("AUGUSTOLIB_LOGS_VERBOSE")]
        public static void Debug(string message, Object context = null) => Write(LogLevel.Debug, null, message, null, context);

        public static void Info(string message, Object context = null) => Write(LogLevel.Info, null, message, null, context);
        public static void Warning(string message, Object context = null) => Write(LogLevel.Warning, null, message, null, context);
        public static void Error(string message, Object context = null) => Write(LogLevel.Error, null, message, null, context);
        public static void Error(string message, Exception exception, Object context = null) => Write(LogLevel.Error, null, message, exception, context);
        public static void Exception(Exception exception, Object context = null) => Write(LogLevel.Error, null, exception?.Message, exception, context);
        public static void Fatal(string message, Exception exception = null, Object context = null) => Write(LogLevel.Fatal, null, message, exception, context);

        public static void Write(LogLevel level, string tag, string message, Exception exception = null, Object context = null)
        {
            if (!IsEnabled(level))
                return;

            var entry = new LogEntry(level, tag, message, exception, context);
            ILogSink[] sinks;
            lock (_lock) sinks = _sinks.ToArray();

            foreach (var sink in sinks)
            {
                try
                {
                    sink.Write(entry);
                }
                catch (Exception e)
                {
                    // Never let a broken sink break the caller.
                    UnityEngine.Debug.LogException(e);
                }
            }
        }
    }

    /// <summary>Lightweight logger bound to a tag. Obtain via <see cref="Log.For(string)"/>.</summary>
    public readonly struct TaggedLog
    {
        public readonly string Tag;

        public TaggedLog(string tag) => Tag = tag;

        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional("AUGUSTOLIB_LOGS_VERBOSE")]
        public void Verbose(string message, Object context = null) => Log.Write(LogLevel.Verbose, Tag, message, null, context);

        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD"), Conditional("AUGUSTOLIB_LOGS_DEBUG"), Conditional("AUGUSTOLIB_LOGS_VERBOSE")]
        public void Debug(string message, Object context = null) => Log.Write(LogLevel.Debug, Tag, message, null, context);

        public void Info(string message, Object context = null) => Log.Write(LogLevel.Info, Tag, message, null, context);
        public void Warning(string message, Object context = null) => Log.Write(LogLevel.Warning, Tag, message, null, context);
        public void Error(string message, Object context = null) => Log.Write(LogLevel.Error, Tag, message, null, context);
        public void Error(string message, Exception exception, Object context = null) => Log.Write(LogLevel.Error, Tag, message, exception, context);
        public void Exception(Exception exception, Object context = null) => Log.Write(LogLevel.Error, Tag, exception?.Message, exception, context);
    }

    /// <summary>Default sink: forwards to the Unity console.</summary>
    public sealed class UnityConsoleSink : ILogSink
    {
        public void Write(in LogEntry entry)
        {
            var text = string.IsNullOrEmpty(entry.Tag) ? entry.Message : $"[{entry.Tag}] {entry.Message}";

            switch (entry.Level)
            {
                case LogLevel.Warning:
                    UnityEngine.Debug.LogWarning(text, entry.Context);
                    break;
                case LogLevel.Error:
                case LogLevel.Fatal:
                    if (entry.Exception != null)
                    {
                        if (!string.IsNullOrEmpty(entry.Message) && entry.Message != entry.Exception.Message)
                            UnityEngine.Debug.LogError(text, entry.Context);
                        UnityEngine.Debug.LogException(entry.Exception, entry.Context);
                    }
                    else
                    {
                        UnityEngine.Debug.LogError(text, entry.Context);
                    }
                    break;
                default:
                    UnityEngine.Debug.Log(text, entry.Context);
                    break;
            }
        }
    }
}
