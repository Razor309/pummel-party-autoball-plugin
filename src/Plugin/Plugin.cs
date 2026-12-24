using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Sideswipe.Core;

namespace Sideswipe
{
    [BepInPlugin("freizeit.sideswipe", "Sideswipe", "0.2.1")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        static ConfigEntry<bool> _enabled, _bots, _diagnose;
        static ConfigEntry<string> _modName;
        static readonly ConfigEntry<float>[] Values = new ConfigEntry<float>[(int)P.Count];

        internal static bool BotsPlay => _bots.Value;
        internal static bool Diagnose => _diagnose.Value;

        void Awake()
        {
            Log = Logger;
            _enabled = Config.Bind("Allgemein", "Aktiv", true, "Plugin ein- oder ausschalten (wirkt nach Neustart)");
            _modName = Config.Bind("Allgemein", "ModName", "MCP_Sideswipe", "Das Plugin greift nur in Minigame-Mods ein, deren Name so beginnt");
            _bots = Config.Bind("Allgemein", "BotsSpielenMit", true, "Einfache Gegner steuern, damit man allein testen kann");
            _diagnose = Config.Bind("Allgemein", "Diagnose", false, "Schreibt laufend Werte des eigenen Autos ins Log, nur zur Fehlersuche");
            for (int i = 0; i < Values.Length; i++)
            {
                var d = Params.Defs[i];
                Values[i] = Config.Bind(d.Section, ((P)i).ToString(), d.Default,
                    new ConfigDescription(d.Text, new AcceptableValueRange<float>(d.Min, d.Max)));
            }
            if (!_enabled.Value) { Log.LogInfo("Sideswipe ist in der Konfiguration abgeschaltet."); return; }

            // All or nothing: after a game update a half patched game would be worse than none.
            var harmony = new Harmony("freizeit.sideswipe");
            try { Install(harmony); Log.LogInfo("Sideswipe bereit."); }
            catch (Exception e)
            {
                harmony.UnpatchSelf();
                Log.LogError("Sideswipe passt nicht zu dieser Spielversion und bleibt aus: " + e);
            }
        }

        internal static void Install(Harmony harmony)
        {
            // Looks up all private game fields now. If one is missing, this fails here and not later in a normal game.
            foreach (var t in new[] { typeof(NetBridge), typeof(PatchInitialize), typeof(SideswipeGame) })
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(t.TypeHandle);
            harmony.PatchAll(typeof(Plugin).Assembly);
        }

        /// <summary>Reads the config file again, so values can be changed between two rounds without a restart.</summary>
        internal static Params ReadParams()
        {
            Values[0].ConfigFile.Reload();
            var p = new Params();
            for (int i = 0; i < Values.Length; i++) p[(P)i] = Values[i].Value;
            return p.Sanitize();
        }

        internal static bool IsSideswipeMod(string name)
            => !string.IsNullOrEmpty(name) && name.StartsWith(_modName.Value, StringComparison.OrdinalIgnoreCase);
    }
}
