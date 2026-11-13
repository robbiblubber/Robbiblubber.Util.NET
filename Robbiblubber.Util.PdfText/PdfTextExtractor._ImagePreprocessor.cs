namespace Robbiblubber.Util.PdfText;



partial class PdfTextExtractor
{
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    // [class] _ImagePreprocessor                                                                                       //
    //////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
    
    /// <summary>This class provides image preprocessing methods for OCR.</summary>
    internal static class _ImagePreprocessor
    {
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        // public static methods                                                                                        //
        //////////////////////////////////////////////////////////////////////////////////////////////////////////////////
        
        /// <summary>Binarizes an image using Otsu's method.</summary>
        /// <param name="pixelsData">The image pixel data in BGRA or BGR format.</param>
        /// <param name="width">The width of the image.</param>
        /// <param name="height">The height of the image.</param>
        public static void BinarizeOtsu(byte[] pixelsData, int width, int height)
        {
            int pixels = width * height;
            if(pixels == 0) return;

            int bpp = pixelsData.Length / pixels;
            if(bpp < 3) return;

            int[] hist = new int[256];
            for(int i = 0; i < pixels; i++)
            {
                int v = i * bpp;
                int gray = ((pixelsData[v] * 29 + pixelsData[v + 1] * 150 + pixelsData[v + 2] * 77) >> 8);
                if(gray > 255) gray = 255;

                hist[gray]++;
            }

            long total = pixels;
            long sumAll = 0;
            
            for(int i = 0; i < 256; i++) { sumAll += (long) i * hist[i]; }

            long sumB = 0, wB = 0;
            double maxVar = -1;
            int threshold = 127;
            
            for(int t = 0; t < 256; t++)
            {
                wB += hist[t];
                if(wB == 0) continue;
                
                long wF = total - wB;
                if(wF == 0) break;

                sumB += (long) t * hist[t];

                double mB = (double) sumB / wB;
                double mF = (double) (sumAll - sumB) / wF;
                double between = (double) wB * wF * (mB - mF) * (mB - mF);
                
                if(between > maxVar) { maxVar = between; threshold = t; }
            }

            for(int p = 0; p < pixels; p++)
            {
                int v = p * bpp;
                int gray = (pixelsData[v] * 29 + pixelsData[v + 1] * 150 + pixelsData[v + 2] * 77) >> 8;
                byte w = (byte) (gray > threshold ? 255 : 0);

                for(int k = 0; k < 3 && k < bpp; k++) { pixelsData[v + k] = w; }
            }
        }


        /// <summary>Rotates an image by a specified number of quarter turns.</summary>
        /// <param name="src">The source image pixel data in BGRA or BGR format.</param>
        /// <param name="width">The width of the source image.</param>
        /// <param name="height">The height of the source image.</param>
        /// <param name="quarterTurns">The number of quarter turns to rotate the image (0-3).</param>
        /// <returns>Returns a tuple containing the rotated image data, width, and height.</returns>
        public static (byte[] Data, int Width, int Height) Rotate(byte[] src, int width, int height, int quarterTurns)
        {
            int pixels = width * height;
            if(pixels == 0) { return (src, width, height); }

            int bpp = src.Length / pixels;
            quarterTurns &= 3;
            if(quarterTurns == 0) return (src, width, height);

            var (nw, nh) = ((quarterTurns == 2) ? (width, height) : (height, width));
            byte[] dst = new byte[src.Length];

            for(int sy = 0; sy < height; sy++)
            {
                for(int sx = 0; sx < width; sx++)
                {
                    int dx, dy;
                    switch (quarterTurns)
                    {
                        case 1: dx = height - 1 - sy; dy = sx; break;
                        case 2: dx = width - 1 - sx; dy = height - 1 - sy; break;
                        default: dx = sy; dy = width - 1 - sx; break;
                    }

                    int si = (sy * width + sx) * bpp;
                    int di = (dy * nw + dx) * bpp;
                    for(int i = 0; i < bpp; i++) { dst[di + i] = src[si + i]; }
                }
            }

            return (dst, nw, nh);
        }
    }
}
