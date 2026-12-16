using System.Threading.Tasks;

namespace Adoracion.App.Services
{
    /// <summary>
    /// Application-layer abstraction for opening a native file picker dialog.
    /// Allows the ViewModel to request file selection without depending on any
    /// UI framework or platform type.
    /// </summary>
    public interface IFilePickerService
    {
        /// <summary>
        /// Opens the platform file picker filtered to common media types.
        /// Returns the selected absolute file path, or <c>null</c> if the user cancelled.
        /// </summary>
        Task<string?> PickMediaFileAsync();

        /// <summary>
        /// Opens a folder picker. Returns the selected folder, or null when the operator cancels.
        /// The default returns null so existing test doubles keep compiling.
        /// </summary>
        Task<string?> PickFolderAsync() => Task.FromResult<string?>(null);

        /// <summary>
        /// Opens an image picker. Returns the selected file, or null when the operator cancels.
        /// The default returns null so existing test doubles keep compiling.
        /// </summary>
        Task<string?> PickImageAsync() => Task.FromResult<string?>(null);
    }
}
