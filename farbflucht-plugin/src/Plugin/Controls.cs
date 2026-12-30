using BepInEx.Configuration;
using Farbflucht.Core;
using Rewired;
using UnityEngine;

namespace Farbflucht
{
    /// <summary>Reads keyboard and controller directly. The game's own Rewired library sorts out which device belongs to whom.</summary>
    sealed class Controls
    {
        static ConfigEntry<KeyCode> _left, _right, _up, _down, _jump, _slap;
        static ConfigEntry<int> _mouse;

        public static void Bind(ConfigFile c)
        {
            _left = c.Bind("Tastatur", "Links", KeyCode.A, "Taste (die Pfeiltasten gehen immer)");
            _right = c.Bind("Tastatur", "Rechts", KeyCode.D, "Taste (die Pfeiltasten gehen immer)");
            _jump = c.Bind("Tastatur", "Springen", KeyCode.Space, "Taste (am Controller immer A)");
            _slap = c.Bind("Tastatur", "Schlagen", KeyCode.J, "Taste (am Controller immer X). Mit Hoch oder Runter dazu geht der Schlag dorthin, sonst zur Seite");
            _up = c.Bind("Tastatur", "Hoch", KeyCode.W, "Taste (die Pfeiltasten gehen immer)");
            _down = c.Bind("Tastatur", "Runter", KeyCode.S, "Taste (die Pfeiltasten gehen immer)");
            _mouse = c.Bind("Tastatur", "Maustaste", 0, "Schlagen mit der Maus: 0 links, 1 rechts, 2 Mitte, -1 keine");
        }

        bool _held, _pressed, _slapHeld, _unknownPad; float _dir; Slap _blow;

        /// Once per picture. A press is kept until the next step takes it, so a short tap never gets lost.
        public void Read(Player p)
        {
            bool now = false, slap = false; float x = 0, y = 0; var all = p.controllers;
            if (all.hasKeyboard && all.Keyboard != null)
            {
                var k = all.Keyboard;
                now = k.GetKey(_jump.Value);
                x += (k.GetKey(_right.Value) || k.GetKey(KeyCode.RightArrow) ? 1 : 0) - (k.GetKey(_left.Value) || k.GetKey(KeyCode.LeftArrow) ? 1 : 0);
                y += (k.GetKey(_up.Value) || k.GetKey(KeyCode.UpArrow) ? 1 : 0) - (k.GetKey(_down.Value) || k.GetKey(KeyCode.DownArrow) ? 1 : 0);
                slap |= k.GetKey(_slap.Value);
            }
            if (all.hasMouse && all.Mouse != null && _mouse.Value >= 0 && _mouse.Value < all.Mouse.buttonCount) slap |= all.Mouse.GetButton(_mouse.Value);
            foreach (var j in all.Joysticks)
            {
                var pad = j.GetTemplate<IGamepadTemplate>();
                if (pad == null)                              // unknown device: at least the actions the game has mapped
                {
                    if (!_unknownPad) { _unknownPad = true; Plugin.Log.LogWarning("Controller ohne bekannte Belegung: " + j.name); }
                    now |= p.GetButton(InputActions.MinigameJump); slap |= p.GetButton(InputActions.UseItemShoot); x += p.GetAxis(InputActions.Horizontal); y += p.GetAxis(InputActions.Vertical);
                }
                else { now |= pad.a.value; slap |= pad.x.value; x += pad.leftStick.value.x + pad.dPad.value.x; y += pad.leftStick.value.y + pad.dPad.value.y; }
            }
            _pressed |= now && !_held; _held = now;
            // The direction counts in the moment of the press.
            if (slap && !_slapHeld) _blow = Mathf.Abs(y) >= 0.5f && Mathf.Abs(y) >= Mathf.Abs(x) ? y > 0 ? Slap.Up : Slap.Down : Slap.Side;
            _slapHeld = slap;
            // Full speed from half the way on: running is what one does all the time here.
            _dir = Mathf.Abs(x) < 0.25f ? 0 : Mathf.Clamp(x * 2, -1, 1);
        }

        /// Once per step.
        public Keys Take() { var k = new Keys { Dir = _dir, Jump = _pressed, Slap = _blow }; _pressed = false; _blow = Slap.None; return k; }
        public void Clear() { _held = _pressed = _slapHeld = false; _dir = 0; _blow = Slap.None; }
    }
}
