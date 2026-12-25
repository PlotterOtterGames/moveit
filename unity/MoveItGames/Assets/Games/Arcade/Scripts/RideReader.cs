using UnityEngine;

namespace MoveIt.Games.Arcade
{
    /// <summary>
    /// The camera's body as a rider: the hands and elbows measured from the shoulders in torso lengths, how low the shoulders are under where they are when one stands (or sits: the ride can be
    /// ridden from the couch). The standing height is learnt as they get in and follows slow changes. No engine objects: tested on simulated bodies.
    /// </summary>
    public sealed class RideReader
    {
        /// <summary>A wrist less sure than this isn't used; the standing height follows this share a second.</summary>
        public float Sure = 0.40f, Follow = 0.30f;
        /// <summary>A hand's single jump longer than this (torso lengths in one picture) waits for the next picture to agree.</summary>
        public float Jump = 0.85f;
        /// <summary>Low and still that long (s): sitting, no duck.</summary>
        public float SitsAfter = 3f;

        float _y0, _unit;
        double _last = -10;
        bool _ready;
        float _low, _lowAt;
        readonly Vector2[] _hand = new Vector2[2], _odd = new Vector2[2];
        readonly bool[] _has = new bool[2], _jumped = new bool[2];

        public bool Ready => _ready;
        /// <summary>The torso's length in the picture (view units), slowly followed.</summary>
        public float Unit => _unit;

        public void Reset() { _ready = false; _has[0] = _has[1] = _jumped[0] = _jumped[1] = false; _last = -10; }

        /// <summary>One picture: view units, y up, x as on the screen (the player's right hand on the right). Shoulders' and hips' middles, wrists, elbows, how sure of each wrist.</summary>
        public RidePose Read(double t, Vector2 shoulders, Vector2 hips, Vector2 wristL, float sureL, Vector2 wristR, float sureR, Vector2 elbowL, Vector2 elbowR)
        {
            float torso = Mathf.Max(0.02f, Vector2.Distance(shoulders, hips)), dt = Mathf.Clamp((float)(t - _last), 0f, 0.2f);
            if (!_ready || t - _last > 1.5) { _y0 = shoulders.y; _unit = torso; _ready = true; dt = 0f; }
            _last = t;
            float down = (_y0 - shoulders.y) / _unit;
            // bent forward the torso looks short: its length is only learnt while one is up
            if (down < 0.12f)
            {
                _unit += (torso - _unit) * Mathf.Min(1f, 1.2f * dt);
                // up: at once (nobody grows, so they had been low); down: slowly
                float to = shoulders.y;
                _y0 += (to - _y0) * Mathf.Min(1f, (to > _y0 ? 2.2f : Follow) * dt);
            }
            // low and still for longer than any bar takes: they have sat down, that's their height now
            _low = down < 0.12f || Mathf.Abs(shoulders.y - _lowAt) > 0.10f * _unit ? 0f : _low + dt;
            if (_low <= 0f) _lowAt = shoulders.y;
            if (_low > SitsAfter) { _y0 += (shoulders.y - _y0) * Mathf.Min(1f, 2f * dt); _unit += (torso - _unit) * Mathf.Min(1f, 1.2f * dt); }
            var p = new RidePose { T = t, Down = down, Lean = (shoulders.x - hips.x) / _unit };
            p.HandL = Hand(0, (wristL - shoulders) / _unit, sureL, out p.SureL);
            p.HandR = Hand(1, (wristR - shoulders) / _unit, sureR, out p.SureR);
            p.ElbowL = (elbowL - shoulders) / _unit;
            p.ElbowR = (elbowR - shoulders) / _unit;
            return p;
        }

        /// <summary>The pose model now and then throws a hand somewhere else for one picture: a far jump counts once the next picture says so too.</summary>
        Vector2 Hand(int i, Vector2 at, float sure, out bool ok)
        {
            ok = sure >= Sure;
            if (!ok) return _has[i] ? _hand[i] : at;
            if (_has[i] && Vector2.Distance(at, _hand[i]) > Jump && !(_jumped[i] && Vector2.Distance(at, _odd[i]) < 0.6f))
            {
                _jumped[i] = true;
                _odd[i] = at;
                return _hand[i];
            }
            _jumped[i] = false;
            _has[i] = true;
            return _hand[i] = at;
        }
    }
}
