using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Scheibenkick.Core;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.PostProcessing;
using ZP.Net;

namespace Scheibenkick
{
    /// <summary>
    /// Lives on the minigame controller while one of our mods runs. Connects the core to the game: players, keys, messages, picture.
    /// The player objects of the game are not used, they stand invisibly where the mod has put them.
    /// </summary>
    sealed class KickGame : MonoBehaviour
    {
        // RoundEndsAfter: the words of the winner begin to leave then. The game itself takes 2 more seconds to its result screen.
        const float SetupInterval = 1f, PluginWarningAfter = 6f, RoundEndsAfter = 1.9f, FlashTime = 2f / 60f;

        sealed class Seat
        {
            public SimpleModPlayer Player;
            public int Id, Team, Number;
            public string Name;
            public bool CanAct;
            public readonly Controls Controls = new Controls();
            public bool Human => Player.IsOwner && !Player.GamePlayer.IsAI;
        }

        /// <summary>What is on the screen of one disc. Drawn between the last two steps, so it runs smoothly at any frame rate.</summary>
        sealed class Shown
        {
            public DiscView View;
            public int Team;
            public Vec Before, Now;
            public byte Kicks;
            public float Flash = -9;
            public bool Fresh = true;
        }

        static readonly AccessTools.FieldRef<SimpleModController, Camera> Cam = AccessTools.FieldRefAccess<SimpleModController, Camera>("m_cam");
        static readonly AccessTools.FieldRef<CharacterBase, NavMeshAgent> Agent = AccessTools.FieldRefAccess<CharacterBase, NavMeshAgent>("agent");
        static readonly AccessTools.FieldRef<MinigameController, UIMinigameTimer> GameClock = AccessTools.FieldRefAccess<MinigameController, UIMinigameTimer>("ui_timer");

        public static KickGame Current { get; private set; }

        SimpleModController _controller;
        Params _p;                            // null until the host has started the game for us
        FieldKind _kind;
        bool _isHost, _wrongVersion, _clockHidden;
        Host _host;                           // host
        Guest _guest;                         // everyone else
        readonly List<Seat> _seats = new List<Seat>();
        readonly Dictionary<int, Bot> _bots = new Dictionary<int, Bot>();
        readonly Dictionary<int, Shown> _shown = new Dictionary<int, Shown>();
        readonly HashSet<ushort> _withPlugin = new HashSet<ushort>();
        readonly List<Moves> _moves = new List<Moves>();
        Transform _root;
        Hud _hud;
        Label _warning;
        DiscView _ballView;
        Vec _ballBefore, _ballNow;
        View _view; bool _anyView;
        float _acc, _started, _nextSetup, _nextDiag, _over = -1;
        int _untilSend, _steps;
        byte _round; Phase _phase;
        bool _done, _left;                    // the round of the game is over, and the game has noticed

        World World => _isHost ? _host.World : _guest.World;
        Phase CurrentPhase => _isHost ? _host.Match.Phase : _guest.Phase;

        public void Begin(SimpleModController controller, string modName)
        {
            _controller = controller;
            _isHost = NetSystem.IsServer;
            _started = Time.time;
            NetBridge.EnsureRegistered();
            Current = this;
            Plugin.Log.LogInfo($"Scheibenkick laeuft in \"{modName}\" als {(_isHost ? "Host" : "Mitspieler")}.");
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            Clear();
            if (_filter != null) _filter.volumeLayer = _filterBefore;
        }

        PostProcessLayer _filter; LayerMask _filterBefore;

        /// <summary>The game makes all colours stronger. Ours are measured from the original, so they must arrive as they are.
        /// Only the colour effects go, the smooth edges stay.</summary>
        void PlainColours(Camera cam)
        {
            var layer = cam.GetComponentInChildren<PostProcessLayer>(true);
            if (layer == null || layer == _filter) return;
            _filter = layer; _filterBefore = layer.volumeLayer; layer.volumeLayer = 0;
            Plugin.Log.LogInfo($"Farbkorrektur aus, Kantenglaettung {layer.antialiasingMode}.");
        }

        void Clear()
        {
            _hud?.Destroy(); _hud = null; _shown.Clear(); _ballView = null; _anyView = false;
            if (_root != null) Destroy(_root.gameObject);
            Draw.Release();
        }

