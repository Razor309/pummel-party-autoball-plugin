using System;
using System.Collections.Generic;
using System.Linq;
using Dodgeball.Core;

/// Plain console tests (no test framework, so nothing has to be downloaded). Exit code 1 on failure.
static partial class Tests
{
    static readonly Tuning T = new Tuning();
    static readonly Arena Hall = new Arena();
    static readonly Arena Open = new Arena { HalfWidth = 1000, Height = 1000 };      // no wall in the way
    static readonly Vec3 Ahead = new Vec3(1, 0, 0);
    static int _failed, _before;

    static void Check(bool ok, string what) { if (!ok && ++_failed - _before < 5) Console.WriteLine("    FEHLER: " + what); }
    static void Near(float got, float want, float tol, string what) => Check(Math.Abs(got - want) <= tol, $"{what}: {got:0.000}, erwartet {want:0.000} +- {tol:0.000}");
    static Vec3 V(float x, float y, float z) => new Vec3(x, y, z);
    static Vec3 Eye(Vec3 feet) => feet + V(0, T.EyeHeight, 0);

    static readonly string[] Long = { nameof(SameSkillAtEveryPing), nameof(NoRocketGetsLost), nameof(BotRounds), nameof(BotSkills), nameof(TwoRocketsOnline) };

    /// Arguments: names of single tests, "kurz" for all but the long ones, otherwise all.
    static int Main(string[] only)
    {
        if (only.Length == 2 && only[0] == "Toene") { WriteSounds(only[1]); return 0; }
        foreach (var t in new Action[] { SpeedPerDeflection, WindowFromTheFront, WindowFromTheSide, OnlyTheTarget, CooldownAfterMiss, SteeringAfterwards, SteeringPad,
            SlowInCurves, FlightTimes, BodyHit, FastRocketHitsBody, HallShape, Bounces, NeverLeavesTheHall, BlindAfterBounce, FloorShot,
            FarthestInView, NeverTheThrower, TakenTargets, UpwardsIsLuck, NobodyLeft, Stalling, Retargeting, HeadStart, DuelRhythm, DuelNeedsRoom, Orbiting,
            Messages, OnePlayerOneMachine, WindowIsTheSameAtEveryPing, HandOver, SlowedForTheOthers, SecondsAfterRelease, TwoRocketsOnePress, DeadTarget, SilentPlayer, PlayerLeaves, Cheating, LateRelease, OldRound, CameraPicture, CameraInside, SetupMessage, SetupBroken, Sounds, ShakeOfTheCamera, EventsKnowTheWay, AlarmSound, AlarmPerPlayer, AlarmOncePerTarget, RedEdge, ArrowToTheRocket, AboveTheBar, LikelyTarget, LikelyIsRight, MarkInThePicture, NewsLines, ReadableColors, HoldBeforeStart, RoundLaunches, SecondRocketRule, HurryAndEnd, RoundOnline, BotSkills, BotTurnsSlowly, BotThrows, BotStaysInside, BotKeepsAway, BotsAreFooled, BotRounds, SameSkillAtEveryPing, NoRocketGetsLost, TwoRocketsOnline })
        {
            if (only.Length > 0 && !only.Contains(t.Method.Name) && !(only[0] == "kurz" && !Long.Contains(t.Method.Name))) continue;
            _before = _failed;
            try { t(); } catch (Exception e) { _failed++; Console.WriteLine("    AUSNAHME " + e); }
            Console.WriteLine((_failed == _before ? "ok      " : "FEHLER  ") + t.Method.Name);
        }
        Console.WriteLine(_failed == 0 ? "Alle Tests bestanden." : _failed + " Pruefungen fehlgeschlagen.");
        return _failed == 0 ? 0 : 1;
    }

    /// A rocket that has just been released towards the target with n deflections.
    static Rocket Flying(Vec3 pos, Vec3 aim, int n, short target = 1)
    {
        var r = new Rocket { Pos = pos, Target = -1, By = 0, Deflections = n - 1 };
        Flight.Release(ref r, aim, target, T);
        return r;
    }

    /// Seconds until the hit, or -1.
    static float TimeToHit(Rocket r, Vec3 feet, Arena arena, float limit = 8, Tuning t = null)
    {
        for (int i = 1; i <= limit * Tuning.Rate; i++) if (Flight.Step(ref r, feet, arena, t ?? T) == Flew.Hit) return i * Tuning.Tick;
        return -1;
    }

