using System;
using System.Collections.Generic;

namespace SlapParty.Core
{
    /// <summary>Something that happened, for picture and sound.</summary>
    public struct Happened { public ResultKind Kind; public Slot By, Victim; public Vec Pos; public float Damage, Strength; public MoveId Move; }

    public sealed class Slot
    {
        public short Id, Partner = -1;
        public bool Mine, Alive = true;
        public byte Life;                       // counts lives, so late messages from the life before do not matter
        public Character Char = Character.IttleDew;
        public Fighter F;                       // exact for own fighters, the last known state plus prediction for all others
        public Input Last;
        public ushort Seq;
        public int Age;                         // frames since the last message
        internal bool Known;
        internal readonly Vec[] Trail = new Vec[32];
        internal int TrailAt;
        internal readonly Dictionary<short, int> Struck = new Dictionary<short, int>();   // victim -> last swing that was reported
        internal readonly Dictionary<short, int> Judged = new Dictionary<short, int>();   // host: the same for accepted claims
        internal int PummelPause;
    }

    /// <summary>
    /// The same class runs on every machine. Each one computes its own fighters. Who hits sees it at once and reports it;
    /// the host decides about hits, blocks and grabs and tells everyone. Knows nothing about Unity or the game's network.
    /// </summary>
    public sealed class World
    {
        /// Reports against a player on another machine wait this long, because the shield may already be on its way.
        public const int Leniency = 6;
        const int SendEvery = 2;

        public readonly bool Host;
        public readonly Stage Stage = Stage.Default;
        public readonly List<Slot> Slots = new List<Slot>();
        public readonly Queue<Happened> Events = new Queue<Happened>();
        public bool Fighting = true;            // false during countdown and after the round

        /// data, reliable. Client: to the host. Host: to everyone.
        public Action<byte[], bool> Send = (d, r) => { };

        sealed class Waiting { public Claim C; public int At; }
        sealed class Grip { public Slot By, Victim; public int Until; }
        readonly List<Waiting> _waiting = new List<Waiting>();
        readonly List<Grip> _grips = new List<Grip>();
        readonly List<FighterState> _states = new List<FighterState>();
        int _frame;

        public World(bool host) { Host = host; }

        public Slot this[int id] { get { foreach (var s in Slots) if (s.Id == id) return s; return null; } }

        public Slot Add(short id, bool mine, Vec at, int facing)
        {
            var s = new Slot { Id = id, Mine = mine, F = Sim.Spawn(at, facing, false) };
            for (int i = 0; i < s.Trail.Length; i++) s.Trail[i] = at;
            Slots.Add(s);
            return s;
        }

        public void Remove(Slot s) { if (Host) Release(s); Slots.Remove(s); }

        /// <summary>Host: puts a fighter (back) into the game with 0 percent.</summary>
        public void Spawn(Slot s, Vec at, int facing)
            => Publish(new Result { Kind = ResultKind.Spawn, By = s.Id, Victim = s.Id, Life = (byte)(s.Life + 1), Facing = (sbyte)facing, Launch = at });

        // ---------------------------------------------------------------- one frame

        public void Step(Func<Slot, Input> input)
        {
            _frame++;
            foreach (var s in Slots)
            {
                if (!s.Alive) continue;
                if (s.Mine) StepOwn(s, Fighting ? input(s) : new Input()); else Predict(s);
                s.Trail[s.TrailAt = (s.TrailAt + 1) % s.Trail.Length] = s.F.Pos;
            }
            foreach (var s in Slots) if (s.Alive && s.F.State == St.Held) Carry(s);
            if (Fighting) foreach (var s in Slots) if (s.Mine && s.Alive) Strike(s);
            if (Host) Judge();
            if (_frame % SendEvery == 0) SendStates();
        }

