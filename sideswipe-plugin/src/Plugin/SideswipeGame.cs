using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Sideswipe.Core;
using Pose = Sideswipe.Core.Pose;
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
        const float SnapshotInterval = 1f / 30f, SetupInterval = 1f, PluginWarningAfter = 6f, RemoteShotSlack = 2.5f;

        sealed class Car
        {
            public SimpleModPlayer Player;
            public CharacterMover Mover;
            public int Id, Team, Index;
            public CarState State;            // only meaningful for cars driven on this machine
            public bool CanAct;
            public CarView View;
            public BoostBar Bar;
            public readonly Keys Keys = new Keys();
            public Pose Pose;                 // of cars driven elsewhere, as last received
            public float PoseTime = -9, ShotTime = -9;
            public float RamPause;
            public float BotFrom;             // bots react a little late, otherwise both teams mirror each other at kickoff
            public float Height;              // of the player object above the floor when standing; the game uses the middle of the body
            public bool Human => Mine && (!Player.GamePlayer.IsAI || Id == DevOwn);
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
        readonly List<CarBody> _bodies = new List<CarBody>(), _before = new List<CarBody>();
        readonly HoopBot _hoopBot = new HoopBot();
        BallState _seenBall;                  // what all cars of the host see in this frame. A shot changes the ball at once: whoever came later would already react to it, and lose more often
        readonly HashSet<ushort> _withPlugin = new HashSet<ushort>();
        readonly List<Pose> _poses = new List<Pose>(), _received = new List<Pose>();
        internal static int DevOwn = -1;          // development only: show this bot like the own car
        void ShowAsOwn(int id) { DevOwn = id; foreach (var c in _cars) { c.View?.Destroy(); c.View = new CarView(_root, _p, c.Team, c.Player.GamePlayer.MOD_UIColor, c.Player.GamePlayer.Name, c.Human); } }
        int _frames; float _slowest, _framesFrom;
        Transform _root;
        IScenery _stadium;
        BallView _ballView;
        Fx _fx;
        Hud _hud;
        Follow _follow;
        Car _shown;
        Pads _pads;
        Transform[] _padViews;
        Vec _lastBallVel, _lastBall;
        float _nextDiag, _nextSnapshot, _nextSetup, _nextPose, _started, _shotShown = -9;
        ushort _seq;
        HudText _warning;

        Phase CurrentPhase => _host ? _match.Phase : _remote.Phase;

        string Title => _hoops ? "Autokorb" : "Autoball";
        bool _hoops;                          // by the name of the mod; the values of the host decide what is played

        public void Begin(SimpleModController controller, string modName, bool hoops)
        {
            _controller = controller; _hoops = hoops;
            _host = NetSystem.IsServer;
            _started = Time.time;
            NetBridge.EnsureRegistered();
            Current = this;
            Plugin.Log.LogInfo($"{Title} laeuft in \"{modName}\" als {(_host ? "Host" : "Mitspieler")}.");
            if (_host) Activate(Plugin.ReadParams(hoops));
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            Clear();
        }

        void Clear()
        {
            _cars.Clear();                        // their pictures are below _root
            _hud?.Destroy(); _hud = null;
            if (_root != null) Destroy(_root.gameObject);
            Art.Release();
        }

        void Activate(Params p)
        {
            Clear();
            _p = p;
            _root = new GameObject("Sideswipe").transform;
            float t = Time.realtimeSinceStartup;
            _stadium = p.Hoops ? new Court(_root, p) : (IScenery)new Stadium(_root, p);
            _ballView = new BallView(_root, p);
            _fx = Fx.Create(_root);
            _follow = new Follow();
            _pads = new Pads(p);
            _padViews = _pads.Pos.Select(x => BuildPad(new Vector3(x.X, x.Y, 0))).ToArray();
            _lastBall = BallSim.Spawn(p);
            Plugin.Log.LogInfo($"Arena aufgebaut in {(Time.realtimeSinceStartup - t) * 1000:0} ms.");
            if (_host) _match = new Match(p);
            else _remote = new RemoteBall();
        }

        Transform BuildPad(Vector3 at)
        {
            var m = new Model(); m.Sphere(Art.Flat(new Color(1f, 0.75f, 0.12f)), 0.3f, 16, 10); m.Front(Art.Add(Art.Atlas), -0.9f, -0.9f, 0.9f, 0.9f, 0.1f, 0.004f, 0.008f, 0.246f, 0.49f, new Color(1f, 0.7f, 0.1f, 0.6f));
            return m.Build(_root, "Boost-Kugel", at);
        }

        // ---------------------------------------------------------------- messages

        public void OnMessage(NetPlayer sender, byte[] data)
        {
            if (!Wire.ReadHeader(data, out var type, out byte version)) return;
            if (_host)
            {
                if (version != Wire.Version || sender == null || _p == null) return;
                if (type == Msg.Hello) _withPlugin.Add(sender.UserID);
                // Everyone may only speak for their own cars.
                if (type == Msg.Pose && Wire.TryPoses(data, _received, out _))
                    foreach (var q in _received) { var c = _cars.FirstOrDefault(x => x.Id == q.Id); if (c != null && !c.Mine && c.Player.GamePlayer.NetOwner == sender) TakePose(c, q); }
                if (type == Msg.Shot && Wire.TryShot(data, out _, out int car, out var shot, out var dir, out _))
                {
                    var c = _cars.FirstOrDefault(x => x.Id == car);
                    if (c != null && !c.Mine && c.Player.GamePlayer.NetOwner == sender) HostShot(c, shot, dir, RemoteShotSlack);
                }
                return;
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
            if (type == Msg.Pose && Wire.TryPoses(data, _received, out bool fromHost) && fromHost)
                foreach (var q in _received) { var c = _cars.FirstOrDefault(x => x.Id == q.Id); if (c != null && !c.Mine) TakePose(c, q); }
            if (type == Msg.Shot && Wire.TryShot(data, out fromHost, out int who, out var kind, out _, out var at) && fromHost)
            {
                var c = _cars.FirstOrDefault(x => x.Id == who);
                if (c == null || !c.Mine) ShowShot(kind, at);      // the own shot was shown at once
            }
        }

        void TakePose(Car c, Pose q)
        {
            if (q.HasFlip && !c.Pose.HasFlip && !q.Grounded && c.PoseTime > 0) ShowReset(c);
            c.Pose = q; c.PoseTime = Time.time;
        }

        void HostShot(Car c, Shot shot, Vec dir, float slack)
        {
            Vec at = _match.Ball.Pos;
            if (!_match.Shoot(Body(c), shot, dir, slack)) return;
            NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Wire.ShotFired(true, c.Id, shot, dir, at));
            ShowShot(shot, at);
        }

        void ShowShot(Shot shot, Vec at)
        {
            Color c = Visuals.ShotColor(shot); var pos = Visuals.V(at, -0.4f); float r = _p[P.BallRadius];
            _shotShown = Time.time;
            _ballView.Shine(shot); Sounds.Shot(shot); TouchedAt(at);
            _fx.Glow(pos, c, r * 7, 0.22f); _fx.Ring(pos, c, r * 1.5f, r * 9, 0.4f); _fx.Flare(pos, Visuals.A(Color.white, 0.6f), r * 5, 0.18f);
            _fx.Sparks(pos, c, 26, 13, 0.22f);
            if (shot == Shot.Red) _fx.Sparks(pos, new Color(0.2f, 0.6f, 1f), 18, 11, 0.22f);
            _hud?.Pop(Visuals.ShotName(shot), Color.Lerp(c, Color.white, 0.15f), pos);
            _follow.Shake(shot == Shot.Purple ? 0.3f : 0.45f);
        }

        /// Colours the ball after the team that has just touched it. Every machine sees for itself which car is there.
        void TouchedAt(Vec ball)
        {
            if (!_p.Hoops) return;
            float least = 0.6f; int team = -1;
            foreach (var c in _cars)
            {
                if (c.Player == null || c.Player.IsDead) continue;
                var b = Body(c); float gap = CarShape.Gap(_p, b.Pos, b.Angle, ball, out _, out _);
                if (gap < least) { least = gap; team = c.Team; }
            }
            if (team >= 0) _ballView.Touched(team);
        }

        /// Ring and backboard have their own sounds.
        void HitSound(Vec ball, Vec away, float force)
        {
            if (_p.Hoops && ball.Y > _p[P.RimHeight] - _p[P.BallRadius])
            {
                float side = ball.X < 0 ? -1 : 1, r = _p[P.BallRadius];
                if ((ball - new Vec(side * Hoop.Tip(_p), _p[P.RimHeight])).Length < r + _p[P.RimRadius] + 0.3f) { Sounds.Rim(force); return; }
                if (_p[P.ArenaWidth] / 2 - side * ball.X < r + 0.35f && away.X * side < -0.7f) { Sounds.Backboard(force); return; }
            }
            Sounds.Ball(force);
        }

        void ShowReset(Car c)
        {
            var pos = Visuals.V(c.Mine ? c.State.Pos : Centre(c), -0.4f);
            c.View?.Flash(); Sounds.Reset();
            _fx.Ring(pos, Color.white, 0.4f, 2.6f, 0.3f); _fx.Flare(pos, Color.white, 2f, 0.2f); _fx.Sparks(pos, Color.white, 10, 6, 0.15f);
        }

        void OnEvent(MatchEvent e, int team, int scorer)
        {
            if (e == MatchEvent.Kickoff)
            {
                foreach (var c in _cars) if (c.Mine) PlaceAtKickoff(c);
                _pads.Reset(); _ballView.Clear();
                _kickoffAt = Time.time + (_afterGoal ? _p[P.KickoffDelay] : 0); _counted = int.MaxValue; _afterGoal = false;
                foreach (var c in _cars) c.BotFrom = _kickoffAt + UnityEngine.Random.Range(0.05f, 0.4f);
            }
            else if (e == MatchEvent.Goal)
            {
                _afterGoal = true;
                if (_p[P.SinkTime] > 0) { _ballView.Shine(Shot.White); _stadium.Goal(1 - team); Sounds.Swish(); }      // the ball sinks through the net first
                else GoalExplosion(team);
                if (_p.Hoops) { Vec ring = Hoop.Middle(_p, team == 0 ? 1 : -1); _follow.LookAt(new Vector2(ring.X, ring.Y), _p[P.SinkTime] + 0.5f); }
                var by = _cars.FirstOrDefault(c => c.Id == scorer);
                string name = by == null ? "" : by.Team == team ? "\n<size=60%><noparse>" + by.Player.GamePlayer.Name + "</noparse></size>" : "\n<size=60%>" + (_p.Hoops ? "Eigenkorb" : "Eigentor") + ": <noparse>" + by.Player.GamePlayer.Name + "</noparse></size>";
                _hud?.Show((_p.Hoops ? "KORB" : "TOR") + $" FÜR {Visuals.TeamName[team]}!" + name, Visuals.TeamColor[team], _p[P.SinkTime] + _p[P.GoalPause]);
            }
            else if (e == MatchEvent.Save)
            {
                var by = _cars.FirstOrDefault(c => c.Id == scorer);
                _hud?.Show("GEHALTEN!" + (by == null ? "" : "\n<size=60%><noparse>" + by.Player.GamePlayer.Name + "</noparse></size>"), Visuals.TeamColor[team], 1f);
                Sounds.Save();
            }
            else if (e == MatchEvent.Burst) GoalExplosion(team);
        }

        // ---------------------------------------------------------------- frame

        void Update()
        {
            if (_p == null) return;
            FindCars();
            ShareBoost();
            _bodies.Clear();
            foreach (var c in _cars)
                if ((_host || c.Mine) && !c.Player.IsDead) _bodies.Add(Body(c));

            Countdown();
            UpdatePads();
            UpdateRams();
            if (_host) { UpdateHost(); _seenBall = _match.Ball; }
            else _remote.Update(_p, _bodies, Time.deltaTime);
        }

        /// With an odd number of players the smaller team fills up its boost faster.
        void ShareBoost()
        {
            int blue = 0; foreach (var c in _cars) if (c.Team == 0) blue++;
            int orange = _cars.Count - blue;
            foreach (var c in _cars) c.State.Refill = (c.Team == 0 ? blue < orange : orange < blue) ? _p[P.ShortTeamBoost] : 1;
        }

        float _kickoffAt; bool _afterGoal; int _counted;           // shown last, 0 = the ball is free

        /// 3, 2, 1, go: as in the original before every kickoff. Before the first one the game counts down itself.
        void Countdown()
        {
            if (_counted <= 0) return;
            float left = _kickoffAt - Time.time; int n = Mathf.Max(0, Mathf.CeilToInt(left));
            if (n >= _counted) return;
            _counted = n;
            if (_p.Hoops) Sounds.Tick(n == 0);
            if (n > 0) { _hud?.Show(n.ToString(), Color.white, left - (n - 1), -0.03f); return; }
            if (!_p.Hoops) Sounds.Kickoff();
            _hud?.Show("LOS!", new Color(1f, 0.85f, 0.2f), 0.6f, -0.03f);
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
                _fx.Sparks(_padViews[pad].localPosition, new Color(1f, 0.8f, 0.2f), 14, 7, 0.2f);
                Sounds.Pad();
            }
        }

        /// Cars push and ram each other. Every machine moves only its own.
        void UpdateRams()
        {
            var phase = CurrentPhase;
            if (phase == Phase.Waiting || phase == Phase.Kickoff) return;
            // All cars as they are now. Otherwise the first one in the list would already have moved when the second one is computed, and win more often.
            _before.Clear(); foreach (var c in _cars) _before.Add(Body(c));
            foreach (var c in _cars)
            {
                c.RamPause -= Time.deltaTime;
                if (!c.Mine || c.Player.IsDead) continue;
                for (int i = 0; i < _cars.Count; i++)
                {
                    var o = _cars[i];
                    if (o == c || o.Player.IsDead) continue;
                    if (!Bump.Solve(_p, ref c.State, c.Id, _before[i], c.RamPause <= 0 && phase == Phase.Play, out _)) continue;
                    c.RamPause = Bump.RamPause;
                    var at = Visuals.V((c.State.Pos + Centre(o)) * 0.5f, -0.5f);
                    _fx.Sparks(at, new Color(1f, 0.8f, 0.4f), 22, 10, 0.18f); _fx.Ring(at, new Color(1f, 0.85f, 0.6f), 0.3f, 2.4f, 0.25f); _fx.Smoke(at, new Color(0.8f, 0.8f, 0.85f, 0.35f), 5, 2, 0.6f);
                    Sounds.Ram();
                    if (c.Human) _follow.Shake(0.5f);
                    break;
                }
            }
        }

        /// The whole ball side blows up: shards in team colour, and every car near the goal is thrown back.
        void GoalExplosion(int team)
        {
            float side = team == 0 ? 1f : -1f;           // team 0 scores in the right goal
            var at = _p.Hoops ? Hoop.Middle(_p, side) - new Vec(0, _p[P.RimHeight] / 2) : new Vec(side * _p[P.ArenaWidth] / 2, _p[P.GoalBottom] + _p[P.GoalHeight] / 2);
            var pos = Visuals.V(at, -0.3f); Color c1 = Visuals.TeamColor[team];
            _fx.Glow(pos, Visuals.A(Color.white, 0.55f), 7, 0.2f); _fx.Glow(pos, Visuals.A(c1, 0.6f), 17, 0.7f); _fx.Flare(pos, Visuals.A(Color.Lerp(c1, Color.white, 0.4f), 0.5f), 10, 0.35f);
            _fx.Ring(pos, c1, 1, 20, 0.7f); _fx.Ring(pos, Visuals.A(Color.white, 0.6f), 0.5f, 12, 0.45f);
            _fx.Sparks(pos, c1, 110, 24, 0.38f, default, 0.8f); _fx.Smoke(pos, Visuals.A(Color.Lerp(c1, Color.white, 0.5f), 0.45f), 26, 7, 2.2f);
            _fx.Confetti(pos, c1, 90); _fx.Confetti(new Vector3(0, _p[P.ArenaHeight] - 1, -0.5f), c1, 60);
            _stadium.Goal(1 - team); _follow.Shake(1f);
            if (_p.Hoops) { _fx.Fire(pos, 6); Sounds.Basket(); } else Sounds.Goal();
            float reach = _p[P.ArenaWidth] * 0.3f;
            foreach (var c in _cars)
            {
                if (!c.Mine) continue;
                Vec d = c.State.Pos - at;
                if (d.Length > reach) continue;
                c.State.Vel = d.NormalizedOr(new Vec(-side, 0)) * (_p[P.CarMaxSpeed] * (1 - 0.6f * d.Length / reach)) + new Vec(0, 3f);
                c.State.Grounded = false; c.State.LoosePause = 0.2f;
            }
        }

        void UpdateHost()
        {
            var e = _match.Update(_bodies, Time.deltaTime, _controller.State == MinigameControllerState.Playing);
            if (e != MatchEvent.None)
            {
                bool save = e == MatchEvent.Save; int scorer = save ? _match.Saver : _match.LastTouch, team = save ? _match.SavingTeam : _match.ScoringTeam;
                if (e == MatchEvent.Goal)
                    foreach (var c in _cars) if (c.Team == _match.ScoringTeam) c.Player.Score++;
                NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Wire.Event(e, team, scorer));
                OnEvent(e, team, scorer);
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

        /// The host passes on all cars, everyone else only sends their own to the host.
        void SendPoses()
        {
            if (Time.time < _nextPose) return;
            _nextPose = Time.time + SnapshotInterval;
            _poses.Clear();
            foreach (var c in _cars) if (c.Mine || (_host && Fresh(c))) _poses.Add(c.Mine ? PoseOf(c) : c.Pose);
            if (_poses.Count > 0) NetBridge.Send(_controller, NetRPCDelivery.UNRELIABLE_SEQUENCED, Wire.Poses(_host, _poses));
        }

        Pose PoseOf(Car c) => new Pose
        {
            Id = c.Id, Angle = c.State.Angle, Roll = c.State.Roll, Flip = c.State.FlipTime / _p[P.FlipDuration], FlipSpin = c.State.FlipSpin,
            Boosting = c.State.Boosting, Grounded = c.State.Grounded, HasFlip = c.State.HasFlip
        };

        static bool Fresh(Car c) => Time.time - c.PoseTime < 0.6f;

        CarBody Body(Car c)
        {
            if (c.Mine) return new CarBody { Id = c.Id, Team = c.Team, Pos = c.State.Pos, Vel = c.State.Vel, Angle = c.State.Angle, Roll = c.State.Roll };
            Vector3 v = c.Player.velocity.Value; var lie = Lie(c, v);
            return new CarBody { Id = c.Id, Team = c.Team, Pos = Centre(c), Vel = new Vec(v.x, v.y), Angle = lie.Angle, Roll = lie.Roll };
        }

        /// How a car driven elsewhere lies in the air. Without messages (no plugin) it is guessed from its speed.
        Pose Lie(Car c, Vector3 v)
        {
            if (Fresh(c)) return c.Pose;
            bool left = Mathf.Abs(v.x) > 0.5f ? v.x < 0 : c.Player.transform.forward.x < 0;
            return new Pose { Id = c.Id, Angle = left ? M.Pi : 0, Roll = left ? M.Pi : 0, Grounded = Centre(c).Y < _p[P.CarHeight], HasFlip = true };
        }

        /// Where the car is, and where the player object has to be for that.
        Vec Centre(Car c) { var at = c.Player.transform.position; return new Vec(at.x, at.y - c.Height + CarShape.Radius(_p)); }
        Vector3 BodyAt(Car c) => new Vector3(c.State.Pos.X, c.State.Pos.Y - CarShape.Radius(_p) + c.Height, 0);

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
                c.View?.Destroy();
                if (c.Bar != null) Destroy(c.Bar.Root);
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
            c.View = new CarView(_root, _p, team, player.GamePlayer.MOD_UIColor, player.GamePlayer.Name, c.Human);
            foreach (var r in player.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            // The cars are much smaller than the players, whose bodies would keep them apart. The core lets cars collide itself.
            if (player.Controller != null) player.Controller.detectCollisions = false;
            _cars.Add(c);
            if (c.Mine && CurrentPhase != Phase.Waiting) PlaceAtKickoff(c);   // joined after the kickoff message
            Plugin.Log.LogInfo($"Auto fuer Spieler {c.Id}, Team {Visuals.TeamName[team]}, Standhoehe {c.Height:0.00}.");
        }

        void PlaceAtKickoff(Car c)
        {
            c.State = CarSim.Spawn(_p, c.Team, c.Index);
            c.View?.ClearTrail();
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
                var e = CarSim.Step(_p, ref c.State, input, dt, phase == Phase.Play ? (_host ? _seenBall : _remote.Sim) : (BallState?)null);
                ShowCar(c, e, input);
                if (e.Jumped) mover.OnJump?.Invoke();
                if (e.Shot != Shot.None) Shoot(c, e.Shot, e.ShotDir);
            }
            MoveBody(c);
            if (Plugin.Diagnose && !c.Player.GamePlayer.IsAI && Time.time >= _nextDiag)
            {
                _nextDiag = Time.time + 0.1f;
                Plugin.Log.LogInfo($"DIAG t={Time.time:0.00} dt={dt:0.0000}/{Time.deltaTime:0.0000} {phase} pos={c.State.Pos.X:0.00}/{c.State.Pos.Y:0.00} vel={c.State.Vel.X:0.0}/{c.State.Vel.Y:0.0} boden={c.State.Grounded} flip={c.State.HasFlip} winkel={c.State.Angle / M.Deg:0} rolle={c.State.Roll / M.Deg:0} flaeche={c.State.Normal} boost={c.State.Boost:0.0} an={c.State.Boosting}");
            }

            mover.Velocity = new Vector3(c.State.Vel.X, c.State.Vel.Y, 0);
            mover.Grounded = c.State.Grounded;
            Vec nose = c.State.Nose;
            if (Mathf.Abs(nose.X) > 0.1f) MovementAxis(mover) = new Vector2(Mathf.Sign(nose.X), 0);
            return true;
        }

        void ShowCar(Car c, CarEvents e, CarInput input)
        {
            var at = Visuals.V(c.State.Pos, -0.3f);
            if (e.Landed && e.LandSpeed > 2f)
            {
                c.View.Land(e.LandSpeed); if (c.Human) Sounds.Land(Mathf.Clamp01(e.LandSpeed / 12));
                Vec n = c.State.Normal; _fx.Smoke(at - Visuals.V(n) * 0.2f, new Color(0.85f, 0.88f, 0.85f, 0.35f), 4, 1.6f, 0.4f, new Vector2(n.X, n.Y) * 0.6f);
            }
            if (e.Jumped) { c.View.Jumped(); _fx.Ring(at, new Color(0.8f, 0.9f, 1f, 0.5f), 0.2f, 1.3f, 0.2f); }
            if (e.Flipped) { _fx.Ring(at, new Color(0.7f, 0.85f, 1f, 0.7f), 0.3f, 1.9f, 0.25f); if (c.Human) Sounds.Flip(); }
            if (e.Reset) ShowReset(c);
            if (c.Human && input.SnapPressed && !c.State.Grounded) Sounds.Roll();
            if (c.Human && c.State.Boosting) Sounds.Boost();
        }

        /// The machine that drives the car recognises the shot. Everyone else hears of it through the host.
        void Shoot(Car c, Shot shot, Vec dir)
        {
            if (_host) { HostShot(c, shot, dir, 0.3f); return; }
            ShowShot(shot, _remote.Sim.Pos);
            _remote.Shoot(_p, c.Id, shot, dir);
            NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Wire.ShotFired(false, c.Id, shot, dir, _remote.Sim.Pos));
        }

        CarInput ReadInput(Car c)
        {
            var gp = c.Player.GamePlayer;
            if (gp.IsAI)
            {
                var ball = _host ? _seenBall : _remote.Sim;
                return Plugin.BotsPlay && CurrentPhase == Phase.Play && Time.time >= c.BotFrom ? _p.Hoops ? _hoopBot.Think(_p, c.State, c.Id, c.Team, ball, _bodies) : Bot.Think(_p, c.State, c.Team, ball) : new CarInput();
            }
            if (!c.CanAct || gp.RewiredPlayer == null) return new CarInput();
            var pad = gp.RewiredPlayer;
            c.Keys.Read(pad, out bool roll, out bool snap);
            return new CarInput
            {
                Stick = new Vec(pad.GetAxis(InputActions.Horizontal), pad.GetAxis(InputActions.Vertical)),
                JumpPressed = pad.GetButtonDown(InputActions.MinigameJump), JumpHeld = pad.GetButton(InputActions.MinigameJump),
                Boost = pad.GetButton(InputActions.UseItemShoot), RollHeld = roll, SnapPressed = snap
            };
        }

        /// The game object follows the computed car, so that the game transfers its place to the others.
        void MoveBody(Car c)
        {
            var agent = Agent(c.Player);
            if (agent != null && agent.enabled) agent.enabled = false;

            var body = c.Player.transform;
            Vector3 want = BodyAt(c);
            var controller = c.Player.Controller;
            if (controller != null && controller.enabled && controller.gameObject.activeInHierarchy) controller.Move(want - body.position);
            if ((body.position - want).sqrMagnitude < 0.0004f) return;
            body.position = want;                 // the core alone decides where the car is
            Physics.SyncTransforms();
        }

        // ---------------------------------------------------------------- picture

        readonly List<Vector2> _watched = new List<Vector2>();

        void LateUpdate()
        {
            if (_p == null) { WarnWithoutHost(); return; }
            if (_warning != null) { Destroy(_warning.Root); _warning = null; }
            float dt = Time.deltaTime;
            if (Plugin.Diagnose)
            {
                _frames++; _slowest = Mathf.Max(_slowest, Time.unscaledDeltaTime);
                if (_frames == 300) { Plugin.Log.LogInfo($"300 Bilder in {Time.unscaledTime - _framesFrom:0.0} s, langsamstes {_slowest * 1000:0} ms"); _frames = 0; _slowest = 0; }
                if (_frames <= 1) _framesFrom = Time.unscaledTime;
            }
            var phase = CurrentPhase;
            Vec ball = _host ? _match.Ball.Pos : _remote.Shown, ballVel = _host ? _match.Ball.Vel : _remote.Sim.Vel;
            bool visible = phase != Phase.GoalPause;
            if (visible) _lastBall = ball;
            _ballView.Update(visible, phase == Phase.Sink, ball, phase == Phase.Play || phase == Phase.Sink ? ballVel : new Vec(), dt);

            // A sudden change of speed that gravity cannot explain is a hit or a bounce.
            Vec change = ballVel - _lastBallVel; float jolt = change.Length;
            _lastBallVel = ballVel;
            if (phase == Phase.Play && jolt > 2.5f && Time.time - _shotShown > 0.12f)
            {
                float force = Mathf.Clamp01(jolt / 20f); Vec from = change.NormalizedOr(new Vec(0, 1)); var at = Visuals.V(ball - from * _p[P.BallRadius], -0.4f);
                HitSound(ball, from, force); TouchedAt(ball);
                if (jolt > 5f) { _fx.Ring(at, new Color(0.75f, 0.9f, 1f, 0.8f), 0.3f, 1 + 3 * force, 0.25f); _fx.Sparks(at, new Color(0.7f, 0.9f, 1f), 4 + (int)(14 * force), 4 + 8 * force, 0.16f, new Vector2(from.X, from.Y)); }
                if (jolt > 12f) _follow.Shake(0.35f * force);
            }
            float goal = _p.Hoops ? Hoop.Tip(_p) : _p[P.ArenaWidth] / 2;
            _stadium.Update(dt, visible ? Mathf.InverseLerp(9, 2, ball.X + goal) : 0, visible ? Mathf.InverseLerp(9, 2, goal - ball.X) : 0);
            for (int i = 0; i < _padViews.Length; i++) { _padViews[i].gameObject.SetActive(_pads.Ready(i)); _padViews[i].localScale = Vector3.one * (1 + 0.08f * Mathf.Sin(Time.time * 4 + i)); }

            bool still = phase == Phase.Waiting || phase == Phase.Kickoff;
            foreach (var c in _cars)
            {
                if (c.Player == null) continue;
                if (c.Mine)
                {
                    var q = PoseOf(c);
                    c.View.Update(new CarView.Look { Pos = c.State.Pos, Vel = still ? new Vec() : c.State.Vel, Angle = q.Angle, Roll = q.Roll, Flip = q.Flip, FlipSpin = q.FlipSpin, Grounded = q.Grounded, Boosting = q.Boosting && !still, Visible = !c.Player.IsDead }, _fx, _p[P.CarMaxSpeed], dt);
                    if (!c.Human) continue;
                    if (c.Bar == null) c.Bar = new BoostBar(_root);
                    c.Bar.Root.SetActive(!c.Player.IsDead);
                    c.Bar.Set(new Vector3(c.State.Pos.X, c.State.Pos.Y + _p[P.CarLength] * 0.72f, -1f), c.State.Boost / 100f, c.State.Boosting);
                }
                else
                {
                    Vector3 v = c.Player.velocity.Value; var q = Lie(c, v);
                    float flip = Mathf.Max(0, q.Flip - (Time.time - c.PoseTime) / _p[P.FlipDuration]);      // goes on between two messages
                    c.View.Update(new CarView.Look { Pos = Centre(c), Vel = still ? new Vec() : new Vec(v.x, v.y), Angle = q.Angle, Roll = q.Roll, Flip = flip, FlipSpin = q.FlipSpin, Grounded = q.Grounded, Boosting = q.Boosting && !still, Visible = !c.Player.IsDead }, _fx, _p[P.CarMaxSpeed], dt);
                }
            }
            if (!still) SendPoses();

            var cam = Cam(_controller);
            if (cam == null) return;
            _watched.Clear();
            foreach (var c in _cars) if (c.Player != null && c.Human && !c.Player.IsDead) _watched.Add(new Vector2(c.State.Pos.X, c.State.Pos.Y));
            if (_watched.Count == 0)                    // nobody plays on this machine: show the car next to the ball
            {
                var near = _cars.Where(c => c.Player != null).OrderBy(c => (Centre(c) - _lastBall).Length).FirstOrDefault();
                if (_shown != null && _shown.Player != null && _cars.Contains(_shown) && near != null && (Centre(_shown) - _lastBall).Length < (Centre(near) - _lastBall).Length + 4) near = _shown;
                _shown = near;                          // stays with one car instead of jumping to and fro
                if (near != null) { Vec at = Centre(near); _watched.Add(new Vector2(at.X, at.Y)); }
            }
            _follow.Update(cam, _p, _watched, new Vector2(_lastBall.X, _lastBall.Y), dt);

            if (_hud == null || !_hud.Alive) { _hud?.Destroy(); _hud = new Hud(cam, _root, _p.Hoops); }
            var missing = _host && Time.time - _started > PluginWarningAfter
                ? _cars.Select(c => c.Player).Where(x => x != null && !x.IsOwner && x.GamePlayer.NetOwner != null && !_withPlugin.Contains(x.GamePlayer.NetOwner.UserID))
                    .Select(x => x.GamePlayer.Name).ToArray() : new string[0];
            _hud.Update(cam, _host ? _match.Score : _remote.Score, _controller.TimeRemaining, missing.Length == 0 ? "" : "Ohne passendes Autoball-Plugin: " + string.Join(", ", missing),
                visible ? Visuals.V(ball) : (Vector3?)null, _follow.Width);
        }

        void WarnWithoutHost()
        {
            string why = _wrongVersion ? Title + ": Der Host hat eine andere Plugin-Version."
                : Time.time - _started > PluginWarningAfter ? Title + ": Der Host hat das Plugin nicht." : "";
            var view = Cam(_controller);
            if (why == "" || view == null) return;
            if (_warning == null) _warning = new HudText(view.transform, "Hinweis", new Vector3(0, 2.5f, 10), 5);
            _warning.Set(why, Color.yellow);
        }
    }
}
