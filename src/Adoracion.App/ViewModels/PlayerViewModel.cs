using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Adoracion.Core;
using Adoracion.Core.Interfaces;
using Adoracion.Core.Localization;
using Adoracion.Core.Media;
using Adoracion.Core.Playback;
using Adoracion.Core.Playlists;
using Adoracion.Core.Scheduling;
using Adoracion.Core.Settings;
using Adoracion.App.Services;

namespace Adoracion.App.ViewModels
{
    /// <summary>
    /// Transport controls for the operator surface.
    /// Depends on the playback port and a scheduler, and does not reference a UI toolkit.
    /// </summary>
    public partial class PlayerViewModel : ObservableObject, IDisposable
    {
        /// <summary>
        /// Gets the lowest volume the playback port accepts.
        /// </summary>
        public const int MinimumVolume = 0;

        /// <summary>
        /// Gets the highest volume the playback port accepts.
        /// </summary>
        public const int MaximumVolume = 100;

        private readonly IPlaybackService _playbackService;
        private readonly IFilePickerService _filePickerService;
        private readonly IUiScheduler _scheduler;
        private readonly IPlaybackClock _clock;
        private readonly PlaylistSession _playlist;
        private readonly Crossfade? _crossfade;
        private readonly AudienceViewModel? _audience;
        private readonly Translations? _translations;
        private readonly ISettingsStore? _settings;
        private readonly LanguageWatch _language;
        private readonly LevelMark[] _cardBars = VisualizerBars.Marks(VisualizerBars.CardCount);
        private readonly EventHandler _playbackStateChangedHandler;
        private bool _isUpdatingFromClock;
        private bool _endOfTrackRaised;
        private bool _wasPlaying;
        private bool _disposed;

        /// <summary>
        /// Creates the transport.
        /// </summary>
        /// <param name="playbackService">The playback port.</param>
        /// <param name="filePickerService">The file picker used by the open command.</param>
        /// <param name="scheduler">Posts clock and playback updates onto the operator thread.</param>
        /// <param name="clock">Ticks while media is playing.</param>
        /// <param name="playlist">The in-memory playlist for transport play and stop.</param>
        /// <param name="crossfade">Restores the volume when stop interrupts a fade. Tests omit it.</param>
        /// <param name="audience">Clears a still when the operator stops. Tests omit it.</param>
        /// <param name="translations">Mini-player tooltips. Tests omit it.</param>
        /// <param name="settings">The store that holds whether the miniature is shown. Tests omit it and leave the miniature on.</param>
        public PlayerViewModel(
            IPlaybackService playbackService,
            IFilePickerService filePickerService,
            IUiScheduler scheduler,
            IPlaybackClock clock,
            PlaylistSession playlist,
            Crossfade? crossfade = null,
            AudienceViewModel? audience = null,
            Translations? translations = null,
            ISettingsStore? settings = null)
        {
            _playbackService = playbackService ?? throw new ArgumentNullException(nameof(playbackService));
            _filePickerService = filePickerService ?? throw new ArgumentNullException(nameof(filePickerService));
            _scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _playlist = playlist ?? throw new ArgumentNullException(nameof(playlist));
            _crossfade = crossfade;
            _audience = audience;
            _translations = translations;
            _settings = settings;
            _language = new LanguageWatch(translations, RefreshMiniPlayerText);
            _showMiniature = settings is null
                || !string.Equals(settings.GetSetting(SettingKeys.ShowMiniature, "true"), "false", StringComparison.OrdinalIgnoreCase);
            if (_settings is not null)
                _settings.SettingChanged += OnSettingChanged;

            _playbackService.SetVolume(_volume);
            _playbackStateChangedHandler = OnPlaybackStateChanged;
            _playbackService.PlaybackStateChanged += _playbackStateChangedHandler;
            _playbackService.MediaEnded += OnMediaEnded;
            _playbackService.VisualizerChanged += OnVisualizerChanged;
            _playlist.NowPlayingChanged += OnNowPlayingChanged;
            PullBars();
        }

        /// <summary>
        /// Gets the playing file name, including its extension. Empty while playback is stopped.
        /// </summary>
        public string NowPlayingTitle => _playlist.NowPlaying?.File.Name ?? string.Empty;

        /// <summary>
        /// Gets the card bars. Each <see cref="LevelMark.Scale"/> is a fraction of the theme height. Silence and stop stay at the short rest height.
        /// </summary>
        public IReadOnlyList<LevelMark> CardBars => _cardBars;

        private bool _showsRemaining = true;

        /// <summary>
        /// Gets the time still to play, in the transport format, with a leading minus.
        /// </summary>
        public string RemainingText => "-" + TimeText.Format(DurationMs - CurrentTimeMs);

