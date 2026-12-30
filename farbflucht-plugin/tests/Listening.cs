using System;
using System.IO;
using System.Linq;
using Farbflucht.Core;

/// ton <folder>: every sound, the music, and one race between bots as it would sound.
static class Listening
{
    const float Loud = .6f, Music = .35f;       // as in the settings of the plugin
    public static int Run(string folder)
    {
        Directory.CreateDirectory(folder); var p = new Params(); var w = System.Diagnostics.Stopwatch.StartNew(); var tones = Enumerable.Range(0, (int)Tone.Count).Select(i => Tones.Compute((Tone)i)).ToArray(); long a = w.ElapsedMilliseconds; var music = Tones.Music(p[P.Beat]);
        Console.WriteLine($"Geraeusche in {a} ms, Musik in {w.ElapsedMilliseconds - a} ms, {music.Length / (double)Tones.Rate:0.00} s lang"); for (int i = 0; i < tones.Length; i++) Write(Path.Combine(folder, (Tone)i + ".wav"), tones[i]); Write(Path.Combine(folder, "Musik.wav"), music);
        var race = new Race(new Sim(Track.Stadtrand(), p), 8, Enumerable.Repeat(true, 8).ToArray(), 7); var cues = new Cues(8); var mix = new float[30 * Tones.Rate]; int step = 0, told = 0;
        for (; step < 60 * 29 && race.Round == 1; step++)
        {
            race.Step(new Keys[8]); cues.Update(race, i => i == 0); double at = step / 60.0; int from = (int)(at * Tones.Rate);
            foreach (var (tone, loud) in cues.Heard) { told++; var d = tones[(int)tone]; for (int i = 0; i < d.Length && from + i < mix.Length; i++) mix[from + i] += d[i] * loud * Loud; }
            if (race.Phase == Phase.Countdown) continue;
            int m = (int)(Tones.MusicAt(race.Time, p) * music.Length); float level = race.Phase == Phase.Running ? Music : Music * .45f; for (int i = 0; i < Tones.Rate / 60 && from + i < mix.Length; i++) mix[from + i] += music[(m + i) % music.Length] * level;
        }
        Write(Path.Combine(folder, "Rennen.wav"), mix.Take(step * Tones.Rate / 60).ToArray()); Console.WriteLine($"Rennen: {step / 60.0:0} s, {told} Geraeusche, Spitze {mix.Max(Math.Abs):0.00}, {mix.Count(v => Math.Abs(v) > 1) * 100.0 / mix.Length:0.000} % uebersteuert"); return 0;
    }

    static void Write(string file, float[] x)
    {
        using var w = new BinaryWriter(File.Create(file)); int bytes = x.Length * 2;
        w.Write("RIFF".ToCharArray()); w.Write(36 + bytes); w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Tones.Rate); w.Write(Tones.Rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data".ToCharArray()); w.Write(bytes);
        foreach (float v in x) w.Write((short)(Math.Clamp(v, -1, 1) * 32767));
    }
}
