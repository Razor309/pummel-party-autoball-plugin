using System;
using Farbflucht.Core;
using HarmonyLib;
using UnityEngine;

namespace Farbflucht
{
    /// <summary>Posture of a figure, seen from the side. Angles in degrees: 0 hangs down, 90 points forward, 180 up, -90 back. From Slap Party.</summary>
    struct Pose
    {
        public float Lean, Twist, ArmR, ForeR, ArmL, ForeL, LegR, ShinR, LegL, ShinL, Wide;
        public Pose(float lean, float twist, float armR, float foreR, float armL, float foreL, float legR, float shinR, float legL, float shinL, float wide = 0.2f)
        { Lean = lean; Twist = twist; ArmR = armR; ForeR = foreR; ArmL = armL; ForeL = foreL; LegR = legR; ShinR = shinR; LegL = legL; ShinL = shinL; Wide = wide; }

        public static Pose Mix(in Pose a, in Pose b, float t) => new Pose(Mathf.Lerp(a.Lean, b.Lean, t), Mathf.Lerp(a.Twist, b.Twist, t), Mathf.Lerp(a.ArmR, b.ArmR, t), Mathf.Lerp(a.ForeR, b.ForeR, t),
            Mathf.Lerp(a.ArmL, b.ArmL, t), Mathf.Lerp(a.ForeL, b.ForeL, t), Mathf.Lerp(a.LegR, b.LegR, t), Mathf.Lerp(a.ShinR, b.ShinR, t), Mathf.Lerp(a.LegL, b.LegL, t), Mathf.Lerp(a.ShinL, b.ShinL, t), Mathf.Lerp(a.Wide, b.Wide, t));

        // drawing back, striking
        static readonly Pose
            SideBack = new Pose(-16, -60, -100, -55, 60, 115, -5, -35, 28, 6), Side = new Pose(34, 62, 94, 94, -45, 0, -50, -62, 62, 4),
            UpBack = new Pose(48, 0, -40, 20, -35, 25, 70, -50, 80, -45), Up = new Pose(-8, 0, 174, 178, 170, 178, -6, -12, 8, 2),
            DownBack = new Pose(45, 0, 60, 120, 60, 120, 110, -20, 110, -20), Down = new Pose(-6, 0, 150, 170, -150, -140, 6, 2, -4, -8, 0.4f),
            Loose = new Pose(-28, 0, 60, 85, 75, 100, 30, 0, 45, 10, 0.4f);

        /// <summary>Posture for a moment of a slap. Returns how much it counts, 0 = the game's own animation.</summary>
        public static float Strike(Slap how, float t, float length, out Pose p)
        {
            var back = how == Slap.Up ? UpBack : how == Slap.Down ? DownBack : SideBack; var hit = how == Slap.Up ? Up : how == Slap.Down ? Down : Side;
            p = Mix(back, hit, Mathf.SmoothStep(0, 1, (t - 0.02f) / 0.04f));
            return t < 0 || t > length ? 0 : Mathf.Clamp01(t / 0.02f) * Mathf.Clamp01((length - t) / (length * 0.33f));
        }

        public static float Struck(float t, float length, out Pose p) { p = Loose; return t < 0 ? 0 : Mathf.Clamp01(1 - (t - length) / 0.15f); }
    }

    /// <summary>Puts a posture on the game's figure. Every limb is turned until it points where it should, so the axes of the bones do not matter.
    /// Runs after the game's animation of the same frame, which sets all bones again before the next one.</summary>
    sealed class Puppet
    {
        readonly Transform _hips, _spine, _neck, _head, _top;
        readonly Transform[] _arm = new Transform[2], _fore = new Transform[2], _hand = new Transform[2], _leg = new Transform[2], _shin = new Transform[2], _foot = new Transform[2];
        public readonly bool Usable;

        public Puppet(PlayerAnimation anim)
        {
            if (anim == null) return;
            try
            {
                Transform B(string name) => anim.GetBone((PlayerBone)Enum.Parse(typeof(PlayerBone), name));
                _hips = B("Hips"); _spine = B("Spine"); _neck = B("Neck"); _head = B("Head"); _top = B("HeadTopEnd");
                Usable = _hips && _spine && _neck && _head;
                for (int i = 0; i < 2; i++)
                {
                    string s = i == 0 ? "Right" : "Left";
                    _arm[i] = B(s + "Arm"); _fore[i] = B(s + "ForeArm"); _hand[i] = B(s + "Hand"); _leg[i] = B(s + "UpLeg"); _shin[i] = B(s + "Leg"); _foot[i] = B(s + "Foot");
                    Usable &= _arm[i] && _fore[i] && _hand[i] && _leg[i] && _shin[i] && _foot[i];
                }
            }
            catch (Exception e) { Usable = false; Plugin.Log.LogWarning("Knochen nicht gefunden, Schlaege nutzen die Animationen des Spiels: " + e.Message); }
        }

        public void Apply(in Pose p, float w, float face, bool grounded)
        {
            if (w < 0.02f) return;
            Vector3 Dir(float angle, float side = 0) { float a = angle * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a) * face, -Mathf.Cos(a), -side * face).normalized; }      // side > 0: to the right of the figure
            float floor = Mathf.Min(_foot[0].position.y, _foot[1].position.y);
            var trunk = Dir(180 - p.Lean);
            Aim(_spine, _neck, trunk, w); _spine.rotation = Quaternion.AngleAxis(-p.Twist * w, trunk) * _spine.rotation;
            if (_top) Aim(_head, _top, Dir(180 - p.Lean * 0.35f), w * 0.8f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1 : -1;
                Aim(_arm[i], _fore[i], Dir(i == 0 ? p.ArmR : p.ArmL, side * p.Wide), w); Aim(_fore[i], _hand[i], Dir(i == 0 ? p.ForeR : p.ForeL, side * p.Wide * 0.4f), w);
                Aim(_leg[i], _shin[i], Dir(i == 0 ? p.LegR : p.LegL, side * 0.12f), w); Aim(_shin[i], _foot[i], Dir(i == 0 ? p.ShinR : p.ShinL, side * 0.05f), w);
            }
            // Feet stay on the floor when the legs spread. In the air the hips stay where they are.
            if (grounded) _hips.position += Vector3.up * (floor - Mathf.Min(_foot[0].position.y, _foot[1].position.y));
        }

        static void Aim(Transform bone, Transform child, Vector3 dir, float w)
            => bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(child.position - bone.position, dir), w) * bone.rotation;
    }

    /// After the game has turned the spine of the figure.
    [HarmonyPatch(typeof(PlayerAnimation), "LateUpdate")]
    static class PatchAnimation
    {
        static void Postfix(PlayerAnimation __instance) { if (RaceGame.Current != null) RaceGame.Current.Posture(__instance); }
    }
}
