using System;
using System.Collections.Generic;
using System.Linq;
using Vollschwung.Core;

static partial class Tests
{
    static Ball Flying(Vec at, float degrees, float speed, short by = 0)
    {
        double w = degrees * Math.PI / 180;
        return new Ball { Mode = Mode.Fly, Pos = at, Dir = new Vec((float)Math.Cos(w), (float)Math.Sin(w)), Speed = speed, By = by, StopTotal = 100 };
    }

    static void BallTests()
    {
        // Hitstop as measured in the original: new speed -> frames
        foreach (var (speed, frames) in new[] { (9, 5), (20, 12), (34, 22), (50, 33), (82, 53), (116, 76), (167, 109), (194, 118), (388, 117) })
            Near($"Stopp bei Tempo {speed}", Rules.StopFrames(T, speed, false, false), frames, 2);
        Near("Stopp online mindestens", Rules.StopFrames(T, 9, false, true), 8, 0);

        var arena = Arena.For(4); var rnd = new Random(1);
        bool inside = true, length = true; int skipped = 0, met = 0; float drift = 0;
        foreach (float speed in new[] { 8f, 30, 90, 300, 1240, 5000, 1e6f })
            for (int n = 0; n < 60; n++)
            {
                var b = Flying(new Vec(rnd.Next(-600, 600), rnd.Next(20, 480)), rnd.Next(360), speed);
                var body = new Fighter { Pos = new Vec(rnd.Next(-550, 550), rnd.Next(0, 380)) }.Body;
                for (int i = 0; i < 600; i++)
                {
                    var from = b.Pos; var way = Flight.Way(b, arena, out int wall);
                    // The same piece in very small steps must give the same answer as the ray.
                    bool ray = body.Enter(from, way, 10) <= 1, slow = false;
                    int parts = Math.Max(1, (int)(way.Length / 2));
                    for (int q = 0; q <= parts && !slow; q++) slow = body.Enter(from + way * (q / (float)parts), new Vec(), 10) <= 1;
                    if (slow) { met++; if (!ray) skipped++; }
                    Flight.Go(ref b, arena, T, way, wall);
                    inside &= Math.Abs(b.Pos.X) <= arena.Half - 9.99f && b.Pos.Y >= 9.99f && b.Pos.Y <= arena.Height - 9.99f;
                    drift = Math.Max(drift, Math.Abs(b.Dir.Length - 1));
                }
            }
        length = drift < 1e-3f;
        Check("Ball bleibt bei Tempo 8 bis 1.000.000 in der Halle", inside);
        Check("Ball ueberspringt nie eine Figur", skipped == 0 && met > 1000, $"{met} Treffer, {skipped} verpasst");
        Check("Richtung behaelt ihre Laenge", length, $"{drift:0.000000}");

        var fly = Flying(new Vec(0, 200), 0, 50); int pause = 0, walls = 0, total = 0;
        while (walls < 2) { total++; var way = Flight.Way(fly, arena, out int wall); if (fly.Pause > 0) pause++; if (Flight.Go(ref fly, arena, T, way, wall)) walls++; }
        Near("Tempo 50: quer durch die Halle (Bilder)", total - 13 - 4, 1220 / 50f, 1.5);
        Near("Pause an der Wand", pause, 4, 0);

        var f = new Fighter { Facing = 1, Move = Move.Straight, Grounded = true };
        Ball Swing(Ball b, short by, int charge = 0, Move m = Move.Straight) { var g = f; g.Charge = (short)charge; g.Move = m; return Flight.Hit(b, b.Pos, g, by, T, 8, false); }
        var x = Ball.New(new Vec(0, 100), 8, 0);
        x = Swing(x, 1); Near("Erster Schlag", x.Speed, 9, 0); Check("Ball gehoert dem Schlaeger", x.By == 1);
        x.Speed = 100; x.Stop = 0;
        x = Swing(x, 1, 24); Near("Voll aufgeladen", x.Speed, 200, 0);
        x.Speed = 100; x = Swing(x, 1, 24); Near("Zweites Mal selber Spieler", x.Speed, 175, 0);
        x.Speed = 100; x = Swing(x, 1, 24); Near("Drittes Mal", x.Speed, 156, 0);
        x.Speed = 100; x = Swing(x, 2, 24); Near("Nach dem Gegner wieder doppelt", x.Speed, 200, 0);
        x = Swing(x, 2, 0, Move.Spike); x.Speed = 100; x = Swing(x, 2, 24); Near("Nach einem Abwaertsschlag wieder doppelt", x.Speed, 200, 0);
        x.Speed = 40; Near("Schmetterschlag verdoppelt ohne Aufladen", Swing(Flying(new Vec(0, 80), 0, 40), 1, 0, Move.Smash).Speed, 80, 0);
        x.Speed = 50; Check("Aufgeladen steht der Ball kuerzer", Swing(x, 1, 24).Stop < Rules.StopFrames(T, 100, false, false), Swing(x, 1, 24).Stop + " Bilder");
        Near("Hoch: Winkel", Math.Atan2(Flight.Direction(Move.Up, 1, true, 0).Y, Flight.Direction(Move.Up, 1, true, 0).X) * 180 / Math.PI, 60, 0.1);

        var lob = Swing(Flying(new Vec(0, 80), 0, 40), 1, 0, Move.Bunt); lob.Stop = 0; float top = 0; int up = 0;
        for (int i = 0; i < 400; i++) { Flight.Step(ref lob, arena, T); if (lob.Pos.Y > top) { top = lob.Pos.Y; up = i + 1; } }
        Near("Stupser steigt", top - 80, 153, 8); Near("Stupser steigt (Bilder)", up, 32, 2); Near("Danach liegt der Ball", lob.Pos.Y, 10, 0.1); Near("Stupser bremst", lob.Speed, 37, 0);
        Check("Gestupster Ball ist harmlos", !lob.Deadly(5));
        Near("Bremse: vor 40 s", Rules.SlowestBall(T, 2399), 8, 0); Near("Bremse: ab 40 s", Rules.SlowestBall(T, 2400), 30, 0); Near("Bremse: bei 60 s", Rules.SlowestBall(T, 3600), 70, 0);
    }

