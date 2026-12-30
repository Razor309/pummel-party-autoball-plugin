using System;

namespace Pfeilhagel.Core
{
    /// <summary>Index of every tunable value. The order is the wire format: only append, never reorder (or raise Wire.Version).</summary>
    public enum P
    {
        Run, Accel, Brake, Jump, GravityUp, GravityDown, FallMax, FastFall, WallFall,
        DodgeWay, DodgeStart, DodgeFrames, DodgeHold, DodgeCool, DodgeApart, SlideWay, SlideJump, Grace,
        ArrowSpeed, ArrowStraight, ArrowGravity, AssistDegrees, AssistRange, AssistFrom,
        StartArrows, MaxArrows, LeaderArrows, ShieldBehind, BombRadius, StompBounce, StompHeld, HoldForAnswer,
        IntroTime, OutroTime, TableTime, FrostFrom, FrostTime, PlaySeconds, LastRoundFrom,
        BodyWidth, BodyHeight, Pods, BotSkill,
        Count
    }

    public sealed class ParamDef
    {
        public readonly string Section, Text; public readonly float Default, Min, Max;
        public ParamDef(string section, float def, float min, float max, string text) { Section = section; Default = def; Min = min; Max = max; Text = text; }
    }

    /// <summary>One table for defaults, limits, config file and network. The host's values apply to everyone.
    /// 1 unit = 1 tile, a figure is 1.8 high. Frames are steps of 1/60 s.</summary>
    public sealed class Params
    {
        public const float Tick = 1f / 60;

        public static readonly ParamDef[] Defs =
        {
            new ParamDef("Bewegung", 9f, 4f, 16f, "Lauftempo"),
            new ParamDef("Bewegung", 75f, 20f, 300f, "Anlaufen je Sekunde"),
            new ParamDef("Bewegung", 112f, 20f, 300f, "Anhalten je Sekunde"),
            new ParamDef("Bewegung", 19.6f, 10f, 30f, "Tempo beim Absprung"),
            new ParamDef("Bewegung", 54f, 20f, 120f, "Schwerkraft im Steigen, Taste gehalten"),
            new ParamDef("Bewegung", 108f, 20f, 200f, "Schwerkraft im Fallen"),
            new ParamDef("Bewegung", 16.8f, 8f, 25f, "Höchstes Falltempo"),
            new ParamDef("Bewegung", 25f, 10f, 28f, "Falltempo mit gedrückter Taste nach unten"),
            new ParamDef("Bewegung", 5f, 1f, 16f, "Falltempo an der Wand"),
            new ParamDef("Ausweichen", 3.5f, 1f, 8f, "Weg"),
            new ParamDef("Ausweichen", 30f, 10f, 50f, "Tempo am Anfang"),
            new ParamDef("Ausweichen", 20f, 6f, 60f, "Dauer in Schritten, so lange fängt man Pfeile"),
            new ParamDef("Ausweichen", 25f, 6f, 60f, "Dauer mit gehaltener Taste"),
            new ParamDef("Ausweichen", 25f, 0f, 120f, "Pause danach in Schritten"),
            new ParamDef("Ausweichen", 45f, 0f, 120f, "Mindestabstand von Beginn zu Beginn in Schritten"),
            new ParamDef("Ausweichen", 4.7f, 1f, 9f, "Weg beim Rutschen"),
            new ParamDef("Ausweichen", 18f, 9f, 28f, "Tempo beim Sprung aus dem Rutschen"),
            new ParamDef("Ausweichen", 3f, 0f, 10f, "So viele Schritte nach dem Treffer zählt das Fangen noch"),
            new ParamDef("Pfeile", 24f, 10f, 28f, "Tempo"),
            new ParamDef("Pfeile", 22f, 0f, 120f, "So viele Schritte fliegt ein Pfeil gerade"),
            new ParamDef("Pfeile", 85f, 0f, 200f, "Schwerkraft danach"),
            new ParamDef("Pfeile", 15f, 0f, 45f, "Zielhilfe: größte Drehung in Grad"),
            new ParamDef("Pfeile", 8f, 0f, 20f, "Zielhilfe: Reichweite"),
            new ParamDef("Pfeile", 7f, 1f, 30f, "Zielhilfe: beginnt nach so vielen Schritten"),
            new ParamDef("Pfeile", 3f, 0f, 9f, "Pfeile am Rundenbeginn"),
            new ParamDef("Pfeile", 6f, 1f, 12f, "Höchstens im Köcher"),
            new ParamDef("Ausgleich", 2f, 0f, 9f, "Pfeile für Führende"),
            new ParamDef("Ausgleich", 3f, 0f, 20f, "Schild ab so vielen Punkten Rückstand (0 = kein Ausgleich)"),
            new ParamDef("Pfeile", 2.5f, 1f, 6f, "Radius der Bombenpfeile"),
            new ParamDef("Bewegung", 14f, 5f, 28f, "Abprall nach einem Kopfsprung"),
            new ParamDef("Bewegung", 19f, 5f, 28f, "Abprall mit gehaltener Sprungtaste"),
            new ParamDef("Online", 15f, 0f, 60f, "So viele Schritte bleibt ein Pfeil an einer fremden Figur hängen, bis deren Rechner antwortet"),
            new ParamDef("Ablauf", 1.5f, 0.5f, 5f, "Rundenbild in Sekunden"),
            new ParamDef("Ablauf", 1.2f, 0.3f, 5f, "Ausklang in Sekunden"),
            new ParamDef("Ablauf", 1.5f, 0.3f, 8f, "Punktetafel in Sekunden"),
            new ParamDef("Ablauf", 15f, 3f, 120f, "Nach so vielen Sekunden kommt der Frost"),
            new ParamDef("Ablauf", 10f, 3f, 60f, "So lange braucht der Frost bis zur Mitte"),
            new ParamDef("Ablauf", 120f, 20f, 600f, "Danach beginnt keine neue Runde mehr"),
            new ParamDef("Ablauf", 105f, 0f, 600f, "Eine Runde, die nach so vielen Sekunden beginnt, ist die letzte"),
            new ParamDef("Figur", 0.8f, 0.4f, 0.9f, "Breite der Trefferfläche"),
            new ParamDef("Figur", 1.4f, 1f, 1.8f, "Höhe der Trefferfläche"),
            new ParamDef("Ablauf", 1f, 0f, 1f, "Samenkapseln (1 = an, 0 = aus)"),
            new ParamDef("Bots", -1f, -1f, 2f, "Stärke der Bots: 0 leicht, 1 mittel, 2 schwer, -1 wie im Spiel eingestellt"),
        };

