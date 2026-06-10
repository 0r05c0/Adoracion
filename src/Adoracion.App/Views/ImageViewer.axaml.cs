using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using System;
using System.IO;

namespace Adoracion.App.Views
{
    public partial class ImageViewer : UserControl
    {
        public ImageViewer()
        {
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            AvaloniaXamlLoader.Load(this);
        }

        /// <summary>
        /// Sets the image source from a file path.
        /// </summary>
        public void SetImage(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return;

            var bitmap = new Bitmap(path);
            var img = this.FindControl<Image>("ImageControl");
            if (img != null)
                img.Source = bitmap;
        }
    }
}