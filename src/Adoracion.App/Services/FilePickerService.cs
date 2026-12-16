using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace Adoracion.App.Services
{
    /// <summary>
    /// Avalonia implementation of <see cref="IFilePickerService"/>.
    /// Requires the main window to be injected via <see cref="Initialize"/> before use.
    /// </summary>
    public sealed class FilePickerService : IFilePickerService
    {
        private Window? _mainWindow;

        /// <summary>
        /// Called from <c>MainWindow.OnLoaded</c> to provide the host window reference
        /// required by Avalonia's <c>StorageProvider</c> API.
        /// </summary>
        public void Initialize(Window mainWindow)
        {
            _mainWindow = mainWindow;
        }

        public async Task<string?> PickMediaFileAsync()
        {
            var storage = Storage();
            if (storage == null) return null;

            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Open Media File",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("Media Files")
                    {
                        Patterns = new[] { "*.mp3", "*.mp4", "*.mkv", "*.avi", "*.mov", "*.wav", "*.flac", "*.ogg", "*.aac" }
                    },
                    FilePickerFileTypes.All
                }
            });

            return files.Count > 0 ? files[0].Path.LocalPath : null;
        }

        /// <summary>
        /// Opens the folder picker used by the media-folders page.
        /// </summary>
        /// <returns>The selected folder, or null when the operator cancels.</returns>
        public async Task<string?> PickFolderAsync()
        {
            var storage = Storage();
            if (storage == null) return null;

            var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                AllowMultiple = false,
                Title = "Add Folder"
            });

            return folders.Count > 0 ? folders[0].Path.LocalPath : null;
        }

        /// <summary>
        /// Opens the image picker used by the text and wallpaper page.
        /// </summary>
        /// <returns>The selected image, or null when the operator cancels.</returns>
        public async Task<string?> PickImageAsync()
        {
            var storage = Storage();
            if (storage == null) return null;

            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Browse Image",
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("Image Files")
                    {
                        Patterns = new[] { "*.jpg", "*.jpeg", "*.png", "*.bmp", "*.gif" }
                    }
                }
            });

            return files.Count > 0 ? files[0].Path.LocalPath : null;
        }

        private IStorageProvider? Storage()
        {
            if (_mainWindow == null) return null;
            return TopLevel.GetTopLevel(_mainWindow)?.StorageProvider;
        }
    }
}
