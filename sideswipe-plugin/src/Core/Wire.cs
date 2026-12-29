using System;
using System.Collections.Generic;
using System.IO;

namespace Sideswipe.Core
{
    public enum Msg : byte { Setup = 1, Snapshot = 2, Event = 3, Hello = 4, Pose = 5, Shot = 6 }

    public struct Snapshot { public ushort Seq; public Phase Phase; public BallState Ball; public byte ScoreA, ScoreB; }

    /// <summary>How a car lies in the air. The game itself only transfers its place.</summary>
    public struct Pose
    {
        public int Id;
        public float Angle, Roll, Flip, FlipSpin;     // Flip: 1 = just started, 0 = over
        public bool Boosting, Grounded, HasFlip;
    }

    /// <summary>Message format. Everything that comes in is checked: a broken message is dropped, never trusted.</summary>
    public static class Wire
    {
        /// <summary>Raise on every change of format or physics. Different versions do not play together.</summary>
        public const byte Version = 6;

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

        const int PoseSize = 8, MaxPoses = 16;

        /// <param name="fromHost">Players send their own cars to the host, the host passes all cars on to everyone.</param>
        public static byte[] Poses(bool fromHost, List<Pose> poses) => Write(Msg.Pose, w =>
        {
            int n = Math.Min(poses.Count, MaxPoses);
            w.Write(fromHost); w.Write((byte)n);
            for (int i = 0; i < n; i++)
            {
                var q = poses[i];
                w.Write((short)q.Id);
                w.Write((short)(M.Wrap(q.Angle) / M.Pi * 32767f)); w.Write((short)(M.Wrap(q.Roll) / M.Pi * 32767f));
                w.Write((byte)(M.Clamp(q.Flip, 0, 1) * 255f));
                w.Write((byte)((q.Boosting ? 1 : 0) | (q.Grounded ? 2 : 0) | (q.HasFlip ? 4 : 0) | (q.FlipSpin > 0 ? 8 : 0)));
            }
        });

        public static byte[] ShotFired(bool fromHost, int car, Shot shot, Vec dir, Vec at) => Write(Msg.Shot, w =>
        {
            w.Write(fromHost); w.Write((short)car); w.Write((byte)shot);
            w.Write(dir.X); w.Write(dir.Y); w.Write(at.X); w.Write(at.Y);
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
            return type >= Msg.Setup && type <= Msg.Shot;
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
            return s.Phase <= Phase.Sink && s.Ball.Pos.IsFinite && s.Ball.Vel.IsFinite;
        }

        public static bool TryEvent(byte[] d, out MatchEvent e, out int team, out int scorer)
        {
            e = MatchEvent.None; team = scorer = -1;
            if (!Is(d, Msg.Event, 6)) return false;
            using (var r = Reader(d)) { e = (MatchEvent)r.ReadByte(); team = r.ReadSByte(); scorer = r.ReadInt16(); }
            return e == MatchEvent.Kickoff || ((e == MatchEvent.Goal || e == MatchEvent.Burst || e == MatchEvent.Save) && (team == 0 || team == 1));
        }

        public static bool TryPoses(byte[] d, List<Pose> into, out bool fromHost)
        {
            into.Clear(); fromHost = false;
            if (d == null || d.Length < 4 || d[3] > MaxPoses || !Is(d, Msg.Pose, 4 + d[3] * PoseSize)) return false;
            using (var r = Reader(d))
            {
                fromHost = r.ReadByte() != 0;
                int n = r.ReadByte();
                for (int i = 0; i < n; i++)
                {
                    var q = new Pose { Id = r.ReadInt16(), Angle = r.ReadInt16() / 32767f * M.Pi, Roll = r.ReadInt16() / 32767f * M.Pi, Flip = r.ReadByte() / 255f };
                    int f = r.ReadByte();
                    q.Boosting = (f & 1) != 0; q.Grounded = (f & 2) != 0; q.HasFlip = (f & 4) != 0; q.FlipSpin = (f & 8) != 0 ? 1 : -1;
                    into.Add(q);
                }
            }
            return true;
        }

        public static bool TryShot(byte[] d, out bool fromHost, out int car, out Shot shot, out Vec dir, out Vec at)
        {
            fromHost = false; car = -1; shot = Core.Shot.None; dir = at = new Vec();
            if (!Is(d, Msg.Shot, 22)) return false;
            using (var r = Reader(d))
            {
                fromHost = r.ReadByte() != 0; car = r.ReadInt16(); shot = (Shot)r.ReadByte();
                dir = new Vec(r.ReadSingle(), r.ReadSingle()); at = new Vec(r.ReadSingle(), r.ReadSingle());
            }
            if (shot == Core.Shot.None || shot > Core.Shot.White || !dir.IsFinite || !at.IsFinite || dir.Length < 0.01f || dir.Length > 100f) return false;
            dir = dir.NormalizedOr(new Vec(0, 1));
            return true;
        }

        static BinaryReader Reader(byte[] d) => new BinaryReader(new MemoryStream(d, 2, d.Length - 2));

        static bool Is(byte[] d, Msg type, int length)
            => d != null && d.Length == length && d[0] == (byte)type && d[1] == Version;
    }
}
