using System;
using System.Collections.Generic;

namespace GunGame.Core
{
    public enum What : byte { Up = 1, Stabbed = 2, Golden = 3, Won = 4, Half = 5 }

    /// <summary>Something everybody gets to see. By: who did it. Player: whom it happened to, -1 if nobody.</summary>
    public struct Happened { public What What; public short By, Player; public int Level; }

    public enum Order { None, Take, Give }

    /// <summary>
    /// The rules, only at the host. Points of the game = kills that count, Rungs turns them into weapons. Killing with the own weapon: one point.
    /// Stabbing somebody: he falls back to the beginning of the weapon before, the stabber gets nothing. A kill with the golden knife wins.
    /// </summary>
    public sealed class Ladder
    {
        public const int Top = 7;

        sealed class Climber { public int Points; public float LastUp = float.MinValue, NextGive, NextTake = float.MinValue; public bool Renew; }

        readonly Dictionary<short, Climber> _all = new Dictionary<short, Climber>();
        readonly Tuning _t;
        readonly float _start;
        readonly int _startPoints;
        readonly Rungs _rungs;

        public readonly Queue<Happened> Events = new Queue<Happened>();
        public bool Over { get; private set; }

        /// startLevel: above 1 only for tests
        public Ladder(Tuning t, Rungs rungs, float now, int startLevel = 1) { _t = t; _rungs = rungs; _start = now; _startPoints = rungs.Start(Math.Max(1, Math.Min(Top, startLevel))); }

        public void Enter(short id) { if (!_all.ContainsKey(id)) _all[id] = new Climber { Points = _startPoints, NextGive = _start + _t.FirstWeaponAfter }; }
        public void Leave(short id) => _all.Remove(id);

        public int Points(short id) => _all.TryGetValue(id, out var c) ? c.Points : 0;
        public int Level(short id) => _rungs.LevelOf(Points(id));

        /// <summary>Somebody really died. stab: by the knife from the back pocket, not by the weapon of the ladder.</summary>
        public void Killed(short by, short victim, bool stab, float now)
        {
            if (Over || by == victim || !_all.TryGetValue(by, out var killer) || !_all.TryGetValue(victim, out var dead)) return;
            if (stab)
            {
                dead.Points = _rungs.Start(Math.Max(1, _rungs.LevelOf(dead.Points) - 1));
                Events.Enqueue(new Happened { What = What.Stabbed, By = by, Player = victim, Level = _rungs.LevelOf(dead.Points) });
                return;
            }
            if (now - killer.LastUp < _t.StepLock) return;
            int before = _rungs.LevelOf(killer.Points);
            killer.Points++;
            int level = _rungs.LevelOf(killer.Points);
            if (killer.Points < _rungs.ToWin && level == before) { Events.Enqueue(new Happened { What = What.Half, By = by, Player = victim, Level = level }); return; }
            killer.LastUp = now;                                    // only a new weapon locks: two kills with one shot both count for the same weapon
            if (killer.Points >= _rungs.ToWin) { Over = true; Events.Enqueue(new Happened { What = What.Won, By = by, Player = victim, Level = Top }); return; }
            Events.Enqueue(new Happened { What = level == Top ? What.Golden : What.Up, By = by, Player = victim, Level = level });
        }

        /// <summary>What to do with the hand of a player now. held: level of the weapon he has at the host, 0 = none.
        /// ready: he lives and the round runs.</summary>
        public Order Next(short id, bool ready, int held, float now)
        {
            if (Over || !_all.TryGetValue(id, out var c)) return Order.None;
            if (!ready) { c.NextGive = Math.Max(now, _start + _t.FirstWeaponAfter); c.Renew = false; return Order.None; }
            if (held != 0)
            {
                if (held == _rungs.LevelOf(c.Points) && !c.Renew || now < c.NextTake) return Order.None;
                c.Renew = false;
                c.NextTake = now + _t.CheckEvery;
                c.NextGive = now + _t.SwapSeconds;
                return Order.Take;
            }
            if (now < c.NextGive) return Order.None;
            c.NextGive = now + _t.CheckEvery;
            return Order.Give;
        }

        /// <summary>The machine of this player says his hand is empty although the host sees a weapon in it: hand it out anew.</summary>
        public void EmptyHand(short id) { if (_all.TryGetValue(id, out var c)) c.Renew = true; }
    }
}
