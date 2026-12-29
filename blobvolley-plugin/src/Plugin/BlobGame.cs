using System.Collections.Generic;
using System.Linq;
using BlobVolley.Core;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;
using ZP.Net;

namespace BlobVolley
{
    /// <summary>
    /// Lives on the minigame controller while a blob volleyball mod runs. Connects the computed match with the game: keys in,
    /// places, points and picture out. Every machine drives its own blobs and reports their contacts, the host rules (see Sync.cs).
    /// The game itself already transfers the places of the players.
    /// </summary>
    sealed class BlobGame : MonoBehaviour
    {
        const float SetupInterval = 1f, StateInterval = 0.1f, PluginWarningAfter = 6f;
        const float ShowResult = 2.5f;                      // seconds between the last point and the end of the round
        static readonly Vec Away = new Vec(0, -50);         // place of a blob whose player has left

        sealed class Seat
        {
            public SimpleModPlayer Player;                  // null when the player has left
            public CharacterMover Mover;
            public int Id;
            public string Name;
            public float Height;                            // of the player object above the sole; the game uses the middle of the body
            public bool CanAct;
            public bool Mine => Player != null && Player.IsOwner;
            public bool Bot => Mine && Player.GamePlayer.IsAI;
        }

        static readonly AccessTools.FieldRef<CharacterMover, Vector2> MovementAxis = AccessTools.FieldRefAccess<CharacterMover, Vector2>("movementAxis");
        static readonly AccessTools.FieldRef<CharacterBase, NavMeshAgent> Agent = AccessTools.FieldRefAccess<CharacterBase, NavMeshAgent>("agent");
        static readonly AccessTools.FieldRef<SimpleModController, Camera> Cam = AccessTools.FieldRefAccess<SimpleModController, Camera>("m_cam");

        public static BlobGame Current { get; private set; }

        SimpleModController _controller;
        bool _host, _wrongVersion, _wasPlaying, _ended;
        Params _p;                                          // null until the host has sent its values
        Match _match;                                       // null until all players are there
        Bots _bots;
        int _botSet;
        Seat[] _seats = new Seat[0];                        // same order as the blobs of the match
        BlobInput[] _keys;
        View _view;
        HudText _warning;
        readonly HashSet<ushort> _withPlugin = new HashSet<ushort>();
        float _started, _nextSetup, _nextState, _nextDiag, _overAt;
        float _updated;                                     // common time up to which the match has been computed
        int _reported, _refused, _corrected, _messages;
        float _delaySum, _delayMost;
        readonly List<float> _jumps = new List<float>();     // of the ball in this round, because of messages

        /// Runs the same on all machines. Tells how long a message was on its way.
        static float NetTime => NetSystem.IsConnected && NetSystem.NetTime != null ? NetSystem.NetTime.GameTime : Time.time;

        public void Begin(SimpleModController controller, string modName)
        {
            _controller = controller;
            _host = NetSystem.IsServer;
            _started = Time.time;
            NetBridge.EnsureRegistered();
            Current = this;
            Textures.Begin();
            if (_host) _p = Plugin.ReadParams();
            Plugin.Log.LogInfo($"Blob-Volleyball laeuft in \"{modName}\" als {(_host ? "Host" : "Mitspieler")}.");
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            _view?.Destroy();
            if (_warning != null) Destroy(_warning.Root);
        }

        // ---------------------------------------------------------------- players

