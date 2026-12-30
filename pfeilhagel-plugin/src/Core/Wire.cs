using System;
using System.Collections.Generic;
using System.IO;

namespace Pfeilhagel.Core
{
    public enum Msg : byte { Setup = 1, Hello = 2, Event = 3, State = 4, Stock = 5 }

    public enum Ev : byte { Round = 1, Place, Shoot, Bend, Caught, Died, Stomp, Picked, PodIn, PodOpen, ShieldGone, Deny, Score, Last = Score }
    public enum Cause : byte { Arrow, Stomp, Bomb, Frost, Gone }
    public enum Seed : byte { Arrows, Shield, Bombs }

    /// <summary>Everything that must not get lost has this one form. Which field means what: see the place where it is created in World.</summary>
    public struct Note { public Ev Kind; public byte Round, X, Y; public short Who, By; public int Key; public Vec Pos; public float A; }

    public struct ArcherState
    {
        public short Id; public Vec Pos, Vel; public ushort Flags; public byte AimDir, Arrows, Bombs; public sbyte Face, Score;
        public bool this[int bit] { get => (Flags & 1 << bit) != 0; set { if (value) Flags |= (ushort)(1 << bit); else Flags &= (ushort)~(1 << bit); } }
    }

    public sealed class State { public byte Round, Phase; public ushort Seq, Time, Total; public bool Last; public List<ArcherState> All = new List<ArcherState>(); }
    public struct Stocked { public int Key; public Vec Pos; public float Angle; public bool Bomb; public short Owner; }

    /// <summary>Message format. Everything that comes in is checked: a broken message is dropped, never trusted.</summary>
    public static class Wire
    {
        /// Raise on every change of format or rules. Different versions do not play together.
        public const byte Version = 1;
        const float PosScale = 700, VelScale = 500;
        const int NoteSize = 27, StateHead = 11, OneState = 17, OneStock = 15, MaxPlayers = 16, MaxStock = 200;

