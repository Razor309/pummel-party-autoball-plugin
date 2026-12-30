using System;
using System.Collections.Generic;

namespace Farbflucht.Core
{
    /// The first four are also the order in which the background changes.
    public enum Hue : byte { Green, Purple, Orange, Blue, Black }

    public struct Part
    {
        public double X0, X1, Y0, Y1;
        public Hue Hue;
    }

    /// <summary>A course: rectangles only. Black ones are always solid.</summary>
    public sealed class Track
    {
        public const int Boxes = 8;
        public const double BoxHeight = 2.0, StartX = 2.5;

        public readonly string Name;
        public readonly Part[] Parts;
        public readonly double Goal, End;
        readonly int[][] _near;                      // per unit of length: every part a figure there can touch in one step
        const int Margin = 2;

        Track(string name, List<Part> parts, double goal, double end)
        {
            Name = name; Parts = parts.ToArray(); Goal = goal; End = end;
            _near = new int[(int)Math.Ceiling(end) + 1][];
            for (int c = 0; c < _near.Length; c++)
            {
                var l = new List<int>();
                for (int i = 0; i < Parts.Length; i++) if (Parts[i].X1 > c - Margin && Parts[i].X0 < c + 1 + Margin) l.Add(i);
                _near[c] = l.ToArray();
            }
        }

        public int[] Near(double x) => _near[x < 0 ? 0 : x >= _near.Length ? _near.Length - 1 : (int)x];

        public static double BoxFloor(int box) => box % Boxes * BoxHeight;

        /// <summary>First course. Same numbers as rennen.py except for the lower boxes, the tests compare both.</summary>
        public static Track Stadtrand()
        {
            const Hue G = Hue.Green, L = Hue.Purple, O = Hue.Orange, B = Hue.Blue, K = Hue.Black;
            var s = new List<Part>();
            void Block(double x0, double x1, double y0, double y1, Hue c = K) => s.Add(new Part { X0 = x0, X1 = x1, Y0 = y0, Y1 = y1, Hue = c });
            void Bar(double x, double y, Hue c, double w = 4.2) => Block(x - w / 2, x + w / 2, y - .35, y, c);

            // start: boxes on top of each other, safe floor, four bars to try out
            Block(-1, 0, -3, 19); Block(0, 28, -3, 0);
            for (int i = 1; i < Boxes; i++) Block(0, 5, i * BoxHeight - .15, i * BoxHeight);
            Bar(14, 2.8, O); Bar(21, 2.8, L); Bar(17.5, 5.6, B); Bar(24.5, 5.6, G);
            // colour doors: two pillars with two passages each
            Block(28, 56, -3, 0);
            foreach (var (x, lo, hi) in new[] { (35.0, G, O), (47.0, L, B) })
            {
                Block(x, x + 1.2, 0, 2.6, lo); Block(x - .6, x + 1.8, 2.6, 3.2); Block(x, x + 1.2, 3.2, 6.2, hi); Block(x - .6, x + 1.8, 6.2, 19);
            }
            Bar(31.5, 2.9, B, 3.4); Bar(43, 2.9, O, 3.4);
            // grid over the abyss
            foreach (var (x, y, c) in new[] { (59.5, 0, O), (66.5, 0, K), (73.5, 0, B), (80.5, 0, K), (63, 2.8, G), (70, 2.8, L), (77, 2.8, G), (59.5, 5.6, L), (66.5, 5.6, B), (73.5, 5.6, O), (80.5, 5.6, L) }) Bar(x, y, c);
            // pillars over the abyss
            foreach (var (x, y, c) in new[] { (88, 1, B), (94.5, 2.5, K), (101, 1, G), (107.5, 3, L), (114, 1.5, O), (120.5, 3, K) }) Block(x - 1.6, x + 1.6, -3, y, c);
            Bar(98, 5.6, O, 3.6); Bar(111, 6.2, B, 3.6);
            // two ways: steps below, coloured shortcut above
            Block(124.5, 148, -3, 0); Block(130, 133, 0, 2.4); Block(137, 140, 0, 4.2); Block(144, 146, 0, 2.4);
            foreach (var (x, c) in new[] { (126, G), (131.5, O), (137, L), (142.5, B), (148, G) }) Bar(x, 7.2, c);
            Bar(150.8, 1.2, O, 3); Bar(156, 2.4, L, 3.6); Block(160, 176, -3, 1.5);
            return new Track("Stadtrand", s, 170, 176);
        }
    }
}
