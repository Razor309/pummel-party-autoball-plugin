using System;

namespace Sideswipe.Core
{
    /// <summary>Index of every tunable value. The order is the wire format: only append, never reorder (or raise Wire.Version).</summary>
    public enum P
    {
        ArenaWidth, ArenaHeight, CornerRadius, GoalBottom, GoalHeight,
        BallRadius, BallGravity, BallBounce, BallDrag, BallMaxSpeed, HitBounce,
        CarLength, CarHeight, GroundSpeed, GroundAccel, AirAccel, CarGravity, JumpSpeed, JumpHold, DodgeSpeed, CarMaxSpeed,
        TurnRate, RollRate, SnapTime, FlipDuration,
        BoostAccel, BoostUsePerSecond, BoostRefillPerSecond, ResetBoost, PadBoost, PadRespawn,
        ShotReach, WheelAngle, PurplePush, GoldPush, RedPush, PurpleWindow, GoldWindow, RedWindow,
        RamSpeed, RamForce,
        CameraMin, CameraMax, CameraMarginX, CameraMarginY, CameraGlide,
        KickoffDelay, GoalPause,
        // since version 6, used by the hoops mode. The defaults below leave Autoball as it was.
        Mode, RimHeight, HoopDepth, RimRadius, RimBounce, NetCurve, KickoffSpeed, SinkTime, ShortTeamBoost,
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
        public static readonly ParamDef[] Defs =
        {
            new ParamDef("Arena", 22.2f, 16f, 60f, "Breite der Arena"),
            new ParamDef("Arena", 12f, 8f, 30f, "Höhe der Arena"),
            new ParamDef("Arena", 2f, 0.5f, 6f, "Radius der runden Ecken"),
            new ParamDef("Arena", 3.4f, 0f, 20f, "Unterkante der Tore"),
            new ParamDef("Arena", 4.9f, 2f, 20f, "Höhe der Tore"),
            new ParamDef("Ball", 0.65f, 0.3f, 2.5f, "Ballradius"),
            new ParamDef("Ball", 4.6f, 0f, 60f, "Schwerkraft des Balls"),
            new ParamDef("Ball", 0.7f, 0f, 1f, "Abprallen an Wänden (0 = klebt, 1 = verlustfrei)"),
            new ParamDef("Ball", 0.1f, 0f, 2f, "Luftwiderstand"),
            new ParamDef("Ball", 30f, 5f, 60f, "Höchsttempo des Balls"),
            new ParamDef("Ball", 0.2f, 0f, 1.5f, "Abprallen vom Auto bei normaler Berührung (0 = weich)"),
            new ParamDef("Auto", 1f, 0.4f, 3f, "Länge des Autos"),
            new ParamDef("Auto", 0.45f, 0.2f, 1.5f, "Höhe des Autos"),
            new ParamDef("Auto", 6.8f, 2f, 30f, "Fahrtempo ohne Boost"),
            new ParamDef("Auto", 10f, 2f, 200f, "Beschleunigung an Boden, Wand und Decke ohne Boost"),
            new ParamDef("Auto", 3f, 0f, 100f, "Seitliches Lenken in der Luft ohne Boost"),
            new ParamDef("Auto", 4.6f, 2f, 80f, "Schwerkraft des Autos"),
            new ParamDef("Auto", 2.5f, 1f, 30f, "Sprungkraft, wenn man die Taste nur antippt"),
            new ParamDef("Auto", 10f, 0f, 100f, "Zusätzlicher Schub, solange die Sprungtaste gehalten wird (höchstens 0,2 Sekunden)"),
            new ParamDef("Auto", 5f, 2f, 40f, "Tempo beim Flip (zweiter Sprung mit Richtung)"),
            new ParamDef("Auto", 8.5f, 5f, 50f, "Höchsttempo mit Boost"),
            new ParamDef("Auto", 720f, 90f, 1500f, "Drehtempo der Nase in der Luft (Grad pro Sekunde)"),
            new ParamDef("Auto", 540f, 90f, 2000f, "Air Roll gehalten (Grad pro Sekunde)"),
            new ParamDef("Auto", 0.15f, 0.05f, 1f, "Dauer der halben Rolle in Sekunden"),
            new ParamDef("Auto", 0.45f, 0.1f, 1.5f, "Dauer eines Flips in Sekunden"),
            new ParamDef("Boost", 13f, 0f, 200f, "Schub. Muss über der Schwerkraft des Autos liegen, sonst fliegt es nicht"),
            new ParamDef("Boost", 36f, 1f, 500f, "Verbrauch pro Sekunde (Tank = 100)"),
            new ParamDef("Boost", 37f, 0f, 500f, "Auffüllen pro Sekunde, solange die Räder Boden, Wand oder Decke berühren"),
            new ParamDef("Boost", 30f, 0f, 100f, "Boost für einen Flip Reset am Ball"),
            new ParamDef("Boost", 0f, 0f, 100f, "Boost je Kugel in der Luft (0 = keine Kugeln, wie im Original)"),
            new ParamDef("Boost", 5f, 0.5f, 60f, "Sekunden, bis eine Kugel wieder da ist"),
            new ParamDef("Schüsse", 0.26f, 0f, 2f, "So nah müssen Nase, Räder oder Heck am Ball sein"),
            new ParamDef("Schüsse", 25f, 5f, 80f, "Räder müssen auf so viele Grad genau zum Ball zeigen (Flip Reset)"),
            new ParamDef("Schüsse", 6f, 0f, 40f, "Schub Purple Shot"),
            new ParamDef("Schüsse", 9f, 0f, 40f, "Schub Gold Shot"),
            new ParamDef("Schüsse", 14f, 0f, 40f, "Schub Red Shot und White Shot"),
            new ParamDef("Schüsse", 0.15f, 0.02f, 1f, "Zeitfenster Purple Shot in Sekunden nach dem Sprung"),
            new ParamDef("Schüsse", 0.2f, 0.02f, 1f, "Zeitfenster Gold Shot in Sekunden nach dem Flip"),
            new ParamDef("Schüsse", 0.25f, 0.02f, 1f, "Zeitfenster Red Shot und White Shot in Sekunden nach dem Flip"),
            new ParamDef("Rammen", 6f, 1f, 50f, "Ab diesem Aufpralltempo wird ein Auto weggerammt"),
            new ParamDef("Rammen", 0.8f, 0f, 3f, "Wucht beim Rammen (0 = aus)"),
            new ParamDef("Kamera", 12f, 6f, 60f, "Kleinste sichtbare Breite"),
            new ParamDef("Kamera", 24f, 8f, 80f, "Größte sichtbare Breite"),
            new ParamDef("Kamera", 6.3f, 0f, 20f, "Abstand von Ball und Auto zum linken und rechten Bildrand"),
            new ParamDef("Kamera", 3.2f, 0f, 20f, "Abstand von Ball und Auto zum oberen und unteren Bildrand"),
            new ParamDef("Kamera", 0.2f, 0f, 2f, "Nachgleiten in Sekunden"),
            new ParamDef("Ablauf", 3f, 0f, 5f, "Countdown vor dem Anstoß nach einem Tor in Sekunden"),
            new ParamDef("Ablauf", 1.8f, 0f, 6f, "Pause nach einem Tor in Sekunden"),
            new ParamDef("Korb", 0f, 0f, 1f, "Spielart: 0 = Tore, 1 = Körbe (ergibt sich aus der Mod)"),
            new ParamDef("Korb", 2.9f, 1.5f, 6f, "Höhe des Rings über dem Boden"),
            new ParamDef("Korb", 4.7f, 2.5f, 8f, "Abstand der Ringspitze von der Wand"),
            new ParamDef("Korb", 0.15f, 0.05f, 0.5f, "Halbe Dicke des Rings"),
            new ParamDef("Korb", 0.7f, 0f, 1f, "Abprallen am Ring (0 = klebt, 1 = verlustfrei)"),
            new ParamDef("Korb", 1.5f, 0.8f, 2.5f, "Rundung des Netzes am Boden, über die ein rollender Ball hochspringt"),
            new ParamDef("Ablauf", 0f, 0f, 15f, "Tempo, mit dem der Ball beim Anstoß hochschießt (0 = er bleibt liegen)"),
            new ParamDef("Ablauf", 0f, 0f, 1f, "So lange sinkt der Ball nach einem Korb im Netz, bevor er explodiert"),
            new ParamDef("Boost", 1f, 1f, 3f, "So viel schneller füllt sich der Boost beim Team mit weniger Spielern"),
        };

