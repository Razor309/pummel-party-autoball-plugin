using System;
using HarmonyLib;
using ModSystem.Logic;
using ZP.Net;

namespace GunGame
{
    // Every patch does nothing unless a Weapon Ladder game is running.

    [HarmonyPatch(typeof(NetObjectManager), nameof(NetObjectManager.ParseTypes))]
    static class PatchParseTypes
    {
        static void Postfix(NetObjectManager __instance) => Plugin.Guard("Nachricht konnte nicht angemeldet werden", () => NetBridge.Register(__instance));
    }

    [HarmonyPatch(typeof(SimpleModController), nameof(SimpleModController.InitializeMinigame))]
    static class PatchInitialize
    {
        static readonly AccessTools.FieldRef<SimpleModController, MinigameMod> Mod = AccessTools.FieldRefAccess<SimpleModController, MinigameMod>("m_mod");

        static void Postfix(SimpleModController __instance) => Plugin.Guard("Waffenleiter konnte nicht starten", () =>
        {
            string name = Mod(__instance)?.GetModName();
            if (Plugin.IsOurMod(name)) __instance.gameObject.AddComponent<Game>().Begin(__instance, name);
        });
    }

    /// The editor cannot set damage, spread and so on. Must happen before Start, which loads sound and trail to match.
    [HarmonyPatch(typeof(WeaponComponent), "Start")]
    static class PatchWeapon
    {
        static void Prefix(WeaponComponent __instance) { var g = Game.Current; if (g != null) Plugin.Guard("Waffe nicht eingestellt", () => g.Equip(__instance)); }
    }

    /// No shot while the knife is out. Running must go on, that is why CanDoActions stays as it is.
    [HarmonyPatch(typeof(ModItem), "UseItem")]
    static class PatchUseItem
    {
        static bool Prefix(ModItem __instance, ref bool __result)
        {
            if (Game.Current == null || !Game.Current.GunLocked(__instance)) return true;
            __result = false;
            return false;
        }
    }

    /// Runs on every machine, for the stab from the back pocket and for the swing of the golden knife.
    [HarmonyPatch(typeof(SimpleModPlayer), "StartMelee")]
    static class PatchMelee
    {
        static void Prefix(SimpleModPlayer __instance, WeaponMeleeAnimation __5) { var g = Game.Current; var anim = __5; if (g != null) Plugin.Guard("Stich nicht gezeigt", () => g.OnMelee(__instance, anim)); }
    }

    /// A knife hit comes in here, a shot does not. That is how the host tells them apart.
    [HarmonyPatch(typeof(SimpleModPlayer), "OnExecuteTrigger")]
    static class PatchConfirmMelee
    {
        const int ConfirmHit = 3;
        internal static bool Inside;
        static void Prefix(ushort __1) { Inside = __1 == ConfirmHit; }
        static void Finalizer() { Inside = false; }
    }

    [HarmonyPatch(typeof(SimpleModPlayer), "KillPlayer")]
    static class PatchKill
    {
        static void Prefix(SimpleModPlayer __instance, out bool __state) { __state = !__instance.IsDead; }

        /// The game may refuse, for example right after a respawn. Only a real death counts.
        static void Postfix(SimpleModPlayer __instance, IEventReceiver __0, bool __state)
        {
            var g = Game.Current; var killer = __0 as SimpleModPlayer;
            if (g != null && __state && __instance.IsDead) Plugin.Guard("Tod nicht gezaehlt", () => g.OnDeath(__instance, killer, PatchConfirmMelee.Inside));
        }
    }

    [HarmonyPatch(typeof(CharacterMover), nameof(CharacterMover.Move))]
    static class PatchMove
    {
        static void Prefix(CharacterMover __instance) => Game.Current?.SetSpeed(__instance);
    }
}
