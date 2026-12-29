using System;
using System.Linq;
using Scheibenkick.Core;

static partial class Tests
{
    static void Around()
    {
        // ---- two kick keys in turns: the second one counts although the first is still held
        var w = New(); var d = Add(w, -27, 0); d.In.Kick = true; w.Step();
        w.Ball = new Ball { Pos = d.Pos + new Vec(27, 0) }; w.Step(); Check("nur gehalten: ein Schuss", d.Kicks == 1);
        d.In.Again = true; w.Step(); d.In.Again = false; Check("zweite Taste dazu: zweiter Schuss", d.Kicks == 2, "" + d.Kicks);

        // ---- substitute
        Host H(int a, int b, Action<Params> change = null) { var p = new Params(); change?.Invoke(p); var h = new Host(p, FieldKind.Classic); for (int i = 0; i < a; i++) h.Add(i, 0, true); for (int i = 0; i < b; i++) h.Add(100 + i, 1, true); return h; }
        var host = H(2, 1); bool changed = host.FillUp(); var sub = host.World.Bodies.FirstOrDefault(b => b.Id == Host.Substitute);
        Check("2 gegen 1: das kleinere Team bekommt den Ersatzbot", changed && sub != null && sub.Team == 1 && host.World.Bodies.Count == 4);
        Check("noch einmal aufgerufen aendert sich nichts", !host.FillUp() && host.World.Bodies.Count == 4);
        host.Remove(0); Check("einer geht, 1 gegen 1: Ersatzbot geht auch", host.FillUp() && host.World.Bodies.Count == 2);
        host = H(1, 2); host.FillUp(); host.Remove(100); host.Remove(101); host.Add(7, 0, true); host.FillUp();
        Check("wechselt das kleinere Team, wechselt der Ersatzbot mit", host.World.Bodies.Count(b => b.Id == -1) == 1 && host.World.Bodies.First(b => b.Id == -1).Team == 1);
        Check("gleich viele: kein Ersatzbot", !H(2, 2).FillUp()); Check("abgeschaltet: kein Ersatzbot", !H(2, 1, p => p[P.FillBot] = 0).FillUp());
        host = H(3, 2); host.Match.Start(host.World); host.World.Ball.Vel = new Vec(0, 1); host.Step(); host.World.Ball = new Ball { Pos = new Vec(365, 0), Vel = new Vec(9, 0) }; host.Step();
        for (int i = 0; i < 155; i++) host.Step();
        Check("fehlt einer, kommt der Ersatzbot beim naechsten Anstoss", host.World.Bodies.Count == 6 && host.World.Bodies.First(b => b.Id == -1).Pos.X == 277 && host.World.Bodies.Select(b => b.Pos.ToString()).Distinct().Count() == 6 && host.Match.Phase == Phase.Kickoff);
        Check("Feld nach Spielerzahl", Field.For(new Params(), 2) == FieldKind.Classic && Field.For(new Params(), 6) == FieldKind.Classic && Field.For(new Params(), 7) == FieldKind.Big);

        // ---- camera
        var prm = new Params();
        foreach (float aspect in new[] { 4 / 3f, 16 / 9f, 21 / 9f })
        {
            var f = new Field(prm, FieldKind.Classic); var v = View.Of(prm, f, aspect, false, new Vec(300, 100), new Vec(-200, 0)); var v2 = View.Of(prm, f, aspect, false, new Vec(-300, 0), new Vec(200, 90));
            float hw = v.Height * aspect / 2, low = v.Middle.Y - v.Height / 2, top = v.Middle.Y + v.Height / 2;
            Check($"Kamera {aspect:0.0}, mittleres Feld: alles im Bild, steht still", hw >= 420 && low + 0.15f * v.Height <= -200 && top - 0.08f * v.Height >= 200 && v.Middle.X == 0 && (v.Middle - v2.Middle).Length == 0 && v.Height == v2.Height, $"{v.Height * aspect:0} x {v.Height:0}");
            f = new Field(prm, FieldKind.Big); v = View.Of(prm, f, aspect, false, new Vec(100, 0), new Vec(-20, 0));
            Check($"Kamera {aspect:0.0}, grosses Feld: Mitte zwischen Ball und eigener Scheibe", Math.Abs(v.Middle.X - (hw = Math.Min(40, Math.Max(0, 600 - v.Height * aspect / 2)))) < 0.1f && v.Height * aspect <= 951, $"{v.Middle} {v.Height * aspect:0} x {v.Height:0}");
            v = View.Of(prm, f, aspect, false, new Vec(550, 240), new Vec(500, 200));
            Check($"Kamera {aspect:0.0}, grosses Feld: haelt am Rand an", Math.Abs(v.Middle.X + v.Height * aspect / 2 - 600) < 0.1f && Math.Abs(v.Middle.Y + v.Height * (0.5f - 0.09f) - 270) < 0.1f, v.Middle.ToString());
            v = View.Of(prm, f, aspect, false, new Vec(-540, -230), new Vec(500, 230));
            Check($"Kamera {aspect:0.0}: die eigene Scheibe bleibt im Bild", Math.Abs(v.Middle.X - 500) < v.Height * aspect / 2 - 15 && 230 < v.Middle.Y + v.Height * 0.42f, $"{v.Middle}");
            v = View.Of(prm, f, aspect, true, new Vec(-540, -230), new Vec(500, 230));
            Check($"Kamera {aspect:0.0}: mehrere Spieler an einem Rechner sehen das ganze Feld", v.Height * aspect >= 1200 && v.Middle.X == 0 && v.Middle.Y - v.Height * 0.35f <= -270 && v.Middle.Y + v.Height * 0.42f >= 270);
        }

        // ---- words after a goal, times from the video
        Check("Schriftzug: das erste Wort kommt nach 0,1 s von links, das zweite nach 0,2 s von rechts", Banner.Place(0.09f, true) == -1 && Banner.Place(0.15f, true) > -1 && Banner.Place(0.19f, false) == 1 && Banner.Place(0.25f, false) < 1);
        Check("Schriftzug: steht von 0,75 bis 1,9 s in der Mitte", new[] { 0.75f, 1.2f, 1.89f }.All(t => Math.Abs(Banner.Place(t, true)) < 0.02f && Math.Abs(Banner.Place(t, false)) < 0.02f));
        Check("Schriftzug: geht zur anderen Seite hinaus", Banner.Place(2.2f, true) > 0.1f && Banner.Place(2.2f, false) < -0.1f && Banner.Place(2.5f, true) == 1 && Banner.Place(2.5f, false) == -1);
    }
}
