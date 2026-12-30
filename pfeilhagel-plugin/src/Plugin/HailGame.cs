using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Pfeilhagel.Core;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.PostProcessing;
using ZP.Net;

namespace Pfeilhagel
{
    /// <summary>
    /// Lives on the minigame controller while one of our mods runs. Connects the core to the game: players, keys, messages, picture.
    /// The figures are the players of the game, but where they are and what they do comes from the core.
    /// </summary>
    sealed class HailGame : MonoBehaviour
    {
        const float SetupInterval = 1f, PluginWarningAfter = 6f, EndsAfter = 3.5f;
        const byte FromGuest = 0, FromHost = 1;              // first byte of every message, so nobody listens to the wrong side

        sealed class Seat
        {
            public SimpleModPlayer Player; public short Id; public Slot Slot; public PlayerAnimation Anim; public Puppet Puppet; public Bot Bot; public float Height; public int Base; public bool CanAct;
            public Renderer[] Skins; public float SkinsAt = -9; public readonly List<Mesh> Baked = new List<Mesh>(); public Vector3 Hidden;
            public readonly Controls Controls = new Controls();
            public bool Human => Player.IsOwner && !Player.GamePlayer.IsAI;
        }

        static readonly AccessTools.FieldRef<SimpleModController, Camera> Cam = AccessTools.FieldRefAccess<SimpleModController, Camera>("m_cam");
        static readonly AccessTools.FieldRef<CharacterBase, NavMeshAgent> Agent = AccessTools.FieldRefAccess<CharacterBase, NavMeshAgent>("agent");
        static readonly AccessTools.FieldRef<CharacterBase, PlayerAnimation> Anim = AccessTools.FieldRefAccess<CharacterBase, PlayerAnimation>("playerAnim");
        static readonly AccessTools.FieldRef<CharacterMover, Vector2> MovementAxis = AccessTools.FieldRefAccess<CharacterMover, Vector2>("movementAxis");
        static readonly AccessTools.FieldRef<MinigameController, UIMinigameTimer> GameClock = AccessTools.FieldRefAccess<MinigameController, UIMinigameTimer>("ui_timer");

        public static HailGame Current { get; private set; }

        SimpleModController _controller; Params _p; World _world; Show _show; Painter _painter; Texts _texts; Label _warning;
        readonly List<Seat> _seats = new List<Seat>(); readonly HashSet<ushort> _withPlugin = new HashSet<ushort>();
        bool _isHost, _wrongVersion, _clockHidden, _done, _left; float _acc, _started, _nextSetup, _nextDiag, _over = -1, _nextScore; int _sent, _received;

        public void Begin(SimpleModController controller, string modName)
        {
            _controller = controller; _isHost = NetSystem.IsServer; _started = Time.time; _texts = new Texts(German());
            NetBridge.EnsureRegistered(); Current = this; Camera.onPreCull += DrawDoubles; Sounds.Prepare();
            if (_isHost) Build(Plugin.ReadParams());
            Plugin.Log.LogInfo($"Pfeilhagel laeuft in \"{modName}\" als {(_isHost ? "Host" : "Mitspieler")}.");
        }

        static bool German()
        {
            string code = I2.Loc.LocalizationManager.CurrentLanguageCode;
            return string.IsNullOrEmpty(code) ? Application.systemLanguage == SystemLanguage.German : code.StartsWith("de");
        }

        void OnDestroy()
        {
            Camera.onPreCull -= DrawDoubles; if (Current == this) Current = null;
            _painter?.Destroy(); _warning?.Destroy(); foreach (var s in _seats) foreach (var m in s.Baked) Destroy(m);
            if (_filter != null) _filter.volumeLayer = _filterBefore;
        }

        PostProcessLayer _filter; LayerMask _filterBefore;

        /// The game makes all colours stronger. Ours are chosen as they are, so only the colour effects go, the smooth edges stay.
        void PlainColours(Camera cam)
        {
            var layer = cam.GetComponentInChildren<PostProcessLayer>(true); if (layer == null || layer == _filter) return;
            _filter = layer; _filterBefore = layer.volumeLayer; layer.volumeLayer = 0;
        }

        /// <summary>A new world. On the host for every game, on the others as soon as they know the host's values.</summary>
        void Build(Params p)
        {
            _p = p; _world = new World(_isHost, p, System.Environment.TickCount); _show = new Show(_world, _texts); if (_painter == null) _painter = new Painter(); _acc = 0; _over = -1; _done = _left = false;
            _world.Send = (d, reliable) => { _sent++; NetBridge.Send(_controller, reliable ? NetRPCDelivery.RELIABLE_ORDERED : NetRPCDelivery.UNRELIABLE_SEQUENCED, Sign(d)); };
            foreach (var s in _seats) Enter(s);
        }

