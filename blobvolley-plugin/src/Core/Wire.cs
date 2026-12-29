using System;
using System.IO;

namespace BlobVolley.Core
{
    public enum Msg : byte { Setup = 1, Hello = 2, State = 3, Contact = 4 }

    /// <summary>Message format. Everything that comes in is checked: a broken message is dropped, never trusted.</summary>
    public static class Wire
    {
        /// <summary>Raise on every change of format or physics. Different versions do not play together.</summary>
        public const byte Version = 2;

        const int Head = 2, BallSize = 16, StateSize = Head + 4 + 4 + 8 + BallSize + 12, ContactSize = Head + 4 + 3 + BallSize;

        public static byte[] Setup(Params p) => Write(Msg.Setup, w => { foreach (float f in p.ToArray()) w.Write(f); });

        public static byte[] Hello() => Write(Msg.Hello, w => { });

        /// <param name="time">common clock of all machines, tells the receiver how old the message is</param>
        public static byte[] State(MatchState s, float time) => Write(Msg.State, w =>
        {
            w.Write(time); w.Write(s.Seq); w.Write(s.Turn);
            w.Write((byte)s.Phase); w.Write((byte)s.Server); w.Write((sbyte)s.Winner); w.Write((sbyte)s.LastBlob);
            w.Write((byte)s.ScoreA); w.Write((byte)s.ScoreB); w.Write((byte)s.TouchesA); w.Write((byte)s.TouchesB);
            Ball(w, s.Ball); w.Write(s.Clock); w.Write(s.Rally); w.Write(s.Since);
        });

        public static byte[] Contact(Contact c, float time)
            => Write(Msg.Contact, w => { w.Write(time); w.Write(c.Turn); w.Write((byte)c.Blob); Ball(w, c.Ball); });

        public static bool ReadHeader(byte[] d, out Msg type, out byte version)
        {
            type = 0; version = 0;
            if (d == null || d.Length < Head) return false;
            type = (Msg)d[0]; version = d[1];
            return type >= Msg.Setup && type <= Msg.Contact;
        }

        public static bool TrySetup(byte[] d, out Params p)
        {
            p = null;
            int n = (int)P.Count;
            if (!Is(d, Msg.Setup, Head + 4 * n)) return false;
            var v = new float[n];
            Buffer.BlockCopy(d, Head, v, 0, 4 * n);
            p = Params.FromArray(v);
            return true;
        }

        public static bool TryState(byte[] d, out MatchState s, out float time)
        {
            s = new MatchState(); time = 0;
            if (!Is(d, Msg.State, StateSize)) return false;
            using (var r = Reader(d))
            {
                time = r.ReadSingle(); s.Seq = r.ReadUInt16(); s.Turn = r.ReadUInt16();
                s.Phase = (Phase)r.ReadByte(); s.Server = r.ReadByte(); s.Winner = r.ReadSByte(); s.LastBlob = r.ReadSByte();
                s.ScoreA = r.ReadByte(); s.ScoreB = r.ReadByte(); s.TouchesA = r.ReadByte(); s.TouchesB = r.ReadByte();
                s.Ball = Ball(r); s.Clock = r.ReadSingle(); s.Rally = r.ReadSingle(); s.Since = r.ReadSingle();
            }
            return s.Phase <= Phase.Over && s.Server <= 1 && s.Winner >= -1 && s.Winner <= 1 && s.LastBlob >= -1
                && Finite(s.Ball) && Finite(s.Clock) && Finite(s.Rally) && Finite(s.Since) && s.Since >= 0 && Finite(time);
        }

        public static bool TryContact(byte[] d, out Contact c, out float time)
        {
            c = new Contact(); time = 0;
            if (!Is(d, Msg.Contact, ContactSize)) return false;
            using (var r = Reader(d)) { time = r.ReadSingle(); c.Turn = r.ReadUInt16(); c.Blob = r.ReadByte(); c.Ball = Ball(r); }
            return Finite(c.Ball) && Finite(time);
        }

        static byte[] Write(Msg type, Action<BinaryWriter> body)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)type); w.Write(Version); body(w); w.Flush();
                return ms.ToArray();
            }
        }

        static void Ball(BinaryWriter w, BallState b) { w.Write(b.Pos.X); w.Write(b.Pos.Y); w.Write(b.Vel.X); w.Write(b.Vel.Y); }

        static BallState Ball(BinaryReader r)
        {
            float x = r.ReadSingle(), y = r.ReadSingle(), vx = r.ReadSingle(), vy = r.ReadSingle();
            return new BallState { Pos = new Vec(x, y), Vel = new Vec(vx, vy) };
        }

        static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
        static bool Finite(BallState b) => b.Pos.IsFinite && b.Vel.IsFinite;

        static BinaryReader Reader(byte[] d) => new BinaryReader(new MemoryStream(d, Head, d.Length - Head));

        static bool Is(byte[] d, Msg type, int length)
            => d != null && d.Length == length && d[0] == (byte)type && d[1] == Version;
    }
}
