using GymManagementBLL.Abstractions;
using Microsoft.AspNetCore.StaticFiles;

namespace GymManagementAPI.Infrastructure
{
    /// <summary>
    /// Stores uploaded files in a folder on the server's disk (FileStorage:RootPath, default "uploads").
    /// The folder is served as static files under /uploads, e.g. /uploads/members/{guid}.jpg.
    /// </summary>
    public sealed class LocalFileStorage : IFileStorage
    {
        public const string RequestPath = "/uploads";

        private readonly string _rootPath;

        public LocalFileStorage(string rootPath)
        {
            _rootPath = rootPath;
        }

        /// <summary>Absolute path of the uploads folder (relative paths are inside the API's content root).</summary>
        public static string ResolveRootPath(IConfiguration configuration, IWebHostEnvironment environment)
            => Resolve(configuration["FileStorage:RootPath"] ?? "uploads", environment);

        /// <summary>Absolute path of the private files folder (never served as static files).</summary>
        public static string ResolvePrivateRootPath(IConfiguration configuration, IWebHostEnvironment environment)
            => Resolve(configuration["FileStorage:PrivateRootPath"] ?? "private-uploads", environment);

        private static string Resolve(string configured, IWebHostEnvironment environment)
            => Path.GetFullPath(Path.Combine(environment.ContentRootPath, configured));

        /// <summary>
        /// The only file types served from /uploads: the image types the API writes itself.
        /// Anything else (an .html or .svg that somehow got there) is answered with 404, never served.
        /// </summary>
        public static FileExtensionContentTypeProvider ImageContentTypes()
        {
            var provider = new FileExtensionContentTypeProvider();
            provider.Mappings.Clear();
            provider.Mappings[".jpg"] = "image/jpeg";
            provider.Mappings[".jpeg"] = "image/jpeg";
            provider.Mappings[".png"] = "image/png";
            provider.Mappings[".webp"] = "image/webp";
            return provider;
        }

        public Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken ct = default)
            => SaveToAsync(_rootPath, content, folder, extension, ct);

        public Task DeleteAsync(string folder, string fileName, CancellationToken ct = default)
            => DeleteFromAsync(_rootPath, folder, fileName);

        public string GetPublicUrl(string folder, string fileName)
            => $"{RequestPath}/{folder}/{Uri.EscapeDataString(fileName)}";

        internal static async Task<string> SaveToAsync(string root, Stream content, string folder, string extension, CancellationToken ct)
        {
            var directory = Path.Combine(root, SafeSegment(folder));
            Directory.CreateDirectory(directory);

            // A random name: users can't guess other files, and two uploads never overwrite each other.
            // The extension comes from the detected image type, never from the uploaded file name.
            var fileName = $"{Guid.NewGuid():N}{extension}";

            await using var file = File.Create(Path.Combine(directory, fileName));
            await content.CopyToAsync(file, ct);

            return fileName;
        }

        internal static Task DeleteFromAsync(string root, string folder, string fileName)
        {
            // Path.GetFileName drops any "..\" so a bad name can't delete files outside the folder.
            var path = Path.Combine(root, SafeSegment(folder), Path.GetFileName(fileName));

            if (File.Exists(path))
                File.Delete(path);

            return Task.CompletedTask;
        }

        /// <summary>Folders are constants in the code ("members", "branding"...); this only guards against mistakes.</summary>
        internal static string SafeSegment(string folder)
            => string.Join(Path.DirectorySeparatorChar, folder.Split('/', '\\').Select(Path.GetFileName).Where(s => s is { Length: > 0 } && s != ".."));
    }

    /// <summary>
    /// Private files (payment proofs) in FileStorage:PrivateRootPath (default "private-uploads"), outside the
    /// static-files folder: they are only streamed by endpoints that check who is asking.
    /// </summary>
    public sealed class LocalPrivateFileStorage(string rootPath) : IPrivateFileStorage
    {
        public Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken ct = default)
            => LocalFileStorage.SaveToAsync(rootPath, content, folder, extension, ct);

        public Task<Stream?> OpenReadAsync(string folder, string fileName, CancellationToken ct = default)
        {
            var path = Path.Combine(rootPath, LocalFileStorage.SafeSegment(folder), Path.GetFileName(fileName));
            return Task.FromResult<Stream?>(File.Exists(path) ? File.OpenRead(path) : null);
        }

        public Task DeleteAsync(string folder, string fileName, CancellationToken ct = default)
            => LocalFileStorage.DeleteFromAsync(rootPath, folder, fileName);
    }
}