        byte[] Sign(byte[] d) { var x = new byte[d.Length + 1]; x[0] = _isHost ? FromHost : FromGuest; System.Buffer.BlockCopy(d, 0, x, 1, d.Length); return x; }

        // ---------------------------------------------------------------- messages

        public void OnMessage(NetPlayer sender, byte[] signed)
        {
            if (signed == null || signed.Length < 2 || signed[0] != (_isHost ? FromGuest : FromHost)) return;
            var data = new byte[signed.Length - 1]; System.Buffer.BlockCopy(signed, 1, data, 0, data.Length); _received++;
            if (!Wire.ReadHeader(data, out var type, out byte version)) return;
            if (_isHost)
            {
                if (version != Wire.Version || sender == null) return;
                if (type == Msg.Hello) _withPlugin.Add(sender.UserID); else _world?.Receive(data, slot => _seats.Any(s => s.Slot == slot && s.Player != null && !s.Player.IsOwner && s.Player.GamePlayer.NetOwner == sender));
                return;
            }
            _wrongVersion = version != Wire.Version; if (_wrongVersion) return;
            if (type == Msg.Setup && Wire.TrySetup(data, out var p))
            {
                FindSeats(); if (_p == null || !_p.SameAs(p)) Build(p);
                NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Sign(Wire.Hello()));
            }
            else if (_world != null) { if (type == Msg.Event) FindSeats(); _world.Receive(data, slot => !slot.Mine); }
        }

        // ---------------------------------------------------------------- players

        void FindSeats()
        {
            for (int i = _seats.Count - 1; i >= 0; i--) if (_seats[i].Player == null) { _world?.Remove(_seats[i].Slot); _seats.RemoveAt(i); }
            var players = _controller.players; if (players == null || players.Count == _seats.Count) return;
            foreach (var x in players.OfType<SimpleModPlayer>().Where(x => x.GamePlayer != null && x.CharacterMover != null).OrderBy(x => x.GamePlayer.GlobalID))
            {
                if (_seats.Any(s => s.Player == x)) continue;
                var body = x.GetComponentInChildren<CharacterController>(true);
                var seat = new Seat { Player = x, Id = (short)x.GamePlayer.GlobalID, Anim = Anim(x), Hidden = x.transform.position, Height = body == null ? 0.9f : (Mathf.Max(body.height / 2, body.radius) - body.center.y) * body.transform.lossyScale.y };
                seat.Puppet = new Puppet(seat.Anim); _seats.Add(seat); if (_world != null) Enter(seat);
                Plugin.Log.LogInfo($"Figur fuer Spieler {seat.Id}, eigene {x.IsOwner}, Bot {x.GamePlayer.IsAI}, Hoehe {(body == null ? 0 : body.height * body.transform.lossyScale.y):0.00}, eigene Bewegungen {seat.Puppet.Usable}.");
            }
        }

        void Enter(Seat s)
        {
            s.Slot = _world.Add(s.Id, s.Player.IsOwner); s.Base = s.Player.Score; var c = s.Player.GamePlayer.MOD_UIColor; s.Bot = null;
            _show.People[s.Id] = new Person { Id = s.Id, Name = s.Player.GamePlayer.Name, Color = new Rgba(c.r, c.g, c.b), Own = s.Human };
        }

        /// <summary>Called by the game while it checks whether a player may act. True = we take over the buttons.</summary>
        public bool TakeControl(CharacterBase player, bool allowed) { foreach (var s in _seats) if (s.Player == player) { s.CanAct = allowed; return true; } return false; }
        public bool Knows(CharacterBase player) { foreach (var s in _seats) if (s.Player == player) return true; return false; }

        /// <summary>Instead of the game's movement. The game only learns how fast the figure is, for its animations here and on the other machines.</summary>
        public bool Drive(CharacterMover mover)
        {
            foreach (var s in _seats)
            {
                if (s.Player == null || s.Player.CharacterMover != mover) continue;
                bool on = s.Slot != null && s.Slot.Alive && _world.Phase >= World.Phases.Fight; Vec v = on ? s.Slot.A.Vel : new Vec();
                mover.Velocity = new Vector3(v.X, on && !s.Slot.A.Ground ? v.Y : 0, 0); mover.Grounded = !on || s.Slot.A.Ground; MovementAxis(mover) = new Vector2(s.Slot != null && s.Slot.A.Face < 0 ? -1 : 1, 0); return true;
            }
            return false;
        }

        Core.Input Read(Slot slot)
        {
            foreach (var s in _seats)
            {
                if (s.Slot != slot) continue;
                if (s.Human) return s.Controls.Take(); if (!_isHost || !Plugin.BotsPlay) return default;
                if (s.Bot == null) s.Bot = new Bot(Random.Range(0, 1 << 30), _p[P.BotSkill] >= 0 ? (int)_p[P.BotSkill] : Mathf.Clamp((int)s.Player.GamePlayer.Difficulty, 0, 2));
                return s.Bot.Think(_world, slot);
            }
            return default;
        }

