using System;
using System.Collections.Generic;

namespace Dodgeball.Core
{
    public struct Candidate { public short Id; public Vec3 Feet; }

    public static class Targeting
    {
        /// <summary>
        /// Formula of the original: a little luck plus how far somebody stands away in the direction of view. In practice the farthest one ahead is
        /// chosen, luck only decides between equals, for example after a shot straight up. Never the thrower, and nobody who is already chased by
        /// another rocket unless there is no one else. -1 = nobody left. Without "random" no luck: whoever is chosen most probably.
        /// </summary>
        public static short Pick(Vec3 from, Vec3 aim, short thrower, IList<Candidate> living, ICollection<short> taken, Random random, Tuning t)
        {
            short best = -1; bool bestFree = false; double most = 0;
            aim = aim.NormalizedOr(new Vec3(0, 1, 0));
            foreach (var c in living)
            {
                if (c.Id == thrower) continue;
                bool free = !taken.Contains(c.Id);
                var way = c.Feet + new Vec3(0, t.EyeHeight, 0) - from;
                double score = (random?.NextDouble() ?? 0.5) * 100 + Vec3.Dot(aim, way) / Tuning.HU * 100;
                if (best >= 0 && (free == bestFree ? score <= most : !free)) continue;
                best = c.Id; bestFree = free; most = score;
            }
            return best;
        }
    }
}
