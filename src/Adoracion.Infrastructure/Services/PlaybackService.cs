using LibVLCSharp.Shared; // Ensure Core is initialized
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Adoracion.Core.Interfaces;
using Adoracion.Infrastructure.Engines;

namespace Adoracion.Infrastructure.Services
{
    /// <summary>
    /// Concrete implementation of <see cref="IPlaybackService"/> using LibVLCSharp.
    /// This class is registered as a singleton in the DI container.
    /// </summary>
    public sealed class PlaybackService : IPlaybackService, Adoracion.Core.Media.IDurationProbe
    {
        private LibVLC? _libVLC;
        private MediaPlayer? _mediaPlayer;
        private readonly SemaphoreSlim _playSemaphore = new(1, 1);
        private readonly ILoggingService _logger;
        private MediaPlayer.LibVLCVideoFormatCb? _formatCallback;
        private MediaPlayer.LibVLCVideoLockCb? _lockCallback;
        private MediaPlayer.LibVLCVideoDisplayCb? _displayCallback;
        private MediaPlayer.LibVLCVideoCleanupCb? _cleanupCallback;
        private byte[]? _frameBuffer;
        private GCHandle _frameHandle;
        private int _frameWidth;
        private int _frameHeight;
        private int _framePitch;
        private int _pictureWidth;
        private int _pictureHeight;
        private readonly LevelFeed _levels = new();
        private readonly object _meterGate = new();
        private PcmSpeaker? _speaker;
        private volatile int _speakerVolume = 100;
        private short[]? _meterPcm;
        private bool _meterStop;
        private Thread? _meterThread;

        /// <summary>
        /// Gets the four-character format passed to LibVLC. The memory audio output delivers signed 16-bit native PCM at <see cref="AudioRate"/> hertz and <see cref="AudioChannels"/> channels.
        /// </summary>
        internal const string AudioFormat = "S16N";

        /// <summary>Gets the sample rate the callback and the speakers share.</summary>
        internal const uint AudioRate = 44100;

        /// <summary>Gets the channel count the callback and the speakers share.</summary>
        internal const uint AudioChannels = 2;
        private MediaPlayer.LibVLCAudioPlayCb? _audioPlay;
        private MediaPlayer.LibVLCAudioPauseCb? _audioPause;
        private MediaPlayer.LibVLCAudioResumeCb? _audioResume;
        private MediaPlayer.LibVLCAudioFlushCb? _audioFlush;
        private MediaPlayer.LibVLCAudioDrainCb? _audioDrain;

        public bool IsPlaying => _mediaPlayer?.IsPlaying ?? false;

        public event EventHandler? PlaybackStateChanged;

        /// <summary>
        /// Occurs when LibVLC reaches the end of the current media item.
        /// </summary>
        public event EventHandler? MediaEnded;

        /// <summary>Gets the levels copied from the audio callback. Pause and stop clear them.</summary>
        public IReadOnlyList<double> VisualizerLevels => _levels.Levels;

        /// <summary>Occurs when <see cref="VisualizerLevels"/> changes.</summary>
        public event EventHandler? VisualizerChanged
        {
            add => _levels.Changed += value;
            remove => _levels.Changed -= value;
        }

        /// <summary>
        /// Occurs when a video callback copies a BGRA frame.
        /// </summary>
        public event EventHandler<Adoracion.Core.Media.VideoFrame>? FrameReady;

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

            string? directory = null;
            try
            {
                // Linux rejects a directory argument. Windows keeps the package beside the app.
                if (OperatingSystem.IsWindows())
                {
                    directory = LibVlcLibrary.FindWindowsDirectory(AppContext.BaseDirectory);
                    if (directory is null || !LibVlcLibrary.PrepareWindows(directory))
                    {
                        _logger.Log("LibVLC libraries were not found beside the app.");
                        return;
                    }

                    _logger.Log("Loading LibVLC from " + directory + ".");
                    LibVLCSharp.Shared.Core.Initialize(directory);
                }
                else
                {
                    // LibVLCSharp imports "libvlc". Distributions ship the runtime as libvlc.so.5.
                    if (!LibVlcLibrary.PrepareLinux())
                    {
                        _logger.Log("LibVLC libraries were not found on this system.");
                        return;
                    }

                    LibVLCSharp.Shared.Core.Initialize();
                }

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
                var where = directory is null ? string.Empty : " (" + directory + ")";
                _logger.Log($"CRITICAL: LibVLC core initialization failed{where}: {ex.Message}");
            }
        }

