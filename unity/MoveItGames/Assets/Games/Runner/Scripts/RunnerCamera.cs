using UnityEngine;

namespace MoveIt.Games.Runner
{
    /// <summary>
    /// Vrapo!'s camera (2026-12-23). It always looks up the valley (what's lit and built is what faces it); Dino turns round when he has
    /// something to say. The title is close and low, him on the right; the run is higher and further back than it was: 4 m up and 6.6 m
    /// behind, so that his head never stands before the obstacle in his own lane. It goes half his way to the side, so the lanes stay where they are,
    /// and widens a little with speed. A crash comes closer, no turning round.
    /// </summary>
    public sealed class RunnerCamera
    {
        public enum Shot { Title, Run, Down }

        struct Pose
        {
            public Vector3 At, Look;      // from Dino's feet
            public float Fov;
            public static Pose Lerp(in Pose a, in Pose b, float t) => new Pose { At = Vector3.Lerp(a.At, b.At, t), Look = Vector3.Lerp(a.Look, b.Look, t), Fov = Mathf.Lerp(a.Fov, b.Fov, t) };
        }

        // (he stands right of the middle: the camera is to his left, looking past him)
        static readonly Pose Title = new Pose { At = new Vector3(-1.5f, 1.55f, -5.4f), Look = new Vector3(-1.05f, 1.35f, 0f), Fov = 42f };
        static readonly Pose Run = new Pose { At = new Vector3(0f, 4.05f, -6.6f), Look = new Vector3(0f, 0.55f, 5.4f), Fov = 52f };
        static readonly Pose Down = new Pose { At = new Vector3(-1.75f, 2.2f, -5.6f), Look = new Vector3(-1.2f, 0.95f, 0f), Fov = 44f };

        readonly Camera _cam;
        Shot _shot = Shot.Title;
        Pose _from = Title, _now = Title;
        float _blend = 1f, _blendTime = 1f, _shake, _roll, _wide;
        Vector2 _follow;

        public RunnerCamera(Camera cam)
        {
            _cam = cam;
            if (_cam != null) { _cam.farClipPlane = 640f; _cam.nearClipPlane = 0.3f; }
        }

        public void Cut(Shot shot, float seconds)
        {
            _from = _now;
            _shot = shot;
            _blend = seconds <= 0f ? 1f : 0f;
            _blendTime = Mathf.Max(0.01f, seconds);
        }

        public void Shake(float amount) => _shake = Mathf.Max(_shake, amount);

        public void Tick(float dt, Vector3 dino, float speedFraction, float toGo)
        {
            if (_cam == null) return;
            var target = _shot == Shot.Title ? Title : _shot == Shot.Down ? Down : Run;
            _blend = Mathf.Min(1f, _blend + dt / _blendTime);
            _now = Pose.Lerp(_from, target, Mathf.SmoothStep(0f, 1f, _blend));
            bool run = _shot == Shot.Run;
            // half of his sideways way, a quarter of his jumps
            var follow = run ? new Vector2(dino.x * 0.5f, dino.y * 0.25f) : new Vector2(dino.x, 0f);
            _follow = Vector2.Lerp(_follow, follow, 1f - Mathf.Exp(-7f * dt));
            _wide = Mathf.Lerp(_wide, run ? 8f * speedFraction : 0f, 1f - Mathf.Exp(-2f * dt));
            _roll = Mathf.Lerp(_roll, run ? Mathf.Clamp(-toGo * 0.8f, -1.8f, 1.8f) : 0f, 1f - Mathf.Exp(-6f * dt));
            _shake = Mathf.MoveTowards(_shake, 0f, dt * 2f);
            var off = new Vector3(_follow.x, _follow.y, 0f);
            var at = _now.At + off;
            var look = Quaternion.LookRotation(_now.Look + off - at, Vector3.up) * Quaternion.Euler(0f, 0f, _roll);
            if (_shake > 0f) at += look * (Vector3)(Random.insideUnitCircle * (_shake * _shake * 0.28f));
            _cam.transform.SetPositionAndRotation(at, look);
            _cam.fieldOfView = _now.Fov + _wide;
        }
    }
}
