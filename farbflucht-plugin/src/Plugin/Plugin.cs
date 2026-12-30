using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using Farbflucht.Core;
using HarmonyLib;

namespace Farbflucht
{
    [BepInPlugin("freizeit.farbflucht", "Farbflucht", "0.4.1")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        static ConfigEntry<bool> _enabled, _bots, _botNames, _diagnose, _marks;
        static ConfigEntry<float> _music, _sounds;
        static ConfigEntry<string> _modName, _language;
        static readonly ConfigEntry<double>[] Values = new ConfigEntry<double>[(int)P.Count];

        internal static bool BotsPlay => _bots.Value;
        internal static bool BotNames => _botNames.Value;
        internal static bool Diagnose => _diagnose.Value;
        internal static bool Marks => _marks.Value;
        internal static float MusicVolume => _music.Value;
        internal static float SoundVolume => _sounds.Value;

        void Awake()
        {
            Log = Logger;
            var file = new ConfigFile(Path.Combine(Paths.ConfigPath, "freizeit.farbflucht.cfg"), true, MetadataHelper.GetMetadata(this));
            _enabled = file.Bind("Allgemein", "Aktiv", true, "Plugin ein- oder ausschalten (wirkt nach Neustart)");
            _modName = file.Bind("Allgemein", "ModName", "MCP_Farbflucht", "Das Plugin greift nur in Minigame-Mods ein, deren Name so beginnt");
            _language = file.Bind("Allgemein", "Sprache", "auto", new ConfigDescription("Sprache der Texte. auto = wie das Spiel (Deutsch oder sonst Englisch)", new AcceptableValueList<string>("auto", "de", "en")));
            _bots = file.Bind("Allgemein", "BotsSpielenMit", true, "Bots rennen mit (aus = sie bleiben stehen)");
            _botNames = file.Bind("Allgemein", "NamenDerBots", false, "Auch über den Bots Namen zeigen");
            _diagnose = file.Bind("Allgemein", "Diagnose", false, "Schreibt jede Sekunde Werte zum Rennen ins Log, nur zur Fehlersuche");
            _marks = file.Bind("Bild", "Muster", true, "Muster auf Balken und Hintergrund, damit man die Farben auch ohne Farbsehen unterscheiden kann");
            _music = file.Bind("Ton", "Musik", 0.35f, new ConfigDescription("Lautstärke der Musik. Dazu gilt der Musikregler des Spiels", new AcceptableValueRange<float>(0, 1)));
            _sounds = file.Bind("Ton", "Geraeusche", 0.6f, new ConfigDescription("Lautstärke der Geräusche. Dazu gilt der Regler des Spiels", new AcceptableValueRange<float>(0, 1)));
            Controls.Bind(file);
            for (int i = 0; i < Values.Length; i++)
            {
                var d = Params.Defs[i];
                Values[i] = file.Bind(d.Section, ((P)i).ToString(), d.Default, new ConfigDescription(d.Text, new AcceptableValueRange<double>(d.Min, d.Max)));
            }
            if (!_enabled.Value) { Log.LogInfo("Farbflucht ist in der Konfiguration abgeschaltet."); return; }

            // All or nothing: after a game update a half patched game would be worse than none.
            var harmony = new Harmony("freizeit.farbflucht");
            try { Install(harmony); Art.Prepare(); Log.LogInfo("Farbflucht bereit."); }
            catch (Exception e) { harmony.UnpatchSelf(); Log.LogError("Farbflucht passt nicht zu dieser Spielversion und bleibt aus: " + e); }
        }

        internal static void Install(Harmony harmony)
        {
            // Looks up all private game fields now. If one is missing, this fails here and not later in a normal game.
            foreach (var t in new[] { typeof(PatchInitialize), typeof(NetBridge), typeof(RaceGame) })
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(t.TypeHandle);
            harmony.PatchAll(typeof(Plugin).Assembly);
        }

        /// <summary>Reads the config file again, so values can be changed between two games without a restart.</summary>
        internal static Params ReadParams()
        {
            Values[0].ConfigFile.Reload();
            Texts.Choose(_language.Value);
            var p = new Params();
            for (int i = 0; i < Values.Length; i++) p[(P)i] = Values[i].Value;
            return p.Sanitize();
        }

        internal static bool IsOurMod(string name) => !string.IsNullOrEmpty(name) && name.StartsWith(_modName.Value, StringComparison.OrdinalIgnoreCase);
    }
}
