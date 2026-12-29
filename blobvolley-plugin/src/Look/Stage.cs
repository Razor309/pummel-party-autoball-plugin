using System;
using System.Collections.Generic;
using BlobVolley.Core;

namespace BlobVolley.Look
{
    public enum Pic { White, Beach, Blob, Shine, Ball, BallShade, Shadow, Pole, NetShadow, Post, Drop, Dot, Count }

    public struct Rgba
    {
        public float R, G, B, A;
        public Rgba(float r, float g, float b, float a = 1) { R = r; G = g; B = b; A = a; }

        /// <summary>For a graphics card that mixes light instead of colour values: other opacity, same look.</summary>
        public Rgba ForLinear()
        {
            if (A <= 0 || A >= 1) return this;
            return new Rgba(R, G, B, (float)(R + G + B < 1.5f ? 1 - Math.Pow(1 - A, 2.2) : Math.Pow(A, 1.6)));
        }
    }

    /// <summary>One flat picture in the scene. At is its middle, Size its full size, Angle in degrees. Higher Order covers lower.</summary>
    public sealed class Piece
    {
        public Pic Pic;
        public Vec At, Size;
        public float Angle, Bulge;
        public Rgba Tint = new Rgba(1, 1, 1);
        public int Order;
        public bool On = true;

        /// <summary>A blob consists of several rows, so that it can bulge. All others are plain rectangles.</summary>
        public int Rows => Pic == Pic.Blob || Pic == Pic.Shine ? 16 : 1;

        /// <summary>Corner of the picture relative to At, before turning. side = 0 or 1.</summary>
        public Vec Corner(int row, int side)
        {
            float x = (side - 0.5f) * Size.X, y = (row / (float)Rows - 0.5f) * Size.Y;
            if (Rows == 1) return new Vec(x, y);
            float sole = Stage.BlobMiddle;
            return BlobShape.Bulged(new Vec(x, y + sole), Bulge) - new Vec(0, sole);
        }
    }

    /// <summary>Everything to be seen of a match except for texts: a list of flat pictures, updated for every frame. Knows nothing of Unity,
    /// so the picture can also be computed without the game (tests/Preview.cs).</summary>
    public sealed class Stage
    {
        /// <summary>The picture of a blob is a little larger than the blob. BlobMiddle = its middle above the sole.</summary>
        public const float BlobPicWidth = 1.8f, BlobPicHeight = 2f, BlobMiddle = 0.9f;
        /// <summary>The beach is painted wider than any screen.</summary>
        public const float BeachAspect = 2.4f;
        public const int TextOrder = 100;           // texts lie above all pictures

        /// <summary>Where the points are shown: distance of their middle from the side and from the top, 1 = height of the picture.
        /// The clock of the game sits in the top right corner, its cards at the bottom.</summary>
        public const float ScoreInset = 0.22f, ScoreTop = 0.08f;

        const float Edge = 1.333f;                  // room beside the walls, both sides together
        const float Spin = 430f, ServeSpin = 230f;  // degrees per second at hitting speed and while the ball hangs
        const float DropLife = 0.4f;
        const int Drops = 24, DropsPerTouch = 6;

        sealed class Drop { public Piece Piece; public Vec Vel; public float Age = DropLife; }

        static readonly Rgba[] TeamColor = { new Rgba(0.25f, 0.55f, 1f), new Rgba(1f, 0.5f, 0.12f) };

        public readonly List<Piece> Pieces = new List<Piece>();
        /// <summary>What is to be heard in this frame.</summary>
        public readonly Cues Cues;
        readonly Match _m;
        readonly Rgba[] _colors;
        readonly Piece _beach, _ball, _ballShade, _ballShadow, _marker;
        readonly Piece[] _blobs, _shines, _shadows, _lines = new Piece[2];
        readonly Piece[][] _dots = new Piece[2][];
        readonly Wobble[] _wobble;
        readonly Drop[] _drops = new Drop[Drops];
        readonly Random _random = new Random(1);
        int _nextDrop;
        float _time, _spinSide = -1;

