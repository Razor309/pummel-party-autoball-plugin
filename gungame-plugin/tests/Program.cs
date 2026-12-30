using System;
using System.Collections.Generic;
using System.Linq;
using GunGame.Core;

/// Plain console tests (no test framework, so nothing has to be downloaded). Exit code 1 on failure.
static class Tests
{
    static readonly Tuning T = new Tuning();
    static int _failed, _before;

    static void Check(bool ok, string what) { if (!ok && ++_failed - _before < 5) Console.WriteLine("    FEHLER: " + what); }
    static void Same<V>(V got, V want, string what) => Check(Equals(got, want), $"{what}: {got}, erwartet {want}");

    static int Main(string[] only)
    {
        foreach (var t in new Action[] { SevenKillsWin, RungsOfTheMod, TwoKillsPerWeapon, StabWithTwoKills, TwoKillsOneShotSameWeapon, StabDropsVictimOnly, StabAtTheBottom, GoldenKnifeWins, StabNeverWins, OwnDeathChangesNothing, TwoKillsOneShot, UnknownPlayers, NothingAfterTheEnd,
            FirstWeapon, SwapAfterKill, WeaponAfterRespawn, RespawnAfterStab, WrongWeapon, LostWeapon, EmptyHandReported, NoFloodOfOrders, StartLevel,
            KnifeLock, NoKnifeWithGold, BotsStabSometimes, BotsNeedReach, WeaponValues, Messages, BrokenMessages, SetupMessage, TextsComplete, NoticeFliesIn, AboveTheBar, HealthBarsShown, Sounds, WholeRounds })
        {
            if (only.Length > 0 && !only.Contains(t.Method.Name)) continue;
            _before = _failed;
            try { t(); } catch (Exception e) { _failed++; Console.WriteLine("    AUSNAHME " + e); }
            Console.WriteLine((_failed == _before ? "ok      " : "FEHLER  ") + t.Method.Name);
        }
        Console.WriteLine(_failed == 0 ? "Alle Tests bestanden." : _failed + " Pruefungen fehlgeschlagen.");
        return _failed == 0 ? 0 : 1;
    }

    static readonly Rungs Mod = new Rungs(4);

    /// Without anything else said one kill per weapon, that keeps the other rules easy to follow.
    static Ladder New(int players = 3, int level = 1, int doubled = 0) { var l = new Ladder(T, new Rungs(doubled), 0, level); for (short i = 0; i < players; i++) l.Enter(i); return l; }

    // ---- rules

    static void SevenKillsWin()
    {
        var l = New();
        for (int i = 1; i <= 7; i++)
        {
            Same(l.Level(0), i, "Stufe vor Abschuss " + i);
            l.Killed(0, 1, false, i);
            Same(l.Points(0), i, "Punkte");
            var e = l.Events.Dequeue();
            Same(e.What, i == 7 ? What.Won : i == 6 ? What.Golden : What.Up, "Ereignis " + i);
            Same(e.Level, Math.Min(7, i + 1), "Stufe im Ereignis");
        }
        Check(l.Over, "nach sieben ist Schluss"); Same(l.Points(1), 0, "Opfer von Schuessen verliert nichts");
    }

    static void StabDropsVictimOnly()
    {
        var l = New(); for (int i = 0; i < 4; i++) l.Killed(1, 2, false, i); l.Killed(0, 2, false, 9); l.Events.Clear();
        l.Killed(0, 1, true, 10);
        Same(l.Level(1), 4, "Opfer eine Stufe tiefer"); Same(l.Level(0), 2, "Stecher bleibt");
        var e = l.Events.Dequeue(); Same(e.What, What.Stabbed, "Ereignis"); Same(e.Level, 4, "neue Stufe"); Same(e.By, (short)0, "wer"); Same(e.Player, (short)1, "wen");
    }

