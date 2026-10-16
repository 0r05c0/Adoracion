using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Adoracion.App.Services;
using LibVLCSharp.Avalonia;
using LibVLCSharp.Shared;
using System;
using System.ComponentModel;
using Adoracion.App.ViewModels;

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
        private MediaPlayer? _mediaPlayer;
        private FilePickerService? _filePickerService;

        public MainWindow()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        /// <summary>
        /// Called from the composition root (App.axaml.cs) to inject the native
        /// MediaPlayer (Infrastructure concern) and the FilePickerService.
        /// This keeps the constructor clean and the designer happy.
        /// </summary>
        public void Initialize(MediaPlayer? mediaPlayer, FilePickerService filePickerService)
        {
            _mediaPlayer      = mediaPlayer;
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
        if (!string.IsNullOrWhiteSpace(path) && _mediaPlayer != null && App.MediaWindowInstance != null)
        {
            Console.WriteLine("[MainWindow] Showing media in MediaWindow");
            App.MediaWindowInstance.ShowMedia(path, _mediaPlayer);
        }
        else
        {
            Console.WriteLine("[MainWindow] MediaWindowInstance is null or mediaPlayer is null");
        }
    }
}

        protected override void OnLoaded(RoutedEventArgs e)
        {
            base.OnLoaded(e);

            // Give FilePickerService the window reference it needs
            _filePickerService?.Initialize(this);

            // Assign MediaPlayer only after the native HWND is fully created
            Dispatcher.UIThread.Post(() =>
            {
                var videoPlayer = this.FindControl<VideoView>("VideoPlayer");
                if (videoPlayer != null)
                    videoPlayer.MediaPlayer = _mediaPlayer;
            }, DispatcherPriority.Background);
        }
    }
}