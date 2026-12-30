using System;
using System.Collections.Generic;

namespace Pfeilhagel.Core
{
    /// <summary>One house of tiles, 42 x 24. Open edges are connected: out on the right means in on the left, the same for top and bottom.
    /// Every distance in the whole core goes through Delta, so nobody forgets the edge.</summary>
    public sealed class Level
    {
        public const int W = 42, H = 24;
        public const float Skin = 0.001f;
        readonly byte[] _t = new byte[W * H];
        public readonly string Name;
        public readonly Vec[] Spawns, Pods;

        /// <summary>half: 24 rows of 21 characters, top row first, the right half is the mirror image.
        /// # block, - thin platform (its surface is the upper edge of the tile), S start, C seed pod, . empty</summary>
        public Level(string name, string half)
        {
            Name = name; var rows = half.Replace("\r", "").Trim('\n').Split('\n');
            if (rows.Length != H) throw new ArgumentException($"{name}: {rows.Length} Zeilen statt {H}");
            var s = new List<Vec>(); var c = new List<Vec>();
            for (int r = 0; r < H; r++)
            {
                if (rows[r].Length != W / 2) throw new ArgumentException($"{name}, Zeile {r + 1}: {rows[r].Length} Zeichen statt {W / 2}");
                for (int k = 0; k < W; k++)
                {
                    char ch = rows[r][k < W / 2 ? k : W - 1 - k]; int y = H - 1 - r;
                    _t[y * W + k] = (byte)(ch == '#' ? 1 : ch == '-' ? 2 : 0);
                    if (ch == 'S') s.Add(new Vec(k + 0.5f, y)); if (ch == 'C') c.Add(new Vec(k + 0.5f, y));
                }
            }
            Spawns = s.ToArray(); Pods = c.ToArray();
        }

        public int Tile(int x, int y) => _t[M.Mod(y, H) * W + M.Mod(x, W)];
        public bool Solid(int x, int y) => Tile(x, y) == 1;
        public bool Solid(Vec p) => Solid(M.Floor(p.X), M.Floor(p.Y));
        /// Something to stand on under this tile?
        public bool Floor(int x, int y) => Tile(x, y) != 1 && Tile(x, y - 1) != 0;

        public static Vec Wrap(Vec p) => new Vec(M.Mod(p.X, W), M.Mod(p.Y, H));

        /// <summary>The shortest way from a to b, also across the edge.</summary>
        public static Vec Delta(Vec a, Vec b)
        {
            float x = M.Mod(b.X - a.X + W / 2f, W) - W / 2f, y = M.Mod(b.Y - a.Y + H / 2f, H) - H / 2f;
            return new Vec(x, y);
        }

        /// <summary>Moves a body (position = middle of the feet). Never more than one tile at once. True = it has bumped into something.</summary>
        public bool MoveX(ref Vec p, float dx, float half, float height)
        {
            if (dx == 0) return false;
            int side = dx > 0 ? 1 : -1, col = M.Floor(p.X + dx + side * half);
            for (int y = M.Floor(p.Y + Skin); y <= M.Floor(p.Y + height - Skin); y++)
                if (Solid(col, y)) { p.X = side > 0 ? col - half - Skin : col + 1 + half + Skin; return true; }
            p.X += dx; return false;
        }

        public bool MoveY(ref Vec p, float dy, float half, float height, bool through)
        {
            int a = M.Floor(p.X - half + Skin), b = M.Floor(p.X + half - Skin);
            if (dy > 0)
            {
                int row = M.Floor(p.Y + height + dy); bool left = Solid(a, row), right = Solid(b, row);
                // Slips past a corner instead of bumping the head on it.
                if (left != right && a != b)
                {
                    float push = left ? a + 1 + half - p.X : b - half - p.X;
                    if (Math.Abs(push) < 0.3f) { var q = p; if (!MoveX(ref q, push + Math.Sign(push) * Skin, half, height)) { p = q; p.Y += dy; return false; } }
                }
                if (left || right) { p.Y = row - height - Skin; return true; }
                p.Y += dy; return false;
            }
            int below = M.Floor(p.Y + dy);
            bool above = p.Y >= below + 1 - Skin;
            for (int x = a; x <= b; x++)
                if (Solid(x, below) || (!through && above && Tile(x, below) == 2)) { p.Y = below + 1; return true; }
            p.Y += dy; return false;
        }

        /// Free line between two points, blocks only.
        public bool Clear(Vec from, Vec way)
        {
            int n = Math.Max(1, (int)(way.Length / 0.25f));
            for (int i = 0; i <= n; i++) if (Solid(from + way * (i / (float)n))) return false;
            return true;
        }
    }
}
