using System;
using System.Collections.Generic;
using System.IO;

namespace SlapParty.Core
{
    public enum Msg : byte { Setup = 1, Hello = 2, State = 3, Claim = 4, Result = 5 }
    public enum ClaimKind : byte { Hit, Grab, Pummel, ThrowForward, ThrowBack, ThrowUp, ThrowDown }
    public enum ResultKind : byte { Hit, Block, Hold, Release, Out, Spawn }

    public struct FighterState { public short Id; public byte Life; public ushort Seq; public bool Safe; public Fighter F; }

    public struct Claim { public ClaimKind Kind; public short By, Victim; public byte Life, Attack, HitIndex, Charge; public MoveId Move; public sbyte Facing; public Vec Pos; }

    public struct Result
    {
        public ResultKind Kind; public short By, Victim; public byte Life, Stun, Freeze; public MoveId Move; public sbyte Facing;
        public float Damage, Percent; public Vec Launch;      // Launch is the place for a spawn
    }

    /// <summary>Message format. Everything that comes in is checked: a broken message is dropped, never trusted.</summary>
    public static class Wire
    {
        /// <summary>Raise on every change of format or rules. Different versions do not play together.</summary>
        public const byte Version = 2;
        public const int MaxFighters = 16;

        public static byte[] Setup() => Write(Msg.Setup, w => { });
        public static byte[] Hello() => Write(Msg.Hello, w => { });

        public static byte[] States(List<FighterState> list) => Write(Msg.State, w =>
        {
            w.Write((byte)list.Count);
            foreach (var s in list)
            {
                var f = s.F;
                w.Write(s.Id); w.Write(s.Life); w.Write(s.Seq);
                w.Write(f.Pos.X); w.Write(f.Pos.Y);
                Vec v = f.Vel + f.Launch;
                w.Write(v.X); w.Write(v.Y);
                w.Write((byte)f.State); w.Write((byte)Math.Min(f.Frame, (short)255)); w.Write((byte)f.Move); w.Write(f.Attack);
                w.Write((byte)M.Clamp(f.Freeze, 0, 255)); w.Write((byte)M.Clamp(f.Shield, 0, 100)); w.Write((byte)M.Clamp(f.ChargeFrames, 0, 255));
                w.Write((byte)((f.Facing > 0 ? 1 : 0) | (f.Grounded ? 2 : 0) | (s.Safe ? 4 : 0) | (f.GrabPause > 0 ? 8 : 0)));
            }
        });

        public static bool TryStates(byte[] d, List<FighterState> list)
        {
            list.Clear();
            if (!Is(d, Msg.State) || d.Length < 3 || d[2] > MaxFighters || d.Length != 3 + d[2] * StateSizeOnWire) return false;
            using (var r = Reader(d))
                for (int n = r.ReadByte(); n > 0; n--)
                {
                    var s = new FighterState { Id = r.ReadInt16(), Life = r.ReadByte(), Seq = r.ReadUInt16() };
                    s.F.Pos = ReadVec(r); s.F.Vel = ReadVec(r);
                    s.F.State = (St)r.ReadByte(); s.F.Frame = r.ReadByte(); s.F.Move = (MoveId)r.ReadByte(); s.F.Attack = r.ReadByte();
                    s.F.Freeze = r.ReadByte(); s.F.Shield = r.ReadByte(); s.F.ChargeFrames = r.ReadByte();
                    byte flags = r.ReadByte();
                    s.F.Facing = (sbyte)((flags & 1) != 0 ? 1 : -1); s.F.Grounded = (flags & 2) != 0; s.Safe = (flags & 4) != 0;
                    s.F.Safe = (short)(s.Safe ? 1 : 0); s.F.GrabPause = (short)((flags & 8) != 0 ? 1 : 0);
                    if (s.F.State >= St.Count || s.F.Move >= MoveId.Count || !Sane(s.F.Pos) || !Sane(s.F.Vel)) { list.Clear(); return false; }
                    list.Add(s);
                }
            return true;
        }
        const int StateSizeOnWire = 2 + 1 + 2 + 16 + 8;

        public static byte[] Claim(Claim c) => Write(Msg.Claim, w =>
        {
            w.Write((byte)c.Kind); w.Write(c.By); w.Write(c.Victim); w.Write(c.Life); w.Write(c.Attack); w.Write(c.HitIndex); w.Write(c.Charge);
            w.Write((byte)c.Move); w.Write(c.Facing); w.Write(c.Pos.X); w.Write(c.Pos.Y);
        });

        public static bool TryClaim(byte[] d, out Claim c)
        {
            c = new Claim();
            if (!Is(d, Msg.Claim) || d.Length != 2 + 19) return false;
            using (var r = Reader(d))
            {
                c.Kind = (ClaimKind)r.ReadByte(); c.By = r.ReadInt16(); c.Victim = r.ReadInt16(); c.Life = r.ReadByte(); c.Attack = r.ReadByte();
                c.HitIndex = r.ReadByte(); c.Charge = r.ReadByte(); c.Move = (MoveId)r.ReadByte(); c.Facing = r.ReadSByte(); c.Pos = ReadVec(r);
            }
            return c.Kind <= ClaimKind.ThrowDown && c.Move < MoveId.Count && (c.Facing == 1 || c.Facing == -1) && Sane(c.Pos);
        }

        public static byte[] Result(Result x) => Write(Msg.Result, w =>
        {
            w.Write((byte)x.Kind); w.Write(x.By); w.Write(x.Victim); w.Write(x.Life); w.Write(x.Stun); w.Write(x.Freeze); w.Write((byte)x.Move); w.Write(x.Facing);
            w.Write(x.Damage); w.Write(x.Percent); w.Write(x.Launch.X); w.Write(x.Launch.Y);
        });

        public static bool TryResult(byte[] d, out Result x)
        {
            x = new Result();
            if (!Is(d, Msg.Result) || d.Length != 2 + 26) return false;
            using (var r = Reader(d))
            {
                x.Kind = (ResultKind)r.ReadByte(); x.By = r.ReadInt16(); x.Victim = r.ReadInt16(); x.Life = r.ReadByte(); x.Stun = r.ReadByte(); x.Freeze = r.ReadByte();
                x.Move = (MoveId)r.ReadByte(); x.Facing = r.ReadSByte(); x.Damage = r.ReadSingle(); x.Percent = r.ReadSingle(); x.Launch = ReadVec(r);
            }
            return x.Kind <= ResultKind.Spawn && x.Move < MoveId.Count && Sane(x.Launch) && x.Damage >= 0 && x.Damage < 1000 && x.Percent >= 0 && x.Percent < 10000;
        }

        public static bool ReadHeader(byte[] d, out Msg type, out byte version)
        {
            type = 0; version = 0;
            if (d == null || d.Length < 2) return false;
            type = (Msg)d[0]; version = d[1];
            return type >= Msg.Setup && type <= Msg.Result;
        }

        static byte[] Write(Msg type, Action<BinaryWriter> body)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms)) { w.Write((byte)type); w.Write(Version); body(w); w.Flush(); return ms.ToArray(); }
        }
        static bool Sane(Vec v) => v.IsFinite && Math.Abs(v.X) < 1000 && Math.Abs(v.Y) < 1000;
        static Vec ReadVec(BinaryReader r) { float x = r.ReadSingle(); return new Vec(x, r.ReadSingle()); }
        static BinaryReader Reader(byte[] d) => new BinaryReader(new MemoryStream(d, 2, d.Length - 2));
        static bool Is(byte[] d, Msg type) => d != null && d.Length >= 2 && d[0] == (byte)type && d[1] == Version;
    }
}
