using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;
using Vollschwung.Core;
using Canvas = Vollschwung.Core.Canvas;
using ZP.Net;
using Random = UnityEngine.Random;

namespace Vollschwung
{
    /// <summary>Lives on the minigame controller while a Vollschwung mod runs. Connects the computed match (World) with the game: buttons in,
    /// figures, picture, camera and eliminations out. Rounds, points and the winner stay with the game.</summary>
    sealed class SwingGame : MonoBehaviour
    {
        const float SetupInterval = 1, PluginWarningAfter = 6, WarpFrom = 100, DarkFrom = 200;

        sealed class Man
        {
            public SimpleModPlayer Player; public CharacterMover Mover; public PlayerAnimation Anim; public Puppet Puppet;
            public Slot Slot; public Bot Bot; public readonly Controls Controls = new Controls();
            public Color Color; public Col Col; public GameObject Bat;      // lightened if it is too dark for this hall
            public float Height, DeadSince = -1, KillAt;     // Height: of the player object above the feet
            public bool CanAct, WasGrounded = true; public Vector3 Shown, Throw; public byte LastSwing; public int Posed = -9;      // Posed: the picture in which the game last animated the figure
            public bool Local => Slot.Mine && Bot == null;
        }

        static readonly AccessTools.FieldRef<CharacterMover, Vector2> MovementAxis = AccessTools.FieldRefAccess<CharacterMover, Vector2>("movementAxis");
        static readonly AccessTools.FieldRef<CharacterBase, NavMeshAgent> Agent = AccessTools.FieldRefAccess<CharacterBase, NavMeshAgent>("agent");
        static readonly AccessTools.FieldRef<CharacterBase, PlayerAnimation> Anim = AccessTools.FieldRefAccess<CharacterBase, PlayerAnimation>("playerAnim");
        static readonly AccessTools.FieldRef<SimpleModController, Camera> Cam = AccessTools.FieldRefAccess<SimpleModController, Camera>("m_cam");
        static readonly AccessTools.FieldRef<MinigameController, int> RoundNumber = AccessTools.FieldRefAccess<MinigameController, int>("round");
        static readonly AccessTools.FieldRef<MinigameController, int> Rounds = AccessTools.FieldRefAccess<MinigameController, int>("rounds");
        static readonly AccessTools.FieldRef<SimpleModPlayer, GameObject> Killer = AccessTools.FieldRefAccess<SimpleModPlayer, GameObject>("m_killingObject");

        public static SwingGame Current { get; private set; }

        SimpleModController _controller; World _world; Tuning _tuning;
        bool _host, _wrongVersion, _hostHasPlugin, _wasPlaying; int _round = -1; double _clock;
        readonly List<Man> _men = new List<Man>(); readonly HashSet<ushort> _withPlugin = new HashSet<ushort>();
        float _nextSetup, _started, _nextDiag;

        Transform _root; Picture _back, _red, _front, _over; HudText _warning, _news, _help; Sounds _sounds; Warp _warp;
        readonly Sparks _sparks = new Sparks(); readonly BallLook[] _balls = { new BallLook(), new BallLook() }; readonly float[] _count = new float[World.MaxBalls]; readonly bool[] _rising = new bool[World.MaxBalls];
        readonly Flash _flash = new Flash(); readonly List<(UnityEngine.UI.Graphic Part, Color Was)> _lightened = new List<(UnityEngine.UI.Graphic, Color)>(); float _nextLighten; int _lightenings;
        float _shake, _dark, _newsUntil, _drawnWidth; bool _rushTold, _wasRed, _announce;
        // The scene at the end of a round
        float _finaleSince = -1; Man _victim, _winner; Vector3 _finaleBall;

        static float NetTime => NetSystem.IsConnected && NetSystem.NetTime != null ? NetSystem.NetTime.GameTime : Time.time;
        bool Finale_ => _finaleSince >= 0;
        float FinaleTime => Time.time - _finaleSince;

