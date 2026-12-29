using System;
using System.Collections.Generic;
using System.IO;
using BlobVolley.Core;
using BlobVolley.Look;

/// ton <folder>: writes each sound and 30 seconds of a match between bots as it would sound, without the game.
static class Listening
{
    public static int Run(string folder)
    {
        Directory.CreateDirectory(folder);
        var tones = new float[(int)Tone.Count][];
        for (int i = 0; i < tones.Length; i++) Write(Path.Combine(folder, $"unser_{(Tone)i}.wav"), tones[i] = Tones.Compute((Tone)i));

        var m = new Match(new Params(), 1, 1); var bots = new Bots(m, BotSkill.Normal, 4, i => true); var c = new Cues(m); var keys = new BlobInput[2];
        var mix = new float[30 * Tones.Rate]; int hits = 0, whistles = 0; var log = new List<string>();
        void Add(Tone t, float volume, float at) { int from = (int)(at * Tones.Rate); for (int i = 0; i < tones[(int)t].Length && from + i < mix.Length; i++) mix[from + i] += tones[(int)t][i] * volume; }
        for (int i = 0; i < mix.Length; i++) mix[i] = 0.12f * Math.Min(1, i / (2f * Tones.Rate)) * tones[(int)Tone.Sea][i % tones[(int)Tone.Sea].Length];
        for (int f = 0; f < 30 * 60; f++)
        {
            float at = f / 60f; if (f == 30) m.Start(0); m.Update(1 / 60f, keys, bots); m.Events.Clear(); c.Update(1 / 60f);
            if (c.Hit > 0) { hits++; Add(Tone.Hit, 0.8f * c.Hit, at); }
            if (c.Whistle) { whistles++; Add(Tone.Whistle, 0.45f * 0.8f, at); log.Add($"{at:0.0}"); }
        }
        Write(Path.Combine(folder, "unser_Spiel.wav"), mix); Console.WriteLine($"{hits} Schlaege, {whistles} Pfiffe bei {string.Join(", ", log)} s"); return 0;
    }

    static void Write(string file, float[] x)
    {
        using var w = new BinaryWriter(File.Create(file)); int bytes = x.Length * 2;
        w.Write("RIFF".ToCharArray()); w.Write(36 + bytes); w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Tones.Rate); w.Write(Tones.Rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data".ToCharArray()); w.Write(bytes);
        foreach (float v in x) w.Write((short)(Math.Clamp(v, -1, 1) * 32767));
    }
}
