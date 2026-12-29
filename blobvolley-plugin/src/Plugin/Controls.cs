using BlobVolley.Core;
using Rewired;
using UnityEngine;

namespace BlobVolley
{
    /// <summary>Left, right, jump. Takes the player's own assignment in the game, plus W, the arrow keys and the D-pad.</summary>
    static class Controls
    {
        const float Threshold = 0.3f;          // the original has no slow walking

        public static BlobInput Read(Player p)
        {
            float x = p.GetAxis(InputActions.Horizontal);
            bool jump = p.GetButton(InputActions.MinigameJump);

            var devices = p.controllers;
            if (devices.hasKeyboard && devices.Keyboard != null)
            {
                var k = devices.Keyboard;
                jump |= k.GetKey(KeyCode.W) || k.GetKey(KeyCode.UpArrow) || k.GetKey(KeyCode.Space);
                x += (k.GetKey(KeyCode.D) || k.GetKey(KeyCode.RightArrow) ? 1 : 0) - (k.GetKey(KeyCode.A) || k.GetKey(KeyCode.LeftArrow) ? 1 : 0);
            }
            foreach (var j in devices.Joysticks)
            {
                var pad = j.GetTemplate<IGamepadTemplate>();
                if (pad == null) continue;     // unknown device: the actions of the game above still work
                x += pad.leftStick.value.x + pad.dPad.value.x;
                jump |= pad.a.value;
            }
            return new BlobInput { Move = x > Threshold ? 1 : x < -Threshold ? -1 : 0, Jump = jump };
        }
    }
}
