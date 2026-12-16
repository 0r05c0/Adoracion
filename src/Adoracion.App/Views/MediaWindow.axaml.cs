using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;
using System;
using System.ComponentModel;
using Adoracion.App.Controls;
using Adoracion.App.Input;
using Adoracion.App.Media;
using Adoracion.App.ViewModels;
using Adoracion.Core.Media;

namespace Adoracion.App.Views
{
    public partial class MediaWindow : Window
    {
        private readonly StillImageLoader _stills = new();
        private VideoSurface? _videoSurface;
        private ImageViewer? _imgViewer;
        private ImageViewer? _incomingImage;
        private Image? _holdFrame;
        private ImageViewer? _idleImage;
        private AudienceOverlayViewModel? _overlay;
        private OperatorHotkeys? _hotkeys;
        private AudienceViewModel? _audience;
        private bool _closing;

        public MediaWindow()
        {
            InitializeComponent();
            AddHandler(KeyDownEvent, OnAudienceKey, RoutingStrategies.Tunnel);
            _videoSurface = this.FindControl<VideoSurface>("VideoSurfaceControl");
            _imgViewer = this.FindControl<ImageViewer>("ImgViewer");
            _incomingImage = this.FindControl<ImageViewer>("IncomingImage");
            _holdFrame = this.FindControl<Image>("HoldFrame");
            _idleImage = this.FindControl<ImageViewer>("IdleImage");
            _imgViewer?.UseLoader(_stills);
            _incomingImage?.UseLoader(_stills);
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
        /// Attaches the scripture overlay. Mouse movement shows its controls. Window keys use <see cref="UseHotkeys"/>.
        /// </summary>
        /// <param name="overlay">The overlay view model.</param>
        public void AttachOverlay(AudienceOverlayViewModel overlay)
        {
            if (_overlay is not null)
            {
                _overlay.CloseRequested -= OnCloseRequested;
                _overlay.PropertyChanged -= OnOverlayChanged;
            }

            _overlay = overlay;
            _overlay.CloseRequested += OnCloseRequested;
            _overlay.PropertyChanged += OnOverlayChanged;
            ApplyIdleImage();
            ApplyCaption();
            foreach (var name in new[] { "AudienceOverlay", "OverlayClose" })
            {
                var control = this.FindControl<Control>(name);
                if (control is not null)
                    control.DataContext = overlay;
            }
        }

        /// <summary>
        /// Runs the same shortcuts as the operator window.
        /// </summary>
        /// <param name="hotkeys">Play, seek, volume, save, open, and library search.</param>
        public void UseHotkeys(OperatorHotkeys hotkeys) =>
            _hotkeys = hotkeys ?? throw new ArgumentNullException(nameof(hotkeys));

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

        private void OnOverlayChanged(object? sender, PropertyChangedEventArgs e)
        {
            ApplyCaption();
            if (e.PropertyName is nameof(AudienceOverlayViewModel.ShowBackground)
                or nameof(AudienceOverlayViewModel.BackgroundPath))
                ApplyIdleImage();
        }

        private void ApplyCaption()
        {
            var caption = this.FindControl<AudienceCaption>("OverlayText");
            if (caption is null)
                return;

            // The welcome sentence is for the idle screen. A playlist image or video covers it.
            caption.IsVisible = _audience is null || !_audience.CoversIdle;
            if (_overlay is null)
                return;

            var (width, height) = CaptionFrame();
            var place = AudienceTextPlacement.For(_overlay.Position, width, height);
            caption.Text = _overlay.Text;
            caption.FontSize = _overlay.FontSize;
            caption.CaptionColor = _overlay.TextColor;
            caption.TextAlpha = _overlay.TextAlpha;
            caption.ShowBorder = _overlay.Border;
            caption.LineAlignment = AlignText(place.TextAlign);
            caption.HorizontalAlignment = AlignAcross(place.Horizontal);
            caption.VerticalAlignment = AlignDown(place.Vertical);
            caption.Margin = new Thickness(place.Left, place.Top, place.Right, place.Bottom);
            caption.ShowShadow = _overlay.Shadow;
            caption.ShadowColor = _overlay.ShadowColor;
            caption.ShadowBlur = _overlay.ShadowBlur;
            caption.ShadowDepth = _overlay.ShadowDepth;
            caption.ShadowOpacity = _overlay.ShadowOpacity;
        }

        private (double Width, double Height) CaptionFrame()
        {
            if (Content is Control content && content.Bounds.Width > 0 && content.Bounds.Height > 0)
                return (content.Bounds.Width, content.Bounds.Height);

            if (Bounds.Width > 0 && Bounds.Height > 0)
                return (Bounds.Width, Bounds.Height);

            var width = double.IsFinite(Width) && Width > 0 ? Width : 0;
            var height = double.IsFinite(Height) && Height > 0 ? Height : 0;
            return (width, height);
        }

        private static HorizontalAlignment AlignAcross(string edge) => edge switch
        {
            "Left" => HorizontalAlignment.Left,
            "Right" => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center
        };

        private static VerticalAlignment AlignDown(string edge) => edge switch
        {
            "Top" => VerticalAlignment.Top,
            "Bottom" => VerticalAlignment.Bottom,
            _ => VerticalAlignment.Center
        };

        private static TextAlignment AlignText(string edge) => edge switch
        {
            "Left" => TextAlignment.Left,
            "Right" => TextAlignment.Right,
            _ => TextAlignment.Center
        };

        private void OnShowRequested(object? sender, EventArgs e)
        {
            if (!IsVisible)
                Show();
        }

        /// <inheritdoc />
        protected override void OnSizeChanged(SizeChangedEventArgs e)
        {
            base.OnSizeChanged(e);
            ApplyCaption();
        }

        /// <inheritdoc />
        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            _overlay?.MouseMove();
        }

