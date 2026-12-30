using System.Collections.Generic;
using System.Linq;
using Farbflucht.Core;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.PostProcessing;
using ZP.Net;

namespace Farbflucht
{
    /// <summary>Lives on the minigame controller while our mod runs. Connects the computed race with the game: keys in, figures, camera,
    /// texts and points out. The game sees a single round, our four rounds happen inside of it.
    /// The host has the race itself, everybody else a copy (Guest) that computes only the figures of that machine.</summary>
    sealed class RaceGame : MonoBehaviour
    {
        const float LeaveAfter = 0.5f;               // from the end of the last result to the end of the game
        const float SetupInterval = 1, PluginWarningAfter = 6;
        const int SendEvery = 2;                     // steps
        const byte FromGuest = 0, FromHost = 1;      // first byte of every message, so nobody listens to the wrong side

        sealed class Man
        {
            public SimpleModPlayer Player;
            public CharacterMover Mover;
            public PlayerAnimation Anim;
            public Puppet Puppet;
            public byte SlapNo, HitNo;               // the last ones shown
            public Slap Blow; public float SlapAt = -9, HitAt = -9;
            public int Id;
            public string Name;
            public Color Color;
            public float Height;                     // of the player object above the feet; the game uses the middle of the body
            public bool CanAct, WasAlive;
            public readonly Controls Controls = new Controls();
            public Falls Falls;                      // null until he plays at this machine
            public Vector2 Before, Now, Off;         // Off: what is left of the last correction by a message
            public float Facing = 1;
            public bool Human => Player != null && Player.IsOwner && !Player.GamePlayer.IsAI;
        }

        static readonly AccessTools.FieldRef<CharacterMover, Vector2> MovementAxis = AccessTools.FieldRefAccess<CharacterMover, Vector2>("movementAxis");
        static readonly AccessTools.FieldRef<CharacterBase, NavMeshAgent> Agent = AccessTools.FieldRefAccess<CharacterBase, NavMeshAgent>("agent");
        static readonly AccessTools.FieldRef<CharacterBase, PlayerAnimation> Anim = AccessTools.FieldRefAccess<CharacterBase, PlayerAnimation>("playerAnim");
        static readonly AccessTools.FieldRef<SimpleModController, Camera> Cam = AccessTools.FieldRefAccess<SimpleModController, Camera>("m_cam");
        static readonly AccessTools.FieldRef<MinigameController, UIMinigameTimer> GameClock = AccessTools.FieldRefAccess<MinigameController, UIMinigameTimer>("ui_timer");

        public static RaceGame Current { get; private set; }

        SimpleModController _controller;
        Race _race;                                  // host only, null until the players are there
        Guest _guest;                                // everybody else, null until the host has told his values
        IRace _view;                                 // whichever of the two there is
        short[] _ids = new short[0];
        readonly HashSet<ushort> _withPlugin = new HashSet<ushort>();
        readonly Snap _snap = new Snap(); readonly List<Report> _reports = new List<Report>();
        static byte _game; ushort _seq; int _step, _missing, _sent, _received; float _began, _nextSetup; bool _wrongVersion;
        readonly List<Man> _men = new List<Man>();   // same order as in the race
        Keys[] _keys = new Keys[0];
        Scene _scene; Cues _cues; Sounds _sounds;
        bool _host, _started, _clockHidden, _done, _left;
        float _acc, _over = -1, _nextDiag, _slowest, _shaken = -9;
        double _leftBefore, _leftNow;
        Phase _phase; int _round;
        PostProcessLayer _filter; LayerMask _filterBefore;

        public void Begin(SimpleModController controller, string modName)
        {
            _controller = controller; _host = NetSystem.IsServer; _began = Time.time; NetBridge.EnsureRegistered(); Current = this;
            if (!_host) Plugin.ReadParams();                             // only for the language, the values come from the host
            _sounds = new Sounds(transform);
            Plugin.Log.LogInfo($"Farbflucht laeuft in \"{modName}\" als {(_host ? "Host" : "Mitspieler")}.");
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            _scene?.Destroy();
            if (_filter != null) _filter.volumeLayer = _filterBefore;
        }

        // ---------------------------------------------------------------- players

