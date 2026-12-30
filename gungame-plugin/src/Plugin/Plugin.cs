using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using GunGame.Core;
using HarmonyLib;

namespace GunGame
{
    [BepInPlugin("freizeit.waffenleiter", "Waffenleiter", "0.2.1")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        static ConfigEntry<bool> _enabled, _diagnose;
        static ConfigEntry<string> _modName;
        static ConfigEntry<int> _startLevel;
        static readonly List<(FieldInfo Field, ConfigEntryBase Entry)> Values = new List<(FieldInfo, ConfigEntryBase)>();
        internal static bool Diagnose => _diagnose.Value;
        internal static int StartLevel => _startLevel.Value;

        void Awake()
        {
            Log = Logger;
            _enabled = Config.Bind("Allgemein", "Aktiv", true, "Plugin ein- oder ausschalten (wirkt nach Neustart)");
            _modName = Config.Bind("Allgemein", "ModName", "MCP_Waffenleiter", "Das Plugin greift nur in Minigame-Mods ein, deren Name so beginnt");
            _startLevel = Config.Bind("Test", "Startstufe", 1, "Nur zum Testen, zaehlt beim Host: alle beginnen mit dieser Waffe (1 bis 7)");
            _diagnose = Config.Bind("Test", "Diagnose", false, "Schreibt jeden Tod, jeden Stich und jeden Waffentausch ins Log, nur zur Fehlersuche");
            Controls.Bind(Config);
            BindValues();
            if (!_enabled.Value) { Log.LogInfo("Waffenleiter ist in der Konfiguration abgeschaltet."); return; }

            // All or nothing: after a game update a half patched game would be worse than none.
            var harmony = new Harmony("freizeit.waffenleiter");
            try { Install(harmony); Log.LogInfo("Waffenleiter bereit."); }
            catch (Exception e) { harmony.UnpatchSelf(); Log.LogError("Waffenleiter passt nicht zu dieser Spielversion und bleibt aus: " + e); }
        }

        internal static void Install(Harmony harmony)
        {
            // Looks up all private game fields now. If one is missing, this fails here and not later in a normal game.
            foreach (var t in new[] { typeof(NetBridge), typeof(PatchInitialize), typeof(Man), typeof(Game) })
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(t.TypeHandle);
            harmony.PatchAll(typeof(Plugin).Assembly);
        }

        /// Every number can be changed in the file. Only those of the host count, he sends them to all others.
        void BindValues()
        {
            var original = new Tuning();
            foreach (var f in typeof(Tuning).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                const string hint = "Es gelten die Werte des Hosts. Laengen in Metern, Zeiten in Sekunden, Winkel in Grad, Spieler haben 10 Leben";
                object value = f.GetValue(original);
                Values.Add((f, value is int i ? Config.Bind("Werte", f.Name, i, hint) : (ConfigEntryBase)Config.Bind("Werte", f.Name, (float)value, hint)));
            }
        }

        internal static Tuning ReadValues()
        {
            var t = new Tuning();
            foreach (var (field, entry) in Values) field.SetValue(t, entry.BoxedValue);
            if (Wire.TrySetup(Wire.Setup(t), new Tuning())) return t;
            Log.LogWarning("Unter [Werte] steht etwas Unmoegliches, es gelten die Vorgaben.");
            return new Tuning();
        }

        internal static bool IsOurMod(string name) => !string.IsNullOrEmpty(name) && name.StartsWith(_modName.Value, StringComparison.OrdinalIgnoreCase);

        /// An error of ours must never stop the game. Written once per place, not in every picture.
        static readonly HashSet<string> Told = new HashSet<string>();
        internal static void Guard(string what, Action a)
        {
            try { a(); }
            catch (Exception e) { if (Told.Add(what)) Log.LogError(what + ": " + e); }
        }
    }
}