        // ---------------------------------------------------------------- frame

        void Update()
        {
            FindSeats(); if (_world == null) return;
            foreach (var s in _seats)
            {
                var agent = Agent(s.Player); if (agent != null && agent.enabled) agent.enabled = false;             // the game's own bots would walk about
                var body = s.Player.Controller; if (body != null && body.enabled) body.enabled = false;
                if (_isHost && s.Player.IsOwner && !s.Slot.Mine) { s.Slot.Mine = true; s.Slot.Shots = 0x4000; Plugin.Log.LogInfo($"Figur {s.Id} spielt jetzt der Host."); }     // he has left
                if (!s.Human) continue;
                if (s.CanAct && s.Player.GamePlayer.RewiredPlayer != null) s.Controls.Read(s.Player.GamePlayer.RewiredPlayer); else { s.Controls.Clear(); s.Slot.A.Aim = false; }      // the menu must not cost an arrow
            }

            bool running = _controller.State == MinigameControllerState.Playing;
            // The mod may be set to several rounds. Everybody begins anew while the game puts its players back.
            if (_world.Phase == World.Phases.Over && (_controller.State == MinigameControllerState.RoundResetWait || _controller.State == MinigameControllerState.RoundStartWait)) Build(_isHost ? Plugin.ReadParams() : _p);
            if (_isHost) RunHost(running);
            // The game ends the round by itself as soon as its own clock is at zero. Ours decides when that is.
            if (!running) _clockHidden = false; else { _controller.TimeRemaining = _done ? 0 : 60; HideClock(); }

            for (_acc += Mathf.Min(Time.deltaTime, 0.1f); _acc >= Params.Tick; _acc -= Params.Tick) { _world.Step(Read); _show.Step(); }
            while (_show.Sounds.Count > 0) Sounds.Play(_show.Sounds.Dequeue());
            if (Plugin.Diagnose) Diagnose();
        }

        void RunHost(bool running)
        {
            if (_done) { if (!running) _left = true; else if (_left) Build(Plugin.ReadParams()); }                  // in case we never saw the pause between two rounds
            if (running && _world.Phase == World.Phases.Waiting && _seats.Count > 0) { SendSetup(); _world.Start(); Plugin.Log.LogInfo($"Los mit {_seats.Count} Spielern."); }
            if (_world.Phase == World.Phases.Over)
            {
                if (_over < 0) { _over = Time.time; Plugin.Log.LogInfo($"Schluss nach {_world.Round} Runden und {_world.Total / 60} s: " + string.Join(", ", _world.Slots.Select(s => $"{s.Id}: {s.Score}"))); }
                if (Time.time - _over > EndsAfter) _done = true;
            }
            if (_world.Phase != World.Phases.Waiting && Time.time >= _nextScore)
            {
                _nextScore = Time.time + 0.1f; foreach (var s in _seats) { short points = (short)(s.Base + s.Slot.Score); if (s.Player.Score != points) s.Player.Score = points; }
            }
            if (Time.time >= _nextSetup) SendSetup();
        }