        /// <summary>Builds the pitch. The core objects are made anew as well.</summary>
        void Activate(Params p, FieldKind kind)
        {
            Clear();
            float t = Time.realtimeSinceStartup;
            _p = p; _kind = kind;
            _root = new GameObject("Scheibenkick").transform; _root.localScale = Vector3.one * Draw.U; _root.position = Draw.At(new Vec());
            new Pitch(_root, p, new Field(p, kind));
            _ballView = new DiscView(_root, "Ball", p[P.BallRadius], Color.white, 30);
            if (!_isHost) _guest = new Guest(p, kind);
            Plugin.Log.LogInfo($"Feld {kind} aufgebaut in {(Time.realtimeSinceStartup - t) * 1000:0} ms.");
        }

        // ---------------------------------------------------------------- messages

        public void OnMessage(NetPlayer sender, byte[] data)
        {
            if (!Wire.ReadHeader(data, out var type, out byte version)) return;
            if (_isHost)
            {
                if (version != Wire.Version || sender == null || _host == null) return;
                if (type == Msg.Hello) _withPlugin.Add(sender.UserID);
                if (type != Msg.Moves || !Wire.TryMoves(data, _moves)) return;
                // Everyone may only speak for his own discs.
                foreach (var m in _moves) if (_seats.Any(s => s.Id == m.Id && s.Player != null && !s.Player.IsOwner && s.Player.GamePlayer.NetOwner == sender)) _host.Receive(m);
                return;
            }

            _wrongVersion = version != Wire.Version;
            if (_wrongVersion) return;
            if (type == Msg.Setup && Wire.TrySetup(data, out var p, out var kind))
            {
                if (_p == null || !_p.SameAs(p) || kind != _kind) Activate(p, kind);
                NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Wire.Hello());
            }
            if (_guest != null && type == Msg.Snapshot && Wire.TrySnap(data, out var snap)) _guest.Receive(snap);
        }

        void SendAll()
        {
            if (_isHost) NetBridge.Send(_controller, NetRPCDelivery.UNRELIABLE_SEQUENCED, Wire.Snap(_host.Snapshot()));
            else
            {
                _guest.Moves(_moves);
                if (_moves.Count > 0) NetBridge.Send(_controller, NetRPCDelivery.UNRELIABLE_SEQUENCED, Wire.Move(_moves));
            }
        }

        // ---------------------------------------------------------------- players

