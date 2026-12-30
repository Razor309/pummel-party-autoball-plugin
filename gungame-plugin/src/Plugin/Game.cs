using System.Collections.Generic;
using System.Linq;
using GunGame.Core;
using HarmonyLib;
using ModSystem.Logic;
using UnityEngine;
using ZP.Net;

namespace GunGame
{
    /// <summary>Lives on the minigame controller while a Weapon Ladder mod runs. The game shoots, hurts, respawns and counts points as always.
    /// We decide at the host who climbs or falls, and hand out the weapon that belongs to the step.</summary>
    sealed class Game : MonoBehaviour
    {
        const float SetupInterval = 1f, WarningAfter = 6f, EmptyAfter = 1.5f;

        static readonly AccessTools.FieldRef<MinigameController, int> RoundNumber = AccessTools.FieldRefAccess<MinigameController, int>("round");
        static readonly AccessTools.FieldRef<SimpleModController, int> PointsToWin = AccessTools.FieldRefAccess<SimpleModController, int>("pointsToWin");
        static readonly AccessTools.FieldRef<SimpleModPlayer, bool> Respawning = AccessTools.FieldRefAccess<SimpleModPlayer, bool>("m_playingRespawningAnimation");

        public static Game Current { get; private set; }

        readonly List<Man> _men = new List<Man>();
        readonly HashSet<ushort> _withPlugin = new HashSet<ushort>();
        readonly ModTrigger[] _stations = new ModTrigger[Ladder.Top + 1];
        readonly Notice _news = new Notice();
        SimpleModController _controller;
        Tuning _tuning;
        Texts _texts;
        Look _look;
        Sounds _sounds;
        Rungs _rungs;
        Ladder _ladder;                 // only at the host
        bool _host, _hostHasPlugin, _wrongVersion, _broken;
        int _round = -1;
        float _started, _nextSetup;

        public void Begin(SimpleModController controller, string modName)
        {
            _controller = controller;
            _host = NetSystem.IsServer;
            _started = Time.time;
            _tuning = _host ? Plugin.ReadValues() : new Tuning();
            int toWin = PointsToWin(controller);                       // on every machine the same, it is in the mod
            _rungs = Rungs.ForMod(toWin);
            _texts = new Texts(German());
            _look = new Look();
            _sounds = new Sounds();
            NetBridge.EnsureRegistered();
            Current = this;
            Camera.onPreCull += BeforePicture;
            Plugin.Log.LogInfo($"Waffenleiter laeuft in \"{modName}\" als {(_host ? "Host" : "Mitspieler")}. {toWin} Kills zum Sieg, zwei Kills fuer die ersten {_rungs.Doubled} Waffen.");
            if (!Rungs.Fits(toWin)) Plugin.Log.LogError($"{toWin} Punkte zum Sieg passen nicht, moeglich sind {Ladder.Top} bis {2 * Ladder.Top - 1}.");
        }

        static bool German()
        {
            string code = I2.Loc.LocalizationManager.CurrentLanguageCode;
            return string.IsNullOrEmpty(code) ? Application.systemLanguage == SystemLanguage.German : code.StartsWith("de");
        }

        void OnDestroy()
        {
            Camera.onPreCull -= BeforePicture;
            if (Current == this) Current = null;
            foreach (var m in _men) m.Destroy();
            _look?.Destroy();
        }

        // ---------------------------------------------------------------- called by the patches

        /// Each weapon of the mod carries its step as pickup priority, a number without any other use here.
        public static int LevelOf(ModItem item) => item.ItemPickupPriority >= 1 && item.ItemPickupPriority <= Ladder.Top ? item.ItemPickupPriority : 0;

        public void Equip(WeaponComponent weapon)
        {
            var item = weapon.GetComponent<ModItem>();
            int level = item == null ? 0 : LevelOf(item);
            if (level == 0) return;
            item.WeaponInfo = Arms.Info(level, _tuning);
            item.Cooldown = Weapon.Of(level, _tuning).Pause;
        }