    static void RungsOfTheMod()
    {
        Same(Mod.ToWin, 11, "Kills zum Sieg"); Same(string.Join(" ", Enumerable.Range(0, 12).Select(Mod.LevelOf)), "1 1 2 2 3 3 4 4 5 6 7 7", "Waffe je Punktestand");
        Same(string.Join(" ", Enumerable.Range(0, 11).Select(Mod.Left)), "2 1 2 1 2 1 2 1 1 1 1", "fehlende Kills");
        for (int d = 0; d <= 6; d++) { var r = Rungs.ForMod(7 + d); Same(r.Doubled, d, "aus der Mod gelesen"); for (int i = 1; i <= 7; i++) { Same(r.LevelOf(r.Start(i)), i, "Anfang der Waffe " + i); Same(r.LevelOf(r.Start(i) + r.Need(i) - 1), i, "letzter Kill davor"); } Same(r.Start(7) + r.Need(7), r.ToWin, "Ende"); }
        Check(Rungs.Fits(7) && Rungs.Fits(11) && Rungs.Fits(13) && !Rungs.Fits(6) && !Rungs.Fits(14), "erlaubte Siegpunkte"); Same(Mod.LevelOf(-1), 1, "nie unter 1"); Same(new Rungs(9).Doubled, 6, "das goldene Messer braucht immer nur einen");
    }

    static void TwoKillsPerWeapon()
    {
        var l = New(3, 1, 4); var got = new List<string>();
        for (int i = 1; i <= 11; i++) { Check(!l.Over, "zu frueh vorbei"); l.Killed(0, 1, false, i); var e = l.Events.Dequeue(); got.Add(e.What.ToString() + e.Level); Same(l.Next(0, true, l.Level(0), i + 0.9f), Order.None, "richtige Waffe bleibt"); }
        Same(string.Join(" ", got), "Half1 Up2 Half2 Up3 Half3 Up4 Half4 Up5 Up6 Golden7 Won7", "Ablauf"); Check(l.Over, "nach elf Kills gewonnen"); Same(l.Points(0), 11, "Punkte");
        l = New(2, 1, 4); l.Killed(0, 1, false, 2); Same(l.Next(0, true, 1, 2), Order.None, "nach dem ersten Kill bleibt die Waffe in der Hand"); l.Killed(0, 1, false, 5); Same(l.Next(0, true, 1, 5), Order.Take, "nach dem zweiten nicht");
        Same(New(2, 5, 4).Points(0), 8, "Startstufe 5 beginnt bei 8 Punkten");
    }

    static void StabWithTwoKills()
    {
        foreach (var (points, after) in new[] { (0, 0), (1, 0), (2, 0), (3, 0), (4, 2), (5, 2), (7, 4), (8, 6), (9, 8), (10, 9) })
        {
            var l = New(3, 1, 4); for (int i = 0; i < points; i++) l.Killed(0, 1, false, i); Same(l.Points(0), points, "Vorbereitung"); int level = l.Level(0);
            l.Killed(1, 0, true, 50); Same(l.Points(0), after, "Stich bei " + points + " Punkten"); Same(l.Level(0), Math.Max(1, level - 1), "genau eine Waffe zurueck");
        }
    }

    static void TwoKillsOneShotSameWeapon()
    {
        var l = New(4, 2, 4); l.Killed(0, 1, false, 5); l.Killed(0, 2, false, 5); Same(l.Level(0), 3, "beide Kills mit einem Schuss zaehlen fuer die Flinte"); l.Killed(0, 3, false, 5); Same(l.Points(0), 4, "ein dritter nicht fuer die naechste Waffe");
    }

    static void StabAtTheBottom() { var l = New(); l.Killed(0, 1, true, 1); Same(l.Level(1), 1, "tiefer als 1 geht es nicht"); Same(l.Points(1), 0, "keine negativen Punkte"); Same(l.Events.Count, 1, "gemeldet wird trotzdem"); }

    static void GoldenKnifeWins()
    {
        var l = New(); for (int i = 0; i < 6; i++) l.Killed(0, 1, false, i);
        Same(l.Level(0), 7, "goldenes Messer"); Check(!l.Over, "noch nicht gewonnen");
        l.Killed(1, 0, true, 10); Same(l.Level(0), 6, "auch das goldene Messer geht verloren");
        l.Killed(0, 1, false, 11); l.Killed(0, 1, false, 12); Check(l.Over, "Treffer mit dem goldenen Messer gewinnt"); Same(l.Points(0), 7, "Punkte zum Sieg");
    }

