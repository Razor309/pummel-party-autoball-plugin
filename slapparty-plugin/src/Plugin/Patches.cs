using System;
using HarmonyLib;
using ZP.Net;

namespace SlapParty
{
    // Every patch does nothing unless a Slap Party 2 game is running.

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
        static readonly AccessTools.FieldRef<SimpleModController, MinigameMod> Mod =
            AccessTools.FieldRefAccess<SimpleModController, MinigameMod>("m_mod");

        static void Postfix(SimpleModController __instance)
        {
            try
            {
                string name = Mod(__instance)?.GetModName();
                if (Plugin.IsOurMod(name)) __instance.gameObject.AddComponent<SlapGame>().Begin(__instance, name);
            }
            catch (Exception e) { Plugin.Log.LogError("Slap Party konnte nicht starten: " + e); }
        }
    }

    [HarmonyPatch(typeof(CharacterMover), nameof(CharacterMover.Move))]
    static class PatchMove
    {
        static bool Prefix(CharacterMover __instance, float deltaTime)
            => SlapGame.Current == null || !SlapGame.Current.Drive(__instance);
    }

    /// All buttons belong to us. Without this the figure would also do the game's own punch.
    /// Must be the version of SimpleModPlayer: only that one knows about stuns.
    [HarmonyPatch(typeof(SimpleModPlayer), "CanDoActions")]
    static class PatchCanDoActions
    {
        static void Postfix(SimpleModPlayer __instance, ref bool __result)
        {
            if (SlapGame.Current != null && SlapGame.Current.TakeControl(__instance, __result)) __result = false;
        }
    }
}
