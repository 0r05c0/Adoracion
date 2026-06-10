using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using Adoracion.Core.Interfaces;
using Adoracion.App.Services;
using Avalonia.Threading;

namespace Adoracion.App.ViewModels
{
    /// <summary>
    /// ViewModel for the media player.
    /// Depends only on Core interfaces and the App-layer IFilePickerService —
    /// it contains no references to LibVLCSharp or any other infrastructure type.
    /// </summary>
    public partial class PlayerViewModel : ObservableObject, IDisposable
    {
        private readonly IPlaybackService _playbackService;
        private readonly IFilePickerService _filePickerService;
        private readonly System.Timers.Timer _positionTimer;
        private readonly EventHandler _playbackStateChangedHandler;
        private bool _isUpdatingFromTimer;
        private bool _disposed;

        public PlayerViewModel(IPlaybackService playbackService, IFilePickerService filePickerService)
        {
            _playbackService  = playbackService  ?? throw new ArgumentNullException(nameof(playbackService));
            _filePickerService = filePickerService ?? throw new ArgumentNullException(nameof(filePickerService));

            // Set initial volume on the service
            _playbackService.SetVolume(_volume);

            // Use System.Timers.Timer (not Avalonia-specific) for position polling.
            // Elapsed fires on a thread-pool thread; we marshal to UI in the handler.
            _positionTimer = new System.Timers.Timer(250) { AutoReset = true };
            _positionTimer.Elapsed += OnPositionTimerElapsed;

            // Store handler reference for clean unsubscription in Dispose()
            _playbackStateChangedHandler = OnPlaybackStateChanged;
            _playbackService.PlaybackStateChanged += _playbackStateChangedHandler;
        }

        // ─── Bindable Properties ────────────────────────────────────────────

        [ObservableProperty]
        private string _mediaPath = string.Empty;

        public bool IsPlaying => _playbackService.IsPlaying;

        private int _volume = 80;
        public int Volume
        {
            get => _volume;
            set
            {
                if (SetProperty(ref _volume, value))
                    _playbackService.SetVolume(value);
            }
        }

        private long _currentTimeMs;
        public long CurrentTimeMs
        {
            get => _currentTimeMs;
            set
            {
                if (SetProperty(ref _currentTimeMs, value))
                {
                    // Only seek when the change originates from the user, not the timer
                    if (!_isUpdatingFromTimer)
                        _playbackService.SetTime(value);

                    OnPropertyChanged(nameof(CurrentTimeText));
                }
            }
        }

        private long _durationMs;
        public long DurationMs
        {
            get => _durationMs;
            private set
            {
                if (SetProperty(ref _durationMs, value))
                    OnPropertyChanged(nameof(DurationText));
            }
        }

        public string CurrentTimeText => FormatTime(CurrentTimeMs);
        public string DurationText    => FormatTime(DurationMs);

        // ─── Commands ───────────────────────────────────────────────────────

        /// <summary>
        /// Opens the platform file picker (via IFilePickerService) and starts playback.
        /// The ViewModel does not know how the dialog is shown — that is the service's concern.
        /// </summary>
        [RelayCommand]
        private async Task OpenFileAndPlayAsync()
        {
            var path = await _filePickerService.PickMediaFileAsync();
            if (path == null) return;
            MediaPath = path;
            await _playbackService.PlayAsync(path, CancellationToken.None);
        }

        [RelayCommand]
        private void TogglePlayPause()
        {
            _playbackService.TogglePlayPause();
            OnPropertyChanged(nameof(IsPlaying));
        }

        [RelayCommand]
        private void Stop()
        {
            _playbackService.Stop();
            OnPropertyChanged(nameof(IsPlaying));
        }

        // ─── Private Helpers ────────────────────────────────────────────────

        /// <summary>
        /// Called on a background thread by IPlaybackService. Marshals to UI thread.
        /// </summary>
        private void OnPlaybackStateChanged(object? sender, EventArgs e)
        {
            Dispatcher.UIThread.Post(() =>
            {
                OnPropertyChanged(nameof(IsPlaying));

                if (_playbackService.IsPlaying)
                    _positionTimer.Start();
                else
                {
                    _positionTimer.Stop();
                    UpdatePlaybackTimes();
                }
            });
        }

        /// <summary>
        /// Fires on a thread-pool thread every 250 ms while playing.
        /// Marshals position update to the UI thread.
        /// </summary>
        private void OnPositionTimerElapsed(object? sender, ElapsedEventArgs e)
        {
            if (!_playbackService.IsPlaying)
            {
                _positionTimer.Stop();
                return;
            }
            Dispatcher.UIThread.Post(UpdatePlaybackTimes);
        }

        private void UpdatePlaybackTimes()
        {
            _isUpdatingFromTimer = true;
            try
            {
                CurrentTimeMs = _playbackService.GetTime();
                DurationMs    = _playbackService.GetDuration();
            }
            finally
            {
                _isUpdatingFromTimer = false;
            }
        }

        private static string FormatTime(long ms)
        {
            if (ms < 0) ms = 0;
            var t = TimeSpan.FromMilliseconds(ms);
            return t.Hours > 0
                ? t.ToString(@"hh\:mm\:ss")
                : t.ToString(@"mm\:ss");
        }

        // ─── IDisposable ────────────────────────────────────────────────────

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _playbackService.PlaybackStateChanged -= _playbackStateChangedHandler;
            _positionTimer.Elapsed -= OnPositionTimerElapsed;
            _positionTimer.Stop();
            _positionTimer.Dispose();
        }
    }
}