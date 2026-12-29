using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;

/// Usage: PatchCheck <GameDir> <BlobVolley.Plugin.dll> [other plugin.dll]...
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
        var pluginType = plugin.GetType("BlobVolley.Plugin");
        pluginType.GetField("Log", All).SetValue(null, Activator.CreateInstance(bep.GetType("BepInEx.Logging.ManualLogSource"), "check"));

        var harmonyType = harmonyDll.GetType("HarmonyLib.Harmony");
        var harmony = Activator.CreateInstance(harmonyType, "check");
        pluginType.GetMethod("Install", All).Invoke(null, new[] { harmony });
        var patched = ((IEnumerable)harmonyType.GetMethod("GetPatchedMethods", All).Invoke(harmony, null)).Cast<MethodBase>()
            .Select(m => m.DeclaringType.Name + "." + m.Name).OrderBy(x => x).ToArray();
        Check(patched.Length == 4, "Eingriffe angewendet: " + string.Join(", ", patched));

        // A patch on a base class would miss what the class in use adds.
        var player = asm.GetType("SimpleModPlayer");
        Check(patched.Contains(player.GetMethod("CanDoActions", All).DeclaringType.Name + ".CanDoActions"), "CanDoActions ist an der tatsaechlich benutzten Klasse geaendert");
        var controller = asm.GetType("SimpleModController");
        Check(controller.GetMethod("InitializeMinigame", All).DeclaringType == controller, "InitializeMinigame gehoert zu SimpleModController");

        // Register the message in a list that looks like the game's, then call it the way the game does.
        const int number = 43, own = 7;      // fixed number of this plugin, messages of the game itself
        var defType = asm.GetType("ZP.Net.NetTypeDefinition");
        var rpcType = asm.GetType("ZP.Net.NetRPCDefinition");
        Func<object, string> nameOf = r => r == null ? null : (string)rpcType.GetProperty("MethodName").GetValue(r);
        Func<object, int> idOf = r => (byte)rpcType.GetProperty("RPCid").GetValue(r);
        Func<Assembly[], Array> register = order =>
        {
            var manager = FormatterServices.GetUninitializedObject(asm.GetType("ZP.Net.NetObjectManager"));
            var def = Activator.CreateInstance(defType);
            defType.GetField("object_type").SetValue(def, asm.GetType("SimpleModController"));
            defType.GetField("rpc_id_table").SetValue(def, Array.CreateInstance(rpcType, own));
            var typesField = asm.GetType("ZP.Net.NetObjectManager").GetField("net_type_definitions", All);
            var types = (IDictionary)Activator.CreateInstance(typesField.FieldType);
            types.Add((ushort)0, def);
            typesField.SetValue(manager, types);
            foreach (var p in order.Concat(order))      // twice on purpose
                p.GetTypes().First(x => x.Name == "NetBridge").GetMethod("Register", All).Invoke(null, new[] { manager });
            return (Array)defType.GetField("rpc_id_table").GetValue(def);
        };
        var table = register(new[] { plugin });
        var rpc = table.GetValue(number);
        Check(table.Length == number + 1 && nameOf(rpc) == "BlobVolleyNet" && idOf(rpc) == number, "Nachricht hat allein die feste Nummer " + number);
        Check(Enumerable.Range(0, own).All(i => table.GetValue(i) == null), "Nummern des Spiels unberuehrt");
        Check(Enumerable.Range(own, number - own).All(i => table.GetValue(i) != null && idOf(table.GetValue(i)) == i && nameOf(table.GetValue(i)) != "BlobVolleyNet"), "Luecken davor sind gefuellt");
        ((MethodInfo)rpcType.GetProperty("Method").GetValue(table.GetValue(own))).Invoke(new object(), new object[] { null, new byte[] { 1 } });
        Check(true, "Nachricht an eine Luecke wird still verworfen");

        // Other plugins loaded before or after this one: all must keep their numbers.
        var fixedNumbers = new System.Collections.Generic.Dictionary<string, int> { { "SideswipeNet", 40 }, { "SlapPartyNet", 41 }, { "BlobVolleyNet", number } };
        var loaded = others.Where(File.Exists).Select(Assembly.LoadFrom).ToList();
        foreach (var second in loaded)
            second.GetTypes().First(x => x.Name == "Plugin").GetField("Log", All).SetValue(null, Activator.CreateInstance(bep.GetType("BepInEx.Logging.ManualLogSource"), "other"));
        if (loaded.Count < others.Length || others.Length == 0) Console.WriteLine("ok      UEBERSPRUNGEN: " + (others.Length - loaded.Count) + " andere Plugins nicht gebaut");
        loaded.Add(plugin);
        for (int first = 0; first < loaded.Count; first++)
        {
            var order = loaded.Skip(first).Concat(loaded.Take(first)).ToArray();
            var all = register(order);
            var found = Enumerable.Range(0, all.Length).Where(i => nameOf(all.GetValue(i)) != null && nameOf(all.GetValue(i)) != "PluginLuecke").ToDictionary(i => nameOf(all.GetValue(i)), i => i);
            Check(found.Count == loaded.Count && found.All(x => fixedNumbers.ContainsKey(x.Key) && fixedNumbers[x.Key] == x.Value) && Enumerable.Range(own, all.Length - own).All(i => all.GetValue(i) != null && idOf(all.GetValue(i)) == i),
                "Zuerst " + order[0].GetName().Name + ": " + string.Join(", ", found.Select(x => x.Key + " " + x.Value)));
        }

        // The pictures are painted in the background at the start of a round. This is the same run-time system as in the game.
        var picType = plugin.GetType("BlobVolley.Look.Pic");
        var paint = plugin.GetType("BlobVolley.Look.Pictures").GetMethod("Paint", All);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int points = 0;
        for (int i = 0; i < (int)Enum.Parse(picType, "Count"); i++) points += ((byte[])paint.ReturnType.GetField("Data").GetValue(paint.Invoke(null, new[] { Enum.ToObject(picType, i) }))).Length / 4;
        Check(points > 2000000 && clock.ElapsedMilliseconds < 15000, "Alle Bilder gemalt: " + points / 1000 + " Tausend Punkte in " + clock.ElapsedMilliseconds + " ms");

        clock.Restart();
        var toneType = plugin.GetType("BlobVolley.Look.Tone");
        var compute = plugin.GetType("BlobVolley.Look.Tones").GetMethod("Compute", All);
        int samples = 0;
        for (int i = 0; i < (int)Enum.Parse(toneType, "Count"); i++) samples += ((float[])compute.Invoke(null, new[] { Enum.ToObject(toneType, i) })).Length;
        Check(samples > 500000 && clock.ElapsedMilliseconds < 10000, "Alle Toene berechnet: " + samples / 44100f + " s Ton in " + clock.ElapsedMilliseconds + " ms");

        int size = (int)rpcType.GetMethod("GetMsgSize", All).Invoke(rpc, new object[] { new object[] { new byte[23] } });
        Check(size >= 25, "Das Spiel berechnet die Groesse der Nachricht: " + size + " Byte");
        var method = (MethodInfo)rpcType.GetProperty("Method").GetValue(rpc);
        method.Invoke(new object(), new object[] { null, new byte[] { 1, 2, 3 } });
        Check(true, "Aufruf wie im Spiel laeuft durch");
    }
}
