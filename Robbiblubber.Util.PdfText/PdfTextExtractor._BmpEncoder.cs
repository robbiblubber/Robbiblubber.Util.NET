namespace Robbiblubber.Util.PdfText;

using System.Buffers.Binary;



partial class PdfTextExtractor
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _BmpEncoder                                                                                              //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    
    /// <summary>This class provides methods for encoding BGR(A) images into BMP format.</summary>
    protected static class _BmpEncoder
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // private constants                                                                                            //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        
        /// <summary>Size of the BITMAPFILEHEADER in bytes.</summary>
        private const int HEADER_SIZE = 14;

        /// <summary>Size of the BITMAPINFOHEADER in bytes.</summary>
        private const int INFO_HEADER_SIZE = 40;



        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public static methods                                                                                        //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////

        /// <summary>Encodes BGR or BGRA pixel data into a 32bpp BMP image.</summary>
        /// <param name="pixels">The input pixel data in BGR (3 bytes) or BGRA (4 bytes) format. The bytes per pixel are derived from the buffer length.</param>
        /// <param name="width">The width of the image in pixels.</param>
        /// <param name="height">The height of the image in pixels.</param>
        /// <param name="dpi">The resolution of the image in dots per inch.</param>
        /// <returns>Returns the encoded BMP image as a byte array.</returns>
        public static byte[] Encode(ReadOnlySpan<byte> pixels, int width, int height, int dpi)
        {
            int pixelCount = width * height;
            if(pixelCount <= 0) { throw new ArgumentException("Width and height must be positive."); }

            int bpp = pixels.Length / pixelCount;
            if(bpp is not (3 or 4)) { throw new ArgumentException($"Expected 3 or 4 bytes per pixel, got {bpp} (buffer {pixels.Length} bytes for {pixelCount} pixels)."); }

            int pixelDataSize = pixelCount * 4;
            int fileSize = HEADER_SIZE + INFO_HEADER_SIZE + pixelDataSize;
            int ppm = (int) Math.Round(dpi * 39.3701);

            byte[] rval = new byte[fileSize];
            Span<byte> span = rval.AsSpan();

            span[0] = (byte) 'B';
            span[1] = (byte) 'M';
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(2), fileSize);
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(10), HEADER_SIZE + INFO_HEADER_SIZE);

            Span<byte> info = span.Slice(HEADER_SIZE);
            BinaryPrimitives.WriteInt32LittleEndian(info.Slice(0), INFO_HEADER_SIZE);
            BinaryPrimitives.WriteInt32LittleEndian(info.Slice(4), width);
            BinaryPrimitives.WriteInt32LittleEndian(info.Slice(8), -height);
            BinaryPrimitives.WriteInt16LittleEndian(info.Slice(12), 1);
            BinaryPrimitives.WriteInt16LittleEndian(info.Slice(14), 32);
            BinaryPrimitives.WriteInt32LittleEndian(info.Slice(16), 0);
            BinaryPrimitives.WriteInt32LittleEndian(info.Slice(20), pixelDataSize);
            BinaryPrimitives.WriteInt32LittleEndian(info.Slice(24), ppm);
            BinaryPrimitives.WriteInt32LittleEndian(info.Slice(28), ppm);
            BinaryPrimitives.WriteInt32LittleEndian(info.Slice(32), 0);
            BinaryPrimitives.WriteInt32LittleEndian(info.Slice(36), 0);

            Span<byte> dst = span.Slice(HEADER_SIZE + INFO_HEADER_SIZE);

            if(bpp == 4)
            {
                pixels.Slice(0, pixelDataSize).CopyTo(dst);
            }
            else
            {
                for(int p = 0; p < pixelCount; p++)
                {
                    int s = p * 3, d = p * 4;

                    dst[d]     = pixels[s];
                    dst[d + 1] = pixels[s + 1];
                    dst[d + 2] = pixels[s + 2];
                    dst[d + 3] = 255;
                }
            }

            return rval;
        }
    }
}