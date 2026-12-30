using System;

namespace Pfeilhagel.Core
{
    public struct Input { public sbyte X, Y; public bool Jump, Shoot, Dodge; }

    [Flags] public enum Did : byte { None = 0, Jumped = 1, Landed = 2, Dodged = 4, Shot = 8, Kicked = 16 }

    /// <summary>One figure: running, jumping, dodging, walls. A plain value, so bots can try a way out before they take it.</summary>
    public struct Archer
    {
        public const int Buffer = 6, LateJump = 6, LateAfterDodge = 12, WallLockFrames = 12, ShotDelay = 2;
        const float Hands = 1.25f;

        public Vec Pos, Vel;
        public sbyte Face;
        public bool Ground, Duck, Aim, Hang, Slide, OnWall;
        public byte AimDir;                     // 0 = right, then every 45 degrees upwards
        public int Dodge;                       // steps since the dodge began, 0 = none
        Vec _dodgeV; int _cool, _since, _late, _jump, _dodge, _wallLock, _drop, _noHang, _release;
        bool _pJump, _pShoot, _pDodge, _rising;

        public Archer(Vec at, int face) : this() { Pos = at; Face = (sbyte)face; Ground = true; _since = 999; }

        /// While this is true, an arrow that hits is caught.
        public bool Catching => Dodge > 0;
        public float Height(Params p) => Duck || Slide ? p[P.BodyHeight] / 2 : p[P.BodyHeight];
        public Vec Middle(Params p) => new Vec(Pos.X, Pos.Y + Height(p) / 2);
        public bool Ready => Dodge == 0 && _cool == 0 && _since >= 45;

        public Did Step(Input i, Level l, Params p)
        {
            var did = Did.None; float dt = Params.Tick, half = p[P.BodyWidth] / 2; bool low = Duck || Slide;
            bool jump = i.Jump && !_pJump, dodge = i.Dodge && !_pDodge, press = i.Shoot && !_pShoot;
            _pJump = i.Jump; _pDodge = i.Dodge; _pShoot = i.Shoot;
            _jump = jump ? Buffer : Math.Max(0, _jump - 1); _dodge = dodge ? Buffer : Math.Max(0, _dodge - 1);
            if (_cool > 0) _cool--; if (_since < 999) _since++; if (_wallLock > 0) _wallLock--; if (_drop > 0) _drop--; if (_noHang > 0) _noHang--;
            if (_late > 0) _late--;

            // Bow: hold to aim, let go to shoot
            if (_release > 0 && --_release == 0) did |= Did.Shot;
            if (Dodge == 0)
            {
                if (press) { Aim = true; Hang = false; AimDir = (byte)(Face > 0 ? 0 : 4); }
                if (Aim) { if (i.X != 0 || i.Y != 0) AimDir = Dir(i.X, i.Y); if (i.X != 0) Face = i.X; }
                if (Aim && !i.Shoot) { Aim = false; _release = ShotDelay; }
            }
            if (i.X != 0 && _wallLock == 0 && Dodge == 0) Face = i.X;

            if (_dodge > 0 && Dodge == 0 && _cool == 0 && _since >= (int)p[P.DodgeApart]) { StartDodge(i, p); did |= Did.Dodged; }
            else if (Dodge > 0)
            {
                Dodge++;
                bool leap = _jump > 0 && Dodge > 2 && (Ground || _late > 0);
                if (leap || Dodge > (int)p[i.Dodge ? P.DodgeHold : P.DodgeFrames]) EndDodge(p, leap);
            }

            int wall = Ground ? 0 : WallAt(l, half, p, i.X);
            if (Dodge == 0)
            {
                Duck = Ground && i.Y < 0 && !Aim || Duck && Ceiling(l, half, p);
                // jumps
                if (_jump > 0)
                {
                    if (Ground && i.Y < 0 && OnThin(l, half)) { _drop = 8; _jump = 0; Ground = false; _late = 0; Pos.Y -= 0.02f; }
                    else if (Ground || _late > 0 || Hang) { Vel.Y = p[P.Jump]; _rising = true; _jump = 0; _late = 0; Ground = Hang = Duck = false; _noHang = 10; did |= Did.Jumped; }
                    else if (wall != 0) { Vel = new Vec(-wall * p[P.Run], p[P.Jump]); Face = (sbyte)-wall; _rising = true; _jump = 0; _wallLock = WallLockFrames; did |= Did.Jumped | Did.Kicked; }
                }
                if (Hang && (i.Y < 0 || i.X == -Face)) { Hang = false; _noHang = 15; }
                if (Hang) { Vel = new Vec(); return did; }

                // left and right
                bool stand = Ground && (Aim || Duck); float want = stand || _wallLock > 0 ? 0 : i.X * p[P.Run];
                if (_wallLock == 0)
                {
                    bool faster = Math.Abs(Vel.X) > p[P.Run] && want * Vel.X > 0;
                    float by = faster ? (Ground ? 40 : 6) : want == 0 ? (Ground ? p[P.Brake] : p[P.Brake] * 0.5f) : want * Vel.X < 0 ? p[P.Brake] : p[P.Accel];
                    if (stand && Math.Abs(Vel.X) > p[P.Run]) by = 30;
                    Vel.X = M.Toward(Vel.X, want, by * dt);
                }

                // up and down
                if (Vel.Y <= 0 || !i.Jump) { if (Vel.Y > 0 && _rising) Vel.Y -= p[P.GravityDown] * 1.5f * dt; _rising &= Vel.Y > 0; }
                OnWall = !Ground && wall != 0 && wall == i.X && Vel.Y < 0;
                float most = OnWall ? p[P.WallFall] : i.Y < 0 && !Aim ? p[P.FastFall] : p[P.FallMax];
                Vel.Y -= (Vel.Y > 0 ? p[P.GravityUp] : p[P.GravityDown]) * dt;
                if (Vel.Y < -most) Vel.Y = OnWall ? Math.Min(-most, Vel.Y + 200 * dt) : -most;
            }
            else { Vel = _dodgeV; _dodgeV *= p.DodgeDecay; OnWall = false; }

            if (!Duck && !Slide && low && Ceiling(l, half, p)) Duck = true;                 // no room to stand up here
            float h = Height(p); bool was = Ground; float fall = Vel.Y;
            if (l.MoveX(ref Pos, Vel.X * dt, half, h)) { Vel.X = 0; }
            float dy = Vel.Y * dt; bool bump = dy != 0 && l.MoveY(ref Pos, dy, half, h, _drop > 0);
            if (Dodge > 0 && Slide) { var q = Pos; Ground = l.MoveY(ref q, -0.05f, half, h, false); if (!Ground && was) _late = LateAfterDodge; }
            else if (Dodge > 0 && dy == 0) { var q = Pos; Ground = l.MoveY(ref q, -0.05f, half, h, false); }
            else { Ground = bump && dy < 0; if (bump) Vel.Y = 0; }
            if (Ground && !was && fall < -6) did |= Did.Landed;
            if (was && !Ground && _late == 0 && !_rising && _drop == 0) _late = Dodge > 0 ? LateAfterDodge : LateJump;

            if (Dodge == 0 && !Ground && Vel.Y <= 0 && _noHang == 0 && !Aim && i.X != 0 && i.Y >= 0) TryHang(i.X, l, half, h);
            Pos = Level.Wrap(Pos);
            return did;
        }

