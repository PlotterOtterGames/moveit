using UnityEngine;

namespace MoveIt.Games.Volley
{
    public enum VolleyShot { Title, Versus, Play, Winner }

    /// <summary>
    /// Where Volejboll! is seen from. While they play: low behind the team, closer as the ball is set up, and close to the net when it's the others who set theirs, so that one
    /// can read the hitter. It never turns round and never jumps while the ball is up.
    /// </summary>
    public sealed class VolleyCamera
    {
        public readonly Camera Camera;
        /// <summary>The team it stands behind.</summary>
        public int Team;
        VolleyShot _shot = (VolleyShot)(-1);
        float _time, _shake, _fov = 37f, _fovV;
        Vector3 _at, _look, _atV, _lookV;
        float _wide = 1f;

        public VolleyCamera(Camera camera) { Camera = camera; }
        /// <summary>Tests: it stands here.</summary>
        public (Vector3 at, Vector3 look, float fov)? Fixed;
        public void Shake(float much) => _shake = Mathf.Max(_shake, much);
        public VolleyShot Shot => _shot;

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        /// <param name="winners">The middle of who has won, as drawn, and the way they look (-1 toward -z).</param>
        public void Step(VolleyShot shot, VolleyMatch m, Vector3 ball, float dt, Vector3 winners = default, float facing = 1f, bool split = false)
        {
            bool cut = shot != _shot && !(shot == VolleyShot.Play && _shot == VolleyShot.Versus);
            if (shot != _shot) { _shot = shot; _time = 0f; }
            _time += dt;
            _shake = Mathf.MoveTowards(_shake, 0f, dt * 1.6f);
            Vector3 at, look;
            float fov, ease;
            switch (shot)
            {
                case VolleyShot.Title:
                {
                    // from the side, the court on the right of the picture, drifting
                    float a = Mathf.Sin(_time * 0.10f);
                    at = new Vector3(-4.3f + 0.25f * a, 2.95f + 0.12f * Mathf.Sin(_time * 0.07f), -7.3f + 0.4f * a);
                    look = new Vector3(-1.5f + 0.05f * ball.x, 1.62f, 0.2f + 0.04f * ball.z);
                    fov = 41f; ease = 0.6f;
                    break;
                }
                case VolleyShot.Versus:
                {
                    // the others, eye to eye over the net; then back through one's own team to its place behind it
                    float s = Team == 0 ? 1f : -1f, k = Smooth(PairSeconds, 3.0f, _time), slow = Mathf.Min(_time, 1.6f);
                    if (split)
                    {
                        // (two halves: each one's own pair, then a cut to behind them)
                        at = Behind(m, ball, true, out look, out fov);
                        if (_time < HalvesSeconds) { at = new Vector3(0f, 1.05f, s * (-0.10f - 0.10f * _time)); look = new Vector3(0f, 0.62f, s * -3.1f); fov = 48f; }
                        ease = 0f;
                        break;
                    }
                    var close = new Vector3(0.12f * s - 0.15f * slow * s, 1.12f, s * (0.55f - 0.10f * slow));
                    var home = Behind(m, ball, split, out look, out fov);
                    at = Vector3.Lerp(close, home, k) + Vector3.up * (0.7f * Mathf.Sin(k * Mathf.PI));
                    look = Vector3.Lerp(new Vector3(0f, 0.92f, s * 3.3f), look, Mathf.Sqrt(k));
                    fov = Mathf.Lerp(50f, fov, k);
                    ease = 0f;
                    break;
                }
                case VolleyShot.Winner:
                {
                    float k = 1f - Mathf.Exp(-_time * 0.7f);
                    at = winners + new Vector3(0.55f * facing, 0.80f, facing * Mathf.Lerp(4.7f, 4.1f, k));
                    look = winners + new Vector3(0f, 1.20f, 0f);
                    fov = split ? 46f : 36f; ease = 0f;
                    break;
                }
                default:
                    at = Behind(m, ball, split, out look, out fov);
                    ease = 0.34f;
                    break;
            }
            if (Fixed.HasValue) { (at, look, fov) = Fixed.Value; ease = 0f; }
            if (cut || ease <= 0f || dt <= 0f)
            {
                _at = at; _look = look; _fov = fov;
                _atV = _lookV = Vector3.zero; _fovV = 0f;
            }
            else
            {
                _at = Vector3.SmoothDamp(_at, at, ref _atV, ease, 40f, dt);
                _look = Vector3.SmoothDamp(_look, look, ref _lookV, ease * 0.8f, 40f, dt);
                _fov = Mathf.SmoothDamp(_fov, fov, ref _fovV, ease, 100f, dt);
            }
            var t = Camera.transform;
            float w = Time.unscaledTime * 34f, j = _shake * _shake * 0.055f;
            t.position = _at + new Vector3(Mathf.Sin(w), Mathf.Sin(w * 1.31f + 1f), 0f) * j;
            t.rotation = Quaternion.LookRotation(_look - _at, Vector3.up);
            Camera.fieldOfView = _fov;
        }

