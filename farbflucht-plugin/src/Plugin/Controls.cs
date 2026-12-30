using BepInEx.Configuration;
using Farbflucht.Core;
using Rewired;
using UnityEngine;

namespace Farbflucht
{
    /// <summary>Reads keyboard and controller directly. The game's own Rewired library sorts out which device belongs to whom.</summary>
    sealed class Controls
    {
        static ConfigEntry<KeyCode> _left, _right, _jump;

        public static void Bind(ConfigFile c)
        {
            _left = c.Bind("Tastatur", "Links", KeyCode.A, "Taste (die Pfeiltasten gehen immer)");
            _right = c.Bind("Tastatur", "Rechts", KeyCode.D, "Taste (die Pfeiltasten gehen immer)");
            _jump = c.Bind("Tastatur", "Springen", KeyCode.Space, "Taste (am Controller immer A)");
        }

        bool _held, _pressed, _unknownPad; float _dir;

        /// Once per picture. A press is kept until the next step takes it, so a short tap never gets lost.
        public void Read(Player p)
        {
            bool now = false; float x = 0; var all = p.controllers;
            if (all.hasKeyboard && all.Keyboard != null)
            {
                var k = all.Keyboard;
                now = k.GetKey(_jump.Value);
                x += (k.GetKey(_right.Value) || k.GetKey(KeyCode.RightArrow) ? 1 : 0) - (k.GetKey(_left.Value) || k.GetKey(KeyCode.LeftArrow) ? 1 : 0);
            }
            foreach (var j in all.Joysticks)
            {
                var pad = j.GetTemplate<IGamepadTemplate>();
                if (pad == null)                              // unknown device: at least the actions the game has mapped
                {
                    if (!_unknownPad) { _unknownPad = true; Plugin.Log.LogWarning("Controller ohne bekannte Belegung: " + j.name); }
                    now |= p.GetButton(InputActions.MinigameJump); x += p.GetAxis(InputActions.Horizontal);
                }
                else { now |= pad.a.value; x += pad.leftStick.value.x + pad.dPad.value.x; }
            }
            _pressed |= now && !_held; _held = now;
            // Full speed from half the way on: running is what one does all the time here.
            _dir = Mathf.Abs(x) < 0.25f ? 0 : Mathf.Clamp(x * 2, -1, 1);
        }

        /// Once per step.
        public Keys Take() { var k = new Keys { Dir = _dir, Jump = _pressed }; _pressed = false; return k; }
        public void Clear() { _held = _pressed = false; _dir = 0; }
    }
}
