using System;
using System.Linq;
using BlobVolley.Core;
using BlobVolley.Look;

static partial class Tests
{
    /// Strength of one frequency in a part of a sound.
    static float Strength(float[] x, float hz, float from, float to)
    {
        double re = 0, im = 0; int a = (int)(from * Tones.Rate), b = Math.Min(x.Length, (int)(to * Tones.Rate));
        for (int i = a; i < b; i++) { double w = 2 * Math.PI * hz * i / Tones.Rate; re += x[i] * Math.Cos(w); im += x[i] * Math.Sin(w); }
        return (float)(Math.Sqrt(re * re + im * im) / (b - a));
    }
    static float Loudest(float[] x, int lo, int hi, float from, float to, int step = 5) { float best = 0, at = 0; for (int f = lo; f <= hi; f += step) { float s = Strength(x, f, from, to); if (s > best) { best = s; at = f; } } return at; }
    static float Loud(float[] x, float from, float to) { var p = x.Skip((int)(from * Tones.Rate)).Take((int)((to - from) * Tones.Rate)).ToArray(); return p.Length == 0 ? 0 : MathF.Sqrt(p.Average(v => v * v)); }
    static float Length(float[] x) => Array.FindLastIndex(x, v => Math.Abs(v) > 0.01f) / (float)Tones.Rate;

    static void ToneHit()
    {
        var x = Tones.Compute(Tone.Hit); float peak = x.Max(Math.Abs);
        Check(peak > 0.7f && peak <= 1, $"Spitze {peak:0.00}"); Near(Length(x), 0.05f, 0.012f, "Laenge des Schlags");
        Check(Loud(x, 0, 0.005f) > 0.2f, "setzt nicht sofort ein"); Near(Loudest(x, 40, 400, 0.01f, 0.05f), 100, 25, "Grundton des Bums"); Near(Loudest(x, 1200, 5000, 0, 0.006f, 20), 2300, 300, "Klick");
        // A single tone would ring like a glass. The click must be spread over many frequencies.
        float most = 0, sum = 0; int n = 0; for (int f = 1000; f <= 5000; f += 50) { float s = Strength(x, f, 0.006f, 0.04f); most = Math.Max(most, s); sum += s; n++; }
        Check(most < 6 * sum / n, $"klingelt: {most / (sum / n):0.0}-fach ueber dem Mittel"); Check(Math.Abs(x[^1]) < 0.002f, "knackt am Ende");
    }

    static void ToneWhistle()
    {
        var x = Tones.Compute(Tone.Whistle); Near(Length(x), 0.43f, 0.03f, "Laenge des Pfiffs"); Check(x.Max(Math.Abs) <= 1 && Loud(x, 0.05f, 0.4f) > 0.3f, "zu leise oder uebersteuert");
        float low = Loudest(x, 2300, 2590, 0.05f, 0.4f), high = Loudest(x, 2600, 2900, 0.05f, 0.4f);
        Near(low, 2527, 60, "tiefer Ton"); Near(high, 2667, 60, "hoher Ton"); Near(high - low, 140, 15, "Triller je Sekunde");
        Check(Strength(x, low, 0.05f, 0.4f) > 5 * Strength(x, 1000, 0.05f, 0.4f), "klingt nicht nach Pfeife"); Check(Math.Abs(x[0]) < 0.05f && Math.Abs(x[^1]) < 0.002f, "knackt am Rand");
    }

    static void ToneSea()
    {
        var x = Tones.Compute(Tone.Sea); float seconds = x.Length / (float)Tones.Rate, typical = 0; Check(seconds >= 10 && seconds <= 30, $"Meer dauert {seconds:0} s"); Check(x.Max(Math.Abs) <= 1, "uebersteuert");
        for (int i = 1; i < x.Length; i++) typical = Math.Max(typical, Math.Abs(x[i] - x[i - 1])); Check(typical > 0 && Math.Abs(x[0] - x[^1]) <= typical, "Naht der Schleife knackt");
        Near(Loud(x, 0, 0.3f) / Loud(x, seconds - 0.3f, seconds), 1, 0.35f, "Lautstaerke an der Naht");
        var parts = Enumerable.Range(0, (int)seconds).Select(i => Loud(x, i, i + 1)).ToArray(); Check(parts.Max() > 1.4f * parts.Min() && parts.Min() > 0.02f, $"Wellen kommen und gehen nicht: {parts.Min():0.000} bis {parts.Max():0.000}");
    }

