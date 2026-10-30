using LibVLCSharp.Shared; // Ensure Core is initialized
using System;
using System.Threading;
using System.Threading.Tasks;
using Adoracion.Core.Interfaces;

namespace Adoracion.Infrastructure.Services
{
    /// <summary>
    /// Concrete implementation of <see cref="IPlaybackService"/> using LibVLCSharp.
    /// This class is registered as a singleton in the DI container.
    /// </summary>
    public sealed class PlaybackService : IPlaybackService
    {
        private LibVLC? _libVLC;
        private MediaPlayer? _mediaPlayer;
        private readonly SemaphoreSlim _playSemaphore = new(1, 1);
        private readonly ILoggingService _logger;

        public bool IsPlaying => _mediaPlayer?.IsPlaying ?? false;

        public event EventHandler? PlaybackStateChanged;

        public PlaybackService(ILoggingService logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Initializes LibVLC core. Must be called before CreateMediaPlayer.
        /// </summary>
        public void InitializeCore()
        {
            if (_libVLC != null) return; // already initialized

            try
            {
                LibVLCSharp.Shared.Core.Initialize();
                _logger.Log("LibVLC Core initialized successfully.");
                // LibVLC selects the platform video output. A shared direct3d11 flag fails on Linux.
                _libVLC = new LibVLC(
                    "--no-osd",
                    "--avcodec-hw=any",
                    "--avcodec-fast",
                    "--no-video-title-show",
                    "--video-title-timeout=0",
                    "--quiet"
                );
            }
            catch (Exception ex)
            {
                _logger.Log($"CRITICAL: LibVLC core initialization failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Creates the MediaPlayer instance. Must be called after the main window is loaded.
        /// </summary>
        public void CreateMediaPlayer()
        {
            if (_libVLC == null)
            {
                _logger.Log("LibVLC not initialized. Call InitializeCore first.");
                return;
            }

            if (_mediaPlayer != null) return; // already created

            try
            {
                _mediaPlayer = new MediaPlayer(_libVLC);
                AttachEvents();
            }
            catch (Exception ex)
            {
                _logger.Log($"CRITICAL: MediaPlayer creation failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Returns the player used by the interim video view.
        /// </summary>
        /// <returns>The created player, or null when the engine has not started.</returns>
        public MediaPlayer? GetLibVlcPlayer() => _mediaPlayer;

        private void AttachEvents()
        {
            if (_mediaPlayer == null) return;
            _mediaPlayer.Playing += OnStateChanged;
            _mediaPlayer.Paused += OnStateChanged;
            _mediaPlayer.Stopped += OnStateChanged;
            _mediaPlayer.EndReached += OnStateChanged;
            _mediaPlayer.EncounteredError += OnStateChanged;
        }

        private void DetachEvents()
        {
            if (_mediaPlayer == null) return;
            _mediaPlayer.Playing -= OnStateChanged;
            _mediaPlayer.Paused -= OnStateChanged;
            _mediaPlayer.Stopped -= OnStateChanged;
            _mediaPlayer.EndReached -= OnStateChanged;
            _mediaPlayer.EncounteredError -= OnStateChanged;
        }

        private void OnStateChanged(object? sender, EventArgs e)
        {
            _logger.Log($"LibVLC State Change Detected: {_mediaPlayer?.State}");
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
        }

        public async Task PlayAsync(string filePath, CancellationToken token = default)
        {
            if (_mediaPlayer == null || _libVLC == null) return;

            await _playSemaphore.WaitAsync(token);
            try
            {
                if (token.IsCancellationRequested) return;

                _logger.Log($"PlaybackService.Play: Current media MRL before new play: {_mediaPlayer.Media?.Mrl}");

                var oldMedia = _mediaPlayer.Media;
                var media = await Task.Run(() => new Media(_libVLC, filePath, FromType.FromPath));

                await Task.Run(() =>
                {
                    _mediaPlayer.Media = media;
                    _mediaPlayer.Play();
                });

                media.Dispose();
                if (oldMedia != null)
                {
                    _ = Task.Run(() => oldMedia.Dispose());
                }

                _logger.Log($"PlaybackService: Successfully started {filePath}");
            }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    _logger.Log($"PlaybackService.PlayAsync error: {ex.Message}");
                }
            finally
            {
                _playSemaphore.Release();
            }
        }

        public void TogglePlayPause()
        {
            if (_mediaPlayer == null) return;

            if (_mediaPlayer.State == VLCState.Playing)
                _mediaPlayer.Pause();
            else if (_mediaPlayer.State == VLCState.Paused)
                _mediaPlayer.Play();
        }

        public void Stop() => _mediaPlayer?.Stop();

        public void SetVolume(int volume)
        {
            if (_mediaPlayer != null)
                _mediaPlayer.Volume = volume;
        }

        public long GetTime()
        {
            return _mediaPlayer?.Time ?? 0;
        }

        public void SetTime(long time)
        {
            if (_mediaPlayer != null)
                _mediaPlayer.Time = time;
        }

        public long GetDuration()
        {
            return _mediaPlayer?.Media?.Duration ?? 0;
        }

        public void Dispose()
        {
            DetachEvents();
            _mediaPlayer?.Dispose();
            _libVLC?.Dispose();
            _mediaPlayer = null;
            _libVLC = null;
        }
    }
}