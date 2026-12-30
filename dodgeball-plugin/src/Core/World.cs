using System;
using System.Collections.Generic;
using System.Linq;

namespace Dodgeball.Core
{
    public enum What : byte { Launched, Targeted, Blasted, Deflected, Bounced, Out, Gone }

    /// <summary>Something that happened, for picture and sound. Everything happens at once on the machine of the player it concerns.</summary>
    public struct Happened { public What Kind; public int Ball; public short Player, By; public Vec3 Pos, Dir; public float Speed; public int Deflections; }

    public sealed class Slot
    {
        public short Id;
        public bool Mine, Pad, Alive = true;    // Mine: played on this machine. Pad: controller, more time to steer
        public Vec3 Feet, Aim = new Vec3(1, 0, 0);
        public Blaster Blaster;
        public int Lag;                         // host: steps to this player's machine and back
        internal bool Measured;
        internal int LastDeflect = -1000;
    }

    public sealed class Ball
    {
        public bool Active;
        public bool Live;                       // this machine decides about the rocket right now, on all others it is only a picture
        public ushort Leg;
        public Rocket R;
        public float Rate = 1;                  // speed of the picture
        internal float Part;                    // part of a step the picture is ahead of R
        internal Vec3 Error;                    // fades out, so that corrections do not jump
        internal int Age;
        internal bool Turned;                   // deflected, but not yet released
        internal bool Waiting;                  // released here, the host has not answered yet
        internal bool Held;                     // the picture has arrived, the news has not
        internal short Owner = -1;              // host: whose machine decides
        internal Vec3 TurnedAt;                 // host: where it was deflected
        internal int Silent;                    // host: steps without a sign of life from there

        /// <summary>Where the rocket is drawn.</summary>
        public Vec3 Shown => R.Pos + R.Dir * (R.Speed * Tuning.Tick * Part) + Error;
    }

    /// <summary>
    /// The same class runs on every machine. The machine of the hunted player computes the rocket against his exact position and decides at once about
    /// deflection and hit, so his window is the same at every ping. The host checks this, chooses the next target and tells everyone. All others
    /// see the rocket slightly slower, just enough to bridge the time until the news arrives. Knows nothing about Unity or the game's network;
    /// the positions of all players come from outside.
    /// </summary>
    public sealed class World
    {
        public const int MaxBalls = 2;
        const int WhereEvery = 6, PingEvery = 30, Patience = Tuning.Rate;
        const float Slack = 3;                  // the host knows other players only with a delay

        public readonly bool Host;
        public readonly Tuning T;
        public readonly Arena Arena;
        public readonly List<Slot> Slots = new List<Slot>();
        public readonly Ball[] Balls = new Ball[MaxBalls];
        public readonly Queue<Happened> Events = new Queue<Happened>();

        /// data, reliable. Client: to the host. Host: to everyone.
        public Action<byte[], bool> Send = (d, r) => { };

        readonly byte _round;
        readonly Random _random;
        int _step;

        /// <summary>A new world for every round, messages of the round before are ignored.</summary>
        public World(bool host, byte round, Tuning t, Arena arena, int seed)
        {
            Host = host; _round = round; T = t; Arena = arena; _random = new Random(seed);
            for (int i = 0; i < MaxBalls; i++) Balls[i] = new Ball();
        }

        public Slot this[int id] { get { foreach (var s in Slots) if (s.Id == id) return s; return null; } }

        public Slot Add(short id, bool mine, Vec3 feet) { var s = new Slot { Id = id, Mine = mine, Feet = feet }; Slots.Add(s); return s; }

        /// <summary>A player has left the game. To be called on every machine.</summary>
        public void Remove(Slot s)
        {
            if (s == null || !Slots.Remove(s) || !Host) return;
            foreach (var b in Balls) if (b.Active && b.Owner == s.Id) Orphaned(b);
        }

        /// <summary>Host: a new rocket for a random living player, if possible one who is not hunted yet. hold: steps it waits before it flies.</summary>
        public bool Launch(int ball, Vec3 pos, int headStart = 0, int hold = 0)
        {
            var b = Balls[ball];
            var living = Slots.Where(s => s.Alive).ToList();
            if (!Host || b.Active || living.Count < 2) return false;
            var free = living.Where(s => !Hunted(b).Contains(s.Id)).ToList();
            var target = (free.Count > 0 ? free : living)[_random.Next(free.Count > 0 ? free.Count : living.Count)];
            var r = Flight.Spawn(pos, target.Id, target.Feet, T, headStart); r.Hold = hold;
            NewLeg(b, r);
            return true;
        }

        /// <summary>Host: the round is over, all rockets disappear.</summary>
        public void Stop()
        {
            foreach (var b in Balls) if (Host && b.Active) { var r = b.R; r.Target = -1; NewLeg(b, r); }
        }

