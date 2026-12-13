using GymManagementBLL.Abstractions;
using GymManagementBLL.Errors;

namespace GymManagementBLL.Common
{
    /// <summary>
    /// Saves an uploaded image (profile photos, logo, hero image, payment proofs) the same way everywhere:
    /// size limit, real type checked from the bytes AND the structure, metadata (EXIF GPS, comments...) removed,
    /// saved under a random name. The caller stores the returned file name and deletes the old file only after
    /// the database points to the new one.
    /// </summary>
    public static class PhotoUpload
    {
        public static async Task<Result<string>> SaveAsync(IFileStorage storage, Stream content, long length, string folder,
            CancellationToken ct = default)
        {
            var image = await ReadCleanAsync(content, length, ImageFile.MaxSizeMb, ct);
            if (image.IsFailure)
                return image.Error;

            using var clean = new MemoryStream(image.Value.Content);
            return await storage.SaveAsync(clean, folder, image.Value.Extension, ct);
        }

        /// <summary>Reads the upload (max <paramref name="maxSizeMb"/> MB), checks it is a real image and strips its metadata.</summary>
        public static async Task<Result<ImageSanitizer.CleanImage>> ReadCleanAsync(Stream content, long length, int maxSizeMb,
            CancellationToken ct = default)
        {
            if (length == 0)
                return FileErrors.Empty;

            var maxBytes = maxSizeMb * 1024L * 1024L;
            if (length > maxBytes)
                return FileErrors.TooLarge(maxSizeMb);

            // A few MB at most, so reading it into memory is fine. Never trust "length": stop at the limit.
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await content.ReadAsync(chunk, ct)) > 0)
            {
                if (buffer.Length + read > maxBytes)
                    return FileErrors.TooLarge(maxSizeMb);
                buffer.Write(chunk, 0, read);
            }

            if (buffer.Length == 0)
                return FileErrors.Empty;

            var image = ImageSanitizer.Clean(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
            return image is null ? FileErrors.NotAnImage : image;
        }
    }
}
