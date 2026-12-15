using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using System;
using Adoracion.App.Media;

namespace Adoracion.App.Views
{
    /// <summary>
    /// Shows one still image, decoded to the width the caller asks for.
    /// </summary>
    public partial class ImageViewer : UserControl
    {
        private StillImageLoader _loader = new();
        private Bitmap? _leased;

        public ImageViewer()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Gets the width of the bitmap currently shown.
        /// </summary>
        public int DecodedWidth { get; private set; }

        /// <summary>
        /// Uses <paramref name="loader"/> so the idle wallpaper and a playlist image share one cache.
        /// </summary>
        /// <param name="loader">The audience window's loader.</param>
        public void UseLoader(StillImageLoader loader)
        {
            ArgumentNullException.ThrowIfNull(loader);
            _loader = loader;
        }

        /// <summary>
        /// Shows <paramref name="path"/> decoded at <paramref name="decodePixelWidth"/>.
        /// </summary>
        /// <param name="path">The image file.</param>
        /// <param name="decodePixelWidth">The screen width in pixels. Zero uses the low-RAM width.</param>
        public void SetImage(string path, int decodePixelWidth)
        {
            var bitmap = _loader.Load(path, decodePixelWidth);
            if (bitmap is null)
            {
                Clear();
                return;
            }

            Show(bitmap);
        }

        /// <summary>
        /// Removes the picture and frees it when the cache is no longer holding it.
        /// </summary>
        public void Clear()
        {
            var image = this.FindControl<Image>("ImageControl");
            if (image is not null)
                image.Source = null;

            ReleaseLease();
            DecodedWidth = 0;
        }

        private void Show(Bitmap bitmap)
        {
            var previous = _leased;
            _leased = bitmap;
            var image = this.FindControl<Image>("ImageControl");
            if (image is not null)
                image.Source = bitmap;

            DecodedWidth = bitmap.PixelSize.Width;
            if (ReferenceEquals(previous, bitmap))
                _loader.Release(bitmap);
            else if (previous is not null)
                _loader.Release(previous);
        }

        private void ReleaseLease()
        {
            if (_leased is null)
                return;

            var leased = _leased;
            _leased = null;
            _loader.Release(leased);
        }

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }
    }
}
