using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;

/// Usage: PatchCheck <GameDir> <Farbflucht.Plugin.dll>
static class PatchCheck
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    static int _failed;
    static void Check(bool ok, string what) { if (!ok) _failed++; Console.WriteLine((ok ? "ok      " : "FEHLER  ") + what); }

    static int Main(string[] a)
    {
        var dirs = new[] { Path.Combine(a[0], "BepInEx", "core"), Path.Combine(a[0], "PummelParty_Data", "Managed") };
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) => dirs
            .Select(d => Path.Combine(d, new AssemblyName(e.Name).Name + ".dll")).Where(File.Exists).Select(Assembly.LoadFrom).FirstOrDefault();
        try { Run(a[0], a[1]); }
        catch (Exception e) { _failed++; Console.WriteLine("AUSNAHME " + e); }
        Console.WriteLine(_failed == 0 ? "Alle Eingriffe passen zur Spielversion." : _failed + " Pruefungen fehlgeschlagen.");
        return _failed == 0 ? 0 : 1;
    }

    static void Run(string game, string dll)
    {
        var plugin = Assembly.LoadFrom(dll);
        var asm = Assembly.LoadFrom(Path.Combine(game, "PummelParty_Data", "Managed", "Assembly-CSharp.dll"));
        var harmonyDll = Assembly.LoadFrom(Path.Combine(game, "BepInEx", "core", "0Harmony.dll"));
        var bep = Assembly.LoadFrom(Path.Combine(game, "BepInEx", "core", "BepInEx.dll"));
        var pluginType = plugin.GetType("Farbflucht.Plugin");
        pluginType.GetField("Log", All).SetValue(null, Activator.CreateInstance(bep.GetType("BepInEx.Logging.ManualLogSource"), "check"));

        var harmonyType = harmonyDll.GetType("HarmonyLib.Harmony");
        var harmony = Activator.CreateInstance(harmonyType, "check");
        pluginType.GetMethod("Install", All).Invoke(null, new[] { harmony });
        var patched = ((IEnumerable)harmonyType.GetMethod("GetPatchedMethods", All).Invoke(harmony, null)).Cast<MethodBase>()
            .Select(m => m.DeclaringType.Name + "." + m.Name).OrderBy(x => x).ToArray();
        Check(patched.Length == 3, "Eingriffe angewendet: " + string.Join(", ", patched));

        // A patch on a base class would miss what the class in use adds.
        var player = asm.GetType("SimpleModPlayer");
        Check(patched.Contains(player.GetMethod("CanDoActions", All).DeclaringType.Name + ".CanDoActions"), "CanDoActions ist an der tatsaechlich benutzten Klasse geaendert");
        Check(asm.GetType("SimpleModController").GetMethod("InitializeMinigame", All).DeclaringType.Name == "SimpleModController", "InitializeMinigame gehoert zu SimpleModController");

        // Everything the compiler of the game has to translate later is translated now. A missing field or method would show up here.
        int count = 0; var broken = new List<string>();
        foreach (var t in plugin.GetTypes().Where(t => !t.ContainsGenericParameters))
            foreach (var m in t.GetMethods(All | BindingFlags.DeclaredOnly).Cast<MethodBase>().Concat(t.GetConstructors(All | BindingFlags.DeclaredOnly)))
            {
                if (m.IsAbstract || m.ContainsGenericParameters || m.GetMethodBody() == null) continue;
                try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle); count++; } catch (Exception e) { broken.Add(t.Name + "." + m.Name + ": " + e.Message); }
            }
        Check(broken.Count == 0, count + " Methoden uebersetzt " + string.Join("; ", broken));

        Cost(plugin);
    }

    /// The bots' thinking in the runtime of the game: that is where it has to be fast enough.
    static void Cost(Assembly plugin)
    {
        Func<string, Type> core = n => plugin.GetType("Farbflucht.Core." + n);
        var par = Activator.CreateInstance(core("Params")); var track = core("Track").GetMethod("Stadtrand").Invoke(null, null);
        var sim = Activator.CreateInstance(core("Sim"), track, par); var keys = Array.CreateInstance(core("Keys"), 8);
        var race = Activator.CreateInstance(core("Race"), sim, 7, Enumerable.Repeat(true, 7).ToArray(), 3);
        var step = (Action)Delegate.CreateDelegate(typeof(Action), null, Wrap(core("Race"), race, keys)); var phase = core("Race").GetProperty("Phase");
        var all = new List<double>(); var w = new Stopwatch();
        for (int i = 0; i < 60 * 300; i++)
        {
            string p = phase.GetValue(race).ToString(); if (p == "Over") break;
            w.Restart(); step(); double ms = w.Elapsed.TotalMilliseconds; if (p == "Running") all.Add(ms);
        }
        all.Sort(); double mean = all.Average();
        Check(mean < 1, string.Format(System.Globalization.CultureInfo.InvariantCulture, "7 Bots in der Laufzeit des Spiels: Mittel {0:0.00} ms je Schritt, 99 % unter {1:0.00} ms, hoechstens {2:0.0} ms, {3} Schritte", mean, all[(int)(all.Count * .99)], all[all.Count - 1], all.Count));
    }

    static object _race, _keys; static MethodInfo _step;
    static MethodInfo Wrap(Type t, object race, object keys) { _race = race; _keys = keys; _step = t.GetMethod("Step"); return typeof(PatchCheck).GetMethod("DoStep", All); }
    static void DoStep() => _step.Invoke(_race, new[] { _keys });
}
