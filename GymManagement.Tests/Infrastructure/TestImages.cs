using System.Buffers.Binary;
using System.Text;

namespace GymManagement.Tests.Infrastructure
{
    /// <summary>
    /// Small but well-formed images for upload tests. The API checks the real structure of the file
    /// (not just the first bytes) and strips metadata, so a header followed by zeros is no longer accepted.
    /// </summary>
    public static class TestImages
    {
        /// <summary>A JPEG of about <paramref name="size"/> bytes with a JFIF header, an EXIF block (with GPS text) and a comment.</summary>
        public static byte[] Jpeg(int size = 512, ushort orientation = 6, string exifSecret = "GPS 30.0566N 31.3301E")
        {
            using var s = new MemoryStream();
            s.Write([0xFF, 0xD8]);
            // APP0 JFIF
            s.Write([0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00]);
            // APP1 EXIF (big-endian TIFF) with Orientation + an ASCII tag holding "secret" metadata.
            var secret = Encoding.ASCII.GetBytes(exifSecret + "\0");
            using (var tiff = new MemoryStream())
            {
                tiff.Write("MM\0*"u8);
                tiff.Write([0, 0, 0, 8]);
                tiff.Write([0, 2]);                                    // 2 entries
                tiff.Write([0x01, 0x12, 0, 3, 0, 0, 0, 1, (byte)(orientation >> 8), (byte)orientation, 0, 0]);
                var offset = 8 + 2 + 2 * 12 + 4;
                tiff.Write([0x01, 0x0E, 0, 2]);                        // ImageDescription, ASCII
                tiff.Write(BigEndian((uint)secret.Length));
                tiff.Write(BigEndian((uint)offset));
                tiff.Write([0, 0, 0, 0]);                              // no next IFD
                tiff.Write(secret);
                var payload = "Exif\0\0"u8.ToArray().Concat(tiff.ToArray()).ToArray();
                s.Write([0xFF, 0xE1, (byte)((payload.Length + 2) >> 8), (byte)(payload.Length + 2)]);
                s.Write(payload);
            }
            // COM
            var comment = Encoding.ASCII.GetBytes("Taken with a phone");
            s.Write([0xFF, 0xFE, 0, (byte)(comment.Length + 2)]);
            s.Write(comment);
            // SOS (minimal header) + scan data padding (no 0xFF bytes) + EOI
            s.Write([0xFF, 0xDA, 0x00, 0x08, 0x01, 0x01, 0x00, 0x00, 0x3F, 0x00]);
            var padding = Math.Max(16, size - (int)s.Length - 2);
            s.Write(Enumerable.Repeat((byte)0x55, padding).ToArray());
            s.Write([0xFF, 0xD9]);
            return s.ToArray();
        }

        /// <summary>A tiny PNG with a tEXt metadata chunk.</summary>
        public static byte[] Png(string text = "Author: someone")
        {
            using var s = new MemoryStream();
            s.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
            Chunk(s, "IHDR", [0, 0, 0, 1, 0, 0, 0, 1, 8, 2, 0, 0, 0]);
            Chunk(s, "tEXt", Encoding.ASCII.GetBytes(text));
            Chunk(s, "IDAT", [0x78, 0x9C, 0x63, 0x60, 0x60, 0x60, 0x00, 0x00, 0x00, 0x04, 0x00, 0x01]);
            Chunk(s, "IEND", []);
            return s.ToArray();
        }

        private static void Chunk(Stream s, string type, byte[] data)
        {
            s.Write(BigEndian((uint)data.Length));
            s.Write(Encoding.ASCII.GetBytes(type));
            s.Write(data);
            s.Write([0, 0, 0, 0]); // CRC (not checked by the API)
        }

        private static byte[] BigEndian(uint value)
        {
            var bytes = new byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(bytes, value);
            return bytes;
        }
    }
}
