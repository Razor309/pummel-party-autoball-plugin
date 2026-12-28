using System;
using BepInEx.Configuration;
using Rewired;
using SlapParty.Core;
using UnityEngine;

namespace SlapParty
{
    public enum PadButton { None, A, B, X, Y, LB, RB, LT, RT, LeftStickClick, RightStickClick, Back }

    /// <summary>Reads controller and keyboard directly, past the few buttons the game knows. The game's own Rewired library
    /// already sorts out which device belongs to which player and knows the layout of nearly every controller.</summary>
    sealed class Controls
    {
        static readonly (Btn Button, string Name, KeyCode Key, PadButton Pad)[] Defaults =
        {
            (Btn.Jump, "Springen", KeyCode.Space, PadButton.A),
            (Btn.Light, "LeichterSchlag", KeyCode.J, PadButton.X),
            (Btn.Strong, "StarkerSchlag", KeyCode.K, PadButton.Y),
            (Btn.Grab, "Greifen", KeyCode.L, PadButton.RB),
            (Btn.Shield, "Schild", KeyCode.LeftShift, PadButton.RT),
            (Btn.Special, "Spezial", KeyCode.I, PadButton.B),
            (Btn.Clutch, "Clutch", KeyCode.O, PadButton.LB),
        };
        static readonly ConfigEntry<KeyCode>[] Keys = new ConfigEntry<KeyCode>[Defaults.Length];
        static readonly ConfigEntry<PadButton>[] Pads = new ConfigEntry<PadButton>[Defaults.Length];
        static ConfigEntry<KeyCode> _left, _right, _up, _down;

        public static void Bind(ConfigFile c)
        {
            for (int i = 0; i < Defaults.Length; i++)
            {
                Keys[i] = c.Bind("Tastatur", Defaults[i].Name, Defaults[i].Key, "Taste");
                Pads[i] = c.Bind("Controller", Defaults[i].Name, Defaults[i].Pad, "Knopf, Bezeichnung wie beim Xbox-Controller");
            }
            _left = c.Bind("Tastatur", "Links", KeyCode.A, "Taste"); _right = c.Bind("Tastatur", "Rechts", KeyCode.D, "Taste");
            _up = c.Bind("Tastatur", "Hoch", KeyCode.W, "Taste"); _down = c.Bind("Tastatur", "Runter", KeyCode.S, "Taste");
        }

        Btn _held, _pressed;
        Vec _stick;
        bool _unknownPad;

        /// Once per picture. Presses are collected until the next step of the simulation takes them.
        public void Read(Player p, TestScript test = null)
        {
            Btn now = Btn.None;
            var stick = Vector2.zero;
            if (test != null) { ReadTest(test, ref now, ref stick); Store(now, stick); return; }
            var all = p.controllers;
            if (all.hasKeyboard && all.Keyboard != null)
            {
                var k = all.Keyboard;
                for (int i = 0; i < Keys.Length; i++) if (k.GetKey(Keys[i].Value)) now |= Defaults[i].Button;
                stick += new Vector2((k.GetKey(_right.Value) ? 1 : 0) - (k.GetKey(_left.Value) ? 1 : 0), (k.GetKey(_up.Value) ? 1 : 0) - (k.GetKey(_down.Value) ? 1 : 0));
            }
            foreach (var j in all.Joysticks)
            {
                var pad = j.GetTemplate<IGamepadTemplate>();
                if (pad == null)                              // unknown device: at least the actions the game has mapped
                {
                    if (!_unknownPad) { _unknownPad = true; Plugin.Log.LogWarning("Controller ohne bekannte Belegung: " + j.name); }
                    if (p.GetButton(InputActions.MinigameJump)) now |= Btn.Jump;
                    if (p.GetButton(InputActions.UseItemShoot)) now |= Btn.Light;
                    stick += new Vector2(p.GetAxis(InputActions.Horizontal), p.GetAxis(InputActions.Vertical));
                    continue;
                }
                for (int i = 0; i < Pads.Length; i++) if (Down(pad, Pads[i].Value)) now |= Defaults[i].Button;
                stick += pad.leftStick.value + pad.dPad.value;
            }
            Store(now, stick);
        }

        /// Goes through the same key assignment as real devices. Only the device itself is replaced.
        static void ReadTest(TestScript t, ref Btn now, ref Vector2 stick)
        {
            for (int i = 0; i < Defaults.Length; i++)
                if (t.Key(Keys[i].Value.ToString()) || t.Key("pad:" + Pads[i].Value)) now |= Defaults[i].Button;
            float On(ConfigEntry<KeyCode> key, string pad) => t.Key(key.Value.ToString()) || t.Key("stick:" + pad) ? 1 : 0;
            stick = new Vector2(On(_right, "R") - On(_left, "L"), On(_up, "U") - On(_down, "D"));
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
