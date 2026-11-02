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
        private bool _workAreaFilled;

        public MainWindow()
        {
            InitializeComponent();
            var title = this.FindControl<TitleBar>("TitleBar");
            if (title is not null)
            {
                title.MinimizeCommand = new WindowCommand(() => WindowState = WindowState.Minimized);
                title.MaximizeCommand = new WindowCommand(ToggleWorkArea);
                title.CloseCommand = new WindowCommand(Close);
                title.OpenSettingsCommand = new WindowCommand(OpenSettings);
            }
        }

        /// <summary>
        /// Gets the operator preview that paints frames from the active engine.
        /// </summary>
        public VideoSurface? Preview => this.GetVisualDescendants().OfType<VideoSurface>().FirstOrDefault();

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

            // Subscribe to MediaPath changes from the ViewModel to display media in MediaWindow
            if (DataContext is INotifyPropertyChanged npc)
            {
                npc.PropertyChanged += OnViewModelPropertyChanged;
            }
        }

private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
{
    Console.WriteLine($"[MainWindow] PropertyChanged: {e.PropertyName}");
    if (e.PropertyName == nameof(PlayerViewModel.MediaPath))
    {
        // Retrieve the current MediaPath from the ViewModel
        var vm = DataContext as PlayerViewModel;
        var path = vm?.MediaPath;
        Console.WriteLine($"[MainWindow] MediaPath changed to: {path}");
        
        Dispatcher.UIThread.Post(() =>
        {
            if (!string.IsNullOrWhiteSpace(path) && App.MediaWindowInstance != null)
            {
                Console.WriteLine("[MainWindow] Showing media in MediaWindow");
                App.MediaWindowInstance.ShowMedia(path);
            }
            else
            {
                Console.WriteLine("[MainWindow] MediaWindowInstance is null");
            }
        });
    }
}

        protected override void OnLoaded(RoutedEventArgs e)
        {
            base.OnLoaded(e);

            // Give FilePickerService the window reference it needs
            _filePickerService?.Initialize(this);
            var title = this.FindControl<TitleBar>("TitleBar");
            if (title is not null)
                title.Screens = new AvaloniaDisplayLayout(Screens).Screens;
        }

        private void ToggleWorkArea()
        {
            var layout = new AvaloniaDisplayLayout(Screens);
            var screen = layout.Screens.FirstOrDefault(candidate =>
                Position.X >= candidate.X && Position.X < candidate.X + candidate.Width &&
                Position.Y >= candidate.Y && Position.Y < candidate.Y + candidate.Height)
                ?? layout.Screens.FirstOrDefault();
            if (screen is null)
                return;

            if (_workAreaFilled)
            {
                WindowState = WindowState.Normal;
                Width = 1100;
                Height = 720;
                _workAreaFilled = false;
                return;
            }

            WindowPlacement.MoveTo(this, DisplayPlacement.Maximize(screen));
            _workAreaFilled = true;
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