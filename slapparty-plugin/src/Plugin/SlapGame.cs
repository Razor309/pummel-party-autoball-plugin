using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using SlapParty.Core;
using UnityEngine;
using UnityEngine.AI;
using ZP.Net;

namespace SlapParty
{
    /// <summary>Lives on the minigame controller while a Slap Party 2 mod runs. Connects the computed fight (World) with the game:
    /// buttons in, figures, camera and texts out. Rounds, points and "last one standing" stay with the game.</summary>
    sealed class SlapGame : MonoBehaviour
    {
        const float SetupInterval = 1f, PluginWarningAfter = 6f;

        sealed class Man
        {
            public SimpleModPlayer Player;
            public CharacterMover Mover;
            public Slot Slot;
            public Controls Controls = new Controls();
            public Bot Bot;
            public FighterLook Look;
            public Color Color;
            public float Height;              // of the player object above the feet; the game uses the middle of the body
            public bool CanAct, WasDead;
            public float Stacked;
            public Vector3 Shown;
            public St LastState;
            public byte LastAttack;
            public PlayerAnimation Anim;
            public Puppet Puppet;
        }

        static readonly AccessTools.FieldRef<CharacterMover, Vector2> MovementAxis = AccessTools.FieldRefAccess<CharacterMover, Vector2>("movementAxis");
        static readonly AccessTools.FieldRef<CharacterBase, NavMeshAgent> Agent = AccessTools.FieldRefAccess<CharacterBase, NavMeshAgent>("agent");
        static readonly AccessTools.FieldRef<CharacterBase, PlayerAnimation> Anim = AccessTools.FieldRefAccess<CharacterBase, PlayerAnimation>("playerAnim");
        static readonly AccessTools.FieldRef<SimpleModController, Camera> Cam = AccessTools.FieldRefAccess<SimpleModController, Camera>("m_cam");

        public static SlapGame Current { get; private set; }

        SimpleModController _controller;
        World _world;
        bool _host, _wrongVersion, _hostHasPlugin, _roundOver;
        readonly List<Man> _men = new List<Man>();
        readonly HashSet<ushort> _withPlugin = new HashSet<ushort>();
        Transform _root;
        float _time, _nextSetup, _started, _nextDiag, _width = 24f;
        Vector2 _centre = new Vector2(0, 3);
        HudText _warning;
        Fx _fx;
        float _shake;
        TestScript _test;
        float _nextTestLook;
        System.DateTime _testRead;

        public void Begin(SimpleModController controller, string modName)
        {
            _controller = controller;
            _host = NetSystem.IsServer;
            _started = Time.time;
            NetBridge.EnsureRegistered();
            _root = new GameObject("Slap Party").transform;
            _fx = new Fx(_root);
            _world = new World(_host) { Fighting = false };
            _world.Send = (data, reliable) => NetBridge.Send(_controller, reliable ? NetRPCDelivery.RELIABLE_ORDERED : NetRPCDelivery.UNRELIABLE_SEQUENCED, data);
            Current = this;
            Plugin.Log.LogInfo($"Slap Party laeuft in \"{modName}\" als {(_host ? "Host" : "Mitspieler")}.");
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            _fx?.Destroy();
            if (_root != null) Destroy(_root.gameObject);
            if (_warning != null) Destroy(_warning.Root);
        }

        // ---------------------------------------------------------------- messages

        public void OnMessage(NetPlayer sender, byte[] data)
        {
            if (!Wire.ReadHeader(data, out var type, out byte version)) return;
            if (type == Msg.Setup || type == Msg.Hello)
            {
                bool same = version == Wire.Version;
                if (_host && type == Msg.Hello && same && sender != null) _withPlugin.Add(sender.UserID);
                if (!_host && type == Msg.Setup)
                {
                    _wrongVersion = !same; _hostHasPlugin = true;
                    if (same) NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Wire.Hello());
                }
                return;
            }
            _world.Receive(data, slot => sender != null && _men.Any(m => m.Slot == slot && m.Player != null && m.Player.GamePlayer.NetOwner != null && m.Player.GamePlayer.NetOwner.UserID == sender.UserID));
        }

        // ---------------------------------------------------------------- frame

        void Update()
        {
            FindMen();
            if (_host && Time.time >= _nextSetup) { _nextSetup = Time.time + SetupInterval; NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Wire.Setup()); }

            bool playing = _controller.State == MinigameControllerState.Playing;
            if (_world.Fighting && !playing) _roundOver = true;
            _world.Fighting = playing;
            if (_host) NewRound();

            foreach (var m in _men)
                if (m.Slot.Mine && !m.Player.GamePlayer.IsAI)
                {
                    if (m.CanAct && m.Player.GamePlayer.RewiredPlayer != null) m.Controls.Read(m.Player.GamePlayer.RewiredPlayer); else m.Controls.Clear();
                }

