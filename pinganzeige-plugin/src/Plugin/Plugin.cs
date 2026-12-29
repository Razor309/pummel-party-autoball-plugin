using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using PingAnzeige.Core;
using UnityEngine;

namespace PingAnzeige
{
    [BepInPlugin("freizeit.pinganzeige", "Ping-Anzeige", "0.1.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;

        void Awake()
        {
            Log = Logger;
            if (!Config.Bind("Allgemein", "Aktiv", true, "Plugin ein- oder ausschalten (wirkt nach Neustart)").Value) return;
            var key = Config.Bind("Anzeige", "Taste", KeyCode.F8, "Blendet die Anzeige ein und aus");
            var lobby = Config.Bind("Anzeige", "InDerLobbyAn", true, "Anzeige ist in der Lobby von selbst an");
            var game = Config.Bind("Anzeige", "ImSpielAn", false, "Anzeige ist im Spiel von selbst an");
            var medium = Config.Bind("Grenzen", "GelbAbMs", 50, "Ab diesem Ping gelb");
            var bad = Config.Bind("Grenzen", "RotUeberMs", 100, "Ueber diesem Ping rot");
            var shaky = Config.Bind("Grenzen", "SchwanktUeberMs", 30, "Unterschied in 20 Sekunden, ab dem \"schwankt\" erscheint");

            // An object of our own, so that a scene change cannot take it away.
            var go = new GameObject("PingAnzeige") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<Overlay>().Setup(key, new Visibility(lobby.Value, game.Value), new PingBook(medium.Value, bad.Value, shaky.Value, 20));
            Log.LogInfo("Ping-Anzeige bereit, Taste " + key.Value + ".");
        }
    }

    sealed class Overlay : MonoBehaviour
    {
        const float Width = 330, Line = 26, Pad = 10;
        ConfigEntry<KeyCode> _key;
        Visibility _visibility;
        PingBook _book;
        GUIStyle _left, _right;
        float _next;
        bool _host;

        public void Setup(ConfigEntry<KeyCode> key, Visibility visibility, PingBook book)
        {
            _key = key; _visibility = visibility; _book = book;
            useGUILayout = false;
        }

        void Update()
        {
            try { Tick(); }
            catch (Exception e) { Stop(e); }
        }

        void Tick()
        {
            bool connected = GameReader.Connected;
            _visibility.Update(connected, connected && GameReader.InLobby, Input.GetKeyDown(_key.Value));
            if (!connected || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;                 // also while hidden, so that "schwankt" is right at once
            _host = GameReader.IsHost;
            _book.Update(GameReader.Read(), Time.unscaledTime);
        }

        void OnGUI()
        {
            if (_visibility == null || !_visibility.Visible || Event.current.type != EventType.Repaint) return;
            try { Draw(); }
            catch (Exception e) { Stop(e); }
        }

        void Draw()
        {
            if (_left == null)
            {
                _left = new GUIStyle { fontSize = 18, richText = false, clipping = TextClipping.Clip, alignment = TextAnchor.MiddleLeft };
                _right = new GUIStyle(_left) { alignment = TextAnchor.MiddleRight };
            }
            float scale = Mathf.Max(0.5f, Screen.height / 1080f);
            var oldMatrix = GUI.matrix; var oldColor = GUI.color;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            var rows = _book.Rows;
            float x = Screen.width / scale - Width - 20, y = 20;
            GUI.color = new Color(0, 0, 0, 0.65f);
            GUI.DrawTexture(new Rect(x, y, Width, (rows.Count + (_host ? 2 : 1)) * Line + 2 * Pad), Texture2D.whiteTexture);
            GUI.color = Color.white;
            y += Pad;
            Text(ref y, x, _host ? "Ping der Mitspieler" : "Dein Ping zum Host", _key.Value.ToString(), Color.white);
            foreach (var r in rows)
                Text(ref y, x, r.Name, r.IsHost ? "Host" : r.Ms == null ? "-" : (r.Shaky ? "schwankt  " : "") + r.Ms + " ms", ColorOf(r.Level));
            if (_host) Text(ref y, x, "Schlechtester Wert", _book.Worst == null ? "-" : _book.Worst + " ms", ColorOf(_book.LevelOf(_book.Worst)));
            GUI.matrix = oldMatrix; GUI.color = oldColor;
        }

        void Text(ref float y, float x, string left, string right, Color color)
        {
            _left.normal.textColor = Color.white; _right.normal.textColor = color;
            GUI.Label(new Rect(x + Pad, y, 160, Line), left, _left);
            GUI.Label(new Rect(x + 175, y, Width - 175 - Pad, Line), right, _right);
            y += Line;
        }

        static Color ColorOf(Level l) =>
            l == Level.Good ? new Color(0.45f, 1f, 0.45f) : l == Level.Medium ? new Color(1f, 0.85f, 0.3f) : l == Level.Bad ? new Color(1f, 0.4f, 0.35f) : new Color(0.75f, 0.75f, 0.75f);

        /// After a game update names may be gone. The display then goes away, the game keeps running.
        void Stop(Exception e)
        {
            Plugin.Log.LogError("Ping-Anzeige abgeschaltet, passt wohl nicht zu dieser Spielversion: " + e);
            Destroy(gameObject);
        }
    }
}