        /// Sorted by player number, so every machine comes to the same teams and places. Built once, when everybody is there.
        bool FindSeats()
        {
            var players = _controller.players;
            if (players == null || players.Count == 0) return false;
            var all = players.OfType<SimpleModPlayer>().Where(x => x.GamePlayer != null && x.CharacterMover != null)
                .OrderBy(x => x.GamePlayer.GlobalID).ToList();
            bool complete = all.Count == players.Count && all.Count >= GameManager.PlayerCount;
            if (all.Count == 0 || !complete && _controller.State != MinigameControllerState.Playing) return false;

            var teamIds = all.Where(x => x.GamePlayer.GameTeam != null).Select(x => x.GamePlayer.GameTeam.TeamID).Distinct().OrderBy(x => x).ToList();
            bool gameTeams = GameManager.PlayingTeamMode && teamIds.Count == 2 && all.All(x => x.GamePlayer.GameTeam != null);
            var teams = new[] { new List<Seat>(), new List<Seat>() };
            for (int i = 0; i < all.Count; i++)
            {
                var x = all[i];
                teams[gameTeams ? teamIds.IndexOf(x.GamePlayer.GameTeam.TeamID) : i % 2]
                    .Add(new Seat { Player = x, Mover = x.CharacterMover, Id = x.GamePlayer.GlobalID, Name = x.GamePlayer.Name, Height = StandingHeight(x) });
                // The core alone decides where a blob is, the bodies of the players must not push each other.
                if (x.Controller != null) x.Controller.detectCollisions = false;
            }
            _seats = teams[0].Concat(teams[1]).ToArray();
            _keys = new BlobInput[_seats.Length];
            _match = new Match(_p, teams[0].Count, teams[1].Count) { Guest = !_host };
            _bots = null;
            _view?.Destroy();
            _view = new View(_match, _seats.Select(s => s.Player.GamePlayer.MOD_UIColor).ToArray(), _seats.Select(s => s.Name).ToArray());
            HideFigures();
            Plugin.Log.LogInfo($"Aufstellung {teams[0].Count} gegen {teams[1].Count}: " + string.Join(", ", _seats.Select((s, i) => $"Blob {i} = Spieler {s.Id}{(s.Bot ? " (Bot)" : s.Mine ? "" : " (anderer Rechner)")}")));
            return true;
        }

