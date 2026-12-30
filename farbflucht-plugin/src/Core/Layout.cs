using System;

namespace Farbflucht.Core
{
    /// <summary>Where things stand in the picture. Without the game, so it can be tested.</summary>
    public static class Layout
    {
        /// Room above the floor that must be visible: the uppermost box with a figure and its hat.
        public const double Needed = (Track.Boxes - 1) * Track.BoxHeight + 2.1;

        /// <summary>Half the height of the picture and the height of its middle. The picture is as wide as the race computes it; on very wide screens
        /// it shows more at the sides, otherwise the upper boxes would be cut off. The floor lies above the bar with the points.</summary>
        public static void View(double aspect, double bar, out double half, out double middle)
        {
            half = Math.Max(Sim.Width / aspect, Needed / (1 - bar)) / 2;
            middle = half * (1 - 2 * bar);
        }

        /// <summary>Moves names upwards until none covers another one. Lower names keep their place.
        /// Where the picture ends (ceiling) the search goes downwards instead.</summary>
        public static void Stack(double[] x, double[] y, double[] width, bool[] shown, double height, double ceiling = double.MaxValue)
        {
            var order = new int[x.Length]; for (int i = 0; i < order.Length; i++) { order[i] = i; if (shown[i]) y[i] = Math.Min(y[i], ceiling); }
            var keys = (double[])y.Clone(); Array.Sort(keys, order);
            for (int n = 0; n < order.Length; n++)
            {
                int i = order[n]; if (!shown[i]) continue;
                double way = height;
                for (bool moved = true; moved;)
                {
                    moved = false;
                    for (int k = 0; k < n; k++)
                    {
                        int o = order[k];
                        if (!shown[o] || Math.Abs(x[o] - x[i]) >= (width[o] + width[i]) / 2 || Math.Abs(y[o] - y[i]) >= height - 1e-6) continue;
                        y[i] = y[o] + way; moved = true;
                        if (y[i] > ceiling) { y[i] = ceiling; way = -height; }
                    }
                }
            }
        }

        /// <summary>How far a colour must go towards white (0 to 1) so that it is readable with a black outline.</summary>
        public static double Lighten(double r, double g, double b)
        {
            double light = .3 * r + .59 * g + .11 * b;
            return light >= .62 ? 0 : (.62 - light) / (1 - light);
        }
    }
}
