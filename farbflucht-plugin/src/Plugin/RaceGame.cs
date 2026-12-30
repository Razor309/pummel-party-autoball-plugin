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
    /// texts and points out. The game sees a single round, our four rounds happen inside of it.</summary>
    sealed class RaceGame : MonoBehaviour
    {
        const float LeaveAfter = 0.5f;               // from the end of the last result to the end of the game

        sealed class Man
        {
            public SimpleModPlayer Player;
            public CharacterMover Mover;
            public int Id;
            public string Name;
            public Color Color;
            public float Height;                     // of the player object above the feet; the game uses the middle of the body
            public bool CanAct;
            public readonly Controls Controls = new Controls();
            public Vector2 Before, Now;
            public float Facing = 1;
            public bool Human => Player != null && Player.IsOwner && !Player.GamePlayer.IsAI;
        }

        static readonly AccessTools.FieldRef<CharacterMover, Vector2> MovementAxis = AccessTools.FieldRefAccess<CharacterMover, Vector2>("movementAxis");
        static readonly AccessTools.FieldRef<CharacterBase, NavMeshAgent> Agent = AccessTools.FieldRefAccess<CharacterBase, NavMeshAgent>("agent");
        static readonly AccessTools.FieldRef<SimpleModController, Camera> Cam = AccessTools.FieldRefAccess<SimpleModController, Camera>("m_cam");
        static readonly AccessTools.FieldRef<MinigameController, UIMinigameTimer> GameClock = AccessTools.FieldRefAccess<MinigameController, UIMinigameTimer>("ui_timer");

        public static RaceGame Current { get; private set; }

        SimpleModController _controller;
        Race _race;                                  // null until the players are there
        readonly List<Man> _men = new List<Man>();   // same order as in the race
        Keys[] _keys = new Keys[0];
        Scene _scene;
        bool _host, _started, _clockHidden, _done, _left;
        float _acc, _over = -1, _nextDiag, _slowest;
        double _leftBefore, _leftNow;
        Phase _phase; int _round;
        PostProcessLayer _filter; LayerMask _filterBefore;

        public void Begin(SimpleModController controller, string modName)
        {
            _controller = controller; _host = NetSystem.IsServer; Current = this;
            Plugin.Log.LogInfo($"Farbflucht laeuft in \"{modName}\"{(_host ? "" : ", aber nicht als Host: geht noch nicht online")}.");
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
                for (int i = 0; i < _men.Count; i++) if (_men[i].Player == null && _men[i].Id >= 0) { _men[i].Id = -1; _race.Leave(i); }
                return;
            }
            // Sorted by player number, so every machine comes to the same places.
            var all = players.OfType<SimpleModPlayer>().Where(x => x.GamePlayer != null && x.CharacterMover != null).OrderBy(x => x.GamePlayer.GlobalID).Take(Track.Boxes).ToList();
            if (all.Count == 0 || all.Count == _men.Count && all.Zip(_men, (a, b) => a == b.Player).All(x => x)) return;
            _men.Clear();
            foreach (var p in all)
            {
                var body = p.GetComponentInChildren<CharacterController>(true);
                _men.Add(new Man
                {
                    Player = p, Mover = p.CharacterMover, Id = p.GamePlayer.GlobalID, Name = p.GamePlayer.Name, Color = p.GamePlayer.MOD_UIColor,
                    Height = body == null ? 0.9f : (Mathf.Max(body.height / 2, body.radius) - body.center.y) * body.transform.lossyScale.y,
                });
            }
            Prepare();
        }

        void Prepare()
        {
            _men.RemoveAll(m => m.Player == null);
            if (_men.Count == 0) { _scene?.Destroy(); _scene = null; _race = null; _started = _done = false; return; }
            var par = Plugin.ReadParams(); var sim = new Sim(Track.Stadtrand(), par);
            _race = new Race(sim, _men.Count, _men.Select(m => m.Player.IsOwner && m.Player.GamePlayer.IsAI && Plugin.BotsPlay).ToArray(), Random.Range(0, 1 << 20));
            _keys = new Keys[_men.Count];
            _scene?.Destroy(); _scene = new Scene(sim.Track, _men.Select(m => m.Color).ToArray(), _men.Select(m => m.Name).ToArray(), _men.Select(m => Plugin.BotNames || !m.Player.GamePlayer.IsAI).ToArray());
            _acc = 0; _over = -1; _done = _left = _started = false; _round = 0; _phase = Phase.Countdown;
            Remember(); Remember();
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
                var r = _race.Runners[i]; bool moves = r.Alive && _race.Phase == Phase.Running;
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
            Vector3 at = _race.Runners[i].Alive ? (Vector3)Vector2.Lerp(m.Before, m.Now, Part) : new Vector3(Left, 0, -60);
            m.Player.transform.SetPositionAndRotation(at + Vector3.up * m.Height, Quaternion.LookRotation(new Vector3(m.Facing, 0, 0)));
        }

        // ---------------------------------------------------------------- frame

        void Update()
        {
            if (!_host) return;
            bool playing = _controller.State == MinigameControllerState.Playing;
            if (_done) { if (!playing) _left = true; else if (_left) Prepare(); }        // the mod may be set to several rounds
            FindMen();
            if (_race == null) return;

            foreach (var m in _men)
            {
                if (!m.Human) continue;
                if (m.CanAct && m.Player.GamePlayer.RewiredPlayer != null) m.Controls.Read(m.Player.GamePlayer.RewiredPlayer); else m.Controls.Clear();
            }
            if (!playing) { _clockHidden = false; return; }
            if (!_started) { _started = true; _race.Go(); Plugin.Log.LogInfo($"Rennen beginnt mit {_men.Count} Figuren, davon {_men.Count(m => m.Human)} Menschen."); }
            // The game would end the round as soon as its own clock is at zero. Ours decides when that is.
            _controller.TimeRemaining = _done ? 0 : 60; HideClock();

            _acc = Mathf.Min(_acc + Time.deltaTime, 0.1f);               // after a hang the race does not run to catch up
            for (; _acc >= Sim.Dt; _acc -= (float)Sim.Dt) Step();
            if (_race.Phase == Phase.Over) { if (_over < 0) { _over = Time.time; Plugin.Log.LogInfo("Schluss: " + string.Join(", ", _men.Select((m, i) => $"{m.Name} {_race.Points[i]}"))); } if (Time.time - _over > LeaveAfter) _done = true; }
            if (Plugin.Diagnose) Diagnose();
        }

        void Step()
        {
            for (int i = 0; i < _men.Count; i++) _keys[i] = _men[i].Human ? _men[i].Controls.Take() : new Keys();
            var alive = _race.Runners.Select(r => r.Alive).ToArray();
            float t = Time.realtimeSinceStartup;
            _race.Step(_keys);
            _slowest = Mathf.Max(_slowest, Time.realtimeSinceStartup - t);
            for (int i = 0; i < _men.Count; i++) if (alive[i] && !_race.Runners[i].Alive && _race.Phase != Phase.Countdown) _scene.Out(_men[i].Now, i);
            Remember();
            if (_race.Phase == _phase) return;
            _phase = _race.Phase;
            if (_phase != Phase.Result) return;
            Plugin.Log.LogInfo($"Runde {_race.Round}: {_race.Ending} nach {_race.Time:0.0} s, Punkte {string.Join(" ", _race.RoundPoints)}, Weite {string.Join(" ", _race.Reach.Select(x => x.ToString("0")))}.");
            for (int i = 0; i < _men.Count; i++) if (_men[i].Player != null) _men[i].Player.Score += (short)_race.RoundPoints[i];
        }

        /// <summary>Takes over the places after a step. The picture is drawn between the last two, so it runs smoothly at any frame rate.</summary>
        void Remember()
        {
            bool cut = _race.Round != _round; _round = _race.Round;           // new round: everybody is simply there, nobody glides
            _leftBefore = cut ? _race.Left : _leftNow; _leftNow = _race.Left;
            for (int i = 0; i < _men.Count; i++)
            {
                var r = _race.Runners[i]; var m = _men[i]; var now = new Vector2((float)r.X, (float)r.Y);
                m.Before = cut ? now : m.Now; m.Now = now;
                if (cut) m.Facing = 1; else if (r.Alive && Mathf.Abs((float)r.Vx) > 0.5f) m.Facing = Mathf.Sign((float)r.Vx);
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
            Plugin.Log.LogInfo($"DIAG {_race.Phase} Runde {_race.Round} Zeit {_race.Time:0.0} Bild ab {_race.Left:0.0}, {Time.unscaledDeltaTime * 1000:0} ms je Bild, laengster Schritt {_slowest * 1000:0.0} ms; " + string.Join(" ", _race.Runners.Select(r => r.Alive ? $"({r.X:0.0} {r.Y:0.0})" : "raus")));
            _slowest = 0;
        }

        // ---------------------------------------------------------------- picture

        void LateUpdate()
        {
            var cam = Cam(_controller);
            if (cam == null) return;
            if (!_host) { Scene.Notice(cam, Texts.NotOnline); return; }
            if (_race == null || _scene == null) return;
            for (int i = 0; i < _men.Count; i++) Place(i);

            PlainColours(cam);
            // Our camera always fills the whole picture of the game, so shares of its height are enough. Camera.rect is not to be trusted in the editor.
            Layout.View(cam.aspect, _race.Sim.Par[P.BarShare], out double half, out double centre);
            float size = (float)half, left = Left;
            cam.orthographic = true; cam.orthographicSize = size; cam.nearClipPlane = 0.1f; cam.farClipPlane = Mathf.Max(cam.farClipPlane, 100);
            var middle = new Vector3(left + (float)Sim.Width / 2, (float)centre, 0);
            cam.transform.SetPositionAndRotation(middle + Vector3.back * 20, Quaternion.identity);
            _scene.Show(_race, middle, size, size * cam.aspect, left, _started, _men.Select(m => (Vector3)Vector2.Lerp(m.Before, m.Now, Part)).ToArray());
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
