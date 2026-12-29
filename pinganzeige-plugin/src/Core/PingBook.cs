using System;
using System.Collections.Generic;

namespace PingAnzeige.Core
{
    public enum Level { None, Good, Medium, Bad }

    /// <summary>What the game knows about one player right now. Seconds is null without a connection of its own.</summary>
    public struct Reading
    {
        public int Id;
        public string Name;
        public bool IsHost;
        public float? Seconds;
    }

    public struct Row
    {
        public string Name;
        public bool IsHost, Shaky;
        public int? Ms;
        public Level Level;
    }

    /// <summary>Turns readings into the lines on screen: milliseconds, colour level, and whether the value jumps around.</summary>
    public sealed class PingBook
    {
        readonly int _medium, _bad, _shaky;
        readonly double _window;
        readonly Dictionary<int, List<KeyValuePair<double, int>>> _history = new Dictionary<int, List<KeyValuePair<double, int>>>();

        public IReadOnlyList<Row> Rows { get; private set; } = new Row[0];
        /// <summary>Highest ping of all players, null as long as nothing is measured.</summary>
        public int? Worst { get; private set; }

        public PingBook(int mediumMs, int badMs, int shakyMs, double windowSeconds)
        {
            _medium = mediumMs; _bad = Math.Max(mediumMs, badMs); _shaky = shakyMs; _window = windowSeconds;
        }

        public Level LevelOf(int? ms) => ms == null ? Level.None : ms < _medium ? Level.Good : ms <= _bad ? Level.Medium : Level.Bad;

        public void Update(IEnumerable<Reading> readings, double now)
        {
            var rows = new List<Row>();
            var seen = new HashSet<int>();
            Worst = null;
            foreach (var r in readings)
            {
                int? ms = r.IsHost ? null : ToMs(r.Seconds);
                bool shaky = false;
                if (ms != null)
                {
                    seen.Add(r.Id);
                    shaky = Remember(r.Id, now, ms.Value);
                    if (Worst == null || ms > Worst) Worst = ms;
                }
                rows.Add(new Row { Name = string.IsNullOrEmpty(r.Name) ? "?" : r.Name, IsHost = r.IsHost, Ms = ms, Shaky = shaky, Level = LevelOf(ms) });
            }
            foreach (int id in new List<int>(_history.Keys)) if (!seen.Contains(id)) _history.Remove(id);
            Rows = rows;
        }

        /// The network library reports zero or less until the first answer has arrived.
        static int? ToMs(float? seconds)
        {
            if (seconds == null || float.IsNaN(seconds.Value) || float.IsInfinity(seconds.Value) || seconds <= 0) return null;
            return (int)Math.Round(Math.Min(seconds.Value, 99f) * 1000);
        }

        bool Remember(int id, double now, int ms)
        {
            if (!_history.TryGetValue(id, out var list)) _history[id] = list = new List<KeyValuePair<double, int>>();
            list.Add(new KeyValuePair<double, int>(now, ms));
            list.RemoveAll(e => now - e.Key > _window || e.Key > now);
            int min = int.MaxValue, max = int.MinValue;
            foreach (var e in list) { min = Math.Min(min, e.Value); max = Math.Max(max, e.Value); }
            return max - min > _shaky;
        }
    }

    /// <summary>On in the lobby, off in the game. The key flips only the place one is in; a new place starts with its default.</summary>
    public sealed class Visibility
    {
        readonly bool _lobbyDefault, _gameDefault;
        bool? _inLobby;
        public bool Visible { get; private set; }

        public Visibility(bool lobbyDefault, bool gameDefault) { _lobbyDefault = lobbyDefault; _gameDefault = gameDefault; }

        public void Update(bool connected, bool inLobby, bool keyPressed)
        {
            if (!connected) { _inLobby = null; Visible = false; return; }
            if (_inLobby != inLobby) { _inLobby = inLobby; Visible = inLobby ? _lobbyDefault : _gameDefault; }
            if (keyPressed) Visible = !Visible;
        }
    }
}
