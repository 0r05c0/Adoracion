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
    }
}
