using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Sideswipe.Core;
using UnityEngine;
using UnityEngine.AI;
using ZP.Net;

namespace Sideswipe
{
    /// <summary>
    /// Lives on the minigame controller while a Sideswipe mod runs. The host computes the ball, the goals and the score.
    /// Every machine drives its own cars; the game itself already transfers their positions.
    /// </summary>
    sealed class SideswipeGame : MonoBehaviour
    {
        const float SnapshotInterval = 1f / 30f, SetupInterval = 1f, PluginWarningAfter = 6f;

        sealed class Car
        {
            public SimpleModPlayer Player;
            public CharacterMover Mover;
            public int Id, Team, Index;
            public CarState State;            // only meaningful for cars driven on this machine
            public bool CanAct;
            public Transform View;
            public GameObject Flame;
            public Transform BarRoot;
            public BoostBar Bar;
            public float RamPause;
            public float Height;              // of the player object above the floor when standing; the game uses the middle of the body
            public Vector3 Nose = Vector3.right;
            public bool Mine => Player.IsOwner;
        }

        static readonly AccessTools.FieldRef<CharacterMover, Vector2> MovementAxis = AccessTools.FieldRefAccess<CharacterMover, Vector2>("movementAxis");
        static readonly AccessTools.FieldRef<CharacterBase, NavMeshAgent> Agent = AccessTools.FieldRefAccess<CharacterBase, NavMeshAgent>("agent");
        static readonly AccessTools.FieldRef<SimpleModController, Camera> Cam = AccessTools.FieldRefAccess<SimpleModController, Camera>("m_cam");

        public static SideswipeGame Current { get; private set; }

        SimpleModController _controller;
        Params _p;                            // null until the host has started the game for us
        bool _host, _wrongVersion;
        Match _match;                         // host
        RemoteBall _remote;                   // everyone else
        readonly List<Car> _cars = new List<Car>();
        readonly List<CarBody> _bodies = new List<CarBody>();
        readonly HashSet<ushort> _withPlugin = new HashSet<ushort>();
        Transform _root, _ballView;
        Pads _pads;
        Transform[] _padViews;
        Vec _lastBallVel;
        float _nextDiag, _nextSnapshot, _nextSetup, _started, _messageUntil;
        string _message = "";
        Color _messageColor;
        ushort _seq;
        HudText _scoreText, _messageText, _missingText, _warning;

        Phase CurrentPhase => _host ? _match.Phase : _remote.Phase;

        public void Begin(SimpleModController controller, string modName)
        {
            _controller = controller;
            _host = NetSystem.IsServer;
            _started = Time.time;
            NetBridge.EnsureRegistered();
            Current = this;
            Plugin.Log.LogInfo($"Sideswipe laeuft in \"{modName}\" als {(_host ? "Host" : "Mitspieler")}.");
            if (_host) Activate(Plugin.ReadParams());
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (_root != null) Destroy(_root.gameObject);
        }

        void Activate(Params p)
        {
            _p = p;
            _cars.Clear();                        // their pictures are below _root
            if (_root != null) Destroy(_root.gameObject);
            _root = new GameObject("Sideswipe").transform;
            Visuals.BuildArena(_root, p);
            _ballView = Visuals.BuildBall(_root, p);
            _pads = new Pads(p);
            _padViews = _pads.Pos.Select(x => Visuals.BuildPad(_root, new Vector3(x.X, x.Y, 0))).ToArray();
            _scoreText = new HudText(_root, "Spielstand", new Vector3(0, p[P.ArenaHeight] + 2.3f, -2.6f), 20);
            _messageText = new HudText(_root, "Meldung", new Vector3(0, p[P.ArenaHeight] * 0.66f, -3), 26);
            _missingText = new HudText(_root, "Fehlendes Plugin", new Vector3(0, -1.6f, -3), 9);
            if (_host) _match = new Match(p);
            else _remote = new RemoteBall();
        }

        // ---------------------------------------------------------------- messages

