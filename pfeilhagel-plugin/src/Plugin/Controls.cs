using BepInEx.Configuration;
using Pfeilhagel.Core;
using Rewired;
using UnityEngine;

namespace Pfeilhagel
{
    /// <summary>Reads keyboard, mouse and controller directly, past the few buttons the game knows. The game's own Rewired library sorts out which device belongs to whom.</summary>
    sealed class Controls
    {
        const int Jump = 1, Shoot = 2, Dodge = 4;
        static readonly KeyCode[] Arrows = { KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.UpArrow, KeyCode.DownArrow };
        static readonly ConfigEntry<KeyCode>[] Way = new ConfigEntry<KeyCode>[4], Keys = new ConfigEntry<KeyCode>[6];
        static ConfigEntry<bool> _mouse;

        public static void Bind(ConfigFile c)
        {
            var names = new[] { "Links", "Rechts", "Hoch", "Runter" }; var keys = new[] { KeyCode.A, KeyCode.D, KeyCode.W, KeyCode.S };
            for (int i = 0; i < 4; i++) Way[i] = c.Bind("Tastatur", names[i], keys[i], "Taste (die Pfeiltasten gehen immer)");
            var act = new[] { "Springen1", "Springen2", "Schiessen1", "Schiessen2", "Ausweichen1", "Ausweichen2" }; var on = new[] { KeyCode.Space, KeyCode.None, KeyCode.J, KeyCode.X, KeyCode.LeftShift, KeyCode.K };
            for (int i = 0; i < 6; i++) Keys[i] = c.Bind("Tastatur", act[i], on[i], "Taste. Schießen: halten zielt, loslassen schießt. Ausweichen fängt auch Pfeile");
            _mouse = c.Bind("Tastatur", "Maus", true, "Linke Maustaste schießt, rechte weicht aus");
        }

        int _held, _pressed; Vector2 _way; bool _unknownPad;

        /// Once per picture. Presses are kept until the next step takes them, so a short tap never gets lost.
        public void Read(Player p)
        {
            int now = 0; var way = Vector2.zero; var all = p.controllers;
            if (all.hasKeyboard && all.Keyboard != null)
            {
                var k = all.Keyboard;
                for (int i = 0; i < 6; i++) if (Keys[i].Value != KeyCode.None && k.GetKey(Keys[i].Value)) now |= 1 << i / 2;
                bool On(int i) => k.GetKey(Way[i].Value) || k.GetKey(Arrows[i]);
                way += new Vector2((On(1) ? 1 : 0) - (On(0) ? 1 : 0), (On(2) ? 1 : 0) - (On(3) ? 1 : 0));
            }
            if (_mouse.Value && all.hasMouse && all.Mouse != null) { if (all.Mouse.GetButton(0)) now |= Shoot; if (all.Mouse.GetButton(1)) now |= Dodge; }
            foreach (var j in all.Joysticks)
            {
                var pad = j.GetTemplate<IGamepadTemplate>();
                if (pad == null)                              // unknown device: at least the actions the game has mapped
                {
                    if (!_unknownPad) { _unknownPad = true; Plugin.Log.LogWarning("Controller ohne bekannte Belegung: " + j.name); }
                    if (p.GetButton(InputActions.MinigameJump)) now |= Jump; if (p.GetButton(InputActions.UseItemShoot)) now |= Shoot;
                    way += new Vector2(p.GetAxis(InputActions.Horizontal), p.GetAxis(InputActions.Vertical)); continue;
                }
                if (pad.a.value) now |= Jump; if (pad.x.value) now |= Shoot;
                if (pad.rightTrigger.value > 0.35f || pad.leftTrigger.value > 0.35f || pad.rightBumper.value || pad.b.value) now |= Dodge;
                way += pad.leftStick.value + pad.dPad.value;
            }
            _pressed |= now & ~_held; _held = now; _way = way;
        }

        /// Once per step. Eight directions, like the shots.
        public Core.Input Take()
        {
            int on = _held | _pressed; _pressed = 0; var i = new Core.Input { Jump = (on & Jump) != 0, Shoot = (on & Shoot) != 0, Dodge = (on & Dodge) != 0 };
            if (_way.magnitude > 0.35f) { var d = _way.normalized; i.X = (sbyte)(d.x > 0.383f ? 1 : d.x < -0.383f ? -1 : 0); i.Y = (sbyte)(d.y > 0.383f ? 1 : d.y < -0.383f ? -1 : 0); }
            return i;
        }

        public void Clear() { _pressed = _held = 0; _way = Vector2.zero; }
    }
}