    /// Runs the match frame by frame like the plugin and counts what would be heard.
    static (int hits, int whistles, float loudest) Listen(Match m, Cues c, Func<bool> done, int max = 600, int fps = 60)
    {
        int hits = 0, whistles = 0; float loud = 0; var none = None(m);
        for (int i = 0; i < max && !done(); i++) { m.Update(1f / fps, none); m.Events.Clear(); c.Update(1f / fps); if (c.Hit > 0) { hits++; loud = Math.Max(loud, c.Hit); } if (c.Whistle) whistles++; }
        return (hits, whistles, loud);
    }

    static void CuesFollow()
    {
        var m = new Match(new Params(), 1, 1); var c = new Cues(m); c.Update(0.02f); Check(!c.Whistle && c.Hit == 0, "Ton vor dem Spiel");
        m.Start(0); c.Update(0.02f); Check(c.Whistle, "kein Pfiff zum Start"); c.Update(0.02f); Check(!c.Whistle, "Pfiff doppelt");
        m.Blobs[0].Pos = new Vec(-7.5f, 0); Drop(m, -7.5f, 3f); var a = Listen(m, c, () => m.Touches[0] == 1 && m.Ball.Pos.Y > 4); Check(a.hits == 1 && a.whistles == 0, $"Beruehrung: {a.hits} Schlaege, {a.whistles} Pfiffe");
        Check(a.loudest >= 0.4f && a.loudest <= 1, $"Lautstaerke {a.loudest}");
        m.Blobs[0].Pos = new Vec(-12, 0); Drop(m, -4f, 2f); var b = Listen(m, c, () => m.Phase == Phase.Serve); Check(b.hits == 0 && b.whistles == 1, $"Punkt: {b.hits} Schlaege, {b.whistles} Pfiffe, der neue Ball ist still");
    }

    static void CuesLoudness()
    {
        float At(float speed) { var m = Started(); var c = new Cues(m); c.Update(0.02f); m.Blobs[0].Pos = new Vec(-7.5f, 0); m.Phase = Phase.Rally; m.Ball = new BallState { Pos = new Vec(-7.5f, 3.4f), Vel = new Vec(0, -speed) }; return Listen(m, c, () => m.Touches[0] == 1).loudest; }
        float slow = At(1), fast = At(20); Check(slow >= 0.4f && fast > slow + 0.2f && fast <= 1, $"schneller Ball nicht lauter: {slow:0.00} und {fast:0.00}");
    }

    static void CuesFourthTouch()
    {
        var m = Started(change: p => p[P.Touches] = 1); var c = new Cues(m); c.Update(0.02f); m.Blobs[0].Pos = new Vec(-7.5f, 0); m.Phase = Phase.Rally; m.Touches[0] = 1; m.Ball = new BallState { Pos = new Vec(-7.5f, 3f) };
        c.Update(0.02f); var r = Listen(m, c, () => m.Phase == Phase.Pause); Check(r.hits == 1 && r.whistles == 1, $"eine Beruehrung zu viel: {r.hits} Schlaege, {r.whistles} Pfiffe");
    }

    static void CuesGuest()
    {
        // The guest hears what the host reports: start, touch of somebody else, point.
        var host = new Match(new Params(), 1, 1); var guest = new Match(new Params(), 1, 1) { Guest = true }; guest.Remote[0] = true; var c = new Cues(guest); c.Update(0.02f);
        void Share() { guest.Load(host.Save(), 0); c.Update(0.2f); }
        host.Start(0); Share(); Check(c.Whistle, "Gast hoert den Start nicht");
        host.Blobs[0].Pos = new Vec(-7.5f, 0); Drop(host, -7.5f, 2.6f); StepUntil(host, () => host.Touches[0] == 1); Share(); Check(c.Hit > 0 && !c.Whistle, "Gast hoert fremde Beruehrung nicht");
        Share(); Check(c.Hit == 0, "Gast hoert sie doppelt"); host.Blobs[0].Pos = new Vec(-12, 0); Drop(host, -4, 1); StepUntil(host, () => host.Phase == Phase.Pause); Share(); Check(c.Whistle && c.Hit == 0, "Gast hoert den Punkt nicht");
    }

