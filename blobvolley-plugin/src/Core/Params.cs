using System;

namespace BlobVolley.Core
{
    /// <summary>Index of every tunable value. The order is the wire format: only append, never reorder.</summary>
    public enum P
    {
        Rate, Half1, Half2, Half3, Half4, NetHeight,
        BallRadius, BallGravity, HitSpeed,
        RunSpeed, JumpSpeed, BlobGravity, HoldGravity,
        Touches, TouchLock, ServeHeight, ServeHang, Pause,
        PointsToWin, TimeLimit, RampStart, RampStep, RampMax, ExtraHalf,
        Count
    }

    public sealed class ParamDef
    {
        public readonly string Section, Text;
        public readonly float Default, Min, Max;
        public ParamDef(string section, float def, float min, float max, string text)
        { Section = section; Default = def; Min = min; Max = max; Text = text; }
    }

    /// <summary>One table for defaults, limits, config file and network transfer. The host's values apply to everyone.</summary>
    public sealed class Params
    {
        // Physics values are those of the original at a scale of 50 of its points = 1 unit.
        public static readonly ParamDef[] Defs =
        {
            new ParamDef("Ablauf", 75f, 50f, 120f, "Spieltempo in Rechenschritten pro Sekunde (alles wird gleich schneller oder langsamer)"),
            new ParamDef("Feld", 8f, 7f, 18f, "Breite einer Hälfte, kleineres Team mit 1 Spieler"),
            new ParamDef("Feld", 10f, 7f, 18f, "Breite einer Hälfte, kleineres Team mit 2 Spielern"),
            new ParamDef("Feld", 12f, 7f, 18f, "Breite einer Hälfte, kleineres Team mit 3 Spielern"),
            new ParamDef("Feld", 14f, 7f, 18f, "Breite einer Hälfte, kleineres Team mit 4 Spielern"),
            new ParamDef("Feld", 4.46f, 3f, 6f, "Höhe des Netzes"),
            new ParamDef("Ball", 0.63f, 0.4f, 1f, "Ballradius"),
            new ParamDef("Ball", 32.2875f, 15f, 60f, "Schwerkraft des Balls"),
            new ParamDef("Ball", 19.68375f, 14f, 28f, "Tempo des Balls nach jeder Berührung"),
            new ParamDef("Blob", 6.75f, 4f, 12f, "Lauftempo am Boden und in der Luft"),
            new ParamDef("Blob", 22.65f, 15f, 30f, "Tempo beim Absprung"),
            new ParamDef("Blob", 102.965f, 50f, 160f, "Schwerkraft des Blobs"),
            new ParamDef("Blob", 0.5f, 0.3f, 1f, "Anteil der Schwerkraft, solange die Sprungtaste gehalten wird"),
            new ParamDef("Regeln", 3f, 1f, 5f, "Erlaubte Berührungen je Team"),
            new ParamDef("Regeln", 0.15f, 0.05f, 0.4f, "So lange zählt eine weitere Berührung desselben Teams nicht (Sekunden)"),
            new ParamDef("Aufschlag", 3.99f, 3f, 6f, "Höhe des Balls beim Aufschlag"),
            new ParamDef("Aufschlag", 3f, 1f, 10f, "Nach so vielen Sekunden fällt der Ball von selbst"),
            new ParamDef("Ablauf", 0.9f, 0.3f, 3f, "Pause nach einem Punkt in Sekunden"),
            new ParamDef("Ablauf", 7f, 3f, 21f, "Punkte zum Sieg"),
            new ParamDef("Ablauf", 120f, 60f, 300f, "Zeitgrenze in Sekunden, der laufende Ballwechsel wird noch gespielt"),
            new ParamDef("Tempo", 12f, 5f, 60f, "Ab so vielen Sekunden wird ein Ballwechsel schneller"),
            new ParamDef("Tempo", 5f, 0f, 10f, "Zusätzliche Rechenschritte pro Sekunde alle 2 Sekunden (0 = aus)"),
            new ParamDef("Tempo", 120f, 75f, 150f, "Höchstes Spieltempo im Ballwechsel"),
            new ParamDef("Feld", 0.5f, 0f, 4f, "So viel breiter ist die Hälfte des größeren Teams"),
        };

        readonly float[] _v = new float[(int)P.Count];

        public Params() { for (int i = 0; i < _v.Length; i++) _v[i] = Defs[i].Default; }

        public float this[P p] { get => _v[(int)p]; set => _v[(int)p] = value; }

        /// <summary>
        /// Width of the half of a team. Both halves depend on the smaller team: a wide half is a burden,
        /// because the ball flies only 12 units far, and one more player hardly makes up for that.
        /// </summary>
        public float Half(int own, int others) =>
            this[P.Half1 + Math.Max(0, Math.Min(3, Math.Min(own, others) - 1))] + (own > others ? this[P.ExtraHalf] : 0f);

        /// <summary>Forces every value into its range.</summary>
        public Params Sanitize()
        {
            for (int i = 0; i < _v.Length; i++)
            {
                float x = _v[i];
                _v[i] = float.IsNaN(x) || float.IsInfinity(x) ? Defs[i].Default : M.Clamp(x, Defs[i].Min, Defs[i].Max);
            }
            this[P.Touches] = (float)Math.Round(this[P.Touches]);
            this[P.PointsToWin] = (float)Math.Round(this[P.PointsToWin]);
            this[P.RampMax] = Math.Max(this[P.RampMax], this[P.Rate]);
            return this;
        }

        public float[] ToArray() => (float[])_v.Clone();

        public static Params FromArray(float[] values)
        {
            var p = new Params();
            Array.Copy(values, p._v, Math.Min(values.Length, p._v.Length));
            return p.Sanitize();
        }

        public bool SameAs(Params o)
        {
            for (int i = 0; i < _v.Length; i++) if (_v[i] != o._v[i]) return false;
            return true;
        }
    }
}