        void FindMen()
        {
            var players = _controller.players;
            if (players == null) return;
            if (_started)
            {
                for (int i = 0; i < _men.Count; i++)
                {
                    var m = _men[i];
                    if (m.Player == null) { if (m.Id >= 0) { m.Id = -1; _race.Leave(i); Plugin.Log.LogInfo($"{m.Name} ist gegangen, der Platz bleibt leer."); } }
                    else if (_race.IsRemote(i) && m.Player.IsOwner) { _race.TakeOver(i); Plugin.Log.LogInfo($"{m.Name} ist gegangen, die Figur spielt jetzt der Host."); }
                }
                return;
            }
            var all = Ready().OrderBy(x => x.GamePlayer.GlobalID).Take(Track.Boxes).ToList();
            if (all.Count == 0 || all.Count == _men.Count && all.Zip(_men, (a, b) => a == b.Player).All(x => x)) return;
            _men.Clear();
            foreach (var p in all) _men.Add(NewMan(p));
            Prepare();
        }

        IEnumerable<SimpleModPlayer> Ready() => _controller.players.OfType<SimpleModPlayer>().Where(x => x.GamePlayer != null && x.CharacterMover != null);

        static Man NewMan(SimpleModPlayer p)
        {
            var body = p.GetComponentInChildren<CharacterController>(true);
            var anim = Anim(p);
            return new Man
            {
                Player = p, Mover = p.CharacterMover, Anim = anim, Puppet = new Puppet(anim), Id = p.GamePlayer.GlobalID, Name = p.GamePlayer.Name, Color = p.GamePlayer.MOD_UIColor,
                Height = body == null ? 0.9f : (Mathf.Max(body.height / 2, body.radius) - body.center.y) * body.transform.lossyScale.y,
            };
        }

        void Prepare()
        {
            _men.RemoveAll(m => m.Player == null);
            if (_men.Count == 0) { _scene?.Destroy(); _scene = null; _view = _race = null; _started = _done = false; return; }
            var par = Plugin.ReadParams(); var sim = new Sim(Track.Stadtrand(), par);
            _view = _race = new Race(sim, _men.Count, _men.Select(m => m.Player.IsOwner && m.Player.GamePlayer.IsAI && Plugin.BotsPlay).ToArray(), Random.Range(0, 1 << 20), _men.Select(m => !m.Player.IsOwner).ToArray());
            _ids = _men.Select(m => (short)m.Id).ToArray(); _game++; _nextSetup = 0;
            _keys = new Keys[_men.Count];
            Fresh(sim.Track);
        }

        void Paint(Track track)
        {
            _scene?.Destroy(); _scene = new Scene(track, _men.Select(m => m.Color).ToArray(), _men.Select(m => m.Name).ToArray(), _men.Select(m => Plugin.BotNames || m.Player != null && !m.Player.GamePlayer.IsAI).ToArray());
        }

        /// <summary>Everything for the picture anew, for a game that has not begun yet.</summary>
        void Fresh(Track track)
        {
            Paint(track); _cues = new Cues(_men.Count);
            _acc = 0; _over = -1; _done = _left = _started = false; _round = 0; _phase = Phase.Countdown;
            Remember(); Remember();
        }

        // ---------------------------------------------------------------- messages

        void Send(byte[] d, bool reliable)
        {
            var x = new byte[d.Length + 1]; x[0] = _host ? FromHost : FromGuest; System.Buffer.BlockCopy(d, 0, x, 1, d.Length); _sent++;
            NetBridge.Send(_controller, reliable ? NetRPCDelivery.RELIABLE_ORDERED : NetRPCDelivery.UNRELIABLE_SEQUENCED, x);
        }