        void FindSeats()
        {
            bool changed = false;
            for (int i = _seats.Count - 1; i >= 0; i--)
                if (_seats[i].Player == null) { _host?.Remove(_seats[i].Id); _bots.Remove(_seats[i].Id); _seats.RemoveAt(i); changed = true; }
            var players = _controller.players;
            if (players != null && players.Count != _seats.Count)
            {
                // Sorted by player number, so every machine comes to the same numbers.
                var all = players.OfType<SimpleModPlayer>().Where(x => x.GamePlayer != null && x.CharacterMover != null).OrderBy(x => x.GamePlayer.GlobalID).ToList();
                var ids = all.Where(x => x.GamePlayer.GameTeam != null).Select(x => x.GamePlayer.GameTeam.TeamID).Distinct().OrderBy(x => x).ToList();
                bool gameTeams = GameManager.PlayingTeamMode && ids.Count > 0 && ids.Count % 2 == 0 && all.All(x => x.GamePlayer.GameTeam != null);
                for (int i = 0; i < all.Count; i++)
                {
                    var x = all[i]; int id = x.GamePlayer.GlobalID;
                    if (_seats.Any(s => s.Id == id)) continue;
                    _seats.Add(new Seat { Player = x, Id = id, Name = x.GamePlayer.Name, Number = i + 1, Team = gameTeams ? ids.IndexOf(x.GamePlayer.GameTeam.TeamID) % 2 : i % 2 });
                    if (x.Controller != null) x.Controller.detectCollisions = false;
                    foreach (var r in x.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                    changed = true;
                }
                if (changed && CurrentPhaseOrWaiting == Phase.Waiting)         // the players appear one after another: number and divide anew
                {
                    _seats.Sort((a, b) => a.Id.CompareTo(b.Id));
                    for (int i = 0; i < _seats.Count; i++) { _seats[i].Number = i + 1; if (!gameTeams) _seats[i].Team = i % 2; }
                }
            }
            if (_isHost && changed && CurrentPhaseOrWaiting == Phase.Waiting && _seats.Count > 0) Prepare();
        }

        Phase CurrentPhaseOrWaiting => (_isHost ? _host == null : _guest == null) ? Phase.Waiting : CurrentPhase;

        /// <summary>Host: new match with everyone who is there.</summary>
        void Prepare()
        {
            var p = Plugin.ReadParams(); var kind = Field.For(p, _seats.Count);
            if (_p == null || !_p.SameAs(p) || kind != _kind) Activate(p, kind);
            _host = new Host(_p, kind, _host); _bots.Clear(); _over = -1; _done = _left = false; _acc = 0; _nextSetup = 0;
            foreach (var s in _seats) _host.Add(s.Id, s.Team, s.Player.IsOwner);
            _host.FillUp();
            _host.Match.Place(_host.World);
        }

        /// <summary>Called by the game while it checks whether a player may act. True = we take over the buttons.</summary>
        public bool TakeControl(CharacterBase player, bool allowed)
        {
            foreach (var s in _seats) if (s.Player == player) { s.CanAct = allowed; return true; }
            return false;
        }

        /// <summary>Instead of the game's movement: the player object stays where it is.</summary>
        public bool HoldPlayer(CharacterMover mover)
        {
            foreach (var s in _seats)
                if (s.Player != null && s.Player.CharacterMover == mover) { mover.Velocity = Vector3.zero; return true; }
            return false;
        }

        // ---------------------------------------------------------------- frame

        void Update()
        {
            FindSeats();
            if (_isHost ? _host == null : _guest == null) return;
            foreach (var s in _seats)
            {
                var agent = Agent(s.Player); if (agent != null && agent.enabled) agent.enabled = false;      // the game's own bots would walk about
                if (!s.Human) continue;
                if (s.CanAct && s.Player.GamePlayer.RewiredPlayer != null) s.Controls.Read(s.Player.GamePlayer.RewiredPlayer); else s.Controls.Clear();
            }

            bool running = _controller.State == MinigameControllerState.Playing;
            if (_isHost) RunHost(running);
            // The game ends the round by itself as soon as its own clock is at zero. Ours decides when that is.
            if (!running) _clockHidden = false;              // the game shows it again with every round
            if (running) { _controller.TimeRemaining = _done ? 0 : 60; HideClock(); }

            _acc += Mathf.Min(Time.deltaTime, 0.1f);
            bool stepped = false;
            for (; _acc >= World.StepTime; _acc -= World.StepTime)
            {
                Step(); stepped = true;
            }
            if (stepped && _untilSend <= 0) { _untilSend = 2; SendAll(); }
            Announce();
            if (Plugin.Diagnose) Diagnose();
        }

        void RunHost(bool running)
        {
            if (_done) { if (!running) _left = true; else if (_left) Prepare(); }       // the mod may be set to several rounds
            if (running && _host.Match.Phase == Phase.Waiting) { _host.Match.Start(_host.World); Plugin.Log.LogInfo($"Anpfiff mit {_host.World.Bodies.Count} Scheiben, davon {_seats.Count} Spieler."); }
            if (_host.Match.Phase == Phase.Over)
            {
                if (_over < 0) { _over = Time.time; Plugin.Log.LogInfo($"Schluss: {_host.Match.Score[0]}:{_host.Match.Score[1]}{(_host.Match.Overtime ? " nach Verlaengerung" : "")}, {_steps / 60} s."); }
                if (Time.time - _over > RoundEndsAfter) _done = true;
            }
            if (Time.time < _nextSetup) return;
            _nextSetup = Time.time + SetupInterval;
            NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Wire.Setup(_p, _kind));
        }

        void HideClock()
        {
            if (_clockHidden) return;
            var clock = GameClock(_controller);
            if (clock == null) return;
            clock.Hide(); _clockHidden = true;
        }

