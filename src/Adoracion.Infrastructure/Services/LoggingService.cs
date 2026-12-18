using System;
using System.IO;
using Adoracion.Core.Interfaces;

namespace Adoracion.Infrastructure.Services
{
    /// <summary>
    /// Thread-safe logger that writes to the console and, while the logging switch is on, appends to a timestamped log file.
    /// </summary>
    public sealed class LoggingService : ILoggingService
    {
        private readonly object _lock = new();
        private readonly string? _logDirectory;
        private readonly LoggingSwitch? _switch;
        private readonly Func<DateTime> _clock;
        private bool _directoryEnsured;

        /// <summary>
        /// Creates a logger that writes to the console and, when <paramref name="logDirectory"/> is given, to a <c>log_yyyyMMdd_HHmm.log</c> file inside it.
        /// </summary>
        /// <param name="logDirectory">Optional directory for the log file.</param>
        /// <param name="loggingSwitch">Optional switch. When given, the file is written only while it is on. When omitted, the file is always written.</param>
        /// <param name="clock">Optional clock for deterministic timestamps in tests.</param>
        public LoggingService(string? logDirectory = null, LoggingSwitch? loggingSwitch = null, Func<DateTime>? clock = null)
        {
            _switch = loggingSwitch;
            _clock = clock ?? (() => DateTime.Now);
            if (!string.IsNullOrWhiteSpace(logDirectory))
            {
                _logDirectory = logDirectory;
                LogFilePath = Path.Combine(logDirectory, $"log_{_clock():yyyyMMdd_HHmm}.log");
            }
        }

        /// <summary>
        /// Gets the log file path, or <see langword="null"/> when file logging has no directory.
        /// </summary>
        public string? LogFilePath { get; }

        /// <summary>
        /// Writes a timestamped message to the console and, when the switch is on, the log file.
        /// </summary>
        /// <param name="message">The message to record.</param>
        public void Log(string message)
        {
            if (message == null) return;
            var line = $"[{_clock():O}] {message}";
            lock (_lock)
            {
                Console.WriteLine(line);
                WriteToFile(line);
            }
        }

        private void WriteToFile(string line)
        {
            if (LogFilePath == null || _logDirectory == null || _switch is { IsEnabled: false })
                return;

            try
            {
                if (!_directoryEnsured)
                {
                    Directory.CreateDirectory(_logDirectory);
                    _directoryEnsured = true;
                }

                File.AppendAllText(LogFilePath, line + Environment.NewLine);
            }
            catch
            {
                // Logging must never crash the application if the file cannot be written.
            }
        }
    }
}