        public void OnMessage(NetPlayer sender, byte[] signed)
        {
            if (signed == null || signed.Length < 2 || signed[0] != (_host ? FromGuest : FromHost)) return;
            var data = new byte[signed.Length - 1]; System.Buffer.BlockCopy(signed, 1, data, 0, data.Length); _received++;
            if (!Wire.ReadHeader(data, out var type, out byte version)) return;
            if (_host)
            {
                if (version != Wire.Version || sender == null) return;
                if (type == Msg.Hello) { if (_withPlugin.Add(sender.UserID)) Plugin.Log.LogInfo($"Mitspieler {sender.UserID} hat das Plugin."); }
                else if (_race != null && type == Msg.Reports && Wire.TryReports(data, out byte game, out int round, _reports) && game == _game)
                    foreach (var r in _reports)
                    {
                        // Nobody may speak for others.
                        int i = System.Array.IndexOf(_ids, r.Id); var p = i < 0 ? null : _men[i].Player;
                        if (p != null && !p.IsOwner && p.GamePlayer.NetOwner == sender) _race.Hear(i, round, r);
                    }
                return;
            }
            _wrongVersion = version != Wire.Version; if (_wrongVersion) return;
            if (type == Msg.Setup && Wire.TrySetup(data, out byte g, out var par, out var ids)) { Join(g, par, ids); Send(Wire.Hello(), true); }
            else if (type == Msg.Snapshot && _guest != null && Wire.TrySnapshot(data, _snap)) _guest.Hear(_snap);
        }

        /// <summary>The host has told values and order of the players. He repeats that every second.</summary>
        void Join(byte game, Params par, short[] ids)
        {
            if (_controller.players == null) return;
            if (_guest != null && _guest.Game == game) { Complete(); return; }
            var men = ids.Select(id => { var p = Ready().FirstOrDefault(x => x.GamePlayer.GlobalID == id); return p == null ? new Man { Id = id, Name = "", Color = Color.grey } : NewMan(p); }).ToList();
            if (men.Any(m => m.Player == null) && ++_missing <= 3) return;      // the game may still be creating them
            _missing = 0; _men.Clear(); _men.AddRange(men); _ids = ids;
            _view = _guest = new Guest(Track.Stadtrand(), par, game, ids, men.Select(m => m.Human).ToArray());
            Fresh(_guest.Sim.Track);
            Plugin.Log.LogInfo($"Werte vom Host: {ids.Length} Figuren, davon {men.Count(m => m.Human)} an diesem Rechner.");
        }

        /// <summary>A figure that the game of this machine had not created yet when the race was set up. Without this nobody could ever move it.</summary>
        void Complete()
        {
            bool any = false;
            for (int i = 0; i < _men.Count; i++)
            {
                if (_men[i].Mover is object) continue;                        // has been there; if it is gone now, the player has left
                var p = Ready().FirstOrDefault(x => x.GamePlayer.GlobalID == _men[i].Id); if (p == null) continue;
                var old = _men[i]; var m = _men[i] = NewMan(p); any = true;
                m.Before = old.Before; m.Now = old.Now; m.Facing = old.Facing; m.WasAlive = old.WasAlive; m.SlapNo = old.SlapNo; m.HitNo = old.HitNo;
                Plugin.Log.LogInfo($"{m.Name} ist nachgekommen.");
            }
            if (any) Paint(_guest.Sim.Track);
        }

        /// <summary>Called by the game while it checks whether a player may act. True = we take over the buttons.</summary>
        public bool TakeControl(CharacterBase player, bool allowed)
        {
            foreach (var m in _men) if (m.Player == player) { m.CanAct = allowed; return true; }
            return false;
        }

        /// <summary>Replaces the game's movement. Its own animations for standing, running and jumping follow from these values.</summary>
        public bool Drive(CharacterMover mover)
        {
            for (int i = 0; i < _men.Count; i++)
            {
                var m = _men[i];
                if (m.Mover != mover) continue;
                var r = _view.Runners[i]; bool moves = r.Alive && _view.Phase == Phase.Running;
                mover.Velocity = moves ? new Vector3((float)r.Vx, r.Grounded ? 0 : (float)r.Vy, 0) : Vector3.zero;
                mover.Grounded = r.Grounded;
                MovementAxis(mover) = moves && Mathf.Abs((float)r.Vx) > 0.5f ? new Vector2(m.Facing, 0) : Vector2.zero;
                Place(i);
                return true;
            }
            return false;
        }

        float Part => Mathf.Clamp01(_acc / (float)Sim.Dt);
        float Left => Mathf.Lerp((float)_leftBefore, (float)_leftNow, Part);