        void Step()
        {
            foreach (var s in _shown.Values) s.Before = s.Now;
            _ballBefore = _ballNow;
            if (_isHost)
            {
                var m = _host.Match;
                foreach (var b in _host.World.Bodies)
                {
                    var seat = _seats.FirstOrDefault(x => x.Id == b.Id);
                    if (!b.Live)                                          // a player of another machine
                    {
                        if (seat == null || !seat.Player.IsOwner) continue;
                        _host.TakeOver(b.Id);                             // he has left, the game has turned him into a bot of ours
                        Plugin.Log.LogInfo($"Scheibe {b.Id} spielt jetzt der Host.");
                    }
                    if (seat != null && seat.Human) b.In = seat.Controls.Take();
                    else if (!Plugin.BotsPlay || m.Phase == Phase.Waiting || m.Phase == Phase.Over) b.In = new Core.Input();
                    else
                    {
                        if (!_bots.TryGetValue(b.Id, out var bot)) _bots[b.Id] = bot = new Bot(Random.Range(0, 1 << 30));
                        b.In = bot.Think(_host.World, m, b);
                    }
                }
                int red = m.Score[0], blue = m.Score[1];
                _host.Step();
                for (int team = 0; team < 2; team++)
                    if (m.Score[team] > (team == 0 ? red : blue)) foreach (var s in _seats) if (s.Team == team && s.Player != null) s.Player.Score++;
            }
            else
            {
                foreach (var s in _seats)
                {
                    if (!s.Player.IsOwner) continue;
                    var b = _guest.Own(s.Id);
                    if (b != null) b.In = s.Human ? s.Controls.Take() : new Core.Input();
                }
                _guest.Step();
            }
            _steps++; _untilSend--;

            Follow();
        }

        /// <summary>Takes over the places after a step, and hears who has kicked.</summary>
        void Follow()
        {
            byte round = _isHost ? _host.Match.Round : _guest.Last == null ? (byte)0 : _guest.Last.Round;
            bool cut = round != _round; _round = round;                      // kickoff: everyone is simply there, nobody glides
            foreach (var b in World.Bodies)
            {
                var s = ShownOf(b);
                s.Now = _isHost ? b.Pos : _guest.Shown(b);
                if (s.Fresh) { s.Kicks = b.Kicks; s.Before = s.Now; s.Fresh = false; }
                if (cut) s.Before = s.Now;
                if (s.Kicks != b.Kicks) { s.Kicks = b.Kicks; s.Flash = Time.time; Sounds.Kick(); }
            }
            _ballNow = _isHost ? _host.World.Ball.Pos : _guest.ShownBall;
            if (cut) _ballBefore = _ballNow;
        }

        Shown ShownOf(Body b)
        {
            if (_shown.TryGetValue(b.Id, out var s) && s.Team == b.Team) return s;
            s?.View.Destroy();
            var seat = _seats.FirstOrDefault(x => x.Id == b.Id); bool own = seat != null && seat.Human; float r = _p[P.DiscRadius];
            s = new Shown { Team = b.Team, View = new DiscView(_root, "Scheibe " + b.Id, r, Team.Color[b.Team], 20) };
            s.View.Write(seat == null ? "+" : seat.Number.ToString(), own ? "" : seat == null ? "Ersatz" : seat.Name, r);
            if (own) s.View.AddRing(Visible(seat.Player.GamePlayer.MOD_UIColor));
            return _shown[b.Id] = s;
        }

        /// The ring is bright and half transparent like in the original, with a touch of the player's colour.
        static Color Visible(Color c) { c = Color.Lerp(c, Color.white, 0.35f); c.a = 0.6f; return c; }

        /// <summary>Goal and end of the match, on every machine from its own state.</summary>
        void Announce()
        {
            var phase = CurrentPhase;
            if (phase == _phase) return;
            _phase = phase;
            int team = _isHost ? _host.Match.Team : _guest.Last?.Team ?? -1;
            if (phase == Phase.GoalPause && team >= 0) { _hud?.Say(Team.Name[team], "trifft!", Team.Color[team]); Sounds.Goal(); }
            if (phase == Phase.Over) { if (team >= 0) _hud?.Say(Team.Name[team], "gewinnt!", Team.Color[team]); else _hud?.Say("Unent-", "schieden!", Color.white); }
        }

