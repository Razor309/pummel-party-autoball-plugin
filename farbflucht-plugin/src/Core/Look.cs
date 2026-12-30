using System;

namespace Farbflucht.Core
{
    /// <summary>Measures of the picture that the plugin and the preview without the game share.</summary>
    public static class Look
    {
        public const double ShadowWide = .5, ShadowDark = .22;       // the new colour lies like a sheet of paper on the old one
        public const double EdgeHigh = .07;                          // light line on top of black parts

        /// <summary>How often the marks repeat on a bar or pillar. Always whole pieces, so none is cut off at the ends.</summary>
        public static void Marks(in Part q, out double across, out double up)
        {
            double w = q.X1 - q.X0, h = q.Y1 - q.Y0; bool bar = h < .6;
            double marks = Math.Max(1, Math.Round(w / (bar ? h : .75)));          // side by side; one piece of the picture has two
            across = marks / 2; up = bar ? 1 : Math.Max(1, Math.Round(h / (w / marks)));
        }
    }
}