        public void Begin(SimpleModController controller, string modName)
        {
            _controller = controller; _host = NetSystem.IsServer; _started = Time.time; _tuning = Plugin.ReadValues();
            try { Texts.German = (I2.Loc.LocalizationManager.CurrentLanguageCode ?? "").StartsWith("de", StringComparison.OrdinalIgnoreCase); } catch (Exception e) { Plugin.Log.LogWarning("Sprache nicht erkannt: " + e.Message); }
            NetBridge.EnsureRegistered();
            _root = new GameObject("Vollschwung").transform;
            _back = new Picture(_root, "Halle", -20); _red = new Picture(_root, "Halle rot", -19); _front = new Picture(_root, "Vorn", 5); _over = new Picture(_root, "Blitz", 30);
            _red.Alpha = 0; _over.Alpha = 0;
            _sounds = new Sounds(_root); _warp = new Warp();
            _clock = NetTime;
            Current = this;
            Plugin.Log.LogInfo($"Vollschwung laeuft in \"{modName}\" als {(_host ? "Host" : "Mitspieler")}, Sprache {(Texts.German ? "deutsch" : "englisch")}.");
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            _warp?.Destroy();
            foreach (var (part, was) in _lightened) if (part != null) part.color = was;
            foreach (var p in new[] { _back, _red, _front, _over }) p?.Destroy();
            if (_root != null) Destroy(_root.gameObject);
            foreach (var t in new[] { _warning, _news, _help }) if (t != null && t.Root != null) Destroy(t.Root);
        }

        // ---------------------------------------------------------------- messages

        public void OnMessage(NetPlayer sender, byte[] data)
        {
            if (!Wire.Header(data, out var kind, out bool same)) return;
            if (kind == Msg.Hello) { if (_host && same && sender != null) _withPlugin.Add(sender.UserID); return; }
            if (kind == Msg.Setup)
            {
                if (_host) return;
                _hostHasPlugin = true; _wrongVersion = !same || !Wire.TrySetup(data, _tuning);          // the running world uses the same object
                if (!_wrongVersion) NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Wire.Hello());
                return;
            }
            _world?.Receive(data, slot => sender != null && _men.Any(m => m.Slot == slot && Owner(m) == sender.UserID));
        }

        static ushort? Owner(Man m) => m.Player == null ? null : m.Player.GamePlayer.NetOwner?.UserID;

        // ---------------------------------------------------------------- frame

        void Update()
        {
            if (_controller == null) return;
            if (_host && Time.time >= _nextSetup) { _nextSetup = Time.time + SetupInterval; NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Wire.Setup(_tuning)); }

            // The common clock comes in small jumps over the network, the picture must not.
            _clock += Time.deltaTime;
            double off = NetTime - _clock;
            if (Math.Abs(off) > 0.25) _clock = NetTime; else _clock += off * Math.Min(1, 3 * Time.deltaTime);
            int tick = (int)(_clock * Rules.Rate);

            if (_world == null || RoundNumber(_controller) != _round && RoundNumber(_controller) < Rounds(_controller)) NewWorld(tick);      // it counts once more after the last round
            FindMen();
            if (_announce && _men.Count > 0) { _announce = false; Plugin.Log.LogInfo($"Runde {_round + 1} mit {_men.Count} Spielern."); }
            bool playing = _controller.State == MinigameControllerState.Playing;
            if (_host && playing && !_world.Running && _men.Count > 0) _world.Begin();
            if (_host && _wasPlaying && !playing) _world.Stop();
            _wasPlaying = playing;