    static void StabNeverWins() { var l = New(); for (int i = 0; i < 6; i++) l.Killed(0, 1, false, i); for (int i = 0; i < 5; i++) l.Killed(0, 1, true, 20 + i); Check(!l.Over && l.Points(0) == 6, "Stiche gewinnen nie, auch wenn der Stecher gerade Stufe 7 erreicht"); }
    static void OwnDeathChangesNothing() { var l = New(); l.Killed(0, 1, false, 1); l.Events.Clear(); l.Killed(0, 0, false, 2); l.Killed(0, 0, true, 3); l.Killed(-1, 0, false, 4); Same(l.Level(0), 2, "Stufe"); Same(l.Events.Count, 0, "kein Ereignis"); }
    static void TwoKillsOneShot() { var l = New(); l.Killed(0, 1, false, 5); l.Killed(0, 2, false, 5.05f); Same(l.Level(0), 2, "ein Schuss, eine Stufe"); l.Killed(0, 1, false, 5.4f); Same(l.Level(0), 3, "danach geht es weiter"); l.Killed(1, 2, false, 5.4f); Same(l.Level(1), 2, "die Sperre gilt je Spieler"); }
    static void UnknownPlayers() { var l = New(2); l.Killed(0, 9, false, 1); l.Killed(9, 0, true, 1); Same(l.Level(0), 1, "Unbekannte zaehlen nicht"); l.Leave(1); l.Killed(0, 1, false, 2); Same(l.Level(0), 1, "wer weg ist, zaehlt nicht"); Same(l.Next(1, true, 0, 9), Order.None, "keine Waffe fuer Verschwundene"); }
    static void NothingAfterTheEnd() { var l = New(3, 7); l.Killed(0, 1, false, 1); Check(l.Over, "vorbei"); l.Events.Clear(); l.Killed(1, 2, false, 2); l.Killed(2, 0, true, 3); Same(l.Events.Count, 0, "danach passiert nichts mehr"); Same(l.Next(1, true, 0, 9), Order.None, "auch keine Waffe"); }

    // ---- weapons in the hand

    static void FirstWeapon() { var l = New(); Same(l.Next(0, true, 0, 0.5f), Order.None, "vor 1 s"); Same(l.Next(0, false, 0, 0.9f), Order.None, "noch nicht bereit"); Same(l.Next(0, true, 0, 0.95f), Order.None, "immer noch vor 1 s"); Same(l.Next(0, true, 0, 1f), Order.Give, "nach 1 s"); }

    static void SwapAfterKill()
    {
        var l = New(); l.Next(0, true, 0, 1); Same(l.Next(0, true, 1, 2), Order.None, "richtige Waffe"); l.Killed(0, 1, false, 3);
        Same(l.Next(0, true, 1, 3), Order.Take, "alte Waffe sofort weg"); Same(l.Next(0, true, 0, 3.2f), Order.None, "0,3 s leer"); Same(l.Next(0, true, 0, 3.31f), Order.Give, "neue Waffe"); Same(l.Next(0, true, 2, 3.4f), Order.None, "fertig");
    }

    static void WeaponAfterRespawn() { var l = New(); for (float t = 5; t < 7; t += 0.1f) Same(l.Next(0, false, 0, t), Order.None, "tot"); Same(l.Next(0, true, 0, 7), Order.Give, "sofort nach dem Wiedereinstieg"); }
    static void RespawnAfterStab() { var l = New(); l.Killed(1, 0, false, 1); l.Killed(1, 0, false, 2); l.Killed(0, 1, true, 3); l.Next(1, false, 0, 4); Same(l.Next(1, true, 0, 5), Order.Give, "Waffe"); Same(l.Level(1), 2, "von der Stufe darunter"); }
    static void WrongWeapon() { var l = New(); Same(l.Next(0, true, 5, 5), Order.Take, "falsche Waffe weg"); Same(l.Next(0, true, 0, 5.3f), Order.Give, "richtige her"); }
    static void LostWeapon() { var l = New(); Same(l.Next(0, true, 0, 1), Order.Give, "erste"); Same(l.Next(0, true, 0, 1.2f), Order.None, "warten"); Same(l.Next(0, true, 0, 1.5f), Order.Give, "kam nicht an, noch einmal"); }
    static void EmptyHandReported() { var l = New(); l.EmptyHand(0); Same(l.Next(0, true, 1, 5), Order.Take, "Host nimmt sie zurueck"); Same(l.Next(0, true, 0, 5.3f), Order.Give, "und gibt neu"); Same(l.Next(0, true, 1, 5.4f), Order.None, "einmal genuegt"); }

    static void NoFloodOfOrders()
    {
        var l = New(); int give = 0, take = 0;
        for (int i = 0; i < 600; i++) { var o = l.Next(0, true, 0, 1 + i / 60f); if (o == Order.Give) give++; }
        for (int i = 0; i < 600; i++) { var o = l.Next(1, true, 3, 1 + i / 60f); if (o == Order.Take) take++; }
        Check(give <= 21 && take <= 21, $"hoechstens zweimal je Sekunde, auch wenn nichts ankommt: {give}, {take}");
    }

