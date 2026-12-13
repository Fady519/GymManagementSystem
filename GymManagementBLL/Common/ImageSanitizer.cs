using System.Buffers.Binary;

namespace GymManagementBLL.Common
{
    /// <summary>
    /// Cleans an uploaded JPG / PNG / WEBP before it is stored, without any image library:
    /// - the file must really have the structure of its type (not only the right first bytes);
    /// - metadata is removed: EXIF (GPS position, phone model, date), XMP, comments and text chunks;
    /// - anything after the end of the image (a common trick to hide a script or a ZIP in a "photo") is dropped.
    /// For JPEGs the EXIF orientation is kept (as a tiny new EXIF block), so phone photos aren't shown sideways.
    /// Returns null when the file is not a well-formed image of a supported type.
    /// </summary>
    public static class ImageSanitizer
    {
        public sealed record CleanImage(byte[] Content, string Extension);

        public static CleanImage? Clean(ReadOnlySpan<byte> data)
        {
            var extension = ImageFile.DetectExtension(data[..Math.Min(data.Length, 16)]);
            byte[]? cleaned = extension switch
            {
                ".jpg" => CleanJpeg(data),
                ".png" => CleanPng(data),
                ".webp" => CleanWebp(data),
                _ => null,
            };

            return cleaned is null ? null : new CleanImage(cleaned, extension!);
        }

        #region JPEG

        private static byte[]? CleanJpeg(ReadOnlySpan<byte> data)
        {
            using var output = new MemoryStream(data.Length);
            output.Write([0xFF, 0xD8]);

            ushort? orientation = null;
            var pos = 2;
            while (pos < data.Length)
            {
                if (data[pos] != 0xFF)
                    return null;

                // Markers may be padded with extra 0xFF bytes.
                while (pos < data.Length && data[pos] == 0xFF)
                    pos++;
                if (pos >= data.Length)
                    return null;

                var marker = data[pos++];

                if (marker == 0xD9) // EOI: the end. Anything after it is dropped.
                {
                    output.Write([0xFF, 0xD9]);
                    return output.ToArray();
                }

                if (marker is 0x01 or (>= 0xD0 and <= 0xD7)) // markers without a length
                {
                    output.Write([0xFF, marker]);
                    continue;
                }

                if (pos + 2 > data.Length)
                    return null;
                var length = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(pos, 2));
                if (length < 2 || pos + length > data.Length)
                    return null;

                var segment = data.Slice(pos + 2, length - 2);

                if (marker == 0xDA) // SOS: compressed image data follows; copy up to the EOI.
                {
                    // Write the EXIF orientation back just before the image data (APP segments may be anywhere before SOS).
                    if (orientation is > 1 and <= 8)
                        output.Write(OrientationExif(orientation.Value));

                    var rest = data[(pos - 2)..];
                    var end = FindJpegEnd(rest);
                    if (end < 0)
                        return null;
                    output.Write(rest[..end]);
                    return output.ToArray();
                }

                var keep = marker switch
                {
                    0xE1 => false,                                       // APP1: EXIF / XMP
                    0xE2 => segment.StartsWith("ICC_PROFILE\0"u8),       // APP2: keep only the colour profile
                    0xEE => segment.StartsWith("Adobe"u8),               // APP14: needed for CMYK colours
                    >= 0xE3 and <= 0xEF => false,                         // other APPn: vendor metadata
                    0xFE => false,                                       // COM: comments
                    _ => true,                                           // tables, frame header, JFIF (APP0)...
                };

                if (marker == 0xE1 && orientation is null)
                    orientation = ReadOrientation(segment);

                if (keep)
                    output.Write(data.Slice(pos - 2, length + 2));

                pos += length;
            }

            return null; // never reached the image data
        }

        /// <summary>Length of the scan data + markers up to and including the EOI (FF D9), or -1.</summary>
        private static int FindJpegEnd(ReadOnlySpan<byte> fromSos)
        {
            for (var i = 2; i < fromSos.Length - 1; i++)
            {
                // Inside compressed data, FF is always followed by 00 (stuffing) or a restart marker,
                // so the first FF D9 is the real end of the image.
                if (fromSos[i] == 0xFF && fromSos[i + 1] == 0xD9)
                    return i + 2;
            }
            return -1;
        }

