using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Scheibenkick.Core;

namespace Scheibenkick
{
    [BepInPlugin("freizeit.scheibenkick", "Scheibenkick", "0.1.3")]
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
            var file = new ConfigFile(Path.Combine(Paths.ConfigPath, "freizeit.scheibenkick.cfg"), true, MetadataHelper.GetMetadata(this));
            _enabled = file.Bind("Allgemein", "Aktiv", true, "Plugin ein- oder ausschalten (wirkt nach Neustart)");
            _modName = file.Bind("Allgemein", "ModName", "MCP_Scheibenkick", "Das Plugin greift nur in Minigame-Mods ein, deren Name so beginnt");
            _bots = file.Bind("Allgemein", "BotsSpielenMit", true, "Bots steuern ihre Scheiben (aus = sie bleiben stehen)");
            _diagnose = file.Bind("Allgemein", "Diagnose", false, "Schreibt jede Sekunde Werte zu Spielstand und Online-Abgleich ins Log, nur zur Fehlersuche");
            Controls.Bind(file);
            for (int i = 0; i < Values.Length; i++)
            {
                var d = Params.Defs[i];
                Values[i] = file.Bind(d.Section, ((P)i).ToString(), d.Default,
                    new ConfigDescription(d.Text, new AcceptableValueRange<float>(d.Min, d.Max)));
            }
            if (!_enabled.Value) { Log.LogInfo("Scheibenkick ist in der Konfiguration abgeschaltet."); return; }

            // All or nothing: after a game update a half patched game would be worse than none.
            var harmony = new Harmony("freizeit.scheibenkick");
            try { Install(harmony); Log.LogInfo("Scheibenkick bereit."); }
            catch (Exception e)
            {
                harmony.UnpatchSelf();
                Log.LogError("Scheibenkick passt nicht zu dieser Spielversion und bleibt aus: " + e);
            }
        }

        internal static void Install(Harmony harmony)
        {
            // Looks up all private game fields now. If one is missing, this fails here and not later in a normal game.
            foreach (var t in new[] { typeof(NetBridge), typeof(PatchInitialize), typeof(KickGame) })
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

        internal static bool IsOurMod(string name)
            => !string.IsNullOrEmpty(name) && name.StartsWith(_modName.Value, StringComparison.OrdinalIgnoreCase);
    }
}
