using System;
using System.Linq;

static partial class Tests
{
    static int _count, _failed;
    static void Check(string what, bool ok, string detail = "")
    {
        _count++; if (!ok) _failed++;
        Console.WriteLine((ok ? "ok      " : "FEHLER  ") + what + (detail == "" ? "" : "  [" + detail + "]"));
    }
    static void Near(string what, double value, double want, double tolerance) => Check(what, Math.Abs(value - want) <= tolerance, $"{value:0.###}, soll {want:0.###} ± {tolerance:0.###}");

    static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var parts = new (string, Action)[] { ("physik", Physics), ("ablauf", Flow), ("bots", Bots), ("drumherum", Around), ("nachrichten", Messages), ("netz", Net) };
        if (a.Contains("tore")) { GoalStudy(); return 0; }
        if (a.Contains("ecken")) { CornerStudy(); return 0; }
        foreach (var (name, run) in parts) if (a.Length == 0 || a.Contains(name)) { Console.WriteLine("-- " + name); run(); }
        Console.WriteLine(_failed == 0 ? $"Alle {_count} Pruefungen bestanden." : $"{_failed} von {_count} Pruefungen fehlgeschlagen.");
        return _failed == 0 ? 0 : 1;
    }
}
