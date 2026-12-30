namespace Pfeilhagel.Core
{
    /// <summary>All words of the game in one place, German and English.</summary>
    public sealed class Texts
    {
        readonly bool _de;
        public Texts(bool german) { _de = german; }
        string T(string de, string en) => _de ? de : en;

        public string Title => T("Pfeilhagel", "Arrow Hail");
        public string House(string name) => _de ? name : name == "Palmenhaus" ? "Palm House" : name == "Seerosenteich" ? "Lily Pond" : name == "Kakteenhaus" ? "Cactus House" : name == "Orchideengang" ? "Orchid Gallery" : name;
        public string Round(int n) => T("Runde ", "Round ") + n;
        public string LastRound => T("Letzte Runde", "Last round");
        public string Go => T("Los!", "Go!");
        public string Frost => T("Der Frost kommt!", "The frost is coming!");
        public string Stands(string name) => T(name + " steht noch", name + " is still standing");
        public string Nobody => T("Niemand steht mehr", "Nobody is left standing");
        public string Points => T("Punkte", "Points");
        public string Wins(string name) => T(name + " gewinnt!", name + " wins!");
        public string Draw => T("Unentschieden!", "It's a draw!");
        public string Found(Seed s) => s == Seed.Arrows ? T("+2 Pfeile", "+2 arrows") : s == Seed.Bombs ? T("+2 Bombenpfeile", "+2 bomb arrows") : T("Schild", "Shield");
        public string OtherVersion => T("Pfeilhagel: Der Host hat eine andere Plugin-Version.", "Arrow Hail: the host has a different plugin version.");
        public string HostWithout => T("Pfeilhagel: Der Host hat das Plugin nicht.", "Arrow Hail: the host does not have the plugin.");
        public string Without(string names) => T("Ohne passendes Pfeilhagel-Plugin: ", "Without a matching Arrow Hail plugin: ") + names;
    }
}
