using GunGame.Core;
using UnityEngine;

namespace GunGame
{
    /// <summary>Translates a weapon of the ladder into the game's own settings.</summary>
    static class Arms
    {
        static readonly Color Orange = new Color(1, 0.72f, 0.3f), Beam = new Color(0.35f, 1, 0.9f);

        public static ModWeaponInfo Info(int level, Tuning t)
        {
            var w = Weapon.Of(level, t);
            var info = new ModWeaponInfo { weaponHitType = w.Kind == Kind.Beam ? WeaponHitType.Beam : WeaponHitType.HitScan, stunOnHit = false, stunDuration = 0 };
            info.fireSound = w.Kind != Kind.Shot ? WeaponFireSound.None : level == 2 ? WeaponFireSound.Shotgun : level == 5 ? WeaponFireSound.Sniper : WeaponFireSound.Rifle;
            info.beamSound = w.Kind == Kind.Beam ? WeaponBeamSound.Laser : WeaponBeamSound.None;
            info.spawnBulletEffect = w.Kind == Kind.Shot;
            info.bulletColor = Orange;
            info.spawnTrailEffect = level == 5 || level == 6;                       // the sniper is seen, the beam is a beam
            info.trailStartColor = info.trailEndColor = level == 6 ? Beam : Color.white;
            info.trailWidth = level == 6 ? 0.14f : 0.06f;
            info.trailLength = w.Range;

            info.basicInfo.damage = w.Damage;
            info.basicInfo.cooldown = w.Kind == Kind.Knife ? t.StabSwing : w.Pause;     // for a knife the game takes this as the length of the swing

            info.scanInfo.weaponSpreadType = w.Spread > 0 ? WeaponSpreadType.Random : WeaponSpreadType.None;
            info.scanInfo.horizontalSpreadAngle = new Vector2(-w.Spread, w.Spread);
            info.scanInfo.verticalSpreadAngle = new Vector2(-w.Spread, w.Spread) * 0.7f;
            info.scanInfo.shotCount = w.Pellets;
            info.scanInfo.range = w.Range;
            info.scanInfo.hitOnce = false;
            info.scanInfo.beamDamageCooldown = w.Pause;

            info.meleeInfo.damage = w.Damage;
            info.meleeInfo.range = w.Range;
            info.meleeInfo.attackAnimation = WeaponMeleeAnimation.Swing;                // never Stab: that is how we know the knife from the back pocket
            return info;
        }
    }
}
