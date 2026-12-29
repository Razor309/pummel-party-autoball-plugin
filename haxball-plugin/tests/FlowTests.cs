using System;
using Scheibenkick.Core;

static partial class Tests
{
    static (World, Match) Game(Action<Params> change = null)
    {
        var p = new Params(); change?.Invoke(p);
        var w = new World(p, FieldKind.Classic); Add(w, 0, 0, 0); Add(w, 0, 0, 1); Add(w, 0, 0, 0);
        var m = new Match(p); m.Start(w); return (w, m);
    }
    static void Run(World w, Match m, double seconds) { for (int i = 0; i < Math.Round(seconds * 60); i++) m.Step(w); }
    /// Puts the ball into a goal. side 1 = right goal = goal for team 0
    static void Shoot(World w, Match m, int side) { w.Ball = new Ball { Pos = new Vec(side * 365, 0), Vel = new Vec(side * 8, 0) }; m.Step(w); }
    static void Touch(World w, Match m) { w.Ball.Vel = new Vec(0, 0.5f); m.Step(w); }

    static void Flow()
    {
        var (w, m) = Game();
        Check("Anstoss: Team 0 beginnt, alle am Startplatz", m.Phase == Phase.Kickoff && w.Barrier == 0 && w.Bodies[0].Pos.X == -277 && w.Bodies[1].Pos.X == 277 && w.Bodies[2].Pos.Y == 55 && w.Bodies[2].Pos.X == -277, $"{m.Phase} {w.Barrier}");
        Run(w, m, 2.9);
        Check("Uhr steht bis zur ersten Beruehrung", m.Phase == Phase.Kickoff && m.Left == 120);
        Run(w, m, 0.2);
        Check("nach 3 s faellt die Sperre und die Uhr laeuft", m.Phase == Phase.Play && w.Barrier == -1 && m.Left < 120, $"{m.Phase} {m.Left:0.00}");
        (w, m) = Game(); Touch(w, m);
        Check("Ballberuehrung gibt das Spiel frei", m.Phase == Phase.Play && w.Barrier == -1);
        Run(w, m, 10); Near("Uhr laeuft im Spiel", m.Left, 110, 0.05);

        byte round = m.Round; float left = m.Left; w.Bodies[0].Pos = new Vec(100, 50);
        Shoot(w, m, 1);
        Check("Tor rechts zaehlt fuer Team 0", m.Phase == Phase.GoalPause && m.Score[0] == 1 && m.Score[1] == 0 && m.Team == 0, $"{m.Phase} {m.Score[0]}:{m.Score[1]}");
        w.Ball = new Ball { Vel = new Vec(-9, 0) }; Run(w, m, 1);
        Check("Torpause: Ball rollt weiter, Uhr steht", w.Ball.Pos.X < -200 && Math.Abs(m.Left - left) < 0.03f, $"{w.Ball.Pos} {m.Left:0.00}");
        Shoot(w, m, -1);
        Check("Tor in der Pause zaehlt nicht", m.Score[1] == 0 && m.Phase == Phase.GoalPause);
        Run(w, m, 1.45); Check("nach 2,45 s noch Pause", m.Phase == Phase.GoalPause);
        Run(w, m, 0.1);
        Check("nach 2,5 s Anstoss fuer das andere Team", m.Phase == Phase.Kickoff && w.Barrier == 1 && m.Round == round + 1 && w.Ball.Pos.Length == 0 && w.Ball.Vel.Length == 0 && w.Bodies[0].Pos.X == -277 && w.Bodies[0].Vel.Length == 0, $"{m.Phase} {w.Barrier} {w.Bodies[0].Pos}");
        Touch(w, m); Shoot(w, m, -1);
        Check("Tor links zaehlt fuer Team 1", m.Score[1] == 1 && m.Team == 1);

        (w, m) = Game();
        for (int i = 0; i < 3; i++) { Touch(w, m); Shoot(w, m, 1); if (i < 2) Run(w, m, 2.55); }
        Check("drittes Tor: erst die Torpause", m.Phase == Phase.GoalPause && m.Score[0] == 3);
        Run(w, m, 2.55); Check("dann ist Schluss, Sieger Team 0", m.Phase == Phase.Over && m.Team == 0);
        round = m.Round; Run(w, m, 20); Check("Ende bleibt Ende", m.Phase == Phase.Over && m.Round == round);

        (w, m) = Game(); Touch(w, m); Shoot(w, m, -1); Run(w, m, 2.55); Touch(w, m); w.Ball = new Ball(); Run(w, m, 119); Check("kurz vor Schluss wird noch gespielt", m.Phase == Phase.Play);
        Run(w, m, 1.1); Check("Zeit um bei Fuehrung: Schluss, Sieger Team 1", m.Phase == Phase.Over && m.Team == 1 && !m.Overtime);

        (w, m) = Game(); Touch(w, m); w.Ball = new Ball(); Run(w, m, 120.1);
        Check("Zeit um bei Gleichstand: Verlaengerung ohne Unterbrechung", m.Phase == Phase.Play && m.Overtime && m.Left < 30 && m.Left > 29.5f, $"{m.Phase} {m.Left:0.00}");
        Shoot(w, m, 1); Run(w, m, 2.55); Check("naechstes Tor gewinnt", m.Phase == Phase.Over && m.Team == 0 && m.Score[0] == 1);
        (w, m) = Game(); Touch(w, m); w.Ball = new Ball(); Run(w, m, 150.2); Check("Verlaengerung ohne Tor: unentschieden", m.Phase == Phase.Over && m.Team == -1);
        (w, m) = Game(p => p[P.OvertimeSeconds] = 0); Touch(w, m); w.Ball = new Ball(); Run(w, m, 120.1); Check("ohne Verlaengerung: sofort unentschieden", m.Phase == Phase.Over && m.Team == -1);

        // Longest case: nobody kicks off, 2:2, nothing more.
        (w, m) = Game(); double t = 0; int goals = 0;
        while (m.Phase != Phase.Over && t < 400)
        {
            if (m.Phase == Phase.Play && goals < 4) { Shoot(w, m, goals++ % 2 == 0 ? 1 : -1); t += 1 / 60.0; }
            else { m.Step(w); t += 1 / 60.0; }
        }
        Check("laengste Partie unter 3 Minuten", t > 150 && t < 180, $"{t:0} s");
    }
}
