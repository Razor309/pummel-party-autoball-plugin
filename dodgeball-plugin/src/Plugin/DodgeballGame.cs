using System.Collections.Generic;
using System.Linq;
using Dodgeball.Core;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;
using ZP.Net;

namespace Dodgeball
{
    /// <summary>Lives on the minigame controller while a Dodgeball mod runs. Connects the computed game (World) with the real one: positions and
    /// buttons in, rockets, camera and eliminations out. Running, jumping, rounds, points and watching the others stay with the game.</summary>
    sealed class DodgeballGame : MonoBehaviour
    {
        const float SetupInterval = 1f, PluginWarningAfter = 6f, WatchAfter = 1.5f;
        const float BeepEvery = 0.5f;
        const float AboveHead = 0.35f;                              // the figures wear hats
        const float Kmh = 3.6f * 0.01905f / Tuning.HU;             // the original shows its speed with 1 HU = 1.905 cm

        sealed class Man
        {
            public SimpleModPlayer Player;
            public CharacterMover Mover;
            public ThirdPersonCamera Camera;
            public View View;
            public Slot Slot;
            public Controls Controls = new Controls();
            public Bot Bot;
            public BotInput Will;             // what the bot wants to do now
            public Vector3 BotLook;
            public Color Color;
            public float Height;              // of the player object above the feet; the game uses the middle of the body
            public float DeadSince = -1;      // dead in the game, but not by a rocket
            public float DiedAt = -1;
            public Vector3 Throw;             // speed of the body once the game has made one
            public readonly Shake Shake = new Shake();
            public readonly Edge Edge = new Edge();
            public Vector3 Shaken;            // angles of the picture now
            public Man Watch;                 // whom the camera of an eliminated bot shows
            public bool IsBot => Player.GamePlayer.IsAI;
            public Vector3 Feet => Player.transform.position - Vector3.up * Height;
        }

        static readonly AccessTools.FieldRef<CharacterBase, NavMeshAgent> Agent = AccessTools.FieldRefAccess<CharacterBase, NavMeshAgent>("agent");
        static readonly AccessTools.FieldRef<Movement, ThirdPersonCamera> Cam = AccessTools.FieldRefAccess<Movement, ThirdPersonCamera>("m_thirdPersonCam");
        static readonly AccessTools.FieldRef<ThirdPersonCamera, float> LowestAngle = AccessTools.FieldRefAccess<ThirdPersonCamera, float>("m_zRotationMin");
        static readonly AccessTools.FieldRef<ThirdPersonCamera, float> HighestAngle = AccessTools.FieldRefAccess<ThirdPersonCamera, float>("m_zRotationMax");
        static readonly AccessTools.FieldRef<MinigameController, int> RoundNumber = AccessTools.FieldRefAccess<MinigameController, int>("round");
        static readonly AccessTools.FieldRef<MinigameController, int> Rounds = AccessTools.FieldRefAccess<MinigameController, int>("rounds");
        static readonly AccessTools.FieldRef<SimpleModPlayer, bool> Spectating = AccessTools.FieldRefAccess<SimpleModPlayer, bool>("m_spectating");
        static readonly AccessTools.FieldRef<SimpleModPlayer, GameObject> Killer = AccessTools.FieldRefAccess<SimpleModPlayer, GameObject>("m_killingObject");

        public static DodgeballGame Current { get; private set; }

        readonly Arena _arena = new Arena();
        readonly List<Man> _men = new List<Man>();
        readonly HashSet<ushort> _withPlugin = new HashSet<ushort>();
        readonly RocketLook[] _rockets = new RocketLook[World.MaxBalls];
        readonly float[] _nextBeep = new float[World.MaxBalls];
        readonly News _news = new News();
        readonly Vector3[] _drawnAt = new Vector3[World.MaxBalls];
        SimpleModController _controller;
        Paint _paint;
        Effects _effects;
        Sounds _sounds;
        Tuning _tuning;
        World _world;
        Round _round;
        Transform _root;
        bool _host, _wrongVersion, _hostHasPlugin, _wasPlaying;
        int _roundNumber = -1;
        float _time, _nextSetup, _started, _nextDiag;