        void StepOwn(Slot s, Input i)
        {
            s.Last = i;
            Sim.Step(ref s.F, s.Char, Stage, i);
            if (s.F.State != St.Hold) return;
            if (s.PummelPause > 0) { s.PummelPause--; return; }
            if (this[s.Partner] == null) { s.F.Go(St.Free); return; }

            float x = i.Stick.X, y = i.Stick.Y;
            ClaimKind? what = null;
            if ((s.F.Buffered & (Btn.Light | Btn.Grab)) != 0 && Math.Abs(x) < 0.5f && Math.Abs(y) < 0.5f) { what = ClaimKind.Pummel; s.PummelPause = s.Char[MoveId.Pummel].Total; }
            else if (y > 0.6f) what = ClaimKind.ThrowUp;
            else if (y < -0.6f) what = ClaimKind.ThrowDown;
            else if (Math.Abs(x) > 0.6f) what = Math.Sign(x) == s.F.Facing ? ClaimKind.ThrowForward : ClaimKind.ThrowBack;
            if (what == null || s.F.Frame < 8) return;                 // a stick still pushed from running is no throw yet
            s.F.Buffered = 0;
            if (what != ClaimKind.Pummel) s.PummelPause = 30;          // enough time for the host's answer
            Report(s, new Claim { Kind = what.Value, Victim = s.Partner });
        }

        void Predict(Slot s)
        {
            if (++s.Age > 12) return;                                  // too long without a message: better stand than run away
            if (s.F.Freeze > 0) { s.F.Freeze--; return; }
            if (s.F.Frame < 255) s.F.Frame++;
            if (s.F.State == St.Held) return;
            s.F.Pos += s.F.Vel * Rules.Tick;
        }

        void Carry(Slot s)
        {
            var by = this[s.Partner];
            if (by == null || !by.Alive) { if (s.Mine) s.F.Go(St.Free); return; }
            s.F.Pos = by.F.Pos + new Vec(by.F.Facing * 0.6f * Rules.KH, 0);
            s.F.Facing = (sbyte)-by.F.Facing;
            s.F.Grounded = by.F.Grounded;
        }

        /// Looks what the own fighter touches right now and reports it.
        void Strike(Slot a)
        {
            foreach (var v in Slots)
            {
                if (v == a || !v.Alive || v.F.Untouchable) continue;
                if (a.F.State == St.Grab)
                {
                    if (a.F.Frame < Rules.GrabHit || a.F.Frame > Rules.GrabHitTo || !v.F.CanBeGrabbed || !Reach.Grabs(a.F, v.F.Pos)) continue;
                    if (Once(a.Struck, v.Id, 100000 + a.F.Attack)) { a.F.Attack++; Report(a, new Claim { Kind = ClaimKind.Grab, Victim = v.Id }); }
                    return;
                }
                if (a.F.Move >= MoveId.Pummel) continue;
                int n = Reach.Find(a.F, a.Char, v.F.Pos);
                if (n < 0 || !Once(a.Struck, v.Id, a.F.Attack * 8 + n)) continue;
                var hit = a.Char[a.F.Move].Hits[n];
                Report(a, new Claim { Kind = ClaimKind.Hit, Victim = v.Id, HitIndex = (byte)n });
                a.F.Freeze = (short)Math.Max(a.F.Freeze, Rules.Freeze(hit, v.F.Percent));       // felt at once, without waiting for the host
            }
        }

        static bool Once(Dictionary<short, int> done, short victim, int swing)
        {
            if (done.TryGetValue(victim, out int last) && last == swing) return false;
            done[victim] = swing;
            return true;
        }

        void Report(Slot a, Claim c)
        {
            c.By = a.Id; c.Life = a.Life; c.Attack = a.F.Attack; c.Charge = (byte)a.F.ChargeFrames; c.Move = a.F.Move; c.Facing = a.F.Facing; c.Pos = a.F.Pos;
            if (Host) Accept(c); else Send(Wire.Claim(c), true);
        }