        /// <summary>Reads tag 0x0112 (Orientation) from IFD0 of an "Exif\0\0" APP1 segment.</summary>
        private static ushort? ReadOrientation(ReadOnlySpan<byte> app1)
        {
            if (!app1.StartsWith("Exif\0\0"u8) || app1.Length < 14)
                return null;

            var tiff = app1[6..];
            bool little;
            if (tiff.StartsWith("II"u8)) little = true;
            else if (tiff.StartsWith("MM"u8)) little = false;
            else return null;

            uint U32(ReadOnlySpan<byte> s) => little ? BinaryPrimitives.ReadUInt32LittleEndian(s) : BinaryPrimitives.ReadUInt32BigEndian(s);
            ushort U16(ReadOnlySpan<byte> s) => little ? BinaryPrimitives.ReadUInt16LittleEndian(s) : BinaryPrimitives.ReadUInt16BigEndian(s);

            var ifd = U32(tiff.Slice(4, 4));
            if (ifd + 2 > tiff.Length)
                return null;

            var count = U16(tiff.Slice((int)ifd, 2));
            for (var i = 0; i < count; i++)
            {
                var entry = (int)ifd + 2 + i * 12;
                if (entry + 12 > tiff.Length)
                    return null;
                if (U16(tiff.Slice(entry, 2)) == 0x0112)
                    return U16(tiff.Slice(entry + 8, 2));
            }
            return null;
        }

        /// <summary>A minimal APP1 EXIF segment with only the Orientation tag (big-endian TIFF).</summary>
        private static byte[] OrientationExif(ushort orientation)
        {
            byte[] payload =
            [
                .. "Exif\0\0"u8,
                (byte)'M', (byte)'M', 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08, // TIFF header, IFD0 at offset 8
                0x00, 0x01,                                                // 1 entry
                0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01,            // tag 0x0112, SHORT, count 1
                (byte)(orientation >> 8), (byte)orientation, 0x00, 0x00,   // value
                0x00, 0x00, 0x00, 0x00,                                    // no next IFD
            ];
            var length = payload.Length + 2;
            return [0xFF, 0xE1, (byte)(length >> 8), (byte)length, .. payload];
        }

        #endregion

        #region PNG

        /// <summary>Chunks needed to show the image correctly; text, EXIF, time and unknown chunks are dropped.</summary>
        private static readonly HashSet<string> PngChunksToKeep =
        [
            "IHDR", "PLTE", "IDAT", "IEND", "tRNS", "gAMA", "cHRM", "sRGB", "iCCP", "sBIT", "pHYs", "bKGD",
            "acTL", "fcTL", "fdAT", // animated PNG
        ];

        private static byte[]? CleanPng(ReadOnlySpan<byte> data)
        {
            using var output = new MemoryStream(data.Length);
            output.Write(data[..8]); // signature

            var pos = 8;
            var first = true;
            while (pos + 12 <= data.Length)
            {
                var length = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(pos, 4));
                if (length > int.MaxValue || pos + 12 + (long)length > data.Length)
                    return null;

                var type = System.Text.Encoding.ASCII.GetString(data.Slice(pos + 4, 4));
                if (first && type != "IHDR")
                    return null;
                first = false;

                var total = 12 + (int)length;
                if (PngChunksToKeep.Contains(type))
                    output.Write(data.Slice(pos, total));

                pos += total;

                if (type == "IEND") // anything after the end is dropped
                    return output.ToArray();
            }

            return null; // no IEND: truncated or not a PNG
        }

        #endregion

        #region WEBP

        private static byte[]? CleanWebp(ReadOnlySpan<byte> data)
        {
            var riffSize = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(4, 4));
            if (riffSize < 4 || 8 + (long)riffSize > data.Length)
                return null;

            using var chunks = new MemoryStream(data.Length);
            var pos = 12;
            var end = 8 + (int)riffSize;
            var hasImage = false;
            while (pos + 8 <= end)
            {
                var fourCc = System.Text.Encoding.ASCII.GetString(data.Slice(pos, 4));
                var size = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(pos + 4, 4));
                var padded = size + (size & 1);
                if (pos + 8 + (long)padded > end)
                    return null;

                var chunk = data.Slice(pos, 8 + (int)padded).ToArray();
                switch (fourCc)
                {
                    case "EXIF":
                    case "XMP ":
                        break; // metadata: dropped
                    case "VP8X":
                        if (size >= 1)
                            chunk[8] &= unchecked((byte)~0x0C); // clear the "has EXIF" (0x08) and "has XMP" (0x04) flags
                        chunks.Write(chunk);
                        break;
                    default:
                        hasImage |= fourCc is "VP8 " or "VP8L" or "ANMF";
                        chunks.Write(chunk);
                        break;
                }

                pos += 8 + (int)padded;
            }

            if (!hasImage)
                return null;

            var body = chunks.ToArray();
            var result = new byte[12 + body.Length];
            "RIFF"u8.CopyTo(result);
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), (uint)(4 + body.Length));
            "WEBP"u8.CopyTo(result.AsSpan(8));
            body.CopyTo(result.AsSpan(12));
            return result;
        }

        #endregion
    }
}
