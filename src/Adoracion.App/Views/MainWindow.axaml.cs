using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Adoracion.App.Controls;
using Adoracion.App.Input;
using Adoracion.App.Services;
using System;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using Adoracion.App.ViewModels;
using Adoracion.Core.Displays;
using Adoracion.Core.Media;
using Adoracion.Core.Settings;

namespace Adoracion.App.Views
{
    /// <summary>
    /// Code-behind for the main window.
    /// View-layer concerns only: native VideoView wiring and window lifecycle.
    /// File picking is delegated to <see cref="FilePickerService"/> which is
    /// called by the ViewModel command, not directly by this class.
    /// </summary>
    public partial class MainWindow : Window
    {
        // These are injected by App.axaml.cs via Initialize() after construction,
        // keeping the parameterless constructor available for the XAML designer.
        private FilePickerService? _filePickerService;
        private PlaylistViewModel? _playlist;
        private OperatorHotkeys? _hotkeys;
        private SettingsWindow? _settings;
        private Func<SettingsViewModel>? _createSettings;
        private ISettingsStore? _screenSettings;
        private Border? _frame;
        private PlayerViewModel? _player;
        private AudienceViewModel? _audience;
        private AudienceOverlayViewModel? _overlay;
        private VideoFrame? _lastPreviewFrame;
        private const double RestoredWidth = 1100;
        private const double RestoredHeight = 720;

        public MainWindow()
        {
            InitializeComponent();
            DataContextChanged += (_, _) => WatchPlayer();
            AddHandler(KeyDownEvent, OnOperatorKey, RoutingStrategies.Tunnel);
            PositionChanged += (_, _) => UpdateFrame();
            var title = this.FindControl<TitleBar>("TitleBar");
            if (title is not null)
            {
                title.MinimizeCommand = new WindowCommand(() => WindowState = WindowState.Minimized);
                title.MaximizeCommand = new WindowCommand(ToggleWorkArea);
                title.CloseCommand = new WindowCommand(Close);
                title.OpenSettingsCommand = new WindowCommand(OpenSettings);
                title.ScreenChosen += OnScreenChosen;
            }
        }

        /// <summary>
        /// Follows the saved audience screen. A new choice in the title bar is stored, and a stored choice updates the picker.
        /// </summary>
        /// <param name="settings">The store that holds <see cref="SettingKeys.SelectedScreen"/>.</param>
        public void UseScreenSelection(ISettingsStore settings)
        {
            if (_screenSettings is not null)
                _screenSettings.SettingChanged -= OnScreenSettingChanged;

            _screenSettings = settings ?? throw new ArgumentNullException(nameof(settings));
            _screenSettings.SettingChanged += OnScreenSettingChanged;
            ShowSavedScreen();
        }

        /// <summary>
        /// Gets the operator preview that paints frames from the active engine.
        /// </summary>
        public VideoSurface? Preview => VisiblePreview();

        /// <summary>
        /// Paints a video frame on the preview that is on screen, and keeps it for the next size change.
        /// </summary>
        /// <param name="frame">The BGRA frame from the engine.</param>
        public void ShowPreviewFrame(VideoFrame frame)
        {
            ArgumentNullException.ThrowIfNull(frame);
            _lastPreviewFrame = frame;
            Preview?.PresentPreview(frame);
        }

        /// <summary>
        /// Makes the operator miniature show the same picture as the audience window.
        /// </summary>
        /// <param name="audience">The audience state.</param>
        public void MatchAudience(AudienceViewModel audience)
        {
            _audience = audience ?? throw new ArgumentNullException(nameof(audience));
            if (!string.IsNullOrWhiteSpace(audience.MiniaturePath) || !audience.IsVideoVisible)
                _lastPreviewFrame = null;

            PaintPreview();
            Dispatcher.UIThread.Post(RepaintPreview, DispatcherPriority.Loaded);
        }