        static byte[] Write(Msg type, Action<BinaryWriter> body)
        {
            using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms)) { w.Write((byte)type); w.Write(Version); body(w); w.Flush(); return ms.ToArray(); }
        }
        static short S(float v, float scale) => (short)Math.Round(M.Clamp(v * scale, -32767, 32767));
        static void Put(BinaryWriter w, Vec v, float scale) { w.Write(S(v.X, scale)); w.Write(S(v.Y, scale)); }
        static Vec Get(BinaryReader r, float scale) => new Vec(r.ReadInt16() / scale, r.ReadInt16() / scale);
        static BinaryReader Reader(byte[] d) => new BinaryReader(new MemoryStream(d, 2, d.Length - 2));
        static bool Is(byte[] d, Msg type) => d != null && d.Length >= 2 && d[0] == (byte)type && d[1] == Version;

        public static bool ReadHeader(byte[] d, out Msg type, out byte version)
        {
            type = 0; version = 0; if (d == null || d.Length < 2) return false;
            type = (Msg)d[0]; version = d[1]; return type >= Msg.Setup && type <= Msg.Stock;
        }

        public static byte[] Hello() => Write(Msg.Hello, w => { });
        public static byte[] Setup(Params p) => Write(Msg.Setup, w => { foreach (float f in p.ToArray()) w.Write(f); });
        public static bool TrySetup(byte[] d, out Params p)
        {
            p = null; int n = (int)P.Count; if (!Is(d, Msg.Setup) || d.Length != 2 + 4 * n) return false;
            var v = new float[n]; Buffer.BlockCopy(d, 2, v, 0, 4 * n); p = Params.FromArray(v); return true;
        }

        public static byte[] Event(Note n) => Write(Msg.Event, w =>
        { w.Write((byte)n.Kind); w.Write(n.Round); w.Write(n.X); w.Write(n.Y); w.Write(n.Who); w.Write(n.By); w.Write(n.Key); w.Write(n.Pos.X); w.Write(n.Pos.Y); w.Write(n.A); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); });

        public static bool TryEvent(byte[] d, out Note n)
        {
            n = default; if (!Is(d, Msg.Event) || d.Length != 2 + NoteSize) return false;
            using (var r = Reader(d)) n = new Note { Kind = (Ev)r.ReadByte(), Round = r.ReadByte(), X = r.ReadByte(), Y = r.ReadByte(), Who = r.ReadInt16(), By = r.ReadInt16(), Key = r.ReadInt32(), Pos = new Vec(r.ReadSingle(), r.ReadSingle()), A = r.ReadSingle() };
            return n.Kind >= Ev.Round && n.Kind <= Ev.Last && n.Pos.IsFinite && Math.Abs(n.Pos.X) < 100 && Math.Abs(n.Pos.Y) < 100 && !float.IsNaN(n.A) && Math.Abs(n.A) < 1000;
        }

        public static byte[] Put(State s) => Write(Msg.State, w =>
        {
            w.Write(s.Round); w.Write(s.Phase); w.Write(s.Seq); w.Write(s.Time); w.Write(s.Total); w.Write(s.Last); int n = Math.Min(MaxPlayers, s.All.Count); w.Write((byte)n);
            for (int i = 0; i < n; i++) { var a = s.All[i]; w.Write(a.Id); Put(w, a.Pos, PosScale); Put(w, a.Vel, VelScale); w.Write(a.Flags); w.Write(a.AimDir); w.Write((byte)(Math.Min((byte)15, a.Arrows) | Math.Min((byte)15, a.Bombs) << 4)); w.Write(a.Face); w.Write(a.Score); w.Write((byte)0); }
        });

        public static bool TryState(byte[] d, out State s)
        {
            s = null; if (!Is(d, Msg.State) || d.Length < 2 + StateHead - 1) return false;
            using (var r = Reader(d))
            {
                var g = new State { Round = r.ReadByte(), Phase = r.ReadByte(), Seq = r.ReadUInt16(), Time = r.ReadUInt16(), Total = r.ReadUInt16(), Last = r.ReadByte() != 0 }; int n = r.ReadByte();
                if (g.Phase > (byte)World.Phases.Over || n > MaxPlayers || r.BaseStream.Length - r.BaseStream.Position != n * OneState) return false;
                for (int i = 0; i < n; i++)
                {
                    var a = new ArcherState { Id = r.ReadInt16(), Pos = Get(r, PosScale), Vel = Get(r, VelScale), Flags = r.ReadUInt16(), AimDir = (byte)(r.ReadByte() & 7) };
                    byte q = r.ReadByte(); a.Arrows = (byte)(q & 15); a.Bombs = (byte)(q >> 4); a.Face = (sbyte)(r.ReadSByte() < 0 ? -1 : 1); a.Score = r.ReadSByte(); r.ReadByte(); a.Pos = Level.Wrap(a.Pos); g.All.Add(a);
                }
                s = g; return true;
            }
        }

        public static byte[] Stock(byte round, List<Stocked> all) => Write(Msg.Stock, w =>
        { w.Write(round); int n = Math.Min(MaxStock, all.Count); w.Write((byte)n); for (int i = 0; i < n; i++) { var a = all[i]; w.Write(a.Key); Put(w, a.Pos, PosScale); w.Write(a.Angle); w.Write(a.Owner); w.Write(a.Bomb); } });

        public static bool TryStock(byte[] d, out byte round, List<Stocked> all)
        {
            all.Clear(); round = 0; if (!Is(d, Msg.Stock) || d.Length < 4 || d.Length != 4 + d[3] * OneStock) return false;
            using (var r = Reader(d)) { round = r.ReadByte(); for (int n = r.ReadByte(); n > 0; n--) all.Add(new Stocked { Key = r.ReadInt32(), Pos = Level.Wrap(Get(r, PosScale)), Angle = r.ReadSingle(), Owner = r.ReadInt16(), Bomb = r.ReadByte() != 0 }); }
            return true;
        }
    }
}
