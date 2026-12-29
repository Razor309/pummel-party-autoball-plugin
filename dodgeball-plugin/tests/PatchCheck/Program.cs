using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;

/// Usage: PatchCheck <GameDir> <Dodgeball.Plugin.dll> [other plugin.dll ...]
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
        try { Run(a[0], a[1], a.Skip(2).Where(File.Exists).ToArray()); }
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
        var pluginType = plugin.GetType("Dodgeball.Plugin");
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
        var controller = asm.GetType("SimpleModController");
        Check(controller.GetMethod("InitializeMinigame", All).DeclaringType == controller, "InitializeMinigame gehoert zu SimpleModController");

        // Register the message in a list that looks like the game's, then call it the way the game does.
        const int number = 42, own = 7;      // fixed number of this plugin, messages of the game itself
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
        Check(table.Length == number + 1 && nameOf(rpc) == "DodgeballNet" && idOf(rpc) == number, "Nachricht hat allein die feste Nummer " + number);
        Check(Enumerable.Range(0, own).All(i => table.GetValue(i) == null), "Nummern des Spiels unberuehrt");
        Check(Enumerable.Range(own, number - own).All(i => table.GetValue(i) != null && idOf(table.GetValue(i)) == i && nameOf(table.GetValue(i)) != "DodgeballNet"), "Luecken davor sind gefuellt");
        ((MethodInfo)rpcType.GetProperty("Method").GetValue(table.GetValue(own))).Invoke(new object(), new object[] { null, new byte[] { 1 } });
        Check(true, "Nachricht an eine Luecke wird still verworfen");

        // Our other plugins loaded before or after this one: all must keep their numbers.
        var known = new System.Collections.Generic.Dictionary<string, int> { { "SideswipeNet", 40 }, { "SlapPartyNet", 41 }, { "DodgeballNet", number } };
        var all = new System.Collections.Generic.List<Assembly> { plugin };
        foreach (string file in others)
        {
            var second = Assembly.LoadFrom(file);
            second.GetTypes().First(x => x.Name == "Plugin").GetField("Log", All).SetValue(null, Activator.CreateInstance(bep.GetType("BepInEx.Logging.ManualLogSource"), "other"));
            all.Add(second);
        }
        if (all.Count == 1) Check(true, "UEBERSPRUNGEN: andere Plugins nicht gebaut, Reihenfolge nicht geprueft");
        else for (int k = 0; k < all.Count; k++)
        {
            foreach (var order in new[] { all.Skip(k).Concat(all.Take(k)).ToArray(), all.Skip(k).Concat(all.Take(k)).Reverse().ToArray() })
            {
                var both = register(order);
                var names = Enumerable.Range(own, both.Length - own).Where(i => nameOf(both.GetValue(i)) != "PluginLuecke").Select(i => nameOf(both.GetValue(i)) + " " + i).ToArray();
                Check(names.Length == all.Count && names.All(n => known[n.Split(' ')[0]] == int.Parse(n.Split(' ')[1])) && Enumerable.Range(own, both.Length - own).All(i => idOf(both.GetValue(i)) == i),
                    "Reihenfolge " + string.Join(", ", order.Select(o => o.GetName().Name.Split('.')[0])) + ": " + string.Join(", ", names));
            }
        }

        // Private fields of the game that this plugin uses, and every method translated by the game's runtime: a member the game does not have shows up here.
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(plugin.GetType("Dodgeball.DodgeballGame").TypeHandle);
        Check(true, "Private Felder des Spiels gefunden");
        int prepared = 0; string bad = "";
        foreach (var t in plugin.GetTypes().Where(t => !t.ContainsGenericParameters))
            foreach (var m in t.GetMethods(All | BindingFlags.DeclaredOnly).Cast<MethodBase>().Concat(t.GetConstructors(All)).Where(m => !m.IsAbstract && !m.ContainsGenericParameters))
                try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle); prepared++; } catch (Exception e) { bad += " " + t.Name + "." + m.Name + ": " + (e.InnerException ?? e).Message; }
        Check(bad == "" && prepared > 100, prepared + " Methoden des Plugins passen zum Spiel" + bad);

        // The settings message uses reflection. Check it in the runtime of the game.
        var tuningType = plugin.GetType("Dodgeball.Core.Tuning"); var setup = plugin.GetType("Dodgeball.Core.Setup");
        object sent = Activator.CreateInstance(tuningType), got = Activator.CreateInstance(tuningType);
        tuningType.GetField("StartSpeed").SetValue(sent, 12.5f); tuningType.GetField("SecondRocketFrom").SetValue(sent, 6);
        var bytes = setup.GetMethod("Write").Invoke(null, new[] { sent });
        Check((bool)setup.GetMethod("TryRead").Invoke(null, new[] { bytes, got }) && (float)tuningType.GetField("StartSpeed").GetValue(got) == 12.5f && (int)tuningType.GetField("SecondRocketFrom").GetValue(got) == 6, "Einstellungen des Hosts kommen an");

        int size = (int)rpcType.GetMethod("GetMsgSize", All).Invoke(rpc, new object[] { new object[] { new byte[50] } });
        Check(size >= 52, "Das Spiel berechnet die Groesse der Nachricht: " + size + " Byte");
        var method = (MethodInfo)rpcType.GetProperty("Method").GetValue(rpc);
        method.Invoke(new object(), new object[] { null, new byte[] { 1, 2, 3 } });
        Check(true, "Aufruf wie im Spiel laeuft durch");
    }
}