        /// <summary>
        /// Gets the time shown on the transport card. The card starts on the time still to play.
        /// </summary>
        public string CardTimeText => _showsRemaining ? RemainingText : CurrentTimeText;

        /// <summary>
        /// Switches the transport card between the time still to play and the time already played.
        /// </summary>
        [RelayCommand]
        private void ToggleCardTime()
        {
            _showsRemaining = !_showsRemaining;
            OnPropertyChanged(nameof(CardTimeText));
        }

        /// <summary>
        /// Gets whether the operator preview is shown large in the library column.
        /// </summary>
        [ObservableProperty]
        private bool _isPreviewExpanded;

        /// <summary>
        /// Gets or sets whether the operator miniature is shown. The playback settings page stores the choice.
        /// </summary>
        [ObservableProperty]
        private bool _showMiniature = true;

        /// <summary>
        /// Gets whether the small transport miniature is on screen.
        /// </summary>
        public bool ShowSmallPreview => ShowMiniature && !IsPreviewExpanded;

        /// <summary>
        /// Gets whether the large preview under the library is on screen.
        /// </summary>
        public bool ShowLargePreview => ShowMiniature && IsPreviewExpanded;

        /// <summary>
        /// Moves the preview between the transport miniature and the library column.
        /// </summary>
        [RelayCommand]
        private void TogglePreview()
        {
            if (!ShowMiniature)
                return;

            IsPreviewExpanded = !IsPreviewExpanded;
        }

        partial void OnIsPreviewExpandedChanged(bool value)
        {
            OnPropertyChanged(nameof(ShowSmallPreview));
            OnPropertyChanged(nameof(ShowLargePreview));
        }

        partial void OnShowMiniatureChanged(bool value)
        {
            if (!value)
                IsPreviewExpanded = false;

            OnPropertyChanged(nameof(ShowSmallPreview));
            OnPropertyChanged(nameof(ShowLargePreview));
        }

        private void OnSettingChanged(object? sender, SettingChangedEventArgs args)
        {
            if (args.Key != SettingKeys.ShowMiniature)
                return;

            var shown = _settings is null
                || !string.Equals(_settings.GetSetting(SettingKeys.ShowMiniature, "true"), "false", StringComparison.OrdinalIgnoreCase);
            _scheduler.Post(() => ShowMiniature = shown);
        }

        /// <summary>
        /// Gets whether the mini player is the window in front. The window code shows and hides the card.
        /// </summary>
        [ObservableProperty]
        private bool _isMiniPlayerOpen;

        /// <summary>
        /// Gets the tooltip for the button that opens the mini player.
        /// </summary>
        public string MiniPlayerTip => Text("Tooltip_MiniPlayer", "Mini player");

        /// <summary>
        /// Gets the tooltip for the button that brings the operator window back.
        /// </summary>
        public string RestoreTip => Text("Tooltip_RestoreWindow", "Operator window");

        /// <summary>
        /// Shows the mini player. Playback is left as it is.
        /// </summary>
        [RelayCommand]
        private void ShowMiniPlayer() => IsMiniPlayerOpen = true;

        /// <summary>
        /// Shows the operator window again. Playback is left as it is.
        /// </summary>
        [RelayCommand]
        private void ShowOperator() => IsMiniPlayerOpen = false;

        /// <summary>
        /// Occurs once when the playhead reaches the end of the current item.
        /// </summary>
        public event EventHandler? EndOfTrack;

        /// <summary>
        /// Starts the selected playlist row. The playlist shows an image itself.
        /// </summary>
        public Func<Task>? StartSelection { get; set; }

        [ObservableProperty]
        private string _mediaPath = string.Empty;

        /// <summary>
        /// Gets whether the playback port is playing.
        /// </summary>
        public bool IsPlaying => _playbackService.IsPlaying;

        private int _volume = 80;
        private int _volumeBeforeMute = 80;

        /// <summary>
        /// Gets or sets whether playback is silenced. Unmute restores the volume from before the mute.
        /// </summary>
        [ObservableProperty]
        private bool _isMuted;

        /// <summary>
        /// Gets whether the volume icon should be the quieter speaker. Mute uses its own icon.
        /// </summary>
        public bool IsQuiet => !IsMuted && Volume < 50;

        /// <summary>
        /// Gets whether the volume icon should be the louder speaker.
        /// </summary>
        public bool IsLoud => !IsMuted && Volume >= 50;

