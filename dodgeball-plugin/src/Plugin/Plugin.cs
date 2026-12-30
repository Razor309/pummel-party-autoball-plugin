using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Dodgeball.Core;
using HarmonyLib;

namespace Dodgeball
{
    [BepInPlugin("freizeit.dodgeball", "Dodgeball", "0.4.2")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        static ConfigEntry<bool> _enabled, _diagnose, _preview;
        static ConfigEntry<string> _modName, _bots;
        static readonly List<(FieldInfo Field, ConfigEntryBase Entry)> Values = new List<(FieldInfo, ConfigEntryBase)>();
        internal static bool Preview => _preview.Value;
        internal static bool Diagnose => _diagnose.Value;

        void Awake()
        {
            Log = Logger;
            _enabled = Config.Bind("Allgemein", "Aktiv", true, "Plugin ein- oder ausschalten (wirkt nach Neustart)");
            _modName = Config.Bind("Allgemein", "ModName", "MCP_Dodgeball", "Das Plugin greift nur in Minigame-Mods ein, deren Name so beginnt");
            _bots = Config.Bind("Allgemein", "Botstaerke", "Spiel", "Spiel = Schwierigkeit aus der Lobby, sonst Leicht, Mittel oder Schwer");
            _preview = Config.Bind("Allgemein", "Zielvorschau", true, "Kleine Markierung ueber dem, den die Rakete nach deinem Schlag voraussichtlich jagt. Gilt nur fuer deinen Bildschirm");
            _diagnose = Config.Bind("Allgemein", "Diagnose", false, "Schreibt jedes Ereignis der Raketen, jeden Druck zum Zurueckschlagen und die Kamera ins Log, nur zur Fehlersuche");
            Controls.Bind(Config);
            BindValues();
            if (!_enabled.Value) { Log.LogInfo("Dodgeball ist in der Konfiguration abgeschaltet."); return; }

            // All or nothing: after a game update a half patched game would be worse than none.
            var harmony = new Harmony("freizeit.dodgeball");
            try { Install(harmony); Log.LogInfo("Dodgeball bereit."); }
            catch (Exception e) { harmony.UnpatchSelf(); Log.LogError("Dodgeball passt nicht zu dieser Spielversion und bleibt aus: " + e); }
        }

        internal static void Install(Harmony harmony)
        {
            // Looks up all private game fields now. If one is missing, this fails here and not later in a normal game.
            foreach (var t in new[] { typeof(NetBridge), typeof(PatchInitialize), typeof(DodgeballGame) })
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(t.TypeHandle);
            harmony.PatchAll(typeof(Plugin).Assembly);
        }

        /// Every number of the game can be changed in the file. Only those of the host count, he sends them to all others.
        void BindValues()
        {
            var original = new Tuning();
            foreach (var f in typeof(Tuning).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                const string hint = "Es gelten die Werte des Hosts. Laengen in Einheiten (Figur 1,75 hoch), Zeiten in Sekunden, Winkel in Grad";
                object value = f.GetValue(original);
                Values.Add((f, value is int i ? Config.Bind("Werte", f.Name, i, hint) : (ConfigEntryBase)Config.Bind("Werte", f.Name, (float)value, hint)));
            }
        }

        internal static Tuning ReadValues()
        {
            var t = new Tuning();
            foreach (var (field, entry) in Values) field.SetValue(t, entry.BoxedValue);
            if (Setup.TryRead(Setup.Write(t), new Tuning())) return t;
            Log.LogWarning("Unter [Werte] steht etwas Unmoegliches, es gelten die Vorgaben.");
            return new Tuning();
        }

        internal static Skill BotSkill(BotDifficulty lobby)
        {
            switch (_bots.Value.Trim().ToLowerInvariant())
            {
                case "leicht": return Skill.Easy;
                case "mittel": return Skill.Medium;
                case "schwer": return Skill.Hard;
                default: return lobby == BotDifficulty.Easy ? Skill.Easy : lobby == BotDifficulty.Hard ? Skill.Hard : Skill.Medium;
            }
        }

        internal static bool IsOurMod(string name) => !string.IsNullOrEmpty(name) && name.StartsWith(_modName.Value, StringComparison.OrdinalIgnoreCase);
    }
}
