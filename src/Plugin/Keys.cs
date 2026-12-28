using System;
using System.Collections.Generic;
using System.Linq;
using Rewired;
using UnityEngine;

namespace Sideswipe
{
    /// <summary>The two extra buttons for the air roll. The game has no action for them, so they are read directly.
    /// Jump, boost and steering stay on the game's own actions and keep the player's own settings.</summary>
    sealed class Keys
    {
        static readonly Dictionary<int, (int[] hold, int[] snap)> Pads = new Dictionary<int, (int[], int[])>();
        bool _snapWasDown;

        public void Read(Player player, out bool hold, out bool snapPressed)
        {
            hold = false; bool snap = false;
            if (player.controllers.hasKeyboard)
            {
                var k = player.controllers.Keyboard;
                if (k != null) { hold |= k.GetKey(Plugin.RollKey); snap |= k.GetKey(Plugin.SnapKey); }
            }
            foreach (var j in player.controllers.Joysticks)
            {
                if (!Pads.TryGetValue(j.id, out var b)) Pads[j.id] = b = Find(j);
                hold |= b.hold.Any(id => Down(j, id)); snap |= b.snap.Any(id => Down(j, id));
            }
            snapPressed = snap && !_snapWasDown;
            _snapWasDown = snap;
        }

        /// Shoulder keys are buttons, triggers are axes.
        static bool Down(Joystick j, int id)
        {
            var e = j.GetElementIdentifierById(id);
            return e != null && (e.elementType == ControllerElementType.Axis ? Mathf.Abs(j.GetAxisById(id)) > 0.4f : j.GetButtonById(id));
        }

        static (int[], int[]) Find(Joystick j)
        {
            int[] Named(string names)
            {
                var list = names.Split(',').Select(x => x.Trim()).ToArray();
                return j.ElementIdentifiers.Where(e => list.Any(n => string.Equals(n, e.name, StringComparison.OrdinalIgnoreCase))).Select(e => e.id).ToArray();
            }
            var found = (Named(Plugin.RollPad), Named(Plugin.SnapPad));
            Plugin.Log.LogInfo($"Controller \"{j.name}\": Air Roll {(found.Item1.Length > 0 ? "gefunden" : "FEHLT")}, halbe Rolle {(found.Item2.Length > 0 ? "gefunden" : "FEHLT")}. Tasten: {string.Join(", ", j.ElementIdentifiers.Select(e => e.name))}");
            return found;
        }
    }
}
