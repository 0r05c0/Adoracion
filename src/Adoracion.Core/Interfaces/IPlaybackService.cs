using System;
using System.Threading;
using System.Threading.Tasks;

namespace Adoracion.Core.Interfaces
{
    /// <summary>
    /// Technology-agnostic abstraction for media playback functionality.
    /// Intentionally contains no references to any concrete media library types.
    /// </summary>
    public interface IPlaybackService : IDisposable
    {
        bool IsPlaying { get; }

        event EventHandler? PlaybackStateChanged;

        Task PlayAsync(string filePath, CancellationToken token = default);
        void TogglePlayPause();
        void Stop();
        void SetVolume(int volume);
        long GetTime();
        void SetTime(long time);
        long GetDuration();
    }
}