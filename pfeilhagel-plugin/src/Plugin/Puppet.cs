using System;
using Pfeilhagel.Core;
using UnityEngine;
using Pose = Pfeilhagel.Core.Pose;

namespace Pfeilhagel
{
    /// <summary>Puts a posture on the game's figure. Every limb is turned until it points where it should, so the axes of the bones do not matter.
    /// Runs after the game's animation of the same frame, which sets all bones again before the next one.</summary>
    sealed class Puppet
    {
        readonly Transform _hips, _spine, _neck, _head, _top;
        readonly Transform[] _arm = new Transform[2], _fore = new Transform[2], _hand = new Transform[2], _leg = new Transform[2], _shin = new Transform[2], _foot = new Transform[2];
        public readonly bool Usable;
        Pose _pose; float _weight;

        public Puppet(PlayerAnimation anim)
        {
            if (anim == null) return;
            try
            {
                Transform B(string name) => anim.GetBone((PlayerBone)Enum.Parse(typeof(PlayerBone), name));
                _hips = B("Hips"); _spine = B("Spine"); _neck = B("Neck"); _head = B("Head"); _top = B("HeadTopEnd"); Usable = _hips && _spine && _neck && _head;
                for (int i = 0; i < 2; i++)
                {
                    string s = i == 0 ? "Right" : "Left"; _arm[i] = B(s + "Arm"); _fore[i] = B(s + "ForeArm"); _hand[i] = B(s + "Hand"); _leg[i] = B(s + "UpLeg"); _shin[i] = B(s + "Leg"); _foot[i] = B(s + "Foot");
                    Usable &= _arm[i] && _fore[i] && _hand[i] && _leg[i] && _shin[i] && _foot[i];
                }
            }
            catch (Exception e) { Usable = false; Plugin.Log.LogWarning("Knochen nicht gefunden, die Figur nutzt nur die Animationen des Spiels: " + e.Message); }
        }

        /// <param name="exact">no gliding into the posture</param>
        public void Apply(Pose want, float weight, float face, float feetY, bool ground, bool exact)
        {
            float dt = Time.deltaTime;
            if (_weight < 0.02f || exact) _pose = want; else _pose = Pose.Mix(_pose, want, 1 - Mathf.Exp(-32 * dt));
            _weight = exact ? weight : Mathf.MoveTowards(_weight, weight, 16 * dt); if (_weight < 0.02f) return;

            float w = _weight; var p = _pose; float floor = Mathf.Min(_foot[0].position.y, _foot[1].position.y);
            var roll = Quaternion.AngleAxis(-p.Spin * face, Vector3.forward);
            _hips.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.AngleAxis(-Mathf.DeltaAngle(0, p.Spin) * face, Vector3.forward), w) * _hips.rotation;
            Vector3 Dir(float angle, float side = 0) { float a = angle * Mathf.Deg2Rad; return roll * new Vector3(Mathf.Sin(a) * face, -Mathf.Cos(a), -side * face).normalized; }       // side > 0: to the right of the figure
            Aim(_spine, _neck, Dir(180 - p.Lean), w);
            _spine.rotation = Quaternion.AngleAxis(-p.Twist * w, Dir(180 - p.Lean)) * _spine.rotation;
            if (_top) Aim(_head, _top, Dir(180 - p.Lean * 0.35f), w * 0.8f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1 : -1;
                Aim(_arm[i], _fore[i], Dir(i == 0 ? p.ArmR : p.ArmL, side * p.Wide), w); Aim(_fore[i], _hand[i], Dir(i == 0 ? p.ForeR : p.ForeL, side * p.Wide * 0.4f), w);
                Aim(_leg[i], _shin[i], Dir(i == 0 ? p.LegR : p.LegL, side * 0.12f), w); Aim(_shin[i], _foot[i], Dir(i == 0 ? p.ShinR : p.ShinL, side * 0.05f), w);
            }
            // Feet stay on the floor when the knees bend. In the air the hips stay where they are.
            if (!ground) return;
            float shift = Mathf.Lerp(floor - Mathf.Min(_foot[0].position.y, _foot[1].position.y), feetY + 0.35f - _hips.position.y, p.Lie); _hips.position += Vector3.up * (shift * w);
        }

        public void Reset() { _weight = 0; }

        static void Aim(Transform bone, Transform child, Vector3 dir, float w) => bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(child.position - bone.position, dir), w) * bone.rotation;
    }
}