        // ---------------------------------------------------------------- one step

        /// <summary>Set Feet and Aim of all players before. press: did this own player press right now?</summary>
        public void Step(Func<Slot, bool> press)
        {
            _step++;
            foreach (var s in Slots)
            {
                if (!s.Mine || !s.Alive) continue;
                s.Blaster.Step();
                if (press(s) && s.Blaster.Fire(T)) Blast(s);
            }
            foreach (var b in Balls)
            {
                if (!b.Active) continue;
                if (b.Live) StepLive(b); else StepPicture(b);
                b.Error *= 0.85f;
            }
            if (!Host) return;
            if (_step % PingEvery == 1) Send(Wire.Write(new Note { Kind = Msg.Ping, Round = _round, Age = (ushort)_step }), false);
            foreach (var b in Balls) Watch(b);
        }

        void Blast(Slot s)
        {
            Tell(new Note { Kind = Msg.Blast, Player = s.Id }, false);
            Happen(What.Blasted, null, s.Id);
            foreach (var b in Balls)
            {
                if (!b.Active || !b.Live || !Flight.Turn(ref b.R, s.Id, s.Feet, s.Aim, s.Pad, T)) continue;
                b.Turned = true;
                Happen(What.Deflected, b, s.Id);
                Tell(About(Msg.Deflect, b, s.Id), true);
            }
        }

        /// The rocket hunts or has just been deflected by a player of this machine.
        void StepLive(Ball b)
        {
            var target = this[b.R.Target];
            if (!b.Turned && (target == null || !target.Alive)) { b.Live = false; return; }      // the other rocket was faster, the host will say how it goes on
            b.Age++;
            switch (Flight.Step(ref b.R, target?.Feet ?? new Vec3(), Arena, T))
            {
                case Flew.Bounced: Happen(What.Bounced, b, b.R.Target); break;
                case Flew.NeedsAim: Release(b); return;
                case Flew.Hit:
                    b.Live = b.Active = false;
                    target.Alive = false;
                    Happen(What.Out, b, target.Id);
                    Tell(About(Msg.Struck, b, target.Id), true);
                    return;
            }
            if (!b.Turned && b.Age % WhereEvery == 0) Tell(About(Msg.Where, b, target.Id), false);
        }

        void Release(Ball b)
        {
            var by = this[b.R.By];
            var n = About(Msg.Release, b, b.R.By);
            if (by != null) n.R.Dir = by.Aim.NormalizedOr(b.R.Dir);
            b.Live = false;
            if (!Host)
            {
                // Do not wait for the answer: the same formula nearly always finds the same target.
                Flight.Release(ref b.R, n.R.Dir, Next(b, b.R.Pos, n.R.Dir), T);
                b.Waiting = true; b.Turned = false; b.Age = 0; b.Part = 0; b.Rate = 1;
            }
            Tell(n, true);
        }

        void StepPicture(Ball b)
        {
            if (b.Held) return;
            var feet = this[b.R.Target]?.Feet ?? new Vec3();
            for (b.Part += b.Rate; b.Part >= 1; b.Part--)
            {
                var before = b.R;
                var flew = Flight.Step(ref b.R, feet, Arena, T);
                if (flew == Flew.Hit) { b.R = before; b.Held = true; b.Part = 0; return; }        // only his own machine knows whether it really hit
                if (flew == Flew.Bounced) Happen(What.Bounced, b, b.R.Target);
                b.Age++;
            }
        }

        // ---------------------------------------------------------------- picture on the machines that do not decide

        /// So slow that the picture arrives together with the news. "real": steps until the news can be here.
        void Pace(Ball b, int real)
            => b.Rate = Math.Max(0.25f, Math.Min(1.25f, StepsToGo(b.R) / (float)Math.Max(1, real)));

        int StepsToGo(Rocket r) => r.Target < 0 ? 1 : Flight.Predict(r, this[r.Target]?.Feet ?? new Vec3(), Arena, T);

        /// Changes the picture without a jump.
        void Redraw(Ball b, Action change)
        {
            var shown = b.Shown;
            b.Error = new Vec3();
            change();
            b.Error = shown - b.Shown;
        }

        /// The owner reports where the rocket really was. That is old by now, so compute from there to where the picture is.
        void Correct(Ball b, Note n) => Redraw(b, () =>
        {
            int ahead = Math.Max(0, Math.Min(40, b.Age - n.Age));
            var feet = this[n.R.Target]?.Feet ?? new Vec3();
            int real = StepsToGo(n.R);
            b.R = n.R; b.Age = n.Age; b.Held = false;
            if (ahead == 0) b.Part = 0;
            for (; ahead > 0; ahead--)
            {
                var before = b.R;
                if (Flight.Step(ref b.R, feet, Arena, T) == Flew.Hit) { b.R = before; b.Held = true; b.Part = 0; break; }
                b.Age++;
            }
            Pace(b, real);
        });

