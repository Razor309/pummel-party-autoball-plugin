using System;
using System.Collections.Generic;
using System.IO;

namespace Scheibenkick.Core
{
    public enum Msg : byte { Setup = 1, Hello = 2, Moves = 3, Snapshot = 4 }

    /// <summary>One step of one disc: where it was before the step and what it did in it. Whoever repeats the step with
    /// this gets the same ball.</summary>
    public struct Move
    {
        public Vec Pos, Vel;
        public byte Dir;
        public bool Armed, Fired;
    }

    /// <summary>The last steps of one disc, newest last. Every step is sent several times, so a lost message does not matter.</summary>
    public struct Moves
    {
        public short Id;
        public byte Round;
        public ushort Last;
        public Move[] Steps;
    }

    public struct DiscState
    {
        public short Id;
        public byte Team, Kicks, Dir;
        public bool Armed;
        public Vec Pos, Vel;
        /// <summary>Last step of the owner that is already in this state.</summary>
        public ushort Seen;
    }

    public sealed class Snapshot
    {
        public ushort Seq;
        public Phase Phase;
        public byte Round, ScoreA, ScoreB;
        public bool Overtime;
        public sbyte Team, Barrier;
        public float Left;
        public Ball Ball;
        public DiscState[] Discs;
    }

    /// <summary>Message format. Everything that comes in is checked: a broken message is dropped, never trusted.</summary>
    public static class Wire
    {
        /// <summary>Raise on every change of format or physics. Different versions do not play together.</summary>
        public const byte Version = 1;
        public const int MaxDiscs = 16, MaxMoves = 12;

        // Places and speeds of discs fit into two bytes each: exact to 0.02 and 0.0005 units.
        const float PosScale = 50f, VelScale = 2000f;
        const int MoveSize = 10, DiscSize = 15;

        public static byte[] Setup(Params p, FieldKind kind) => Write(Msg.Setup, w => { w.Write((byte)kind); foreach (float f in p.ToArray()) w.Write(f); });

        public static byte[] Hello() => Write(Msg.Hello, w => { });

        public static byte[] Move(List<Moves> all) => Write(Msg.Moves, w =>
        {
            int n = Math.Min(all.Count, MaxDiscs); w.Write((byte)n);
            for (int i = 0; i < n; i++)
            {
                var m = all[i]; int from = Math.Max(0, m.Steps.Length - MaxMoves);
                w.Write(m.Id); w.Write(m.Round); w.Write(m.Last); w.Write((byte)(m.Steps.Length - from));
                for (int k = from; k < m.Steps.Length; k++) { var q = m.Steps[k]; Put(w, q.Pos, q.Vel); w.Write(q.Dir); w.Write((byte)((q.Armed ? 1 : 0) | (q.Fired ? 2 : 0))); }
            }
        });

        public static byte[] Snap(Snapshot s) => Write(Msg.Snapshot, w =>
        {
            w.Write(s.Seq); w.Write((byte)s.Phase); w.Write(s.Round); w.Write(s.ScoreA); w.Write(s.ScoreB); w.Write(s.Overtime); w.Write(s.Team); w.Write(s.Barrier); w.Write(s.Left);
            w.Write(s.Ball.Pos.X); w.Write(s.Ball.Pos.Y); w.Write(s.Ball.Vel.X); w.Write(s.Ball.Vel.Y);
            int n = Math.Min(s.Discs.Length, MaxDiscs); w.Write((byte)n);
            for (int i = 0; i < n; i++)
            {
                var d = s.Discs[i];
                w.Write(d.Id); w.Write((byte)(d.Team | (d.Armed ? 2 : 0))); w.Write(d.Kicks); w.Write(d.Dir); Put(w, d.Pos, d.Vel); w.Write(d.Seen);
            }
        });

        static void Put(BinaryWriter w, Vec pos, Vec vel)
        {
            short S(float v) => (short)Math.Round(M.Clamp(v, -32767, 32767));
            w.Write(S(pos.X * PosScale)); w.Write(S(pos.Y * PosScale)); w.Write(S(vel.X * VelScale)); w.Write(S(vel.Y * VelScale));
        }

        static Vec Get(BinaryReader r, float scale) => new Vec(r.ReadInt16() / scale, r.ReadInt16() / scale);

