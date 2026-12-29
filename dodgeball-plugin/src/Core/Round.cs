using System.Linq;

namespace Dodgeball.Core
{
    /// <summary>Host: when a rocket starts and when the round is over. Call Step once per step, before World.Step. Whoever is alive in the end has won.</summary>
    public sealed class Round
    {
        public bool Over { get; private set; }
        public int Steps;

        readonly World _w;
        readonly int[] _wait = new int[World.MaxBalls];

        public Round(World w) { _w = w; _wait[1] = Tuning.Steps(w.T.SecondRocketDelay); }

        public void Step()
        {
            if (Over) return;
            var t = _w.T;
            int living = _w.Slots.Count(s => s.Alive);
            if (++Steps > Tuning.Steps(t.RoundEnd) || living < 2) { Over = true; _w.Stop(); return; }

            for (int i = 0; i < World.MaxBalls; i++)
            {
                if (_w.Balls[i].Active || i > 0 && living < t.SecondRocketFrom) continue;      // one that is already flying is flown to the end
                if (_wait[i] > 0) { _wait[i]--; continue; }
                _w.Launch(i, new Vec3(0, t.StartHeight, 0), Steps > Tuning.Steps(t.HurryAfter) ? t.HurryDeflections : 0, Tuning.Steps(t.Announce));
            }
        }
    }
}