        void ShowTurn(Ball b, Note n)
        {
            var shown = b.Shown;
            Redraw(b, () => { b.R = n.R; b.Part = 0; b.Rate = 1; b.Held = false; });
            b.Turned = true;
            Happen(What.Deflected, b, n.Player, shown);
        }

        // ---------------------------------------------------------------- messages

        Note About(Msg kind, Ball b, short player) => new Note { Kind = kind, Ball = (byte)Array.IndexOf(Balls, b), Leg = b.Leg, Age = (ushort)Math.Min(b.Age, ushort.MaxValue), Player = player, R = b.R };

        /// From the machine that decides to the host. If that is the host himself, without a detour.
        void Tell(Note n, bool reliable)
        {
            n.Round = _round;
            if (Host) Judge(n, true); else Send(Wire.Write(n), reliable);
        }

        void Broadcast(Note n, bool reliable) { n.Round = _round; Send(Wire.Write(n), reliable); }

        /// <summary>owns: does the sender own this player? Nobody may speak for others, except the host.</summary>
        public void Receive(byte[] d, Func<Slot, bool> owns)
        {
            if (!Wire.TryRead(d, out var n) || n.Round != _round) return;
            if (!Host) { Obey(n); return; }
            if (n.Kind == Msg.Pong) { Measure(n, owns); return; }
            var s = this[n.Player];
            if (s != null && !s.Mine && owns(s)) Judge(n, false);
        }

        void Obey(Note n)
        {
            var b = Balls[n.Ball]; var s = this[n.Player];
            switch (n.Kind)
            {
                case Msg.Ping: n.Kind = Msg.Pong; Tell(n, false); break;
                case Msg.Blast: if (s != null && !s.Mine) Happen(What.Blasted, null, s.Id); break;
                case Msg.Deflect: if (s != null && !s.Mine && b.Active && n.Leg == b.Leg && !b.Turned) ShowTurn(b, n); break;
                case Msg.Where: if (b.Active && !b.Live && !b.Turned && !b.Waiting && n.Leg == b.Leg && s != null && !s.Mine) Correct(b, n); break;
                case Msg.Leg: if ((short)(n.Leg - b.Leg) > 0) Begin(b, n); break;
                case Msg.Out: if (s != null) Out(b, s, n.R); break;
            }
        }

        void Measure(Note n, Func<Slot, bool> owns)
        {
            int lag = (ushort)(_step - n.Age);
            if (lag > 2 * Tuning.Rate) return;
            foreach (var s in Slots)
                if (!s.Mine && owns(s)) { s.Lag = s.Measured ? (int)Math.Round(s.Lag * 0.75f + lag * 0.25f) : lag; s.Measured = true; }
        }

        /// A new leg, on every machine.
        void Begin(Ball b, Note n)
        {
            var target = this[n.R.Target];
            bool guessed = b.Active && b.Waiting && n.R.By == b.R.By;
            bool fresh = !b.Active;
            b.Leg = n.Leg; b.Turned = b.Waiting = false;
            if (target == null) { if (b.Active) Happen(What.Gone, b, -1); b.Active = b.Live = false; return; }
            int real = StepsToGo(n.R) + n.Lag;

            void Change()
            {
                if (guessed) b.R.Target = n.R.Target;                  // the picture is already on its way, no way back
                else { b.R = n.R; b.Age = 0; b.Part = 0; }
                b.Held = false;
            }
            if (fresh) { b.Active = true; Change(); b.Error = new Vec3(); } else Redraw(b, Change);

            b.Live = target.Mine && target.Alive;
            if (b.Live) { b.Rate = 1; b.Part = 0; } else Pace(b, real);
            if (n.R.By < 0 && fresh) Happen(What.Launched, b, target.Id);
            Happen(What.Targeted, b, target.Id);
        }

        void Out(Ball b, Slot s, Rocket r)
        {
            bool known = !s.Alive;                                     // decided on this machine, already reported
            s.Alive = false;
            if (!known) { var at = b.Active ? b.Shown : r.Pos; b.R = r; Happen(What.Out, b, s.Id, at); }
            b.Active = b.Live = false;
        }

        // ---------------------------------------------------------------- referee, host only