        public Stage(Match m, Rgba[] colors)
        {
            _m = m;
            _colors = colors;
            Cues = new Cues(m);
            float r = m.P[P.BallRadius], net = m.P[P.NetHeight];
            int n = colors.Length;

            _beach = Add(Pic.Beach, 0, new Vec(), new Vec());
            Add(Pic.NetShadow, 1, new Vec(1.55f, 0.15f), new Vec(2.6f, 2.9f));
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? m.Field.Left - 0.09f : m.Field.Right + 0.09f;
                Add(Pic.Post, 4, new Vec(x, 1.3f), new Vec(0.18f, 3.4f));
                _lines[side] = Add(Pic.White, 3, new Vec(x, 3f), new Vec(0.05f, 1), new Rgba(1, 1, 1, 0.3f));
            }

            _shadows = new Piece[n]; _blobs = new Piece[n]; _shines = new Piece[n]; _wobble = new Wobble[n];
            for (int i = 0; i < n; i++)
            {
                _shadows[i] = Add(Pic.Shadow, 2, new Vec(), new Vec(1.9f, 0.5f), new Rgba(0, 0, 0, 0.45f));
                _blobs[i] = Add(Pic.Blob, 10 + 2 * i, new Vec(), new Vec(BlobPicWidth, BlobPicHeight), colors[i]);
                _shines[i] = Add(Pic.Shine, 11 + 2 * i, new Vec(), new Vec(BlobPicWidth, BlobPicHeight));
            }
            _ballShadow = Add(Pic.Shadow, 2, new Vec(), new Vec(2.1f * r, 0.55f * r), new Rgba(0, 0, 0, 0.45f));
            Add(Pic.Pole, 30, new Vec(0, (net - 4) / 2), new Vec(2 * Field.NetRadius, net + 4));    // down to below the picture
            _ball = Add(Pic.Ball, 40, new Vec(), new Vec(2 * r, 2 * r));
            _ballShade = Add(Pic.BallShade, 41, new Vec(), new Vec(2 * r, 2 * r));
            for (int i = 0; i < Drops; i++) _drops[i] = new Drop { Piece = Add(Pic.Drop, 42, new Vec(), new Vec(0.16f, 0.16f)) };

            int allowed = (int)Math.Round(m.P[P.Touches]);
            for (int team = 0; team < 2; team++)
            {
                _dots[team] = new Piece[allowed];
                for (int i = 0; i < allowed; i++) _dots[team][i] = Add(Pic.Dot, 45, new Vec(), new Vec());
            }
            _marker = Add(Pic.White, 50, new Vec(), new Vec(0.18f, 0.18f));
        }

        Piece Add(Pic pic, int order, Vec at, Vec size, Rgba? tint = null)
        {
            var p = new Piece { Pic = pic, Order = order, At = at, Size = size, Tint = tint ?? new Rgba(1, 1, 1) };
            Pieces.Add(p);
            return p;
        }

        /// <summary>Height of the picture: 12 units like the original, more if the field would not fit otherwise.</summary>
        public static float High(Field f, float aspect) => Math.Max(12f, (f.Right - f.Left + Edge) / aspect);

        /// <summary>Middle of the picture. The ground lies at 5/6 of the height, seen from the top.</summary>
        public static Vec Middle(Field f, float high) => new Vec((f.Left + f.Right) / 2, high / 3);