        void Diagnose()
        {
            if (Time.time < _nextDiag) return;
            _nextDiag = Time.time + 1;
            Plugin.Log.LogInfo($"DIAG {(_isHost ? "Host" : "Gast")} {CurrentPhase} Schritt {_steps} Bild {Time.unscaledDeltaTime * 1000:0} ms Ball {World.Ball.Pos} {World.Ball.Vel} "
                + (_isHost ? "Vorrat " + _host.Reserves() : $"nachgerechnet {_guest.Replayed} Schritte, groesste Korrektur {_guest.TakeCorrection():0.0}"));
        }

        // ---------------------------------------------------------------- picture

        void LateUpdate()
        {
            if (_isHost ? _host == null : _guest == null) { WarnWithoutHost(); return; }
            if (_warning != null) { Destroy(_warning.Root.gameObject); _warning = null; }

            foreach (int id in _shown.Keys.Where(id => World.Bodies.All(b => b.Id != id)).ToList()) { _shown[id].View.Destroy(); _shown.Remove(id); }
            float part = Mathf.Clamp01(_acc / World.StepTime);
            Vec Between(Vec a, Vec b) => a + (b - a) * part;
            foreach (var b in World.Bodies)
            {
                var s = ShownOf(b); if (s.Fresh) { s.Before = s.Now = b.Pos; s.Kicks = b.Kicks; s.Fresh = false; }
                s.View.Set(Between(s.Before, s.Now), b.Armed || Time.time - s.Flash < FlashTime);
            }
            Vec ball = Between(_ballBefore, _ballNow); _ballView.Set(ball, false);

            var cam = Cam(_controller);
            if (cam == null) return;
            var mine = _seats.Where(s => s.Human && _shown.ContainsKey(s.Id)).ToList();
            Vec me = mine.Count > 0 ? Between(_shown[mine[0].Id].Before, _shown[mine[0].Id].Now) : ball;
            Look(cam, View.Of(_p, World.Field, cam.aspect, mine.Count != 1, ball, me));

            if (_hud == null || !_hud.Alive) { _hud?.Destroy(); _hud = new Hud(cam); }
            var last = _isHost ? null : _guest.Last; var m = _isHost ? _host.Match : null;
            _hud.Update(cam, m != null ? m.Score[0] : last?.ScoreA ?? 0, m != null ? m.Score[1] : last?.ScoreB ?? 0, m != null ? m.Left : last?.Left ?? _p[P.PlaySeconds], m != null ? m.Overtime : last != null && last.Overtime, Missing());
        }

        void Look(Camera cam, View want)
        {
            float glide = !_anyView || _p[P.CameraGlide] < 0.01f ? 1 : 1 - Mathf.Exp(-Time.deltaTime / _p[P.CameraGlide]);
            if (!_anyView) { _view = want; PlainColours(cam); }
            _view.Middle += (want.Middle - _view.Middle) * glide; _view.Height = want.Height; _anyView = true;
            cam.orthographic = true; cam.orthographicSize = _view.Height * Draw.U / 2;
            cam.nearClipPlane = 0.1f; cam.farClipPlane = Mathf.Max(cam.farClipPlane, 100);
            cam.transform.SetPositionAndRotation(Draw.At(_view.Middle) + Vector3.back * 20, Quaternion.identity);
        }

        string Missing()
        {
            if (!_isHost || Time.time - _started < PluginWarningAfter) return "";
            var names = _seats.Where(s => s.Player != null && !s.Player.IsOwner && s.Player.GamePlayer.NetOwner != null && !_withPlugin.Contains(s.Player.GamePlayer.NetOwner.UserID)).Select(s => s.Name).ToArray();
            return names.Length == 0 ? "" : "Ohne passendes Scheibenkick-Plugin: " + string.Join(", ", names);
        }

        void WarnWithoutHost()
        {
            string why = _isHost ? "" : _wrongVersion ? "Scheibenkick: Der Host hat eine andere Plugin-Version."
                : Time.time - _started > PluginWarningAfter ? "Scheibenkick: Der Host hat das Plugin nicht." : "";
            var view = Cam(_controller);
            if (why == "" || view == null) return;
            if (_warning == null) _warning = new Label(view.transform, "Hinweis", new Vector3(0, 2.5f, 10), 0.5f, 200, 0.06f);
            _warning.Set(why, Color.yellow);
        }
    }
}