        void Judge(Note n, bool own)
        {
            var b = Balls[n.Ball]; var s = this[n.Player];
            if (n.Kind == Msg.Blast) { Broadcast(n, false); if (!own) Happen(What.Blasted, null, s.Id); return; }
            if (b.Owner != n.Player || n.Leg != b.Leg || !(b.Active || own)) return;
            switch (n.Kind)
            {
                case Msg.Where:
                    if (!own && (b.Turned || n.R.Target != n.Player)) return;
                    b.Silent = 0;
                    if (!own) { n.R.Deflections = b.R.Deflections; n.R.By = b.R.By; n.R.Speed = Math.Min(n.R.Speed, T.MaxSpeed); Correct(b, n); }
                    Broadcast(n, false);
                    break;

                case Msg.Deflect:
                    if (!own)
                    {
                        if (b.Turned || !s.Alive || !Believable(s, n.R)) return;
                        s.LastDeflect = _step;
                        n.R.Speed = b.R.Speed; n.R.Deflections = b.R.Deflections; n.R.By = s.Id; n.R.Target = -1; n.R.Idle = 0;
                        b.Silent = 0; b.TurnedAt = n.R.Pos;
                        ShowTurn(b, n);
                    }
                    Broadcast(n, true);
                    break;

                case Msg.Release:
                    if (!own && (!b.Turned || (n.R.Pos - b.TurnedAt).Length > b.R.Speed * (T.SteerTimePad + 2 * Tuning.Tick) || !Arena.Inside(n.R.Pos, 0.1f))) return;
                    Throw(b, n.R.Pos, n.R.Dir);
                    break;

                case Msg.Struck:
                    if (!own && (b.Turned || !s.Alive)) return;
                    Kill(b, s);
                    break;
            }
        }

        /// Only rough: near enough, inside the hall, and not again within the pause. Two rockets may be turned by the same press.
        bool Believable(Slot s, Rocket r)
        {
            int since = _step - s.LastDeflect;
            var eye = s.Feet + new Vec3(0, T.EyeHeight, 0);
            return (r.Pos - eye).Length <= 2 * T.DeflectRadius + Slack && Arena.Inside(r.Pos, 0.1f) && (since <= 6 || since >= Tuning.Steps(T.Cooldown) - 12) && r.Steer <= Tuning.Steps(T.SteerTimePad);
        }

        ICollection<short> Hunted(Ball except) => Balls.Where(o => o != except && o.Active && o.R.Target >= 0).Select(o => o.R.Target).ToList();

        short Next(Ball b, Vec3 pos, Vec3 aim) => Pick(b, b.R.By, pos, aim, _random);

        short Pick(Ball b, short thrower, Vec3 pos, Vec3 aim, Random random)
            => Targeting.Pick(pos, aim, thrower, Slots.Where(s => s.Alive).Select(s => new Candidate { Id = s.Id, Feet = s.Feet }).ToList(), Hunted(b), random, T);

        /// <summary>Whom this rocket would hunt if this player released it now. Luck only decides between equals, so this is nearly always right.</summary>
        public short Likely(Ball b, Slot by) => Pick(b, by.Id, Flight.Eye(by.Feet, T), by.Aim, null);

        void Throw(Ball b, Vec3 pos, Vec3 aim)
        {
            var r = b.R; r.Pos = pos;
            Flight.Release(ref r, aim, Next(b, pos, aim), T);
            NewLeg(b, r);
        }

        void NewLeg(Ball b, Rocket r)
        {
            var target = this[r.Target];
            var n = new Note { Kind = Msg.Leg, Ball = (byte)Array.IndexOf(Balls, b), Leg = (ushort)(b.Leg + 1), Player = r.Target, Lag = (byte)Math.Min(255, target == null || target.Mine ? 0 : target.Lag), R = r };
            b.Owner = r.Target; b.Silent = 0;
            Broadcast(n, true);
            Begin(b, n);
        }

        void Kill(Ball b, Slot s)
        {
            Broadcast(About(Msg.Out, b, s.Id), true);
            Out(b, s, b.R);
            foreach (var o in Balls) if (o.Active && o.Owner == s.Id && !o.Turned) Orphaned(o);
        }

        /// The owner is dead or gone: release for him what he has already deflected, otherwise look for somebody else.
        void Orphaned(Ball b)
        {
            if (b.Turned) { Throw(b, b.R.Pos, b.R.Dir); return; }
            var r = b.R; r.Target = Next(b, r.Pos, r.Dir);
            NewLeg(b, r);
        }

        /// Whoever does not answer for too long counts as hit. Otherwise a rocket would be lost with him.
        void Watch(Ball b)
        {
            var s = this[b.Owner];
            if (!b.Active || s == null || s.Mine || ++b.Silent <= Patience + 2 * s.Lag) return;
            if (b.Turned) Orphaned(b); else Kill(b, s);
        }

        void Happen(What kind, Ball b, short player, Vec3? at = null)
            => Events.Enqueue(new Happened { Kind = kind, Ball = b == null ? -1 : Array.IndexOf(Balls, b), Player = player, By = b?.R.By ?? -1, Pos = at ?? b?.Shown ?? new Vec3(), Dir = b?.R.Dir ?? new Vec3(), Speed = b?.R.Speed ?? 0, Deflections = b?.R.Deflections ?? 0 });
    }
}