    static void StartLevel() { Same(New(2, 6).Level(0), 6, "Startstufe fuer Tests"); Same(New(2, 99).Level(0), 7, "begrenzt"); Same(New(2, -3).Level(0), 1, "begrenzt"); }

    // ---- knife

    static void KnifeLock()
    {
        var k = new Knife(); Check(k.MayStab(1, 0, T), "am Anfang frei"); k.Stab(10);
        Check(k.Locked(10, T) && k.Locked(11.19f, T) && !k.Locked(11.21f, T), "Waffe 1,2 s gesperrt"); Check(!k.MayStab(3, 11, T) && k.MayStab(3, 11.21f, T), "so lange auch kein zweiter Stich");
        k.Stab(20); k.Reset(); Check(!k.Locked(20.1f, T), "nach dem Tod frei"); Check(T.BladeSeconds < T.StabPause && T.StabSwing < T.BladeSeconds, "Reihenfolge: Treffer, Klinge weg, Waffe frei");
    }

    static void NoKnifeWithGold() { var k = new Knife(); Check(!k.MayStab(7, 0, T) && k.MayStab(6, 0, T), "mit dem goldenen Messer kein Stich"); }

    static void BotsStabSometimes()
    {
        var b = new BotKnife(5); int n = 0, tries = 0; float t = 0;
        for (int i = 0; i < 60 * 2000; i++) { t += 1 / 60f; if (b.Wants(1.5f, 1, t, T)) n++; } tries = 2000;
        Check(Math.Abs(n / (float)tries - 0.3f) < 0.05f, $"etwa 30 % je Gelegenheit: {n / (float)tries:0.00}");
    }

    static void BotsNeedReach() { var b = new BotKnife(1); for (int i = 0; i < 500; i++) Check(!b.Wants(1.9f, 1, i * 2, T) && !b.Wants(1, 0.3f, i * 2 + 1, T), "nur nah und voraus"); }

    // ---- numbers

    static void WeaponValues()
    {
        var want = new[] { (4, 1, 0.3f), (2, 8, 0.9f), (2, 1, 0.1f), (3, 1, 0.18f), (10, 1, 1.5f), (3, 1, 0.25f), (10, 1, 0.9f) };
        for (int i = 1; i <= 7; i++)
        {
            var w = Weapon.Of(i, T); Same((w.Damage, w.Pellets, w.Pause), want[i - 1], "Waffe " + i);
            float s = w.SecondsToKill(10); Check(s <= 0.91f, $"Waffe {i} toetet in {s:0.00} s");
        }
        Same(Weapon.Of(6, T).Kind, Kind.Beam, "Strahler"); Same(Weapon.Of(7, T).Kind, Kind.Knife, "goldenes Messer"); Same(Weapon.Of(5, T).SecondsToKill(10), 0f, "ein Schuss");
        Check(Weapon.Of(2, T).Spread > Weapon.Of(3, T).Spread && Weapon.Of(1, T).Spread == 0, "Streuung");
    }

    // ---- messages

    static void Messages()
    {
        foreach (What w in Enum.GetValues(typeof(What))) foreach (var (a, b) in new (short, short)[] { (0, 7), (300, -1), (-1, 12345) })
        {
            Check(Wire.TryNews(Wire.News(new Happened { What = w, By = a, Player = b, Level = 5 }), out var h) && h.What == w && h.By == a && h.Player == b && h.Level == 5, $"Ereignis {w} {a} {b}");
            Check(Wire.TryEmptyHand(Wire.EmptyHand(b), out var p) && p == b, "leere Hand " + b);
        }
        Check(Wire.IsHello(Wire.Hello()) && Wire.SameVersion(Wire.Hello()) && !Wire.IsSetup(Wire.Hello()), "Hallo");
    }

    static void BrokenMessages()
    {
        var rnd = new Random(3); var ok = Wire.News(new Happened { What = What.Up, By = 1, Player = 2, Level = 3 });
        foreach (var d in new[] { null, new byte[0], new byte[] { 1 }, ok.Take(7).ToArray(), ok.Concat(new byte[1]).ToArray() }) { Check(!Wire.TryNews(d, out _) && !Wire.TryEmptyHand(d, out _) && !Wire.TrySetup(d, new Tuning()) && !Wire.IsHello(d), "kaputte Nachricht"); }
        var v = (byte[])ok.Clone(); v[1]++; Check(!Wire.TryNews(v, out _), "andere Version"); v = (byte[])ok.Clone(); v[7] = 9; Check(!Wire.TryNews(v, out _), "Stufe 9"); v = (byte[])ok.Clone(); v[2] = 77; Check(!Wire.TryNews(v, out _), "unbekanntes Ereignis");
        for (int i = 0; i < 20000; i++) { var d = new byte[rnd.Next(0, 200)]; rnd.NextBytes(d); Wire.TryNews(d, out _); Wire.TryEmptyHand(d, out _); Wire.TrySetup(d, new Tuning()); }
    }

