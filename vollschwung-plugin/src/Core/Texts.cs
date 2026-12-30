namespace Vollschwung.Core
{
    /// <summary>Every text of the game, German and English side by side. The language comes from the game itself.</summary>
    public static class Texts
    {
        public static bool German = true;
        static string T(string de, string en) => German ? de : en;

        public static string Name => T("Vollschwung", "Full Swing");
        public static string Go => T("Los!", "Go!");
        public static string Out(string who) => T(who + " ist raus", who + " is out");
        public static string OutBy(string who, string by, long speed) => T($"{by} trifft {who} mit Tempo {speed}", $"{by} hits {who} at speed {speed}");
        public static string LastHit => T("VOLLTREFFER!", "DIRECT HIT!");
        public static string SecondBall => T("Zwei Bälle!", "Two balls!");
        public static string Final => T("Finale: nur noch ein Ball", "Final: one ball left");
        public static string Rush => T("Endspurt! Der Ball wird immer schneller", "Final rush! The ball keeps getting faster");
        public static string Help => T("Schlagen: J oder Linksklick (halten = aufladen)\nStupsen: K oder Rechtsklick   Zielen: W, S   Springen: Leertaste",
            "Swing: J or left click (hold = charge)\nBunt: K or right click   Aim: W, S   Jump: Space");
        public static string HelpPad => T("Schlagen: X (halten = aufladen)\nStupsen: B   Zielen: linker Stick   Springen: A", "Swing: X (hold = charge)\nBunt: B   Aim: left stick   Jump: A");

        public static string OtherVersion => T("Vollschwung: Der Host hat eine andere Plugin-Version.", "Full Swing: the host has a different plugin version.");
        public static string HostWithout => T("Vollschwung: Der Host hat das Plugin nicht.", "Full Swing: the host does not have the plugin.");
        public static string Without(string names) => T("Ohne passendes Vollschwung-Plugin: ", "Without the matching Full Swing plugin: ") + names;

        // Settings are written before the game knows its language, so they carry both.
        public const string SetEnabled = "Plugin ein- oder ausschalten, wirkt nach Neustart / Switch the plugin on or off, needs a restart";
        public const string SetMod = "Das Plugin greift nur in Mods ein, deren Name so beginnt / Only mods whose name starts like this are changed";
        public const string SetBots = "Spiel = Schwierigkeit aus der Lobby, sonst Leicht, Mittel, Schwer / Spiel = difficulty of the lobby, or Leicht, Mittel, Schwer (easy, medium, hard)";
        public const string SetFlash = "Schwache helle Blitze ab Tempo 100, hoechstens einer in zwei Sekunden. Bei Lichtempfindlichkeit ausschalten / Pale flashes from speed 100, one in two seconds at most. Switch off if you are sensitive to light";
        public const string SetFlashPower = "Helligkeit der Blitze, 0 bis 1 / Brightness of the flashes, 0 to 1";
        public const string SetWarp = "Das Bild woelbt sich nach harten Schlaegen / The picture bulges after hard hits";
        public const string SetShake = "Bildwackeln, 0 = aus, 1 = normal / Screen shake, 0 = off, 1 = normal";
        public const string SetFixed = "Feste Kamera: keine Nahaufnahmen am Rundenende / Fixed camera: no close-ups at the end of a round";
        public const string SetMusic = "Lautstaerke der Musik, 0 bis 1 / Volume of the music, 0 to 1";
        public const string SetValues = "Es gelten die Werte des Hosts. 126 Einheiten = eine Figur, Zeiten in Bildern (60 je Sekunde) / The values of the host count. 126 units = one figure, times in frames (60 per second)";
        public const string SetKey = "Taste / Key", SetMouse = "Maustaste, 0 links, 1 rechts, -1 keine / Mouse button, 0 left, 1 right, -1 none", SetPad = "Knopf, Bezeichnung wie beim Xbox-Controller / Button, named as on an Xbox controller";
    }
}
