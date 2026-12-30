using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Vollschwung.Core;

/// Pictures of the look without the game: same geometry, figures only as sticks.
static class Vorschau
{
    const int W = 1600, H = 900;
    static readonly byte[] Tex = Canvas.Texture();
    static float[] _img; static float _camY, _dist, _camX; const float Tan = 0.57735f / 1.0f;     // 60 degrees

    static void Main(string[] a)
    {
        string dir = a[0]; Directory.CreateDirectory(dir);
        Scene(Path.Combine(dir, "1-tempo9.png"), 4, 9, false, 0.4f, false, false);
        Scene(Path.Combine(dir, "2-tempo60-stopp.png"), 4, 60, true, 0.6f, false, false);
        Scene(Path.Combine(dir, "3-tempo120-flug.png"), 4, 120, false, 0, false, false);
        Scene(Path.Combine(dir, "4-tempo300-stopp-rot.png"), 8, 300, true, 0.85f, true, false);
        Scene(Path.Combine(dir, "5-finale.png"), 4, 300, true, 0.5f, true, true);
        Scene(Path.Combine(dir, "8-hilfe-dunkle-farben.png"), 4, 9, false, 0, false, false, true);
        Scene(Path.Combine(dir, "9-blitz.png"), 4, 120, true, 0.1f, false, false, false, Flash.Most);
        PosesPicture(Path.Combine(dir, "6-haltungen.png"));
        Sound(Path.Combine(dir, "7-toene-und-musik.wav"));
    }

