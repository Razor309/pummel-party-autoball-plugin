using System.Collections.Generic;
using System.Linq;

namespace Dodgeball.Core
{
    /// <summary>The last few messages, newest at the bottom. Each disappears by itself.</summary>
    public sealed class News
    {
        const int Lines = 3; const float Seconds = 6;
        readonly List<(string Text, float Left)> _lines = new List<(string, float)>();

        public string Text { get; private set; } = "";

        public void Add(string line)
        {
            _lines.Add((line, Seconds));
            if (_lines.Count > Lines) _lines.RemoveAt(0);
            Write();
        }

        public void Step(float seconds)
        {
            if (_lines.Count == 0) return;
            for (int i = 0; i < _lines.Count; i++) _lines[i] = (_lines[i].Text, _lines[i].Left - seconds);
            if (_lines.RemoveAll(l => l.Left <= 0) > 0) Write();
        }

        /// <summary>The colour of a player, mixed with white until it can be read on the dark floor.</summary>
        public static Vec3 Readable(Vec3 c)
        {
            const float Enough = 0.55f;
            float light = 0.2126f * c.X + 0.7152f * c.Y + 0.0722f * c.Z;
            return light >= Enough ? c : c + (new Vec3(1, 1, 1) - c) * ((Enough - light) / (1 - light));
        }

        void Write() => Text = string.Join("\n", _lines.Select(l => l.Text));
    }
}