    static void FigureTests()
    {
        var arena = Arena.For(4);
        var f = Sim.Spawn(new Vec(0, 0), 1); float top = 0; int up = 0;
        for (int i = 0; i < 60; i++) { Sim.Step(ref f, arena, T, i == 0 ? Press(Btn.Jump) : None, false); if (f.Pos.Y > top) { top = f.Pos.Y; up = i + 1; } }
        Near("Sprunghoehe", top, 250, 10); Near("Sprung nach oben (Bilder)", up, 26, 2); Check("Wieder am Boden", f.Grounded);
        f = Sim.Spawn(new Vec(0, 0), 1); top = 0;
        for (int i = 0; i < 90; i++) { Sim.Step(ref f, arena, T, i == 0 || i == 24 || i == 40 ? Press(Btn.Jump) : None, false); top = Math.Max(top, f.Pos.Y); }
        Check("Doppelsprung, aber kein dritter", top > 370 && top < 384.1f, $"{top:0}");
        f = Sim.Spawn(new Vec(0, 0), 1);
        for (int i = 0; i < 40; i++) Sim.Step(ref f, arena, T, Stick(1), false);
        Near("Lauftempo", f.Vel.X, 9, 0.01);
        for (int i = 0; i < 200; i++) Sim.Step(ref f, arena, T, Stick(1), false);
        Near("Wand haelt", f.Pos.X, arena.Half - 30, 0.01);

        foreach (var (name, x, y, air, want) in new[] { ("hoch", 0f, 1f, false, Move.Up), ("gerade", 1f, 0f, false, Move.Straight), ("runter", 0f, -1f, false, Move.Down), ("Luft gerade", 0f, 0f, true, Move.Straight), ("Schmetterschlag", 1f, 0f, true, Move.Smash), ("Abwaertsschlag", 0f, -1f, true, Move.Spike) })
        {
            f = Sim.Spawn(new Vec(0, 0), 1);
            if (air) for (int i = 0; i < 12; i++) Sim.Step(ref f, arena, T, i == 0 ? Press(Btn.Jump) : None, false);
            Sim.Step(ref f, arena, T, Press(Btn.Swing, x, y), false); Sim.Step(ref f, arena, T, Stick(x, y), false);
            int active = 0, busy = 0; var got = f.Move;
            for (int i = 0; i < 60 && f.State != St.Free; i++) { if (f.Hitting(T)) active++; busy++; Sim.Step(ref f, arena, T, None, false); }
            Check("Schlag " + name, got == want && active == 20 && busy == 31, $"{got}, {active} Bilder wirksam, {busy} insgesamt");
        }

        // A hit from beginning to end: fetch the ball, hang with it, change the direction, let it fly.
        var w = Alone(2, out var s);
        w.Begin(); Run(w, 200);
        Near("Neuer Ball liegt am Boden", w.Balls[0].Now.Pos.Y, 10, 0.1);
        s[0].F.Pos = new Vec(-60, 0);
        Run(w, 1, q => q == s[0] ? Press(Btn.Swing) : None); Run(w, 2);
        var b = w.Balls[0];
        Check("Schlag trifft den Ball", b.Now.By == 0 && b.Now.Stop > 0, $"Tempo {b.Now.Speed}, Stopp {b.Now.Stop}");
        Vec other = s[1].F.Pos; int stopped = 0; float still = b.Now.Pos.X;
        while (b.Now.Stop > 0) { Run(w, 1, q => q == s[0] ? Stick(0, 1) : Stick(-1)); stopped++; }
        Check("Der andere laeuft waehrend des Stopps weiter", s[1].F.Pos.X < other.X - 5); Check("Ball und Schlaeger stehen", b.Now.Pos.X == still && s[0].F.Pos.X == -60);
        Run(w, 3);
        Near("Richtung im Stopp geaendert", Math.Atan2(b.Now.Dir.Y, b.Now.Dir.X) * 180 / Math.PI, 60, 0.1);
        Check("Danach Pause des Schlaegers", s[0].F.State == St.Recover);

        // Struck: only by the ball of somebody else
        foreach (short by in new short[] { 0, 1 })
        {
            w = Alone(3, out s); w.Begin(); Run(w, 100);
            Put(w, Flying(new Vec(-300, 60), 0, 200, by));
            s[0].F.Pos = new Vec(0, 0); s[1].F.Pos = new Vec(400, 0); s[2].F.Pos = new Vec(-500, 0);
            Run(w, 14);
            Check(by == 0 ? "Eigener Ball tut nichts" : "Fremder Ball wirft raus", s[0].Alive == (by == 0) && w.Events.Any(e => e.Kind == What.Out && e.Player == 0) == (by == 1));
            if (by == 1) { Check("Vorher kein neuer Ball", !w.Balls.Any(q => q.Active)); Run(w, 125); Check("Neuer Ball nach 2 s", w.Balls[0].Now.Mode == Mode.Hang || w.Balls[0].Now.Mode == Mode.Drop); }
        }

        // Taking the ball over while it stands
        w = Alone(3, out s); w.Begin(); Run(w, 100);
        Put(w, Flying(new Vec(-600, 60), 0, 150, 2)); s[0].F.Pos = new Vec(0, 0); s[0].F.Facing = -1; s[1].F.Pos = new Vec(300, 0); s[1].F.Facing = 1; s[2].F.Pos = new Vec(550, 0);
        Run(w, 1, q => q == s[0] ? Press(Btn.Swing) : None); Run(w, 4);
        Check("Erster Spieler hat den Ball", w.Balls[0].Now.By == 0 && w.Balls[0].Now.Stop > 0);
        s[1].F.Pos = new Vec(-120, 0); s[1].F.Facing = 1;
        Run(w, 1, q => q == s[1] ? Press(Btn.Swing) : None); Run(w, 3);
        Check("Im Stopp kann ihn niemand nehmen", w.Balls[0].Now.By == 0 && s[1].F.State == St.Swing);
        while (s[1].F.State != St.Free || w.Balls[0].Now.Stop > 8) Run(w, 1);
        Run(w, 1, q => q == s[1] ? Press(Btn.Swing) : None); while (w.Balls[0].Now.Stop > 0 && w.Balls[0].Now.By == 0) Run(w, 1); Run(w, 2);
        Check("Beim Loslassen schon", w.Balls[0].Now.By == 1 && w.Balls[0].Now.Speed == 152, $"{w.Balls[0].Now.By}, Tempo {w.Balls[0].Now.Speed}");
        while (s[0].F.State != St.Free || w.Balls[0].Now.Stop > 6) Run(w, 1);
        Run(w, 1, q => q == s[0] ? Press(Btn.Swing) : None); while (w.Balls[0].Now.Stop > 0) Run(w, 1); Run(w, 1);
        Check("Niemand zweimal am selben Punkt", w.Balls[0].Now.By == 1 && w.Balls[0].Now.Stop == 0);

        // Two at the same time
        w = Alone(3, out s); w.Begin(); Run(w, 100);
        Put(w, Flying(new Vec(-200, 60), 0, 60, 2)); s[0].F.Pos = new Vec(0, 0); s[0].F.Facing = -1; s[1].F.Pos = new Vec(10, 0); s[1].F.Facing = -1; s[2].F.Pos = new Vec(550, 0);
        Run(w, 1, q => q == s[2] ? None : Press(Btn.Swing)); Run(w, 4);
        Check("Zwei gleichzeitig: Ball gehoert niemandem", w.Balls[0].Now.By == -1 && w.Balls[0].Now.Mode == Mode.Lob && w.Balls[0].Now.Speed == 60 && w.Events.Any(e => e.Kind == What.Clash));
        Check("Beide prallen zurueck", s[0].F.State == St.Recover && s[1].F.State == St.Recover && Math.Abs(s[0].F.Vel.X) > 1 && Math.Abs(s[1].F.Vel.X) > 1);
        Run(w, 200); Check("Danach liegt er und ist harmlos", w.Alive == 3 && w.Balls[0].Now.Pos.Y < 11 && w.Balls[0].Now.Taken == 0);

        // Fast balls: a swing in time always saves
        int saved = 0;
        foreach (float speed in new[] { 50f, 300, 1500, 1e6f })
        {
            w = Alone(2, out s); w.Begin(); Run(w, 100);
            s[0].F.Pos = new Vec(200, 0); s[0].F.Facing = -1; s[1].F.Pos = new Vec(580, 0);
            Run(w, 1, q => q == s[0] ? Press(Btn.Swing) : None); Run(w, 1);
            Put(w, Flying(new Vec(-400, 60), 0, speed, 1)); Run(w, 12);
            if (s[0].Alive && w.Balls[0].Now.By == 0) saved++;
        }
        Check("Rechtzeitiger Schlag rettet bei jedem Tempo", saved == 4, saved + " von 4");
    }