    // ---- speed and window, values of the original in HU/s

    static void SpeedPerDeflection()
    {
        foreach (var (n, hu) in new[] { (1, 1200), (2, 1450), (5, 2200), (10, 3450), (11, 3500), (52, 3500) })
        {
            var r = Flying(Eye(V(0, 0, 0)), Ahead, n); var from = r.Pos;
            Flight.Step(ref r, V(500, 0, 0), Open, T);
            Near((r.Pos - from).Length * Tuning.Rate / Tuning.HU, hu, 5, $"Tempo nach {n} Rueckschlaegen in HU/s");
        }
    }

    /// Steps in which a press would still have saved the player.
    static int Window(int n, Vec3 aim)
    {
        var feet = V(0, 0, 0); int steps = 0;
        var r = Flying(Eye(feet) + V(20, 0, 0), V(-1, 0, 0), n);
        for (int i = 0; i < 600; i++)
        {
            if (Flight.InReach(r.Pos, feet, aim, T)) steps++;
            if (Flight.Step(ref r, feet, Open, T) == Flew.Hit) return steps;
        }
        return -1;
    }

    static void WindowFromTheFront()
    {
        foreach (var (n, ms) in new[] { (0, 244f), (2, 160f), (5, 105f), (12, 66f) }) Near(Window(n, Ahead) * 1000f / Tuning.Rate, ms, 17, $"Fenster nach {n} Rueckschlaegen in ms");
    }

    static void WindowFromTheSide()
    {
        float s = (float)Math.Sqrt(0.75);
        int front = Window(0, Ahead), side = Window(0, V(0.5f, 0, s)), back = Window(0, V(-1, 0, 0));
        Check(side > 0 && side < front * 0.6f, $"60 Grad daneben geschaut: {side} statt {front} Schritte"); Check(back == 0, "schlaegt nach hinten: " + back);
    }

    // ---- deflecting

    static Rocket InFront(short target = 1) { var r = Flying(Eye(V(0, 0, 0)) + V(3, 0, 0), V(-1, 0, 0), 1, target); return r; }

    static void OnlyTheTarget()
    {
        var r = InFront(target: 2); var b = new Blaster();
        Check(!Flight.Deflect(ref r, ref b, 1, V(0, 0, 0), Ahead, false, T) && r.Target == 2, "ein Fremder schlaegt die Rakete");
        r = InFront(); b = new Blaster();
        Check(Flight.Deflect(ref r, ref b, 1, V(0, 0, 0), Ahead, false, T) && r.By == 1 && r.Target == -1, "das Ziel schlaegt sie nicht");
        b = new Blaster(); Check(!Flight.Deflect(ref r, ref b, 1, V(0, 0, 0), Ahead, false, T), "zweimal geschlagen");
    }

    static void CooldownAfterMiss()
    {
        var far = Flying(Eye(V(0, 0, 0)) + V(15, 0, 0), V(-1, 0, 0), 1); var b = new Blaster();
        Check(!Flight.Deflect(ref far, ref b, 1, V(0, 0, 0), Ahead, false, T), "trifft aus 15 Einheiten");
        int wait = 0; var near = InFront();
        while (wait < 200 && !Flight.Deflect(ref near, ref b, 1, V(0, 0, 0), Ahead, false, T)) { b.Step(); wait++; }
        Near(wait * Tuning.Tick, 0.75f, 0.001f, "Abklingzeit nach einem Fehlschlag");
    }

    static int StepsUntilAim(bool pad, out Rocket r)
    {
        r = InFront(); var b = new Blaster(); int n = 0;
        if (!Flight.Deflect(ref r, ref b, 1, V(0, 0, 0), Ahead, pad, T)) return -1;
        while (n < 100) { n++; if (Flight.Step(ref r, V(0, 0, 0), Open, T) == Flew.NeedsAim) return n; }
        return -1;
    }

