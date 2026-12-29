using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BlobVolley.Core;
using HarmonyLib;

namespace BlobVolley
{
    public enum BotStrength { Leicht, Normal, Stark }

    [BepInPlugin("freizeit.blobvolley", "BlobVolley", "0.5.1")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        static ConfigEntry<bool> _enabled, _diagnose;
        static ConfigEntry<string> _modName;
        static ConfigEntry<BotStrength> _bots;
        static ConfigEntry<float> _volume, _sea;
        static readonly ConfigEntry<float>[] Values = new ConfigEntry<float>[(int)P.Count];

        internal static bool Diagnose => _diagnose.Value;
        internal static float Volume => _volume.Value;
        internal static float SeaVolume => _sea.Value;
        internal static BotSkill Bots => _bots.Value == BotStrength.Leicht ? BotSkill.Easy : _bots.Value == BotStrength.Stark ? BotSkill.Hard : BotSkill.Normal;

        void Awake()
        {
            Log = Logger;
            var file = new ConfigFile(Path.Combine(Paths.ConfigPath, "freizeit.blobvolley.cfg"), true, MetadataHelper.GetMetadata(this));
            _enabled = file.Bind("Allgemein", "Aktiv", true, "Plugin ein- oder ausschalten (wirkt nach Neustart)");
            _modName = file.Bind("Allgemein", "ModName", "MCP_Blob", "Das Plugin greift nur in Minigame-Mods ein, deren Name so beginnt");
            _bots = file.Bind("Allgemein", "BotStaerke", BotStrength.Normal, "Wie gut die Bots spielen (gilt beim Host)");
            _volume = file.Bind("Ton", "Lautstaerke", 0.8f, new ConfigDescription("Schlag und Pfiff, gilt nur auf diesem Rechner", new AcceptableValueRange<float>(0, 1)));
            _sea = file.Bind("Ton", "Meer", 0.12f, new ConfigDescription("Meeresrauschen, 0 = aus, gilt nur auf diesem Rechner", new AcceptableValueRange<float>(0, 1)));
            _diagnose = file.Bind("Allgemein", "Diagnose", false, "Schreibt laufend Werte ins Log, nur zur Fehlersuche");
            for (int i = 0; i < Values.Length; i++)
            {
                var d = Params.Defs[i];
                Values[i] = file.Bind(d.Section, ((P)i).ToString(), d.Default,
                    new ConfigDescription(d.Text, new AcceptableValueRange<float>(d.Min, d.Max)));
            }
            if (!_enabled.Value) { Log.LogInfo("Blob-Volleyball ist in der Konfiguration abgeschaltet."); return; }

            // All or nothing: after a game update a half patched game would be worse than none.
            var harmony = new Harmony("freizeit.blobvolley");
            try { Install(harmony); Log.LogInfo("Blob-Volleyball bereit."); }
            catch (Exception e)
            {
                harmony.UnpatchSelf();
                Log.LogError("Blob-Volleyball passt nicht zu dieser Spielversion und bleibt aus: " + e);
            }
        }

        internal static void Install(Harmony harmony)
        {
            // Looks up all private game fields now. If one is missing, this fails here and not later in a normal game.
            foreach (var t in new[] { typeof(NetBridge), typeof(PatchInitialize), typeof(BlobGame) })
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