        void SendSetup() { _nextSetup = Time.time + SetupInterval; NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Sign(Wire.Setup(_p))); }

        void HideClock() { if (_clockHidden) return; var clock = GameClock(_controller); if (clock == null) return; clock.Hide(); _clockHidden = true; }

        void Diagnose()
        {
            if (Time.time < _nextDiag) return; _nextDiag = Time.time + 1;
            Plugin.Log.LogInfo($"DIAG {(_isHost ? "Host" : "Gast")} {_world.Phase} Runde {_world.Round} {_world.Level.Name} Zeit {_world.Time / 60f:0.0} Bild {Time.unscaledDeltaTime * 1000:0} ms Teile {_show.Pieces.Count} gesendet {_sent} empfangen {_received} | "
                + string.Join(" ", _seats.Select(s => $"{s.Id}:{(s.Slot.Alive ? "" : "tot ")}{s.Slot.A.Pos} P{s.Slot.Quiver} {s.Slot.Score}")) + $" | Pfeile {_world.Arrows.Count}"); _sent = _received = 0;
        }

        // ---------------------------------------------------------------- picture

        void LateUpdate()
        {
            Warn(); if (_world == null) return;
            _show.Frame(Mathf.Clamp01(_acc / Params.Tick), Time.deltaTime); _painter.Draw(_show);
            foreach (var s in _seats) if (s.Player != null) s.Player.transform.SetPositionAndRotation(Visible(s, out var f) ? Painter.At(f.Shown) + Vector3.up * s.Height : s.Hidden, Quaternion.LookRotation(new Vector3(s.Slot.A.Face < 0 ? -1 : 1, 0, 0)));
            var cam = Cam(_controller); if (cam == null) return;
            PlainColours(cam); cam.orthographic = true; View.Of(cam.aspect, Plugin.BarShare, out float half, out float middle); cam.orthographicSize = half; cam.nearClipPlane = 0.1f; cam.farClipPlane = Mathf.Max(cam.farClipPlane, 100);
            cam.transform.SetPositionAndRotation(Painter.At(new Vec(Level.W / 2f, middle) + _show.Shake, -20), Quaternion.identity);
        }

        bool Visible(Seat s, out Figure f) { f = null; return _show != null && s.Slot != null && _show.Figures.TryGetValue(s.Id, out f) && f.Visible && _world.Phase != World.Phases.Waiting; }

        /// Called right after the game has animated a figure.
        public void Posture(PlayerAnimation anim)
        {
            if (_world == null) return;
            foreach (var s in _seats)
            {
                if (s.Anim != anim) continue;
                if (!s.Puppet.Usable || s.Player == null || s.Player.IsDead || !Visible(s, out var f)) { s.Puppet.Reset(); return; }
                float face = s.Slot.A.Face < 0 ? -1 : 1, feet = s.Player.transform.position.y - s.Height;
                if (!s.Slot.Alive) { s.Puppet.Apply(Poses.Fallen(f.DeadFor), 1, face, feet, false, true); return; }
                float weight = Poses.Get(s.Slot.A, Time.time * 60, f.Run, out var pose); s.Puppet.Apply(pose, weight, face, feet, s.Slot.A.Ground, false); return;
            }
        }

        /// <summary>A figure on the edge is seen on both sides. The second one is a copy of the moment, drawn once more.</summary>
        void DrawDoubles(Camera cam)
        {
            if (_world == null || cam != Cam(_controller)) return;
            foreach (var s in _seats)
            {
                if (s.Player == null || !Visible(s, out var f)) continue;
                float dx = f.Shown.X < 1.3f ? Level.W : f.Shown.X > Level.W - 1.3f ? -Level.W : 0, dy = f.Shown.Y < 0.6f ? Level.H : f.Shown.Y > Level.H - 2.6f ? -Level.H : 0; if (dx == 0 && dy == 0) continue;
                if (Time.time - s.SkinsAt > 1 || s.Skins.Any(r => r == null)) { s.SkinsAt = Time.time; s.Skins = s.Player.GetComponentsInChildren<Renderer>().Where(r => r is SkinnedMeshRenderer || r is MeshRenderer).ToArray(); }
                int n = 0; foreach (var r in s.Skins)
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue; Mesh mesh; Matrix4x4 at;
                    if (r is SkinnedMeshRenderer skin) { if (n == s.Baked.Count) s.Baked.Add(new Mesh()); mesh = s.Baked[n++]; skin.BakeMesh(mesh); at = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one); }
                    else { var filter = r.GetComponent<MeshFilter>(); if (filter == null || filter.sharedMesh == null) continue; mesh = filter.sharedMesh; at = r.transform.localToWorldMatrix; }
                    var looks = r.sharedMaterials;
                    for (int k = 0; k < 3; k++)
                    {
                        var by = new Vector3(k != 1 ? dx : 0, k != 0 ? dy : 0, 0); if (k == 0 && dx == 0 || k == 1 && dy == 0 || k == 2 && (dx == 0 || dy == 0)) continue;
                        for (int sub = 0; sub < mesh.subMeshCount; sub++) if (sub < looks.Length && looks[sub] != null) Graphics.DrawMesh(mesh, Matrix4x4.Translate(by) * at, looks[sub], r.gameObject.layer, cam, sub);
                    }
                }
            }
        }

        void Warn()
        {
            string why = ""; bool late = Time.time - _started > PluginWarningAfter;
            if (_wrongVersion) why = _texts.OtherVersion; else if (!_isHost && _world == null && late) why = _texts.HostWithout;
            else if (_isHost && late) { var names = _seats.Where(s => s.Player != null && !s.Player.IsOwner && s.Player.GamePlayer.NetOwner != null && !_withPlugin.Contains(s.Player.GamePlayer.NetOwner.UserID)).Select(s => s.Player.GamePlayer.Name).ToArray(); if (names.Length > 0) why = _texts.Without(string.Join(", ", names)); }
            var cam = Cam(_controller); if (why == "" || cam == null) { _warning?.Show(false); return; }
            if (_warning == null) _warning = new Label(cam.transform); _warning.Show(true);
            float half = cam.orthographic ? cam.orthographicSize : 10 * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2); _warning.Set(new Word { Text = why, Size = half * 0.07f }, new Vector3(0, half * 0.86f, 10), Color.yellow, 900);
        }
    }
}