        public void OnMessage(NetPlayer sender, byte[] data)
        {
            if (!Wire.ReadHeader(data, out var type, out byte version)) return;
            if (_host)
            {
                if (type == Msg.Hello && version == Wire.Version && sender != null) _withPlugin.Add(sender.UserID);
                return;                       // the host takes nothing else from anyone
            }

            _wrongVersion = version != Wire.Version;
            if (_wrongVersion) return;
            if (type == Msg.Setup && Wire.TrySetup(data, out var p))
            {
                if (_p == null || !_p.SameAs(p)) Activate(p);
                NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Wire.Hello());
            }
            if (_p == null) return;
            if (type == Msg.Snapshot && Wire.TrySnap(data, out var s)) _remote.Receive(s);
            if (type == Msg.Event && Wire.TryEvent(data, out var e, out int team, out int scorer)) OnEvent(e, team, scorer);
        }

        void OnEvent(MatchEvent e, int team, int scorer)
        {
            if (e == MatchEvent.Kickoff)
            {
                foreach (var c in _cars) if (c.Mine) PlaceAtKickoff(c);
                _pads.Reset();
                Sounds.Kickoff();
                Show("ANSTOSS", Color.white, _p[P.KickoffDelay]);
            }
            else if (e == MatchEvent.Goal)
            {
                GoalExplosion(team);
                var by = _cars.FirstOrDefault(c => c.Id == scorer);
                string name = by == null ? "" : by.Team == team ? "\n<size=60%><noparse>" + by.Player.GamePlayer.Name + "</noparse></size>" : "\n<size=60%>Eigentor: <noparse>" + by.Player.GamePlayer.Name + "</noparse></size>";
                Show($"TOR FÜR {Visuals.TeamName[team]}!" + name, Visuals.TeamColor[team], _p[P.GoalPause]);
            }
        }

        void Show(string text, Color color, float seconds) { _message = text; _messageColor = color; _messageUntil = Time.time + seconds; }

        // ---------------------------------------------------------------- frame

        void Update()
        {
            if (_p == null) return;
            FindCars();
            _bodies.Clear();
            foreach (var c in _cars)
                if ((_host || c.Mine) && !c.Player.IsDead) _bodies.Add(Body(c));

            UpdatePads();
            UpdateRams();
            if (_host) UpdateHost();
            else _remote.Update(_p, _bodies, Time.deltaTime);
        }

        void UpdatePads()
        {
            _pads.Update(Time.deltaTime);
            if (CurrentPhase != Phase.Play) return;
            foreach (var c in _cars)
            {
                if (c.Player.IsDead) continue;
                Vec pos = c.Mine ? c.State.Pos : Centre(c);
                if (!_pads.Touch(_p, pos, out int pad)) continue;
                if (c.Mine) c.State.Boost = Mathf.Min(100f, c.State.Boost + _p[P.PadBoost]);
                Burst.Spawn(_root, _padViews[pad].localPosition, new Color(1f, 0.8f, 0.2f), 10, 7f);
                Sounds.Pad();
            }
        }

        void UpdateRams()
        {
            if (CurrentPhase != Phase.Play) return;
            foreach (var c in _cars)
            {
                c.RamPause -= Time.deltaTime;
                if (!c.Mine || c.RamPause > 0 || c.Player.IsDead) continue;
                foreach (var o in _cars)
                {
                    if (o == c || o.Player.IsDead) continue;
                    var other = Body(o);
                    if (!Ram.Hit(_p, c.State.Pos, c.State.Vel, other.Pos, other.Vel, out Vec v)) continue;
                    c.State.Vel = v; c.State.Grounded = false; c.RamPause = Ram.Pause;
                    Burst.Spawn(_root, new Vector3(c.State.Pos.X, c.State.Pos.Y, -0.5f), Color.white, 14, 9f);
                    Sounds.Ram();
                    break;
                }
            }
        }

