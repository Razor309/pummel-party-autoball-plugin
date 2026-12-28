using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Sideswipe.Core;
using UnityEngine;

namespace Sideswipe
{
    [BepInPlugin("freizeit.sideswipe", "Sideswipe", "0.3.1")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        static ConfigEntry<bool> _enabled, _bots, _diagnose;
        static ConfigEntry<string> _modName, _rollPad, _snapPad;
        static ConfigEntry<KeyCode> _rollKey, _snapKey;
        static readonly ConfigEntry<float>[] Values = new ConfigEntry<float>[(int)P.Count];

        internal static bool BotsPlay => _bots.Value;
        internal static bool Diagnose => _diagnose.Value;
        internal static KeyCode RollKey => _rollKey.Value;
        internal static KeyCode SnapKey => _snapKey.Value;
        internal static string RollPad => _rollPad.Value;
        internal static string SnapPad => _snapPad.Value;

        void Awake()
        {
            Log = Logger;
            // A file of its own: the values of version 0.3.0 are still in the old one. They were estimates, the new ones are measured.
            var file = new ConfigFile(Path.Combine(Paths.ConfigPath, "freizeit.autoball4.cfg"), true, MetadataHelper.GetMetadata(this));
            _enabled = file.Bind("Allgemein", "Aktiv", true, "Plugin ein- oder ausschalten (wirkt nach Neustart)");
            _modName = file.Bind("Allgemein", "ModName", "MCP_Sideswipe", "Das Plugin greift nur in Minigame-Mods ein, deren Name so beginnt");
            _bots = file.Bind("Allgemein", "BotsSpielenMit", true, "Einfache Gegner steuern, damit man allein testen kann");
            _diagnose = file.Bind("Allgemein", "Diagnose", false, "Schreibt laufend Werte des eigenen Autos ins Log, nur zur Fehlersuche");
            _rollKey = file.Bind("Steuerung", "AirRollTaste", KeyCode.LeftShift, "Tastatur: Air Roll, solange die Taste gehalten wird");
            _snapKey = file.Bind("Steuerung", "HalbeRolleTaste", KeyCode.E, "Tastatur: halbe Rolle");
            _rollPad = file.Bind("Steuerung", "AirRollKnopf", "Left Shoulder,Left Bumper,L1,LB", "Controller: Air Roll halten. Mehrere Namen mit Komma, weil jeder Controller sie anders nennt (die Namen stehen beim Spielen im Log)");
            _snapPad = file.Bind("Steuerung", "HalbeRolleKnopf", "Left Trigger,L2,LT", "Controller: halbe Rolle");
            for (int i = 0; i < Values.Length; i++)
            {
                var d = Params.Defs[i];
                Values[i] = file.Bind(d.Section, ((P)i).ToString(), d.Default,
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