        static byte[] Write(Msg type, Action<BinaryWriter> body)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)type); w.Write(Version); body(w); w.Flush();
                return ms.ToArray();
            }
        }

        public static bool ReadHeader(byte[] d, out Msg type, out byte version)
        {
            type = 0; version = 0;
            if (d == null || d.Length < 2) return false;
            type = (Msg)d[0]; version = d[1];
            return type >= Msg.Setup && type <= Msg.Snapshot;
        }

        public static bool TrySetup(byte[] d, out Params p, out FieldKind kind)
        {
            p = null; kind = 0; int n = (int)P.Count;
            if (!Is(d, Msg.Setup) || d.Length != 3 + 4 * n || d[2] > (byte)FieldKind.Big) return false;
            kind = (FieldKind)d[2];
            var v = new float[n]; Buffer.BlockCopy(d, 3, v, 0, 4 * n);
            p = Params.FromArray(v);
            return true;
        }

        public static bool TryMoves(byte[] d, List<Moves> into)
        {
            into.Clear();
            if (!Is(d, Msg.Moves) || d.Length < 3 || d[2] > MaxDiscs) return false;
            using (var r = Reader(d))
            {
                for (int n = r.ReadByte(); n > 0; n--)
                {
                    if (Rest(r) < 6) return Nothing(into);
                    var m = new Moves { Id = r.ReadInt16(), Round = r.ReadByte(), Last = r.ReadUInt16() }; int steps = r.ReadByte();
                    if (steps == 0 || steps > MaxMoves || Rest(r) < steps * MoveSize) return Nothing(into);
                    m.Steps = new Move[steps];
                    for (int k = 0; k < steps; k++)
                    {
                        var q = new Move { Pos = Get(r, PosScale), Vel = Get(r, VelScale), Dir = r.ReadByte() }; int flags = r.ReadByte();
                        if (q.Dir > 240) return Nothing(into);
                        q.Armed = (flags & 1) != 0; q.Fired = (flags & 2) != 0; m.Steps[k] = q;
                    }
                    into.Add(m);
                }
                return Rest(r) == 0 || Nothing(into);
            }
        }

        public static bool TrySnap(byte[] d, out Snapshot s)
        {
            s = null; const int head = 2 + 13 + 16 + 1;
            if (!Is(d, Msg.Snapshot) || d.Length < head || d[head - 1] > MaxDiscs || d.Length != head + d[head - 1] * DiscSize) return false;
            using (var r = Reader(d))
            {
                var g = new Snapshot { Seq = r.ReadUInt16(), Phase = (Phase)r.ReadByte(), Round = r.ReadByte(), ScoreA = r.ReadByte(), ScoreB = r.ReadByte(), Overtime = r.ReadByte() != 0, Team = r.ReadSByte(), Barrier = r.ReadSByte(), Left = r.ReadSingle() };
                g.Ball.Pos = new Vec(r.ReadSingle(), r.ReadSingle()); g.Ball.Vel = new Vec(r.ReadSingle(), r.ReadSingle());
                if (g.Phase > Phase.Over || g.Team < -1 || g.Team > 1 || g.Barrier < -1 || g.Barrier > 1 || !(g.Left >= 0 && g.Left < 10000)
                    || !g.Ball.Pos.IsFinite || !g.Ball.Vel.IsFinite || Math.Abs(g.Ball.Pos.X) > 1000 || Math.Abs(g.Ball.Pos.Y) > 1000) return false;
                g.Ball.Vel = g.Ball.Vel.ClampLength(World.BallMax);
                g.Discs = new DiscState[r.ReadByte()];
                for (int i = 0; i < g.Discs.Length; i++)
                {
                    var q = new DiscState { Id = r.ReadInt16() }; int flags = r.ReadByte(); q.Team = (byte)(flags & 1); q.Armed = (flags & 2) != 0;
                    q.Kicks = r.ReadByte(); q.Dir = r.ReadByte(); q.Pos = Get(r, PosScale); q.Vel = Get(r, VelScale); q.Seen = r.ReadUInt16();
                    if (q.Dir > 240) return false;
                    g.Discs[i] = q;
                }
                s = g; return true;
            }
        }

        static bool Nothing(List<Moves> into) { into.Clear(); return false; }
        static long Rest(BinaryReader r) => r.BaseStream.Length - r.BaseStream.Position;
        static BinaryReader Reader(byte[] d) => new BinaryReader(new MemoryStream(d, 2, d.Length - 2));
        static bool Is(byte[] d, Msg type) => d != null && d.Length >= 2 && d[0] == (byte)type && d[1] == Version;
    }
}