        void Place(int i)
        {
            var m = _men[i];
            if (m.Player == null) return;
            var agent = Agent(m.Player); if (agent != null && agent.enabled) agent.enabled = false;
            var body = m.Player.Controller; if (body != null && body.enabled) body.enabled = false;      // nothing of the game pushes the figures
            // Whoever is out waits behind the camera. The game must not count anybody as dead, it knows only one round.
            Vector3 at = _view.Runners[i].Alive ? (Vector3)Vector2.Lerp(m.Before, m.Now, Part) : new Vector3(Left, 0, -60);
            m.Player.transform.SetPositionAndRotation(at + Vector3.up * m.Height, Quaternion.LookRotation(new Vector3(m.Facing, 0, 0)));
        }

        // ---------------------------------------------------------------- frame

        void Update()
        {
            bool playing = _controller.State == MinigameControllerState.Playing; _sounds.Music(_view, playing && _started, Part);
            if (_host && _done) { if (!playing) _left = true; else if (_left) Prepare(); }        // the mod may be set to several rounds
            if (_host) FindMen();
            if (_host && _race != null && Time.time >= _nextSetup) { _nextSetup = Time.time + SetupInterval; Send(Wire.Setup(_game, _race.Sim.Par, _ids), true); }
            if (_view == null) return;

            for (int i = 0; i < _men.Count; i++)
            {
                var m = _men[i]; if (!m.Human) continue;
                if (_guest != null && !_guest.Owns(i)) _guest.Own(i);
                if (m.CanAct && m.Player.GamePlayer.RewiredPlayer != null) m.Controls.Read(m.Player.GamePlayer.RewiredPlayer); else m.Controls.Clear();
            }
            if (!playing) { _clockHidden = false; return; }
            if (!_started) { _started = true; _race?.Go(); Plugin.Log.LogInfo($"Rennen beginnt mit {_men.Count} Figuren, davon {_men.Count(m => m.Human)} Menschen."); }
            // The game would end the round as soon as its own clock is at zero. Ours decides when that is.
            _controller.TimeRemaining = _done ? 0 : 60; HideClock();

            _acc = Mathf.Min(_acc + Time.deltaTime, 0.1f);               // after a hang the race does not run to catch up
            for (; _acc >= Sim.Dt; _acc -= (float)Sim.Dt) Step();
            if (_race != null && _race.Phase == Phase.Over) { if (_over < 0) { _over = Time.time; Plugin.Log.LogInfo("Schluss: " + string.Join(", ", _men.Select((m, i) => $"{m.Name} {_race.Points[i]}"))); } if (Time.time - _over > LeaveAfter) _done = true; }
            if (Plugin.Diagnose) Diagnose();
        }

        void Step()
        {
            float t = Time.realtimeSinceStartup; bool send = ++_step % SendEvery == 0;
            if (_race != null)
            {
                for (int i = 0; i < _men.Count; i++) _keys[i] = _men[i].Human ? _men[i].Controls.Take() : new Keys();
                _race.Step(_keys);
                if (send) { _race.Fill(_snap, _game, ++_seq, _ids); Send(Wire.Snapshot(_snap), false); }
            }
            else
            {
                _guest.Step(i => _men[i].Controls.Take());
                if (send) { _guest.Report(_reports); if (_reports.Count > 0) Send(Wire.Reports(_guest.Game, _guest.Round, _reports), false); }
            }
            _slowest = Mathf.Max(_slowest, Time.realtimeSinceStartup - t);
            // Compared with the last step and not with a moment ago: a message may have come in between.
            _cues.Update(_view, i => _men[i].Human);
            foreach (var (tone, loud) in _cues.Heard) _sounds.Play(tone, loud);
            Watch();
            foreach (int i in _cues.Left) { _scene.Out(i, _men[i].Now, (float)_view.Left); if (_men[i].Human) _shaken = Time.time; }
            Remember();
            foreach (int i in _cues.Landed) _scene.Dust(i, _men[i].Now, true);
            foreach (int i in _cues.Leapt) _scene.Dust(i, _men[i].Now, false);
            if (_view.Phase == _phase) return;
            _phase = _view.Phase;
            if (_phase != Phase.Result) return;
            foreach (var m in _men.Where(m => m.Human && m.Falls != null)) Plugin.Log.LogInfo($"{m.Name}: {m.Falls.Taken} Balken unter den Fuessen verschwunden, davon {m.Falls.Unseen} ohne Vorwarnung (seit Spielbeginn).");
            if (_race == null) { Plugin.Log.LogInfo($"Runde {_view.Round}: {_view.Ending}, Sieger {(_view.Winner < 0 ? "-" : _men[_view.Winner].Name)}, Uhr um {_guest.Corrected} Schritte gestellt, laengste Pause ohne Nachricht {_guest.Gap * 1000 / 60} ms."); return; }
            if (_men.Where((m, i) => _race.IsRemote(i)).Any()) Plugin.Log.LogInfo("Laengste Pause ohne Nachricht: " + string.Join(", ", _men.Select((m, i) => (m, i)).Where(x => _race.IsRemote(x.i)).Select(x => $"{x.m.Name} {_race.Gap[x.i] * 1000 / 60} ms")));
            Plugin.Log.LogInfo($"Runde {_race.Round}: {_race.Ending} nach {_race.Time:0.0} s, Punkte {string.Join(" ", _race.RoundPoints)}, Weite {string.Join(" ", _race.Reach.Select(x => x.ToString("0")))}, Schlaege {string.Join(" ", _race.Runners.Select(r => r.SlapNo))}, davon getroffen {string.Join(" ", _race.Runners.Select(r => r.HitNo))}.");
            for (int i = 0; i < _men.Count; i++) if (_men[i].Player != null) _men[i].Player.Score += (short)_race.RoundPoints[i];
        }

