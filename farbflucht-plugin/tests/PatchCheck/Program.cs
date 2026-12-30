using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;

/// Usage: PatchCheck <GameDir> <Farbflucht.Plugin.dll> [other plugins]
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
        try { Run(a[0], a[1], a.Skip(2).ToArray()); }
        catch (Exception e) { _failed++; Console.WriteLine("AUSNAHME " + e); }
        Console.WriteLine(_failed == 0 ? "Alle Eingriffe passen zur Spielversion." : _failed + " Pruefungen fehlgeschlagen.");
        return _failed == 0 ? 0 : 1;
    }

    static void Run(string game, string dll, string[] others)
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
        Check(patched.Length == 5, "Eingriffe angewendet: " + string.Join(", ", patched));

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

        Message(asm, bep, plugin, others);
        Cost(plugin);
        // Pictures and sounds are computed in the background. This is how long that takes in the game's runtime.
        var clock = Stopwatch.StartNew(); var compute = plugin.GetType("Farbflucht.Art").GetMethod("Compute", All); int pics = (int)Enum.Parse(compute.GetParameters()[0].ParameterType, "Count");
        for (int i = 0; i < pics; i++) compute.Invoke(null, new[] { Enum.ToObject(compute.GetParameters()[0].ParameterType, i) });
        long pictures = clock.ElapsedMilliseconds; var tones = plugin.GetType("Farbflucht.Core.Tones"); var tone = plugin.GetType("Farbflucht.Core.Tone");
        for (int i = 0; i < (int)Enum.Parse(tone, "Count"); i++) tones.GetMethod("Compute").Invoke(null, new[] { Enum.ToObject(tone, i) });
        long sounds = clock.ElapsedMilliseconds - pictures; tones.GetMethod("Music").Invoke(null, new object[] { 1.62 });
        long music = clock.ElapsedMilliseconds - pictures - sounds; Check(pictures < 5000 && sounds + music < 15000, $"im Hintergrund gerechnet: {pics} Bilder in {pictures} ms, Geraeusche in {sounds} ms, Musik in {music} ms");
    }

    /// Registers the message in a list that looks like the game's, then calls it the way the game does.
    static void Message(Assembly asm, Assembly bep, Assembly plugin, string[] others)
    {
        const int own = 7;                           // messages of the game itself
        var defType = asm.GetType("ZP.Net.NetTypeDefinition"); var rpcType = asm.GetType("ZP.Net.NetRPCDefinition");
        Func<object, string> nameOf = r => r == null ? null : (string)rpcType.GetProperty("MethodName").GetValue(r);
        Func<object, int> idOf = r => (byte)rpcType.GetProperty("RPCid").GetValue(r);
        Func<Assembly, Type> bridge = p => p.GetTypes().First(x => x.Name == "NetBridge");
        Func<Assembly, string> name = p => (string)bridge(p).GetField("Name", All).GetRawConstantValue(); Func<Assembly, int> no = p => (byte)bridge(p).GetField("Number", All).GetRawConstantValue();
        Func<Assembly[], Array> register = order =>
        {
            var manager = FormatterServices.GetUninitializedObject(asm.GetType("ZP.Net.NetObjectManager")); var def = Activator.CreateInstance(defType);
            defType.GetField("object_type").SetValue(def, asm.GetType("SimpleModController")); defType.GetField("rpc_id_table").SetValue(def, Array.CreateInstance(rpcType, own));
            var typesField = asm.GetType("ZP.Net.NetObjectManager").GetField("net_type_definitions", All); var types = (IDictionary)Activator.CreateInstance(typesField.FieldType);
            types.Add((ushort)0, def); typesField.SetValue(manager, types);
            foreach (var p in order.Concat(order)) bridge(p).GetMethod("Register", All).Invoke(null, new[] { manager });      // twice on purpose
            return (Array)defType.GetField("rpc_id_table").GetValue(def);
        };
        var table = register(new[] { plugin }); int number = no(plugin); var rpc = table.GetValue(number);
        Check(number == 48 && table.Length == number + 1 && nameOf(rpc) == "FarbfluchtNet" && idOf(rpc) == number, "Nachricht hat allein die feste Nummer " + number);
        Check(Enumerable.Range(0, own).All(i => table.GetValue(i) == null) && Enumerable.Range(own, number - own).All(i => table.GetValue(i) != null && idOf(table.GetValue(i)) == i), "Nummern des Spiels unberuehrt, Luecken gefuellt");
        ((MethodInfo)rpcType.GetProperty("Method").GetValue(table.GetValue(own))).Invoke(new object(), new object[] { null, new byte[] { 1 } });
        ((MethodInfo)rpcType.GetProperty("Method").GetValue(rpc)).Invoke(new object(), new object[] { null, new byte[] { 1, 2, 3 } });
        Check((int)rpcType.GetMethod("GetMsgSize", All).Invoke(rpc, new object[] { new object[] { new byte[23] } }) >= 25, "Aufruf wie im Spiel laeuft durch, auch an eine Luecke");

        var seconds = others.Where(File.Exists).Select(Assembly.LoadFrom).ToList();
        foreach (var o in seconds) o.GetTypes().First(x => x.Name == "Plugin").GetField("Log", All).SetValue(null, Activator.CreateInstance(bep.GetType("BepInEx.Logging.ManualLogSource"), "other"));
        if (seconds.Count < others.Length) Console.WriteLine("ok      UEBERSPRUNGEN: " + (others.Length - seconds.Count) + " andere Plugins nicht gebaut");
        foreach (var order in new[] { new[] { plugin }.Concat(seconds).ToArray(), seconds.Concat(new[] { plugin }).ToArray() })
        {
            var all = register(order);
            Check(order.All(p => nameOf(all.GetValue(no(p))) == name(p) && idOf(all.GetValue(no(p))) == no(p)) && order.Select(no).Distinct().Count() == order.Length,
                "Nebeneinander behaelt jeder seine Nummer: " + string.Join(", ", order.Select(p => name(p) + " " + no(p))));
        }
    }

    /// The bots' thinking in the runtime of the game: that is where it has to be fast enough.
    static void Cost(Assembly plugin)
    {
        Func<string, Type> core = n => plugin.GetType("Farbflucht.Core." + n);
        var par = Activator.CreateInstance(core("Params")); var track = core("Track").GetMethod("Stadtrand").Invoke(null, null);
        var sim = Activator.CreateInstance(core("Sim"), track, par); var keys = Array.CreateInstance(core("Keys"), 8);
        var race = Activator.CreateInstance(core("Race"), sim, 7, Enumerable.Repeat(true, 7).ToArray(), 3, null);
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
