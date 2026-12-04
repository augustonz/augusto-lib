using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using UnityEngine;

namespace AugustoLib
{
    /// <summary>
    /// Writes every Unity log message (including third-party ones) to a rotating file under
    /// <c>persistentDataPath/Logs</c>. Writing happens on a background thread.
    /// Players can attach the file to bug reports, which is handy for desktop games.
    /// </summary>
    public static class FileLogger
    {
        static StreamWriter _writer;
        static Thread _thread;
        static readonly ConcurrentQueue<string> _queue = new();
        static readonly AutoResetEvent _signal = new(false);
        static volatile bool _running;

        public static bool IsRunning => _running;

        /// <summary>Full path of the current log file, or null when not running.</summary>
        public static string CurrentFilePath { get; private set; }

        public static string LogsFolder => Path.Combine(Application.persistentDataPath, "Logs");

        /// <param name="fileName">Base file name, without extension.</param>
        /// <param name="maxFiles">How many log files to keep (oldest are deleted).</param>
        public static void Start(string fileName = "game", int maxFiles = 5)
        {
            if (_running)
                return;

            try
            {
                Directory.CreateDirectory(LogsFolder);
                RotateFiles(fileName, Mathf.Max(1, maxFiles));

                CurrentFilePath = Path.Combine(LogsFolder, $"{fileName}_{DateTime.Now:yyyyMMdd_HHmmss}.log");
                _writer = new StreamWriter(new FileStream(CurrentFilePath, FileMode.Create, FileAccess.Write, FileShare.Read), new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[FileLogger] Could not open log file: {e.Message}");
                return;
            }

            _running = true;
            _writer.WriteLine($"{Application.productName} {Application.version} | Unity {Application.unityVersion} | {SystemInfo.operatingSystem}");
            _writer.WriteLine($"CPU: {SystemInfo.processorType} ({SystemInfo.processorCount}) | GPU: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsMemorySize} MB) | RAM: {SystemInfo.systemMemorySize} MB");
            _writer.WriteLine(new string('-', 80));
            _writer.Flush();

            _thread = new Thread(WriteLoop) { IsBackground = true, Name = "AugustoLib.FileLogger" };
            _thread.Start();

            Application.logMessageReceivedThreaded += OnLog;
            Application.quitting += Stop;
        }

        public static void Stop()
        {
            if (!_running)
                return;

            Application.logMessageReceivedThreaded -= OnLog;
            Application.quitting -= Stop;
            _running = false;
            _signal.Set();
            _thread?.Join(1000);
            Drain();
            _writer?.Dispose();
            _writer = null;
            _thread = null;
        }

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            var sb = new StringBuilder(condition.Length + 32);
            sb.Append(DateTime.Now.ToString("HH:mm:ss.fff")).Append(' ').Append(Label(type)).Append(' ').Append(condition);
            if (type is LogType.Error or LogType.Exception or LogType.Assert && !string.IsNullOrEmpty(stackTrace))
                sb.AppendLine().Append(stackTrace.TrimEnd());

            _queue.Enqueue(sb.ToString());
            _signal.Set();
        }

        static string Label(LogType type) => type switch
        {
            LogType.Warning => "[WRN]",
            LogType.Error => "[ERR]",
            LogType.Exception => "[EXC]",
            LogType.Assert => "[AST]",
            _ => "[INF]",
        };

        static void WriteLoop()
        {
            while (_running)
            {
                _signal.WaitOne(500);
                Drain();
            }
        }

        static void Drain()
        {
            var writer = _writer;
            if (writer == null)
                return;

            var wrote = false;
            while (_queue.TryDequeue(out var line))
            {
                try
                {
                    writer.WriteLine(line);
                    wrote = true;
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
            }

            if (wrote)
            {
                try { writer.Flush(); }
                catch (ObjectDisposedException) { }
            }
        }

        static void RotateFiles(string fileName, int maxFiles)
        {
            var files = new DirectoryInfo(LogsFolder)
                .GetFiles($"{fileName}_*.log")
                .OrderByDescending(f => f.CreationTimeUtc)
                .Skip(maxFiles - 1);

            foreach (var file in files)
            {
                try { file.Delete(); }
                catch (IOException) { }
            }
        }
    }
}
