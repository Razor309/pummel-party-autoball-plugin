using System;
using BepInEx.Configuration;
using Rewired;
using Vollschwung.Core;
using UnityEngine;

namespace Vollschwung
{
    public enum PadButton { None, A, B, X, Y, LB, RB, LT, RT, LeftStickClick, RightStickClick, Back }

    /// <summary>Reads controller and keyboard directly, past the few buttons the game knows. The game's own Rewired library
    /// already sorts out which device belongs to which player and knows the layout of nearly every controller.</summary>
    sealed class Controls
    {
        static readonly (Btn Button, string Name, KeyCode Key, int Mouse, PadButton Pad)[] Defaults =
        {
            (Btn.Jump, "Springen", KeyCode.Space, -1, PadButton.A),
            (Btn.Swing, "Schlagen", KeyCode.J, 0, PadButton.X),
            (Btn.Bunt, "Stupsen", KeyCode.K, 1, PadButton.B),
        };
        static readonly ConfigEntry<int>[] Mice = new ConfigEntry<int>[Defaults.Length];
        static readonly ConfigEntry<KeyCode>[] Keys = new ConfigEntry<KeyCode>[Defaults.Length];
        static readonly ConfigEntry<PadButton>[] Pads = new ConfigEntry<PadButton>[Defaults.Length];
        static ConfigEntry<KeyCode> _left, _right, _up, _down;

        public static void Bind(ConfigFile c)
        {
            for (int i = 0; i < Defaults.Length; i++)
            {
                Keys[i] = c.Bind("Tastatur", Defaults[i].Name, Defaults[i].Key, Texts.SetKey);
                Mice[i] = c.Bind("Maus", Defaults[i].Name, Defaults[i].Mouse, Texts.SetMouse);
                Pads[i] = c.Bind("Controller", Defaults[i].Name, Defaults[i].Pad, Texts.SetPad);
            }
            _left = c.Bind("Tastatur", "Links", KeyCode.A, Texts.SetKey); _right = c.Bind("Tastatur", "Rechts", KeyCode.D, Texts.SetKey);
            _up = c.Bind("Tastatur", "Hoch", KeyCode.W, Texts.SetKey); _down = c.Bind("Tastatur", "Runter", KeyCode.S, Texts.SetKey);
        }

        Btn _held, _pressed;
        Vec _stick;
        bool _unknownPad;

        /// Once per picture. Presses are collected until the next step of the simulation takes them.
        public void Read(Player p)
        {
            Btn now = Btn.None;
            var stick = Vector2.zero;
            var all = p.controllers;
            if (all.hasKeyboard && all.Keyboard != null)
            {
                var k = all.Keyboard;
                for (int i = 0; i < Keys.Length; i++) if (k.GetKey(Keys[i].Value)) now |= Defaults[i].Button;
                stick += new Vector2((k.GetKey(_right.Value) ? 1 : 0) - (k.GetKey(_left.Value) ? 1 : 0), (k.GetKey(_up.Value) ? 1 : 0) - (k.GetKey(_down.Value) ? 1 : 0));
            }
            if (all.hasMouse && all.Mouse != null)
                for (int i = 0; i < Mice.Length; i++) if (Mice[i].Value >= 0 && Mice[i].Value < all.Mouse.buttonCount && all.Mouse.GetButton(Mice[i].Value)) now |= Defaults[i].Button;
            foreach (var j in all.Joysticks)
            {
                var pad = j.GetTemplate<IGamepadTemplate>();
                if (pad == null)                              // unknown device: at least the actions the game has mapped
                {
                    if (!_unknownPad) { _unknownPad = true; Plugin.Log.LogWarning("Controller ohne bekannte Belegung: " + j.name); }
                    if (p.GetButton(InputActions.MinigameJump)) now |= Btn.Jump;
                    if (p.GetButton(InputActions.UseItemShoot)) now |= Btn.Swing;
                    stick += new Vector2(p.GetAxis(InputActions.Horizontal), p.GetAxis(InputActions.Vertical));
                    continue;
                }
                for (int i = 0; i < Pads.Length; i++) if (Down(pad, Pads[i].Value)) now |= Defaults[i].Button;
                stick += pad.leftStick.value + pad.dPad.value;
            }
            Store(now, stick);
        }

        void Store(Btn now, Vector2 stick)
        {
            _pressed |= now & ~_held;
            _held = now;
            var v = new Vec(stick.x, stick.y);
            _stick = v.Length < 0.2f ? new Vec() : v.ClampLength(1);
        }

        public Core.Input Take()
        {
            var i = new Core.Input { Stick = _stick, Held = _held | _pressed, Pressed = _pressed };
            _pressed = Btn.None;
            return i;
        }

        public void Clear() { _pressed = _held = Btn.None; _stick = new Vec(); }

        static bool Down(IGamepadTemplate g, PadButton b)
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
                case PadButton.Back: return g.back.value;
                default: return false;
            }
        }
    }
}