        /// <summary>
        /// Silences playback, or restores the volume from before the mute.
        /// </summary>
        [RelayCommand]
        private void ToggleMute()
        {
            if (IsMuted)
            {
                IsMuted = false;
                Volume = _volumeBeforeMute == 0 ? 80 : _volumeBeforeMute;
            }
            else
            {
                _volumeBeforeMute = Volume == 0 ? 80 : Volume;
                IsMuted = true;
                Volume = 0;
            }
        }

        partial void OnIsMutedChanged(bool value)
        {
            OnPropertyChanged(nameof(IsQuiet));
            OnPropertyChanged(nameof(IsLoud));
        }

        /// <summary>
        /// Gets or sets the volume, clamped to the range the playback port accepts.
        /// </summary>
        public int Volume
        {
            get => _volume;
            set
            {
                var clamped = Math.Clamp(value, MinimumVolume, MaximumVolume);
                if (SetProperty(ref _volume, clamped))
                {
                    _crossfade?.Follow(clamped);
                    _playbackService.SetVolume(clamped);
                    OnPropertyChanged(nameof(IsQuiet));
                    OnPropertyChanged(nameof(IsLoud));
                }
            }
        }

        private long _currentTimeMs;

        /// <summary>
        /// Gets or sets the playhead in milliseconds. A change from the operator seeks.
        /// </summary>
        public long CurrentTimeMs
        {
            get => _currentTimeMs;
            set
            {
                if (SetProperty(ref _currentTimeMs, value))
                {
                    if (!_isUpdatingFromClock)
                        _playbackService.SetTime(value);

                    OnPropertyChanged(nameof(CurrentTimeText));
                    OnPropertyChanged(nameof(RemainingText));
                    OnPropertyChanged(nameof(CardTimeText));
                }
            }
        }

        private long _durationMs;

        /// <summary>
        /// Gets the item length in milliseconds.
        /// </summary>
        public long DurationMs
        {
            get => _durationMs;
            private set
            {
                if (SetProperty(ref _durationMs, value))
                {
                    OnPropertyChanged(nameof(DurationText));
                    OnPropertyChanged(nameof(RemainingText));
                    OnPropertyChanged(nameof(CardTimeText));
                    OnPropertyChanged(nameof(SeekMaximumMs));
                }
            }
        }

        /// <summary>
        /// Gets the largest value the seek bar accepts. It is never zero, so an idle player keeps the thumb at the start.
        /// </summary>
        public long SeekMaximumMs => Math.Max(1, DurationMs);

        /// <summary>
        /// Gets the playhead formatted for the transport.
        /// </summary>
        public string CurrentTimeText => TimeText.Format(CurrentTimeMs);

        /// <summary>
        /// Gets the item length formatted for the transport.
        /// </summary>
        public string DurationText => TimeText.Format(DurationMs);

        /// <summary>
        /// Opens the file picker and starts playback of the chosen file.
        /// </summary>
        [RelayCommand]
        private async Task OpenFileAndPlayAsync()
        {
            var path = await _filePickerService.PickMediaFileAsync();
            if (path == null)
                return;

            MediaPath = path;
            _endOfTrackRaised = false;
            await PlayPathAsync(path, fadeOut: false);
        }

        /// <summary>
        /// Plays or pauses the current item.
        /// </summary>
        [RelayCommand]
        private async Task TogglePlayPauseAsync()
        {
            if (_crossfade is { IsBusy: true })
                return;

            if (!IsPlaying)
            {
                _endOfTrackRaised = false;
                if (IsHeldImage())
                    return;

                if (_playlist.NowPlayingIndex < 0 && _playlist.Items.Count > 0)
                {
                    if (StartSelection is not null)
                    {
                        await StartSelection();
                        OnPropertyChanged(nameof(IsPlaying));
                        return;
                    }

                    var index = _playlist.ResolveTransportPlayIndex();
                    if (index >= 0)
                    {
                        _playlist.BeginPlayback(index);
                        var path = _playlist.NowPlaying?.File.FilePath;
                        if (!string.IsNullOrWhiteSpace(path))
                            await PlayPathAsync(path, fadeOut: false);
                    }

                    OnPropertyChanged(nameof(IsPlaying));
                    return;
                }

                if (_playlist.NowPlayingIndex >= 0 && _crossfade is { IsEnabled: true })
                {
                    _playbackService.SetVolume(0);
                    _playbackService.TogglePlayPause();
                    OnPropertyChanged(nameof(IsPlaying));
                    await _crossfade.FadeInAsync(Volume);
                    return;
                }

                if (_playlist.NowPlayingIndex >= 0)
                    _playbackService.SetVolume(Volume);
            }
            else if (_crossfade is { IsEnabled: true })
            {
                if (!await _crossfade.FadeOutAsync(Volume))
                    return;

                _playbackService.TogglePlayPause();
                _playbackService.SetVolume(0);
                OnPropertyChanged(nameof(IsPlaying));
                return;
            }

            _playbackService.TogglePlayPause();
            OnPropertyChanged(nameof(IsPlaying));
        }

