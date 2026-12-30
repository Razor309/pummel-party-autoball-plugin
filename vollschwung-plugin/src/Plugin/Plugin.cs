using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using Vollschwung.Core;

namespace Vollschwung
{
    [BepInPlugin("freizeit.vollschwung", "Vollschwung", "0.2.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        static ConfigEntry<bool> _enabled, _diagnose, _flash, _warp, _fixed;
        static ConfigEntry<float> _shake, _music, _flashPower;
        static ConfigEntry<string> _modName, _bots;
        static readonly List<(FieldInfo Field, ConfigEntry<float> Entry)> Values = new List<(FieldInfo, ConfigEntry<float>)>();
        internal static bool Diagnose => _diagnose.Value;
        internal static bool Flash => _flash.Value;
        internal static float FlashPower => Mathf.Clamp01(_flashPower.Value);
        internal static bool WarpOn => _warp.Value;
        internal static bool FixedCamera => _fixed.Value;
        internal static float Shake => Mathf.Clamp(_shake.Value, 0, 2);
        internal static float MusicVolume => Mathf.Clamp01(_music.Value);

        void Awake()
        {
            Log = Logger;
            _enabled = Config.Bind("Allgemein", "Aktiv", true, Texts.SetEnabled);
            _modName = Config.Bind("Allgemein", "ModName", "MCP_Vollschwung", Texts.SetMod);
            _bots = Config.Bind("Allgemein", "Botstaerke", "Spiel", Texts.SetBots);
            _flash = Config.Bind("Bild", "WeisseBlitze", true, Texts.SetFlash);
            _flashPower = Config.Bind("Bild", "Blitzstaerke", Core.Flash.Most, Texts.SetFlashPower);
            _warp = Config.Bind("Bild", "Verzerrung", true, Texts.SetWarp);
            _shake = Config.Bind("Bild", "Wackeln", 1f, Texts.SetShake);
            _fixed = Config.Bind("Bild", "FesteKamera", false, Texts.SetFixed);
            _music = Config.Bind("Ton", "Musik", 0.35f, Texts.SetMusic);
            _diagnose = Config.Bind("Allgemein", "Diagnose", false, "Schreibt jedes Ereignis ins Log, nur zur Fehlersuche / Logs every event, for debugging only");
            Controls.Bind(Config);
            var original = new Tuning();
            foreach (var f in typeof(Tuning).GetFields(BindingFlags.Public | BindingFlags.Instance)) Values.Add((f, Config.Bind("Werte", f.Name, (float)f.GetValue(original), Texts.SetValues)));
            if (!_enabled.Value) { Log.LogInfo("Vollschwung ist in der Konfiguration abgeschaltet."); return; }

            // All or nothing: after a game update a half patched game would be worse than none.
            var harmony = new Harmony("freizeit.vollschwung");
            try { Install(harmony); Log.LogInfo("Vollschwung bereit."); }
            catch (Exception e) { harmony.UnpatchSelf(); Log.LogError("Vollschwung passt nicht zu dieser Spielversion und bleibt aus: " + e); }
        }

        internal static void Install(Harmony harmony)
        {
            // Looks up all private game fields now. If one is missing, this fails here and not later in a normal game.
            foreach (var t in new[] { typeof(NetBridge), typeof(PatchInitialize), typeof(SwingGame) })
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(t.TypeHandle);
            harmony.PatchAll(typeof(Plugin).Assembly);
        }

        internal static Tuning ReadValues()
        {
            var t = new Tuning();
            foreach (var (field, entry) in Values) field.SetValue(t, entry.Value);
            if (Wire.TrySetup(Wire.Setup(t), new Tuning())) return t;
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
