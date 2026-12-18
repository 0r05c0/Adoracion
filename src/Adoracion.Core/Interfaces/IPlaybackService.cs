using System;
using System.Collections.Generic;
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

        /// <summary>
        /// Occurs when the current media finishes playing on its own, rather than when the operator stops it.
        /// </summary>
        event EventHandler? MediaEnded
        {
            add { }
            remove { }
        }

        Task PlayAsync(string filePath, CancellationToken token = default);
        void TogglePlayPause();
        void Stop();
        void SetVolume(int volume);

        /// <summary>
        /// Gets the playback volume from 0 to 100. A crossfade reads it when the track changes.
        /// </summary>
        int Volume => 80;

        long GetTime();
        void SetTime(long time);
        long GetDuration();

        /// <summary>
        /// Gets the visualizer bars, each from 0 to 1. Stopped playback is empty.
        /// </summary>
        IReadOnlyList<double> VisualizerLevels => Array.Empty<double>();

        /// <summary>
        /// Occurs when <see cref="VisualizerLevels"/> changes. The view model does not read engine audio callbacks.
        /// </summary>
        event EventHandler? VisualizerChanged
        {
            add { }
            remove { }
        }

        /// <summary>
        /// Occurs with the media path when an item starts playing, and with null when playback is stopped.
        /// The audience window follows this event, so every caller that plays reaches it.
        /// </summary>
        event EventHandler<string?>? NowPlayingChanged
        {
            add { }
            remove { }
        }
    }
}