    static void SetupMessage()
    {
        var a = new Tuning { SwapSeconds = 0.7f, ShotgunPellets = 5, WalkSpeed = 6.5f }; var b = new Tuning();
        Check(Wire.TrySetup(Wire.Setup(a), b), "lesbar"); foreach (var f in typeof(Tuning).GetFields()) Same(f.GetValue(b), f.GetValue(a), f.Name);
        var bad = Wire.Setup(new Tuning { WalkSpeed = float.NaN }); var c = new Tuning(); Check(!Wire.TrySetup(bad, c) && c.WalkSpeed == 7, "keine Zahl wird abgelehnt, nichts geaendert");
        Check(!Wire.TrySetup(Wire.Setup(new Tuning { Range = -1 }), new Tuning()), "negativ wird abgelehnt");
    }

    // ---- texts and sounds

    static void TextsComplete()
    {
        foreach (bool de in new[] { true, false })
        {
            var x = new Texts(de); Same(Enumerable.Range(1, 7).Select(x.Weapon).Distinct().Count(), 7, "sieben Namen");
            foreach (var s in Enumerable.Range(1, 7).SelectMany(i => new[] { x.Now(i), x.Now(i, 1), x.Now(i, 2), x.Up(i), x.Stabbed(i), x.Half(1) }).Concat(new[] { x.Caught, x.Golden("A"), x.Won("A"), x.Without("A"), x.HostWithout, x.WrongVersion, x.BrokenMod })) Check(s.Length > 3 && s.Length < 60, "Laenge: " + s);
        }
        Same(new Texts(true).Now(3), "Waffe 3 von 7", "Anzeige"); Same(new Texts(true).Now(3, 2), "Waffe 3 von 7, noch 2 Kills", "Anzeige"); Same(new Texts(true).Half(1), "Treffer! Noch 1 Kill", "Anzeige"); Same(new Texts(false).Now(5, 1), "Weapon 5 of 7, 1 kill to go", "Anzeige"); Same(new Texts(true).Stabbed(2), "Erstochen! Zurück auf 2 / 7", "Anzeige");
    }

    static void NoticeFliesIn()
    {
        var n = new Notice(); Check(!n.Visible(0) && !n.Visible(100), "am Anfang nichts"); n.Show("A", 2, 10);
        Check(n.Visible(10) && n.Visible(11.99f) && !n.Visible(12.01f), "2 s zu sehen"); Check(n.Place(10) == 1 && n.Place(10.1f) < 0.5f && n.Place(10.2f) < 0.001f && n.Place(11) == 0, "fliegt in 0,2 s ein"); Check(n.Alpha(11) == 1 && n.Alpha(11.9f) < 0.6f && n.Alpha(13) == 0, "blendet aus");
        n.Show("B", 1, 11.5f); Same(n.Text, "B", "das Neue ersetzt das Alte");
    }

    /// Strongest frequency between 100 and 2000 Hz.
    static double Pitch(float[] d, double from, double to)
    {
        int a = (int)(from * Tones.Rate), b = Math.Min(d.Length, (int)(to * Tones.Rate)); double best = 0, hz = 0;
        for (double f = 100; f < 2000; f += 4) { double s = 0, c = 0; for (int i = a; i < b; i += 4) { double w = 2 * Math.PI * f * i / Tones.Rate; s += d[i] * Math.Sin(w); c += d[i] * Math.Cos(w); } double p = s * s + c * c; if (p > best) { best = p; hz = f; } }
        return hz;
    }