        private void OnAudienceKey(object? sender, KeyEventArgs e) => WindowHotkey.Handle(e, _hotkeys);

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
                _audience.OutgoingHoldRequested -= OnOutgoingHold;
            }

            _audience = DataContext as AudienceViewModel;
            if (_audience is not null)
            {
                _audience.PropertyChanged += OnAudienceChanged;
                _audience.ShowRequested += OnShowRequested;
                _audience.OutgoingHoldRequested += OnOutgoingHold;
                ApplyPlaylistImage();
                ApplyIncomingImage();
                ApplyIdleImage();
            }

            ApplyCaption();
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
                or nameof(AudienceViewModel.IsImageVisible))
                ApplyPlaylistImage();

            if (e.PropertyName is nameof(AudienceViewModel.IncomingImagePath)
                or nameof(AudienceViewModel.IsIncomingVisible))
                ApplyIncomingImage();

            if (e.PropertyName is nameof(AudienceViewModel.IsHoldVisible))
                ReleaseHold();

            if (e.PropertyName is nameof(AudienceViewModel.CoversIdle)
                or nameof(AudienceViewModel.Phase)
                or nameof(AudienceViewModel.IsImageVisible)
                or nameof(AudienceViewModel.IsVideoVisible))
            {
                ApplyIdleImage();
                ApplyCaption();
            }
        }

        private void OnOutgoingHold(object? sender, EventArgs e)
        {
            // The bitmap belongs to the UI thread. A caller off that thread leaves the fade to run on the surface.
            if (!Dispatcher.UIThread.CheckAccess())
                return;

            var shot = _videoSurface?.Snapshot();
            if (shot is null || _holdFrame is null || sender is not AudienceViewModel audience)
                return;

            _holdFrame.Source = shot;
            audience.ArmHold();
        }

        private void ReleaseHold()
        {
            if (_audience?.IsHoldVisible == true || _holdFrame is null)
                return;

            _holdFrame.Source = null;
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

        private void ApplyIncomingImage()
        {
            if (_incomingImage is null)
                return;

            if (_audience?.IsIncomingVisible == true && _audience.IncomingImagePath is { } path)
                _incomingImage.SetImage(path, StillDecodeWidth);
            else
                _incomingImage.Clear();
        }

        private void ApplyIdleImage()
        {
            if (_idleImage is null)
                return;

            if (_overlay?.BackgroundPath is { Length: > 0 } path
                && _audience is not null
                && !_audience.CoversIdle)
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
