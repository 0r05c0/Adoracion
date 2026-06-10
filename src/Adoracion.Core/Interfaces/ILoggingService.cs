using System;

namespace Adoracion.Core.Interfaces
{
    /// <summary>
    /// Simple logging abstraction.
    /// </summary>
    public interface ILoggingService
    {
        void Log(string message);
    }
}