        /// <summary>Writes down why somebody at this machine is out. The only way to check afterwards whether a bar vanished under him unseen.</summary>
        void Watch()
        {
            for (int i = 0; i < _men.Count; i++)
            {
                var m = _men[i]; if (!m.Human) continue;
                if (m.Falls == null) m.Falls = new Falls((_race?.Sim ?? _guest.Sim).Track, _view.Par);
                if (m.Falls.Look(_view, i, out var fall)) Plugin.Log.LogInfo($"{m.Name} raus, {fall}.");
            }
        }

        /// <summary>Takes over the places after a step. The picture is drawn between the last two, so it runs smoothly at any frame rate.</summary>
        void Remember()
        {
            bool cut = _view.Round != _round; _round = _view.Round;           // new round: everybody is simply there, nobody glides
            _leftBefore = cut ? _view.Left : _leftNow; _leftNow = _view.Left;
            for (int i = 0; i < _men.Count; i++)
            {
                var r = _view.Runners[i]; var m = _men[i]; _view.Seen(i, out double x, out double y); var now = new Vector2((float)x, (float)y);
                // Figures of other machines jump a little with every message that did not come as guessed. That is spread over some steps.
                bool other = _race != null ? _race.IsRemote(i) : !_guest.Owns(i);
                m.Off = cut || !other || !r.Alive || !m.WasAlive ? Vector2.zero : (m.Now + new Vector2((float)r.Vx, r.Grounded ? 0 : (float)r.Vy) * (float)Sim.Dt - now) * 0.6f;
                if (m.Off.sqrMagnitude > 9) m.Off = Vector2.zero;
                now += m.Off; m.WasAlive = r.Alive;
                m.Before = cut ? now : m.Now; m.Now = now;
                m.Facing = r.Face < 0 ? -1 : 1;
                Blows(i, r, cut);
            }
        }

        /// <summary>Shows slaps and hits that are new since the last step, whichever machine they happened on.</summary>
        void Blows(int i, in Runner r, bool cut)
        {
            var m = _men[i]; bool slaps = r.SlapNo != m.SlapNo, hit = r.HitNo != m.HitNo; m.SlapNo = r.SlapNo; m.HitNo = r.HitNo;
            if (cut) { m.SlapAt = m.HitAt = -9; return; }
            if (!r.Alive) return;
            if (slaps && r.Slap != Slap.None) { m.SlapAt = Time.time; m.Blow = r.Slap; _scene.Swing(i, r.Slap, r.Face); if (m.Anim != null && !m.Puppet.Usable) m.Anim.FirePunchTrigger(false); }
            if (hit) { m.HitAt = Time.time; _scene.Burst(i, m.Now); if (m.Human) _shaken = Time.time; if (m.Anim != null && !m.Puppet.Usable) m.Anim.FireHitTrigger(); }
        }

