using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using LibVLCSharp.Shared;
using System;
using System.IO;

namespace Adoracion.App.Views
{
    public partial class MediaWindow : Window
    {
        private VLCViewer? _vlcViewer;
        private ImageViewer? _imgViewer;

        // Holds media info until VLCViewer is ready
        private MediaPlayer? _pendingMediaPlayer;
        private string? _pendingPath;

        public MediaWindow()
        {
            InitializeComponent();
            _vlcViewer = this.FindControl<VLCViewer>("VlcViewer");
            _imgViewer = this.FindControl<ImageViewer>("ImgViewer");

            // Subscribe to Loaded event to ensure VLCViewer is ready before initializing MediaPlayer
            if (_vlcViewer != null)
                _vlcViewer.Loaded += VlcViewer_Loaded;
        }

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        /// <summary>
        /// Displays a media file. Shows VLCViewer for video files and ImageViewer for images.
        /// </summary>
        public void ShowMedia(string path, MediaPlayer mediaPlayer)
        {
            Console.WriteLine($"[MediaWindow] ShowMedia called with path: {path}");
            var ext = Path.GetExtension(path)?.ToLowerInvariant();

            // Store pending media info in case VLCViewer is not yet loaded
            _pendingMediaPlayer = mediaPlayer;
            _pendingPath = path;

            if (ext == ".mp4" || ext == ".avi" || ext == ".mkv" || ext == ".webm")
            {
                Console.WriteLine("[MediaWindow] Detected video file");
                if (_imgViewer != null) _imgViewer.IsVisible = false;
                if (_vlcViewer != null)
                {
                    _vlcViewer.IsVisible = true;
                    // If VLCViewer is already loaded, initialize immediately; otherwise it will be done in Loaded handler
                    if (_vlcViewer.IsLoaded)
                        _vlcViewer.Initialize(mediaPlayer);
                }
            }
            else
            {
                Console.WriteLine("[MediaWindow] Detected image file");
                if (_vlcViewer != null) _vlcViewer.IsVisible = false;
                if (_imgViewer != null)
                {
                    _imgViewer.IsVisible = true;
                    _imgViewer.SetImage(path);
                }
            }
        }

        // Loaded event handler for VLCViewer to initialize MediaPlayer when control is ready
        private void VlcViewer_Loaded(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (_pendingMediaPlayer != null && _vlcViewer != null)
            {
                _vlcViewer.Initialize(_pendingMediaPlayer);
                // Clear pending references after initialization
                _pendingMediaPlayer = null;
                _pendingPath = null;
            }
        }
    }
}