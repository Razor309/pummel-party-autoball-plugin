using System;
using System.Threading.Tasks;

namespace BlobVolley.Look
{
    /// <summary>A finished picture, 4 bytes per point (red, green, blue, alpha), first row at the bottom.</summary>
    public sealed class Picture
    {
        public readonly int Width, Height;
        public readonly byte[] Data;
        public Picture(int width, int height, byte[] data) { Width = width; Height = height; Data = data; }
    }

    /// <summary>Paints into memory. Unit: height of the picture, (0, 0) = bottom left.</summary>
    public sealed class Canvas
    {
        public readonly int Width, Height;
        public readonly float Wide;                 // width in units
        readonly Rgba[] _p;

        public Canvas(int width, int height) { Width = width; Height = height; Wide = width / (float)height; _p = new Rgba[width * height]; }

        /// <summary>Sets every point. The function must not depend on others, rows are computed at the same time.</summary>
        public void Fill(Func<float, float, Rgba, Rgba> color)
        {
            Parallel.For(0, Height, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, y =>
            {
                for (int x = 0; x < Width; x++) { int i = y * Width + x; _p[i] = color((x + 0.5f) / Height, (y + 0.5f) / Height, _p[i]); }
            });
        }

        public Rgba this[int x, int y] => _p[y * Width + x];

        /// <summary>Straight stroke with round ends, w = half width at both ends.</summary>
        public void Stroke(float x0, float y0, float x1, float y1, float w0, float w1, Rgba c)
        {
            float h = Height, most = Math.Max(w0, w1) + 1 / h, dx = x1 - x0, dy = y1 - y0, len = Math.Max(1e-9f, dx * dx + dy * dy);
            int fromX = Math.Max(0, (int)((Math.Min(x0, x1) - most) * h)), toX = Math.Min(Width - 1, (int)((Math.Max(x0, x1) + most) * h));
            int fromY = Math.Max(0, (int)((Math.Min(y0, y1) - most) * h)), toY = Math.Min(Height - 1, (int)((Math.Max(y0, y1) + most) * h));
            for (int y = fromY; y <= toY; y++)
                for (int x = fromX; x <= toX; x++)
                {
                    float px = (x + 0.5f) / h - x0, py = (y + 0.5f) / h - y0, t = Math.Max(0, Math.Min(1, (px * dx + py * dy) / len));
                    float ex = px - t * dx, ey = py - t * dy, d = (float)Math.Sqrt(ex * ex + ey * ey);
                    float cover = Math.Max(0, Math.Min(1, (w0 + (w1 - w0) * t - d) * h + 0.5f)) * c.A;
                    if (cover > 0) { int i = y * Width + x; _p[i] = Over(_p[i], c, cover); }
                }
        }

        public static Rgba Over(Rgba below, Rgba c, float cover)
            => new Rgba(below.R + (c.R - below.R) * cover, below.G + (c.G - below.G) * cover, below.B + (c.B - below.B) * cover, below.A + (1 - below.A) * cover);

        public Picture Finish()
        {
            var d = new byte[_p.Length * 4];
            for (int i = 0; i < _p.Length; i++) { d[4 * i] = Byte(_p[i].R); d[4 * i + 1] = Byte(_p[i].G); d[4 * i + 2] = Byte(_p[i].B); d[4 * i + 3] = Byte(_p[i].A); }
            return new Picture(Width, Height, d);
        }

        static byte Byte(float f) => (byte)(Math.Max(0, Math.Min(1, f)) * 255 + 0.5f);
    }

    /// <summary>Soft random patterns, always the same.</summary>
    public static class Noise
    {
        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u;
                h = (h ^ h >> 13) * 1274126177u;
                return ((h ^ h >> 16) & 0xffffff) / 16777215f;
            }
        }

        /// <summary>0 to 1, one hill about every unit.</summary>
        public static float At(float x, float y)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float a = Hash(ix, iy), b = Hash(ix + 1, iy), c = Hash(ix, iy + 1), d = Hash(ix + 1, iy + 1);
            return a + (b - a) * fx + (c - a + (a - b - c + d) * fx) * fy;
        }

        /// <summary>Several layers, each finer and weaker.</summary>
        public static float Cloud(float x, float y, int layers)
        {
            float sum = 0, weight = 0.5f, all = 0;
            for (int i = 0; i < layers; i++) { sum += At(x, y) * weight; all += weight; weight *= 0.5f; x = x * 2.03f + 17.3f; y = y * 2.03f + 9.1f; }
            return sum / all;
        }
    }
}
