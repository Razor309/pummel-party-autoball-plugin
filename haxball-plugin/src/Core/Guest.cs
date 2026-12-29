using System;
using System.Collections.Generic;

namespace Scheibenkick.Core
{
    /// <summary>Every other machine. It moves its own discs at once. The ball comes from the host, but that ball does not know
    /// the last own steps yet. So they are played once more on top of it, and the ball sticks to the own disc.</summary>
    public sealed class Guest
    {
        const int Memory = 64, Resend = 8;
        const float BlendPerSecond = 12f, SnapDistance = 120f;

        sealed class Mine { public Body Body; public readonly Move[] Past = new Move[Memory]; public Move Now; public byte Kicks; }

        public readonly World World;
        public Phase Phase => Last == null ? Phase.Waiting : Last.Phase;
        /// <summary>Newest state of the host: score, clock, phase.</summary>
        public Snapshot Last;

        readonly HashSet<int> _ownIds = new HashSet<int>();
        readonly Dictionary<int, Mine> _mine = new Dictionary<int, Mine>();
        readonly Dictionary<int, Vec> _error = new Dictionary<int, Vec>();      // of the discs, how far the picture is still off
        readonly int _ahead;
        Vec _ballError;
        ushort _step, _start;                   // newest own step, and the one before the first of this round
        int _age;                               // steps since the state of the host

        float _worst;
        /// <summary>For the log: own steps played once more at the last state, and the largest correction of the ball since the last call.</summary>
        public int Replayed { get; private set; }
        public float TakeCorrection() { float w = _worst; _worst = 0; return w; }

        public Guest(Params p, FieldKind kind) { World = new World(p, kind); _ahead = (int)Math.Round(p[P.Ahead] * 0.06f); }

        /// <summary>Own steps since the last kickoff.</summary>
        int Played => (ushort)(_step - _start);

        Body Find(int id) { foreach (var b in World.Bodies) if (b.Id == id) return b; return null; }

        /// <summary>A disc that is controlled on this machine. Null as long as the host does not know it.</summary>
        public Body Own(int id)
        {
            _ownIds.Add(id);
            if (_mine.TryGetValue(id, out var m)) return m.Body;
            var b = Find(id);
            if (b == null) return null;
            b.Live = true; _mine[id] = new Mine { Body = b }; _start = _step; _error.Remove(id);
            return b;
        }

        public Vec ShownBall => World.Ball.Pos + _ballError;
        public Vec Shown(Body b) => _error.TryGetValue(b.Id, out var e) ? b.Pos + e : b.Pos;

        public void Receive(Snapshot s)
        {
            if (Last != null && (short)(s.Seq - Last.Seq) <= 0) return;         // old or twice
            bool fresh = Last == null || Last.Round != s.Round;
            Last = s;
            Vec ball = ShownBall; var shown = new Dictionary<int, Vec>();
            foreach (var b in World.Bodies) shown[b.Id] = Shown(b);

            World.Bodies.RemoveAll(b => { bool gone = true; foreach (var d in s.Discs) gone &= d.Id != b.Id; if (gone) { _mine.Remove(b.Id); _error.Remove(b.Id); } return gone; });
            int again = int.MaxValue;
            foreach (var d in s.Discs)
            {
                var b = Find(d.Id);
                if (b == null) World.Bodies.Add(b = new Body { Id = d.Id, Live = false, Pos = d.Pos });
                b.Team = d.Team;
                if (_ownIds.Contains(d.Id)) Own(d.Id);
                if (_mine.ContainsKey(d.Id))
                {
                    again = Math.Min(again, Math.Max(0, (int)(short)(_step - d.Seen)));
                    if (fresh) { b.Pos = d.Pos; b.Vel = new Vec(); b.Armed = b.Fired = false; }
                }
                else { b.Pos = d.Pos; b.Vel = d.Vel; b.In.Dir = d.Dir; b.Armed = d.Armed; b.Kicks = d.Kicks; b.Fired = false; }
            }
            World.Ball = s.Ball; World.Barrier = s.Barrier; _age = 0;
            if (fresh) { _start = _step; _ballError = new Vec(); _error.Clear(); return; }

            Again(again == int.MaxValue ? 0 : again);
            _ballError = Glide(ball - World.Ball.Pos); _worst = Math.Max(_worst, _ballError.Length);
            foreach (var b in World.Bodies) if (!_mine.ContainsKey(b.Id) && shown.TryGetValue(b.Id, out var at)) _error[b.Id] = Glide(at - b.Pos);
        }

        static Vec Glide(Vec e) => e.Length > SnapDistance ? new Vec() : e;

        /// <summary>Plays the newest own steps once more, on top of the state of the host.</summary>
        void Again(int steps)
        {
            steps = Math.Min(steps, Math.Min(Memory - 1, Played));
            Replayed = steps;
            if (steps == 0) return;
            foreach (var m in _mine.Values)
            {
                var b = m.Body; b.Live = false;
                m.Now = new Move { Pos = b.Pos, Vel = b.Vel, Dir = b.In.Dir, Armed = b.Armed, Fired = b.Fired }; m.Kicks = b.Kicks;
            }
            for (int i = steps - 1; i >= 0; i--)
            {
                foreach (var m in _mine.Values)
                    Put(m.Body, m.Past[(ushort)(_step - i) % Memory]);
                Forward();
            }
            foreach (var m in _mine.Values) { Put(m.Body, m.Now); m.Body.Kicks = m.Kicks; m.Body.Live = true; }
        }

        static void Put(Body b, Move q) { b.Pos = q.Pos; b.Vel = q.Vel; b.In.Dir = q.Dir; b.Armed = q.Armed; b.Fired = q.Fired; }

        void Forward()
        {
            // Nobody knows what the others do now. For a moment they are expected to go on, then to roll out.
            _age++;
            foreach (var b in World.Bodies) if (!_mine.ContainsKey(b.Id)) { b.Fired = false; if (_age > _ahead) b.In.Dir = 0; }
            World.Step();
        }

        /// <summary>One step on this machine. The input of the own discs has been set before.</summary>
        public void Step()
        {
            if (Phase == Phase.Waiting) return;
            _step++;
            foreach (var m in _mine.Values) m.Past[_step % Memory] = new Move { Pos = m.Body.Pos, Vel = m.Body.Vel };
            Forward();
            foreach (var m in _mine.Values)
            {
                ref var q = ref m.Past[_step % Memory]; var b = m.Body;
                q.Dir = b.In.Dir; q.Fired = b.Fired; q.Armed = b.Armed || b.Fired;
            }
            float keep = (float)Math.Exp(-BlendPerSecond * World.StepTime);
            _ballError *= keep;
            foreach (var b in World.Bodies) if (_error.TryGetValue(b.Id, out var e)) _error[b.Id] = e * keep;
        }

        /// <summary>The newest own steps, to be sent to the host.</summary>
        public void Moves(List<Moves> into)
        {
            into.Clear(); int n = Math.Min(Resend, Played);
            if (n == 0 || Last == null) return;
            foreach (var m in _mine)
            {
                var steps = new Move[n];
                for (int i = 0; i < n; i++) steps[i] = m.Value.Past[(ushort)(_step - n + 1 + i) % Memory];
                into.Add(new Moves { Id = (short)m.Key, Round = Last.Round, Last = _step, Steps = steps });
            }
        }
    }
}
