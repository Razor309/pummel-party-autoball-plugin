using System;
using System.Collections.Generic;
using System.Linq;
using Vollschwung.Core;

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
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        if (a.Length > 0 && a[0] == "studie") { Study(a); return 0; }
        var parts = new (string, Action)[] { ("ball", BallTests), ("figur", FigureTests), ("nachrichten", WireTests), ("runden", RoundTests), ("netz", NetTests), ("bild", LookTests) };
        foreach (var (name, run) in parts) if (a.Length == 0 || a.Contains(name)) { Console.WriteLine("-- " + name); run(); }
        Console.WriteLine(_failed == 0 ? $"Alle {_count} Pruefungen bestanden." : $"{_failed} von {_count} Pruefungen fehlgeschlagen.");
        return _failed == 0 ? 0 : 1;
    }

    static readonly Tuning T = new Tuning();
    static readonly Input None = new Input();
    static Input Press(Btn b, float x = 0, float y = 0) => new Input { Stick = new Vec(x, y), Pressed = b, Held = b };
    static Input Stick(float x, float y = 0) => new Input { Stick = new Vec(x, y) };

    /// One machine, players who do what the test says.
    static World Alone(int players, out Slot[] s, float speed = 0)
    {
        var w = new World(true, 0, new Tuning { SecondBallFrom = 0 }, Arena.For(players), 0);
        for (short i = 0; i < players; i++) w.Add(i, true, w.Arena.Spawn(i, players));
        s = w.Slots.ToArray();
        return w;
    }
    static void Run(World w, int frames, Func<Slot, Input> input = null) { for (int i = 0; i < frames; i++) w.RunTo(w.Tick + 1, input ?? (_ => None)); }
}