    /// Puts a ball into the game as if somebody had just hit it.
    static void Put(World w, Ball b)
    {
        var m = typeof(World).GetMethod("Publish", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        m.Invoke(w, new object[] { 0, b }); w.Events.Clear();
    }

    static void WireTests()
    {
        var t = new Tuning { StartSpeed = 11, StopMax = 60 }; var u = new Tuning();
        Check("Werte kommen an", Wire.TrySetup(Wire.Setup(t), u) && u.StartSpeed == 11 && u.StopMax == 60);
        var broken = Wire.Setup(t); BitConverter.GetBytes(float.NaN).CopyTo(broken, 8);
        Check("Unsinnige Werte abgelehnt", !Wire.TrySetup(broken, u) && u.StartSpeed == 11);
        var n = new Node { Ball = 1, Id = 77, Base = 5, Tick = 1234567, Rev = 9, State = Flying(new Vec(1, 2), 30, 99, 3) };
        n.State.Stop = 40; n.State.StopTotal = 60; n.State.Swing = 200; n.State.Chain = 3; n.State.Taken = 9; n.State.From = n.State.Pos;
        var d = Wire.Node(4, n);
        Check("Schlag kommt an", Wire.TryRead(d, 4, out var m) && m.Node.Id == 77 && m.Node.Tick == 1234567 && m.Node.State.Equals(n.State), d.Length + " Byte");
        Check("Nachricht einer anderen Runde zaehlt nicht", !Wire.TryRead(d, 5, out _));
        var f = new Fighter { Pos = new Vec(3, 4), Vel = new Vec(-1, 2), Facing = -1, State = St.Swing, Move = Move.Smash, Swing = 8, Frame = 12, Charge = 30, Grounded = true, Jumps = 2, StickX = -1 };
        Check("Figur kommt an", Wire.TryRead(Wire.States(0, new List<FighterState> { new FighterState { Id = 6, Tick = 50, F = f } }), 0, out m) && m.States[0].F.Equals(f));
        var rnd = new Random(3); int crashed = 0;
        for (int i = 0; i < 20000; i++)
        {
            var x = (byte[])d.Clone(); int cut = rnd.Next(4);
            for (int q = 0; q < 1 + rnd.Next(5); q++) x[rnd.Next(2, x.Length)] = (byte)rnd.Next(256);
            if (cut == 0) x = x.Take(rnd.Next(x.Length)).ToArray();
            try { Wire.TryRead(x, 4, out _); } catch { crashed++; }
        }
        Check("20000 kaputte Nachrichten ohne Absturz", crashed == 0, crashed + " Abstuerze");
    }
}