        public void Begin(SimpleModController controller, string modName)
        {
            _controller = controller;
            _host = NetSystem.IsServer;
            _started = Time.time;
            _tuning = _host ? Plugin.ReadValues() : new Tuning();
            NetBridge.EnsureRegistered();
            _root = new GameObject("Dodgeball").transform;
            _paint = new Paint();
            for (int i = 0; i < _rockets.Length; i++) _rockets[i] = new RocketLook(_root, _paint);
            _effects = new Effects(_root, _paint);
            _sounds = new Sounds(() => _men.Where(m => m.Camera != null && !m.IsBot && m.Camera.TargetCamera != null).Select(m => m.Camera.TargetCamera.transform));
            Current = this;
            Plugin.Log.LogInfo($"Dodgeball laeuft in \"{modName}\" als {(_host ? "Host" : "Mitspieler")}.");
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            foreach (var m in _men) m.View?.Destroy();
            if (_root != null) Destroy(_root.gameObject);
            _paint?.Destroy();
        }

        // ---------------------------------------------------------------- messages

        public void OnMessage(NetPlayer sender, byte[] data)
        {
            if (Setup.IsHello(data)) { if (_host && Setup.SameVersion(data) && sender != null) _withPlugin.Add(sender.UserID); return; }
            if (Setup.IsSetup(data))
            {
                if (_host) return;
                _hostHasPlugin = true;
                _wrongVersion = !Setup.TryRead(data, _tuning);              // the running world uses the same object
                if (!_wrongVersion) NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Setup.Hello());
                return;
            }
            _world?.Receive(data, slot => sender != null && _men.Any(m => m.Slot == slot && Owner(m) == sender.UserID));
        }

        static ushort? Owner(Man m) => m.Player == null ? null : m.Player.GamePlayer.NetOwner?.UserID;

        // ---------------------------------------------------------------- frame

        /// After the game has moved everybody and turned the cameras.
        void LateUpdate()
        {
            if (_controller == null) return;
            FindMen();
            if (_host && Time.time >= _nextSetup) { _nextSetup = Time.time + SetupInterval; NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Setup.Write(_tuning)); }
            if (_world == null || RoundNumber(_controller) != _roundNumber && RoundNumber(_controller) < Rounds(_controller)) NewWorld();     // it counts once more after the last round

            bool playing = _controller.State == MinigameControllerState.Playing;
            if (_wasPlaying && !playing) _world.Stop();                     // the game has ended the round, the rockets go too
            _wasPlaying = playing;

            foreach (var m in _men) ReadPlayer(m);
            _time = playing ? Mathf.Min(_time + Time.deltaTime, 0.1f) : 0;  // after a hang the rocket does not race to catch up
            while (_time >= Tuning.Tick) { _time -= Tuning.Tick; _round?.Step(); _world.Step(Press); }
            while (_world.Events.Count > 0) OnEvent(_world.Events.Dequeue());
            if (playing) Eliminate();
            if (playing && _round != null && _round.Over && _world.Slots.Count(s => s.Alive) > 1) _controller.TimeRemaining = 0;    // RoundEnd was set shorter than the clock of the game

