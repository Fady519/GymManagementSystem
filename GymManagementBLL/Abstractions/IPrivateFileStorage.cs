namespace GymManagementBLL.Abstractions
{
    /// <summary>
    /// Files that must never be public (e.g. payment proof screenshots). Unlike <see cref="IFileStorage"/>,
    /// they are not served as static files: the API streams them only to the people allowed to see them.
    /// </summary>
    public interface IPrivateFileStorage
    {
        /// <summary>Saves the content under a new random (GUID) name and returns that file name.</summary>
        Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken ct = default);

        /// <summary>Opens the file for reading, or null if it doesn't exist.</summary>
        Task<Stream?> OpenReadAsync(string folder, string fileName, CancellationToken ct = default);

        /// <summary>Deletes the file if it exists (no error if it doesn't).</summary>
        Task DeleteAsync(string folder, string fileName, CancellationToken ct = default);
    }
}
