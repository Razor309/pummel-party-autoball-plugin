using System;
using System.Linq;
using PingAnzeige.Core;

/// Plain console tests, nothing to download. Exit code 1 on failure.
static class Tests
{
    static int _failed;
    static void Check(bool ok, string what) { if (!ok) { _failed++; Console.WriteLine("    FEHLER: " + what); } }
    static PingBook Book() => new PingBook(50, 100, 30, 20);
    static Reading P(int id, float? s, bool host = false) => new Reading { Id = id, Name = "P" + id, Seconds = s, IsHost = host };

    static int Main()
    {
        foreach (var t in new Action[] { Levels, NoConnection, WorstValue, Shaky, PlayerLeaves, Showing })
        {
            int before = _failed;
            try { t(); } catch (Exception e) { _failed++; Console.WriteLine("    AUSNAHME " + e); }
            Console.WriteLine((_failed == before ? "ok      " : "FEHLER  ") + t.Method.Name);
        }
        Console.WriteLine(_failed == 0 ? "Alle Tests bestanden." : _failed + " Pruefungen fehlgeschlagen.");
        return _failed == 0 ? 0 : 1;
    }

    static void Levels()
    {
        foreach (var (s, ms, l) in new[] { (0.049f, 49, Level.Good), (0.05f, 50, Level.Medium), (0.1f, 100, Level.Medium), (0.101f, 101, Level.Bad) })
        {
            var b = Book(); b.Update(new[] { P(1, s) }, 0);
            Check(b.Rows[0].Ms == ms && b.Rows[0].Level == l, s + " s: " + b.Rows[0].Ms + " " + b.Rows[0].Level);
        }
    }

    static void NoConnection()
    {
        var b = Book();
        b.Update(new[] { P(0, 0.2f, true), P(1, null), P(2, 0f), P(3, -1f), P(4, float.NaN), new Reading { Id = 5 } }, 0);
        Check(b.Rows.Count == 6 && b.Rows.All(r => r.Ms == null && r.Level == Level.None && !r.Shaky), "ohne Messwert bleibt die Zeile leer");
        Check(b.Worst == null, "kein schlechtester Wert");
        Check(b.Rows[0].IsHost && b.Rows[5].Name == "?", "Host erkannt, fehlender Name ersetzt");
        b.Update(new Reading[0], 1); Check(b.Rows.Count == 0, "leere Liste");
    }

    static void WorstValue()
    {
        var b = Book(); b.Update(new[] { P(0, null, true), P(1, 0.03f), P(2, 0.12f), P(3, 0.06f) }, 0);
        Check(b.Worst == 120, "schlechtester Wert " + b.Worst);
    }

    static void Shaky()
    {
        var b = Book();
        b.Update(new[] { P(1, 0.04f), P(2, 0.04f) }, 0); b.Update(new[] { P(1, 0.07f), P(2, 0.071f) }, 5);
        Check(!b.Rows[0].Shaky && b.Rows[1].Shaky, "30 ms ist noch ruhig, 31 ms schwankt");
        b.Update(new[] { P(1, 0.07f), P(2, 0.071f) }, 20); Check(b.Rows[1].Shaky, "nach 20 s noch im Blick");
        b.Update(new[] { P(1, 0.07f), P(2, 0.071f) }, 20.5); Check(!b.Rows[1].Shaky, "danach vergessen");
    }

    static void PlayerLeaves()
    {
        var b = Book();
        b.Update(new[] { P(1, 0.04f) }, 0); b.Update(new Reading[0], 1); b.Update(new[] { P(1, 0.2f) }, 2);
        Check(!b.Rows[0].Shaky, "ein neuer Spieler mit alter Nummer erbt nichts");
    }

    static void Showing()
    {
        var v = new Visibility(true, false);
        v.Update(false, false, true); Check(!v.Visible, "ohne Verbindung nie sichtbar");
        v.Update(true, true, false); Check(v.Visible, "Lobby: an");
        v.Update(true, true, true); Check(!v.Visible, "F8 blendet aus");
        v.Update(true, true, false); Check(!v.Visible, "bleibt aus");
        v.Update(true, false, false); Check(!v.Visible, "Spiel: aus");
        v.Update(true, false, true); Check(v.Visible, "F8 blendet ein");
        v.Update(true, true, false); Check(v.Visible, "zurueck in der Lobby: an");
        v.Update(true, false, false); Check(!v.Visible, "naechstes Spiel: wieder aus");
    }
}
