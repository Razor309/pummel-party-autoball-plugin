namespace GunGame.Core
{
    /// <summary>All numbers of the game. Lengths in metres, times in seconds, angles in degrees. A player has 10 health.
    /// The host sends his numbers to everybody: spread and number of pellets count at the shooter, damage counts at the host.</summary>
    public sealed class Tuning
    {
        // Ladder
        public float FirstWeaponAfter = 1f;      // after the start of the round
        public float SwapSeconds = 0.3f;         // empty hand between two weapons
        public float StepLock = 0.3f;            // at most one step up in this time, so a second kill with the same shot does not skip a weapon
        public float CheckEvery = 0.5f;          // how often a missing weapon is handed out again

        // Knife in the back pocket. Measured in the original: arm visible for 0.8 s, gun back after 1.2 s
        public int StabDamage = 10;
        public float StabReach = 2f;
        public float StabSwing = 0.5f;
        public float BladeSeconds = 0.8f;
        public float StabPause = 1.2f;
        public float BotStabReach = 1.8f;
        public float BotStabChance = 0.3f;
        public float BotStabEvery = 1f;

        // Running
        public float WalkSpeed = 7f;
        public float GoldSpeed = 8f;

        // 1 pistol, 2 shotgun, 3 submachine gun, 4 rifle, 5 sniper rifle, 6 beam, 7 golden knife
        public int PistolDamage = 4;      public float PistolPause = 0.3f;
        public int ShotgunDamage = 2;     public float ShotgunPause = 0.9f;   public int ShotgunPellets = 8;   public float ShotgunSpread = 4.5f;   public float ShotgunRange = 18f;
        public int SmgDamage = 2;         public float SmgPause = 0.1f;       public float SmgSpread = 2.5f;
        public int RifleDamage = 3;       public float RiflePause = 0.18f;
        public int SniperDamage = 10;     public float SniperPause = 1.5f;
        public int BeamDamage = 3;        public float BeamEvery = 0.25f;
        public int GoldDamage = 10;       public float GoldPause = 0.9f;      public float GoldReach = 2f;
        public float Range = 60f;
    }

    public enum Kind { Shot, Beam, Knife }

    /// <summary>What one rung of the ladder can do.</summary>
    public struct Weapon
    {
        public Kind Kind;
        public int Damage, Pellets;
        public float Pause, Spread, Range;

        public static Weapon Of(int level, Tuning t)
        {
            var w = new Weapon { Kind = Kind.Shot, Pellets = 1, Range = t.Range };
            switch (level)
            {
                case 1: w.Damage = t.PistolDamage; w.Pause = t.PistolPause; break;
                case 2: w.Damage = t.ShotgunDamage; w.Pause = t.ShotgunPause; w.Pellets = t.ShotgunPellets; w.Spread = t.ShotgunSpread; w.Range = t.ShotgunRange; break;
                case 3: w.Damage = t.SmgDamage; w.Pause = t.SmgPause; w.Spread = t.SmgSpread; break;
                case 4: w.Damage = t.RifleDamage; w.Pause = t.RiflePause; break;
                case 5: w.Damage = t.SniperDamage; w.Pause = t.SniperPause; break;
                case 6: w.Damage = t.BeamDamage; w.Pause = t.BeamEvery; w.Kind = Kind.Beam; break;
                default: w.Damage = t.GoldDamage; w.Pause = t.GoldPause; w.Kind = Kind.Knife; w.Range = t.GoldReach; break;
            }
            return w;
        }

        /// Shortest time from the first hit to the kill, if everything hits.
        public float SecondsToKill(int health)
        {
            int perShot = Damage * Pellets, shots = (health + perShot - 1) / perShot;
            return (shots - 1) * Pause;
        }
    }
}
