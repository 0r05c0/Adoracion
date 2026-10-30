using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Adoracion.App.Controls;
using Adoracion.App.Services;
using System;
using System.ComponentModel;
using Adoracion.App.ViewModels;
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
        private readonly VideoSurface? _preview;

        public MainWindow()
        {
            InitializeComponent();
            _preview = this.FindControl<VideoSurface>("PreviewSurface");
        }

        /// <summary>
        /// Gets the operator preview that paints frames from the active engine.
        /// </summary>
        public VideoSurface? Preview => _preview;

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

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
        }
    }
}