    static void SteeringAfterwards()
    {
        float old = InFront().Speed;
        Check(StepsUntilAim(false, out var r) == 5, "Lenkzeit ist nicht 5 Bilder");
        Near((r.Pos - (Eye(V(0, 0, 0)) + V(3, 0, 0))).Length, old * 5 * Tuning.Tick, 0.01f, "Weg waehrend der Lenkzeit"); Check(r.Pos.X > 3, "fliegt nicht vom Schlaeger weg");
        Check(r.Deflections == 1 && r.Speed == old, "schneller schon vor dem Loslassen");
        Flight.Release(ref r, V(0, 2, 0), 7, T);
        Check(r.Deflections == 2 && r.Target == 7 && r.Speed > old && Math.Abs(r.Dir.Y - 1) < 1e-4f && r.Dir.X == 0, "nimmt die neue Blickrichtung nicht an");
    }

    static void SteeringPad() => Check(StepsUntilAim(true, out _) == 9, "Lenkzeit mit Controller ist nicht 9 Bilder");

    // ---- curves

    static void SlowInCurves()
    {
        var r = Flying(Eye(V(0, 0, 0)), V(-1, 0, 0), 5); var feet = V(25, 0, 0); float slowest = 1, back = 0; bool hit = false;
        for (int i = 0; i < 300 && !hit; i++) { hit = Flight.Step(ref r, feet, Open, T) == Flew.Hit; slowest = Math.Min(slowest, r.Dir.Length); back = Math.Min(back, r.Pos.X); }
        Check(slowest < 0.2f, "bremst beim Schuss nach hinten nicht: " + slowest); Check(back < -3, "fliegt nicht nach hinten: " + back); Check(hit, "kehrt nicht um");
    }

    /// The same flights as in rechnen.py, a second and independent calculation. There the body had a radius of 30 HU.
    static void FlightTimes()
    {
        var wide = new Tuning { BodyRadius = 30 * Tuning.HU };
        var want = new Dictionary<int, float[]> { [1] = new[] { 0.98f, 1.14f, 1.36f, 1.55f }, [5] = new[] { 0.55f, 1.05f, 1.21f, 0.97f } };
        foreach (var n in want.Keys)
            for (int k = 0; k < 4; k++)
            {
                double a = k * Math.PI / 4; var aim = V((float)Math.Cos(a), 0, (float)Math.Sin(a));
                Near(TimeToHit(Flying(Eye(V(0, 0, 0)), aim, n), V(1200 * Tuning.HU, 0, 0), Open, 8, wide), want[n][k], 0.08f, $"Flugzeit bei {n} Rueckschlaegen, {k * 45} Grad daneben");
            }
    }

    // ---- body

    static void BodyHit()
    {
        var f = V(0, 0, 0);
        Check(Flight.Crosses(V(-2, 1, 0), V(2, 1, 0), f, T), "mitten durch"); Check(!Flight.Crosses(V(-2, 1, 0.6f), V(2, 1, 0.6f), f, T), "seitlich vorbei");
        Check(!Flight.Crosses(V(-2, 1.8f, 0), V(2, 1.8f, 0), f, T), "ueber dem Kopf"); Check(Flight.Crosses(V(0, 4, 0), V(0, 1, 0), f, T), "von oben");
        Check(!Flight.Crosses(V(0, 4, 0), V(0, 2, 0), f, T), "endet ueber dem Kopf"); Check(!Flight.Crosses(V(-2, 1, 0), V(-1, 1, 0), f, T), "endet davor");
        Check(Flight.Crosses(V(0, 1, 0), V(0, 1, 0), f, T), "steht im Koerper"); Check(!Flight.Crosses(V(-1, 3, 0), V(1, 1.5f, 0), V(-0.5f, 0, 0), T), "schraeg ueber die Schulter");
    }

    static void FastRocketHitsBody()
    {
        for (int k = 0; k < 40; k++) Check(TimeToHit(Flying(Eye(V(0, 0, 0)), Ahead, 20), V(10 + k * 0.05f, 0, 0), Open, 1) > 0, "schnelle Rakete springt durch den Koerper");
    }

    // ---- hall

    static void HallShape()
    {
        Check(Hall.Inside(V(20.9f, 1, 0)) && Hall.Inside(V(0, 1, -20.9f)), "Halle zu schmal"); Check(!Hall.Inside(V(21.1f, 1, 0)), "Halle zu breit");
        Check(!Hall.Inside(V(17, 1, 17)), "Ecken nicht abgeschraegt"); Check(!Hall.Inside(V(0, -0.1f, 0)) && !Hall.Inside(V(0, 12.1f, 0)) && Hall.Inside(V(0, 11.9f, 0)), "Boden oder Decke");
    }

