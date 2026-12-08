using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Adoracion.App.Controls;
using Adoracion.App.Services;
using System;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using Adoracion.App.ViewModels;
using Adoracion.Core.Displays;
using Adoracion.Core.Input;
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
        private PlaylistFileViewModel? _playlistFiles;
        private SettingsWindow? _settings;
        private Func<SettingsViewModel>? _createSettings;
        private ISettingsStore? _screenSettings;
        private Border? _frame;
        private const double RestoredWidth = 1100;
        private const double RestoredHeight = 720;

        public MainWindow()
        {
            InitializeComponent();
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
        public VideoSurface? Preview => this.GetVisualDescendants().OfType<VideoSurface>().FirstOrDefault();

        /// <summary>
        /// Makes the operator miniature show the same picture as the audience window.
        /// </summary>
        /// <param name="audience">The audience state.</param>
        public void MatchAudience(AudienceViewModel audience)
        {
            var preview = Preview;
            if (preview is null)
                return;

            if (audience.IsVideoVisible)
                return;

            if (audience.IsImageVisible && !string.IsNullOrWhiteSpace(audience.ImagePath))
            {
                preview.ShowStill(audience.ImagePath);
                return;
            }

            preview.Clear();
        }

        /// <summary>
        /// Connects previous and next on the transport to the playlist.
        /// </summary>
        /// <param name="playlist">The playlist panel.</param>
        public void WirePlaylist(PlaylistViewModel playlist)
        {
            var transport = this.FindControl<TransportBar>("Transport");
            if (transport is null)
                return;

            transport.PreviousCommand = playlist.PlayPreviousCommand;
            transport.NextCommand = playlist.PlayNextCommand;
        }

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

        /// <summary>
        /// Receives Ctrl+S and Ctrl+O for the saved-playlist dialog.
        /// </summary>
        /// <param name="files">The save and open commands.</param>
        public void AttachPlaylistFiles(PlaylistFileViewModel files) => _playlistFiles = files;

        /// <inheritdoc />
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_playlistFiles is null)
                return;

            var key = e.Key switch
            {
                Key.S => OperatorKey.S,
                Key.O => OperatorKey.O,
                _ => OperatorKey.Unknown
            };
            if (key == OperatorKey.Unknown)
                return;

            var modifiers = e.KeyModifiers.HasFlag(KeyModifiers.Control)
                ? OperatorModifiers.Control
                : OperatorModifiers.None;
            _ = _playlistFiles.ApplyHotkeyAsync(key, modifiers);
        }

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

        private void OpenSettings()
        {
            if (_settings is not null)
            {
                _settings.Activate();
                return;
            }

            _settings = new SettingsWindow
            {
                DataContext = _createSettings?.Invoke() ?? new SettingsViewModel()
            };
            _settings.Closed += (_, _) => _settings = null;
            _settings.Show(this);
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