        /// <summary>
        /// Stops playback. Crossfade on fades out first.
        /// </summary>
        [RelayCommand]
        private async Task Stop()
        {
            if (_crossfade is { IsEnabled: true, IsBusy: false } && _playbackService.IsPlaying)
            {
                if (!await _crossfade.FadeOutAsync(Volume))
                    return;
            }
            else
                _crossfade?.Abort();

            _playbackService.Stop();
            _playbackService.SetVolume(Volume);
            _playlist.StopPlayback();
            _audience?.ClearPresentation();
            OnPropertyChanged(nameof(IsPlaying));
        }

        private async Task PlayPathAsync(string path, bool fadeOut)
        {
            if (MediaClassifier.IsImageFile(path))
            {
                if (_playbackService.IsPlaying)
                    _playbackService.Stop();

                _audience?.Show(path);
                return;
            }

            if (_crossfade is null)
            {
                HoldOutgoingVideo(path);
                await _playbackService.PlayAsync(path, CancellationToken.None);
                return;
            }

            await _crossfade.TransitionAsync(path, _playbackService.Volume, fadeOut, () => HoldOutgoingVideo(path));
        }

        private void HoldOutgoingVideo(string path)
        {
            if (MediaClassifier.IsVideoFile(path))
                _audience?.CaptureOutgoingVideo();
        }

        private bool IsHeldImage()
        {
            var file = _playlist.NowPlaying?.File;
            if (file is null || file.IsMissing)
                return false;

            return file.Type == MediaType.Image || MediaClassifier.IsImageFile(file.FilePath);
        }

        private void OnPlaybackStateChanged(object? sender, EventArgs e) =>
            _scheduler.Post(ApplyPlaybackState);

        private void ApplyPlaybackState()
        {
            var playing = _playbackService.IsPlaying;
            OnPropertyChanged(nameof(IsPlaying));
            if (playing && !_wasPlaying)
                _endOfTrackRaised = false;

            _wasPlaying = playing;
            if (playing)
                _clock.Start(OnClockTick);
            else
            {
                _clock.Stop();
                UpdatePlaybackTimes();
            }
        }

        private void OnClockTick() => _scheduler.Post(UpdatePlaybackTimes);

        private void UpdatePlaybackTimes()
        {
            _isUpdatingFromClock = true;
            try
            {
                CurrentTimeMs = _playbackService.GetTime();
                DurationMs = _playbackService.GetDuration();
                if (!_playbackService.IsPlaying || DurationMs <= 0 || CurrentTimeMs <= 0 || CurrentTimeMs < DurationMs || _endOfTrackRaised)
                    return;

                _endOfTrackRaised = true;
                EndOfTrack?.Invoke(this, EventArgs.Empty);
            }
            finally
            {
                _isUpdatingFromClock = false;
            }
        }

        private void OnMediaEnded(object? sender, EventArgs e) =>
            _scheduler.Post(HandleMediaEnded);

        private void HandleMediaEnded()
        {
            if (_endOfTrackRaised)
                return;

            _endOfTrackRaised = true;
            EndOfTrack?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Stops listening to the playback port and the clock.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _language.Dispose();
            if (_settings is not null)
                _settings.SettingChanged -= OnSettingChanged;
            _playbackService.PlaybackStateChanged -= _playbackStateChangedHandler;
            _playbackService.MediaEnded -= OnMediaEnded;
            _playbackService.VisualizerChanged -= OnVisualizerChanged;
            _playlist.NowPlayingChanged -= OnNowPlayingChanged;
            _clock.Stop();
        }

        private void RefreshMiniPlayerText()
        {
            OnPropertyChanged(nameof(MiniPlayerTip));
            OnPropertyChanged(nameof(RestoreTip));
        }

        private string Text(string key, string fallback) => _translations?.GetString(key, fallback) ?? fallback;

        private void OnNowPlayingChanged(object? sender, EventArgs e) =>
            _scheduler.Post(() => OnPropertyChanged(nameof(NowPlayingTitle)));

        private void OnVisualizerChanged(object? sender, EventArgs e) => _scheduler.Post(PullBars);

        private void PullBars()
        {
            var scales = VisualizerBars.Scale(_playbackService.VisualizerLevels, _cardBars.Length);
            for (var index = 0; index < _cardBars.Length; index++)
                _cardBars[index].Scale = scales[index];
        }
    }
}
