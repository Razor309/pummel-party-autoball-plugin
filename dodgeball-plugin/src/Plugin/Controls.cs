using BepInEx.Configuration;
using Rewired;
using UnityEngine;

namespace Dodgeball
{
    public enum PadButton { None, A, B, X, Y, LB, RB, LT, RT, LeftStickClick, RightStickClick }

    /// <summary>The blast button. Running, jumping and looking around are read by the game itself. The game's Rewired library
    /// already sorts out which device belongs to which player.</summary>
    sealed class Controls
    {
        static ConfigEntry<int> _mouse1, _mouse2;
        static ConfigEntry<KeyCode> _key;
        static ConfigEntry<PadButton> _pad1, _pad2;

        public static void Bind(ConfigFile c)
        {
            _mouse1 = c.Bind("Steuerung", "Maustaste", 0, "Zurueckschlagen: 0 links, 1 rechts, 2 Mitte, -1 keine");
            _mouse2 = c.Bind("Steuerung", "Maustaste2", 1, "Zweite Maustaste");
            _key = c.Bind("Steuerung", "Taste", KeyCode.None, "Zusaetzliche Taste auf der Tastatur");
            _pad1 = c.Bind("Steuerung", "Controller", PadButton.RT, "Knopf, Bezeichnung wie beim Xbox-Controller");
            _pad2 = c.Bind("Steuerung", "Controller2", PadButton.RB, "Zweiter Knopf");
        }

        bool _held = true, _pressed;        // whoever holds the button at the start has not pressed it

        /// <summary>The player used a controller last. It gets more time to steer the rocket.</summary>
        public bool Pad { get; private set; }

        /// <summary>The button went down in this picture, whether it counts or not.</summary>
        public bool Down { get; private set; }

        /// Once per picture. A press is kept until the next step takes it. Holding the button does nothing.
        public void Read(Player p, bool allowed)
        {
            bool now = false;
            var all = p.controllers;
            if (all.hasMouse && all.Mouse != null) now |= Mouse(all.Mouse, _mouse1.Value) || Mouse(all.Mouse, _mouse2.Value);
            if (all.hasKeyboard && all.Keyboard != null && _key.Value != KeyCode.None) now |= all.Keyboard.GetKey(_key.Value);
            foreach (var j in all.Joysticks)
            {
                var pad = j.GetTemplate<IGamepadTemplate>();
                now |= pad == null ? p.GetButton(InputActions.UseItemShoot) : IsDown(pad, _pad1.Value) || IsDown(pad, _pad2.Value);      // unknown device: what the game has mapped
            }
            var last = all.GetLastActiveController();
            if (last != null) Pad = last.type == ControllerType.Joystick;
            Down = now && !_held;
            if (Down && allowed) _pressed = true;
            if (!allowed) _pressed = false;
            _held = now;
        }

        public bool Take() { bool p = _pressed; _pressed = false; return p; }

        static bool Mouse(Mouse m, int button) => button >= 0 && button < m.buttonCount && m.GetButton(button);

        static bool IsDown(IGamepadTemplate g, PadButton b)
        {
            switch (b)
            {
                case PadButton.A: return g.a.value;
                case PadButton.B: return g.b.value;
                case PadButton.X: return g.x.value;
                case PadButton.Y: return g.y.value;
                case PadButton.LB: return g.leftBumper.value;
                case PadButton.RB: return g.rightBumper.value;
                case PadButton.LT: return g.leftTrigger.value > 0.35f;
                case PadButton.RT: return g.rightTrigger.value > 0.35f;
                case PadButton.LeftStickClick: return g.leftStick.press.value;
                case PadButton.RightStickClick: return g.rightStick.press.value;
                default: return false;
            }
        }
    }
}
