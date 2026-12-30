using System;
using HarmonyLib;
using ZP.Net;

namespace Farbflucht
{
    // Every patch does nothing unless a race of ours is running.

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
                if (Plugin.IsOurMod(name)) __instance.gameObject.AddComponent<RaceGame>().Begin(__instance, name);
            }
            catch (Exception e) { Plugin.Log.LogError("Farbflucht konnte nicht starten: " + e); }
        }
    }

    [HarmonyPatch(typeof(CharacterMover), nameof(CharacterMover.Move))]
    static class PatchMove
    {
        static bool Prefix(CharacterMover __instance) => RaceGame.Current == null || !RaceGame.Current.Drive(__instance);
    }

    /// All buttons belong to us, otherwise the figure would also do the game's own jump and punch.
    /// Must be the version of SimpleModPlayer: only that one knows about stuns.
    [HarmonyPatch(typeof(SimpleModPlayer), "CanDoActions")]
    static class PatchCanDoActions
    {
        static void Postfix(SimpleModPlayer __instance, ref bool __result)
        {
            if (RaceGame.Current != null && RaceGame.Current.TakeControl(__instance, __result)) __result = false;
        }
    }
}