        /// <summary>How long two halves show their own pairs first.</summary>
        public const float HalvesSeconds = 2.0f;
        /// <summary>One picture: how long the others are looked at before it goes back over the net.</summary>
        public const float PairSeconds = 1.6f;

        /// <summary>Behind its team: the further the ball is in the making, the nearer.</summary>
        Vector3 Behind(VolleyMatch m, Vector3 ball, bool split, out Vector3 look, out float fov)
        {
            float s = Team == 0 ? 1f : -1f, bx = ball.x * s;
            var threat = m.Coming;
            bool ours = threat.Active && m.IsHuman(Team) && threat.Team != Team;
            bool ourAttack = m.Phase == VolleyPhase.Rally && m.Possession == Team && m.TeamTouches >= 1;
            float want = ours ? 1f : 0f, attack = ourAttack ? 1f : 0f;
            _near = Mathf.MoveTowards(_near, want, Time.deltaTime * 2.2f);
            _attack = Mathf.MoveTowards(_attack, attack, Time.deltaTime * 1.7f);
            float n = Smooth(0f, 1f, _near), a = Smooth(0f, 1f, _attack) * (1f - n);
            float hx = ours && threat.Hitter != null ? threat.Hitter.Position.x * VolleyStage.Wide * s : _hx;
            _hx = Mathf.Lerp(_hx, hx, 1f - Mathf.Exp(-5f * Time.deltaTime));
            var at = new Vector3(bx * 0.36f, 2.72f, -10.1f);
            look = new Vector3(bx * 0.44f, 1.26f, 0.6f);
            at = Vector3.Lerp(at, new Vector3(bx * 0.44f, 2.30f, -8.5f), a);
            look = Vector3.Lerp(look, new Vector3(bx * 0.52f, 1.46f, 0.3f), a);
            // (from the court's middle: one's own blocker doesn't stand before their hitter)
            at = Vector3.Lerp(at, new Vector3(_hx * 0.40f - Mathf.Clamp(_hx * 3f, -1.2f, 1.2f), 2.55f, -8.2f), n);
            look = Vector3.Lerp(look, new Vector3(_hx * 0.62f, 1.38f, 1.2f), n);
            // serving: further back, the server whole
            _serve = Mathf.MoveTowards(_serve, m.Phase is VolleyPhase.Serve or VolleyPhase.Toss && m.Server.Team == Team ? 1f : 0f, Time.deltaTime * 1.8f);
            float v = Smooth(0f, 1f, _serve);
            at = Vector3.Lerp(at, new Vector3(bx * 0.50f, 3.0f, -12.0f), v);
            look = Vector3.Lerp(look, new Vector3(bx * 0.50f, 1.12f, -1.0f), v);
            // a point of theirs: to them, who turn round for it
            _joy = Mathf.MoveTowards(_joy, m.Phase == VolleyPhase.PointOver && m.PointWinner == Team && !m.Score.MatchOver ? 1f : 0f, Time.deltaTime * (m.Phase == VolleyPhase.PointOver ? 0.9f : 1.8f));
            float j = Smooth(0.25f, 1f, _joy);
            var pair = (m.Players[2 * Team].Position + m.Players[2 * Team + 1].Position) * 0.5f;
            float px = pair.x * VolleyStage.Wide * s, pz = pair.y * VolleyStage.Long * s;
            at = Vector3.Lerp(at, new Vector3(px * 0.75f, 2.0f, Mathf.Min(pz - 5.4f, -7.2f)), j);
            look = Vector3.Lerp(look, new Vector3(px * 0.9f, 1.05f, pz), j);
            fov = split ? 54f : 38f;
            at.x *= s; at.z *= s; look.x *= s; look.z *= s;
            return at;
        }
        float _near, _attack, _hx, _serve, _joy;
    }
}