        /// <summary>
        /// Follows the audience idle wallpaper and verse, so the miniature shows them while nothing is playing.
        /// </summary>
        /// <param name="overlay">The audience overlay.</param>
        public void UseOverlay(AudienceOverlayViewModel overlay)
        {
            if (_overlay is not null)
                _overlay.PropertyChanged -= OnOverlayChanged;

            _overlay = overlay ?? throw new ArgumentNullException(nameof(overlay));
            _overlay.PropertyChanged += OnOverlayChanged;
            PaintPreview();
            Dispatcher.UIThread.Post(RepaintPreview, DispatcherPriority.Loaded);
        }

        private void WatchPlayer()
        {
            if (_player is not null)
                _player.PropertyChanged -= OnPlayerChanged;

            _player = DataContext as PlayerViewModel;
            if (_player is not null)
                _player.PropertyChanged += OnPlayerChanged;
        }

        private void OnPlayerChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is not (nameof(PlayerViewModel.IsPreviewExpanded) or nameof(PlayerViewModel.ShowMiniature)))
                return;

            // The large preview is measured after the expanded flag reaches the theme.
            Dispatcher.UIThread.Post(RepaintPreview, DispatcherPriority.Loaded);
        }

        private void RepaintPreview()
        {
            UpdateLayout();
            PaintPreview();
        }

        private void OnOverlayChanged(object? sender, PropertyChangedEventArgs e) => PaintPreview();

        private void PaintPreview()
        {
            if (_player is { ShowMiniature: false })
                return;

            var preview = Preview;
            if (preview is null)
                return;

            var host = preview.FindAncestorOfType<Border>();
            var still = _audience?.MiniaturePath;
            if (!string.IsNullOrWhiteSpace(still))
            {
                HideIdle(host);
                preview.ShowStill(still);
                return;
            }

            if (_lastPreviewFrame is not null && (_audience is null || _audience.IsVideoVisible))
            {
                HideIdle(host);
                preview.ClearStill();
                preview.PresentPreview(_lastPreviewFrame);
                return;
            }

            if (_audience?.IsVideoVisible == true)
            {
                HideIdle(host);
                preview.ClearStill();
                return;
            }

            preview.Clear();
            if (_audience is null || !_audience.CoversIdle)
                ShowIdle(host);
            else
                HideIdle(host);
        }

        private void ShowIdle(Border? host)
        {
            if (host is null || _overlay is null)
                return;

            var idle = host.GetVisualDescendants().OfType<ImageViewer>().FirstOrDefault();
            var caption = host.GetVisualDescendants().OfType<AudienceCaption>().FirstOrDefault();
            var width = host.Bounds.Width > 0 ? host.Bounds.Width : 120;
            var height = host.Bounds.Height > 0 ? host.Bounds.Height : 65;
            if (idle is not null)
            {
                if (_overlay.BackgroundPath is { Length: > 0 } path)
                {
                    var scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
                    idle.SetImage(path, Math.Max(1, (int)Math.Round(width * scale)));
                    idle.IsVisible = idle.DecodedWidth > 0;
                }
                else
                {
                    idle.Clear();
                    idle.IsVisible = false;
                }
            }

            if (caption is null)
                return;

            // The miniature is a small copy of the audience frame, so the verse uses the same placement at that size.
            var place = AudienceTextPlacement.For(_overlay.Position, width, height);
            var textScale = height / 600d;
            caption.Text = _overlay.Text;
            caption.FontSize = Math.Max(7, _overlay.FontSize * textScale);
            caption.MaxLineWidth = Math.Max(1, width - place.Left - place.Right);
            caption.CaptionColor = _overlay.TextColor;
            caption.TextAlpha = _overlay.TextAlpha;
            caption.ShowBorder = _overlay.Border;
            caption.LineAlignment = _overlay.Position switch
            {
                "TopLeft" or "CenterLeft" or "BottomLeft" => Avalonia.Media.TextAlignment.Left,
                "TopRight" or "CenterRight" or "BottomRight" => Avalonia.Media.TextAlignment.Right,
                _ => Avalonia.Media.TextAlignment.Center
            };
            caption.HorizontalAlignment = place.Horizontal switch
            {
                "Left" => Avalonia.Layout.HorizontalAlignment.Left,
                "Right" => Avalonia.Layout.HorizontalAlignment.Right,
                _ => Avalonia.Layout.HorizontalAlignment.Center
            };
            caption.VerticalAlignment = place.Vertical switch
            {
                "Top" => Avalonia.Layout.VerticalAlignment.Top,
                "Bottom" => Avalonia.Layout.VerticalAlignment.Bottom,
                _ => Avalonia.Layout.VerticalAlignment.Center
            };
            caption.Margin = new Thickness(place.Left, place.Top, place.Right, place.Bottom);
            caption.ShowShadow = _overlay.Shadow;
            caption.ShadowColor = _overlay.ShadowColor;
            caption.ShadowBlur = _overlay.ShadowBlur * textScale;
            caption.ShadowDepth = _overlay.ShadowDepth * textScale;
            caption.ShadowOpacity = _overlay.ShadowOpacity;
            caption.IsVisible = true;
        }

        private static void HideIdle(Border? host)
        {
            if (host is null)
                return;

            var idle = host.GetVisualDescendants().OfType<ImageViewer>().FirstOrDefault();
            if (idle is not null)
            {
                idle.Clear();
                idle.IsVisible = false;
            }

            var caption = host.GetVisualDescendants().OfType<AudienceCaption>().FirstOrDefault();
            if (caption is not null)
                caption.IsVisible = false;
        }

        private VideoSurface? VisiblePreview()
        {
            var surfaces = this.GetVisualDescendants().OfType<VideoSurface>().ToList();
            return surfaces.FirstOrDefault(surface => surface.IsEffectivelyVisible) ?? surfaces.FirstOrDefault();
        }

        /// <summary>
        /// Connects previous and next on the transport to the playlist.
        /// </summary>
        /// <param name="playlist">The playlist panel.</param>
        public void WirePlaylist(PlaylistViewModel playlist)
        {
            _playlist = playlist ?? throw new ArgumentNullException(nameof(playlist));
            var transport = this.FindControl<TransportBar>("Transport");
            if (transport is null)
                return;

            transport.PreviousCommand = playlist.PlayPreviousCommand;
            transport.NextCommand = playlist.PlayNextCommand;
        }

        /// <summary>
        /// Runs the same shortcuts as the audience window.
        /// </summary>
        /// <param name="hotkeys">Play, seek, volume, save, open, and library search.</param>
        public void UseHotkeys(OperatorHotkeys hotkeys) =>
            _hotkeys = hotkeys ?? throw new ArgumentNullException(nameof(hotkeys));

        /// <summary>
        /// Gets whether the library search box has the keyboard.
        /// </summary>
        public bool LibrarySearchHasFocus => Library?.SearchHasFocus == true;

        /// <summary>
        /// Brings this window forward and moves the keyboard to the library search box.
        /// </summary>
        public void FocusLibrarySearch()
        {
            Activate();
            Library?.FocusSearch();
        }

        /// <summary>
        /// Moves the keyboard off the library search box.
        /// </summary>
        public void ClearLibrarySearchFocus() => Library?.ClearSearchFocus();

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
            // Property-element x:Name values stay in the namescope. Copy them onto the fields App uses.
            Library = this.FindControl<LibraryView>("Library");
            Playlist = this.FindControl<PlaylistView>("Playlist");
            Transport = this.FindControl<TransportBar>("Transport");
            TitleBar = this.FindControl<TitleBar>("TitleBar");
            _frame = this.FindControl<Border>("WindowFrame");
        }

        /// <summary>
        /// Supplies the settings view model, including the saved language.
        /// </summary>
        /// <param name="create">Builds the settings view model.</param>
        public void UseSettings(Func<SettingsViewModel> create) => _createSettings = create;

        private void OnOperatorKey(object? sender, KeyEventArgs e) => WindowHotkey.Handle(e, _hotkeys);

        /// <summary>
        /// Called from the composition root to inject the file picker.
        /// </summary>
        /// <param name="filePickerService">The picker that receives this window after it loads.</param>
        public void Initialize(FilePickerService filePickerService)
        {
            _filePickerService = filePickerService;
        }

        protected override void OnLoaded(RoutedEventArgs e)
        {
            base.OnLoaded(e);

            // Give FilePickerService the window reference it needs
            _filePickerService?.Initialize(this);
            var title = this.FindControl<TitleBar>("TitleBar");
            if (title is not null)
            {
                title.Screens = new AvaloniaDisplayLayout(Screens).Screens;
                ShowSavedScreen();
            }

            // Overlay and audience are attached before the window is shown, so the idle miniature is painted once the template exists.
            PaintPreview();
            Dispatcher.UIThread.Post(RepaintPreview, DispatcherPriority.Loaded);
        }

        private void OnScreenChosen(object? sender, EventArgs e)
        {
            if (_screenSettings is null || sender is not TitleBar title || title.SelectedScreen is not DisplayScreen screen)
                return;

            _screenSettings.SetSetting(SettingKeys.SelectedScreen, screen.Id);
        }

        private void OnScreenSettingChanged(object? sender, SettingChangedEventArgs args)
        {
            if (args.Key != SettingKeys.SelectedScreen)
                return;

            if (Dispatcher.UIThread.CheckAccess())
                ShowSavedScreen();
            else
                Dispatcher.UIThread.Post(ShowSavedScreen);
        }

        private void ShowSavedScreen()
        {
            var title = this.FindControl<TitleBar>("TitleBar");
            if (title is null || _screenSettings is null)
                return;

            var screens = title.Screens?.OfType<DisplayScreen>().ToList();
            if (screens is null || screens.Count == 0)
                return;

            var saved = _screenSettings.GetSetting(SettingKeys.SelectedScreen, string.Empty);
            var choice = DisplayPlacement.Select(screens, string.IsNullOrEmpty(saved) ? null : saved);
            var match = screens.FirstOrDefault(screen => screen.Id == choice.AudienceId);
            if (match is null || title.SelectedScreen?.Id == match.Id)
                return;

            title.SelectedScreen = match;
        }

        private void ToggleWorkArea()
        {
            var area = WorkArea();
            if (area is not { } work)
                return;

            if (WindowState != WindowState.Normal)
                WindowState = WindowState.Normal;

            var scaling = DesktopScaling;
            var target = WindowPlacement.Fills(this, work)
                ? DisplayPlacement.Centered(work, (int)(RestoredWidth * scaling), (int)(RestoredHeight * scaling))
                : work;
            WindowPlacement.MoveTo(this, target);
            UpdateFrame();
        }

        private ScreenRect? WorkArea()
        {
            if (!IsInitialized)
                return null;

            var layout = new AvaloniaDisplayLayout(Screens);
            var screen = layout.Screens.FirstOrDefault(candidate =>
                Position.X >= candidate.X && Position.X < candidate.X + candidate.Width &&
                Position.Y >= candidate.Y && Position.Y < candidate.Y + candidate.Height)
                ?? layout.Screens.FirstOrDefault();
            return screen is null ? null : DisplayPlacement.Maximize(screen);
        }

        private void UpdateFrame()
        {
            if (_frame is null)
                return;

            var filled = WorkArea() is not { } work || WindowPlacement.Fills(this, work);
            _frame.Classes.Set("windowed", !filled);
        }

        /// <inheritdoc />
        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == WidthProperty || change.Property == HeightProperty || change.Property == WindowStateProperty)
                UpdateFrame();
        }

        /// <summary>
        /// Opens Settings on the media folders page. A window that is already open is focused and moved to that page.
        /// </summary>
        public void OpenFolderSettings() => OpenSettings("folders");

        private void OpenSettings() => OpenSettings(pageId: null);

        private void OpenSettings(string? pageId)
        {
            if (_settings is null)
            {
                _settings = new SettingsWindow
                {
                    DataContext = _createSettings?.Invoke() ?? new SettingsViewModel()
                };
                _settings.Closed += (_, _) => _settings = null;
                _settings.Show(this);
            }
            else
            {
                _settings.Activate();
            }

            if (pageId is not null && _settings.DataContext is SettingsViewModel settings)
                settings.ShowPage(pageId);
        }

        private sealed class WindowCommand : ICommand
        {
            private readonly Action _run;

            public WindowCommand(Action run) => _run = run;

            public event EventHandler? CanExecuteChanged
            {
                add { }
                remove { }
            }

            public bool CanExecute(object? parameter) => true;

            public void Execute(object? parameter) => _run();
        }
    }
}