        readonly float[] _v = new float[(int)P.Count];

        public Params() { for (int i = 0; i < _v.Length; i++) _v[i] = Defs[i].Default; }

        public float this[P p] { get => _v[(int)p]; set => _v[(int)p] = value; }

        public bool Hoops => this[P.Mode] >= 0.5f;

        /// <summary>Start values of the hoops mode, measured in the original (see the concept). Everything else is the same as in Autoball.</summary>
        public static Params ForHoops()
        {
            var p = new Params();
            p[P.Mode] = 1; p[P.ArenaWidth] = 26f; p[P.ArenaHeight] = 11.5f; p[P.BallRadius] = 0.7f;
            p[P.KickoffSpeed] = 7f; p[P.SinkTime] = 0.3f; p[P.ShortTeamBoost] = 1.5f;
            p[P.CameraMin] = 14f; p[P.CameraMax] = 27f;
            return p;
        }

        /// <summary>Whether a value matters in this mode. Only those appear in its config file.</summary>
        public static bool Used(P i, bool hoops) => i != P.Mode && (hoops ? i != P.GoalBottom && i != P.GoalHeight : i < P.Mode);

        public float GoalTop => this[P.GoalBottom] + this[P.GoalHeight];

        /// <summary>Forces every value into its range and keeps the goals inside the straight part of the walls.</summary>
        public Params Sanitize()
        {
            for (int i = 0; i < _v.Length; i++)
            {
                float x = _v[i];
                _v[i] = float.IsNaN(x) || float.IsInfinity(x) ? Defs[i].Default : M.Clamp(x, Defs[i].Min, Defs[i].Max);
            }

            float h = this[P.ArenaHeight];
            if (Hoops) SanitizeHoop(h);
            // The goal must let the ball through and still fit between the two corners.
            float minGoal = this[P.BallRadius] * 2.6f;
            this[P.CornerRadius] = Math.Min(this[P.CornerRadius], Math.Max(0f, (h - minGoal) / 2f));
            float corner = this[P.CornerRadius];
            this[P.GoalHeight] = M.Clamp(this[P.GoalHeight], minGoal, h - 2f * corner);
            this[P.GoalBottom] = M.Clamp(this[P.GoalBottom], corner, h - corner - this[P.GoalHeight]);
            this[P.CarHeight] = Math.Min(this[P.CarHeight], this[P.CarLength]);
            this[P.CameraMax] = Math.Max(this[P.CameraMax], this[P.CameraMin]);
            return this;
        }

        /// The ball must fit through the ring, below it and above it, and there must be some pitch left between the baskets.
        void SanitizeHoop(float h)
        {
            float hw = this[P.ArenaWidth] / 2f;
            float r = this[P.BallRadius] = Math.Min(this[P.BallRadius], Math.Min(hw, h) / 6f);
            this[P.HoopDepth] = M.Clamp(this[P.HoopDepth], 3f * r, Math.Max(3f * r, hw - 2f * r - 1f));
            this[P.RimHeight] = M.Clamp(this[P.RimHeight], 2f * r + 0.1f, h - 3f * r);
            this[P.NetCurve] = M.Clamp(this[P.NetCurve], r + 0.05f, this[P.RimHeight]);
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