    static void Sounds()
    {
        double last = 0;
        for (int i = 1; i <= 7; i++) { var d = Tones.Up(i); double hz = Pitch(d, 0.15, 0.4); Check(hz > last && Math.Abs(hz - Tones.UpHz(i)) < 12, $"Stufe {i} hoeher als davor: {hz:0} Hz"); last = hz; Clean(d, "Aufstieg " + i); }
        var down = Tones.Down(); double low = Pitch(down, 0.1, 0.5); Check(low > 370 && low < 430 && Math.Abs(down.Length / (double)Tones.Rate - 0.6) < 0.01, $"Rueckstufung tief und 0,6 s: {low:0} Hz"); Clean(down, "Rueckstufung"); Clean(Tones.Golden(), "goldenes Messer");
    }

    static void Clean(float[] d, string name) { float most = d.Max(Math.Abs); Check(most > 0.85f && most <= 0.91f && d.All(x => !float.IsNaN(x)), name + ": Lautstaerke"); Check(Math.Abs(d[0]) < 0.01f && Math.Abs(d[d.Length - 1]) < 0.01f, name + ": knackt nicht"); }

    // ---- everything together: random rounds with lost orders, respawns and stabs

    static void AboveTheBar()
    {
        Action<float, float, string> near = (got, want, what) => Check(Math.Abs(got - want) < 0.001f, $"{what}: {got}, erwartet {want}");
        near(Bar.Floor(0, 1080, 0, 1080), -0.31f, "ganzer Bildschirm");
        near(Bar.Floor(300, 540, 300, 540), -0.31f, "Mod-Editor, das Bild liegt mitten im Fenster");
        near(Bar.Floor(0, 1080, 540, 540), -0.5f, "obere Haelfte: nichts verdeckt");
        near(Bar.Floor(0, 1080, 0, 540), -0.12f, "untere Haelfte: doppelter Anteil");
        near(Bar.Floor(0, 1080, 0, 0), -0.5f, "kein Bild");
    }

    static void HealthBarsShown()
    {
        Check(!HealthBars.Shown(true, 5), "der eigene verdeckt das Fadenkreuz"); Check(HealthBars.Shown(false, 5), "andere bleiben"); Check(!HealthBars.Shown(false, 1), "direkt vor der Kamera zu gross");
    }

    static void WholeRounds()
    {
        var rnd = new Random(11); int wins = 0, demoted = 0; var lengths = new List<float>();
        for (int round = 0; round < 300; round++)
        {
            var l = New(8, 1, 4); var held = new int[8]; var dead = new float[8]; var wrong = new float[8]; float t = 0; const float dt = 1 / 30f;
            for (int i = 0; i < 8; i++) dead[i] = -1;
            for (; t < 120 && !l.Over; t += dt)
            {
                for (short i = 0; i < 8 && !l.Over; i++)
                {
                    if (dead[i] >= 0) held[i] = 0;
                    if (dead[i] >= 0 && t >= dead[i]) dead[i] = -1;
                    bool ready = dead[i] < 0; int level = l.Level(i);
                    switch (l.Next(i, ready, held[i], t)) { case Order.Take: held[i] = 0; break; case Order.Give: Check(held[i] == 0, "gibt nur in die leere Hand"); if (rnd.NextDouble() > 0.1) held[i] = level; break; }
                    wrong[i] = ready && t > 1.1f && held[i] != l.Level(i) ? wrong[i] + dt : 0;
                    Check(wrong[i] < 4, "niemand steht lange mit falscher Waffe da");
                    // Somebody else dies about every five seconds per player.
                    if (!ready || held[i] == 0 || rnd.NextDouble() > dt / 4) continue;
                    short v = (short)rnd.Next(8); if (v == i || dead[v] >= 0) continue;
                    bool stab = held[i] < 7 && rnd.NextDouble() < 0.15; int before = l.Points(v), mine = l.Points(i);
                    l.Killed(i, v, stab, t); dead[v] = t + 2;
                    if (stab) { demoted += before - l.Points(v); Check(l.Points(i) == mine && l.Points(v) == Mod.Start(Math.Max(1, Mod.LevelOf(before) - 1)), "Stich"); } else Check(l.Points(v) == before && l.Points(i) - mine <= 1, "Schuss");
                }
            }
            if (l.Over) { wins++; lengths.Add(t); Check(Enumerable.Range(0, 8).Count(i => l.Points((short)i) == 11) == 1, "genau ein Sieger"); }
        }
        lengths.Sort(); Check(demoted > 500, "Rueckstufungen kommen vor: " + demoted);
        Console.WriteLine($"        300 Zufallsrunden mit acht Spielern: {wins} vor Ablauf entschieden, Mitte {(lengths.Count > 0 ? lengths[lengths.Count / 2] : 0):0} s, {demoted} Punkte durch Stiche verloren");
    }
}