    /// All sounds one after the other, then the music once.
    static void Sound(string file)
    {
        var all = new System.Collections.Generic.List<float>();
        for (int i = 0; i < (int)Tone.Count; i++) { all.AddRange(Tones.Compute((Tone)i).Select(x => x * 0.8f)); all.AddRange(new float[Tones.Rate / 3]); }
        all.AddRange(Tones.Music().Select(x => x * 0.5f));
        using var w = new BinaryWriter(File.Create(file));
        w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + all.Count * 2); w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Tones.Rate); w.Write(Tones.Rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data".ToCharArray()); w.Write(all.Count * 2);
        foreach (float x in all) w.Write((short)(Math.Clamp(x, -1, 1) * 32000));
        Console.WriteLine(file);
    }

    static readonly Col[] Dark = { Col.Hex(0x5A2D0C), Col.Hex(0x103A9E), Col.Hex(0x0B5A1E), Col.Hex(0xE00000) };
    static Col[] Cols = { Col.Hex(0xE8413B), Col.Hex(0x3B8BE8), Col.Hex(0x4ACB55), Col.Hex(0xF5C531), Col.Hex(0xA05BE0), Col.Hex(0xF58A31), Col.Hex(0x4FD9D9), Col.Hex(0xF07AC0) };

    static void Camera(float w, float h)
    {
        _camX = 0; Scenery.View(w, h, (float)W / H, out float view, out _camY); _dist = view / 2 / (Tan * W / H);
    }

    static void Scene(string file, int players, float speed, bool stop, float fill, bool red, bool finale, bool help = false, float light = 0)
    {
        _img = new float[W * H * 3]; if (help) Cols = Cols.Select((x, i) => Dark[i % 4].Readable()).ToArray();
        var arena = Arena.For(players); float w = arena.Width * Rules.U, h = arena.Height * Rules.U; Camera(w, h);
        var c = new Canvas(); Scenery.Backdrop(c, w, h, red ? Scenery.Palette.Red : Scenery.Palette.Night); Scenery.Hall(c, w, h, red ? Scenery.Palette.Red : Scenery.Palette.Night); Draw(c);
        c.Clear();
        var at = new Vec(-1.2f, 1.4f); var look = new BallLook(); float now = 3;
        if (finale) { _camX = 0; _camY = 1.5f; _dist = 4.2f; Finale.Behind(c, at, now); Draw(c); c.Clear(); }
        for (int i = 0; i < players; i++)
        {
            var f = Sim.Spawn(arena.Spawn(i, players), i % 2 == 0 ? 1 : -1);
            if (i == 1) { f.Pos = new Vec(-160, 10); f.State = St.Swing; f.Move = Move.Straight; f.Frame = 2; f.Frozen = stop; }
            if (i == 2) { f.Pos = new Vec(30, 0); f.State = finale ? St.Struck : St.Charge; f.Charge = 30; f.Facing = -1; }
            Figure(c, f, Cols[i]);
        }
        Draw(c); c.Clear();
        var b = new Ball { Mode = Mode.Fly, Speed = speed, By = 1, Dir = new Vec(0.866f, stop ? 0 : 0.5f), Stop = (short)(stop ? 100 * (1 - fill) : 0), StopTotal = 100 };
        if (!stop) for (int i = 10; i >= 0; i--) look.Pass(at - b.Dir * (speed * Rules.U * i), speed, Cols[1], now - i / 60f);
        var sparks = new Sparks(); if (stop) { sparks.Hit(at, b.Dir, speed, Cols[1], speed > 100, false); sparks.Wall(new Vec(w / 2 - 0.2f, 3), new Vec(-1, 0), speed); }
        look.Draw(c, at, b, Cols[1], !stop, now, 0); sparks.Draw(c, 0.07f);
        if (light > 0) c.Box(-w / 2, 0, w / 2, h, -0.7f, Col.White.Fade(light));
        if (help) Scenery.Panel(c, w);
        if (!finale) for (int i = 0; i < players; i++) Scenery.Head(c, new Vec((i - (players - 1) / 2f) * 0.95f, h - 0.6f), Cols[i], i != 3 || help, i == 0);
        if (!finale && !help) Scenery.Board(c, Scenery.BoardHeight(w), (long)speed, stop ? fill : 0, Cols[1], now, 0, 1);
        Draw(c); Save(file);
    }

    static void PosesPicture(string file)
    {
        _img = new float[W * H * 3]; for (int i = 0; i < _img.Length; i++) _img[i] = 0.25f; _camX = 0; _camY = 4.6f; _dist = 10.5f / Tan / 2 + 0.5f;
        var c = new Canvas();
        for (int m = 1; m <= 6; m++) for (int k = 0; k < 6; k++)
        {
            var f = new Fighter { Facing = 1, State = St.Swing, Move = (Move)m, Frame = (short)new[] { 1, 3, 3, 8, 14, 5 }[k], Frozen = k == 2, Pos = new Vec((-7.5f + k * 1.9f + (m > 3 ? 0 : 0)) / Rules.U, (m - 1) * 1.62f / Rules.U) };
            if (k == 5) f.State = St.Recover;
            Figure(c, f, Cols[m], 0.75f);
        }
        for (int k = 0; k < 3; k++) Figure(c, new Fighter { Facing = 1, State = k == 0 ? St.Charge : k == 1 ? St.Struck : St.Free, Charge = 20, Pos = new Vec((5 + k * 1.7f) / Rules.U, 60) }, Cols[0], 0.9f);
        Draw(c); Save(file);
    }

    static void Figure(Canvas c, Fighter f, Col col, float size = 1)
    {
        float weight = Poses.Get(f, new Tuning(), 0, out Pose p);
        if (weight < 0.3f) { p.LegR = -10; p.LegL = 14; }
        Vec D(float deg) { double r = deg * Math.PI / 180; return new Vec((float)Math.Sin(r) * f.Facing, -(float)Math.Cos(r)) * size; }
        Vec feet = f.Pos * Rules.U, hips = feet + new Vec(0, 0.78f * size), neck = hips + D(180 - p.Lean) * 0.5f, head = neck + D(180 - p.Lean * 0.4f) * 0.28f;
        void Limb(Vec from, float a, float b, float l1, float l2, Col q, out Vec end) { Vec m = from + D(a) * l1; end = m + D(b) * l2; c.Line(from, m, 0, 0.17f * size, q, q); c.Line(m, end, 0, 0.14f * size, q, q); c.Quad(Cell.Dot, m, 0, 0.17f * size, q); }
        var dark = Col.Mix(col, Col.Black, 0.35f);
        Limb(neck, p.ArmL, p.ForeL, 0.3f, 0.28f, dark, out _); Limb(hips, p.LegL, p.ShinL, 0.4f, 0.4f, dark, out _); Limb(hips, p.LegR, p.ShinR, 0.4f, 0.4f, col, out _);
        c.Line(hips, neck, 0, 0.42f * size, col, col); c.Quad(Cell.Dot, head, 0, 0.52f * size, col);
        Limb(neck, p.ArmR, p.ForeR, 0.3f, 0.28f, Col.Mix(col, Col.White, 0.25f), out Vec hand); c.Line(hand - D(p.Bat) * 0.1f, hand + D(p.Bat) * 0.95f, 0, 0.13f * size, Col.Hex(0x8A5A30), Col.Hex(0xE8C080));
    }

    static void Draw(Canvas c)
    {
        var pts = c.Points.Select(p => { float z = _dist + p.Z, k = H / 2f / (Tan * z); return (X: W / 2f + (p.X - _camX) * k, Y: H / 2f - (p.Y - _camY) * k, p.U, p.V, p.C, K: 1 / z); }).ToArray();
        for (int t = 0; t < c.Triangles.Count; t += 3)
        {
            var a = pts[c.Triangles[t]]; var b = pts[c.Triangles[t + 1]]; var d = pts[c.Triangles[t + 2]];
            float area = (b.X - a.X) * (d.Y - a.Y) - (d.X - a.X) * (b.Y - a.Y); if (Math.Abs(area) < 1e-6f) continue;
            int x0 = Math.Max(0, (int)Math.Min(a.X, Math.Min(b.X, d.X))), x1 = Math.Min(W - 1, (int)Math.Max(a.X, Math.Max(b.X, d.X)) + 1), y0 = Math.Max(0, (int)Math.Min(a.Y, Math.Min(b.Y, d.Y))), y1 = Math.Min(H - 1, (int)Math.Max(a.Y, Math.Max(b.Y, d.Y)) + 1);
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
            {
                float px = x + 0.5f, py = y + 0.5f, wb = ((px - a.X) * (d.Y - a.Y) - (d.X - a.X) * (py - a.Y)) / area, wd = ((b.X - a.X) * (py - a.Y) - (px - a.X) * (b.Y - a.Y)) / area, wa = 1 - wb - wd;
                if (wa < 0 || wb < 0 || wd < 0 || (wa == 0 || wb == 0 || wd == 0) && t % 6 == 3 && wd == 0) continue;
                float u = a.U * wa + b.U * wb + d.U * wd, v = a.V * wa + b.V * wb + d.V * wd;
                int tx = Math.Min(Canvas.Px * Canvas.Cols - 1, (int)(u * Canvas.Px * Canvas.Cols)), ty = Math.Min(Canvas.Px * Canvas.Rows - 1, (int)(v * Canvas.Px * Canvas.Rows));
                float al = Tex[ty * Canvas.Px * Canvas.Cols + tx] / 255f * (a.C.A * wa + b.C.A * wb + d.C.A * wd); if (al <= 0) continue;
                int i = (y * W + x) * 3;
                _img[i] += (a.C.R * wa + b.C.R * wb + d.C.R * wd - _img[i]) * al; _img[i + 1] += (a.C.G * wa + b.C.G * wb + d.C.G * wd - _img[i + 1]) * al; _img[i + 2] += (a.C.B * wa + b.C.B * wb + d.C.B * wd - _img[i + 2]) * al;
            }
        }
    }

    static void Save(string file)
    {
        var raw = new byte[(W * 3 + 1) * H];
        for (int y = 0; y < H; y++) for (int x = 0; x < W * 3; x++) raw[y * (W * 3 + 1) + 1 + x] = (byte)Math.Clamp(_img[y * W * 3 + x] * 255, 0, 255);
        var data = new MemoryStream(); using (var z = new ZLibStream(data, CompressionLevel.Fastest, true)) z.Write(raw);
        using var f = File.Create(file); f.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        void Chunk(string type, byte[] d)
        {
            var body = System.Text.Encoding.ASCII.GetBytes(type).Concat(d).ToArray(); uint crc = 0xffffffff;
            foreach (byte q in body) { crc ^= q; for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xedb88320 : crc >> 1; }
            byte[] Big(uint v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };
            f.Write(Big((uint)d.Length)); f.Write(body); f.Write(Big(~crc));
        }
        Chunk("IHDR", new byte[] { 0, 0, W >> 8, W & 255, 0, 0, H >> 8, H & 255, 8, 2, 0, 0, 0 }); Chunk("IDAT", data.ToArray()); Chunk("IEND", new byte[0]);
        Console.WriteLine(file);
    }
}
