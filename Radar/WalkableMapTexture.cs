namespace Radar
{
    using System;
    using System.Runtime.InteropServices;
    using System.Threading.Tasks;
    using SkiaSharp;

    internal static class WalkableMapTexture
    {
        private const int MaxPixels = 200_000_000;
        private const int MaxTextureSide = 8192;

        internal static bool TryDraw(
            SKBitmap image,
            byte[] walkable,
            int bytesPerRow,
            float[][] heights,
            float heightScale,
            uint rgba)
        {
            // Each byte holds two terrain cells. Check the packed size before doubling the stride.
            if (walkable == null || bytesPerRow <= 0 || bytesPerRow > walkable.Length ||
                walkable.Length > MaxPixels / 2 || heights == null || heights.Length == 0 ||
                !float.IsFinite(heightScale) || heightScale <= 0)
            {
                return false;
            }

            var edges = new MapEdgeDetector(walkable, bytesPerRow);
            var width = bytesPerRow * 2;
            var info = new SKImageInfo(width, edges.TotalRows, SKColorType.Rgba8888, SKAlphaType.Unpremul);
            if (!image.TryAllocPixels(info, SKBitmapAllocFlags.ZeroPixels))
            {
                return false;
            }

            // ImGui's packed color is RGBA in memory on Windows x64, with straight alpha.
            var stride = image.RowBytes / sizeof(uint);
            Parallel.For(0, Math.Min(heights.Length, edges.TotalRows), y =>
            {
                var row = heights[y];
                if (row == null)
                {
                    return;
                }

                var pixels = MemoryMarshal.Cast<byte, uint>(image.GetPixelSpan());
                var end = Math.Min(width, row.Length) - 1;
                for (var x = 1; x < end; x++)
                {
                    if (!edges.IsBorder(x, y) || !float.IsFinite(row[x]))
                    {
                        continue;
                    }

                    var height = (int)(row[x] / heightScale);
                    var imageX = x - height;
                    var imageY = y - height;
                    if (edges.IsInsideMapBoundary(imageX, imageY))
                    {
                        pixels[(imageY * stride) + imageX] = rgba;
                    }
                }
            });

            image.NotifyPixelsChanged();
            return true;
        }

        internal static SKSizeI GetUploadSize(int width, int height)
        {
            var longestSide = Math.Max(width, height);
            if (longestSide <= MaxTextureSide)
            {
                return new SKSizeI(width, height);
            }

            return new SKSizeI(
                Math.Max(1, (int)((long)width * MaxTextureSide / longestSide)),
                Math.Max(1, (int)((long)height * MaxTextureSide / longestSide)));
        }
    }
}