            foreach (var m in _men) ReadPlayer(m);
            _world.RunTo(tick, ReadInput);
            while (_world.Events.Count > 0) OnEvent(_world.Events.Dequeue());
            if (playing) Eliminate();
            if (_world.Running && playing && !_rushTold && _world.Tick - _world.StartTick > _tuning.RushFrom && _world.Alive > 1) { _rushTold = true; Say(Texts.Rush, Color.yellow, 3); }
            _sounds.Update(playing);
            if (Plugin.Diagnose) Diagnose();
        }

        float Part => Mathf.Clamp01((float)(_clock * Rules.Rate - _world.Tick));

        /// The game counts the rounds the same way on every machine. Messages of the round before no longer count then.
        void NewWorld(int tick)
        {
            _round = RoundNumber(_controller); _flash.Reset(); _lightenings = 0; _nextLighten = 0;
            _world = new World(_host, (byte)_round, _tuning, Arena.For(Math.Max(2, _men.Count)), tick);
            _world.Send = (data, reliable) => NetBridge.Send(_controller, reliable ? NetRPCDelivery.RELIABLE_ORDERED : NetRPCDelivery.UNRELIABLE_SEQUENCED, data);
            foreach (var m in _men) Enter(m, new Vec(), 1);
            Places();
            _sparks.Clear(); foreach (var b in _balls) b.Clear();
            _finaleSince = -1; _victim = _winner = null; _rushTold = false; _dark = 0;
            // The game leaves the bodies and all the blood, a new round starts in a clean hall.
            PlayerRagdoll.DespawnAll();
            foreach (var spot in FindObjectsOfType<LlockhamIndustries.Decals.ProjectionRenderer>()) if (spot.PoolItem != null) spot.Destroy();
            _announce = true;
        }

        void Enter(Man m, Vec at, int facing)
        {
            m.Slot = _world.Add(m.Player.GamePlayer.GlobalID, m.Player.IsOwner, at);
            m.Slot.F.Facing = (sbyte)facing; m.DeadSince = -1; m.KillAt = 0; m.Throw = Vector3.zero;
            m.Bot = m.Player.GamePlayer.IsAI && m.Slot.Mine ? new Bot(Plugin.BotSkill(m.Player.GamePlayer.Difficulty), Environment.TickCount * 31 + m.Slot.Id) : null;
        }

        /// Before the start: everybody to his place. Sorted by player number, so every machine comes to the same places.
        void Places()
        {
            if (_world.Running || _men.Count == 0) return;
            _world.Arena = Arena.For(_men.Count);
            for (int i = 0; i < _men.Count; i++)
            {
                Vec at = _world.Arena.Spawn(i, _men.Count);
                _men[i].Slot.F = Sim.Spawn(at, at.X <= 0 ? 1 : -1);
                _men[i].Shown = Point(at);
            }
        }

        static Vector3 Point(Vec p, float z = 0) => new Vector3(p.X * Rules.U, p.Y * Rules.U, z);

        void ReadPlayer(Man m)
        {
            if (m.Player.IsOwner != m.Slot.Mine || m.Slot.Mine && m.Player.GamePlayer.IsAI != (m.Bot != null))
            {
                // Somebody left and a bot of the host takes over.
                var old = m.Slot; _world.Remove(old);
                Enter(m, old.F.Pos, old.F.Facing); m.Slot.Alive = old.Alive;
            }
            if (!m.Local) return;
            if (m.CanAct && !Finale_ && !m.Player.IsDead && m.Player.GamePlayer.RewiredPlayer != null) m.Controls.Read(m.Player.GamePlayer.RewiredPlayer); else m.Controls.Clear();
        }

        Core.Input ReadInput(Slot s)
        {
            if (Finale_ || _controller.State != MinigameControllerState.Playing) return new Core.Input();
            foreach (var m in _men) if (m.Slot == s) return m.Bot == null ? m.Controls.Take() : m.Bot.Think(_world, s);
            return new Core.Input();
        }

        /// Like the game's own death zones: the machine of the player says so, the game does the rest.
        void Eliminate()
        {
            foreach (var m in _men)
            {
                // The game refuses this for a moment after a respawn. Then ask again, otherwise nobody would be out.
                if (!m.Slot.Alive) { if (!m.Player.IsDead && m.Player.IsOwner && (Time.time >= m.KillAt || _controller.TimeRemaining < 0.3f)) m.Player.KillPlayer(null); continue; }
                if (!m.Player.IsDead) { m.DeadSince = -1; continue; }
                if (m.DeadSince < 0) m.DeadSince = Time.time;                                                 // dead without the ball: perhaps the message is still on its way
                else if (Time.time - m.DeadSince > 1) { _world.Remove(m.Slot); m.Slot.Alive = false; }
            }
        }

        Man ById(int id) { foreach (var m in _men) if (m.Slot != null && m.Slot.Id == id) return m; return null; }
        Col ColOf(int id) => ById(id)?.Col ?? Col.Hex(0xAEB6D8);
        string NameOf(int id) { var m = ById(id); return m == null || m.Player == null ? "?" : $"<color=#{ColorUtility.ToHtmlStringRGB(Color.Lerp(m.Color, Color.white, 0.25f))}><noparse>{m.Player.GamePlayer.Name}</noparse></color>"; }
        void Shake(float strength) => _shake = Mathf.Max(_shake, strength * Plugin.Shake);
        void Say(string text, Color color, float seconds) { var cam = Cam(_controller); if (cam == null) return; if (_news == null) _news = new HudText(cam.transform, "Meldung", new Vector3(0, 0, 10), 6, 31); _news.Set(text, color); _newsUntil = Time.time + seconds; }

        void OnEvent(Happened e)
        {
            if (Plugin.Diagnose) Plugin.Log.LogInfo($"DIAG {e.Kind} Ball {e.Ball} Spieler {e.Player} von {e.By} bei {e.Pos}, Tempo {e.Speed:0}, Stopp {e.State.Stop}/{e.State.StopTotal}, {e.State.Last}");
            Vec at = e.Pos * Rules.U; var p = Point(e.Pos, -0.8f); var col = ColOf(e.By);
            switch (e.Kind)
            {
                case What.Hit:
                    _sparks.Hit(at, e.Dir, e.Speed, col, e.State.Charged, e.State.Last == Move.Bunt); _rising[e.Ball] = false;
                    if (e.State.Last == Move.Bunt) { _sounds.Play(Tone.Bunt, 0.7f); break; }
                    _sounds.Hit(e.Speed); if (e.State.Charged) _sounds.Play(Tone.Charged, 0.6f);
                    Shake(Mathf.Clamp(e.Speed / 500, 0.02f, 0.35f));
                    if (Plugin.Flash) _flash.Hit(e.Speed, Time.unscaledTime);
                    if (e.Speed >= WarpFrom) _warp.Start(Cam(_controller), p, Mathf.Clamp(e.Speed / 3500, 0.04f, 0.12f));
                    break;
                case What.Wall:
                    _sparks.Wall(at, e.Dir, e.Speed); _sounds.Play(Tone.Wall, Mathf.Clamp(0.25f + e.Speed / 200, 0.25f, 0.9f), Mathf.Clamp(1.2f - e.Speed / 600, 0.75f, 1.2f));
                    _balls[e.Ball].Pass(at, e.Speed, col, Time.time);
                    if (e.Speed > 60) Shake(Mathf.Clamp(e.Speed / 900, 0, 0.2f));
                    break;
                case What.Clash:
                    _sparks.Hit(at, e.Dir, 40, Col.White, true, false); _sounds.Play(Tone.Bunt, 1, 0.7f); _rising[e.Ball] = false; Shake(0.15f);
                    break;
                case What.Struck: _sparks.Struck(at, e.Speed); _sounds.Play(Tone.Struck, 0.9f); Shake(0.15f); break;
                case What.NewBall:
                    _flash.Reset(); _balls[e.Ball].Clear(); _sparks.NewBall(at); _sounds.Play(Tone.NewBall, 0.6f); _count[e.Ball] = e.Speed;
                    if (e.Ball == 1 && _world.Balls[0].Active && _world.Tick - _world.StartTick < 30) Say(Texts.SecondBall, Color.white, 2);
                    break;
                case What.Gone: _balls[e.Ball].Clear(); break;
                case What.Out: Out(e, at, col); break;
            }
        }

        void Out(Happened e, Vec at, Col col)
        {
            var man = ById(e.Player);
            _sparks.Out(at, e.Dir, e.Speed, ColOf(e.Player), col); Shake(0.4f);
            float push = Mathf.Clamp(9 + e.Speed * 0.05f, 9, 26);
            if (man != null) man.Throw = new Vector3(e.Dir.X * push, Mathf.Max(5, e.Dir.Y * push), 0);
            Plugin.Log.LogInfo($"Spieler {e.Player} raus durch {e.By} mit Tempo {e.Speed:0}.");
            if (_world.Alive == 1 && _world.Slots.Count > 1 && !Finale_)
            {
                _finaleSince = Time.time; _victim = man; _winner = _men.FirstOrDefault(m => m.Slot.Alive); _finaleBall = Point(e.Pos);
                if (man != null) man.KillAt = Time.time + Finale.Throw;                                    // the game ends the round as soon as it knows, so it learns it after the scene
                _sounds.Play(Tone.Finale, 1); _sounds.Hush(Finale.Throw + 0.3f);
                Say(Texts.LastHit, Color.white, Finale.Throw);
                return;
            }
            _sounds.Play(Tone.Out, 0.9f);
            Say(e.By < 0 ? Texts.Out(NameOf(e.Player)) : Texts.OutBy(NameOf(e.Player), NameOf(e.By), (long)e.Speed), Color.white, 2.5f);
            if (_tuning.SecondBallFrom > 0 && _world.Alive == (int)_tuning.SecondBallFrom - 1) Say(Texts.Final, Color.yellow, 2.5f);
        }

        // ---------------------------------------------------------------- players

        void FindMen()
        {
            _men.RemoveAll(m =>
            {
                if (m.Player != null) return false;
                if (m.Bat != null) Destroy(m.Bat);
                _world.Remove(m.Slot);
                return true;
            });
            var players = _controller.players;
            if (players == null || players.Count == _men.Count) return;
            bool added = false;
            foreach (var p in players.OfType<SimpleModPlayer>().Where(x => x.GamePlayer != null && x.CharacterMover != null))
            {
                if (_men.Any(m => m.Player == p)) continue;
                var body = p.GetComponentInChildren<CharacterController>(true); var color = p.GamePlayer.MOD_UIColor; color.a = 1; color = Look.ToUnity(Look.ToCore(color).Readable());
                var man = new Man
                {
                    Player = p, Mover = p.CharacterMover, Anim = Anim(p), Color = color, Col = Look.ToCore(color), Bat = Look.Bat(_root, color),
                    Height = body == null ? 0.9f : (Mathf.Max(body.height / 2, body.radius) - body.center.y) * body.transform.lossyScale.y,
                };
                man.Puppet = new Puppet(man.Anim);
                _men.Add(man); added = true;
                Enter(man, new Vec(), 1);
                Plugin.Log.LogInfo($"Spieler {man.Slot.Id}: eigener {man.Slot.Mine}, Bot {p.GamePlayer.IsAI}, Hoehe {(body == null ? 0 : body.height * body.transform.lossyScale.y):0.00}, eigene Bewegungen {man.Puppet.Usable}.");
            }
            if (!added) return;
            _men.Sort((a, b) => a.Slot.Id.CompareTo(b.Slot.Id));
            Places();
        }

        /// <summary>Called by the game while it checks whether a player may act. True = we take over the buttons.</summary>
        public bool TakeControl(CharacterBase player, bool allowed)
        {
            foreach (var m in _men) if (m.Player == player) { m.CanAct = allowed; return true; }
            return false;
        }

        /// <summary>Replaces the game's movement. Returns false if the game should move this player itself.</summary>
        public bool Drive(CharacterMover mover)
        {
            foreach (var m in _men)
            {
                if (m.Mover != mover) continue;
                var f = m.Slot.F; bool still = f.Frozen || Finale_;
                mover.Velocity = still ? Vector3.zero : new Vector3(f.Vel.X, f.Vel.Y, 0) * (Rules.U * Rules.Rate);
                mover.Grounded = f.Grounded;
                MovementAxis(mover) = new Vector2(f.Facing, 0);
                PlaceBody(m);
                return true;
            }
            return false;
        }

        void PlaceBody(Man m)
        {
            if (m.Player.IsDead) return;
            var agent = Agent(m.Player); if (agent != null && agent.enabled) agent.enabled = false;
            var body = m.Player.Controller; if (body != null && body.enabled) body.enabled = false;      // figures pass through each other, and nothing pushes them
            m.Player.transform.SetPositionAndRotation(m.Shown + Vector3.up * m.Height, Quaternion.LookRotation(new Vector3(m.Slot.F.Facing, 0, 0)));
        }

        /// Called right after the game has animated a figure.
        public void Posture(PlayerAnimation anim)
        {
            foreach (var m in _men)
            {
                if (m.Anim != anim) continue;
                if (!m.Puppet.Usable || m.Player == null || m.Player.IsDead) return;
                m.Posed = Time.frameCount;
                m.Puppet.Apply(m.Slot.F, _tuning, m.Slot.Mine && !Finale_ ? Part : 0);
                m.Bat.transform.SetPositionAndRotation(m.Puppet.Hand, Quaternion.FromToRotation(Vector3.up, m.Puppet.BatDir));
                return;
            }
        }

        /// By itself the game only lets the body drop.
        static void ThrowBody(Man m)
        {
            if (m.Throw == Vector3.zero || m.Player == null || !m.Player.IsDead) return;
            var part = Killer(m.Player); var body = part == null ? null : part.GetComponentInParent<PlayerRagdoll>();
            if (body != null) foreach (var limb in body.GetComponentsInChildren<Rigidbody>()) limb.velocity = m.Throw + Random.insideUnitSphere * 1.5f;
            m.Throw = Vector3.zero;
        }

        // ---------------------------------------------------------------- picture

        void LateUpdate()
        {
            if (_controller == null || _world == null) return;
            var cam = Cam(_controller); if (cam == null) return;
            float dt = Time.deltaTime, part = Part, w = _world.Arena.Width * Rules.U, h = _world.Arena.Height * Rules.U;
            if (_drawnWidth != w)
            {
                _drawnWidth = w;
                foreach (var (pic, pal) in new[] { (_back, Scenery.Palette.Night), (_red, Scenery.Palette.Red) }) { pic.Canvas.Clear(); Scenery.Backdrop(pic.Canvas, w, h, pal); Scenery.Hall(pic.Canvas, w, h, pal); pic.Show(); }
            }
            foreach (var m in _men) ShowMan(m, dt, part);

            var c = _front.Canvas; c.Clear();
            bool red = Finale_ && FinaleTime > 0.13f && FinaleTime < Finale.Throw;
            if (red && !Plugin.FixedCamera) Finale.Behind(c, new Vec(_finaleBall.x, _finaleBall.y + 0.4f), Time.time);
            else
            {
                float light = _flash.Alpha(Time.unscaledTime); if (light > 0) c.Box(-w / 2, 0, w / 2, h, -0.7f, Col.White.Fade(light / Core.Flash.Most * Plugin.FlashPower));      // only in the hall
                for (int i = 0; i < _men.Count; i++) Scenery.Head(c, new Vec((i - (_men.Count - 1) / 2f) * 0.95f, h - 0.6f), _men[i].Col, _men[i].Slot.Alive, _men[i].Local);
                foreach (var m in _men) if (m.Player != null && !m.Player.IsDead && m.Slot.Alive) Mark(c, m);
            }
            if (red && !_wasRed) _sparks.Clear();                                                 // they would hide the close-up
            _wasRed = red;
            if (Help_ && !red) Scenery.Panel(c, w);
            float fastest = Balls(c, part, h, red);
            Lighten();
            _sparks.Draw(c, dt);
            _front.Show();

            _dark = Mathf.MoveTowards(_dark, fastest >= DarkFrom || Finale_ && FinaleTime < Finale.Length && _dark > 0.5f ? 1 : 0, dt * 5);
            _red.Alpha = _dark <= 0 ? 0 : _dark * (0.93f + 0.07f * Mathf.Cos(Time.time * 2 * Mathf.PI));     // pulses once a second
            PlaceCamera(cam, w, h, red);
            Over(cam);
            _warp.Update(dt);
            Messages(cam);
        }

        void ShowMan(Man m, float dt, float part)
        {
            if (m.Player == null) return;
            ThrowBody(m);
            bool there = !m.Player.IsDead;
            bool bat = there && m.Puppet.Usable && Time.frameCount - m.Posed <= 1;                    // between the rounds the game hides the figures, although nobody is dead
            if (m.Bat != null && m.Bat.activeSelf != bat) m.Bat.SetActive(bat);
            if (!there) return;
            var f = m.Slot.F; var want = Finale_ && FinaleTime < Finale.Throw ? m.Shown : Point(f.Pos);      // the scene shows a frozen moment
            if (m.Slot.Mine && !f.Frozen && !Finale_ && f.State != St.Struck) want += new Vector3(f.Vel.X, f.Grounded ? 0 : f.Vel.Y, 0) * (Rules.U * part);                  // between two steps
            m.Shown = m.Slot.Mine || (want - m.Shown).magnitude > 3 ? want : Vector3.Lerp(m.Shown, want, 1 - Mathf.Exp(-25 * dt));
            PlaceBody(m);
            if (f.State == St.Struck || Finale_ && m == _victim && FinaleTime < Finale.Throw) m.Player.transform.position += Vector3.right * Mathf.Sin(Time.time * 90) * 0.04f;
            Vec feet = new Vec(m.Shown.x, m.Shown.y);
            if (f.Grounded != m.WasGrounded) { m.WasGrounded = f.Grounded; _sparks.Dust(feet, f.Grounded ? 6 : 4, f.Grounded ? 3 : 2); }
            if (f.State == St.Swing && f.Swing != m.LastSwing) { m.LastSwing = f.Swing; _sounds.Play(Tone.Swing, m.Local ? 0.45f : 0.25f, f.Move == Move.Bunt ? 1.3f : f.Move >= Move.Smash ? 0.85f : 1); }
        }

        /// The own figure has a ring under its feet. Whoever charges glows, whoever hangs with the ball too.
        void Mark(Canvas c, Man m)
        {
            Vec feet = new Vec(m.Shown.x, m.Shown.y), body = feet + new Vec(0, 0.9f); var f = m.Slot.F;
            if (m.Local) { var floor = new Vec(feet.X, 0.05f); c.Quad(Cell.Thick, floor, 0.35f, 1.5f, 0.32f, 0, Col.White); c.Quad(Cell.Thick, floor, 0.35f, 1.25f, 0.25f, 0, m.Col); c.Quad(Cell.Star, feet + new Vec(0, 2.35f + 0.06f * Mathf.Sin(Time.time * 5)), -0.8f, 0.3f, m.Col); }
            if (f.Frozen) { c.Quad(Cell.Soft, body, 0.3f, 3.4f, m.Col.Fade(0.9f)); c.Quad(Cell.Soft, body, 0.3f, 2.2f, Col.White.Fade(0.7f)); }
            if (f.State != St.Charge) return;
            float k = Mathf.Clamp01(f.Charge / Mathf.Max(1, _tuning.FullCharge));
            c.Quad(Cell.Soft, body, 0.3f, 1.5f + 1.6f * k, m.Col.Fade(0.8f * k));
            c.Quad(Cell.Ring, body, -0.6f, 2.4f - 1.1f * k, (k >= 1 ? Col.White : m.Col).Fade(0.35f + 0.5f * k));
            if (k >= 1) c.Quad(Cell.Star, body, -0.6f, 1.2f + 0.3f * Mathf.Sin(Time.time * 30), Col.White.Fade(0.8f), Time.time * 200);
        }

        /// Balls with trails and the board. Returns the highest speed.
        float Balls(Canvas c, float part, float h, bool red)
        {
            float fastest = 0; int shown = 0, slots = 0;
            foreach (var k in _world.Balls) if (k.Active) slots++;
            for (int i = 0; i < World.MaxBalls; i++)
            {
                var k = _world.Balls[i]; if (!k.Active) continue;
                var b = k.Now; var col = ColOf(b.By); var owner = ById(b.By);
                Vec at = k.Shown; if (!k.Held && k.Struck == null) at += Flight.Way(b, _world.Arena, out _) * part;
                at *= Rules.U;
                if (b.Mode == Mode.Fly && b.Stop == 0) _balls[i].Pass(at, b.Speed, col, Time.time);
                if (!red) _balls[i].Draw(c, at, b, col, owner != null && owner.Local, Time.time, part);
                // The number counts up during the stop and is there exactly when the ball flies off.
                float done = b.Stop > 0 ? 1 - (b.Stop - part) / Mathf.Max(1, b.StopTotal) : 0;
                _count[i] = b.Stop > 0 && b.Speed > _count[i] ? Mathf.Lerp(_count[i], b.Speed, done >= 0.97f ? 1 : Time.deltaTime * 60 / Mathf.Max(1, b.Stop)) : b.Speed;
                if (!_rising[i] && b.StopTotal >= 34 && b.Stop > 0 && b.Stop <= 30) { _rising[i] = true; _sounds.Play(Tone.Rise, 0.4f); }
                if (!red && !Help_) Scenery.Board(c, Scenery.BoardHeight(_drawnWidth), (long)Mathf.Round(_count[i]), done, col, Time.time, shown, slots);
                shown++;
                fastest = Mathf.Max(fastest, b.Speed);
            }
            if (slots == 0 && !red && !Help_) Scenery.Board(c, Scenery.BoardHeight(_drawnWidth), 0, 0, Col.Hex(0x6F7BC4), Time.time, 0, 1);
            return fastest;
        }

        void PlaceCamera(Camera cam, float w, float h, bool red)
        {
            float tan = Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2);
            Scenery.View(w, h, cam.aspect, out float view, out float middle);
            var at = new Vector3(0, middle, 0);
            if (red && !Plugin.FixedCamera)
            {
                // Three views of the frozen moment: the one who was struck, the one who hit, both.
                Vector3 v = _victim == null ? _finaleBall : _victim.Shown + Vector3.up * 1.1f, o = _winner == null ? v : _winner.Shown + Vector3.up * 1.1f;
                float t = FinaleTime / Finale.Throw;
                if (t < 0.36f) { at = v; view = 4.6f - t; } else if (t < 0.7f) { at = o; view = 5 - t; } else { at = (v + o) / 2; view = Mathf.Max(6, Mathf.Abs(v.x - o.x) + 4.5f, (Mathf.Abs(v.y - o.y) + 3.5f) * cam.aspect); }
            }
            _shake = Mathf.MoveTowards(_shake, 0, 1.1f * Time.deltaTime);
            at.x += _shake * (Mathf.PerlinNoise(Time.time * 28, 0) - 0.5f) * 2; at.y += _shake * (Mathf.PerlinNoise(0, Time.time * 28) - 0.5f) * 2;
            at.z = -view / 2 / (tan * cam.aspect);
            cam.transform.SetPositionAndRotation(at, Quaternion.identity);
        }

        /// The black bars of the last scene, in front of everything.
        void Over(Camera cam)
        {
            var c = _over.Canvas; c.Clear();
            float d = cam.nearClipPlane + 0.5f, hh = Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2) * d, hw = hh * cam.aspect; Vector3 p = cam.transform.position;
            bool any = false;
            if (Finale_ && FinaleTime < Finale.Length)
            {
                any = true; float k = Mathf.Clamp01(FinaleTime / 0.15f) * Mathf.Clamp01((Finale.Length - FinaleTime) / 0.3f) * hh * Finale.Bar;
                c.Box(p.x - hw * 1.1f, p.y - hh * 1.1f, p.x + hw * 1.1f, p.y - hh + k, p.z + d, Col.Black); c.Box(p.x - hw * 1.1f, p.y + hh - k, p.x + hw * 1.1f, p.y + hh * 1.1f, p.z + d, Col.Black);
            }
            if (any) _over.Show();
            _over.Alpha = any ? 1 : 0;
        }

        const float HelpSize = 5.2f;
        /// The buttons, in the first round only: before the start and for its first 4 s.
        bool Help_ => _round == 0 && !Finale_ && (_world.Running ? _world.Tick - _world.StartTick < 240 : Time.time - _started < 30);

        /// Does somebody at this machine play with a controller at the moment?
        bool Pad()
        {
            foreach (var m in _men) if (m.Local && m.Player != null && m.Player.GamePlayer.RewiredPlayer?.controllers.GetLastActiveController() is Rewired.Controller c && c.type == Rewired.ControllerType.Joystick) return true;
            return false;
        }

        /// The game writes name and points in the player's colour. Dark ones could hardly be read on this background. They get their old colour back at the end.
        void Lighten()
        {
            if (Time.time < _nextLighten || _lightenings >= 6 || _men.Count == 0) return;
            _nextLighten = Time.time + 1.5f; _lightenings++;
            var dark = new List<(Color From, Color To)>();
            foreach (var m in _men) if (m.Player != null) { var from = m.Player.GamePlayer.MOD_UIColor; if (!Near(from, m.Color)) dark.Add((from, m.Color)); }
            if (dark.Count == 0) return;
            foreach (var g in FindObjectsOfType<UnityEngine.UI.Graphic>())
                foreach (var (from, to) in dark)
                    if (Near(g.color, from)) { _lightened.Add((g, g.color)); g.color = new Color(to.r, to.g, to.b, g.color.a); break; }
        }
        static bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f;

        void Messages(Camera cam)
        {
            float half = Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2) * 10;                            // half the height of the picture at the texts
            if (_news != null)
            {
                // During the close-ups the words stand on the upper black bar and nearer than any figure, or a head would hide them.
                bool bars = Finale_ && FinaleTime < Finale.Length; float z = bars ? cam.nearClipPlane + 0.4f : 10, k = z / 10;
                _news.Move(new Vector3(0, half * (bars ? 1 - Finale.Bar / 2 : 0.62f) * k, z)); _news.Root.transform.localScale = Vector3.one * (bars ? 1.3f * k : k);
                if (Time.time > _newsUntil) _news.Set("", Color.white);
            }
            bool help = Help_;
            if (help && _help == null) _help = new HudText(cam.transform, "Hilfe", new Vector3(0, 0, 10), HelpSize);
            if (help)
            {
                float k = 10 / (-cam.transform.position.z - 0.8f);                                       // from the panel to the plane of the texts
                _help.Move(new Vector3(0, (Scenery.BoardHeight(_drawnWidth) - cam.transform.position.y) * k, 10));
                _help.Root.transform.localScale = Vector3.one * Mathf.Min(1, Scenery.PanelWidth(_drawnWidth) * k / 14.5f);      // narrower on a 4:3 screen
            }
            _help?.Set(help ? Pad() ? Texts.HelpPad : Texts.Help : "", Color.white);
            string why = "";
            if (_wrongVersion) why = Texts.OtherVersion;
            else if (Time.time - _started > PluginWarningAfter)
            {
                if (!_host && !_hostHasPlugin) why = Texts.HostWithout;
                if (_host)
                {
                    var missing = _men.Where(m => m.Player != null && !m.Player.IsOwner && Owner(m) != null && !_withPlugin.Contains(Owner(m).Value)).Select(m => m.Player.GamePlayer.Name).ToArray();
                    if (missing.Length > 0) why = Texts.Without(string.Join(", ", missing));
                }
            }
            if (_warning == null && why == "") return;
            if (_warning == null) _warning = new HudText(cam.transform, "Hinweis", new Vector3(0, half * 0.4f, 10), 5);
            _warning.Set(why, Color.yellow);
        }

        void Diagnose()
        {
            if (Time.time < _nextDiag) return;
            _nextDiag = Time.time + 1;
            var b = _world.Balls[0].Now;
            Plugin.Log.LogInfo($"DIAG {_controller.State} Runde {_round} Bild {_world.Tick} leben {_world.Alive} Ball {b.Mode} {b.Pos} Tempo {b.Speed:0} Stopp {b.Stop}, Korrekturen {_world.Corrections} (zuletzt {_world.LastCorrection:0}), abgelehnt {_world.Refused}, {1 / Mathf.Max(0.001f, Time.smoothDeltaTime):0} Bilder/s");
        }
    }
}