        readonly float[] _v = new float[(int)P.Count];
        public Params() { for (int i = 0; i < _v.Length; i++) _v[i] = Defs[i].Default; }
        public float this[P p] { get => _v[(int)p]; set { _v[(int)p] = value; _decay = 0; } }
        public int Steps(P seconds) => (int)Math.Round(this[seconds] / Tick);

        float _decay;
        /// <summary>The dodge starts fast and fades so that it covers exactly DodgeWay: this is the share of speed left after each step.</summary>
        public float DodgeDecay
        {
            get
            {
                if (_decay > 0) return _decay;
                float want = this[P.DodgeWay] / (this[P.DodgeStart] * Tick); int n = (int)this[P.DodgeFrames];
                float a = 0.3f, b = 1f;
                for (int k = 0; k < 40; k++) { float m = (a + b) / 2, sum = 0, f = 1; for (int i = 0; i < n; i++) { sum += f; f *= m; } if (sum < want) a = m; else b = m; }
                return _decay = (a + b) / 2;
            }
        }

        public Params Sanitize()
        {
            for (int i = 0; i < _v.Length; i++) { float x = _v[i]; _v[i] = float.IsNaN(x) || float.IsInfinity(x) ? Defs[i].Default : M.Clamp(x, Defs[i].Min, Defs[i].Max); }
            _decay = 0; return this;
        }

        public float[] ToArray() => (float[])_v.Clone();
        public static Params FromArray(float[] values) { var p = new Params(); Array.Copy(values, p._v, Math.Min(values.Length, p._v.Length)); return p.Sanitize(); }
        public bool SameAs(Params o) { for (int i = 0; i < _v.Length; i++) if (_v[i] != o._v[i]) return false; return true; }
    }
}