        void SendStates()
        {
            _states.Clear();
            foreach (var s in Slots)
                if (s.Alive && (Host || s.Mine))
                {
                    if (s.Mine) s.Seq++;
                    _states.Add(new FighterState { Id = s.Id, Life = s.Life, Seq = s.Seq, Safe = s.F.Untouchable, F = s.F });
                }
            if (_states.Count > 0) Send(Wire.States(_states), false);
        }

        // ---------------------------------------------------------------- messages

        /// <summary>owns: does the sender own this fighter? Nobody may speak for others, except the host.</summary>
        public void Receive(byte[] d, Func<Slot, bool> owns)
        {
            if (!Wire.ReadHeader(d, out var type, out byte version) || version != Wire.Version) return;
            if (type == Msg.State && Wire.TryStates(d, _states))
                foreach (var x in _states)
                {
                    var s = this[x.Id];
                    if (s == null || (Host && !owns(s))) continue;
                    // Joined late or the message is still on its way: the host already knows a newer life of this fighter.
                    if (!Host && (sbyte)(x.Life - s.Life) > 0) Apply(new Result { Kind = ResultKind.Spawn, By = s.Id, Victim = s.Id, Life = x.Life, Facing = x.F.Facing, Launch = x.F.Pos });
                    if (s.Mine || x.Life != s.Life) continue;
                    if (s.Known && (short)(x.Seq - s.Seq) <= 0) continue;
                    float percent = s.F.Percent;
                    s.F = x.F; s.F.Percent = percent; s.Seq = x.Seq; s.Age = 0; s.Known = true;
                }
            else if (Host && type == Msg.Claim && Wire.TryClaim(d, out var c)) { var s = this[c.By]; if (s != null && !s.Mine && owns(s)) Accept(c); }
            else if (!Host && type == Msg.Result && Wire.TryResult(d, out var r)) Apply(r);
        }

        // ---------------------------------------------------------------- referee, host only

        void Accept(Claim c)
        {
            var v = this[c.Victim];
            if (v != null) _waiting.Add(new Waiting { C = c, At = _frame + (v.Mine || c.Kind > ClaimKind.Grab ? 0 : Leniency) });
        }

        void Judge()
        {
            for (int i = 0; i < _waiting.Count; i++)
                if (_waiting[i].At <= _frame) { var w = _waiting[i]; _waiting.RemoveAt(i--); Decide(w.C); }
            for (int i = _grips.Count - 1; i >= 0 && i < _grips.Count; i--)
                if (_frame >= _grips[i].Until || !_grips[i].By.Alive || !_grips[i].Victim.Alive) Release(_grips[i].By);
            if (Fighting)
                foreach (var s in Slots)
                    if (s.Alive && Stage.Outside(s.F.Pos)) Publish(new Result { Kind = ResultKind.Out, By = LastHitter(s), Victim = s.Id, Life = s.Life });
        }

        readonly Dictionary<short, short> _lastHitter = new Dictionary<short, short>();
        short LastHitter(Slot s) => _lastHitter.TryGetValue(s.Id, out short by) ? by : (short)-1;
        Grip GripOf(Slot s) { foreach (var g in _grips) if (g.By == s || g.Victim == s) return g; return null; }

        void Release(Slot s)
        {
            var g = GripOf(s);
            if (g == null) return;
            _grips.Remove(g);
            Publish(new Result { Kind = ResultKind.Release, By = g.By.Id, Victim = g.Victim.Id, Life = g.Victim.Life });
        }

