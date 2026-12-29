using System;
using HarmonyLib;
using ZP.Net;

namespace Sideswipe
{
    // Every patch does nothing unless a Sideswipe game is running.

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
                if (Plugin.IsOurMod(name, out bool hoops)) __instance.gameObject.AddComponent<SideswipeGame>().Begin(__instance, name, hoops);
            }
            catch (Exception e) { Plugin.Log.LogError("Sideswipe konnte nicht starten: " + e); }
        }
    }

    [HarmonyPatch(typeof(CharacterMover), nameof(CharacterMover.Move))]
    static class PatchMove
    {
        static bool Prefix(CharacterMover __instance, float deltaTime)
            => SideswipeGame.Current == null || !SideswipeGame.Current.DriveCar(__instance, deltaTime);
    }

    /// The boost sits on the item button. Without this the car would also punch while boosting.
    /// Must be the version of SimpleModPlayer: only that one knows about stuns.
    [HarmonyPatch(typeof(SimpleModPlayer), "CanDoActions")]
    static class PatchCanDoActions
    {
        static void Postfix(SimpleModPlayer __instance, ref bool __result)
        {
            if (SideswipeGame.Current != null && SideswipeGame.Current.TakeControl(__instance, __result)) __result = false;
        }
    }
}
