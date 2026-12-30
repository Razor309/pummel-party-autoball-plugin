namespace Farbflucht
{
    /// <summary>All words the players see, in one place.</summary>
    static class Texts
    {
        public static bool English;
        static string Of(string de, string en) => English ? en : de;

        public static string Title => Of("Farbflucht", "Colour Escape");
        public static string Go => Of("LOS!", "GO!");
        public static string Round(int n, int of) => string.Format(Of("Runde {0} von {1}", "Round {0} of {1}"), n, of);
        public static string Wins(string who) => string.Format(Of("{0} hat die Trophäe!", "{0} takes the trophy!"), who);
        public static string Nobody => Of("Niemand!", "Nobody!");
        public static string TimeUp => Of("Zeit um!", "Time's up!");
        public static string NotOnline => Of("Farbflucht geht noch nicht online, nur an einem Rechner.", "Colour Escape does not work online yet, only on one computer.");
    }
}
