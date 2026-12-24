using System;
using System.IO;

namespace Sideswipe.Core
{
    public enum Msg : byte { Setup = 1, Snapshot = 2, Event = 3, Hello = 4 }

    public struct Snapshot { public ushort Seq; public Phase Phase; public BallState Ball; public byte ScoreA, ScoreB; }

    /// <summary>Message format. Everything that comes in is checked: a broken message is dropped, never trusted.</summary>
    public static class Wire
    {
        /// <summary>Raise on every change of format or physics. Different versions do not play together.</summary>
        public const byte Version = 2;

        public static byte[] Setup(Params p) => Write(Msg.Setup, w => { foreach (float f in p.ToArray()) w.Write(f); });

        public static byte[] Hello() => Write(Msg.Hello, w => { });

        public static byte[] Event(MatchEvent e, int team, int scorer)
            => Write(Msg.Event, w => { w.Write((byte)e); w.Write((sbyte)team); w.Write((short)scorer); });

        public static byte[] Snap(Snapshot s) => Write(Msg.Snapshot, w =>
        {
            w.Write(s.Seq); w.Write((byte)s.Phase);
            w.Write(s.Ball.Pos.X); w.Write(s.Ball.Pos.Y); w.Write(s.Ball.Vel.X); w.Write(s.Ball.Vel.Y);
            w.Write(s.ScoreA); w.Write(s.ScoreB);
        });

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
            return type >= Msg.Setup && type <= Msg.Hello;
        }

        public static bool TrySetup(byte[] d, out Params p)
        {
            p = null;
            int n = (int)P.Count;
            if (!Is(d, Msg.Setup, 2 + 4 * n)) return false;
            var v = new float[n];
            Buffer.BlockCopy(d, 2, v, 0, 4 * n);
            p = Params.FromArray(v);
            return true;
        }

        public static bool TrySnap(byte[] d, out Snapshot s)
        {
            s = new Snapshot();
            if (!Is(d, Msg.Snapshot, 23)) return false;
            using (var r = Reader(d))
            {
                s.Seq = r.ReadUInt16(); s.Phase = (Phase)r.ReadByte();
                s.Ball.Pos = new Vec(r.ReadSingle(), r.ReadSingle());
                s.Ball.Vel = new Vec(r.ReadSingle(), r.ReadSingle());
                s.ScoreA = r.ReadByte(); s.ScoreB = r.ReadByte();
            }
            return s.Phase <= Phase.GoalPause && s.Ball.Pos.IsFinite && s.Ball.Vel.IsFinite;
        }

        public static bool TryEvent(byte[] d, out MatchEvent e, out int team, out int scorer)
        {
            e = MatchEvent.None; team = scorer = -1;
            if (!Is(d, Msg.Event, 6)) return false;
            using (var r = Reader(d)) { e = (MatchEvent)r.ReadByte(); team = r.ReadSByte(); scorer = r.ReadInt16(); }
            return e == MatchEvent.Kickoff || (e == MatchEvent.Goal && (team == 0 || team == 1));
        }

        static BinaryReader Reader(byte[] d) => new BinaryReader(new MemoryStream(d, 2, d.Length - 2));

        static bool Is(byte[] d, Msg type, int length)
            => d != null && d.Length == length && d[0] == (byte)type && d[1] == Version;
    }
}
