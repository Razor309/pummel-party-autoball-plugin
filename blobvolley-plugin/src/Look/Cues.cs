using System;
using BlobVolley.Core;

namespace BlobVolley.Look
{
    /// <summary>Notices from one frame to the next what is to be heard. It only compares the state of the match, so a guest,
    /// who gets most of it from the host, hears the same.</summary>
    public sealed class Cues
    {
        const float SameTouch = 0.1f;       // seconds, a corrected touch is not a second one
        const float LateRuling = 0.4f;      // so long after a touch a guest may learn that it was one too many
        const float SameWhistle = 0.5f;     // the end often comes right after the last point

        readonly Match _m;
        Phase _phase;
        int _score, _touches, _hits;
        Vec _ball;
        float _sinceHit = 9, _sinceWhistle = 9;

        /// <summary>How loud the ball was touched in this frame, 0.4 to 1, or 0.</summary>
        public float Hit { get; private set; }
        public bool Whistle { get; private set; }

        public Cues(Match m) { _m = m; Remember(); }

        public void Update(float dt)
        {
            _sinceHit += dt;
            _sinceWhistle += dt;
            int score = _m.Score[0] + _m.Score[1], touches = _m.Touches[0] + _m.Touches[1];
            // One touch too many ends the rally at once, then only the number of touches tells of it.
            bool hit = _m.Hits != _hits && _sinceHit > SameTouch || score > _score && touches > _touches && _sinceHit > LateRuling;
            Hit = hit ? 0.4f + 0.6f * Math.Min(1, Speed() / _m.P[P.HitSpeed]) : 0;
            if (hit) _sinceHit = 0;
            bool startOrEnd = _m.Phase != _phase && (_phase == Phase.Waiting || _m.Phase == Phase.Over);
            Whistle = (score > _score || startOrEnd) && _sinceWhistle > SameWhistle;
            if (Whistle) _sinceWhistle = 0;
            Remember();
        }

        /// Speed of the ball just before the touch, as the blob felt it.
        float Speed() => (_ball - (_m.HitBlob >= 0 ? _m.Blobs[_m.HitBlob].Vel : new Vec())).Length;

        void Remember()
        {
            _hits = _m.Hits; _phase = _m.Phase; _ball = _m.Ball.Vel;
            _score = _m.Score[0] + _m.Score[1]; _touches = _m.Touches[0] + _m.Touches[1];
        }
    }
}
