using BepInEx.Configuration;
using Rewired;
using UnityEngine;

namespace GunGame
{
    public enum PadButton { None, A, B, X, Y, LB, RB, LT, RT, LeftStickClick, RightStickClick }

    /// <summary>The knife button. Everything else is read by the game itself. The game's Rewired library already sorts out which device belongs to which player.</summary>
    sealed class Controls
    {
        static ConfigEntry<int> _mouse;
        static ConfigEntry<KeyCode> _key;
        static ConfigEntry<PadButton> _pad1, _pad2;

        public static void Bind(ConfigFile c)
        {
            _mouse = c.Bind("Steuerung", "Maustaste", 1, "Zustechen: 0 links, 1 rechts, 2 Mitte, -1 keine");
            _key = c.Bind("Steuerung", "Taste", KeyCode.V, "Zustechen mit der Tastatur, None = keine");
            _pad1 = c.Bind("Steuerung", "Controller", PadButton.RightStickClick, "Knopf, Bezeichnung wie beim Xbox-Controller");
            _pad2 = c.Bind("Steuerung", "Controller2", PadButton.RB, "Zweiter Knopf");
        }

        bool _held = true;                  // whoever holds the button at the start has not pressed it

        /// Once per picture. True only in the picture in which the button goes down.
        public bool Pressed(Player p)
        {
            bool now = false;
            var all = p.controllers;
            if (all.hasMouse && all.Mouse != null) now |= _mouse.Value >= 0 && _mouse.Value < all.Mouse.buttonCount && all.Mouse.GetButton(_mouse.Value);
            if (all.hasKeyboard && all.Keyboard != null && _key.Value != KeyCode.None) now |= all.Keyboard.GetKey(_key.Value);
            foreach (var j in all.Joysticks)
            {
                var pad = j.GetTemplate<IGamepadTemplate>();
                if (pad != null) now |= IsDown(pad, _pad1.Value) || IsDown(pad, _pad2.Value);
            }
            bool down = now && !_held;
            _held = now;
            return down;
        }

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
