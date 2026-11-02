using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using System;
using System.ComponentModel;
using Adoracion.App.Controls;
using Adoracion.App.ViewModels;
using Adoracion.Core.Input;

namespace Adoracion.App.Views
{
    public partial class MediaWindow : Window
    {
        private VideoSurface? _videoSurface;
        private ImageViewer? _imgViewer;
        private AudienceOverlayViewModel? _overlay;
        private AudienceViewModel? _audience;

        public MediaWindow()
        {
            InitializeComponent();
            _videoSurface = this.FindControl<VideoSurface>("VideoSurfaceControl");
            _imgViewer = this.FindControl<ImageViewer>("ImgViewer");
        }

        /// <summary>
        /// Gets the surface that paints frames from the active engine.
        /// </summary>
        public VideoSurface? VideoSurface => _videoSurface;

        /// <summary>
        /// Shows the visualizer bars from the playback port.
        /// </summary>
        /// <param name="visualizer">The visualizer view model.</param>
        public void AttachVisualizer(VisualizerViewModel visualizer)
        {
            var host = this.FindControl<VisualizerView>("VisualizerHost");
            if (host is not null)
                host.DataContext = visualizer;
        }

        /// <summary>
        /// Attaches the scripture overlay. Mouse movement shows its controls, and space reaches the transport.
        /// </summary>
        /// <param name="overlay">The overlay view model.</param>
        public void AttachOverlay(AudienceOverlayViewModel overlay)
        {
            _overlay = overlay;
            var panel = this.FindControl<Control>("AudienceOverlay");
            if (panel is not null)
                panel.DataContext = overlay;
        }

        /// <inheritdoc />
        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            _overlay?.MouseMove();
        }

        /// <inheritdoc />
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Key == Key.Space)
                _overlay?.Press(OperatorKey.Space, OperatorModifiers.None);
        }

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        /// <inheritdoc />
        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            if (_audience is not null)
                _audience.PropertyChanged -= OnAudienceChanged;

            _audience = DataContext as AudienceViewModel;
            if (_audience is not null)
                _audience.PropertyChanged += OnAudienceChanged;
        }

        private void OnAudienceChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(AudienceViewModel.ImagePath) && _audience?.ImagePath is { } path)
                _imgViewer?.SetImage(path);
        }
    }
}
