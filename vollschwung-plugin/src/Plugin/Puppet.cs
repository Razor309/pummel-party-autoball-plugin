using System;
using HarmonyLib;
using Vollschwung.Core;
using UnityEngine;
using Pose = Vollschwung.Core.Pose;

namespace Vollschwung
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
        bool _started;
        St _state;
        byte _swing;
        /// Where the bat is, after the figure was moved.
        public Vector3 Hand, BatDir = Vector3.up;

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

        public void Apply(in Fighter f, Tuning t, float part)
        {
            float weight = Poses.Get(f, t, part, out Pose want);
            bool fresh = f.State != _state || f.Swing != _swing;
            _state = f.State; _swing = f.Swing;
            // Within a swing the times are exact, there nothing may lag behind.
            _pose = _started ? Pose.Mix(_pose, want, 1 - Mathf.Exp(-(f.State == St.Swing ? fresh ? 200 : 80 : 26) * Time.deltaTime)) : want;
            _started = true;
            _weight = weight > _weight ? Mathf.MoveTowards(_weight, weight, 20 * Time.deltaTime) : Mathf.MoveTowards(_weight, weight, 10 * Time.deltaTime);
            float w = _weight, face = f.Facing;
            var p = _pose;
            float floor = Mathf.Min(_foot[0].position.y, _foot[1].position.y);

            Vector3 Dir(float angle, float side = 0)
            {
                float a = angle * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(a) * face, -Mathf.Cos(a), -side * face).normalized;             // side > 0: to the right of the figure
            }
            if (w > 0.02f)
            {
                Aim(_spine, _neck, Dir(180 - p.Lean), w);
                _spine.rotation = Quaternion.AngleAxis(-p.Twist * w, Dir(180 - p.Lean)) * _spine.rotation;
                if (_top) Aim(_head, _top, Dir(180 - p.Lean * 0.35f), w * 0.8f);
            }
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1 : -1, arm = i == 0 ? Mathf.Max(w, 0.85f) : w;                          // the arm with the bat always belongs to us
                Aim(_arm[i], _fore[i], Dir(i == 0 ? p.ArmR : p.ArmL, side * p.Wide), arm);
                Aim(_fore[i], _hand[i], Dir(i == 0 ? p.ForeR : p.ForeL, side * p.Wide * 0.4f), arm);
                if (w <= 0.02f) continue;
                Aim(_leg[i], _shin[i], Dir(i == 0 ? p.LegR : p.LegL, side * 0.12f), w);
                Aim(_shin[i], _foot[i], Dir(i == 0 ? p.ShinR : p.ShinL, side * 0.05f), w);
            }
            // Feet stay on the floor when the knees bend. In the air the hips stay where they are.
            if (f.Grounded && w > 0.02f) _hips.position += Vector3.up * ((floor - Mathf.Min(_foot[0].position.y, _foot[1].position.y)) * w);
            Hand = _hand[0].position + (_hand[0].position - _fore[0].position).normalized * 0.06f;
            BatDir = Dir(p.Bat, 0.12f);
        }

        static void Aim(Transform bone, Transform child, Vector3 dir, float w)
            => bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(child.position - bone.position, dir), w) * bone.rotation;
    }

    /// After the game has turned the spine of the figure.
    [HarmonyPatch(typeof(PlayerAnimation), "LateUpdate")]
    static class PatchAnimation
    {
        static void Postfix(PlayerAnimation __instance) { if (SwingGame.Current != null) SwingGame.Current.Posture(__instance); }
    }
}