    static void CuesFourthTouchOnline()
    {
        // The guest has already heard the touch when the host reports that it was one too many.
        var host = Started(change: p => p[P.Touches] = 1); var guest = new Match(host.P, 1, 1) { Guest = true }; guest.Remote[0] = true; host.Touches[0] = 1; host.Phase = Phase.Rally; Drop(host, -7.5f, 3f); guest.Load(host.Save(), 0);
        host.Blobs[0].Pos = guest.Blobs[0].Pos = new Vec(-7.5f, 0); var c = new Cues(guest); c.Update(Dt); int hits = 0, whistles = 0; void Tick() { guest.Update(Dt, None(guest)); c.Update(Dt); if (c.Hit > 0) hits++; if (c.Whistle) whistles++; }
        for (int i = 0; i < 60 && host.Phase == Phase.Rally; i++) { host.Step(None(host)); Tick(); } Check(host.Phase == Phase.Pause, "Aufbau"); for (int i = 0; i < 12; i++) Tick(); guest.Load(host.Save(), 12 * Dt); for (int i = 0; i < 40; i++) Tick();
        Check(hits == 1 && whistles == 1, $"{hits} Schlaege und {whistles} Pfiffe statt je einem");
    }

    static void CuesOnlyOnce()
    {
        // Two blobs touch at nearly the same time, the host decides for the other one: still one touch to hear.
        var host = new Match(new Params(), 1, 2); var guest = new Match(new Params(), 1, 2) { Guest = true }; guest.Remote[0] = guest.Remote[1] = true; host.Remote[2] = true; var c = new Cues(guest);
        host.Start(1); guest.Load(host.Save(), 0); c.Update(0.02f); foreach (var m in new[] { host, guest }) Drop(m, 5, 2.6f);
        host.Blobs[1].Pos = new Vec(5, 0); host.Blobs[2].Pos = new Vec(11, 0); guest.Blobs[1].Pos = new Vec(11, 0); guest.Blobs[2].Pos = new Vec(5, 0);
        StepUntil(guest, () => guest.LastBlob == 2); c.Update(0.02f); Check(c.Hit > 0, "eigene Beruehrung stumm");
        StepUntil(host, () => host.LastBlob == 1); host.Step(None(host)); guest.Load(host.Save(), 0); host.Turn++; guest.Load(host.Save(), 0); c.Update(0.02f); Check(guest.LastBlob == 1, "Aufbau"); Check(c.Hit == 0, "berichtigte Beruehrung doppelt zu hoeren");
    }

    static void CuesEnd()
    {
        int Whistles(bool point, float left = 0)
        {
            var m = Started(change: p => p[P.TimeLimit] = 30); var c = new Cues(m); c.Update(0.02f); m.Score[0] = 1; c.Update(0.02f); for (int i = 0; i < 100; i++) c.Update(0.02f);
            m.Blobs[0].Pos = new Vec(-12, 0); int n = 0; m.Phase = Phase.Rally; m.Ball = new BallState { Pos = new Vec(4, 8) };
            if (point) { for (int i = 0; m.TimeLeft > left && i < 5000; i++) { m.Ball = new BallState { Pos = new Vec(4, 8) }; m.Update(1 / 60f, None(m)); c.Update(1 / 60f); if (c.Whistle) n++; } m.Blobs[1].Pos = new Vec(12, 0); m.Ball = new BallState { Pos = new Vec(4, 1) }; }
            else m.Phase = Phase.Over;
            n += Listen(m, c, () => false, 480, 240).whistles; Check(m.Phase == Phase.Over, "Runde nicht zu Ende"); return n;
        }
        int late = Whistles(false), withPoint = Whistles(true), inPause = Whistles(true, 0.4f); Check(late == 1, $"Ende nach Zeit: {late} Pfiffe"); Check(withPoint == 1, $"Ende mit dem letzten Punkt: {withPoint} Pfiffe"); Check(inPause == 1, $"Zeit laeuft kurz nach einem Punkt ab: {inPause} Pfiffe");
    }
}
