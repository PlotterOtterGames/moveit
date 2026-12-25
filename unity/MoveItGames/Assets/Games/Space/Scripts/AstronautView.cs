
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Space
{
    /// <summary>
    /// The astronaut as one sees him: the chibi in his suit, jetpack and helmet (art/chibi). He runs, leaps, floats and flies by code, one posture melting into the next;
    /// with the jetpack on, his arms are the player's wings. His face and head follow what there is to see.
    /// </summary>
    public sealed class AstronautView
    {
        /// <summary>His size (the chibi is a metre and a half), how far his hips are over his feet.</summary>
        public const float Size = 1.35f, Hips = 0.70f * Size;

        public readonly Transform Root;
        readonly Transform _body;
        readonly Chibi _chibi;
        readonly Material _glass, _bits;
        readonly Mesh _dome, _bead;
        readonly Vector3[] _arm = { new Vector3(-0.3f, -1f, 0f), new Vector3(0.3f, -1f, 0f) };
        readonly float[] _thigh = new float[2], _knee = new float[2];
        float _step, _pitch, _roll, _lift, _squash, _squashSpeed, _flame, _cheer, _yaw, _nod, _faceFor;
        Chibi.Face _face;

        public AstronautView(Material glass, Material toy, Transform parent)
        {
            Root = new GameObject("Astronaut").transform;
            Root.SetParent(parent, false);
            _body = new GameObject("Body").transform;
            _body.SetParent(Root, false);
            _chibi = Chibi.Create("Chibi", Look(), _body);
            _chibi.transform.localPosition = new Vector3(0f, -Hips, 0f);
            _chibi.transform.localScale = Vector3.one * Size;
            _chibi.VertexLit = true;
            _chibi.SetFace(_face = Chibi.Face.Smile);
            _glass = new Material(glass);
            _glass.SetColor("_ShellColor", Hex("#F6F3EE"));
            _glass.SetColor("_RimColor", Hex("#FF5A4E"));
            _dome = Dome();
            _bead = Dome();
            // (white, for the coat to colour: Tundu/YjetToy's corners)
            int many = _bead.vertexCount;
            var white = new Color[many];
            var open = new Vector2[many];
            var coat = new Vector2[many];
            for (int i = 0; i < many; i++) { white[i] = Color.white; open[i] = new Vector2(1f, 0f); coat[i] = new Vector2(0.45f, 0.5f); }
            _bead.colors = white;
            _bead.uv = open;
            _bead.uv2 = coat;
            var g = new GameObject("Helmet").transform;
            g.SetParent(_chibi.transform, false);
            g.localPosition = new Vector3(0f, 1.21f, 0.02f);
            g.localScale = new Vector3(0.46f, 0.45f, 0.44f);
            g.gameObject.AddComponent<MeshFilter>().sharedMesh = _dome;
            var r = g.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = _glass;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            // ears and an aerial with a ball: a face from behind, too
            _bits = new Material(toy);
            _bits.SetColor("_Coat", Hex("#FF5A4E"));
            foreach (var (x, y, z, s) in new[] { (-1.0f, -0.02f, -0.12f, 0.30f), (1.0f, -0.02f, -0.12f, 0.30f), (0.52f, 1.32f, -0.10f, 0.17f) }) Ball(g, new Vector3(x, y, z), new Vector3(x > 0.9f || x < -0.9f ? s * 0.55f : s, s, s));
            Ball(g, new Vector3(0.47f, 1.08f, -0.10f), new Vector3(0.035f, 0.26f, 0.035f));
            foreach (var t in _chibi.GetComponentsInChildren<Transform>(true))
                if (t.name == "Head" && t.childCount > 0 && t.GetComponent<Renderer>() == null) { g.SetParent(t, true); break; }
        }

        void Ball(Transform on, Vector3 at, Vector3 size)
        {
            var go = new GameObject("Bit");
            go.transform.SetParent(on, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = _bead;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _bits;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static ChibiLook Look() => new ChibiLook { Name = "Explorer", Hair = "Short_Hat", Top = "SpaceSuit", Bottom = "SpacePants", Shoes = "SpaceBoots", Back = "Jetpack" }
            .Paint("hair", "#2A1A14").Paint("top", "#F6F3EE").Paint("top_accent", "#FF5A4E").Paint("top_trim", "#B9BDCC").Paint("bottom", "#F6F3EE").Paint("bottom_accent", "#FF5A4E")
            .Paint("shoes", "#F6F3EE").Paint("shoes_accent", "#FF5A4E").Paint("soles", "#3A3E5C").Paint("back", "#FFC93C").Paint("back_accent", "#5A6178");

        static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        static Mesh Dome()
        {
            const int n = 28, m = 18;
            var v = new Vector3[(n + 1) * (m + 1)];
            var t = new int[n * m * 6];
            for (int i = 0; i <= m; i++)
                for (int j = 0; j <= n; j++)
                {
                    float a = Mathf.PI * i / m, b = 2f * Mathf.PI * j / n;
                    v[i * (n + 1) + j] = new Vector3(Mathf.Cos(b) * Mathf.Sin(a), Mathf.Cos(a), Mathf.Sin(b) * Mathf.Sin(a));
                }
            int k = 0;
            for (int i = 0; i < m; i++)
                for (int j = 0; j < n; j++)
                {
                    int a = i * (n + 1) + j, b = a + n + 1;
                    t[k++] = a; t[k++] = a + 1; t[k++] = b; t[k++] = a + 1; t[k++] = b + 1; t[k++] = b;
                }
            var mesh = new Mesh { name = "Helmet", vertices = v, normals = v, triangles = t };
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Dispose()
        {
            Object.Destroy(_glass);
            Object.Destroy(_dome);
            Object.Destroy(_bead);
            Object.Destroy(_bits);
            if (Root != null) Object.Destroy(Root.gameObject);
        }

        public Vector3 Middle => _body.position;
        public void Cheer(float seconds) { _cheer = seconds; Face(Chibi.Face.Happy, seconds); }
        public void Face(Chibi.Face face, float seconds) { _face = face; _faceFor = seconds; _chibi.SetFace(face); }

        /// <summary>He touches down: he gives a little, and springs back.</summary>
        public void Land(float much) => _squashSpeed -= 2.2f + 3.6f * much;

        /// <param name="feet">Where his feet are (his middle when he flies is a little over it).</param>
        /// <param name="left">The player's arms (from their shoulders; null: nobody seen), for his wings.</param>
        public void Pose(float dt, Astronaut a, Vector3 feet, Vector2? left, Vector2? right, float climb, Vector3? sees) => Pose(dt, Act.Of(a), feet, Quaternion.LookRotation(a.Ahead, a.Up), left, right, climb, sees);

        /// <summary>What he is doing: on a planet, or out in space.</summary>
        public struct Act
        {
            public Going Going;
            public bool Swims;
            /// <summary>Flung by a launch star: stretched out along his way, spinning at first (0..1: how much; degrees).</summary>
            public float Flung, Spin;
            public float Pace, Rise, Turning, Catching, Speed, Slope, Bank, Rolling;

            public static Act Of(Astronaut a) => new Act
            {
                Going = a.Going, Swims = a.Swims, Pace = a.Pace, Rise = a.Rise, Turning = a.Turning, Catching = a.Catching, Speed = a.Jet.Speed, Slope = a.Jet.Slope, Bank = a.Jet.Bank, Rolling = a.Jet.InARoll ? a.Jet.Rolling : 0f,
            };
        }

        public void Pose(float dt, in Act a, Vector3 feet, Quaternion facing, Vector2? left, Vector2? right, float climb, Vector3? sees)
        {
            float E(float s) => 1f - Mathf.Exp(-dt / s);
            float t = Time.time, pace = a.Pace / Astronaut.RunPace;
            bool jet = a.Going == Going.Jet, air = a.Going == Going.Air, swims = a.Swims && a.Going == Going.Foot;
            if (_faceFor > 0f && (_faceFor -= dt) <= 0f) _chibi.SetFace(_face = Chibi.Face.Smile);
            _cheer = Mathf.Max(0f, _cheer - dt);
            _squashSpeed += (-_squash * 260f - _squashSpeed * 17f) * dt;
            _squash = Mathf.Clamp(_squash + _squashSpeed * dt, -0.32f, 0.2f);

            // the whole of him
            float pitch = jet ? 56f + 14f * Mathf.InverseLerp(12f, 30f, a.Speed) - Mathf.Rad2Deg * a.Slope * 0.55f : swims ? 52f : air ? Mathf.Clamp(-a.Rise * 1.2f, -10f, 12f) : 11f * pace;
            float roll = jet ? a.Bank * Mathf.Rad2Deg * 0.85f + a.Rolling * Mathf.Rad2Deg : a.Turning * (air ? 6f : 4f + 5f * pace);
            pitch = Mathf.Lerp(pitch, 84f, a.Flung);
            _pitch = Mathf.Lerp(_pitch, pitch, E(0.12f));
            _roll = jet && a.Rolling != 0f ? roll : Mathf.Lerp(_roll, roll, E(0.07f));
            _step += dt * (swims ? 5f : a.Pace * 1.45f);
            float s = Mathf.Sin(_step);
            float lift = jet ? 0.10f * Mathf.Sin(t * 2.1f) : swims ? 0.10f * Mathf.Sin(t * 2.4f) : a.Going == Going.Foot ? 0.11f * pace * Mathf.Abs(Mathf.Cos(_step)) + (_cheer > 0f && pace < 0.1f ? 0.45f * Mathf.Abs(Mathf.Sin(t * 7f)) : 0f) : 0f;
            _lift = Mathf.Lerp(_lift, lift, E(0.04f));
            Root.SetPositionAndRotation(feet, facing);
            float q = 1f + _squash;
            _body.localPosition = new Vector3(0f, Hips * Mathf.Min(1f, q) + _lift, 0f);
            _body.localRotation = Quaternion.Euler(0f, 0f, -_roll - a.Spin) * Quaternion.Euler(_pitch, 0f, 0f);
            _body.localScale = new Vector3(1f / Mathf.Sqrt(q), q, 1f / Mathf.Sqrt(q));

            _chibi.ResetPose();
            // legs
            for (int k = 0; k < 2; k++)
            {
                float side = k == 0 ? 1f : -1f, ss = s * side, th, kn;
                if (jet) { th = -8f + 9f * side * Mathf.Sin(t * 5.5f); kn = 16f + 8f * side * Mathf.Sin(t * 5.5f + 1f); }
                else if (swims) { th = 24f * ss; kn = 26f; }
                else if (air) { th = a.Rise > 0f ? k == 0 ? 62f : -14f : 20f + 16f * side * Mathf.Sin(t * 4.5f); kn = a.Rise > 0f ? k == 0 ? 78f : 34f : 34f; }
                else { th = 54f * ss * pace + 8f * pace; kn = pace * Mathf.Max(6f, 84f * Mathf.Sin(_step + (k == 0 ? 0f : Mathf.PI) - 1.15f)); }
                float e = !jet && !air && pace > 0.25f ? 1f - Mathf.Exp(-dt / 0.03f) : E(0.09f);
                _thigh[k] = Mathf.Lerp(_thigh[k], th, e);
                _knee[k] = Mathf.Lerp(_knee[k], kn, e);
                if (a.Going == Going.Foot && !swims) _chibi.BendLeg(k, _thigh[k], _knee[k]); else _chibi.FlyLeg(k, _thigh[k], _knee[k], jet ? 7f : 10f, 28f);
            }
            // arms
            for (int k = 0; k < 2; k++)
            {
                float o = k == 0 ? -1f : 1f, ss = s * (k == 0 ? -1f : 1f);
                Vector3 d;
                if (_cheer > 0f && !jet) d = new Vector3(o * (0.75f + 0.2f * Mathf.Sin(t * 11f)), 1f, 0.15f);
                else if (jet)
                {
                    var p = k == 0 ? left : right;
                    // (the wings' tilt is his whole body's: his arms show only how far out and how high they are)
                    float up = p.HasValue ? Mathf.Clamp((left.GetValueOrDefault().y + right.GetValueOrDefault().y) * 0.5f, -0.9f, 1.2f) : climb * 0.6f;
                    d = new Vector3(o, up * 0.8f, -0.18f + 0.05f * Mathf.Sin(t * 3f + k));
                }
                else if (swims) d = new Vector3(o * 0.7f, 0.35f + 0.5f * ss, 0.75f);
                else if (air) d = a.Rise > 0f ? new Vector3(o * 0.8f, 0.55f, 0.25f) : new Vector3(o, 0.35f + 0.22f * Mathf.Sin(t * 9f + k * 1.3f), 0.1f);
                else d = Vector3.Lerp(new Vector3(o * 0.30f, -1f, 0.06f + 0.03f * Mathf.Sin(t * 1.7f)), new Vector3(o * 0.42f, -0.62f, 0.95f * ss), Mathf.Clamp01(pace * 1.6f));
                if (a.Flung > 0f) d = Vector3.Slerp(d.normalized, new Vector3(o * 0.28f, 1f, 0.1f), a.Flung);
                _arm[k] = Vector3.Slerp(_arm[k].normalized, d.normalized, E(jet ? 0.05f : 0.06f)).normalized;
                _chibi.AimArm(k, _arm[k]);
            }
            _chibi.TurnSpine(!jet && !air ? 9f * s * pace : 0f, a.Going == Going.Foot && pace < 0.1f ? 1.5f * Mathf.Sin(t * 1.9f) : 0f);
            // his head: where there is something to see
            float yaw = 0f, nod = jet ? -_pitch * 0.62f : -_pitch * 0.4f;
            if (sees.HasValue)
            {
                var to = _body.InverseTransformDirection((sees.Value - _chibi.HeadPosition).normalized);
                if (to.z > -0.25f) { yaw = Mathf.Clamp(Mathf.Atan2(to.x, Mathf.Max(0.15f, to.z)) * Mathf.Rad2Deg, -55f, 55f); if (!jet) nod = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(to.y, -1f, 1f)) * Mathf.Rad2Deg, -30f, 25f); }
            }
            _yaw = Mathf.Lerp(_yaw, yaw, E(0.22f));
            _nod = Mathf.Lerp(_nod, nod, E(0.16f));
            _chibi.TurnHead(_yaw, _nod);
            _flame = Mathf.Lerp(_flame, jet ? 0.8f + 0.5f * Mathf.InverseLerp(14f, 30f, a.Speed) + 0.35f * Mathf.Max(0f, climb) : a.Catching * 1.1f, E(0.06f));
        }

        float _smoke;

        /// <summary>The jetpack's two flames, for a camera; <paramref name="smoke"/> adds their puffs, once a picture.</summary>
        public void Flames(SpaceFx fx, float dt, Vector3 with, bool smoke)
        {
            if (_flame < 0.05f) return;
            float flick = 1f + 0.10f * Mathf.Sin(Time.time * 47f) + 0.07f * Mathf.Sin(Time.time * 73f);
            var c = _chibi.transform;
            var down = -c.up;
            for (int k = 0; k < 2; k++)
            {
                var at = c.TransformPoint(new Vector3(k == 0 ? -0.092f : 0.092f, 0.45f, -0.255f));
                float len = 1.55f * _flame * flick;
                fx.Beam(at, at + down * len, 0.46f, new Color(1f, 0.66f, 0.20f, 0.95f), new Color(1f, 0.38f, 0.16f, 0f), false);
                fx.Beam(at, at + down * len * 0.55f, 0.24f, new Color(1f, 0.97f, 0.80f, 1f), new Color(1f, 0.86f, 0.40f, 0f), false);
                if (!smoke) continue;
                _smoke += dt * 13f * _flame;
                if (_smoke < 1f) continue;
                _smoke -= 1f;
                fx.Throw(SpaceFx.Shape.Puff, at + down * (len + 0.15f), with * 0.25f + down * 3f + fx.Ball() * 0.5f, new Color(1f, 1f, 1f, 0.55f), 0.7f, 0.22f, 0.85f, false, 2.2f);
            }
        }
    }
}
