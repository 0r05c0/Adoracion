using System;
using Adoracion.Core.Interfaces;

namespace Adoracion.Infrastructure.Services
{
    /// <summary>
    /// Basic thread‑safe console logger implementation.
    /// </summary>
    public sealed class LoggingService : ILoggingService
    {
        private readonly object _lock = new();

        public void Log(string message)
        {
            if (message == null) return;
            lock (_lock)
            {
                Console.WriteLine($"[{DateTime.Now:O}] {message}");
            }
        }
    }
}