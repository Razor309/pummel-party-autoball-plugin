using System.Collections.Generic;
using PingAnzeige.Core;
using ZP.Net;

namespace PingAnzeige
{
    /// <summary>The only place that touches the game. It reads, sends nothing and changes nothing.</summary>
    static class GameReader
    {
        public static bool Connected => NetSystem.IsConnected;
        public static bool IsHost => NetSystem.IsServer;
        public static bool InLobby => GameManager.LobbyController != null;

        /// Host: everyone. Other players: only the own connection, the game knows no more there.
        public static List<Reading> Read()
        {
            var list = new List<Reading>();
            var me = NetSystem.MyPlayer;
            if (!NetSystem.IsServer)
            {
                if (me != null) list.Add(Of(me, false));
                return list;
            }
            for (int i = 0; i < NetSystem.UserCount; i++)
            {
                var p = NetSystem.GetPlayerAtIndex(i);
                if (p != null) list.Add(Of(p, p == me));
            }
            return list;
        }

        static Reading Of(NetPlayer p, bool host)
        {
            var c = p.Connection;
            return new Reading { Id = p.UserID, Name = p.Name, IsHost = host, Seconds = c == null ? (float?)null : c.AverageRoundtripTime };
        }
    }
}
