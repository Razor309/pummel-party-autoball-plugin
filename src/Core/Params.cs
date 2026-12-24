using System;

namespace Sideswipe.Core
{
    /// <summary>Index of every tunable value. The order is the wire format: only append, never reorder.</summary>
    public enum P
    {
        ArenaWidth, ArenaHeight, CornerRadius, GoalBottom, GoalHeight,
        BallRadius, BallGravity, BallBounce, BallDrag, BallMaxSpeed,
        HitBounce, HitBonus,
        CarRadius, GroundSpeed, GroundAccel, AirAccel, CarGravity, JumpSpeed, DodgeSpeed, CarMaxSpeed,
        BoostAccel, BoostUsePerSecond, BoostRefillPerSecond,
        KickoffDelay, GoalPause,
        PadBoost, PadRespawn, RamSpeed, RamForce,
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
            new ParamDef("Arena", 28f, 16f, 60f, "Breite der Arena"),
            new ParamDef("Arena", 12f, 8f, 30f, "Höhe der Arena"),
            new ParamDef("Arena", 2f, 0f, 6f, "Radius der runden Ecken"),
            new ParamDef("Arena", 2.2f, 0f, 20f, "Unterkante der Tore"),
            new ParamDef("Arena", 4.5f, 2f, 20f, "Höhe der Tore"),
            new ParamDef("Ball", 1f, 0.3f, 2.5f, "Ballradius"),
            new ParamDef("Ball", 13f, 0f, 60f, "Schwerkraft des Balls"),
            new ParamDef("Ball", 0.75f, 0f, 1f, "Abprallen an Wänden (0 = klebt, 1 = verlustfrei)"),
            new ParamDef("Ball", 0.12f, 0f, 2f, "Luftwiderstand"),
            new ParamDef("Ball", 32f, 5f, 60f, "Höchsttempo des Balls"),
            new ParamDef("Treffer", 0.35f, 0f, 1f, "Abprallen vom Auto"),
            new ParamDef("Treffer", 0.45f, 0f, 2f, "Zusatzwucht je Aufpralltempo"),
            new ParamDef("Auto", 0.9f, 0.3f, 2f, "Trefferradius des Autos"),
            new ParamDef("Auto", 11f, 2f, 30f, "Fahrtempo ohne Boost"),
            new ParamDef("Auto", 45f, 5f, 200f, "Beschleunigung am Boden"),
            new ParamDef("Auto", 14f, 0f, 100f, "Steuerung in der Luft"),
            new ParamDef("Auto", 26f, 5f, 80f, "Schwerkraft des Autos"),
            new ParamDef("Auto", 11f, 2f, 30f, "Sprungkraft"),
            new ParamDef("Auto", 12f, 2f, 40f, "Tempo beim Flip (zweiter Sprung mit Richtung)"),
            new ParamDef("Auto", 21f, 5f, 50f, "Höchsttempo mit Boost"),
            new ParamDef("Boost", 50f, 0f, 200f, "Schub. Muss über der Schwerkraft des Autos liegen, sonst fliegt es nicht"),
            new ParamDef("Boost", 45f, 1f, 500f, "Verbrauch pro Sekunde (Tank = 100)"),
            new ParamDef("Boost", 40f, 0f, 500f, "Auffüllen pro Sekunde am Boden"),
            new ParamDef("Ablauf", 1.2f, 0f, 5f, "Pause vor dem Anstoß in Sekunden"),
            new ParamDef("Ablauf", 1.8f, 0f, 6f, "Pause nach einem Tor in Sekunden"),
            new ParamDef("Boost", 60f, 0f, 100f, "Boost je Pad in der Luft (0 = keine Pads)"),
            new ParamDef("Boost", 5f, 0.5f, 60f, "Sekunden, bis ein Pad wieder da ist"),
            new ParamDef("Rammen", 9f, 1f, 50f, "Ab diesem Aufpralltempo wird ein Auto weggerammt"),
            new ParamDef("Rammen", 0.9f, 0f, 3f, "Wucht beim Rammen (0 = aus)"),
        };

        readonly float[] _v = new float[(int)P.Count];

        public Params() { for (int i = 0; i < _v.Length; i++) _v[i] = Defs[i].Default; }

        public float this[P p] { get => _v[(int)p]; set => _v[(int)p] = value; }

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
            // The goal must let the ball through and still fit between the two corners.
            float minGoal = this[P.BallRadius] * 2.6f;
            this[P.CornerRadius] = Math.Min(this[P.CornerRadius], Math.Max(0f, (h - minGoal) / 2f));
            float corner = this[P.CornerRadius];
            this[P.GoalHeight] = M.Clamp(this[P.GoalHeight], minGoal, h - 2f * corner);
            this[P.GoalBottom] = M.Clamp(this[P.GoalBottom], corner, h - corner - this[P.GoalHeight]);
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
