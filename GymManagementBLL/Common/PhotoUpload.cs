using GymManagementBLL.Abstractions;
using GymManagementBLL.Errors;

namespace GymManagementBLL.Common
{
    /// <summary>
    /// Saves an uploaded profile photo (members, trainers, staff accounts) the same way everywhere:
    /// max 2 MB, real type checked from the bytes, saved under a random name. The caller stores the
    /// returned file name and deletes the old file only after the database points to the new one.
    /// </summary>
    public static class PhotoUpload
    {
        public static async Task<Result<string>> SaveAsync(IFileStorage storage, Stream content, long length, string folder,
            CancellationToken ct = default)
        {
            if (length == 0)
                return FileErrors.Empty;

            if (length > ImageFile.MaxSizeBytes)
                return FileErrors.TooLarge(ImageFile.MaxSizeMb);

            // Max 2 MB, so reading it into memory is fine. We need the first bytes to detect the type.
            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, ct);

            var extension = ImageFile.DetectExtension(buffer.GetBuffer().AsSpan(0, (int)Math.Min(buffer.Length, 16)));
            if (extension is null)
                return FileErrors.NotAnImage;

            buffer.Position = 0;
            return await storage.SaveAsync(buffer, folder, extension, ct);
        }
    }
}