            _time = Mathf.Min(_time + Time.deltaTime, 0.1f);           // after a hang the fight does not race to catch up
            while (_time >= Rules.Tick) { _time -= Rules.Tick; _world.Step(ReadInput); }
            while (_world.Events.Count > 0) OnEvent(_world.Events.Dequeue());
            // The game refuses an elimination for a moment after a respawn. Then ask again, otherwise nobody would be out.
            if (playing) foreach (var m in _men) if (!m.Slot.Alive && !m.Player.IsDead && m.Player.IsOwner) m.Player.KillPlayer(null);
            if (Plugin.Diagnose) Diagnose();
            if (Plugin.TestMode) LookForTest();
        }

        /// A new or changed file starts a new test.
        void LookForTest()
        {
            if (Time.unscaledTime < _nextTestLook) return;
            _nextTestLook = Time.unscaledTime + 0.5f;
            string file = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "slapparty-test.txt");
            if (!System.IO.File.Exists(file) || System.IO.File.GetLastWriteTimeUtc(file) == _testRead) return;
            _testRead = System.IO.File.GetLastWriteTimeUtc(file);
            _test = new TestScript(System.IO.File.ReadAllText(file), t => Plugin.Log.LogInfo(t));
            Plugin.Log.LogInfo($"TEST beginnt, Spiel im Vordergrund: {Application.isFocused}");
        }

        Core.Input ReadInput(Slot s)
        {
            if (_test != null && !_test.Done && _host && _men.Count > 1)   // without a running test everybody plays as usual
            {
                Man me = _men[0], foe = _men[1];
                if (s == me.Slot)
                {
                    if (!_world.Fighting) return new Core.Input();
                    _test.Advance(_world, me.Slot, foe.Slot);
                    if (me.CanAct) me.Controls.Read(null, _test); else me.Controls.Clear();
                    return me.Controls.Take();
                }
                if (_test.Foe != "bot") return new Core.Input { Held = _test.Foe == "schild" ? Btn.Shield : Btn.None };
            }
            foreach (var m in _men)
                if (m.Slot == s) return m.Bot == null ? m.Controls.Take() : Plugin.BotsPlay ? m.Bot.Think(_world, s) : new Core.Input();
            return new Core.Input();
        }

        /// The game brings the players back between rounds. Everyone starts again with 0 percent then.
        void NewRound()
        {
            for (int i = 0; i < _men.Count; i++)
            {
                var m = _men[i];
                if (m.Player.IsDead) { m.WasDead = true; continue; }
                var state = _controller.State;
                bool again = _roundOver && (state == MinigameControllerState.RoundStartWait || state == MinigameControllerState.Countdown || state == MinigameControllerState.StartPlay || state == MinigameControllerState.Playing);
                if (!again && !(m.WasDead && !m.Slot.Alive)) continue;
                m.WasDead = false;
                Vec at = _world.Stage.Spawn(i, _men.Count);
                _world.Spawn(m.Slot, at, at.X <= 0 ? 1 : -1);
                if (again && i == _men.Count - 1) _roundOver = false;
            }
            if (_roundOver && _controller.State == MinigameControllerState.Playing) _roundOver = false;
        }

        void OnEvent(Happened e)
        {
            var at = new Vector3(e.Pos.X, e.Pos.Y + Rules.KH * 0.6f, -0.8f);
            var victim = _men.FirstOrDefault(m => m.Slot == e.Victim);
            switch (e.Kind)
            {
                case ResultKind.Hit:
                    bool hard = e.Strength > 17;
                    if (hard) Sounds.Hard(); else Sounds.Slap(Mathf.Clamp01(e.Strength / 17));
                    Vec fly = e.Victim == null ? new Vec() : e.Victim.F.Launch;
                    float power = Mathf.Clamp01(e.Strength / 24);
                    _fx.Hit(at, new Vector2(fly.X, fly.Y), power, ColorOf(e.By));
                    if (hard) Shake(0.1f + 0.2f * power);
                    if (victim != null && !victim.Puppet.Usable) victim.Anim?.FireHitTrigger();
                    break;
                case ResultKind.Block: Sounds.Block(); _fx.Block(at, ColorOf(e.Victim)); break;
                case ResultKind.Hold: Sounds.Grab(); break;
                case ResultKind.Out:
                    Sounds.Out();
                    _fx.Out(InPicture(e.Pos), ColorOf(e.Victim));
                    Shake(0.45f);
                    // Like the game's own death zones: the machine of the player says so, the game does the rest.
                    if (victim != null && victim.Player.IsOwner && !victim.Player.IsDead) victim.Player.KillPlayer(null);
                    break;
            }
        }

        Color ColorOf(Slot s) { foreach (var m in _men) if (m.Slot == s) return m.Color; return Color.white; }
        void Shake(float strength) => _shake = Mathf.Max(_shake, strength);

        /// Whoever flies out is outside the picture. The effect belongs to the edge of what the camera shows.
        Vector3 InPicture(Vec p)
        {
            var cam = Cam(_controller);
            float w = _width / 2 - 0.5f, h = cam == null ? 6 : _width / cam.aspect / 2 - 0.5f;
            return new Vector3(Mathf.Clamp(p.X, _centre.x - w, _centre.x + w), Mathf.Clamp(p.Y, _centre.y - h, _centre.y + h), -0.8f);
        }

        // ---------------------------------------------------------------- players

        void FindMen()
        {
            _men.RemoveAll(m =>
            {
                if (m.Player != null) return false;
                m.Look.Destroy(); _world.Remove(m.Slot);
                return true;
            });
            var players = _controller.players;
            if (players == null || players.Count == _men.Count) return;
            // Sorted by player number, so every machine comes to the same places.
            var all = players.OfType<SimpleModPlayer>().Where(x => x.GamePlayer != null && x.CharacterMover != null).OrderBy(x => x.GamePlayer.GlobalID).ToList();
            for (int i = 0; i < all.Count; i++)
            {
                var p = all[i];
                if (_men.Any(m => m.Player == p)) continue;
                Vec at = _world.Stage.Spawn(i, all.Count);
                var body = p.GetComponentInChildren<CharacterController>(true);
                var m2 = new Man
                {
                    Player = p, Mover = p.CharacterMover, Anim = Anim(p), Shown = new Vector3(at.X, at.Y, 0),
                    Slot = _world.Add(p.GamePlayer.GlobalID, p.IsOwner, at, at.X <= 0 ? 1 : -1),
                    Bot = p.GamePlayer.IsAI ? new Bot(p.GamePlayer.GlobalID) : null,
                    Look = new FighterLook(_root, p.GamePlayer.MOD_UIColor, _fx), Color = p.GamePlayer.MOD_UIColor,
                    Height = body == null ? 0.9f : (Mathf.Max(body.height / 2, body.radius) - body.center.y) * body.transform.lossyScale.y,
                };
                m2.Puppet = new Puppet(m2.Anim);
                _men.Add(m2);
                float tall = body == null ? 0 : body.height * body.transform.lossyScale.y;
                Plugin.Log.LogInfo($"Figur fuer Spieler {m2.Slot.Id}: {Character.IttleDew.Name}, eigene {m2.Slot.Mine}, Bot {m2.Bot != null}, Hoehe im Spiel {tall:0.00} (gerechnet mit {Rules.KH:0.00}), eigene Bewegungen {m2.Puppet.Usable}.");
            }
            _men.Sort((a, b) => a.Slot.Id.CompareTo(b.Slot.Id));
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
                if (!m.Slot.Mine) return false;
                Vec v = m.Slot.F.Vel + m.Slot.F.Launch;
                mover.Velocity = new Vector3(v.X, v.Y, 0);
                mover.Grounded = m.Slot.F.Grounded;
                MovementAxis(mover) = new Vector2(m.Slot.F.Facing, 0);
                PlaceBody(m);
                return true;
            }
            return false;
        }

        void PlaceBody(Man m)
        {
            if (m.Player.IsDead) return;
            var agent = Agent(m.Player);
            if (agent != null && agent.enabled) agent.enabled = false;
            var body = m.Player.Controller;
            if (body != null && body.enabled) body.enabled = false;    // figures pass through each other, and nothing pushes them
            m.Player.transform.SetPositionAndRotation(m.Shown + Vector3.up * m.Height, Quaternion.LookRotation(new Vector3(m.Slot.F.Facing, 0, 0)));
        }

        // ---------------------------------------------------------------- picture

        void LateUpdate()
        {
            foreach (var m in _men)
            {
                if (m.Player == null) continue;
                if (m.Player.IsDead || !m.Slot.Alive) { m.Look.Hide(); continue; }
                var f = m.Slot.F;
                var want = new Vector3(f.Pos.X, f.Pos.Y, 0);
                if (m.Slot.Mine) { Vec v = f.Freeze > 0 ? new Vec() : f.Vel + f.Launch; want += new Vector3(v.X, f.Grounded ? 0 : v.Y, 0) * _time; }   // between two steps
                bool jump = (want - m.Shown).magnitude > 4;
                m.Shown = m.Slot.Mine || jump ? want : Vector3.Lerp(m.Shown, want, 1 - Mathf.Exp(-25 * Time.deltaTime));
                PlaceBody(m);
                if (f.Freeze > 0 && f.State == St.Stun) m.Player.transform.position += Vector3.right * Mathf.Sin(Time.time * 90) * 0.06f;
                m.Stacked = Lift(m);
                m.Look.Show(m.Shown, m.Slot, m.Stacked);
                Animate(m);
            }
            PlaceCamera();
            _fx.Flush(Time.deltaTime);
            Warn();
        }

        /// Numbers of fighters standing close together are stacked, the one with the higher number of the player on top.
        float Lift(Man m)
        {
            float top = m.Shown.y;
            foreach (var o in _men)
            {
                if (o == m) return top - m.Shown.y;
                if (!o.Slot.Alive || o.Player == null || o.Player.IsDead || Mathf.Abs(o.Shown.x - m.Shown.x) > 1.4f) continue;
                float other = o.Shown.y + o.Stacked;
                if (Mathf.Abs(other - top) < 0.62f) top = other + 0.62f;
            }
            return top - m.Shown.y;
        }

        /// Called right after the game has animated a figure.
        public void Posture(PlayerAnimation anim)
        {
            foreach (var m in _men)
                if (m.Anim == anim)
                {
                    if (m.Puppet.Usable && m.Player != null && !m.Player.IsDead && m.Slot.Alive) m.Puppet.Apply(m.Slot.F, m.Slot.Char, m.Slot.Mine ? _time / Rules.Tick : 0, m.Shown.y);
                    return;
                }
        }

        static void Animate(Man m)
        {
            var f = m.Slot.F;
            if (m.Anim == null) return;
            bool begins = f.State != m.LastState || f.Attack != m.LastAttack;
            m.LastState = f.State; m.LastAttack = f.Attack;
            m.Anim.Stunned = f.State == St.Dizzy;
            if (begins && f.State == St.Attack && f.Move < MoveId.Pummel) Sounds.Swing(f.Move >= MoveId.SideStrong);
            if (m.Puppet.Usable) return;
            m.Anim.Crouching = f.State == St.Down || f.State == St.Spot;
            if (!begins) return;
            if (f.State == St.Grab) m.Anim.FireThrowObjectTrigger();
            if (f.State != St.Attack) return;
            if (f.Move >= MoveId.SideStrong && f.Move <= MoveId.AirStrong) m.Anim.FireMeleeSwingTrigger(); else m.Anim.FirePunchTrigger(false);
        }

        void PlaceCamera()
        {
            var cam = Cam(_controller);
            if (cam == null) return;
            _world.View(cam.aspect, out Vec centre, out float width);
            float t = 1 - Mathf.Exp(-5 * Time.deltaTime);
            _centre = Vector2.Lerp(_centre, new Vector2(centre.X, centre.Y), t);
            _width = Mathf.Lerp(_width, width, t);
            float distance = _width / 2 / (Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2) * cam.aspect);
            _shake = Mathf.MoveTowards(_shake, 0, 1.3f * Time.deltaTime);
            float sx = _shake * (Mathf.PerlinNoise(Time.time * 28, 0) - 0.5f) * 2, sy = _shake * (Mathf.PerlinNoise(0, Time.time * 28) - 0.5f) * 2;
            cam.transform.SetPositionAndRotation(new Vector3(_centre.x + sx, _centre.y + sy - _width / cam.aspect * 0.08f, -distance), Quaternion.identity);
        }

        void Warn()
        {
            string why = "";
            if (_wrongVersion) why = "Slap Party: Der Host hat eine andere Plugin-Version.";
            else if (Time.time - _started > PluginWarningAfter)
            {
                if (!_host && !_hostHasPlugin) why = "Slap Party: Der Host hat das Plugin nicht.";
                if (_host)
                {
                    var missing = _men.Where(m => m.Player != null && !m.Player.IsOwner && m.Player.GamePlayer.NetOwner != null && !_withPlugin.Contains(m.Player.GamePlayer.NetOwner.UserID)).Select(m => m.Player.GamePlayer.Name).ToArray();
                    if (missing.Length > 0) why = "Ohne Slap-Party-Plugin: " + string.Join(", ", missing);
                }
            }
            var cam = Cam(_controller);
            if (_warning == null && (why == "" || cam == null)) return;
            if (_warning == null) _warning = new HudText(cam.transform, "Hinweis", new Vector3(0, 2.5f, 10), 5);
            _warning.Set(why, Color.yellow);
        }

        void Diagnose()
        {
            if (Time.time < _nextDiag) return;
            _nextDiag = Time.time + 0.1f;
            foreach (var m in _men)
                if (m.Slot.Mine && m.Bot == null)
                    Plugin.Log.LogInfo($"DIAG {_controller.State} darf={m.CanAct} stick={m.Slot.Last.Stick} tasten={m.Slot.Last.Held} {m.Slot.F.State} {m.Slot.F.Move} bild={m.Slot.F.Frame} pos={m.Slot.F.Pos} schild={m.Slot.F.Shield:0} prozent={m.Slot.F.Percent:0}");
        }
    }
}
