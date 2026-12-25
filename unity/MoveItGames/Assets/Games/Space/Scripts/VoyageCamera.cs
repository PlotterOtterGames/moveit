using UnityEngine;

namespace MoveIt.Games.Space
{
    /// <summary>
    /// The eye of the voyage (2026-12-24): far enough back that one always sees the world is round and the night goes on behind it. On foot it looks down over the bend, flying it comes after, on a launch
    /// it lies in his wake. Whatever turns under him, it comes round softly, never quicker than one can follow.
    /// </summary>
    public sealed class VoyageCamera
    {
        public enum Shot { Title, Foot, Fly, Space, Launch, Away, Warp, Whole }

        public readonly Camera Cam;
        Quaternion _frame = Quaternion.identity;
        Vector3 _at;
        float _yaw, _pitch, _far, _lift, _side, _fov, _roll, _shake;
        Shot _shot;
        bool _cut = true;

        public VoyageCamera(Camera cam) { Cam = cam; cam.nearClipPlane = 0.3f; cam.farClipPlane = 2600f; }

        public void To(Shot s, bool cut = false) { _shot = s; if (cut) _cut = true; }
        public Shot Now => _shot;
        /// <summary>The world has moved from under him (from one star to the next): the eye with it.</summary>
        public void Shift(Vector3 by) => _at += by;
        public void Shake(float much) => _shake = Mathf.Max(_shake, much);

        /// <param name="radius">The world he is on (its bend is what the eye looks over), 0: none.</param>
        /// <param name="v">Its planets are no place for an eye.</param>
        public void Follow(float dt, Vector3 at, Vector3 ahead, Vector3 up, float radius, float high, float lean, float slope, float quick, Voyage v)
        {
            float d = Mathf.Rad2Deg, dip = radius > 0f ? Mathf.Acos(radius / (radius + Mathf.Max(0f, high) + 5f)) * d : 0f;
            float yaw = 0f, pitch, far, side = 0f, lift, fov, most;
            switch (_shot)
            {
                case Shot.Title: yaw = 154f; pitch = 9f; far = 7.4f; side = -15f; lift = 3f; fov = 46f; most = 400f; break;
                case Shot.Foot: pitch = Mathf.Clamp(dip * 0.62f + 8f, 18f, 34f) - Mathf.Clamp(slope * d * 0.4f, -8f, 8f); far = 9.9f; lift = 9.5f; fov = 54f; most = 150f; break;
                case Shot.Fly: pitch = Mathf.Clamp(dip * 0.5f + 8f, 13f, 30f) - Mathf.Clamp(slope * d * 0.42f, -10f, 14f); far = 9.4f + 2f * quick; lift = 6f; fov = 56f + 8f * quick; most = 150f; break;
                case Shot.Launch: pitch = 7f; far = 9.5f; lift = 5f; fov = 62f + 14f * quick; most = 190f; break;
                case Shot.Warp: pitch = 3f; far = 8.6f; lift = 2.5f; fov = 60f + 26f * quick; most = 110f; break;
                // (from before him, looking back: what he has woken grows small behind him)
                case Shot.Away: yaw = 166f; pitch = 10f; far = 19f; lift = -6f; fov = 62f; most = 160f; break;
                // (all of a world from over him: the tests' pictures)
                case Shot.Whole: yaw = 24f; pitch = 52f; far = radius * 2.5f; lift = -8f; fov = 50f; most = 400f; break;
                default: pitch = 6f; far = 11.5f + 2f * quick; lift = 6f; fov = 64f + 8f * quick; most = 130f; break;
            }
            var flat = ahead - up * Vector3.Dot(ahead, up);
            var to = Quaternion.LookRotation(flat.sqrMagnitude > 1e-4f ? flat.normalized : Globe.Side(up), up);
            if (_cut) { _frame = to; _at = at; _yaw = yaw; _pitch = pitch; _far = far; _side = side; _lift = lift; _fov = fov; _roll = 0f; _cut = false; }
            float Eased(float s) => 1f - Mathf.Exp(-dt / s);
            float turn = Quaternion.Angle(_frame, to);
            _frame = Quaternion.RotateTowards(_frame, to, Mathf.Min(turn * Eased(_shot == Shot.Foot ? 0.20f : 0.17f), most * dt));
            // (a little behind him when he is flung off, soon back)
            _at = Vector3.Lerp(_at, at, Eased(_shot is Shot.Launch or Shot.Away ? 0.10f : _shot == Shot.Warp ? 0.012f : 0.045f));
            if ((_at - at).magnitude > 9f) _at = at + (_at - at).normalized * 9f;
            float slow = _shot is Shot.Title ? 0.9f : 0.42f;
            _yaw = Mathf.LerpAngle(_yaw, yaw, Eased(_shot == Shot.Away ? 0.34f : 0.60f));
            _pitch = Mathf.Lerp(_pitch, pitch, Eased(slow));
            _far = Mathf.Lerp(_far, far, Eased(0.5f));
            _side = Mathf.Lerp(_side, side, Eased(0.6f));
            _lift = Mathf.Lerp(_lift, lift, Eased(0.55f));
            _fov = Mathf.Lerp(_fov, fov, Eased(0.35f));
            _roll = Mathf.Lerp(_roll, lean * d * 0.26f, Eased(0.18f));
            _shake = Mathf.MoveTowards(_shake, 0f, dt * 2.4f);

            var u = _frame * Vector3.up;
            var round = Quaternion.AngleAxis(_yaw, u) * (_frame * Vector3.forward);
            var look = Quaternion.AngleAxis(_pitch, Vector3.Cross(u, round)) * round;
            var eye = _at - look * _far;
            // never in the ground, whichever world's
            if (v != null)
                foreach (var s in v.Stops)
                {
                    var from = eye - s.At;
                    if (from.sqrMagnitude > (s.Radius + 14f) * (s.Radius + 14f)) continue;
                    var n = from.normalized;
                    float least = s.Radius + Mathf.Max(0f, s.Ground.Height(n)) + 1.6f;
                    if (from.magnitude < least) eye = s.At + n * least;
                }
            var rot = Quaternion.LookRotation((_at - eye).normalized, u) * Quaternion.Euler(-_lift, _side, 0f) * Quaternion.Euler(0f, 0f, -_roll);
            if (_shake > 0f)
            {
                float t = Time.time * 31f, q = _shake * _shake;
                rot *= Quaternion.Euler(q * 1.6f * Mathf.Sin(t), q * 1.2f * Mathf.Sin(t * 1.3f + 1f), q * 2f * Mathf.Sin(t * 0.9f + 2f));
            }
            Cam.transform.SetPositionAndRotation(eye, rot);
            Cam.fieldOfView = _fov;
        }
    }
}
