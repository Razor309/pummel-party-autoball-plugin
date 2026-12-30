using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace Vollschwung.Core
{
    public enum Msg : byte { Setup = 1, Hello = 2, State = 3, Node = 4, Struck = 5, Out = 6, Sync = 7 }

    public struct FighterState { public short Id; public int Tick; public Fighter F; }

    public sealed class Message
    {
        public Msg Kind; public List<FighterState> States; public Node Node; public Node[] Nodes; public Verdict Verdict;
        public short Player; public int StartTick; public Arena Arena; public ushort Dead;
    }

    /// <summary>Message format. Everything that comes in is checked: a broken message is dropped, never trusted.</summary>
    public static class Wire
    {
        /// <summary>Raise on every change of format or rules. Different versions do not play together.</summary>
        public const byte Version = 2;
        const byte Mark = 0x56;
        static readonly FieldInfo[] Values = typeof(Tuning).GetFields(BindingFlags.Public | BindingFlags.Instance);

        static byte[] Write(Msg kind, byte round, Action<BinaryWriter> body)
        {
            var m = new MemoryStream();
            using (var w = new BinaryWriter(m)) { w.Write(Mark); w.Write(Version); w.Write((byte)kind); w.Write(round); body(w); }
            return m.ToArray();
        }

        public static bool Header(byte[] d, out Msg kind, out bool same)
        {
            kind = 0; same = false;
            if (d == null || d.Length < 4 || d[0] != Mark) return false;
            kind = (Msg)d[2]; same = d[1] == Version;
            return true;
        }

        public static byte[] Hello() => Write(Msg.Hello, 0, w => { });
        public static byte[] Setup(Tuning t) => Write(Msg.Setup, 0, w => { foreach (var f in Values) w.Write((float)f.GetValue(t)); });

        /// <summary>Fills the values of the host into t. False and nothing changed if they make no sense.</summary>
        public static bool TrySetup(byte[] d, Tuning t)
        {
            if (!Header(d, out var kind, out bool same) || !same || kind != Msg.Setup || d.Length != 4 + 4 * Values.Length) return false;
            for (int i = 0; i < Values.Length; i++) { float v = BitConverter.ToSingle(d, 4 + 4 * i); if (!(v >= 0 && v <= 10000000)) return false; }
            for (int i = 0; i < Values.Length; i++) Values[i].SetValue(t, BitConverter.ToSingle(d, 4 + 4 * i));
            return true;
        }

        public static byte[] States(byte round, List<FighterState> list) => Write(Msg.State, round, w =>
        {
            w.Write((byte)list.Count);
            foreach (var s in list)
            {
                var f = s.F;
                w.Write(s.Id); w.Write(s.Tick); Put(w, f.Pos); Put(w, f.Vel);
                w.Write((byte)((f.Facing > 0 ? 1 : 0) | (f.Grounded ? 2 : 0) | (f.Frozen ? 4 : 0)));
                w.Write((byte)f.State); w.Write((byte)f.Move); w.Write(f.Swing); w.Write(f.Frame); w.Write(f.Charge); w.Write(f.Jumps); w.Write((sbyte)f.StickX);
            }
        });

        public static byte[] Node(byte round, Node n) => Write(Msg.Node, round, w => Put(w, n));

        public static byte[] Struck(byte round, int ball, int from, int tick, short who, Vec at)
            => Write(Msg.Struck, round, w => { w.Write((byte)ball); w.Write(from); w.Write(tick); w.Write(who); Put(w, at); });

        public static byte[] Out(byte round, Verdict v)
            => Write(Msg.Out, round, w => { w.Write(v.Player); w.Write(v.By); w.Write(v.Ball); Put(w, v.Pos); Put(w, v.Dir); w.Write(v.Speed); });

        public static byte[] Sync(byte round, int start, Arena a, ushort dead, Node[] last) => Write(Msg.Sync, round, w =>
        {
            w.Write(start); w.Write(a.Width); w.Write(a.Height); w.Write(dead);
            foreach (var n in last) { w.Write(n != null); if (n != null) Put(w, n); }
        });

        static void Put(BinaryWriter w, Vec v) { w.Write(v.X); w.Write(v.Y); }

        static void Put(BinaryWriter w, Node n)
        {
            var b = n.State;
            w.Write((byte)n.Ball); w.Write(n.Id); w.Write(n.Base); w.Write(n.Tick); w.Write(n.Rev);
            w.Write((byte)b.Mode); w.Write((byte)b.Last); w.Write(b.Charged); w.Write(b.Swing); w.Write(b.Chain); w.Write(b.By); w.Write(b.Taken);
            w.Write(b.Stop); w.Write(b.StopTotal); w.Write(b.Pause); w.Write(b.Speed); Put(w, b.Pos); Put(w, b.Dir); Put(w, b.Vel);
        }

        public static bool TryRead(byte[] d, byte round, out Message m)
        {
            m = null;
            if (!Header(d, out var kind, out bool same) || !same || d[3] != round) return false;
            try
            {
                using (var r = new BinaryReader(new MemoryStream(d)))
                {
                    r.ReadInt32();
                    var x = new Message { Kind = kind };
                    switch (kind)
                    {
                        case Msg.State:
                            int count = r.ReadByte();
                            x.States = new List<FighterState>();
                            for (int i = 0; i < count; i++) x.States.Add(State(r));
                            break;
                        case Msg.Node: x.Node = GetNode(r); break;
                        case Msg.Struck:
                            x.Node = new Node { Ball = BallNumber(r.ReadByte()), Base = r.ReadInt32(), Tick = r.ReadInt32() };
                            x.Player = r.ReadInt16(); x.Node.State.Pos = Vector(r); break;
                        case Msg.Out: x.Verdict = new Verdict { Player = r.ReadInt16(), By = r.ReadInt16(), Ball = (byte)BallNumber(r.ReadByte()), Pos = Vector(r), Dir = Vector(r), Speed = Number(r) }; break;
                        case Msg.Sync:
                            x.StartTick = r.ReadInt32();
                            float wide = Number(r), high = Number(r);
                            if (wide < 500 || wide > 5000 || high < 300 || high > 3000) return false;
                            x.Arena = new Arena(wide, high); x.Dead = r.ReadUInt16(); x.Nodes = new Node[World.MaxBalls];
                            for (int i = 0; i < World.MaxBalls; i++) if (r.ReadBoolean()) x.Nodes[i] = GetNode(r);
                            break;
                        default: return false;
                    }
                    if (r.BaseStream.Position != d.Length) return false;
                    m = x;
                    return true;
                }
            }
            catch (Exception e) when (e is EndOfStreamException || e is InvalidDataException) { return false; }
        }

        static FighterState State(BinaryReader r)
        {
            var s = new FighterState { Id = r.ReadInt16(), Tick = r.ReadInt32() };
            var f = new Fighter { Pos = Vector(r), Vel = Vector(r) };
            byte flags = r.ReadByte();
            f.Facing = (sbyte)((flags & 1) != 0 ? 1 : -1); f.Grounded = (flags & 2) != 0; f.Frozen = (flags & 4) != 0;
            f.State = (St)r.ReadByte(); f.Move = (Move)r.ReadByte(); f.Swing = r.ReadByte(); f.Frame = r.ReadInt16(); f.Charge = r.ReadInt16(); f.Jumps = r.ReadByte(); f.StickX = r.ReadSByte();
            if (f.State >= St.Count || f.Move > Move.Bunt) throw new InvalidDataException();
            s.F = f;
            return s;
        }

        static Node GetNode(BinaryReader r)
        {
            var n = new Node { Ball = BallNumber(r.ReadByte()), Id = r.ReadInt32(), Base = r.ReadInt32(), Tick = r.ReadInt32(), Rev = r.ReadInt32() };
            var b = new Ball { Mode = (Mode)r.ReadByte(), Last = (Move)r.ReadByte(), Charged = r.ReadBoolean(), Swing = r.ReadByte(), Chain = r.ReadByte(), By = r.ReadInt16(), Taken = r.ReadUInt16(),
                Stop = r.ReadInt16(), StopTotal = r.ReadInt16(), Pause = r.ReadInt16(), Speed = Number(r), Pos = Vector(r), Dir = Vector(r), Vel = Vector(r) };
            if (b.Mode > Mode.Lob || b.Last > Move.Bunt || b.Stop < 0 || b.Stop > 1000 || b.Pause < 0 || b.Pause > 1000 || b.Speed < 0) throw new InvalidDataException();
            b.From = b.Pos;
            n.State = b;
            return n;
        }

        static int BallNumber(byte b) => b < World.MaxBalls ? b : throw new InvalidDataException();
        static float Number(BinaryReader r) { float v = r.ReadSingle(); if (float.IsNaN(v) || Math.Abs(v) > 1e7f) throw new InvalidDataException(); return v; }
        static Vec Vector(BinaryReader r) => new Vec(Number(r), Number(r));
    }
}
