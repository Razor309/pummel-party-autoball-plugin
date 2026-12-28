using System;
using System.Collections.Generic;
using System.Globalization;

namespace SlapParty.Core
{
    /// <summary>
    /// Plays a list of key presses and checks what the fighter makes of them. One command per line, times in frames (60 per second):
    /// name LEICHT J | fall text | setze ichX gegnerX prozent | gegner still/schild/bot | halte K | los K | tipp K | warte n |
    /// erwarte ich/gegner STATE | gesehen ich/gegner/zug X | prozent n | luft
    /// </summary>
    public sealed class TestScript
    {
        readonly string[] _lines;
        readonly Dictionary<string, string> _names = new Dictionary<string, string>();
        readonly HashSet<string> _seen = new HashSet<string>();
        readonly Action<string> _log;
        int _at, _wait;
        string _case = "", _release;

        public readonly HashSet<string> Down = new HashSet<string>();     // real key names, for example J, LeftShift, pad:RT, stick:R
        public string Foe = "still";
        public int Good, Bad;
        public bool Done => _at >= _lines.Length && _wait <= 0;

        public TestScript(string text, Action<string> log) { _lines = text.Replace("\r", "").Split('\n'); _log = log; }

        public bool Key(string name) => Down.Contains(name);

        /// <summary>Call once per step, before the keys are read.</summary>
        public void Advance(World w, Slot me, Slot foe)
        {
            _seen.Add("ich " + me.F.State); _seen.Add("zug " + me.F.Move); _seen.Add("gegner " + foe.F.State);
            if (!me.F.Grounded) _seen.Add("luft");
            if (_wait > 0 && --_wait > 0) return;
            if (_release != null) { Down.Remove(_release); _release = null; }
            while (_at < _lines.Length && _wait <= 0)
            {
                string line = _lines[_at++].Trim();
                if (line == "" || line[0] == '#') continue;
                try { Do(line, line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), w, me, foe); }
                catch (Exception e) { Result(false, "Zeile nicht verstanden: " + line + " (" + e.Message + ")"); }
            }
            if (Done) { Down.Clear(); Foe = "still"; _log($"TEST fertig: {Good} ok, {Bad} Fehler"); }
        }

        string Name(string k) => _names.TryGetValue(k, out var v) ? v : k;
        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        void Result(bool ok, string what) { if (ok) Good++; else Bad++; _log($"TEST {(ok ? "ok" : "FEHLER")} [{_case}] {what}"); }

        void Do(string line, string[] a, World w, Slot me, Slot foe)
        {
            switch (a[0])
            {
                case "name": _names[a[1]] = a[2]; break;
                case "fall": _case = line.Substring(5); Down.Clear(); Foe = "still"; break;
                case "setze":
                    w.Spawn(me, new Vec(F(a[1]), 0), 1); w.Spawn(foe, new Vec(F(a[2]), 0), -1);
                    me.F.Safe = foe.F.Safe = 0; foe.F.Percent = F(a[3]);
                    _seen.Clear(); _wait = 8; break;
                case "gegner": Foe = a[1]; break;
                case "halte": Down.Add(Name(a[1])); break;
                case "los": Down.Remove(Name(a[1])); break;
                case "tipp": _release = Name(a[1]); Down.Add(_release); _wait = 3; break;
                case "warte": _wait = int.Parse(a[1]); break;
                case "erwarte": { var s = a[1] == "ich" ? me.F.State : foe.F.State; Result(s.ToString() == a[2], $"{a[1]}: {s}, erwartet {a[2]}"); break; }
                case "gesehen": Result(_seen.Contains(a[1] + " " + a[2]), $"{a[1]} {a[2]} gesehen"); break;
                case "luft": Result(_seen.Contains("luft"), "in der Luft gewesen"); break;
                case "prozent": Result(Math.Abs(foe.F.Percent - F(a[1])) < 0.6f, $"Gegner hat {foe.F.Percent:0.0} %, erwartet {a[1]}"); break;
                default: throw new Exception("unbekannt");
            }
        }
    }
}
