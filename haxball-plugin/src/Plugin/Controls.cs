using System;
using System.Linq;
using BepInEx.Configuration;
using Rewired;
using Scheibenkick.Core;
using UnityEngine;

namespace Scheibenkick
{
    /// <summary>Reads keyboard, mouse and controller directly, past the few buttons the game knows. There is one action, but it lies on
    /// several keys: good players tap two of them in turns. The game's own Rewired library sorts out which device belongs to whom.</summary>
    sealed class Controls
    {
        static readonly KeyCode[] Arrows = { KeyCode.LeftArrow, KeyCode.RightArrow, KeyCode.UpArrow, KeyCode.DownArrow };
        static readonly ConfigEntry<KeyCode>[] Way = new ConfigEntry<KeyCode>[4], Kick = new ConfigEntry<KeyCode>[2];
        static ConfigEntry<bool> _mouse, _a, _x, _trigger;

        public static void Bind(ConfigFile c)
        {
            var names = new[] { "Links", "Rechts", "Hoch", "Runter" }; var keys = new[] { KeyCode.A, KeyCode.D, KeyCode.W, KeyCode.S };
            for (int i = 0; i < 4; i++) Way[i] = c.Bind("Tastatur", names[i], keys[i], "Taste (die Pfeiltasten gehen immer)");
            Kick[0] = c.Bind("Tastatur", "Schuss1", KeyCode.Space, "Taste"); Kick[1] = c.Bind("Tastatur", "Schuss2", KeyCode.X, "Taste");
            _mouse = c.Bind("Tastatur", "SchussMaus", true, "Linke Maustaste schießt auch");
            _a = c.Bind("Controller", "SchussA", true, "Knopf A schießt"); _x = c.Bind("Controller", "SchussX", true, "Knopf X schießt");
            _trigger = c.Bind("Controller", "SchussRT", true, "Rechte Schultertaste (RT) schießt");
        }

        int _held; bool _pressed; byte _dir; bool _unknownPad;

        /// Once per picture. Presses are kept until the next step takes them, so a short tap never gets lost.
        public void Read(Player p)
        {
            int now = 0; var stick = Vector2.zero; var all = p.controllers;
            if (all.hasKeyboard && all.Keyboard != null)
            {
                var k = all.Keyboard;
                for (int i = 0; i < 2; i++) if (k.GetKey(Kick[i].Value)) now |= 1 << i;
                bool On(int i) => k.GetKey(Way[i].Value) || (k.GetKey(Arrows[i]) && !Kick.Any(x => x.Value == Arrows[i]));
                stick += new Vector2((On(1) ? 1 : 0) - (On(0) ? 1 : 0), (On(2) ? 1 : 0) - (On(3) ? 1 : 0));
            }
            if (_mouse.Value && all.hasMouse && all.Mouse != null && all.Mouse.GetButton(0)) now |= 4;
            int bit = 8;
            foreach (var j in all.Joysticks)
            {
                var pad = j.GetTemplate<IGamepadTemplate>();
                if (pad == null)                              // unknown device: at least the actions the game has mapped
                {
                    if (!_unknownPad) { _unknownPad = true; Plugin.Log.LogWarning("Controller ohne bekannte Belegung: " + j.name); }
                    if (p.GetButton(InputActions.MinigameJump)) now |= bit;
                    if (p.GetButton(InputActions.UseItemShoot)) now |= bit << 1;
                    stick += new Vector2(p.GetAxis(InputActions.Horizontal), p.GetAxis(InputActions.Vertical));
                }
                else
                {
                    if (_a.Value && pad.a.value) now |= bit;
                    if (_x.Value && pad.x.value) now |= bit << 1;
                    if (_trigger.Value && pad.rightTrigger.value > 0.35f) now |= bit << 2;
                    stick += pad.leftStick.value + pad.dPad.value;
                }
                if (bit < 1 << 24) bit <<= 3;
            }
            _pressed |= (now & ~_held) != 0;
            _held = now;
            // Half speed does not exist, neither in the original nor on a keyboard. So the stick only gives a direction.
            _dir = stick.magnitude < 0.35f ? (byte)0 : Core.Input.Towards(new Vec(stick.x, stick.y));
        }

        /// Once per step.
        public Core.Input Take()
        {
            var i = new Core.Input { Dir = _dir, Kick = _held != 0 || _pressed, Again = _pressed };
            _pressed = false;
            return i;
        }

        public void Clear() { _pressed = false; _held = 0; _dir = 0; }
    }
}