            foreach (var m in _men) { ThrowBody(m); m.Shaken = ToUnity(m.Shake.Step(Time.deltaTime)); }
            foreach (var m in _men) { WatchOthers(m, playing); if (m.Camera != null) PlaceCamera(m.Camera); }
            Draw();
            if (Plugin.Diagnose) Diagnose();
        }

        /// The game counts the rounds the same way on every machine. Messages of the round before no longer count then.
        void NewWorld()
        {
            _roundNumber = RoundNumber(_controller);
            _world = new World(_host, (byte)_roundNumber, _tuning, _arena, System.Environment.TickCount);
            _world.Send = (data, reliable) => NetBridge.Send(_controller, reliable ? NetRPCDelivery.RELIABLE_ORDERED : NetRPCDelivery.UNRELIABLE_SEQUENCED, data);
            _round = _host ? new Round(_world) : null;
            foreach (var m in _men) Enter(m);
            CleanHall();
            _effects.Clear();
            foreach (var r in _rockets) r.Clear();
            Plugin.Log.LogInfo($"Runde {_roundNumber + 1} mit {_men.Count} Spielern.");
        }

        /// Every round starts in a clean hall, like in the original. The game leaves up to eight bodies and all the blood.
        static void CleanHall()
        {
            PlayerRagdoll.DespawnAll();
            foreach (var spot in FindObjectsOfType<LlockhamIndustries.Decals.ProjectionRenderer>()) if (spot.PoolItem != null) spot.Destroy();      // printed while playing, not part of the map
        }

        void Enter(Man m)
        {
            m.Slot = _world.Add(m.Player.GamePlayer.GlobalID, m.Player.IsOwner, ToCore(m.Feet));
            m.Slot.Aim = ToCore(m.Player.transform.forward);
            m.DeadSince = -1; m.Throw = Vector3.zero; m.Will = new BotInput { Aim = m.Slot.Aim };
            m.Bot = m.IsBot && m.Slot.Mine ? new Bot(Plugin.BotSkill(m.Player.GamePlayer.Difficulty), System.Environment.TickCount * 31 + m.Slot.Id) : null;
        }

        void ReadPlayer(Man m)
        {
            if (m.Player.IsOwner != m.Slot.Mine || m.IsBot != (m.Bot != null) && m.Slot.Mine)
            {
                // Somebody left and a bot of the host takes over. A rocket on its way to him gets a new target.
                bool alive = m.Slot.Alive;
                _world.Remove(m.Slot);
                Enter(m);
                m.Slot.Alive = alive;
            }
            m.Slot.Feet = ToCore(m.Feet);
            if (!m.Slot.Mine || m.IsBot) return;
            if (m.Camera != null) m.Slot.Aim = Shoulder.Aim(m.Camera.YRotation, m.Camera.ZRotation);
            if (m.Player.GamePlayer.RewiredPlayer != null)
            {
                bool allowed = _controller.Playable && !m.Player.IsDead && !GameManager.IsGamePaused && GameManager.PollInput;
                m.Controls.Read(m.Player.GamePlayer.RewiredPlayer, allowed);
                if (m.Controls.Down && Plugin.Diagnose) LogPress(m, allowed);
            }
            m.Slot.Pad = m.Controls.Pad;
        }

        void LogPress(Man m, bool allowed)
        {
            string text = !allowed ? "gesperrt" : m.Slot.Blaster.Wait > 0 ? $"zu frueh, noch {m.Slot.Blaster.Wait / 60f:0.00} s Pause" : "angenommen";
            foreach (var b in _world.Balls)
                if (b.Active)
                    text += $"; Rakete {(b.Shown - Flight.Eye(m.Slot.Feet, _tuning)).Length:0.0} entfernt, {(b.R.Target == m.Slot.Id ? "jagt ihn" : "jagt einen anderen")}, {(Flight.InReach(b.Shown, m.Slot.Feet, m.Slot.Aim, _tuning) ? "in" : "ausser")} Reichweite";
            Plugin.Log.LogInfo($"DIAG Druck {m.Player.GamePlayer.Name}: {text}");
        }

        bool Press(Slot s)
        {
            foreach (var m in _men)
            {
                if (m.Slot != s) continue;
                if (m.Bot == null) return m.Controls.Take();
                m.Will = m.Bot.Think(s, _world);
                s.Aim = m.Will.Aim;
                return m.Will.Press;
            }
            return false;
        }

        /// Like the game's own death zones: the machine of the player says so, the game does the rest.
        void Eliminate()
        {
            foreach (var m in _men)
            {
                // The game refuses this for a moment after a respawn. Then ask again, otherwise nobody would be out.
                if (!m.Slot.Alive) { if (!m.Player.IsDead && m.Player.IsOwner) m.Player.KillPlayer(null); continue; }
                if (!m.Player.IsDead) { m.DeadSince = -1; continue; }
                // Dead without a rocket. Wait a moment, the message about the rocket may still be on its way.
                if (m.DeadSince < 0) m.DeadSince = Time.time;
                else if (Time.time - m.DeadSince > 1) { _world.Remove(m.Slot); m.Slot.Alive = false; }
            }
        }

        void OnEvent(Happened e)
        {
            Show(e);
            if (e.Kind == What.Out)
            {
                _news.Add($"{Colored(e.Player)} raus{(e.By < 0 ? "" : " durch " + Colored(e.By))} ({e.Speed * Kmh:0} km/h | {e.Deflections} {(e.Deflections == 1 ? "Rückschlag" : "Rückschläge")})");
                Plugin.Log.LogInfo($"{NameOf(e.Player)} raus durch {NameOf(e.By)} bei {e.Speed * Kmh:0} km/h, {e.Deflections} Rueckschlaege.");
            }
            else if (Plugin.Diagnose && e.Kind != What.Bounced)
                Plugin.Log.LogInfo($"DIAG {e.Kind} Rakete {e.Ball} Spieler {NameOf(e.Player)} von {NameOf(e.By)} bei {e.Pos}, {e.Speed * Kmh:0} km/h, {e.Deflections} Rueckschlaege");
        }

        void Show(Happened e)
        {
            var at = ToUnity(e.Pos);
            var man = _men.FirstOrDefault(m => m.Slot != null && m.Slot.Id == e.Player && m.Player != null);
            switch (e.Kind)
            {
                case What.Blasted:                                           // also when it hits nothing
                    if (man == null) return;
                    var aim = man.Slot.Mine ? ToUnity(man.Slot.Aim).normalized : man.Player.transform.forward;
                    var eye = man.Feet + Vector3.up * _tuning.EyeHeight;
                    _effects.Blast(eye, aim); _sounds.Play("Stoss", eye);
                    break;
                case What.Deflected: _effects.Deflect(at, ColorOf(e.Player)); _sounds.Play("Rueckschlag", at); break;
                case What.Launched:
                    _rockets[e.Ball].Hide();                                 // the one before may have hit in the same frame, its trail must not reach here
                    _effects.Launch(at); _sounds.Play("Start", at); _nextBeep[e.Ball] = Time.time + BeepEvery; break;
                case What.Targeted:                                          // he alone hears it
                    if (man == null || man.Camera == null || !man.Slot.Alive || man.Player.IsDead) return;
                    man.Edge.Flash();
                    int place = PlaceAtScreen(man);
                    if (place >= 0) _sounds.Alarm(place);
                    break;
                case What.Out:
                    _effects.Explode(at); _sounds.Play("Explosion", at);
                    foreach (var m in _men)
                        if (m.Camera != null && m.Camera.TargetCamera != null)
                            m.Shake.Hit(m == man ? 1 : Shake.At((m.Camera.TargetCamera.transform.position - at).magnitude));
                    if (man != null) man.Throw = new Vector3(e.Dir.X, 0, e.Dir.Z).normalized * 7 + Vector3.up * 6;
                    break;
            }
        }

        /// Which of the people at this machine he is, each has his own pitch. -1: nobody listens for him.
        int PlaceAtScreen(Man man)
        {
            var people = _men.Where(m => m.Camera != null && !m.IsBot).ToList();
            if (people.Count > 0) return people.IndexOf(man);
            return man == _men.LastOrDefault(m => m.Camera != null) ? 0 : -1;       // only bots: the picture shows the last one
        }

        /// The game makes the body as soon as it knows about the elimination, on other machines a little later. By itself it only lets it drop.
        static void ThrowBody(Man m)
        {
            if (m.Throw == Vector3.zero || m.Player == null || !m.Player.IsDead) return;
            var part = Killer(m.Player);                                     // without a killer the game keeps a part of the body here
            var body = part == null ? null : part.GetComponentInParent<PlayerRagdoll>();
            if (body != null) foreach (var limb in body.GetComponentsInChildren<Rigidbody>()) limb.velocity = m.Throw + Random.insideUnitSphere * 1.5f;
            else if (Plugin.Diagnose) Plugin.Log.LogInfo("DIAG kein Koerper zum Wegschleudern gefunden");
            m.Throw = Vector3.zero;
        }

        string NameOf(short id) { foreach (var m in _men) if (m.Slot != null && m.Slot.Id == id && m.Player != null) return m.Player.GamePlayer.Name; return id < 0 ? "niemand" : "Spieler " + id; }

        /// noparse: a name may contain anything.
        string Colored(short id) => $"<color=#{ColorUtility.ToHtmlStringRGB(Readable(ColorOf(id)))}><noparse>{NameOf(id)}</noparse></color>";

        static Color Readable(Color c) { var r = News.Readable(new Vec3(c.r, c.g, c.b)); return new Color(r.X, r.Y, r.Z); }

        // ---------------------------------------------------------------- players

        void FindMen()
        {
            _men.RemoveAll(m =>
            {
                if (m.Player != null) return false;
                m.View?.Destroy();
                _world?.Remove(m.Slot);
                return true;
            });
            var players = _controller.players;
            if (players == null || players.Count == _men.Count) return;
            foreach (var p in players.OfType<SimpleModPlayer>().Where(x => x.GamePlayer != null && x.CharacterMover != null))
            {
                if (_men.Any(m => m.Player == p)) continue;
                var body = p.GetComponentInChildren<CharacterController>(true);
                var man = new Man
                {
                    Player = p, Mover = p.CharacterMover, Color = p.GamePlayer.MOD_UIColor, BotLook = p.transform.forward,
                    Height = body == null ? 0.9f : (Mathf.Max(body.height / 2, body.radius) - body.center.y) * body.transform.lossyScale.y,
                };
                // Only players of this machine have a camera. If nobody plays here, each bot gets one.
                var cam = Cam(p);
                if (p.IsOwner && cam != null && cam.TargetCamera != null)
                {
                    man.Camera = cam;
                    man.View = new View(cam.TargetCamera);
                    LowestAngle(cam) = -85; HighestAngle(cam) = 85;         // whoever wants to swing has to be able to look up
                }
                _men.Add(man);
                if (_world != null) Enter(man);
                Plugin.Log.LogInfo($"Spieler {p.GamePlayer.GlobalID}: eigener {p.IsOwner}, Bot {man.IsBot}, Mitte {man.Height:0.00} ueber dem Boden, Kamera {(man.Camera == null ? "keine" : cam.TargetCamera.rect.ToString())}.");
            }
        }

        public bool IsBot(SimpleModPlayer p) { foreach (var m in _men) if (m.Player == p) return m.IsBot; return false; }

        /// <summary>Called right before the game moves a player.</summary>
        public void Steer(CharacterMover mover, ref CharacterMoverInput input)
        {
            foreach (var m in _men)
            {
                if (m.Mover != mover) continue;
                if (!m.Player.IsOwner) return;
                mover.maxSpeed = _tuning.WalkSpeed;
                if (m.IsBot) SteerBot(m, ref input);
                var a = input.axis;
                if (a.y < 0) input.axis = a * Mathf.Lerp(1, _tuning.BackSpeed / _tuning.WalkSpeed, -a.normalized.y);
                return;
            }
        }

        /// The hall has no navigation mesh, so a bot walks like a human: with the body, not with the agent.
        void SteerBot(Man m, ref CharacterMoverInput input)
        {
            var agent = Agent(m.Player);
            if (agent != null && agent.enabled) agent.enabled = false;
            m.Mover.IsAI = false;
            bool go = _controller.Playable && !m.Player.IsDead;
            var look = new Vector3(m.Will.Aim.X, 0, m.Will.Aim.Z);
            if (go && look.sqrMagnitude > 0.01f) m.Player.transform.rotation = Quaternion.LookRotation(look);
            // Relative to where he looks, like the stick of a human. The game moves the legs accordingly.
            Vector3 forward = m.Player.transform.forward, right = m.Player.transform.right, walk = go ? ToUnity(m.Will.Walk) : Vector3.zero;
            m.Mover.SetForwardVector(forward);
            input = new CharacterMoverInput(new Vector2(Vector3.Dot(walk, right), Vector3.Dot(walk, forward)), false, false);
        }

        // ---------------------------------------------------------------- picture

        /// Whoever is out sees the others after a moment. The game waits for a button first and shows the dead body until then;
        /// for bots, whose cameras only show when nobody else plays here, it does nothing at all.
        void WatchOthers(Man m, bool playing)
        {
            if (!m.Player.IsDead) { m.DiedAt = -1; m.Watch = null; return; }
            if (m.DiedAt < 0) m.DiedAt = Time.time;
            if (!playing || m.Camera == null || Time.time - m.DiedAt < WatchAfter) return;
            if (!m.IsBot)
            {
                // From here on the game chooses, its button shows the next one. Until now it has turned the camera to the body.
                if (!Spectating(m.Player)) m.Camera.TargetCamera.transform.localRotation = Quaternion.identity;
                Spectating(m.Player) = true;
                return;
            }
            if (m.Watch != null && m.Watch.Player != null && !m.Watch.Player.IsDead) return;
            var next = _men.FirstOrDefault(x => x.Player != null && !x.Player.IsDead);
            if (next == null) return;                                       // stay with the last one
            m.Watch = next;
            m.BotLook = ToUnity(next.Slot.Aim);
        }

        /// <summary>Behind whoever this camera watches: the own figure, or another one after the own elimination.</summary>
        public void PlaceCamera(ThirdPersonCamera camera)
        {
            foreach (var m in _men)
            {
                if (m.Camera != camera || camera.TargetCamera == null) continue;
                var target = m.Watch != null && m.Watch.Player != null ? m.Watch.Player.transform : camera.PositionalTargetTransform;
                if (target == null) return;
                var aim = ToUnity(Shoulder.Aim(camera.YRotation, camera.ZRotation));
                if (m.IsBot)
                {
                    var look = ToUnity(m.Watch != null ? m.Watch.Slot.Aim : m.Will.Aim);
                    if ((m.Watch ?? m).Player == null || (m.Watch ?? m).Player.IsDead) look.y = 0;      // the last look often went up to the rocket
                    if (look.sqrMagnitude < 0.01f) look = m.BotLook;
                    m.BotLook = Vector3.Slerp(m.BotLook, look, 1 - Mathf.Exp(-4 * Time.deltaTime));     // nobody can watch a bot turn
                    aim = m.BotLook.normalized;
                }
                var at = Shoulder.Place(ToCore(target.position - Vector3.up * m.Height), ToCore(aim), _arena, _tuning);
                camera.TargetCamera.fieldOfView = _tuning.CameraView;
                camera.TargetCamera.transform.parent.SetPositionAndRotation(ToUnity(at), Quaternion.LookRotation(aim) * Quaternion.Euler(Settings.CameraShake ? m.Shaken : Vector3.zero));
                return;
            }
        }

        void Draw()
        {
            for (int i = 0; i < _rockets.Length; i++)
            {
                var b = _world.Balls[i];
                if (!b.Active) { _rockets[i].Hide(); continue; }
                var at = b.Shown;
                if (b.R.Hold == 0) at += b.R.Dir * (b.R.Speed * b.Rate * _time);        // between two steps
                _drawnAt[i] = ToUnity(at);
                _rockets[i].Show(_drawnAt[i], ToUnity(b.R.Dir), ColorOf(b.R.By));
                if (Time.time >= _nextBeep[i]) { _nextBeep[i] = Time.time + BeepEvery; _sounds.Play("Piep", _drawnAt[i]); }
            }
            _effects.Step(Time.deltaTime); _news.Step(Time.deltaTime);
            string warning = Warning();
            foreach (var m in _men) if (m.View != null) ShowTo(m, warning);
        }

        void ShowTo(Man m, string warning)
        {
            bool alive = _controller.Playable && !m.Player.IsDead && m.Slot.Alive, both = _world.Balls.All(b => b.Active);
            string speed = "";
            foreach (var b in _world.Balls)
            {
                if (!b.Active) continue;
                string line = $"Tempo: {b.R.Speed * Kmh:0} km/h | Rückschläge: {b.R.Deflections}";       // like the original
                if (both && alive && b.R.Target == m.Slot.Id) line = "<color=#FF5A46>" + line + "</color>";    // which of the two is his
                speed += speed == "" ? line : "\n" + line;
            }
            m.View.Show(alive, warning, m.Edge.Step(alive && _world.Balls.Any(b => b.Active && b.R.Target == m.Slot.Id), Time.deltaTime), speed, _news.Text);
            for (int i = 0; i < _world.Balls.Length; i++)
            {
                var b = _world.Balls[i];
                m.View.Point(i, alive && b.Active, _drawnAt[i], b.R.Target == m.Slot.Id, (_drawnAt[i] - m.Feet).magnitude);
                m.View.Mark(i, alive && b.Active ? HeadOf(Next(b, m)) : null);
            }
        }

        /// Whose head gets the mark in the picture of this player. While he is hunted, and until his deflected rocket flies on: whoever it will
        /// probably hunt next. While a new rocket still waits: whoever it is going to hunt, everybody may see that. Otherwise nobody.
        short Next(Ball b, Man m)
        {
            bool his = b.R.Target == m.Slot.Id || b.R.Target < 0 && b.R.By == m.Slot.Id;
            if (his) return Plugin.Preview ? _world.Likely(b, m.Slot) : (short)-1;
            return b.R.Hold > 0 ? b.R.Target : (short)-1;
        }

        Vector3? HeadOf(short id)
        {
            foreach (var m in _men) if (id >= 0 && m.Slot.Id == id && m.Player != null) return m.Feet + Vector3.up * (_tuning.BodyHeight + AboveHead);
            return null;
        }

        Color ColorOf(short id) { foreach (var m in _men) if (m.Slot.Id == id) return new Color(m.Color.r, m.Color.g, m.Color.b, 1); return Color.white; }

        string Warning()
        {
            if (_wrongVersion) return "Dodgeball: Der Host hat eine andere Plugin-Version.";
            if (Time.time - _started < PluginWarningAfter) return "";
            if (!_host) return _hostHasPlugin ? "" : "Dodgeball: Der Host hat das Plugin nicht.";
            var missing = _men.Where(m => !m.Player.IsOwner && Owner(m) is ushort id && !_withPlugin.Contains(id)).Select(m => m.Player.GamePlayer.Name).ToArray();
            return missing.Length == 0 ? "" : "Ohne Dodgeball-Plugin: " + string.Join(", ", missing);
        }

        void Diagnose()
        {
            if (Time.time < _nextDiag) return;
            _nextDiag = Time.time + 1;
            foreach (var m in _men)
                if (m.Camera != null)
                    Plugin.Log.LogInfo($"DIAG {_controller.State} Spieler {m.Slot.Id}: Fuesse {m.Slot.Feet}, Blick {m.Slot.Aim}, Kamera {m.Camera.TargetCamera.transform.position}, Winkel {m.Camera.TargetCamera.fieldOfView:0}, lebt {m.Slot.Alive}/{!m.Player.IsDead}");
        }

        static Vec3 ToCore(Vector3 v) => new Vec3(v.x, v.y, v.z);
        static Vector3 ToUnity(Vec3 v) => new Vector3(v.X, v.Y, v.Z);
    }
}
