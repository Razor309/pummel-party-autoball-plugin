using System;
using GunGame.Core;
using HarmonyLib;
using UnityEngine;

namespace GunGame
{
    /// <summary>One player on this machine, and the private parts of the game's player that we need.</summary>
    sealed class Man
    {
        static readonly AccessTools.FieldRef<Movement, ThirdPersonCamera> Cam = AccessTools.FieldRefAccess<Movement, ThirdPersonCamera>("m_thirdPersonCam");
        static readonly AccessTools.FieldRef<SimpleModPlayer, Animator> Body = AccessTools.FieldRefAccess<SimpleModPlayer, Animator>("m_animator");
        static readonly AccessTools.FieldRef<SimpleModPlayer, RuntimeAnimatorController> Unarmed = AccessTools.FieldRefAccess<SimpleModPlayer, RuntimeAnimatorController>("m_idleAnimContr");
        static readonly AccessTools.FieldRef<SimpleModPlayer, Transform> RightHand = AccessTools.FieldRefAccess<SimpleModPlayer, Transform>("m_rightHandItemAttachmentTransform");
        static readonly AccessTools.FieldRef<ModItem, GameObject> HeldLook = AccessTools.FieldRefAccess<ModItem, GameObject>("m_heldItemGO");
        static readonly AccessTools.FieldRef<ModItem, SimpleModPlayer> Holder = AccessTools.FieldRefAccess<ModItem, SimpleModPlayer>("m_holdingPlayer");
        static readonly AccessTools.FieldRef<SimpleModPlayer, SimpleModWorldHealthBar> Health = AccessTools.FieldRefAccess<SimpleModPlayer, SimpleModWorldHealthBar>("m_worldHealthBar");
        static readonly AccessTools.FieldRef<SimpleModWorldHealthBar, UnityEngine.MeshRenderer> HealthPicture = AccessTools.FieldRefAccess<SimpleModWorldHealthBar, UnityEngine.MeshRenderer>("m_healthBarRenderer");
        static readonly Action<SimpleModPlayer> RefreshAnimator = AccessTools.MethodDelegate<Action<SimpleModPlayer>>(AccessTools.Method(typeof(SimpleModPlayer), "UpdateAnimatorController"));
        static readonly Func<SimpleModPlayer, ModItemSlot, ModItem> InHand = AccessTools.MethodDelegate<Func<SimpleModPlayer, ModItemSlot, ModItem>>(AccessTools.Method(typeof(SimpleModPlayer), "GetItem"));
        static readonly System.Reflection.MethodInfo Melee = AccessTools.Method(typeof(SimpleModPlayer), "StartMelee");

        public readonly SimpleModPlayer Player;
        public readonly short Id;
        public readonly Knife Knife = new Knife();
        public readonly Controls Controls = new Controls();
        public readonly Notice Big = new Notice(), Strip = new Notice();
        public BotKnife BotKnife;
        public View View;
        public bool LastMeleeWasStab;
        public float EmptySince = -1;
        readonly Rungs _rungs;
        GameObject _blade;
        float _bladeUntil = -1;

        public Man(SimpleModPlayer p, Rungs rungs, int seed) { Player = p; _rungs = rungs; Id = p.GamePlayer.GlobalID; BotKnife = new BotKnife(seed); }

        public bool IsBot => Player.GamePlayer.IsAI;
        public ThirdPersonCamera Camera => Cam(Player);
        public ModItem Item => InHand(Player, ModItemSlot.RightHand);
        public int Held { get { var i = Item; return i == null ? 0 : Game.LevelOf(i); } }
        public int Level => _rungs.LevelOf(Player.Score);
        public int Left => _rungs.Left(Player.Score);

        public static SimpleModPlayer HolderOf(ModItem i) => Holder(i);

        /// Only for whoever moves this player: his machine decides whether he hits, all others see it.
        public void Stab(Tuning t)
        {
            var item = Item;
            if (item != null) item.NotUsingItem(Player);                // a running beam would go on
            Knife.Stab(Time.time);
            Melee.Invoke(Player, new object[] { true, t.StabDamage, t.StabReach / 2, 0f, t.StabSwing, WeaponMeleeAnimation.Stab });
        }

        /// The animations for holding a gun need not know a stab. So the figure gets the empty-handed ones as long as the blade shows,
        /// the same the game uses for its own knives.
        public void ShowBlade(Look look, float seconds)
        {
            if (_blade == null) _blade = look.Blade(RightHand(Player));
            _blade.transform.SetParent(RightHand(Player), false);
            _blade.SetActive(true);
            _bladeUntil = Time.time + seconds;
            var body = Body(Player);
            if (body != null && body.runtimeAnimatorController != Unarmed(Player)) body.runtimeAnimatorController = Unarmed(Player);
            HideGun(true);
        }

        /// Right before this camera takes its picture. The game switches the whole object on and off, we only its picture, so we do not get in each other's way.
        public void ShowHealthBar(Camera cam)
        {
            var bar = Player == null ? null : Health(Player);
            var picture = bar == null ? null : HealthPicture(bar);
            if (picture == null) return;
            bool shown = HealthBars.Shown(View != null && View.Is(cam), Vector3.Distance(cam.transform.position, picture.transform.position));
            if (picture.enabled != shown) picture.enabled = shown;
        }

        /// After the game has moved everybody.
        public void Step()
        {
            if (_bladeUntil < 0) return;
            if (Time.time < _bladeUntil && !Player.IsDead) { HideGun(true); return; }     // a new weapon may have come into the hand meanwhile
            PutBladeAway();
        }

        void PutBladeAway()
        {
            _bladeUntil = -1;
            if (_blade != null) _blade.SetActive(false);
            HideGun(false);
            if (Body(Player) != null) RefreshAnimator(Player);
        }

        void HideGun(bool hide)
        {
            var item = Item;
            var look = item == null ? null : HeldLook(item);
            if (look != null && look.activeSelf == hide) look.SetActive(!hide);
        }

        public void Drop(ModItem item) => Player.BeginDropItem(item, true);

        public void Destroy()
        {
            if (_blade != null) UnityEngine.Object.Destroy(_blade);
            View?.Destroy();
        }
    }
}