        void Decide(Claim c)
        {
            Slot a = this[c.By], v = this[c.Victim];
            if (!Fighting || a == null || v == null || a == v || !a.Alive || !v.Alive || c.Life != a.Life) return;
            if (c.Kind > ClaimKind.Grab) { Throw(a, v, c); return; }
            if (!WasNear(a, c.Pos, 2.5f)) return;                       // not where the host knows this player

            if (c.Kind == ClaimKind.Grab)
            {
                if (GripOf(a) != null || GripOf(v) != null || !v.F.CanBeGrabbed || a.F.State == St.Stun || a.F.State == St.Broken) return;
                bool near = false;
                foreach (var p in v.Trail) near |= Reach.Grabs(new Fighter { Pos = c.Pos, Facing = c.Facing }, p, 0.6f);
                if (!near) return;
                _grips.Add(new Grip { By = a, Victim = v, Until = _frame + Rules.HoldFrames(v.F.Percent) });
                _lastHitter[v.Id] = a.Id;
                Publish(new Result { Kind = ResultKind.Hold, By = a.Id, Victim = v.Id, Life = v.Life, Facing = c.Facing });
                return;
            }

            if (c.Move == MoveId.None || c.Move >= MoveId.Pummel || c.HitIndex >= a.Char[c.Move].Hits.Length) return;
            if (!Once(a.Judged, v.Id, c.Attack * 8 + c.HitIndex)) return;
            var hit = a.Char[c.Move].Hits[c.HitIndex];
            bool touched = false;
            foreach (var p in v.Trail) touched |= Reach.Touches(c.Pos, c.Facing, hit, p, 0.6f);
            if (!touched || v.F.Untouchable) return;

            Release(a == GripOf(v)?.By ? a : v);
            float charge = Rules.ChargeFactor(a.Char[c.Move].CanCharge ? c.Charge : 0), damage = hit.Damage * charge;
            int wait = v.Mine ? 0 : Leniency;
            if (v.F.Blocking)
            {
                Publish(new Result { Kind = ResultKind.Block, By = a.Id, Victim = v.Id, Life = v.Life, Move = c.Move, Damage = damage, Facing = (sbyte)(v.F.Pos.X >= c.Pos.X ? 1 : -1), Freeze = (byte)Math.Max(1, hit.Freeze - wait) });
                return;
            }
            // Attacks that go to both sides push away from the attacker.
            int dir = hit.X0 < -0.2f && hit.X1 > 0.2f && Math.Abs(v.F.Pos.X - c.Pos.X) > 0.2f ? Math.Sign(v.F.Pos.X - c.Pos.X) : c.Facing;
            Hurt(a, v, c.Move, hit, damage, charge, dir, Math.Max(1, Rules.Freeze(hit, v.F.Percent) - wait));
        }

        void Hurt(Slot a, Slot v, MoveId move, Hit hit, float damage, float charge, int dir, int freeze)
        {
            float percent = Math.Min(999, v.F.Percent + damage);
            var launch = Rules.Launch(hit, percent, charge, dir, v.Char.Weight, out float speed);
            _lastHitter[v.Id] = a.Id;
            Publish(new Result { Kind = ResultKind.Hit, By = a.Id, Victim = v.Id, Life = v.Life, Move = move, Facing = (sbyte)dir, Damage = damage, Percent = percent, Launch = launch, Stun = (byte)Math.Min(255, Rules.StunFrames(speed)), Freeze = (byte)freeze });
        }

        void Throw(Slot a, Slot v, Claim c)
        {
            var g = GripOf(a);
            if (g == null || g.By != a || g.Victim != v) return;
            var move = MoveId.Pummel + (c.Kind - ClaimKind.Pummel);
            var hit = a.Char[move].Hits[0];
            if (c.Kind == ClaimKind.Pummel) { Hurt(a, v, move, hit, hit.Damage, 1, a.F.Facing, hit.Freeze); return; }
            _grips.Remove(g);
            Hurt(a, v, move, hit, hit.Damage, 1, a.F.Facing, hit.From + hit.Freeze);
        }

        // ---------------------------------------------------------------- the decision, the same on every machine

        void Publish(Result r) { Send(Wire.Result(r), true); Apply(r); }

