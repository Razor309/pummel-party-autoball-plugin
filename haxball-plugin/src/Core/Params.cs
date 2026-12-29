using System;

namespace Scheibenkick.Core
{
    /// <summary>Index of every tunable value. The order is the wire format: only append, never reorder (or raise Wire.Version).</summary>
    public enum P
    {
        Accel, KickAccel, DiscDamping, BallDamping, KickForce, KickReach,
        BallBounce, DiscBounce, PostBounce, WallBounce, NetBounce,
        DiscRadius, BallRadius, PostRadius,
        FieldFew, FieldMany, GoalSmall, GoalClassic, GoalBig, SpawnSmall, SpawnClassic, SpawnBig,
        PlaySeconds, OvertimeSeconds, GoalLimit, GoalPause, KickoffLimit,
        FillBot, Ahead, ViewWidth, CameraGlide,
        Count
    }

    public sealed class ParamDef
    {
        public readonly string Section, Text;
        public readonly float Default, Min, Max;
        public ParamDef(string section, float def, float min, float max, string text)
        { Section = section; Default = def; Min = min; Max = max; Text = text; }
    }

    /// <summary>One table for defaults, limits, config file and network transfer. The host's values apply to everyone.
    /// Physics is in the units of the original (1 disc = 30 wide) and per step (60 per second).</summary>
    public sealed class Params
    {
        public static readonly ParamDef[] Defs =
        {
            new ParamDef("Scheibe", 0.1f, 0.05f, 0.2f, "Beschleunigung je Schritt"),
            new ParamDef("Scheibe", 0.07f, 0.03f, 0.2f, "Beschleunigung je Schritt, solange der Schuss bereit ist"),
            new ParamDef("Scheibe", 0.96f, 0.9f, 0.99f, "Dämpfung der Scheibe je Schritt"),
            new ParamDef("Ball", 0.99f, 0.9f, 0.999f, "Dämpfung des Balls je Schritt"),
            new ParamDef("Ball", 5f, 3f, 9f, "Schusskraft"),
            new ParamDef("Ball", 4f, 1f, 10f, "Reichweite des Schusses (Lücke zwischen Scheibe und Ball)"),
            new ParamDef("Abprall", 0.5f, 0f, 1f, "Ball"),
            new ParamDef("Abprall", 0.5f, 0f, 1f, "Scheibe"),
            new ParamDef("Abprall", 0.5f, 0f, 1f, "Pfosten"),
            new ParamDef("Abprall", 1f, 0f, 1f, "Bande"),
            new ParamDef("Abprall", 0.1f, 0f, 1f, "Netz"),
            new ParamDef("Größen", 15f, 8f, 25f, "Radius der Scheiben"),
            new ParamDef("Größen", 10f, 5f, 18f, "Radius des Balls"),
            new ParamDef("Größen", 8f, 3f, 15f, "Radius der Pfosten"),
            new ParamDef("Feld", 1f, 0f, 2f, "Feld bis 6 Spieler (0 = klein, 1 = mittel, 2 = groß)"),
            new ParamDef("Feld", 2f, 0f, 2f, "Feld ab 7 Spielern (0 = klein, 1 = mittel, 2 = groß)"),
            new ParamDef("Feld", 110f, 80f, 200f, "Torbreite auf dem kleinen Feld"),
            new ParamDef("Feld", 128f, 80f, 240f, "Torbreite auf dem mittleren Feld"),
            new ParamDef("Feld", 225f, 80f, 300f, "Torbreite auf dem großen Feld (Original: 160)"),
            new ParamDef("Feld", 200f, 100f, 270f, "Startplatz auf dem kleinen Feld, Abstand zur Mitte"),
            new ParamDef("Feld", 277f, 100f, 330f, "Startplatz auf dem mittleren Feld, Abstand zur Mitte"),
            new ParamDef("Feld", 350f, 100f, 500f, "Startplatz auf dem großen Feld, Abstand zur Mitte"),
            new ParamDef("Ablauf", 120f, 30f, 300f, "Spielzeit in Sekunden"),
            new ParamDef("Ablauf", 30f, 0f, 120f, "Verlängerung bei Gleichstand in Sekunden, das nächste Tor gewinnt"),
            new ParamDef("Ablauf", 3f, 1f, 10f, "So viele Tore beenden das Spiel"),
            new ParamDef("Ablauf", 2.5f, 1f, 5f, "Pause nach einem Tor in Sekunden"),
            new ParamDef("Ablauf", 3f, 0f, 15f, "Nach so vielen Sekunden fällt die Sperre beim Anstoß, auch ohne Ballkontakt"),
            new ParamDef("Ablauf", 1f, 0f, 1f, "Ersatzbot für das kleinere Team (1 = an, 0 = aus)"),
            new ParamDef("Online", 100f, 0f, 200f, "So viele Millisekunden werden fremde Scheiben vorausgerechnet"),
            new ParamDef("Kamera", 950f, 700f, 1300f, "Sichtbare Breite auf dem großen Feld"),
            new ParamDef("Kamera", 0.2f, 0f, 2f, "Nachgleiten in Sekunden"),
        };

        readonly float[] _v = new float[(int)P.Count];

        public Params() { for (int i = 0; i < _v.Length; i++) _v[i] = Defs[i].Default; }

        public float this[P p] { get => _v[(int)p]; set => _v[(int)p] = value; }

        /// <summary>Forces every value into its range.</summary>
        public Params Sanitize()
        {
            for (int i = 0; i < _v.Length; i++)
            {
                float x = _v[i];
                _v[i] = float.IsNaN(x) || float.IsInfinity(x) ? Defs[i].Default : M.Clamp(x, Defs[i].Min, Defs[i].Max);
            }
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
