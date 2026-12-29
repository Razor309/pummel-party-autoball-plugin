using System;
using System.IO;

namespace Dodgeball.Core
{
    public enum Msg : byte { Ping = 1, Pong, Blast, Deflect, Release, Struck, Where, Leg, Out }

    /// <summary>
    /// The only message. A leg is the flight from one player to the next, its number tells old messages from new ones.
    /// Ping and Pong carry their time stamp in Age.
    /// </summary>
    public struct Note
    {
        public Msg Kind;
        public byte Round, Ball, Lag;      // Lag: steps to the target's machine and back
        public ushort Leg, Age;            // Age: steps since the beginning of the leg
        public short Player;
        public Rocket R;
    }

    /// <summary>Message format. Everything that comes in is checked: a broken message is dropped, never trusted.</summary>
    public static class Wire
    {
        /// <summary>Raise on every change of format or rules. Different versions do not play together.</summary>
        public const byte Version = 1;
        public const int Size = 50;

        public static byte[] Write(Note n)
        {
            using (var ms = new MemoryStream(Size))
            using (var w = new BinaryWriter(ms))
            {
                var r = n.R;
                w.Write((byte)n.Kind); w.Write(Version); w.Write(n.Round); w.Write(n.Ball); w.Write(n.Lag); w.Write(n.Leg); w.Write(n.Age); w.Write(n.Player);
                Put(w, r.Pos); Put(w, r.Dir); w.Write(r.Speed);
                w.Write((ushort)Math.Min(r.Deflections, ushort.MaxValue)); w.Write(r.Target); w.Write(r.By);
                w.Write((byte)Math.Min(r.Steer, 255)); w.Write((byte)Math.Min(r.Blind, 255)); w.Write((ushort)Math.Min(r.Idle, ushort.MaxValue)); w.Write((byte)Math.Min(r.Hold, 255));
                w.Flush();
                return ms.ToArray();
            }
        }

        public static bool TryRead(byte[] d, out Note n)
        {
            n = new Note();
            if (d == null || d.Length != Size || d[0] < (byte)Msg.Ping || d[0] > (byte)Msg.Out || d[1] != Version) return false;
            using (var r = new BinaryReader(new MemoryStream(d)))
            {
                n.Kind = (Msg)r.ReadByte(); r.ReadByte();
                n.Round = r.ReadByte(); n.Ball = r.ReadByte(); n.Lag = r.ReadByte(); n.Leg = r.ReadUInt16(); n.Age = r.ReadUInt16(); n.Player = r.ReadInt16();
                n.R.Pos = Get(r); n.R.Dir = Get(r); n.R.Speed = r.ReadSingle();
                n.R.Deflections = r.ReadUInt16(); n.R.Target = r.ReadInt16(); n.R.By = r.ReadInt16();
                n.R.Steer = r.ReadByte(); n.R.Blind = r.ReadByte(); n.R.Idle = r.ReadUInt16(); n.R.Hold = r.ReadByte();
            }
            return n.Ball < World.MaxBalls && Sane(n.R.Pos, 1000) && Sane(n.R.Dir, 1.1f) && n.R.Speed >= 0 && n.R.Speed < 1000;
        }

        static void Put(BinaryWriter w, Vec3 v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
        static Vec3 Get(BinaryReader r) { float x = r.ReadSingle(), y = r.ReadSingle(); return new Vec3(x, y, r.ReadSingle()); }
        static bool Sane(Vec3 v, float max) => v.IsFinite && Math.Abs(v.X) <= max && Math.Abs(v.Y) <= max && Math.Abs(v.Z) <= max;
    }
}