        void Apply(Result r)
        {
            Slot a = this[r.By], v = this[r.Victim];
            if (v == null || (r.Kind != ResultKind.Spawn && r.Life != v.Life)) return;
            Events.Enqueue(new Happened { Kind = r.Kind, By = a, Victim = v, Pos = v.F.Pos, Damage = r.Damage, Strength = r.Launch.Length / Rules.KH, Move = r.Move });
            switch (r.Kind)
            {
                case ResultKind.Hit:
                    v.F.Percent = r.Percent;
                    if (r.Move != MoveId.Pummel)
                    {
                        if (r.Move > MoveId.Pummel && a != null) { a.Partner = -1; if (a.Mine) Sim.PlayThrow(ref a.F, r.Move); }
                        v.Partner = -1;
                        if (v.Mine) Sim.TakeHit(ref v.F, r.Launch, r.Stun, r.Freeze, r.Percent, v.Last.Stick);
                    }
                    if (!v.Mine) v.F.Freeze = r.Freeze;
                    break;
                case ResultKind.Block:
                    // The shield may have been let go meanwhile. The host saw it up, so the hit does nothing.
                    if (v.Mine && v.F.State != St.Held && v.F.State != St.Stun) Sim.TakeBlock(ref v.F, r.Damage, r.Freeze, r.Facing);
                    break;
                case ResultKind.Hold:
                    if (a == null) return;
                    a.Partner = v.Id; v.Partner = a.Id; a.PummelPause = 0;
                    a.F.Facing = r.Facing; a.F.Vel = new Vec(); a.F.Go(St.Hold);
                    v.F.Vel = v.F.Launch = new Vec(); v.F.Freeze = 0; v.F.Go(St.Held);
                    break;
                case ResultKind.Release:
                    v.Partner = -1; LetGo(v, a == null ? 1 : -a.F.Facing);
                    if (a != null) { a.Partner = -1; LetGo(a, a.F.Facing); }
                    break;
                case ResultKind.Out:
                    v.Alive = false; v.Partner = -1;
                    break;
                case ResultKind.Spawn:
                    if (r.Life == v.Life) break;              // already known from the states
                    v.Life = r.Life; v.Alive = true; v.Partner = -1; v.Known = false; v.Age = 0;
                    v.F = Sim.Spawn(r.Launch, r.Facing, true);
                    v.Struck.Clear(); v.Judged.Clear(); _lastHitter.Remove(v.Id);
                    for (int i = 0; i < v.Trail.Length; i++) v.Trail[i] = r.Launch;
                    break;
            }
        }

        static void LetGo(Slot s, int facing)
        {
            if (s.F.State != St.Hold && s.F.State != St.Held) return;
            s.F.Go(St.LandLag); s.F.StunLeft = 12; s.F.Vel = new Vec(-facing * 5f, 0); s.F.GrabPause = Rules.GrabCooldown;
        }

        bool WasNear(Slot s, Vec p, float d) { foreach (var t in s.Trail) if ((t - p).Length < d) return true; return false; }

        /// <summary>Frame around all living fighters with a border, between the smallest and the largest view.</summary>
        public void View(float aspect, out Vec centre, out float width)
        {
            const float side = 3f, up = 2f, min = 15f, max = 30f;
            float x0 = 1e9f, x1 = -1e9f, y0 = 1e9f, y1 = -1e9f;
            foreach (var s in Slots)
                if (s.Alive)
                {
                    x0 = Math.Min(x0, s.F.Pos.X); x1 = Math.Max(x1, s.F.Pos.X); y0 = Math.Min(y0, s.F.Pos.Y); y1 = Math.Max(y1, s.F.Pos.Y + Rules.KH);
                }
            if (x0 > x1) { x0 = -6; x1 = 6; y0 = 0; y1 = 4; }
            centre = new Vec((x0 + x1) / 2, (y0 + y1) / 2);
            width = M.Clamp(Math.Max(x1 - x0 + 2 * side, (y1 - y0 + 2 * up) * aspect), min, max);
        }
    }
}