    static bool Fly(ref Vec3 p, ref Vec3 d, float way) { bool any = false; for (int i = 0; i < 8 && way > 0; i++) any |= Hall.Move(ref p, ref d, ref way); return any; }

    static void Bounces()
    {
        var p = V(20, 5, 0); var d = V(0.6f, 0, 0.8f); Check(Fly(ref p, ref d, 5), "keine Wand");
        Near(d.X, -0.6f, 1e-4f, "Richtung quer"); Near(d.Z, 0.8f, 1e-4f, "Richtung laengs"); Near(p.X, 19, 0.01f, "Ort quer"); Near(p.Z, 4, 0.01f, "Ort laengs");
        p = V(0, 1, 0); d = V(0.3f, -0.4f, 0); Check(Fly(ref p, ref d, 3), "kein Boden"); Near(d.Length, 0.5f, 1e-4f, "Laenge bleibt beim Abprallen"); Check(d.Y > 0, "prallt nicht vom Boden ab");
        p = V(0, 5, 0); d = Ahead; Check(!Fly(ref p, ref d, 2) && p.X == 2, "freier Flug");
    }

    static void NeverLeavesTheHall()
    {
        var rnd = new Random(1); int bounces = 0;
        for (int k = 0; k < 2000; k++)
        {
            var r = Flying(V(0, 1.5f, 0), V((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f), rnd.Next(1, 30));
            var feet = V(rnd.Next(-12, 13), 0, rnd.Next(-12, 13));
            for (int i = 0; i < 300; i++)
            {
                var f = Flight.Step(ref r, feet, Hall, T); if (f == Flew.Bounced) bounces++;
                if (!r.Pos.IsFinite || !Hall.Inside(r.Pos, 0.01f)) { Check(false, $"Rakete {k} draussen bei {r.Pos}"); return; }
                if (f == Flew.Hit) break;
            }
        }
        Check(bounces > 500, "kaum Abpraller geprueft: " + bounces);
    }

    static void BlindAfterBounce()
    {
        var r = Flying(V(0, 1, 0), V(0, -1, 0), 1); int n = 0;
        while (n++ < 60 && Flight.Step(ref r, V(10, 0, 0), Hall, T) != Flew.Bounced) { }
        var d = r.Dir; int blind = 0;
        while (blind < 60) { Flight.Step(ref r, V(10, 0, 0), Hall, T); if ((r.Dir - d).Length > 1e-6f) break; blind++; }
        Check(d.Y > 0 && blind == 5, "geradeaus nach dem Abprallen: " + blind + " Bilder");
    }

    static void FloorShot()
    {
        var r = Flying(Eye(V(-10, 0, 0)), V(0.6f, -0.8f, 0), 3); float low = 9; bool hit = false;
        for (int i = 0; i < 240 && !hit; i++) { hit = Flight.Step(ref r, V(10, 0, 0), Hall, T) == Flew.Hit; low = Math.Min(low, r.Pos.Y); }
        Check(hit && low < 0.6f && low >= 0, $"Schuss auf den Boden: tiefster Punkt {low}, Treffer {hit}");
    }

    // ---- choosing the next one

    static List<Candidate> Living(params (int id, float x, float z)[] all) => all.Select(a => new Candidate { Id = (short)a.id, Feet = V(a.x, 0, a.z) }).ToList();
    static readonly short[] None = new short[0];
    static short Pick(Vec3 aim, short by, List<Candidate> l, ICollection<short> taken = null, int seed = 1) => Targeting.Pick(Eye(V(0, 0, 0)), aim, by, l, taken ?? None, new Random(seed), T);

    static void FarthestInView()
    {
        var l = Living((1, 0, 0), (2, 5, 0), (3, 12, 1), (4, -12, 0), (5, 0, 12));
        for (int s = 0; s < 50; s++)
        {
            Check(Pick(Ahead, 1, l, null, s) == 3, "nach vorn nicht der Entfernteste"); Check(Pick(V(-1, 0, 0), 1, l, null, s) == 4, "nach hinten"); Check(Pick(V(0, 0, 1), 1, l, null, s) == 5, "zur Seite");
        }
    }

    static void NeverTheThrower()
    {
        Check(Pick(V(-1, 0, 0), 2, Living((2, -9, 0), (3, 9, 0))) == 3, "waehlt den Schlaeger selbst");
        var rnd = new Random(3);
        foreach (int count in new[] { 3, 5, 7 })
        {
            var l = Enumerable.Range(1, count).Select(i => new Candidate { Id = (short)i, Feet = V(rnd.Next(-10, 11), 0, rnd.Next(-10, 11)) }).ToList(); var got = new HashSet<short>();
            for (int k = 0; k < 360; k++) got.Add(Targeting.Pick(Eye(l[0].Feet), V((float)Math.Cos(k * Math.PI / 180), 0, (float)Math.Sin(k * Math.PI / 180)), 1, l, None, rnd, T));
            Check(!got.Contains(1) && !got.Contains(-1) && got.Count >= Math.Min(2, count - 1), count + " Spieler: " + string.Join(",", got));
        }
    }

    static void TakenTargets()
    {
        var l = Living((1, 0, 0), (2, 5, 0), (3, 12, 0));
        Check(Pick(Ahead, 1, l, new short[] { 3 }) == 2, "zwei Raketen auf dasselbe Ziel"); Check(Pick(Ahead, 1, l, new short[] { 2, 3 }) == 3, "findet niemanden, wenn alle schon gejagt werden");
    }

    static void UpwardsIsLuck()
    {
        var l = Living((1, 0, 0), (2, 5, 0), (3, -9, 0), (4, 0, 12)); var got = new HashSet<short>();
        for (int s = 0; s < 200; s++) got.Add(Pick(V(0, 1, 0), 1, l, null, s));
        Check(got.SetEquals(new short[] { 2, 3, 4 }), "senkrecht nach oben: " + string.Join(",", got));
    }

    static void NobodyLeft() => Check(Pick(Ahead, 1, Living((1, 0, 0))) == -1 && Pick(Ahead, 1, Living()) == -1, "Ziel ohne Gegner");

    // ---- stalling, new targets

    static void Stalling()
    {
        var r = Flying(V(0, 1.5f, 0), Ahead, 1); float v = r.Speed;
        for (int i = 0; i < 300; i++) Flight.Step(ref r, V(100000, 0, 0), new Arena { HalfWidth = 1e6f, Height = 1000 }, T);
        Near(r.Speed, v, 0.001f, "Tempo in den ersten 5 s");
        for (int i = 0; i < 60; i++) Flight.Step(ref r, V(100000, 0, 0), new Arena { HalfWidth = 1e6f, Height = 1000 }, T);
        Near(r.Speed - v, 1000 * Tuning.HU, 0.1f, "Zuwachs in der Sekunde danach");
        for (int i = 0; i < 600; i++) Flight.Step(ref r, V(100000, 0, 0), new Arena { HalfWidth = 1e6f, Height = 1000 }, T);
        Near(r.Speed, T.MaxSpeed, 0.001f, "Hoechsttempo");
        r.Steer = 1; r.Target = -1; Flight.Step(ref r, V(0, 0, 0), Open, T); Flight.Release(ref r, Ahead, 2, T); Near(r.Speed, T.SpeedAt(2), 0.001f, "Strafe endet mit dem Rueckschlag"); Check(r.Idle == 0, "Zeit laeuft weiter");
    }

    static void Retargeting()
    {
        var r = Flying(V(0, 1.5f, 0), Ahead, 4); var before = r; Flight.Retarget(ref r, 9);
        Check(r.Target == 9 && r.Speed == before.Speed && r.Deflections == 4 && r.Dir.X == before.Dir.X, "neues Ziel aendert mehr als das Ziel");
    }

    static void HeadStart()
    {
        var r = Flight.Spawn(V(0, 3, 0), 4, V(8, 0, 0), T); Near(r.Speed / Tuning.HU, 950, 0.5f, "Starttempo"); Check(r.Target == 4 && r.By == -1 && r.Dir.X > 0.9f && Math.Abs(r.Dir.Length - 1) < 1e-4f, "Start zeigt nicht aufs Ziel");
        Near(Flight.Spawn(V(0, 3, 0), 4, V(8, 0, 0), T, 5).Speed / Tuning.HU, 2200, 0.5f, "Starttempo mit Vorsprung");
    }

    // ---- against the video

    /// Two players who press as late as they dare and always return the rocket straight. Steps at which they deflected.
    static List<int> Duel(float distance, float perDeflection, int count)
    {
        var t = new Tuning { SpeedPerDeflection = perDeflection * Tuning.HU };
        var feet = new[] { V(-distance / 2, 0, 0), V(distance / 2, 0, 0) }; var aim = new[] { Ahead, V(-1, 0, 0) };
        var b = new Blaster[2]; var r = Flight.Spawn(Eye(V(0, 0, 0)), 0, feet[0], t); var at = new List<int>(); int thrower = -1;
        for (int i = 0; i < 6000 && at.Count < count; i++)
        {
            b[0].Step(); b[1].Step(); int p = r.Target;
            if (p >= 0 && (r.Pos - Eye(feet[p])).Length < 2 && Flight.Deflect(ref r, ref b[p], (short)p, feet[p], aim[p], false, t)) { at.Add(i); thrower = p; }
            var f = Flight.Step(ref r, r.Target >= 0 ? feet[r.Target] : new Vec3(), Hall, t);
            if (f == Flew.NeedsAim) Flight.Release(ref r, aim[thrower], (short)(1 - thrower), t);
            if (f == Flew.Hit) break;
        }
        return at;
    }

    static float Gap(List<int> at, int k) => (at[k + 1] - at[k]) * Tuning.Tick;

    /// V1 (13.5 to 34 s and 36 to 49.5 s), a server with 300 HU/s per deflection. The players move apart while the rocket gets faster.
    static void DuelRhythm()
    {
        var start = Duel(1200 * Tuning.HU, 300, 4); Near(Gap(start, 2), 0.72f, 0.14f, "Takt am Anfang bei 1200 HU Abstand (Video 0,70 bis 0,75 s)");
        var late = Duel(36, 300, 40); Check(late.Count == 40, "Duell bricht nach " + late.Count + " Schlaegen ab"); if (late.Count == 40) Near(Gap(late, 30), 0.46f, 0.05f, "Takt bei Hoechsttempo (Video 0,45 und 0,47 s)");
    }

    /// Why the hall is 42 wide: at top speed the pause of 0.75 s is only over in time if the way is long enough.
    static void DuelNeedsRoom()
    {
        int near = Duel(24, 250, 60).Count, far = Duel(Hall.HalfWidth * 2 - 6, 250, 60).Count;
        Console.WriteLine($"    Schlaege im geraden Duell: {near} bei 24 Einheiten Abstand, {far} (Ende der Messung bei 60) von Wand zu Wand");
        Check(near < 15 && far == 60, "Halle passt nicht zur Abklingzeit");
    }

    /// Running in a circle keeps a slow rocket away for a while, the penalty ends it.
    static void Orbiting()
    {
        float best = 0, bestLap = 0; bool endless = false;
        for (float radius = 0.4f; radius <= 4; radius += 0.2f)
            for (int start = 0; start < 12; start++)
            {
                var r = Flying(V(6, T.EyeHeight, 0), V((float)Math.Cos(start * Math.PI / 6), 0, (float)Math.Sin(start * Math.PI / 6)), 1); float turned = 0, old = 0; int i = 0;
                for (; i < 1200; i++)
                {
                    double a = i * Tuning.Tick * 6.4 / radius; var feet = V(radius * (float)Math.Cos(a), 0, radius * (float)Math.Sin(a));
                    if (Flight.Step(ref r, feet, Hall, T) == Flew.Hit) break;
                    float now = (float)Math.Atan2(r.Pos.Z, r.Pos.X), d = now - old; if (d > Math.PI) d -= 2 * (float)Math.PI; if (d < -Math.PI) d += 2 * (float)Math.PI; turned += d; old = now;
                }
                if (i == 1200) endless = true;
                if (i > best) { best = i; bestLap = i * Tuning.Tick / Math.Max(0.01f, Math.Abs(turned) / (2 * (float)Math.PI)); }
            }
        Console.WriteLine($"    Laengstes Umkreisen {best * Tuning.Tick:0.0} s, im Mittel {bestLap:0.00} s je Runde (Video 1,07 s)");
        Check(best * Tuning.Tick > 2, "Umkreisen gelingt nicht"); Check(!endless, "Umkreisen nimmt kein Ende (20 s)");
    }
}