        public bool GunLocked(ModItem item)
        {
            var m = Find(Man.HolderOf(item));
            return m != null && m.Knife.Locked(Time.time, _tuning);
        }

        public void OnMelee(SimpleModPlayer p, WeaponMeleeAnimation anim)
        {
            var m = Find(p);
            if (m == null) return;
            m.LastMeleeWasStab = anim == WeaponMeleeAnimation.Stab;     // the golden knife swings
            if (m.LastMeleeWasStab) m.ShowBlade(_look, _tuning.BladeSeconds);
        }

        public void OnDeath(SimpleModPlayer victim, SimpleModPlayer killer, bool melee)
        {
            if (!_host || _ladder == null) return;
            var v = Find(victim); var k = Find(killer);
            bool stab = melee && k != null && k.LastMeleeWasStab;
            if (Plugin.Diagnose) Plugin.Log.LogInfo($"DIAG Tod {Name(v)} durch {Name(k)}, {(stab ? "Stich" : melee ? "goldenes Messer" : "Schuss")}, Stufen {v?.Level} und {k?.Level}");
            if (v == null || k == null) return;
            _ladder.Killed(k.Id, v.Id, stab, Time.time);
            foreach (var m in _men) WritePoints(m);
            while (_ladder.Events.Count > 0)
            {
                var e = _ladder.Events.Dequeue();
                NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Wire.News(e));
                Show(e);
            }
        }

        public void SetSpeed(CharacterMover mover)
        {
            foreach (var m in _men)
                if (m.Player != null && m.Player.CharacterMover == mover) { if (m.Player.IsOwner) mover.maxSpeed = m.Held == Ladder.Top ? _tuning.GoldSpeed : _tuning.WalkSpeed; return; }
        }

        // ---------------------------------------------------------------- messages

