using System;
using HarmonyLib;
using ZP.Net;

namespace Pfeilhagel
{
    // Every patch does nothing unless a game of ours is running.

    [HarmonyPatch(typeof(NetObjectManager), nameof(NetObjectManager.ParseTypes))]
    static class PatchParseTypes
    {
        static void Postfix(NetObjectManager __instance)
        {
            try { NetBridge.Register(__instance); }
            catch (Exception e) { Plugin.Log.LogError("Nachricht konnte nicht angemeldet werden: " + e); }
        }
    }

    [HarmonyPatch(typeof(SimpleModController), nameof(SimpleModController.InitializeMinigame))]
    static class PatchInitialize
    {
        static readonly AccessTools.FieldRef<SimpleModController, MinigameMod> Mod = AccessTools.FieldRefAccess<SimpleModController, MinigameMod>("m_mod");

        static void Postfix(SimpleModController __instance)
        {
            try
            {
                string name = Mod(__instance)?.GetModName();
                if (Plugin.IsOurMod(name)) __instance.gameObject.AddComponent<HailGame>().Begin(__instance, name);
            }
            catch (Exception e) { Plugin.Log.LogError("Pfeilhagel konnte nicht starten: " + e); }
        }
    }

    [HarmonyPatch(typeof(CharacterMover), nameof(CharacterMover.Move))]
    static class PatchMove { static bool Prefix(CharacterMover __instance) => HailGame.Current == null || !HailGame.Current.Drive(__instance); }

    /// All buttons belong to us. Must be the version of SimpleModPlayer: only that one knows about stuns.
    [HarmonyPatch(typeof(SimpleModPlayer), "CanDoActions")]
    static class PatchCanDoActions
    {
        static void Postfix(SimpleModPlayer __instance, ref bool __result) { if (HailGame.Current != null && HailGame.Current.TakeControl(__instance, __result)) __result = false; }
    }

    /// We write the names ourselves, together with the arrows.
    [HarmonyPatch(typeof(SimpleModPlayer), "ShouldShowPlayerNameTag")]
    static class PatchNameTag
    {
        static void Postfix(SimpleModPlayer __instance, ref bool __result) { if (HailGame.Current != null && HailGame.Current.Knows(__instance)) __result = false; }
    }

    /// After the game has animated a figure.
    [HarmonyPatch(typeof(PlayerAnimation), "LateUpdate")]
    static class PatchAnimation { static void Postfix(PlayerAnimation __instance) { if (HailGame.Current != null) HailGame.Current.Posture(__instance); } }
}
