using System;
using System.IO;

namespace WindowRestore
{
    /// <summary>
    /// Simple file logger for debugging
    /// </summary>
    public class Logger
    {
        private readonly string _logFilePath;
        private readonly object _lock = new object();
        public bool Enabled { get; set; }

        public Logger(string logFilePath, bool enabled = true)
        {
            _logFilePath = logFilePath;
            Enabled = enabled;

            if (Enabled)
            {
                // Clear old log on startup
                try
                {
                    File.WriteAllText(_logFilePath, string.Empty);
                    Log("=== WindowRestore Started ===");
                    Log($"Process ID: {System.Diagnostics.Process.GetCurrentProcess().Id}");
                    Log($".NET Version: {Environment.Version}");
                    Log($"OS: {Environment.OSVersion}");
                }
                catch (Exception ex)
                {
                    // Can't log if we can't write to file
                    System.Diagnostics.Debug.WriteLine($"Logger init failed: {ex.Message}");
                }
            }
        }

        public void Log(string message)
        {
            if (!Enabled)
                return;

            try
            {
                lock (_lock)
                {
                    string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
                    string logLine = $"{timestamp} | {message}\n";
                    File.AppendAllText(_logFilePath, logLine);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Logger error: {ex.Message}");
            }
        }

        public void LogException(string context, Exception ex)
        {
            Log($"EXCEPTION in {context}: {ex.GetType().Name} - {ex.Message}");
            Log($"  StackTrace: {ex.StackTrace}");
        }

        public string GetLogFilePath() => _logFilePath;
    }
}
