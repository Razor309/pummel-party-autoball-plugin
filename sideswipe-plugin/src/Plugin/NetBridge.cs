using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using ZP.Net;

namespace Sideswipe
{
    /// <summary>Adds one message type of our own to the game's network layer. It is appended to the list of
    /// SimpleModController, so all existing ids stay the same. A player without the plugin only gets a log warning.</summary>
    static class NetBridge
    {
        const string Name = "SideswipeNet";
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
                int id = def.rpc_id_table.Length;
                if (id >= 255) { Plugin.Log.LogError("Kein Platz fuer eine weitere Nachricht."); return; }

                var method = typeof(NetBridge).GetMethod(nameof(Receive), BindingFlags.Static | BindingFlags.NonPublic);
                var rpc = new NetRPCDefinition(Name, (byte)id, method, new[] { NetRPCType.ARRAY_BYTE }, new[] { true },
                    true, 4, false, NetRPCSecurity.ALL, NetRPCSecurity.ALL);
                var table = def.rpc_id_table;
                Array.Resize(ref table, id + 1);
                table[id] = rpc;
                def.rpc_id_table = table;
                def.rpc_string_table.Add(Name, rpc);
                Plugin.Log.LogInfo($"Nachricht angemeldet (Nummer {id}).");
            }
        }

        public static void Send(SimpleModController c, NetRPCDelivery how, byte[] data)
        {
            if (NetSystem.IsConnected) c.SendRPC(Name, how, new object[] { data });
        }

        /// Called by the game. An error in here must never reach its network loop.
        static void Receive(NetPlayer sender, byte[] data)
        {
            try { SideswipeGame.Current?.OnMessage(sender, data); }
            catch (Exception e) { Plugin.Log.LogError("Nachricht verworfen: " + e); }
        }
    }
}
