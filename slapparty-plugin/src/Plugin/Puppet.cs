using System;
using HarmonyLib;
using SlapParty.Core;
using UnityEngine;
using Pose = SlapParty.Core.Pose;

namespace SlapParty
{
    /// <summary>Puts a posture on the game's figure. Every limb is turned until it points where it should, so the axes of the bones do not matter.
    /// Runs after the game's animation of the same frame, which sets all bones again before the next one.</summary>
    sealed class Puppet
    {
        readonly Transform _hips, _spine, _neck, _head, _top;
        readonly Transform[] _arm = new Transform[2], _fore = new Transform[2], _hand = new Transform[2], _leg = new Transform[2], _shin = new Transform[2], _foot = new Transform[2];
        public readonly bool Usable;
        Pose _pose;
        float _weight;
        St _state;
        byte _attack;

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
                    _arm[i] = B(s + "Arm"); _fore[i] = B(s + "ForeArm"); _hand[i] = B(s + "Hand");
                    _leg[i] = B(s + "UpLeg"); _shin[i] = B(s + "Leg"); _foot[i] = B(s + "Foot");
                    Usable &= _arm[i] && _fore[i] && _hand[i] && _leg[i] && _shin[i] && _foot[i];
                }
            }
            catch (Exception e) { Usable = false; Plugin.Log.LogWarning("Knochen nicht gefunden, Schlaege nutzen die Animationen des Spiels: " + e.Message); }
        }

        public void Apply(in Fighter f, Character c, float part, float feetY)
        {
            float weight = Poses.Get(f, c, part, out Pose want);
            // Between two states the posture glides for a moment. Within an attack the times are exact, there nothing may lag behind.
            bool fresh = f.State != _state || f.Attack != _attack;
            _state = f.State; _attack = f.Attack;
            if (_weight < 0.02f) _pose = want;
            else
            {
                if (fresh || Mathf.Abs(want.Spin - _pose.Spin) > 100) _pose.Spin = want.Spin;
                _pose = Pose.Mix(_pose, want, 1 - Mathf.Exp(-(f.State == St.Attack ? 70 : 28) * Time.deltaTime));
            }
            _weight = Mathf.MoveTowards(_weight, weight, 14 * Time.deltaTime);
            if (_weight < 0.02f) return;

            float w = _weight, face = f.Facing;
            var p = _pose;
            float floor = Mathf.Min(_foot[0].position.y, _foot[1].position.y);
            var roll = Quaternion.AngleAxis(-p.Spin * face, Vector3.forward);
            _hips.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.AngleAxis(-Mathf.DeltaAngle(0, p.Spin) * face, Vector3.forward), w) * _hips.rotation;

            Vector3 Dir(float angle, float side = 0)
            {
                float a = angle * Mathf.Deg2Rad;
                return roll * new Vector3(Mathf.Sin(a) * face, -Mathf.Cos(a), -side * face).normalized;       // side > 0: to the right of the figure
            }
            Aim(_spine, _neck, Dir(180 - p.Lean), w);
            _spine.rotation = Quaternion.AngleAxis(-p.Twist * w, Dir(180 - p.Lean)) * _spine.rotation;
            if (_top) Aim(_head, _top, Dir(180 - p.Lean * 0.35f), w * 0.8f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1 : -1;
                Aim(_arm[i], _fore[i], Dir(i == 0 ? p.ArmR : p.ArmL, side * p.Wide), w);
                Aim(_fore[i], _hand[i], Dir(i == 0 ? p.ForeR : p.ForeL, side * p.Wide * 0.4f), w);
                Aim(_leg[i], _shin[i], Dir(i == 0 ? p.LegR : p.LegL, side * 0.12f), w);
                Aim(_shin[i], _foot[i], Dir(i == 0 ? p.ShinR : p.ShinL, side * 0.05f), w);
            }
            // Feet stay on the floor when the knees bend. In the air the hips stay where they are.
            if (!f.Grounded) return;
            float shift = floor - Mathf.Min(_foot[0].position.y, _foot[1].position.y);
            if (f.State == St.Roll) shift = feetY + 0.5f - _hips.position.y;
            shift = Mathf.Lerp(shift, feetY + 0.22f - _hips.position.y, p.Lie);
            _hips.position += Vector3.up * (shift * w);
        }

        static void Aim(Transform bone, Transform child, Vector3 dir, float w)
            => bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(child.position - bone.position, dir), w) * bone.rotation;
    }

    /// After the game has turned the spine of the figure.
    [HarmonyPatch(typeof(PlayerAnimation), "LateUpdate")]
    static class PatchAnimation
    {
        static void Postfix(PlayerAnimation __instance) { if (SlapGame.Current != null) SlapGame.Current.Posture(__instance); }
    }
}
