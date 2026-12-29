using System;
using System.Collections.Generic;
using System.Linq;
using Scheibenkick.Core;

static partial class Tests
{
    static void Messages()
    {
        var p = new Params(); p[P.KickForce] = 6.5f;
        var d = Wire.Setup(p, FieldKind.Big);
        Check("Einstellungen kommen an", Wire.TrySetup(d, out var q, out var kind) && q.SameAs(p) && kind == FieldKind.Big && Wire.ReadHeader(d, out var t, out var v) && t == Msg.Setup && v == Wire.Version);
        if (d.Length > 6) { d[2] = 9; Check("unbekanntes Feld wird verworfen", !Wire.TrySetup(d, out _, out _)); }
        d = Wire.Setup(p, FieldKind.Small); if (d.Length > 6) for (int i = 3; i < 7; i++) d[i] = 255;
        Check("unsinnige Werte werden ersetzt", Wire.TrySetup(d, out q, out _) && q[P.Accel] == 0.1f);

        var moves = new List<Moves> { new Moves { Id = 3, Round = 200, Last = 65535, Steps = new[] { new Move { Pos = new Vec(-405.1f, 12.3f), Vel = new Vec(2.41f, -0.7f), Dir = 240, Armed = true }, new Move { Pos = new Vec(1, 2), Fired = true } } }, new Moves { Id = -1, Steps = new Move[1] } };
        d = Wire.Move(moves); var got = new List<Moves>();
        Check("Schritte kommen an", Wire.TryMoves(d, got) && got.Count == 2 && got[0].Id == 3 && got[0].Round == 200 && got[0].Last == 65535 && got[0].Steps.Length == 2 && got[0].Steps[0].Dir == 240
            && got[0].Steps[0].Armed && !got[0].Steps[0].Fired && got[0].Steps[1].Fired && (got[0].Steps[0].Pos - new Vec(-405.1f, 12.3f)).Length < 0.03f && (got[0].Steps[0].Vel - new Vec(2.41f, -0.7f)).Length < 0.002f && got[1].Id == -1);

        var s = new Snapshot { Seq = 7, Phase = Phase.GoalPause, Round = 4, ScoreA = 2, ScoreB = 1, Overtime = true, Team = 1, Barrier = -1, Left = 12.5f, Ball = new Ball { Pos = new Vec(1.5f, 2), Vel = new Vec(-3, 4) },
            Discs = Enumerable.Range(0, 9).Select(i => new DiscState { Id = (short)(i - 1), Team = (byte)(i % 2), Kicks = (byte)i, Dir = (byte)(i * 20), Armed = i == 2, Pos = new Vec(i * 10, -i), Vel = new Vec(1, -1), Seen = (ushort)(i * 1000) }).ToArray() };
        d = Wire.Snap(s);
        Check("Spielstand kommt an", Wire.TrySnap(d, out var g) && g.Seq == 7 && g.Phase == Phase.GoalPause && g.Round == 4 && g.ScoreA == 2 && g.ScoreB == 1 && g.Overtime && g.Team == 1 && g.Barrier == -1 && g.Left == 12.5f && g.Ball.Pos.X == 1.5f && g.Ball.Vel.Y == 4
            && g.Discs.Length == 9 && g.Discs[0].Id == -1 && g.Discs[2].Armed && g.Discs[8].Seen == 8000 && g.Discs[8].Dir == 160 && g.Discs[8].Pos.X == 80 && g.Discs[3].Team == 1);
        Check("Spielstand mit 9 Scheiben ist klein", d.Length > 100 && d.Length < 200, d.Length + " Byte");

        // Anything may come in: nothing may crash, and what is accepted must be usable.
        var rnd = new Random(3); int crashed = 0, bad = 0, taken = 0; var good = new[] { Wire.Snap(s), Wire.Move(moves), Wire.Setup(p, FieldKind.Classic), Wire.Hello() };
        for (int i = 0; i < 60000; i++)
        {
            var x = (byte[])good[i % 4].Clone();
            for (int k = rnd.Next(4); k > 0 && x.Length > 0; k--) x[rnd.Next(x.Length)] = (byte)rnd.Next(256);
            if (rnd.Next(4) == 0) Array.Resize(ref x, rnd.Next(x.Length + 5));
            try
            {
                Wire.ReadHeader(x, out _, out _); Wire.TrySetup(x, out _, out _);
                if (Wire.TryMoves(x, got)) { taken++; if (got.Any(m => m.Steps.Length == 0 || m.Steps.Any(q1 => !q1.Pos.IsFinite || !q1.Vel.IsFinite || q1.Dir > 240))) bad++; }
                if (Wire.TrySnap(x, out g)) { taken++; if (!g.Ball.Pos.IsFinite || !g.Ball.Vel.IsFinite || float.IsNaN(g.Left) || g.Phase > Phase.Over || g.Team > 1 || g.Barrier > 1 || g.Discs.Any(o => o.Team > 1 || o.Dir > 240)) bad++; }
            }
            catch (Exception) { crashed++; }
        }
        Check("60.000 kaputte Nachrichten: kein Absturz, nichts Unbrauchbares angenommen", crashed == 0 && bad == 0 && taken > 1000, $"{crashed} Abstuerze, {bad} unbrauchbar, {taken} angenommen");
        Check("leere Nachricht wird verworfen", !Wire.TrySnap(null, out _) && !Wire.TryMoves(null, got) && !Wire.ReadHeader(new byte[1], out _, out _));
    }
}
