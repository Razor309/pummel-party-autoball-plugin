using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;

/// Reads made-up players through the real game library, outside of the game. Usage: PatchCheck <GameDir> <PingAnzeige.Plugin.dll>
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
        try { Run(dirs[1], a[1]); }
        catch (Exception e) { _failed++; Console.WriteLine("AUSNAHME " + e); }
        Console.WriteLine(_failed == 0 ? "Alle Zugriffe passen zur Spielversion." : _failed + " Pruefungen fehlgeschlagen.");
        return _failed == 0 ? 0 : 1;
    }

    static void Run(string managed, string dll)
    {
        var plugin = Assembly.LoadFrom(dll);
        var game = Assembly.LoadFrom(Path.Combine(managed, "Assembly-CSharp.dll"));
        var net = Assembly.LoadFrom(Path.Combine(managed, "Lidgren.Network.dll"));
        // NetSystem sets itself up with Unity calls, which do not exist here. On the way it asks for the user name:
        // at that moment it is already usable, so the checks run right there.
        var harmonyDll = AppDomain.CurrentDomain.Load("0Harmony");
        var harmony = Activator.CreateInstance(harmonyDll.GetType("HarmonyLib.Harmony"), "check");
        var prefix = Activator.CreateInstance(harmonyDll.GetType("HarmonyLib.HarmonyMethod"), typeof(PatchCheck).GetMethod("Inside", All));
        var patch = harmony.GetType().GetMethods().Where(m => m.Name == "Patch").OrderByDescending(m => m.GetParameters().Length).First();
        patch.Invoke(harmony, new object[] { game.GetType("PlatformUtility").GetMethod("GetUsername", All), prefix, null, null, null, null }.Take(patch.GetParameters().Length).ToArray());
        bool ran = false;
        _inside = () => { ran = true; Reads(plugin, game, net); };
        try { System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(game.GetType("ZP.Net.NetSystem").TypeHandle); }
        catch (TypeInitializationException) { }
        Check(ran, "Pruefungen sind gelaufen");
    }

    static Action _inside;
    static bool Inside()
    {
        var run = _inside; _inside = null;
        try { if (run != null) run(); } catch (Exception e) { _failed++; Console.WriteLine("AUSNAHME " + e); }
        return false;
    }

    static void Reads(Assembly plugin, Assembly game, Assembly net)
    {
        var sys = game.GetType("ZP.Net.NetSystem"); var playerType = game.GetType("ZP.Net.NetPlayer"); var connType = net.GetType("Lidgren.Network.NetConnection");
        var reader = plugin.GetType("PingAnzeige.GameReader");
        Action<string, object> set = (f, v) => sys.GetField(f, All).SetValue(null, v);
        Action<int> status = v => { var f = sys.GetField("status", All); f.SetValue(null, f.FieldType.IsEnum ? Enum.ToObject(f.FieldType, v) : v); };
        var avg = connType.GetFields(All).First(f => f.Name.ToLower().Contains("averageroundtrip"));
        Func<string, ushort, float?, object> player = (name, id, rtt) =>
        {
            var p = FormatterServices.GetUninitializedObject(playerType);
            playerType.GetField("name", All).SetValue(p, name); playerType.GetField("user_id", All).SetValue(p, id);
            if (rtt == null) return p;
            var c = FormatterServices.GetUninitializedObject(connType); avg.SetValue(c, rtt.Value);
            playerType.GetField("net_connection", All).SetValue(p, c);
            return p;
        };
        Func<string> read = () => string.Join("; ", ((IEnumerable)reader.GetMethod("Read", All).Invoke(null, null)).Cast<object>().Select(r =>
        {
            Func<string, object> g = f => r.GetType().GetField(f).GetValue(r);
            var s = g("Seconds");
            return g("Name") + ((bool)g("IsHost") ? " Host" : "") + (s == null ? " -" : " " + Math.Round((float)s * 1000));
        }).ToArray());

        object host = player("A", 0, null), b = player("B", 1, 0.042f), c2 = player("C", 2, 0.130f);
        var list = (IList)Activator.CreateInstance(sys.GetField("player_list", All).FieldType);
        foreach (var p in new[] { host, b, c2 }) list.Add(p);
        set("player_list", list);

        status(3); set("my_player", host);
        Check((bool)reader.GetProperty("Connected", All).GetValue(null, null) && (bool)reader.GetProperty("IsHost", All).GetValue(null, null), "Host erkannt");
        Check(read() == "A Host -; B 42; C 130", "Host liest alle: " + read());
        status(2); set("my_player", b);
        Check(!(bool)reader.GetProperty("IsHost", All).GetValue(null, null), "Mitspieler erkannt");
        Check(read() == "B 42", "Mitspieler liest nur sich: " + read());
        status(0);
        Check(!(bool)reader.GetProperty("Connected", All).GetValue(null, null), "Getrennt erkannt");
        Check(game.GetType("GameManager").GetProperty("LobbyController", All) != null, "Lobbyzustand vorhanden");

        var cfg = Activator.CreateInstance(net.GetType("Lidgren.Network.NetPeerConfiguration"), "x");
        float every = (float)cfg.GetType().GetProperty("PingInterval").GetValue(cfg, null);
        Check(every > 0 && every <= 5, "Das Spiel misst alle " + every + " s neu");
    }
}