        public static byte Dir(int x, int y) => (byte)(M.Mod((int)Math.Round(Math.Atan2(y, x) * 4 / Math.PI), 8));

        void StartDodge(Input i, Params p)
        {
            _dodge = 0; Dodge = 1; _since = 0; Aim = Hang = Duck = false; _release = 0; OnWall = false;
            Slide = Ground && i.Y < 0;
            var d = Slide ? new Vec(i.X != 0 ? i.X : Face, 0) : new Vec(i.X, i.Y);      // without a direction: stay and catch
            if (d.X != 0) Face = (sbyte)Math.Sign(d.X);
            _dodgeV = d.Length < 0.1f ? new Vec() : d * (p[P.DodgeStart] / d.Length * (Slide ? p[P.SlideWay] / p[P.DodgeWay] : 1));
        }

        void EndDodge(Params p, bool leap)
        {
            float run = p[P.Run];
            if (leap) { Vel = new Vec(Slide ? Face * p[P.SlideJump] : M.Clamp(Vel.X, -1.6f * run, 1.6f * run), 0); if (_late == 0) _late = 1; }
            else Vel = new Vec(M.Clamp(Vel.X, -run, run), M.Clamp(Vel.Y, -run, run));
            Dodge = 0; Duck = Slide; Slide = false; _rising = false; _cool = (int)p[P.DodgeCool];
        }

        bool Ceiling(Level l, float half, Params p)
        {
            int y = M.Floor(Pos.Y + p[P.BodyHeight] - Level.Skin);
            return l.Solid(M.Floor(Pos.X - half + Level.Skin), y) || l.Solid(M.Floor(Pos.X + half - Level.Skin), y);
        }

        bool OnThin(Level l, float half)
        {
            int y = M.Floor(Pos.Y - 0.05f), a = M.Floor(Pos.X - half + Level.Skin), b = M.Floor(Pos.X + half - Level.Skin);
            return !l.Solid(a, y) && !l.Solid(b, y) && (l.Tile(a, y) == 2 || l.Tile(b, y) == 2);
        }

        int WallAt(Level l, float half, Params p, int first)
        {
            var at = Pos; bool At(int side) { int x = M.Floor(at.X + side * (half + 0.25f)); return l.Solid(x, M.Floor(at.Y + 0.2f)) || l.Solid(x, M.Floor(at.Y + 1.1f)); }
            if (first != 0 && At(first)) return first;
            return At(Face) ? Face : At(-Face) ? -Face : 0;
        }

        void TryHang(int side, Level l, float half, float h)
        {
            int x = M.Floor(Pos.X + side * (half + 0.12f)), y = M.Floor(Pos.Y + Hands - 0.05f);
            float top = y + 1, off = top - (Pos.Y + Hands);
            if (off > 0.05f && off < 0.5f && l.Solid(x, y) && !l.Solid(x, y + 1))
            {
                var q = Pos;
                if (l.MoveY(ref q, off, half, h, false)) return;
                Pos = q; Hang = true; Face = (sbyte)side; Vel = new Vec(); OnWall = false; Ground = false;
            }
        }

        /// After jumping on a head.
        public void Bounce(Params p) { Vel.Y = p[_pJump ? P.StompHeld : P.StompBounce]; _rising = false; Ground = false; Dodge = 0; _late = 0; }
        public bool FromAbove => !Ground && Vel.Y < -2 && Dodge == 0;
    }
}
