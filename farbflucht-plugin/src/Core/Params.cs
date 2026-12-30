using System;

namespace Farbflucht.Core
{
    /// <summary>Index of every tunable value. The order will be the wire format: only append, never reorder.</summary>
    public enum P
    {
        Beat, PeekWide, PeekTime, BackWide, BackTime, SweepTime, PeekOpens,
        Run, GroundAccel, AirAccel, Gravity, JumpSpeed, FallMax, Coyote, JumpBuffer,
        CamSpeed, CamLead, BehindOut, BelowOut,
        Rounds, RoundSeconds, PointsTrophy, PointsSecond, PointsThird,
        BotReaction, BotSlip,
        BarShare,
        Count
    }

    public sealed class ParamDef
    {
        public readonly string Section, Text;
        public readonly double Default, Min, Max;
        public ParamDef(string section, double def, double min, double max, string text) { Section = section; Default = def; Min = min; Max = max; Text = text; }
    }

    /// <summary>One table for defaults, limits and config file. Lengths in units of the game (a figure is 1.75 high), times in seconds.</summary>
    public sealed class Params
    {
        public static readonly ParamDef[] Defs =
        {
            new ParamDef("Farbwechsel", 1.62, 1.3, 2.4, "Abstand der Wechsel in Sekunden"),
            new ParamDef("Farbwechsel", 0.22, 0.10, 0.30, "Hervorschauen: Anteil der Bildbreite"),
            new ParamDef("Farbwechsel", 0.22, 0.1, 0.4, "Hervorschauen: Dauer"),
            new ParamDef("Farbwechsel", 0.10, 0.05, 0.15, "Rückzug: Anteil der Bildbreite"),
            new ParamDef("Farbwechsel", 0.30, 0.1, 0.5, "Rückzug: Dauer"),
            new ParamDef("Farbwechsel", 0.40, 0.3, 0.6, "Durchfegen: Dauer"),
            new ParamDef("Farbwechsel", 1, 0, 1, "Balken sind schon beim Hervorschauen weg (1 = ja, 0 = erst beim Durchfegen)"),
            new ParamDef("Bewegung", 10, 7, 12, "Lauftempo"),
            new ParamDef("Bewegung", 100, 50, 150, "Beschleunigung am Boden"),
            new ParamDef("Bewegung", 40, 20, 80, "Steuerung in der Luft"),
            new ParamDef("Bewegung", 95, 50, 110, "Schwerkraft (weicher: 60 mit Sprungtempo 18,2)"),
            new ParamDef("Bewegung", 22.8, 15, 26, "Sprungtempo (22,8 = 2,55 hoch)"),
            new ParamDef("Bewegung", 45, 30, 60, "Höchstes Falltempo"),
            new ParamDef("Bewegung", 0.2, 0, 0.3, "So lange nach einer Kante zählt der erste Sprung noch"),
            new ParamDef("Bewegung", 0.1, 0, 0.2, "So viel zu früh darf man springen"),
            new ParamDef("Bild", 7.8, 5, 10, "Höchsttempo des Bilds"),
            new ParamDef("Bild", 0.62, 0.50, 0.75, "Platz des Vordersten im Bild"),
            new ParamDef("Bild", 3.5, 1, 8, "So weit hinter dem linken Rand ist man raus"),
            new ParamDef("Bild", 2, 0, 5, "So weit unter dem Boden ist man raus"),
            new ParamDef("Ablauf", 4, 1, 10, "Runden"),
            new ParamDef("Ablauf", 60, 30, 120, "Zeitgrenze je Runde"),
            new ParamDef("Ablauf", 3, 0, 10, "Punkte für die Trophäe"),
            new ParamDef("Ablauf", 2, 0, 10, "Punkte für den Weitesten der übrigen"),
            new ParamDef("Ablauf", 1, 0, 10, "Punkte für den Nächsten"),
            new ParamDef("Bots", 0.25, 0.1, 0.6, "Reaktionszeit"),
            new ParamDef("Bots", 0.12, 0, 0.4, "Anteil der Fehlgriffe"),
            new ParamDef("Bild", 0.14, 0, 0.25, "Anteil der Bildhöhe unter dem Boden, dort liegt die Punkteleiste des Spiels"),
        };

        readonly double[] _v = new double[(int)P.Count];
        public Params() { for (int i = 0; i < _v.Length; i++) _v[i] = Defs[i].Default; }
        public double this[P p] { get => _v[(int)p]; set => _v[(int)p] = value; }

        /// <summary>Forces every value into its range.</summary>
        public Params Sanitize()
        {
            for (int i = 0; i < _v.Length; i++)
                _v[i] = double.IsNaN(_v[i]) ? Defs[i].Default : Math.Max(Defs[i].Min, Math.Min(Defs[i].Max, _v[i]));
            return this;
        }
    }
}
