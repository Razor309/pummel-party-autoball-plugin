using System;
using System.Collections.Generic;
using System.IO;

namespace Farbflucht.Core
{
    public enum Msg : byte { Setup = 1, Hello = 2, Snapshot = 3, Reports = 4 }

    /// <summary>One figure as its own machine sees it.</summary>
    public struct Report
    {
        public short Id;
        public int Tick, GoalTick;                   // steps since GO; GoalTick -1 = has not touched the trophy
        public bool Alive, Grounded;
        public double X, Y, Vx, Vy, GoalX;
        public sbyte Face; public Slap Slap; public byte SlapStep, SlapNo, Stun, HitNo, HitHow;

        public static Report Of(short id, in Runner r) => new Report
        {
            Id = id, Alive = r.Alive, Grounded = r.Grounded, X = r.X, Y = r.Y, Vx = r.Vx, Vy = r.Vy,
            Face = r.Face, Slap = r.Slap, SlapStep = r.SlapStep, SlapNo = r.SlapNo, Stun = r.Stun, HitNo = r.HitNo, HitHow = r.HitHow,
        };

        /// All but the hits: only the host counts those.
        public void To(ref Runner r)
        {
            r.Alive = Alive; r.Grounded = Grounded; r.X = X; r.Y = Y; r.Vx = Vx; r.Vy = Vy;
            r.Face = Face; r.Slap = Slap; r.SlapStep = SlapStep; r.SlapNo = SlapNo; r.Stun = Stun;
        }
    }

    /// <summary>The whole race as the host sees it. Complete each time, so a lost message costs nothing.</summary>
    public sealed class Snap
    {
        public byte Game, Round; public ushort Seq; public Phase Phase; public Ending Ending;
        public int Tick, Winner; public double Wait, Left;
        public readonly List<Report> Figures = new List<Report>();
    }

    /// <summary>Message format. Everything that comes in is checked: a broken message is dropped, never trusted.</summary>
    public static class Wire
    {
        /// <summary>Raise on every change of format, course or rules. Different versions do not play together.</summary>
        public const byte Version = 3;
        const int FigureSize = 2 + 1 + 16 + 5;

        public static byte[] Setup(byte game, Params p, IList<short> ids) => Write(Msg.Setup, w =>
        {
            w.Write(game); w.Write((byte)ids.Count); foreach (short id in ids) w.Write(id);
            for (int i = 0; i < (int)P.Count; i++) w.Write(p[(P)i]);
        });

        public static bool TrySetup(byte[] d, out byte game, out Params p, out short[] ids)
        {
            game = 0; p = null; ids = null;
            if (!Is(d, Msg.Setup) || d.Length < 4 || d[3] < 1 || d[3] > Track.Boxes || d.Length != 4 + 2 * d[3] + 8 * (int)P.Count) return false;
            using (var r = Reader(d))
            {
                game = r.ReadByte(); ids = new short[r.ReadByte()]; for (int i = 0; i < ids.Length; i++) ids[i] = r.ReadInt16();
                p = new Params(); for (int i = 0; i < (int)P.Count; i++) p[(P)i] = r.ReadDouble();
                p.Sanitize();
            }
            return true;
        }

        public static byte[] Hello() => Write(Msg.Hello, w => { });

        public static byte[] Snapshot(Snap s) => Write(Msg.Snapshot, w =>
        {
            w.Write(s.Game); w.Write(s.Seq); w.Write(s.Round); w.Write((byte)s.Phase); w.Write((byte)s.Ending); w.Write((ushort)s.Tick); w.Write((sbyte)s.Winner);
            w.Write((float)s.Wait); w.Write((float)s.Left); w.Write((byte)s.Figures.Count);
            foreach (var f in s.Figures) Figure(w, f);
        });
        const int SnapHead = 2 + 1 + 2 + 3 + 2 + 1 + 8 + 1;