        /// The whole ball side blows up: shards in team colour, and every car near the goal is thrown back.
        void GoalExplosion(int team)
        {
            float side = team == 0 ? 1f : -1f;           // team 0 scores in the right goal
            var at = new Vec(side * _p[P.ArenaWidth] / 2, _p[P.GoalBottom] + _p[P.GoalHeight] / 2);
            Burst.Spawn(_root, new Vector3(at.X, at.Y, 0), Visuals.TeamColor[team], 60, 20f);
            Burst.Spawn(_root, new Vector3(at.X, at.Y, 0), Color.white, 25, 13f);
            Sounds.Goal();
            foreach (var c in _cars)
            {
                if (!c.Mine) continue;
                Vec d = c.State.Pos - at;
                if (d.Length > 10f) continue;
                c.State.Vel = d.NormalizedOr(new Vec(-side, 0)) * (24f - d.Length * 1.4f) + new Vec(0, 6f);
                c.State.Grounded = false;
            }
        }

        void UpdateHost()
        {
            var e = _match.Update(_bodies, Time.deltaTime, _controller.State == MinigameControllerState.Playing);
            if (e != MatchEvent.None)
            {
                int scorer = _match.LastTouch;
                if (e == MatchEvent.Goal)
                    foreach (var c in _cars) if (c.Team == _match.ScoringTeam) c.Player.Score++;
                NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Wire.Event(e, _match.ScoringTeam, scorer));
                OnEvent(e, _match.ScoringTeam, scorer);
                _nextSnapshot = 0;
            }

