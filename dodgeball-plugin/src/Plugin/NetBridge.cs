using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using ZP.Net;

namespace Dodgeball
{
    /// <summary>Adds one message type of our own to the game's network layer. It goes behind the list of
    /// SimpleModController, so all existing ids stay the same. A player without the plugin only gets a log warning.</summary>
    static class NetBridge
    {
        const string Name = "DodgeballNet";

        /// The game sends only this number. It must be the same for all players, whatever other plugins they have:
        /// Autoball 40, Slap Party 41, Dodgeball 42; the list is in plugins/README.md. The game itself uses 0 to 6 (1.14.1k).
        const byte Number = 42;

        /// Free places up to our number. They must not stay empty: the game would crash on a message for them.
        /// Same text in all our plugins, so that each one finds its place whichever is loaded first.
        const string Gap = "PluginLuecke";

        static readonly AccessTools.FieldRef<NetObjectManager, Dictionary<ushort, NetTypeDefinition>> Types =
            AccessTools.FieldRefAccess<NetObjectManager, Dictionary<ushort, NetTypeDefinition>>("net_type_definitions");

        /// Second chance, in case the game had filled its lists before the plugin was loaded.
        public static void EnsureRegistered()
        {
            if (NetGameServer.NetObjectManager != null) Register(NetGameServer.NetObjectManager);
            if (NetGameClient.NetObjectManager != null) Register(NetGameClient.NetObjectManager);
        }

        public static void Register(NetObjectManager manager)
        {
            if (Types(manager) == null) return;
            foreach (var def in Types(manager).Values)
            {
                if (def.object_type != typeof(SimpleModController) || def.rpc_string_table.ContainsKey(Name)) continue;
                var table = def.rpc_id_table;
                int used = table.Length;
                if (used <= Number)
                {
                    Array.Resize(ref table, Number + 1);
                    for (int i = used; i < Number; i++) table[i] = Message(Gap, i, nameof(Ignore));
                }
                else if (table[Number] != null && table[Number].MethodName != Gap)
                {
                    Plugin.Log.LogError($"Nummer {Number} gehoert schon \"{table[Number].MethodName}\", online geht so nicht.");
                    continue;
                }
                var rpc = Message(Name, Number, nameof(Receive));
                table[Number] = rpc;
                def.rpc_id_table = table;
                def.rpc_string_table.Add(Name, rpc);
                Plugin.Log.LogInfo($"Nachricht angemeldet (Nummer {Number}).");
            }
        }

        static NetRPCDefinition Message(string name, int number, string method) =>
            new NetRPCDefinition(name, (byte)number, typeof(NetBridge).GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic),
                new[] { NetRPCType.ARRAY_BYTE }, new[] { true }, true, 4, false, NetRPCSecurity.ALL, NetRPCSecurity.ALL);

        static void Ignore(NetPlayer sender, byte[] data) { }

        public static void Send(SimpleModController c, NetRPCDelivery how, byte[] data)
        {
            if (NetSystem.IsConnected) c.SendRPC(Name, how, new object[] { data });
        }

        /// Called by the game. An error in here must never reach its network loop.
        static void Receive(NetPlayer sender, byte[] data)
        {
            try { DodgeballGame.Current?.OnMessage(sender, data); }
            catch (Exception e) { Plugin.Log.LogError("Nachricht verworfen: " + e); }
        }
    }
}