        public static bool TrySnapshot(byte[] d, Snap s)
        {
            s.Figures.Clear();
            if (!Is(d, Msg.Snapshot) || d.Length < SnapHead || d[SnapHead - 1] > Track.Boxes || d.Length != SnapHead + d[SnapHead - 1] * FigureSize) return false;
            using (var r = Reader(d))
            {
                s.Game = r.ReadByte(); s.Seq = r.ReadUInt16(); s.Round = r.ReadByte(); s.Phase = (Phase)r.ReadByte(); s.Ending = (Ending)r.ReadByte(); s.Tick = r.ReadUInt16(); s.Winner = r.ReadSByte();
                s.Wait = r.ReadSingle(); s.Left = r.ReadSingle(); int n = r.ReadByte();
                if (s.Phase > Phase.Over || s.Ending > Ending.TimeUp || s.Round < 1 || s.Winner < -1 || s.Winner >= n || !Sane(s.Wait) || !Sane(s.Left) || s.Left < 0) return false;
                for (int i = 0; i < n; i++) { if (!TryFigure(r, out var f)) { s.Figures.Clear(); return false; } f.Tick = s.Tick; f.GoalTick = -1; s.Figures.Add(f); }
            }
            return true;
        }

        public static byte[] Reports(byte game, int round, List<Report> list) => Write(Msg.Reports, w =>
        {
            w.Write(game); w.Write((byte)round); w.Write((byte)list.Count);
            foreach (var f in list) { Figure(w, f); w.Write((ushort)f.Tick); w.Write((short)f.GoalTick); w.Write((float)f.GoalX); }
        });

        public static bool TryReports(byte[] d, out byte game, out int round, List<Report> list)
        {
            game = 0; round = 0; list.Clear();
            if (!Is(d, Msg.Reports) || d.Length < 5 || d[4] > Track.Boxes || d.Length != 5 + d[4] * (FigureSize + 8)) return false;
            using (var r = Reader(d))
            {
                game = r.ReadByte(); round = r.ReadByte();
                for (int n = r.ReadByte(); n > 0; n--)
                {
                    bool ok = TryFigure(r, out var f); f.Tick = r.ReadUInt16(); f.GoalTick = r.ReadInt16(); f.GoalX = r.ReadSingle();
                    if (!ok || f.GoalTick < -1 || f.GoalTick > f.Tick || !Sane(f.GoalX)) { list.Clear(); return false; }
                    list.Add(f);
                }
            }
            return true;
        }

        public static bool ReadHeader(byte[] d, out Msg type, out byte version)
        {
            type = 0; version = 0;
            if (d == null || d.Length < 2) return false;
            type = (Msg)d[0]; version = d[1];
            return type >= Msg.Setup && type <= Msg.Reports;
        }

        static void Figure(BinaryWriter w, in Report f)
        {
            w.Write(f.Id); w.Write((byte)((f.Alive ? 1 : 0) | (f.Grounded ? 2 : 0) | (f.Face < 0 ? 4 : 0) | (int)f.Slap << 3));
            w.Write((float)f.X); w.Write((float)f.Y); w.Write((float)f.Vx); w.Write((float)f.Vy);
            w.Write(f.SlapStep); w.Write(f.SlapNo); w.Write(f.Stun); w.Write(f.HitNo); w.Write(f.HitHow);
        }

        static bool TryFigure(BinaryReader r, out Report f)
        {
            f = new Report { Id = r.ReadInt16() }; byte flags = r.ReadByte(); f.Alive = (flags & 1) != 0; f.Grounded = (flags & 2) != 0; f.Face = (sbyte)((flags & 4) != 0 ? -1 : 1); f.Slap = (Slap)(flags >> 3 & 3);
            f.X = r.ReadSingle(); f.Y = r.ReadSingle(); f.Vx = r.ReadSingle(); f.Vy = r.ReadSingle();
            f.SlapStep = r.ReadByte(); f.SlapNo = r.ReadByte(); f.Stun = r.ReadByte(); f.HitNo = r.ReadByte(); f.HitHow = r.ReadByte();
            return Sane(f.X) && Sane(f.Y) && Sane(f.Vx) && Sane(f.Vy);
        }

        static byte[] Write(Msg type, Action<BinaryWriter> body)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms)) { w.Write((byte)type); w.Write(Version); body(w); w.Flush(); return ms.ToArray(); }
        }
        static bool Sane(double v) => v > -1000 && v < 1000;      // false for NaN as well
        static BinaryReader Reader(byte[] d) => new BinaryReader(new MemoryStream(d, 2, d.Length - 2));
        static bool Is(byte[] d, Msg type) => d != null && d.Length >= 2 && d[0] == (byte)type && d[1] == Version;
    }
}
