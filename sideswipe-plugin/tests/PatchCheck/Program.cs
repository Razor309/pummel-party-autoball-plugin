using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;

/// Usage: PatchCheck <GameDir> <Sideswipe.Plugin.dll>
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
        var pluginType = plugin.GetType("Sideswipe.Plugin");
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
        var manager = FormatterServices.GetUninitializedObject(asm.GetType("ZP.Net.NetObjectManager"));
        var defType = asm.GetType("ZP.Net.NetTypeDefinition");
        var rpcType = asm.GetType("ZP.Net.NetRPCDefinition");
        var def = Activator.CreateInstance(defType);
        defType.GetField("object_type").SetValue(def, asm.GetType("SimpleModController"));
        defType.GetField("rpc_id_table").SetValue(def, Array.CreateInstance(rpcType, 12));
        var typesField = asm.GetType("ZP.Net.NetObjectManager").GetField("net_type_definitions", All);
        var types = (IDictionary)Activator.CreateInstance(typesField.FieldType);
        types.Add((ushort)0, def);
        typesField.SetValue(manager, types);
        var register = plugin.GetType("Sideswipe.NetBridge").GetMethod("Register", All);
        register.Invoke(null, new[] { manager });
        register.Invoke(null, new[] { manager });      // twice on purpose
        var table = (Array)defType.GetField("rpc_id_table").GetValue(def);
        Check(table.Length == 13 && table.GetValue(12) != null, "Nachricht steht genau einmal hinter den 12 vorhandenen");
        var rpc = table.GetValue(12);
        Check((byte)rpcType.GetProperty("RPCid").GetValue(rpc) == 12, "Nummer stimmt mit dem Platz ueberein");
        int size = (int)rpcType.GetMethod("GetMsgSize", All).Invoke(rpc, new object[] { new object[] { new byte[23] } });
        Check(size >= 25, "Das Spiel berechnet die Groesse der Nachricht: " + size + " Byte");
        var method = (MethodInfo)rpcType.GetProperty("Method").GetValue(rpc);
        method.Invoke(new object(), new object[] { null, new byte[] { 1, 2, 3 } });
        Check(true, "Aufruf wie im Spiel laeuft durch");
    }
}
