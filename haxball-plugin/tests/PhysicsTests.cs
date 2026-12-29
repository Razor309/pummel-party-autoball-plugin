using System;
using Scheibenkick.Core;

static partial class Tests
{
    static World New(FieldKind kind = FieldKind.Classic) => new World(new Params(), kind) { Ball = new Ball { Pos = new Vec(0, 0) } };
    static Body Add(World w, float x, float y, int team = 0)
    { var b = new Body { Id = w.Bodies.Count, Team = team, Pos = new Vec(x, y) }; w.Bodies.Add(b); return b; }
    static readonly byte Right = Input.Towards(new Vec(1, 0)), Left = Input.Towards(new Vec(-1, 0)), Up = Input.Towards(new Vec(0, 1));

    static void Physics()
    {
        // ---- running (values of the original, see the table "Feel" in the concept)
        var w = New(); w.Ball.Pos = new Vec(0, 160);
        var d = Add(w, -300, 0); d.In.Dir = Right;
        float last = d.Pos.X, max = 0; int half = 0, most = 0, ninety = 0;
        for (int i = 1; i <= 200; i++)
        {
            w.Step(); float v = d.Pos.X - last; last = d.Pos.X; max = Math.Max(max, v);
            if (half == 0 && v >= 1.25f) half = i; if (most == 0 && v >= 2f) most = i; if (ninety == 0 && v >= 2.25f) ninety = i;
        }
        Near("Hoechsttempo der Scheibe je Schritt", max, 2.5, 0.01);
        Near("halbes Tempo nach Schritten", half, 17, 1); Near("80 % nach Schritten", most, 40, 1); Near("90 % nach Schritten (0,95 s)", ninety, 57, 1);
        d.In.Dir = 0; float from = d.Pos.X;
        w.Step(); for (int i = 0; i < 300; i++) w.Step();
        Near("Ausrollen", d.Pos.X - from, 60, 2);

        w = New(); w.Ball.Pos = new Vec(0, 160); d = Add(w, -300, 0); d.In = new Input { Dir = Right, Kick = true };
        for (int i = 0; i < 200; i++) { last = d.Pos.X; w.Step(); }
        Near("Tempo mit gehaltener Schusstaste", d.Pos.X - last, 1.75, 0.01);

        w = New(); w.Ball.Pos = new Vec(0, 160); d = Add(w, 0, 0); d.In.Dir = Input.Towards(new Vec(1, 1));
        for (int i = 0; i < 60; i++) w.Step();
        Check("schraeg nicht schneller als gerade", d.Vel.Length > 2 && d.Vel.Length < 2.41f, $"{d.Vel.Length:0.00}");

        w = New(); d = Add(w, -277, 0); d.In.Dir = Right; int steps = 0;
        while (w.Ball.Pos.X == 0 && steps < 1000) { w.Step(); steps++; }
        Near("vom Startplatz bis zum Ball in Sekunden", steps / 60.0, 2.1, 0.06);

        // ---- kick
        w = New(); w.Ball.Pos = new Vec(-360, 100); d = Add(w, -360 - 27, 100); d.In.Kick = true; w.Step();
        Check("Schuss meldet sich", d.Fired && d.Kicks == 1);
        float start = -360; for (int i = 1; i < 60; i++) w.Step();
        Near("ruhender Ball 1 s nach dem Schuss", w.Ball.Pos.X - start, 226, 2);
        for (int i = 0; i < 60; i++) w.Step();
        Near("ruhender Ball 2 s nach dem Schuss", w.Ball.Pos.X - start, 350, 2);
        Check("Taste gehalten: nur ein Schuss", d.Kicks == 1 && !d.Fired && !d.Armed);
        w.Ball = new Ball { Pos = d.Pos + new Vec(27, 0) }; w.Step();
        Check("Taste noch immer gehalten: kein zweiter Schuss", d.Kicks == 1 && w.Ball.Vel.Length == 0);
        d.In.Kick = false; w.Step(); d.In.Kick = true; w.Step();
        Check("losgelassen und neu gedrueckt: zweiter Schuss", d.Kicks == 2, "" + d.Kicks);

        foreach (var (gap, hits) in new[] { (3.9f, true), (4.1f, false) })
        {
            w = New(); d = Add(w, -25 - gap, 0); d.In.Kick = true; w.Step();
            Check($"Luecke {gap}: Schuss {(hits ? "trifft" : "geht nicht")}", d.Fired == hits && (w.Ball.Vel.X > 0) == hits);
        }
        w = New(); d = Add(w, -60, 0); d.In = new Input { Dir = Right, Kick = true };
        for (int i = 0; i < 200 && d.Kicks == 0; i++) { w.Step(); if (d.Kicks == 0) Check0(d.Armed, "bereit, solange kein Ball da ist"); }
        Check("Taste halten schiesst beim ersten Kontakt genau einmal", d.Kicks == 1 && w.Ball.Vel.X > 4.9f, $"{w.Ball.Vel.X:0.0}");

        w = New(); d = Add(w, 0, -27); d.In.Kick = true; var other = Add(w, 0, 27, 1); other.In.Kick = true; w.Step();
        Check("zwei Schuesse genau gegeneinander heben sich auf", d.Fired && other.Fired && w.Ball.Vel.Length < 0.01f, w.Ball.Vel.ToString());
        Vec Both(bool swap)
        {
            var q = New(); var a = Add(q, swap ? 0 : -27, swap ? -27 : 0); var b = Add(q, swap ? -27 : 0, swap ? 0 : -27); a.In.Kick = b.In.Kick = true; q.Step(); return q.Ball.Vel;
        }
        Check("zwei Schuesse schraeg: Reihenfolge egal", (Both(false) - Both(true)).Length < 0.001f && Both(false).X > 4 && Both(false).Y > 4, Both(false).ToString());

        w = New(); w.Bodies.Add(d = new Body { Pos = new Vec(-36, 0), Live = false, Fired = true }); w.Step();
        Check("fremder Schuss: 11 Luecke noch erlaubt (unterwegs)", w.Ball.Vel.X > 4.9f && d.Kicks == 1);
        w = New(); w.Bodies.Add(d = new Body { Pos = new Vec(-41, 0), Live = false, Fired = true }); w.Step();
        Check("fremder Schuss: 16 Luecke abgelehnt", w.Ball.Vel.Length == 0 && d.Kicks == 0);

        // ---- collisions
        w = New(); w.Ball = new Ball { Pos = new Vec(100, 157), Vel = new Vec(3, 4) }; w.Step();
        Near("Bande: halbes Tempo quer", w.Ball.Vel.Y, -4 * 0.99 * 0.5, 0.02); Near("Bande: Tempo laengs bleibt", w.Ball.Vel.X, 3 * 0.99, 0.02);
        w = New(); w.Ball = new Ball { Pos = new Vec(355, 100), Vel = new Vec(6, 0) }; w.Step();
        Near("Torlinie neben dem Tor ist Bande", w.Ball.Vel.X, -6 * 0.99 * 0.5, 0.02);

        w = New(); d = Add(w, -26, 0); d.Vel = new Vec(2, 0); w.Step();
        double v0 = 2 * 0.96;
        Near("Scheibe trifft Ball: Tempo des Balls", w.Ball.Vel.X, v0 * 1.25 * 2 / 3, 0.02); Near("Scheibe trifft Ball: Tempo der Scheibe", d.Vel.X, v0 * (1 - 1.25 / 3), 0.02);
        w = New(); w.Ball.Pos = new Vec(0, 160); d = Add(w, -16, 0); other = Add(w, 16, 0, 1); d.Vel = new Vec(2, 0); other.Vel = new Vec(-2, 0); w.Step();
        Check("Scheiben prallen ab, ein Viertel bleibt", Math.Abs(d.Vel.X + 0.25 * v0) < 0.02 && Math.Abs(other.Vel.X - 0.25 * v0) < 0.02 && (other.Pos - d.Pos).Length >= 29.99f, $"{d.Vel.X:0.00} / {other.Vel.X:0.00}");

        w = New(); w.Ball = new Ball { Pos = new Vec(345, 64), Vel = new Vec(9, 0) };
        for (int i = 0; i < 3; i++) w.Step();
        Check("Pfosten wirft den Ball zurueck", w.Ball.Vel.X < 0 && w.Field.GoalSide(w.Ball.Pos) == 0, w.Ball.Vel.ToString());
        w = New(); w.Ball = new Ball { Pos = new Vec(300, 0), Vel = new Vec(9, 0) }; int goalAt = 0;
        for (int i = 1; i <= 158; i++) { w.Step(); if (goalAt == 0 && w.Field.GoalSide(w.Ball.Pos) == 1) goalAt = i; }
        Check("Ball ins Tor: bleibt in der Torpause beim Netz", goalAt > 0 && w.Ball.Pos.X > 355 && w.Ball.Vel.Length < 0.5f, $"nach {goalAt}, {w.Ball.Pos}");
        Check("Tor zaehlt erst, wenn die Ballmitte ueber der Linie ist", w.Field.GoalSide(new Vec(369.9f, 0)) == 0 && w.Field.GoalSide(new Vec(370.1f, 0)) == 1 && w.Field.GoalSide(new Vec(-371, 5)) == -1);

        // ---- limits for discs
        w = New(); w.Ball.Pos = new Vec(0, 160); d = Add(w, 300, 120); d.In.Dir = Right; for (int i = 0; i < 300; i++) w.Step();
        Near("Scheibe laeuft ueber die Torlinie hinaus bis", d.Pos.X, 405, 0.01);
        d.In.Dir = Up; for (int i = 0; i < 300; i++) w.Step();
        Near("Scheibe laeuft ueber die Seitenlinie hinaus bis", d.Pos.Y, 185, 0.01);
        w = New(); w.Ball.Pos = new Vec(0, 160); d = Add(w, 395, 0); d.In.Dir = Up; for (int i = 0; i < 200; i++) w.Step();
        Check("Scheibe faehrt durch das Netz", d.Pos.Y > 150, d.Pos.ToString());
        w = New(); w.Ball.Pos = new Vec(0, 160); d = Add(w, 340, 64); d.In.Dir = Right; for (int i = 0; i < 20; i++) w.Step();
        Check("Pfosten haelt auch Scheiben auf", (d.Pos - new Vec(370, 64)).Length >= 22.9f && d.Pos.X < 360, d.Pos.ToString());

        // ---- kickoff barrier
        foreach (var (team, dir) in new[] { (0, Right), (1, Left) })
        {
            float s = team == 0 ? -1 : 1;
            w = New(); w.Barrier = 1 - team; d = Add(w, s * 277, 0, team); d.In.Dir = dir; for (int i = 0; i < 400; i++) w.Step();
            Near($"Anstosssperre Team {team}: Gegner bleibt vor dem Kreis", d.Pos.X * s, 90, 0.1);
            w = New(); w.Barrier = 1 - team; d = Add(w, s * 277, 120, team); d.In.Dir = dir; for (int i = 0; i < 400; i++) w.Step();
            Near($"Anstosssperre Team {team}: Gegner bleibt vor der Mittellinie", d.Pos.X * s, 15, 0.1);
            w = New(); w.Barrier = team; w.Ball.Pos = new Vec(0, 160); d = Add(w, s * 277, 0, team); d.In.Dir = dir; for (int i = 0; i < 400; i++) w.Step();
            Near($"Anstosssperre Team {team}: wer anstoesst, darf in den Kreis", -d.Pos.X * s, 60, 0.1);
            w = New(); w.Barrier = team; w.Ball.Pos = new Vec(0, 160); d = Add(w, s * 277, 110, team); d.In.Dir = dir; for (int i = 0; i < 400; i++) w.Step();
            Near($"Anstosssperre Team {team}: aber nicht daran vorbei", d.Pos.X * s, 15, 0.1);
        }

        // ---- nothing breaks
        w = New(); d = Add(w, -40, 0.3f); d.In.Dir = Right; other = Add(w, 40, -0.3f, 1); other.In.Dir = Left; float fastest = 0; bool slipped = false;
        for (int i = 0; i < 400; i++) { w.Step(); fastest = Math.Max(fastest, w.Ball.Vel.Length); slipped |= Math.Abs(w.Ball.Pos.Y) > 15; }
        Check("eingeklemmter Ball rutscht zur Seite weg, ohne Ausreisser", slipped && fastest < 5, $"schnellstes {fastest:0.0}");

        var rnd = new Random(7); int outside = 0, broken = 0; fastest = 0; int goals = 0;
        foreach (FieldKind kind in Enum.GetValues(typeof(FieldKind)))
            for (int game = 0; game < 20; game++)
            {
                w = New(kind); for (int i = 0; i < 8; i++) Add(w, rnd.Next(-300, 300), rnd.Next(-100, 100), i % 2);
                for (int i = 0; i < 3000; i++)
                {
                    if (i % 20 == 0) foreach (var b in w.Bodies) { b.In.Dir = rnd.Next(3) == 0 ? (byte)rnd.Next(241) : Input.Towards(w.Ball.Pos - b.Pos); b.In.Kick = rnd.Next(2) == 0; }
                    if (i % 300 == 0) w.Ball.Vel = new Vec(rnd.Next(-15, 16), rnd.Next(-15, 16));
                    w.Step(); fastest = Math.Max(fastest, w.Ball.Vel.Length); Vec q = w.Ball.Pos; var f = w.Field;
                    bool inField = Math.Abs(q.X) <= f.HalfLength + 0.01f && Math.Abs(q.Y) <= f.HalfWidth - 9.99f, inNet = Math.Abs(q.X) >= f.HalfLength - 0.01f && Math.Abs(q.X) <= f.HalfLength + 20.01f && Math.Abs(q.Y) <= f.GoalHalf - 9.99f;
                    if (!inField && !inNet) outside++;
                    if (!q.IsFinite || !w.Ball.Vel.IsFinite) broken++;
                    foreach (var b in w.Bodies) if (!b.Pos.IsFinite || Math.Abs(b.Pos.X) > f.OuterX - 14.99f || Math.Abs(b.Pos.Y) > f.OuterY - 14.99f) broken++;
                    if (f.GoalSide(q) != 0) { goals++; w.Ball = new Ball(); }
                }
            }
        Check("180.000 Schritte Gewuehl: Ball nie ausserhalb", outside == 0 && goals > 20, $"{outside} Mal, {goals} Tore");
        Check("180.000 Schritte Gewuehl: nichts kaputt, Grenztempo haelt", broken == 0 && fastest > 5 && fastest <= 15.01f, $"{broken} Mal, schnellstes {fastest:0.0}");
    }

    static void Check0(bool ok, string what) { if (!ok) Check(what, false); }
}
