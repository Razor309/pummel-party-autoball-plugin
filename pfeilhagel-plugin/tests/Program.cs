using System;
using System.Linq;
using Pfeilhagel.Core;

static partial class Tests
{
    static int _count, _failed;
    static void Check(string what, bool ok, string detail = "") { _count++; if (!ok) _failed++; Console.WriteLine((ok ? "ok      " : "FEHLER  ") + what + (detail == "" ? "" : "  [" + detail + "]")); }
    static void Near(string what, double value, double want, double tolerance) => Check(what, Math.Abs(value - want) <= tolerance, $"{value:0.###}, soll {want:0.###} ± {tolerance:0.###}");

    static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var parts = new (string, Action)[] { ("bewegung", Movement), ("pfeile", ArrowTests), ("haeuser", Houses), ("ablauf", Flow), ("nachrichten", Messages), ("bots2", () => BotGames(2)), ("bots4", () => BotGames(4)), ("bots8", () => BotGames(8)), ("duell2", () => Duels(2)), ("duell4", () => Duels(4)), ("duell8", () => Duels(8)), ("netz0", () => Net(0, 0)), ("netz50", () => Net(3, 0.05)), ("netz100", () => Net(6, 0.05)), ("netz150", () => Net(9, 0.05)), ("netzweg", Leaving), ("toene", ToneTests), ("ansicht", Layout) };
        _where = a.Contains("wo");
        foreach (var (name, run) in parts) if (a.Length == 0 || a.Contains(name)) { Console.WriteLine("-- " + name); run(); }
        if (a.Contains("starts")) Starts();
        if (a.Contains("bild")) Preview(a);
        Console.WriteLine(_failed == 0 ? $"Alle {_count} Pruefungen bestanden." : $"{_failed} von {_count} Pruefungen fehlgeschlagen.");
        return _failed == 0 ? 0 : 1;
    }

    static readonly string Row = new string('.', 21), Full = new string('#', 21);
    /// An empty hall with a floor at height 2. Rows are given from the top, missing ones are empty.
    static Level Hall(params (int y, string row)[] rows)
        => new Level("Test", string.Join("\n", Enumerable.Range(0, 24).Select(r => { int y = 23 - r; foreach (var q in rows) if (q.y == y) return q.row; return y <= 1 || y == 23 ? Full : Row; })));
}