        /// <summary>
        /// Creates the MediaPlayer instance. Must be called after the main window is loaded.
        /// </summary>
        public void CreateMediaPlayer()
        {
            if (_libVLC == null)
            {
                _logger.Log("LibVLC player was not created.");
                return;
            }

            if (_mediaPlayer != null) return; // already created

            try
            {
                _mediaPlayer = new MediaPlayer(_libVLC);
                AttachEvents();
                EnableFrameCallbacks();
                EnableLevelTap();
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

        /// <summary>
        /// Asks LibVLC to deliver BGRA frames through <see cref="FrameReady"/> instead of a video view.
        /// </summary>
        public void EnableFrameCallbacks()
        {
            if (_mediaPlayer is null)
                return;

            _formatCallback = OnVideoFormat;
            _cleanupCallback = OnVideoCleanup;
            _lockCallback = OnVideoLock;
            _displayCallback = OnVideoDisplay;
            _mediaPlayer.SetVideoFormatCallbacks(_formatCallback, _cleanupCallback);
            _mediaPlayer.SetVideoCallbacks(_lockCallback, null, _displayCallback);
        }

        /// <summary>
        /// Copies PCM from LibVLC and writes that same PCM to the speakers.
        /// The callback is not installed when no speaker can be opened, because a listen-only callback replaces LibVLC's output and would silence playback.
        /// </summary>
        private void EnableLevelTap()
        {
            if (_mediaPlayer is null)
                return;

            if (!PcmSpeaker.TryOpen((int)AudioRate, (int)AudioChannels, out var speaker) || speaker is null)
                return;

            _speaker = speaker;
            _audioPlay = OnAudioPlay;
            _audioPause = OnAudioPause;
            _audioResume = OnAudioResume;
            _audioFlush = OnAudioFlush;
            _audioDrain = OnAudioDrain;
            // Rate and channel count are honored. The memory output still delivers S16N, so the speakers use that layout.
            _mediaPlayer.SetAudioFormat(AudioFormat, AudioRate, AudioChannels);
            _mediaPlayer.SetAudioCallbacks(_audioPlay, _audioPause, _audioResume, _audioFlush, _audioDrain);
            _mediaPlayer.Volume = 100;
            StartMeter();
        }

        private void OnAudioPlay(IntPtr data, IntPtr samples, uint count, long pts)
        {
            try
            {
                if (samples == IntPtr.Zero || count == 0)
                    return;

                var frames = (int)count;
                var channels = (int)AudioChannels;
                if (frames <= 0 || channels <= 0)
                    return;

                var sampleCount = frames * channels;
                var pcm = new short[sampleCount];
                Marshal.Copy(samples, pcm, 0, sampleCount);
                // A cached chunk can be longer than a second. The meter keeps a prefix, and the speakers get the whole buffer.
                QueueMeter(pcm);
                AudioMeter.ApplyVolume(pcm, _speakerVolume);
                _speaker?.Write(pcm);
            }
            catch (Exception)
            {
                // The callback is on LibVLC's audio thread. A meter failure must not take the player down.
            }
        }

        private void OnAudioPause(IntPtr data, long pts)
        {
            _speaker?.Pause();
            _levels.Clear();
        }

        private void OnAudioResume(IntPtr data, long pts) => _speaker?.Resume();

        private void OnAudioFlush(IntPtr data, long pts)
        {
            _speaker?.Flush();
            _levels.Clear();
        }

        private void OnAudioDrain(IntPtr data)
        {
        }

        // The spectrum stays off LibVLC's audio thread. Measuring there holds the next block, and a late block is dropped.
        private void StartMeter()
        {
            _meterStop = false;
            _meterThread = new Thread(MeterLoop)
            {
                IsBackground = true,
                Name = "Adoracion audio meter"
            };
            _meterThread.Start();
        }

        private void QueueMeter(ReadOnlySpan<short> pcm)
        {
            var length = Math.Min(pcm.Length, 4096 * (int)AudioChannels);
            if (length <= 0)
                return;

            var copy = new short[length];
            pcm[..length].CopyTo(copy);
            lock (_meterGate)
            {
                if (_meterStop)
                    return;

                _meterPcm = copy;
                Monitor.Pulse(_meterGate);
            }
        }

        private void MeterLoop()
        {
            while (true)
            {
                short[]? pcm;
                lock (_meterGate)
                {
                    while (_meterPcm is null && !_meterStop)
                        Monitor.Wait(_meterGate);

                    if (_meterStop && _meterPcm is null)
                        return;

                    pcm = _meterPcm;
                    _meterPcm = null;
                }

                if (pcm is null)
                    continue;

                try
                {
                    var floats = AudioMeter.FromSigned16(pcm);
                    _levels.Publish(AudioMeter.Measure(floats, (int)AudioChannels, (int)AudioRate));
                }
                catch (Exception)
                {
                    // The meter thread is outside the player. A bad block leaves the speakers running.
                }
            }
        }

        private void StopMeter()
        {
            lock (_meterGate)
            {
                _meterStop = true;
                _meterPcm = null;
                Monitor.PulseAll(_meterGate);
            }

            _meterThread?.Join(TimeSpan.FromSeconds(1));
            _meterThread = null;
        }

        private void AttachEvents()
        {
            if (_mediaPlayer == null) return;
            _mediaPlayer.Playing += OnStateChanged;
            _mediaPlayer.Paused += OnStateChanged;
            _mediaPlayer.Stopped += OnStateChanged;
            _mediaPlayer.EndReached += OnEndReached;
            _mediaPlayer.EncounteredError += OnStateChanged;
        }

        private void DetachEvents()
        {
            if (_mediaPlayer == null) return;
            _mediaPlayer.Playing -= OnStateChanged;
            _mediaPlayer.Paused -= OnStateChanged;
            _mediaPlayer.Stopped -= OnStateChanged;
            _mediaPlayer.EndReached -= OnEndReached;
            _mediaPlayer.EncounteredError -= OnStateChanged;
        }

        private void OnStateChanged(object? sender, EventArgs e)
        {
            _logger.Log($"LibVLC State Change Detected: {_mediaPlayer?.State}");
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
        }

        private void OnEndReached(object? sender, EventArgs e)
        {
            _logger.Log($"LibVLC State Change Detected: {_mediaPlayer?.State}");
            PlaybackStateChanged?.Invoke(this, EventArgs.Empty);
            MediaEnded?.Invoke(this, EventArgs.Empty);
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
                _pictureWidth = 0;
                _pictureHeight = 0;
                var media = await Task.Run(() => new Media(_libVLC, filePath, FromType.FromPath));
                try
                {
                    await media.Parse(MediaParseOptions.ParseLocal, cancellationToken: token);
                    RememberPicture(media);
                }
                catch (OperationCanceledException)
                {
                    media.Dispose();
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.Log($"PlaybackService parse: {ex.Message}");
                }

                await Task.Run(() =>
                {
                    _mediaPlayer.Media = media;
                    // LibVLC does not call OnAudioResume when replacing a paused item, so waveOut would stay paused.
                    _speaker?.Flush();
                    _speaker?.Resume();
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
            {
                _mediaPlayer.Pause();
                _levels.Clear();
            }
            else if (_mediaPlayer.State == VLCState.Paused)
                _mediaPlayer.Play();
        }

        public void Stop()
        {
            _mediaPlayer?.Stop();
            _speaker?.Flush();
            _speaker?.Resume();
            _levels.Clear();
        }

        public void SetVolume(int volume)
        {
            _speakerVolume = Math.Clamp(volume, 0, 100);
            if (_mediaPlayer == null)
                return;

            // The memory output cubes this value before the callback. Full scale keeps the single linear gain in the speaker copy. Without a speaker, LibVLC's own output uses the slider.
            _mediaPlayer.Volume = _speaker is null ? _speakerVolume : 100;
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

        /// <summary>
        /// Reads the duration when LibVLC is already initialized.
        /// </summary>
        /// <param name="path">The media file.</param>
        /// <param name="cancellationToken">Cancels the read.</param>
        /// <returns>The duration in milliseconds, or null.</returns>
        public async Task<long?> TryGetDurationAsync(string path, CancellationToken cancellationToken = default)
        {
            if (_libVLC is null || string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return null;

            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var media = new Media(_libVLC, path, FromType.FromPath);
                await media.Parse(MediaParseOptions.ParseLocal, cancellationToken: cancellationToken);
                return media.Duration > 0 ? media.Duration : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public void Dispose()
        {
            DetachEvents();
            _mediaPlayer?.Dispose();
            _libVLC?.Dispose();
            _mediaPlayer = null;
            _libVLC = null;
            StopMeter();
            _speaker?.Dispose();
            _speaker = null;
            _levels.Clear();
            if (_frameHandle.IsAllocated)
                _frameHandle.Free();
        }

        private uint OnVideoFormat(ref IntPtr opaque, IntPtr chroma, ref uint width, ref uint height, ref uint pitches, ref uint lines)
        {
            System.Runtime.InteropServices.Marshal.Copy(System.Text.Encoding.ASCII.GetBytes("RV32"), 0, chroma, 4);
            pitches = width * 4;
            lines = height;
            _frameWidth = (int)width;
            _frameHeight = (int)height;
            _framePitch = (int)pitches;
            if (_frameHandle.IsAllocated)
                _frameHandle.Free();

            _frameBuffer = new byte[_framePitch * _frameHeight];
            _frameHandle = GCHandle.Alloc(_frameBuffer, GCHandleType.Pinned);
            return 1;
        }

        private void OnVideoCleanup(ref IntPtr opaque)
        {
            if (_frameHandle.IsAllocated)
                _frameHandle.Free();
            _frameBuffer = null;
        }

        private IntPtr OnVideoLock(IntPtr opaque, IntPtr planes)
        {
            if (_frameHandle.IsAllocated)
                System.Runtime.InteropServices.Marshal.WriteIntPtr(planes, _frameHandle.AddrOfPinnedObject());

            return _frameHandle.IsAllocated ? _frameHandle.AddrOfPinnedObject() : IntPtr.Zero;
        }

        private void OnVideoDisplay(IntPtr opaque, IntPtr picture)
        {
            if (_frameBuffer is null || _frameWidth <= 0 || _frameHeight <= 0 || _framePitch <= 0)
                return;

            // LibVLC's callback size includes decoder padding. The track size is the picture.
            var (width, height) = Adoracion.Core.Media.VideoPadding.Visible(_frameWidth, _frameHeight, _pictureWidth, _pictureHeight);
            var bytes = _framePitch * height;
            if (bytes <= 0 || bytes > _frameBuffer.Length)
                return;

            var copy = new byte[bytes];
            Buffer.BlockCopy(_frameBuffer, 0, copy, 0, bytes);
            FrameReady?.Invoke(this, new Adoracion.Core.Media.VideoFrame(width, height, _framePitch, copy));
        }

        private void RememberPicture(Media media)
        {
            foreach (var track in media.Tracks)
            {
                if (track.TrackType != TrackType.Video)
                    continue;

                var video = track.Data.Video;
                if (video.Width == 0 || video.Height == 0)
                    continue;

                _pictureWidth = (int)video.Width;
                _pictureHeight = (int)video.Height;
                return;
            }
        }
    }
}