        public void OnMessage(NetPlayer sender, byte[] data)
        {
            if (Wire.IsHello(data)) { if (_host && Wire.SameVersion(data) && sender != null) _withPlugin.Add(sender.UserID); return; }
            if (Wire.IsSetup(data))
            {
                if (_host) return;
                _hostHasPlugin = true;
                _wrongVersion = !Wire.TrySetup(data, _tuning);
                if (!_wrongVersion) NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Wire.Hello());
                return;
            }
            if (Wire.TryEmptyHand(data, out short id))
            {
                // Only for himself, and only the host does something about it.
                if (_host && sender != null && _men.Any(m => m.Id == id && Owner(m) == sender.UserID)) { _ladder?.EmptyHand(id); Plugin.Log.LogInfo($"Spieler {id} meldet eine leere Hand."); }
                return;
            }
            if (!_host && Wire.TryNews(data, out var e)) Show(e);
        }

        static ushort? Owner(Man m) => m.Player == null ? null : m.Player.GamePlayer.NetOwner?.UserID;

        // ---------------------------------------------------------------- frame

        /// Each camera sees different health bars, in a split screen too.
        void BeforePicture(Camera cam) => Plugin.Guard("Lebensbalken", () => { foreach (var m in _men) m.ShowHealthBar(cam); });

        /// After the game has moved everybody and turned the cameras.
        void LateUpdate()
        {
            if (_controller == null) return;
            Plugin.Guard("Waffenleiter", Frame);
        }

        void Frame()
        {
            FindMen();
            if (_host && Time.time >= _nextSetup) { _nextSetup = Time.time + SetupInterval; NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Wire.Setup(_tuning)); }
            bool playing = _controller.State == MinigameControllerState.Playing;
            if (playing && RoundNumber(_controller) != _round) NewRound();
            foreach (var m in _men)
            {
                bool lives = playing && !m.Player.IsDead;
                if (!lives) m.Knife.Reset();
                if (_ladder != null) HandOut(m, lives);
                if (m.Player.IsOwner) { if (lives && !Respawning(m.Player)) Use(m); if (!_host) ReportEmptyHand(m, lives); }
                m.Step();
            }
            foreach (var m in _men) m.View?.Show(m, playing || _controller.Playable, _news, Warning(), _texts);
            _look.Step();
        }

        void NewRound()
        {
            _round = RoundNumber(_controller);
            FindStations();
            if (!_host) return;
            _ladder = new Ladder(_tuning, _rungs, Time.time, Plugin.StartLevel);
            foreach (var m in _men) { _ladder.Enter(m.Id); WritePoints(m); }
            Plugin.Log.LogInfo($"Runde {_round + 1} mit {_men.Count} Spielern{(Plugin.StartLevel > 1 ? ", Test ab Waffe " + Plugin.StartLevel : "")}.");
        }

        /// The mod brings one invisible place per weapon that gives it to whoever is named. The game does the rest, on all machines and with matching numbers.
        void FindStations()
        {
            System.Array.Clear(_stations, 0, _stations.Length);
            foreach (var t in FindObjectsOfType<ModTrigger>())
                for (int i = 1; i <= Ladder.Top; i++) if (t.gameObject.name.StartsWith("Ausgabe " + i)) _stations[i] = t;
            int found = _stations.Count(s => s != null);
            _broken = found != Ladder.Top || !Rungs.Fits(PointsToWin(_controller));
            if (found != Ladder.Top) Plugin.Log.LogError($"Nur {found} von {Ladder.Top} Ausgabestellen gefunden. Der Mod ist zu alt oder unvollstaendig.");
        }

        void WritePoints(Man m)
        {
            short points = (short)_ladder.Points(m.Id);
            if (m.Player.Score != points) m.Player.Score = points;
        }

        void HandOut(Man m, bool lives)
        {
            var order = _ladder.Next(m.Id, lives, m.Held, Time.time);
            if (order == Order.None) return;
            int level = _ladder.Level(m.Id);
            if (Plugin.Diagnose) Plugin.Log.LogInfo($"DIAG {(order == Order.Take ? "nimmt Waffe " + m.Held + " von" : "gibt Waffe " + level + " an")} {Name(m)}");
            if (order == Order.Take) { m.Drop(m.Item); return; }
            var station = _stations[level];
            if (station != null) station.OnEnterActions.ForceExecute(new ModEvent { Source = m.Player, Receiver = station });
        }

        void Use(Man m)
        {
            bool wants;
            if (m.IsBot) wants = BotWantsToStab(m);
            else wants = m.Player.GamePlayer.RewiredPlayer != null && m.Controls.Pressed(m.Player.GamePlayer.RewiredPlayer) && !GameManager.IsGamePaused && GameManager.PollInput;
            if (!wants || !_controller.Playable || !m.Knife.MayStab(m.Level, Time.time, _tuning) || m.Held == Ladder.Top) return;
            if (Plugin.Diagnose) Plugin.Log.LogInfo($"DIAG {Name(m)} sticht zu");
            m.Stab(_tuning);
        }

        bool BotWantsToStab(Man m)
        {
            float best = float.MaxValue, ahead = 0;
            foreach (var x in _men)
            {
                if (x == m || x.Player.IsDead) continue;
                var to = x.Player.transform.position - m.Player.transform.position;
                if (to.magnitude >= best) continue;
                best = to.magnitude; ahead = Vector3.Dot(to.normalized, m.Player.transform.forward);
            }
            return m.BotKnife.Wants(best, ahead, Time.time, _tuning);
        }

        /// The host sees a weapon in his hand, he does not have it: rare, but he would stand there without a weapon until he dies.
        void ReportEmptyHand(Man m, bool lives)
        {
            if (!lives || m.Held != 0) { m.EmptySince = -1; return; }
            if (m.EmptySince < 0) m.EmptySince = Time.time;
            if (Time.time - m.EmptySince < EmptyAfter) return;
            m.EmptySince = Time.time;
            NetBridge.Send(_controller, NetRPCDelivery.RELIABLE_ORDERED, Wire.EmptyHand(m.Id));
        }

        // ---------------------------------------------------------------- what everybody sees and hears

        void Show(Happened e)
        {
            var by = Find(e.By); var player = Find(e.Player);
            float now = Time.time;
            if (Plugin.Diagnose) Plugin.Log.LogInfo($"DIAG {e.What}: {Name(by)} gegen {Name(player)}, Stufe {e.Level}");
            switch (e.What)
            {
                case What.Up:
                case What.Golden:
                    if (by == null) return;
                    by.Big.Show(_texts.Up(e.Level), 1f, now);
                    _look.Pillar(by.Player.transform);
                    if (Listens(by)) _sounds.Up(e.Level - 1);
                    if (e.What == What.Golden) { _news.Show(_texts.Golden(by.Player.GamePlayer.Name), 2.5f, now); _sounds.Golden(); }
                    break;
                case What.Half:
                    by?.Big.Show(_texts.Half(1), 1f, now);
                    break;
                case What.Stabbed:
                    by?.Strip.Show(_texts.Caught, 2f, now);
                    if (player == null) return;
                    player.Strip.Show(_texts.Stabbed(e.Level), 2f, now);
                    if (Listens(player) || Listens(by)) _sounds.Down();
                    break;
                case What.Won:
                    if (by == null) return;
                    _news.Show(_texts.Won(by.Player.GamePlayer.Name), 4f, now);
                    _look.Pillar(by.Player.transform);
                    _sounds.Up(Ladder.Top);
                    break;
            }
        }

        /// Does somebody at this machine play him? If only bots play here, the picture shows one of them.
        bool Listens(Man m) => m != null && m.View != null && (!m.IsBot || !_men.Any(x => x.View != null && !x.IsBot));

        void FindMen()
        {
            _men.RemoveAll(m =>
            {
                if (m.Player != null) return false;
                _ladder?.Leave(m.Id);
                m.Destroy();
                return true;
            });
            var players = _controller.players;
            if (players == null || players.Count == _men.Count) return;
            foreach (var p in players.OfType<SimpleModPlayer>().Where(x => x.GamePlayer != null && x.CharacterMover != null))
            {
                if (Find(p) != null) continue;
                var m = new Man(p, _rungs, System.Environment.TickCount * 31 + p.GamePlayer.GlobalID);
                var cam = m.Camera;                                     // only players of this machine have one
                if (p.IsOwner && cam != null && cam.TargetCamera != null) m.View = new View(cam.TargetCamera);
                _men.Add(m);
                _ladder?.Enter(m.Id);
                Plugin.Log.LogInfo($"Spieler {m.Id}: eigener {p.IsOwner}, Bot {m.IsBot}, Anzeige {m.View != null}.");
            }
        }

        Man Find(SimpleModPlayer p) { if (p != null) foreach (var m in _men) if (m.Player == p) return m; return null; }
        Man Find(short id) { foreach (var m in _men) if (m.Id == id && m.Player != null) return m; return null; }
        static string Name(Man m) => m == null || m.Player == null ? "niemand" : m.Player.GamePlayer.Name;

        string Warning()
        {
            if (_broken) return _texts.BrokenMod;
            if (_wrongVersion) return _texts.WrongVersion;
            if (Time.time - _started < WarningAfter) return "";
            if (!_host) return _hostHasPlugin ? "" : _texts.HostWithout;
            var missing = _men.Where(m => !m.Player.IsOwner && Owner(m) is ushort id && !_withPlugin.Contains(id)).Select(m => m.Player.GamePlayer.Name).ToArray();
            return missing.Length == 0 ? "" : _texts.Without(string.Join(", ", missing));
        }
    }
}
