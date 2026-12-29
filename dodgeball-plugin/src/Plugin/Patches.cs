using System;
using HarmonyLib;
using ZP.Net;

namespace Dodgeball
{
    // Every patch does nothing unless a Dodgeball game is running.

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
                if (Plugin.IsOurMod(name)) __instance.gameObject.AddComponent<DodgeballGame>().Begin(__instance, name);
            }
            catch (Exception e) { Plugin.Log.LogError("Dodgeball konnte nicht starten: " + e); }
        }
    }

    /// The game moves everybody itself. We only change speed, and where the bots go.
    [HarmonyPatch(typeof(CharacterMover), nameof(CharacterMover.Move))]
    static class PatchMove
    {
        static void Prefix(CharacterMover __instance, ref CharacterMoverInput __0) => DodgeballGame.Current?.Steer(__instance, ref __0);
    }

    /// Bots do not think for themselves here. Must be the version of SimpleModPlayer: only that one knows about stuns.
    [HarmonyPatch(typeof(SimpleModPlayer), "CanDoActions")]
    static class PatchCanDoActions
    {
        static void Postfix(SimpleModPlayer __instance, ref bool __result)
        {
            if (DodgeballGame.Current != null && DodgeballGame.Current.IsBot(__instance)) __result = false;
        }
    }

    /// Turning the camera stays with the game, with its settings for mouse and controller. Only where it stands is ours.
    [HarmonyPatch(typeof(ThirdPersonCamera), nameof(ThirdPersonCamera.UpdateCamera))]
    static class PatchCamera
    {
        static void Postfix(ThirdPersonCamera __instance) => DodgeballGame.Current?.PlaceCamera(__instance);
    }
}