        void HideFigures()
        {
            foreach (var s in _seats)
                if (s.Player != null) foreach (var r in s.Player.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        static float StandingHeight(SimpleModPlayer player)
        {
            var body = player.GetComponentInChildren<CharacterController>(true);
            return body == null ? 0.9f : (Mathf.Max(body.height / 2, body.radius) - body.center.y) * body.transform.lossyScale.y;
        }

        /// <summary>Called by the game while it checks whether a player may act. True = we take over the buttons.</summary>
        public bool TakeControl(CharacterBase player, bool allowed)
        {
            foreach (var s in _seats) if (s.Player == player) { s.CanAct = allowed; return true; }
            return false;
        }

        /// <summary>Replaces the game's movement: the player object follows its blob, so that the game transfers its place to the others.
        /// Returns false if the game should move this player itself.</summary>
        public bool MovePlayer(CharacterMover mover)
        {
            if (_match == null) return false;
            int i = System.Array.FindIndex(_seats, s => s.Mover == mover);
            if (i < 0 || !_seats[i].Mine) return false;

            var player = _seats[i].Player;
            BlobState blob = _match.Blobs[i];
            var agent = Agent(player);
            if (agent != null && agent.enabled) agent.enabled = false;

            var body = player.transform;
            var want = new Vector3(blob.Pos.X, blob.Pos.Y + _seats[i].Height, 0);
            var controller = player.Controller;
            if (controller != null && controller.enabled && controller.gameObject.activeInHierarchy) controller.Move(want - body.position);
            if ((body.position - want).sqrMagnitude >= 0.0004f)
            {
                body.position = want;
                Physics.SyncTransforms();                   // otherwise the CharacterController jumps back to its old place
            }

            bool still = _match.Phase == Phase.Waiting;
            mover.Velocity = still ? Vector3.zero : new Vector3(blob.Vel.X, blob.Vel.Y, 0);
            mover.Grounded = blob.Grounded;
            if (!still && blob.Vel.X != 0) MovementAxis(mover) = new Vector2(Mathf.Sign(blob.Vel.X), 0);
            return true;
        }

        // ---------------------------------------------------------------- messages

        public void OnMessage(NetPlayer sender, byte[] data)
        {
            if (!Wire.ReadHeader(data, out var type, out byte version)) return;
            if (_host)
            {
                if (version != Wire.Version || sender == null) return;
                if (type == Msg.Hello) _withPlugin.Add(sender.UserID);
                if (type != Msg.Contact || _match == null || !Wire.TryContact(data, out var c, out float at)) return;
                // Everyone may only speak for their own blobs.
                if (c.Blob >= _seats.Length || _seats[c.Blob].Player == null || _seats[c.Blob].Player.GamePlayer.NetOwner != sender) return;
                _reported++;
                PlaceRemoteBlobs();
                Delay(NetTime - at);
                if (!_match.Accept(c, _updated - at)) _refused++;
                return;
            }

            _wrongVersion = version != Wire.Version;
            if (_wrongVersion) return;
            if (type == Msg.Setup && Wire.TrySetup(data, out var p))
            {
                if (_p == null || !_p.SameAs(p)) { _p = p; _match = null; }
                Send(true, Wire.Hello());
            }
            if (type == Msg.State && _match != null && Wire.TryState(data, out var s, out float sent)) { Delay(NetTime - sent); _match.Load(s, _updated - sent); }
        }

        void Delay(float seconds) { _messages++; _delaySum += seconds; _delayMost = Mathf.Max(_delayMost, seconds); }

        /// <summary>For the test with two computers: how good the line was, and how far the ball had to jump.</summary>
        string LineReport()
        {
            _jumps.Sort();
            float At(float part) => _jumps.Count == 0 ? 0 : _jumps[(int)(part * (_jumps.Count - 1))];
            return $"Netz als {(_host ? "Host" : "Mitspieler")}: {_messages} Nachrichten, Laufzeit im Mittel {1000 * _delaySum / Mathf.Max(1, _messages):0} ms, laengste {1000 * _delayMost:0} ms. Kontakte gemeldet {_reported}, abgelehnt {_refused}. "
                + $"Ball berichtigt {_jumps.Count} mal, Sprung in der Mitte {At(0.5f):0.0}, 95 % unter {At(0.95f):0.0}, groesster {At(1):0.0} Einheiten.";
        }

        void Send(bool reliable, byte[] data)
            => NetBridge.Send(_controller, reliable ? NetRPCDelivery.RELIABLE_ORDERED : NetRPCDelivery.UNRELIABLE_SEQUENCED, data);

        void SendNews()
        {
            if (!_host)
            {
                while (_match.Contacts.Count > 0) { var c = _match.Contacts.Dequeue(); _reported++; Send(true, Wire.Contact(c, _updated - c.Ago)); }
                return;
            }
            bool news = _match.TakeNews();
            if (!news && Time.time < _nextState) return;
            _nextState = Time.time + StateInterval;
            Send(news, Wire.State(_match.Save(), _updated - _match.Behind));
        }

        // ---------------------------------------------------------------- frame

        void Update()
        {
            if (_host && _p != null && Time.time >= _nextSetup) { _nextSetup = Time.time + SetupInterval; Send(true, Wire.Setup(_p)); }
            if (_p == null || _match == null && !FindSeats()) return;

            bool playing = _controller.State == MinigameControllerState.Playing;
            if (playing && !_wasPlaying)
            {
                _ended = false;
                HideFigures();                              // the game shows them again when they appear
                if (_host) _match.Start(Random.Range(0, 2));
            }
            _wasPlaying = playing;

            PlaceRemoteBlobs();
            for (int i = 0; i < _seats.Length; i++)
            {
                var s = _seats[i];
                if (!s.Mine || s.Bot) continue;
                _keys[i] = playing && s.CanAct && s.Player.GamePlayer.RewiredPlayer != null ? Controls.Read(s.Player.GamePlayer.RewiredPlayer) : new BlobInput();
            }
            _match.Update(Time.deltaTime, _keys, playing ? BotsNow() : null);
            _updated = NetTime;
            if (_match.Corrections != _corrected) { _corrected = _match.Corrections; _jumps.Add(_match.LastCorrection); }
            while (_match.Events.Count > 0) OnEvent(_match.Events.Dequeue());
            SendNews();
            if (playing) KeepClock();
            if (Plugin.Diagnose && Time.time >= _nextDiag)
            {
                _nextDiag = Time.time + 0.5f;
                Plugin.Log.LogInfo($"DIAG {_controller.State} {_match.Phase} {_match.Score[0]}:{_match.Score[1]} ball={_match.Ball.Pos} v={_match.Ball.Vel} tempo={_match.Rate:0} bild={Time.deltaTime * 1000:0}ms gemeldet={_reported} abgelehnt={_refused} "
                    + string.Join(" ", _seats.Select((s, i) => $"{i}{(s.Mine ? "" : "*")}{(s.CanAct ? "" : "-")}={_match.Blobs[i].Pos}")));
            }
        }

        void PlaceRemoteBlobs()
        {
            for (int i = 0; i < _seats.Length; i++)
            {
                var s = _seats[i];
                _match.Remote[i] = !s.Mine;
                if (s.Mine) continue;
                if (s.Player == null) { _match.Blobs[i].Pos = Away; _match.Blobs[i].Vel = new Vec(); continue; }
                Vector3 at = s.Player.transform.position, v = s.Player.velocity.Value;
                _match.Blobs[i].Pos = new Vec(at.x, Mathf.Max(0, at.y - s.Height));
                _match.Blobs[i].Vel = new Vec(v.x, v.y);
            }
        }

        /// The game may hand over the blob of a player who left to a bot, so the set can change.
        Bots BotsNow()
        {
            int set = 0;
            for (int i = 0; i < _seats.Length; i++) if (_seats[i].Bot) set |= 1 << i;
            if (_bots == null || set != _botSet) { _botSet = set; _bots = new Bots(_match, Plugin.Bots, Random.Range(1, 1 << 30), i => (set >> i & 1) != 0); }
            return _bots;
        }

        void OnEvent(MatchEvent e)
        {
            if (e.Type == MatchEventType.Touch) return;
            _view.Show(e);
            if (e.Type == MatchEventType.Serve) return;
            Plugin.Log.LogInfo($"{(e.Type == MatchEventType.Point ? "Punkt" : "Sieg")} fuer {View.TeamName[e.Team]}, {_match.Score[0]}:{_match.Score[1]}, noch {_match.TimeLeft:0} s, Kontakte gemeldet {_reported}, abgelehnt {_refused}.");
            if (e.Type == MatchEventType.Over) { _overAt = Time.time; if (_messages > 0) Plugin.Log.LogInfo(LineReport()); return; }
            if (!_host) return;
            for (int i = 0; i < _seats.Length; i++)
                if (_seats[i].Player != null && _match.Blobs[i].Team == e.Team) _seats[i].Player.Score++;
        }

        /// The clock of the game shows our time, but never runs out: the last rally is played to its end, then the host ends the round.
        void KeepClock()
        {
            if (_ended) return;
            _controller.TimeRemaining = Mathf.Max(1f, _match.TimeLeft);
            if (!_host || _match.Phase != Phase.Over || Time.time < _overAt + ShowResult) return;
            _ended = true;
            Plugin.Log.LogInfo("Runde beendet.");
            _controller.EndRound(1f, 1f, false);            // the same call the game makes when its time is up
        }

        // ---------------------------------------------------------------- picture

        void LateUpdate()
        {
            var cam = Cam(_controller);
            if (cam == null) return;
            if (_match == null) { Warn(cam); return; }
            if (_warning != null) { Destroy(_warning.Root); _warning = null; }

            var missing = _host && Time.time - _started > PluginWarningAfter
                ? _seats.Where(s => s.Player != null && !s.Mine && s.Player.GamePlayer.NetOwner != null && !_withPlugin.Contains(s.Player.GamePlayer.NetOwner.UserID)).Select(s => s.Name).ToArray()
                : new string[0];
            _view.Update(cam, missing.Length == 0 ? "" : "Ohne passendes Blob-Plugin: " + string.Join(", ", missing));
        }

        void Warn(Camera cam)
        {
            string why = _wrongVersion ? "Blob-Volleyball: Der Host hat eine andere Plugin-Version."
                : !_host && _p == null && Time.time - _started > PluginWarningAfter ? "Blob-Volleyball: Der Host hat das Plugin nicht." : "";
            if (why == "") return;
            if (_warning == null) _warning = new HudText(cam.transform, "Hinweis", new Vector3(0, 2.5f, 10), 5);
            _warning.Set(why, Color.yellow);
        }
    }
}