        public void Update(float dt, float aspect)
        {
            Cues.Update(dt);
            float game = dt * _m.Rate / _m.P[P.Rate];                               // a faster game also looks faster
            _time += game;
            float high = High(_m.Field, aspect), top = high * 5 / 6;
            _beach.At = Middle(_m.Field, high);
            _beach.Size = new Vec(high * Math.Max(BeachAspect, aspect), high);
            foreach (var line in _lines) { line.At.Y = (3f + top) / 2; line.Size.Y = top - 3f; }

            for (int i = 0; i < _blobs.Length; i++)
            {
                BlobState blob = _m.Blobs[i];
                Vec at = _m.ShownBlob(i);
                _blobs[i].On = _shines[i].On = _shadows[i].On = at.Y > -10;         // far below: its player has left
                _wobble[i].Update(blob.Vel, blob.Grounded, game);
                _blobs[i].Bulge = _shines[i].Bulge = _wobble[i].Amount;
                _blobs[i].At = _shines[i].At = at + new Vec(0, BlobMiddle);
                Cast(_shadows[i], at.X, at.Y);
            }

            bool shown = _m.Phase != Phase.Waiting;
            Vec ball = _m.ShownBall;
            _ball.On = _ballShade.On = _ballShadow.On = _marker.On = shown;
            _ball.At = _ballShade.At = ball;
            Cast(_ballShadow, ball.X, ball.Y - _m.P[P.BallRadius]);
            float vx = _m.ShownBallVel.X;
            if (Math.Abs(vx) > 0.1f) _spinSide = vx > 0 ? -1 : 1;
            float spin = _m.Phase == Phase.Serve ? ServeSpin : Spin * _m.ShownBallVel.Length / _m.P[P.HitSpeed];
            _ball.Angle = (_ball.Angle + _spinSide * spin * game) % 360;

            _marker.At = new Vec(ball.X, top - 0.15f);
            float light = (int)(_time * 2) % 2 == 0 ? 1 : 0;
            _marker.Tint = new Rgba(light, light, light);

            for (int team = 0; team < 2; team++)
                for (int i = 0; i < _dots[team].Length; i++)
                {
                    // Below the points of the team, the first one always on the outside.
                    float x = aspect / 2 - ScoreInset + 0.036f * ((_dots[team].Length - 1) / 2f - i);
                    _dots[team][i].At = Middle(_m.Field, high) + new Vec((team == 0 ? -x : x), 0.5f - ScoreTop - 0.08f) * high;
                    _dots[team][i].Size = new Vec(0.028f, 0.028f) * high;
                    _dots[team][i].Tint = i < _m.Touches[team] ? TeamColor[team] : new Rgba(1, 1, 1, 0.6f);
                }

            Splash(ball, game);
        }

        /// <summary>As in the original: the shadow moves a quarter of the height to the right and slightly up.</summary>
        static void Cast(Piece shadow, float x, float height) => shadow.At = new Vec(x + height / 4 + 0.25f, -0.02f + height / 16);

        /// <summary>A few drops in the colour of the blob that touched the ball.</summary>
        void Splash(Vec ball, float dt)
        {
            if (Cues.Hit > 0 && _m.HitBlob >= 0)
            {
                Vec from = _m.Blobs[_m.HitBlob].Pos + new Vec(0, 1), away = (ball - from).NormalizedOr(new Vec(0, 1));
                Vec at = ball - away * _m.P[P.BallRadius];
                for (int i = 0; i < DropsPerTouch; i++)
                {
                    var d = _drops[_nextDrop++ % Drops];
                    d.Age = 0;
                    d.Piece.At = at;
                    d.Piece.Tint = _colors[_m.HitBlob];
                    d.Vel = new Vec(6f * (float)(_random.NextDouble() - 0.5), 2f + 4f * (float)_random.NextDouble());
                }
            }
            foreach (var d in _drops)
            {
                d.Piece.On = d.Age < DropLife;
                if (!d.Piece.On) continue;
                d.Age += dt;
                d.Vel.Y -= 25f * dt;
                d.Piece.At += d.Vel * dt;
                float size = 0.2f * (1 - 0.6f * d.Age / DropLife);
                d.Piece.Size = new Vec(size, size);
            }
        }
    }
}