            if (Time.time >= _nextSetup)
            {
                _nextSetup = Time.time + SetupInterval;
                NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Wire.Setup(_p));
            }
            if (Time.time >= _nextSnapshot)
            {
                _nextSnapshot = Time.time + SnapshotInterval;
                NetBridge.Send(_controller, NetRPCDelivery.UNRELIABLE_SEQUENCED, Wire.Snap(new Snapshot
                {
                    Seq = ++_seq, Phase = _match.Phase, Ball = _match.Ball,
                    ScoreA = (byte)Mathf.Min(_match.Score[0], 255), ScoreB = (byte)Mathf.Min(_match.Score[1], 255)
                }));
            }
        }

        CarBody Body(Car c)
        {
            if (c.Mine) return new CarBody { Id = c.Id, Team = c.Team, Pos = c.State.Pos, Vel = c.State.Vel };
            Vector3 v = c.Player.velocity.Value;
            return new CarBody { Id = c.Id, Team = c.Team, Pos = Centre(c), Vel = new Vec(v.x, v.y) };
        }

        /// Where the car is, and where the player object has to be for that.
        Vec Centre(Car c) { var at = c.Player.transform.position; return new Vec(at.x, at.y - c.Height + _p[P.CarRadius]); }
        Vector3 BodyAt(Car c) => new Vector3(c.State.Pos.X, c.State.Pos.Y - _p[P.CarRadius] + c.Height, 0);

        static float StandingHeight(SimpleModPlayer player)
        {
            var body = player.GetComponentInChildren<CharacterController>(true);
            return body == null ? 0.9f : (Mathf.Max(body.height / 2, body.radius) - body.center.y) * body.transform.lossyScale.y;
        }

        // ---------------------------------------------------------------- cars

        void FindCars()
        {
            _cars.RemoveAll(c =>
            {
                if (c.Player != null) return false;
                if (c.View != null) Destroy(c.View.gameObject);
                if (c.BarRoot != null) Destroy(c.BarRoot.gameObject);
                return true;
            });
            var players = _controller.players;
            if (players == null || players.Count == _cars.Count) return;

            // Sorted by player number, so every machine comes to the same teams.
            var all = players.OfType<SimpleModPlayer>().Where(x => x.GamePlayer != null && x.CharacterMover != null)
                .OrderBy(x => x.GamePlayer.GlobalID).ToList();
            var teamIds = all.Where(x => x.GamePlayer.GameTeam != null).Select(x => x.GamePlayer.GameTeam.TeamID).Distinct().OrderBy(x => x).ToList();
            bool gameTeams = GameManager.PlayingTeamMode && teamIds.Count == 2 && all.All(x => x.GamePlayer.GameTeam != null);
            var size = new int[2];
            for (int i = 0; i < all.Count; i++)
            {
                int team = gameTeams ? teamIds.IndexOf(all[i].GamePlayer.GameTeam.TeamID) : i % 2;
                int index = size[team]++;
                if (_cars.Any(c => c.Player == all[i])) continue;
                AddCar(all[i], team, index);
            }
        }

        void AddCar(SimpleModPlayer player, int team, int index)
        {
            var c = new Car { Player = player, Mover = player.CharacterMover, Id = player.GamePlayer.GlobalID, Team = team, Index = index };
            c.Height = StandingHeight(player);
            c.State = CarSim.Spawn(_p, team, index);
            c.Nose = new Vector3(c.State.Nose.X, 0, 0);
            c.View = Visuals.BuildCar(_root, _p[P.CarRadius], Visuals.TeamColor[team], player.GamePlayer.MOD_UIColor, out c.Flame);
            c.BarRoot = Visuals.Group(_root, "Tankanzeige");
            foreach (var r in player.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            _cars.Add(c);
            if (c.Mine && CurrentPhase != Phase.Waiting) PlaceAtKickoff(c);   // joined after the kickoff message
            Plugin.Log.LogInfo($"Auto fuer Spieler {c.Id}, Team {Visuals.TeamName[team]}, Standhoehe {c.Height:0.00}.");
        }

        void PlaceAtKickoff(Car c)
        {
            c.State = CarSim.Spawn(_p, c.Team, c.Index);
            c.Player.TeleportPlayer(BodyAt(c), Quaternion.LookRotation(new Vector3(c.State.Nose.X, 0, 0)));
            Physics.SyncTransforms();         // otherwise the CharacterController jumps back to its old place
        }

        /// <summary>Called by the game while it checks whether a player may act. True = we take over the buttons.</summary>
        public bool TakeControl(CharacterBase player, bool allowed)
        {
            if (_p == null) return false;
            foreach (var c in _cars)
                if (c.Player == player) { c.CanAct = allowed; return true; }
            return false;
        }

        /// <summary>Replaces the game's movement. Returns false if the game should move this player itself.</summary>
        public bool DriveCar(CharacterMover mover, float dt)
        {
            if (_p == null) return false;
            Car c = null;
            foreach (var x in _cars) if (x.Mover == mover) { c = x; break; }
            if (c == null || !c.Mine) return false;

            var phase = CurrentPhase;
            if (phase == Phase.Waiting) { mover.Velocity = Vector3.zero; return true; }   // countdown, end of round

            if (phase == Phase.Kickoff) c.State.Vel = new Vec();
            else
            {
                var input = ReadInput(c);
                int jumpsBefore = c.State.JumpsUsed;
                CarSim.Step(_p, ref c.State, input, dt);
                if (input.JumpPressed && c.State.JumpsUsed > jumpsBefore) mover.OnJump?.Invoke();
            }
            MoveBody(c);
            if (Plugin.Diagnose && !c.Player.GamePlayer.IsAI && Time.time >= _nextDiag)
            {
                _nextDiag = Time.time + 0.1f;
                Plugin.Log.LogInfo($"DIAG t={Time.time:0.00} dt={dt:0.0000}/{Time.deltaTime:0.0000} {phase} pos={c.State.Pos.X:0.00}/{c.State.Pos.Y:0.00} vel={c.State.Vel.X:0.0}/{c.State.Vel.Y:0.0} boden={c.State.Grounded} spruenge={c.State.JumpsUsed} boost={c.State.Boost:0.0} an={c.State.Boosting}");
            }

            mover.Velocity = new Vector3(c.State.Vel.X, c.State.Vel.Y, 0);
            mover.Grounded = c.State.Grounded;
            if (Mathf.Abs(c.State.Nose.X) > 0.1f) MovementAxis(mover) = new Vector2(Mathf.Sign(c.State.Nose.X), 0);
            return true;
        }

        CarInput ReadInput(Car c)
        {
            var gp = c.Player.GamePlayer;
            if (gp.IsAI)
            {
                var ball = _host ? _match.Ball : _remote.Sim;
                return Plugin.BotsPlay && CurrentPhase == Phase.Play ? Bot.Think(_p, c.State, c.Team, ball) : new CarInput();
            }
            if (!c.CanAct || gp.RewiredPlayer == null) return new CarInput();
            var pad = gp.RewiredPlayer;
            return new CarInput
            {
                Stick = new Vec(pad.GetAxis(InputActions.Horizontal), pad.GetAxis(InputActions.Vertical)),
                JumpPressed = pad.GetButtonDown(InputActions.MinigameJump),
                Boost = pad.GetButton(InputActions.UseItemShoot)
            };
        }

        /// The game object follows the computed car. Only other cars can stop it, then the car takes over the real place.
        void MoveBody(Car c)
        {
            var agent = Agent(c.Player);
            if (agent != null && agent.enabled) agent.enabled = false;

            var body = c.Player.transform;
            Vector3 want = BodyAt(c);
            var controller = c.Player.Controller;
            if (controller == null || !controller.enabled || !controller.gameObject.activeInHierarchy) { body.position = want; return; }

            controller.Move(want - body.position);
            Vector3 got = body.position;
            float dx = got.x - want.x, dy = got.y - want.y;
            if (Mathf.Abs(dx) > 0.02f)
            {
                c.State.Pos.X = got.x;
                if (c.State.Vel.X * dx < 0) c.State.Vel.X = 0;
            }
            if (Mathf.Abs(dy) > 0.12f)
            {
                c.State.Pos.Y = Centre(c).Y;
                if (c.State.Vel.Y * dy < 0) c.State.Vel.Y = 0;
                if (dy > 0) { c.State.Grounded = true; c.State.JumpsUsed = 0; }   // standing on another car
            }
        }

        // ---------------------------------------------------------------- picture

        void LateUpdate()
        {
            UpdateHud();
            if (_p == null) return;
            PlaceCamera();

            var phase = CurrentPhase;
            Vec ball = _host ? _match.Ball.Pos : _remote.Shown;
            Vec ballVel = _host ? _match.Ball.Vel : _remote.Sim.Vel;
            _ballView.gameObject.SetActive(phase != Phase.GoalPause);
            _ballView.localPosition = new Vector3(ball.X, ball.Y, 0);
            _ballView.Rotate(0, 0, -ballVel.X / _p[P.BallRadius] * Mathf.Rad2Deg * Time.deltaTime);

            // A sudden change of speed that gravity cannot explain is a hit or a bounce.
            float jolt = (ballVel - _lastBallVel).Length;
            _lastBallVel = ballVel;
            if (phase == Phase.Play && jolt > 5f)
            {
                Sounds.Ball(Mathf.Clamp01(jolt / 30f));
                if (jolt > 16f) Burst.Spawn(_root, new Vector3(ball.X, ball.Y, -0.8f), Color.white, 8, 8f);
            }
            for (int i = 0; i < _padViews.Length; i++)
            {
                _padViews[i].gameObject.SetActive(_pads.Ready(i));
                _padViews[i].Rotate(0, 120f * Time.deltaTime, 0);
            }

            foreach (var c in _cars)
            {
                if (c.Player == null) continue;
                Vec centre = Centre(c);
                var pos = new Vector3(centre.X, centre.Y, 0);
                Vector3 target;
                bool flame;
                float flip = 0;
                if (c.Mine)
                {
                    target = new Vector3(c.State.Nose.X, c.State.Nose.Y, 0);
                    flame = c.State.Boosting && phase != Phase.Waiting && phase != Phase.Kickoff;
                    flip = c.State.FlipTime / CarSim.FlipDuration * 360f;
                }
                else
                {
                    // Direction and flame of the others are derived from their speed, that saves messages.
                    Vector3 v = c.Player.velocity.Value; v.z = 0;
                    bool air = pos.y > _p[P.CarRadius] + 0.3f;
                    target = air && v.magnitude > 3f ? v.normalized : new Vector3(c.Player.transform.forward.x < 0 ? -1 : 1, 0, 0);
                    flame = v.magnitude > _p[P.GroundSpeed] * 1.15f;
                }
                c.Nose = Vector3.RotateTowards(c.Nose, target, 14f * Time.deltaTime, 1f);
                if (c.Nose.sqrMagnitude < 0.01f) c.Nose = target;
                bool left = c.Nose.x < 0;
                float angle = Mathf.Atan2(c.Nose.y, Mathf.Abs(c.Nose.x)) * Mathf.Rad2Deg;
                c.View.gameObject.SetActive(!c.Player.IsDead);
                c.View.localPosition = pos;
                c.View.localRotation = Quaternion.Euler(0, left ? 180 : 0, 0) * Quaternion.Euler(0, 0, angle - flip);
                if (c.Flame.activeSelf != flame) c.Flame.SetActive(flame);
            }
        }

        void PlaceCamera()
        {
            var cam = Cam(_controller);
            if (cam == null) return;
            float w = _p[P.ArenaWidth] + _p[P.BallRadius] * 4 + 3, h = _p[P.ArenaHeight] + 3;
            float tan = Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2);
            float distance = Mathf.Max(h / 2 / tan, w / 2 / (tan * cam.aspect)) + 2;
            cam.transform.SetPositionAndRotation(new Vector3(0, _p[P.ArenaHeight] / 2, -distance), Quaternion.identity);
        }

        // ---------------------------------------------------------------- score, messages, boost bar

        void UpdateHud()
        {
            if (_p == null)
            {
                string why = _wrongVersion ? "Sideswipe: Der Host hat eine andere Plugin-Version."
                    : Time.time - _started > PluginWarningAfter ? "Sideswipe: Der Host hat das Plugin nicht." : "";
                var view = Cam(_controller);
                if (why == "" || view == null) return;
                if (_warning == null) _warning = new HudText(view.transform, "Hinweis", new Vector3(0, 2.5f, 10), 5);
                _warning.Set(why, Color.yellow);
                return;
            }
            if (_warning != null) { Destroy(_warning.Root); _warning = null; }

            var score = _host ? _match.Score : _remote.Score;
            _scoreText.Set($"<color=#4d8cff>{score[0]}</color> : <color=#ff9933>{score[1]}</color>", Color.white);

            float left = _messageUntil - Time.time;
            _messageText.Root.SetActive(left > 0);
            if (left > 0) _messageText.Set(_message, new Color(_messageColor.r, _messageColor.g, _messageColor.b, Mathf.Clamp01(left * 4)));

            var missing = _host && Time.time - _started > PluginWarningAfter
                ? _cars.Select(c => c.Player).Where(x => x != null && !x.IsOwner && x.GamePlayer.NetOwner != null && !_withPlugin.Contains(x.GamePlayer.NetOwner.UserID))
                    .Select(x => x.GamePlayer.Name).ToArray() : new string[0];
            _missingText.Set(missing.Length == 0 ? "" : "Ohne Sideswipe-Plugin: " + string.Join(", ", missing), Color.yellow);

            foreach (var c in _cars)
            {
                if (c.Player == null || !c.Mine || c.Player.GamePlayer.IsAI) continue;
                if (c.Bar == null) c.Bar = new BoostBar(c.BarRoot);
                c.Bar.Root.SetActive(!c.Player.IsDead);
                c.Bar.Set(new Vector3(c.State.Pos.X, c.State.Pos.Y + _p[P.CarRadius] + 0.8f, -1.5f), c.State.Boost / 100f);
            }
        }
    }
}
