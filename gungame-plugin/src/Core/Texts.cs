namespace GunGame.Core
{
    /// <summary>Every text a player reads, in one place. German if the game runs in German, otherwise English.</summary>
    public sealed class Texts
    {
        readonly bool _de;
        public Texts(bool german) { _de = german; }

        static readonly string[] German = { "Pistole", "Doppelflinte", "Maschinenpistole", "Gewehr", "Scharfschützengewehr", "Strahler", "Goldenes Messer" };
        static readonly string[] English = { "Pistol", "Double-Barrel", "Submachine Gun", "Rifle", "Sniper Rifle", "Beam Gun", "Golden Knife" };

        public string Weapon(int level) => (_de ? German : English)[level - 1];
        public string Now(int level) => _de ? $"Waffe {level} von {Ladder.Top}" : $"Weapon {level} of {Ladder.Top}";
        /// left: kills still missing with this weapon
        public string Now(int level, int left) => Now(level) + ", " + More(left);
        public string More(int left) => _de ? $"noch {left} {(left == 1 ? "Kill" : "Kills")}" : $"{left} {(left == 1 ? "kill" : "kills")} to go";
        public string Half(int left) => _de ? "Treffer! " + char.ToUpper(More(left)[0]) + More(left).Substring(1) : "Got him! " + More(left);
        public string Up(int level) => $"{level} / {Ladder.Top}  {Weapon(level)}";
        public string Caught => _de ? "Erwischt! Gegner fällt zurück" : "Got him! Enemy falls back";
        public string Stabbed(int level) => _de ? $"Erstochen! Zurück auf {level} / {Ladder.Top}" : $"Stabbed! Back to {level} / {Ladder.Top}";
        public string Golden(string name) => _de ? $"{name} hat das goldene Messer!" : $"{name} has the golden knife!";
        public string Won(string name) => _de ? $"{name} hat die Leiter geschafft!" : $"{name} made it up the ladder!";
        public string Without(string names) => _de ? "Ohne Waffenleiter-Plugin: " + names : "Without the Weapon Ladder plugin: " + names;
        public string HostWithout => _de ? "Waffenleiter: Der Host hat das Plugin nicht." : "Weapon Ladder: The host does not have the plugin.";
        public string WrongVersion => _de ? "Waffenleiter: Der Host hat eine andere Plugin-Version." : "Weapon Ladder: The host has another version of the plugin.";
        public string BrokenMod => _de ? "Waffenleiter: Mod und Plugin passen nicht zusammen." : "Weapon Ladder: Mod and plugin do not match.";
    }

    /// <summary>One line that comes and goes. Place: 1 = outside at the right, 0 = in its place.</summary>
    public sealed class Notice
    {
        const float FlyIn = 0.2f, FadeOut = 0.2f;        // flying in as measured in the original
        float _from = float.MinValue, _seconds;
        public string Text { get; private set; } = "";

        public void Show(string text, float seconds, float now) { Text = text; _seconds = seconds; _from = now; }
        public bool Visible(float now) => now >= _from && now - _from < _seconds;
        public float Place(float now) { float t = (now - _from) / FlyIn; return t >= 1 ? 0 : t <= 0 ? 1 : (1 - t) * (1 - t); }
        public float Alpha(float now) { float left = _seconds - (now - _from); return left <= 0 ? 0 : left >= FadeOut ? 1 : left / FadeOut; }
    }
}
