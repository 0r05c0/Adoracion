using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using System;
using System.ComponentModel;
using Adoracion.App.Controls;
using Adoracion.App.Media;
using Adoracion.App.ViewModels;
using Adoracion.Core.Input;
using Adoracion.Core.Media;

namespace Adoracion.App.Views
{
    public partial class MediaWindow : Window
    {
        private readonly StillImageLoader _stills = new();
        private VideoSurface? _videoSurface;
        private ImageViewer? _imgViewer;
        private ImageViewer? _idleImage;
        private AudienceOverlayViewModel? _overlay;
        private AudienceViewModel? _audience;
        private bool _closing;

        public MediaWindow()
        {
            InitializeComponent();
            _videoSurface = this.FindControl<VideoSurface>("VideoSurfaceControl");
            _imgViewer = this.FindControl<ImageViewer>("ImgViewer");
            _idleImage = this.FindControl<ImageViewer>("IdleImage");
            _imgViewer?.UseLoader(_stills);
            _idleImage?.UseLoader(_stills);
        }

        /// <summary>
        /// Gets the pixel width used when decoding a still for this window.
        /// </summary>
        public int StillDecodeWidth => ScreenPixelWidth();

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
            if (_overlay is not null)
                _overlay.CloseRequested -= OnCloseRequested;

            _overlay = overlay;
            _overlay.CloseRequested += OnCloseRequested;
            ApplyIdleImage();
            foreach (var name in new[] { "AudienceOverlay", "OverlayClose" })
            {
                var control = this.FindControl<Control>(name);
                if (control is not null)
                    control.DataContext = overlay;
            }
        }

        /// <summary>
        /// Closes the window for good. The close button and Alt+F4 only hide it, so the next media start can bring it back.
        /// </summary>
        public void Shutdown()
        {
            _closing = true;
            Close();
        }

        /// <inheritdoc />
        protected override void OnClosing(WindowClosingEventArgs e)
        {
            base.OnClosing(e);
            if (_closing)
                return;

            e.Cancel = true;
            Hide();
        }

        private void OnCloseRequested(object? sender, EventArgs e) => Hide();

        private void OnShowRequested(object? sender, EventArgs e)
        {
            if (!IsVisible)
                Show();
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
            {
                _audience.PropertyChanged -= OnAudienceChanged;
                _audience.ShowRequested -= OnShowRequested;
            }

            _audience = DataContext as AudienceViewModel;
            if (_audience is not null)
            {
                _audience.PropertyChanged += OnAudienceChanged;
                _audience.ShowRequested += OnShowRequested;
                ApplyPlaylistImage();
                ApplyIdleImage();
            }
        }

        /// <inheritdoc />
        protected override void OnOpened(EventArgs e)
        {
            base.OnOpened(e);
            // The screen size is known after the window is placed, so the decode width can match it.
            ApplyPlaylistImage();
            ApplyIdleImage();
        }

        private void OnAudienceChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName is nameof(AudienceViewModel.ImagePath)
                or nameof(AudienceViewModel.Phase)
                or nameof(AudienceViewModel.IsImageVisible)
                or nameof(AudienceViewModel.IsVideoVisible))
            {
                ApplyPlaylistImage();
                ApplyIdleImage();
            }
        }

        private void ApplyPlaylistImage()
        {
            if (_imgViewer is null)
                return;

            if (_audience?.IsImageVisible == true && _audience.ImagePath is { } path)
                _imgViewer.SetImage(path, StillDecodeWidth);
            else
                _imgViewer.Clear();
        }

        private void ApplyIdleImage()
        {
            if (_idleImage is null)
                return;

            if (_overlay?.BackgroundPath is { Length: > 0 } path
                && _audience is not null
                && !_audience.IsImageVisible
                && !_audience.IsVideoVisible)
            {
                _idleImage.SetImage(path, StillDecodeWidth);
                _idleImage.IsVisible = _idleImage.DecodedWidth > 0;
                return;
            }

            _idleImage.Clear();
            _idleImage.IsVisible = false;
        }

        private int ScreenPixelWidth()
        {
            var screen = Screens?.ScreenFromWindow(this);
            if (screen is not null && screen.Bounds.Width > 0)
                return screen.Bounds.Width;

            var scale = RenderScaling <= 0 ? 1 : RenderScaling;
            var scaled = (int)Math.Round(Bounds.Width * scale);
            return scaled > 0 ? scaled : 0;
        }
    }
}
