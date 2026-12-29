using System;
using System.Collections.Generic;

namespace Scheibenkick.Core
{
    /// <summary>The machine that decides: ball, goals and clock. Discs of other players are not placed where they were last
    /// seen, but replayed step by step. So the host's ball does the same as the ball its owner has seen.</summary>
    public sealed class Host
    {
        /// <summary>Steps of one disc that have arrived but are not played yet. They even out delays that vary.</summary>
        sealed class Tape
        {
            public Body Body;
            public readonly Queue<Move> Steps = new Queue<Move>();
            public ushort Newest, Seen;
            public int Idle;                                   // steps in a row without anything to play
            public bool Any, Running;
            public int Spare = int.MaxValue, Watched;          // smallest reserve within the last second
        }

        const int Reserve = 3, Window = 60, Patience = 8;

        public readonly World World;
        public readonly Match Match;
        readonly Dictionary<int, Tape> _tapes = new Dictionary<int, Tape>();
        ushort _seq;

        /// <param name="before">The one it replaces, because a player has joined or a new match starts.</param>
        public Host(Params p, FieldKind kind, Host before = null) { World = new World(p, kind); Match = new Match(p); if (before != null) { _seq = before._seq; Match.Round = (byte)(before.Match.Round + 1); } }

        /// <param name="here">true: controlled on this machine</param>
        public Body Add(int id, int team, bool here)
        {
            var b = new Body { Id = id, Team = team, Live = here };
            int mates = 0; foreach (var o in World.Bodies) if (o.Team == team) mates++;
            b.Pos = World.Field.SpawnOf(team, mates);
            World.Bodies.Add(b);
            if (!here) _tapes[id] = new Tape { Body = b };
            return b;
        }

        /// <summary>A player has left, the game goes on with a bot in his place. From now on this machine controls the disc.</summary>
        public void TakeOver(int id)
        {
            if (!_tapes.TryGetValue(id, out var t)) return;
            _tapes.Remove(id);
            t.Body.Live = true; t.Body.In = new Input(); t.Body.Armed = t.Body.Fired = false;
        }

        public void Remove(int id) { World.Bodies.RemoveAll(b => b.Id == id); _tapes.Remove(id); }

        /// <summary>Number of the substitute. It is no player of the game and gets no points.</summary>
        public const int Substitute = -1;

        /// <summary>Gives the smaller team a substitute, or takes it away again. Returns true if something has changed.</summary>
        public bool FillUp()
        {
            var size = new int[2]; Body sub = null;
            foreach (var b in World.Bodies) if (b.Id == Substitute) sub = b; else size[b.Team]++;
            int team = size[0] == size[1] || World.P[P.FillBot] < 0.5f || World.Bodies.Count == 0 ? -1 : size[0] < size[1] ? 0 : 1;
            if (team == (sub == null ? -1 : sub.Team)) return false;
            if (sub != null) Remove(Substitute);
            if (team >= 0) Add(Substitute, team, true);
            return true;
        }

        public void Receive(Moves m)
        {
            // Steps from before the last kickoff do not count any more: the disc has been put back since.
            if (m.Round != Match.Round || !_tapes.TryGetValue(m.Id, out var t)) return;
            for (int i = 0; i < m.Steps.Length; i++)
            {
                ushort no = (ushort)(m.Last - (m.Steps.Length - 1 - i));
                if (t.Any && (short)(no - t.Newest) <= 0) continue;
                t.Steps.Enqueue(m.Steps[i]); t.Newest = no; t.Any = true;
            }
            while (t.Steps.Count > 40) t.Steps.Dequeue();
        }

        public void Step()
        {
            foreach (var t in _tapes.Values) Play(t);
            byte round = Match.Round;
            Match.Step(World);
            if (Match.Round == round) return;
            if (FillUp()) Match.Place(World);
            foreach (var t in _tapes.Values) { t.Steps.Clear(); t.Any = t.Running = false; t.Spare = int.MaxValue; t.Watched = 0; }
        }

        void Play(Tape t)
        {
            var b = t.Body; b.Fired = false;
            t.Running |= t.Steps.Count >= Reserve;
            if (!t.Running || t.Steps.Count == 0)         // late: for a moment the disc goes on with what it did last, then it rolls out
            {
                t.Spare = 0;
                if (++t.Idle > Patience) { b.In = new Input(); b.Armed = false; }
                return;
            }
            t.Idle = 0;

            int take = 1; t.Spare = Math.Min(t.Spare, t.Steps.Count - 1);
            if (++t.Watched >= Window) { if (t.Spare > 2) take = 2; t.Watched = 0; t.Spare = int.MaxValue; }       // more reserve than needed
            if (t.Steps.Count > 20) take = 2;
            for (; take > 0 && t.Steps.Count > 0; take--)
            {
                var m = t.Steps.Dequeue();
                b.Pos = m.Pos; b.Vel = m.Vel; b.In.Dir = m.Dir; b.Armed = m.Armed; b.Fired |= m.Fired;
            }
            t.Seen = (ushort)(t.Newest - t.Steps.Count);
        }

        /// <summary>For the log: how many steps of each other player are waiting.</summary>
        public string Reserves() { var l = new List<string>(); foreach (var t in _tapes) l.Add(t.Key + "=" + t.Value.Steps.Count); return string.Join(" ", l); }

        public Snapshot Snapshot()
        {
            var s = new Snapshot
            {
                Seq = ++_seq, Phase = Match.Phase, Round = Match.Round, ScoreA = (byte)Math.Min(Match.Score[0], 255), ScoreB = (byte)Math.Min(Match.Score[1], 255), Overtime = Match.Overtime,
                Team = (sbyte)Match.Team, Barrier = (sbyte)World.Barrier, Left = Math.Max(0, Match.Left), Ball = World.Ball, Discs = new DiscState[World.Bodies.Count]
            };
            for (int i = 0; i < s.Discs.Length; i++)
            {
                var b = World.Bodies[i];
                s.Discs[i] = new DiscState { Id = (short)b.Id, Team = (byte)b.Team, Kicks = b.Kicks, Dir = b.In.Dir, Armed = b.Armed, Pos = b.Pos, Vel = b.Vel, Seen = _tapes.TryGetValue(b.Id, out var t) ? t.Seen : (ushort)0 };
            }
            return s;
        }
    }
}