        /// <summary>Called right after the game has animated a figure.</summary>
        public void Posture(PlayerAnimation anim)
        {
            if (_view == null) return;
            for (int i = 0; i < _men.Count; i++)
            {
                var m = _men[i]; if (m.Anim != anim) continue;
                if (m.Player == null || !m.Puppet.Usable || !_view.Runners[i].Alive) return;
                var par = (_race?.Sim ?? _guest.Sim).Par; Pose p;
                float w = m.HitAt >= m.SlapAt ? Pose.Struck(Time.time - m.HitAt, (float)par[P.Daze], out p) : Pose.Strike(m.Blow, Time.time - m.SlapAt, (float)par[P.SlapTime], out p);
                m.Puppet.Apply(p, w, m.Facing, _view.Runners[i].Grounded);
                return;
            }
        }

        void HideClock()
        {
            if (_clockHidden) return;
            var clock = GameClock(_controller);
            if (clock == null) return;
            clock.Hide(); _clockHidden = true;
        }

        void Diagnose()
        {
            if (Time.time < _nextDiag) return;
            _nextDiag = Time.time + 1;
            Plugin.Log.LogInfo($"DIAG {(_host ? "Host" : "Gast")} {_view.Phase} Runde {_view.Round} Zeit {_view.Time:0.0} Bild ab {_view.Left:0.0}, gesendet {_sent}, empfangen {_received}, {Time.unscaledDeltaTime * 1000:0} ms je Bild, laengster Schritt {_slowest * 1000:0.0} ms; " + string.Join(" ", _view.Runners.Select(r => r.Alive ? $"({r.X:0.0} {r.Y:0.0})" : "raus")));
            _slowest = 0; _sent = _received = 0;
        }

        // ---------------------------------------------------------------- picture

        void LateUpdate()
        {
            var cam = Cam(_controller);
            if (cam == null) return;
            Scene.Notice(cam, Warning());
            if (_view == null || _scene == null) return;
            for (int i = 0; i < _men.Count; i++) Place(i);

            PlainColours(cam);
            // Our camera always fills the whole picture of the game, so shares of its height are enough. Camera.rect is not to be trusted in the editor.
            Layout.View(cam.aspect, (_race?.Sim ?? _guest.Sim).Par[P.BarShare], out double half, out double centre);
            float size = (float)half, left = Left;
            cam.orthographic = true; cam.orthographicSize = size; cam.nearClipPlane = 0.1f; cam.farClipPlane = Mathf.Max(cam.farClipPlane, 100);
            var middle = new Vector3(left + (float)Sim.Width / 2, (float)centre, 0);
            cam.transform.SetPositionAndRotation(middle + Shake() + Vector3.back * 20, Quaternion.identity);
            _scene.Show(_view, middle, size, size * cam.aspect, left, _view.Round > 1 || _view.Phase != Phase.Countdown, _men.Select(m => (Vector3)Vector2.Lerp(m.Before, m.Now, Part)).ToArray());
        }

        /// Short and small, and only if somebody at this machine has been hit or is out: in a crowd the picture would never stand still.
        Vector3 Shake()
        {
            float t = (Time.time - _shaken) / 0.18f;
            return t < 0 || t >= 1 ? Vector3.zero : new Vector3(Mathf.Sin(t * 25), Mathf.Cos(t * 19), 0) * (0.18f * (1 - t));
        }

        string Warning()
        {
            if (_wrongVersion) return Texts.OtherVersion;
            if (_view != null && _view.Waiting) return Texts.HostAway;
            if (Time.time - _began < PluginWarningAfter) return "";
            if (!_host) return _guest == null ? Texts.HostWithout : "";
            var names = _men.Where(m => m.Player != null && !m.Player.IsOwner && m.Player.GamePlayer.NetOwner != null && !_withPlugin.Contains(m.Player.GamePlayer.NetOwner.UserID)).Select(m => m.Name).ToArray();
            return names.Length == 0 ? "" : Texts.Without(string.Join(", ", names));
        }

        /// <summary>The game makes all colours stronger. The background and a bar of its colour must look exactly alike.</summary>
        void PlainColours(Camera cam)
        {
            if (_filter != null) return;
            var layer = cam.GetComponentInChildren<PostProcessLayer>(true);
            if (layer == null) return;
            _filter = layer; _filterBefore = layer.volumeLayer; layer.volumeLayer = 0;
            Plugin.Log.LogInfo("Farbkorrektur aus.");
        }
    }
}
