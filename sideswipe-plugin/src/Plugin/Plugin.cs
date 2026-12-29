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
    [BepInPlugin("freizeit.sideswipe", "Sideswipe", "0.5.3")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        static ConfigEntry<bool> _enabled, _bots, _diagnose;
        static ConfigEntry<string> _modName, _hoopsName, _rollPad, _snapPad;
        static ConfigEntry<KeyCode> _rollKey, _snapKey;
        static ConfigFile _goalsFile, _hoopsFile;
        static readonly ConfigEntry<float>[] GoalValues = new ConfigEntry<float>[(int)P.Count], HoopValues = new ConfigEntry<float>[(int)P.Count];     // null = has no meaning in this mode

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
            var file = _goalsFile = new ConfigFile(Path.Combine(Paths.ConfigPath, "freizeit.autoball4.cfg"), true, MetadataHelper.GetMetadata(this));
            _enabled = file.Bind("Allgemein", "Aktiv", true, "Plugin ein- oder ausschalten (wirkt nach Neustart)");
            _modName = file.Bind("Allgemein", "ModName", "MCP_Sideswipe", "Das Plugin greift nur in Minigame-Mods ein, deren Name so beginnt");
            _hoopsName = file.Bind("Allgemein", "KorbModName", "MCP_Hoops", "Minigame-Mods, deren Name so beginnt, werden mit Körben statt Toren gespielt. Deren Werte stehen in freizeit.autokorb1.cfg");
            _bots = file.Bind("Allgemein", "BotsSpielenMit", true, "Einfache Gegner steuern, damit man allein testen kann");
            _diagnose = file.Bind("Allgemein", "Diagnose", false, "Schreibt laufend Werte des eigenen Autos ins Log, nur zur Fehlersuche");
            _rollKey = file.Bind("Steuerung", "AirRollTaste", KeyCode.LeftShift, "Tastatur: Air Roll, solange die Taste gehalten wird");
            _snapKey = file.Bind("Steuerung", "HalbeRolleTaste", KeyCode.E, "Tastatur: halbe Rolle");
            _rollPad = file.Bind("Steuerung", "AirRollKnopf", "Left Shoulder,Left Bumper,L1,LB", "Controller: Air Roll halten. Mehrere Namen mit Komma, weil jeder Controller sie anders nennt (die Namen stehen beim Spielen im Log)");
            _snapPad = file.Bind("Steuerung", "HalbeRolleKnopf", "Left Trigger,L2,LT", "Controller: halbe Rolle");
            BindValues(file, GoalValues, new Params());
            _hoopsFile = new ConfigFile(Path.Combine(Paths.ConfigPath, "freizeit.autokorb1.cfg"), true, MetadataHelper.GetMetadata(this));
            BindValues(_hoopsFile, HoopValues, Params.ForHoops());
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

        static void BindValues(ConfigFile file, ConfigEntry<float>[] values, Params start)
        {
            for (int i = 0; i < values.Length; i++)
            {
                if (!Params.Used((P)i, start.Hoops)) continue;
                var d = Params.Defs[i];
                values[i] = file.Bind(d.Section, ((P)i).ToString(), start[(P)i],
                    new ConfigDescription(d.Text, new AcceptableValueRange<float>(d.Min, d.Max)));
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
        internal static Params ReadParams(bool hoops)
        {
            _goalsFile.Reload(); if (hoops) _hoopsFile.Reload();      // the first one also holds the keys and switches of both modes
            var p = hoops ? Params.ForHoops() : new Params(); var values = hoops ? HoopValues : GoalValues;
            for (int i = 0; i < values.Length; i++) if (values[i] != null) p[(P)i] = values[i].Value;
            return p.Sanitize();
        }

        /// <summary>The name of the mod decides which of the two modes is played.</summary>
        internal static bool IsOurMod(string name, out bool hoops)
        {
            hoops = Starts(name, _hoopsName.Value);
            return hoops || Starts(name, _modName.Value);
        }

        static bool Starts(string name, string with)
            => !string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(with) && name.StartsWith(with, StringComparison.OrdinalIgnoreCase);
    }
}
