using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace SlapParty
{
    // Always after Sideswipe: both append a network message, and its number must be the same on every machine.
    [BepInPlugin("freizeit.slapparty", "Slap Party", "0.3.1")]
    [BepInDependency("freizeit.sideswipe", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        static ConfigEntry<bool> _enabled, _bots, _diagnose, _test;
        static ConfigEntry<string> _modName;
        internal static bool BotsPlay => _bots.Value;
        internal static bool TestMode => _test.Value;
        internal static bool Diagnose => _diagnose.Value;

        void Awake()
        {
            Log = Logger;
            _enabled = Config.Bind("Allgemein", "Aktiv", true, "Plugin ein- oder ausschalten (wirkt nach Neustart)");
            _modName = Config.Bind("Allgemein", "ModName", "MCP_Slap_Party_2", "Das Plugin greift nur in Minigame-Mods ein, deren Name so beginnt");
            _bots = Config.Bind("Allgemein", "BotsSpielenMit", true, "Einfache Gegner steuern, damit man allein testen kann");
            _diagnose = Config.Bind("Allgemein", "Diagnose", false, "Schreibt Tasten und Zustand der eigenen Figur ins Log, nur zur Fehlersuche");
            _test = Config.Bind("Allgemein", "Testmodus", false, "Nur zur Entwicklung: Figur 1 spielt Tastenfolgen aus BepInEx\\config\\slapparty-test.txt ab");
            Controls.Bind(Config);
            if (!_enabled.Value) { Log.LogInfo("Slap Party ist in der Konfiguration abgeschaltet."); return; }

            // All or nothing: after a game update a half patched game would be worse than none.
            var harmony = new Harmony("freizeit.slapparty");
            try { Install(harmony); Log.LogInfo("Slap Party bereit."); }
            catch (Exception e) { harmony.UnpatchSelf(); Log.LogError("Slap Party passt nicht zu dieser Spielversion und bleibt aus: " + e); }
        }

        internal static void Install(Harmony harmony)
        {
            // Looks up all private game fields now. If one is missing, this fails here and not later in a normal game.
            foreach (var t in new[] { typeof(NetBridge), typeof(PatchInitialize), typeof(SlapGame) })
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(t.TypeHandle);
            harmony.PatchAll(typeof(Plugin).Assembly);
        }

        internal static bool IsOurMod(string name) => !string.IsNullOrEmpty(name) && name.StartsWith(_modName.Value, StringComparison.OrdinalIgnoreCase);
    }
}
