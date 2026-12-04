using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Arcade
{
    /// <summary>
    /// Lunapark!'s effects in 3D (the rework of 2026-11-22): stars and sparks where a mole is bonked, juice where fruit is
    /// cut, confetti for a perfect wall and a record, puffs of dust, the pool's splash, the ball's fire; one particle
    /// system each. What's drawn fresh each frame goes into one camera-facing mesh (additive): glows round things, the
    /// blades' trails, dizzy stars round a head. Soft round shadows on the floor under the chibis and falling things (one
    /// mesh, alpha: 2026-11-23, without them everything floated). Points pop up where they're won ("+30"): the HUD draws
    /// them (<see cref="Popups"/>, world points it projects).
    /// </summary>
    public sealed class ArcadeFx : MonoBehaviour
    {
        public static readonly Color Sun = new Color(1f, 0.79f, 0.24f), Coral = new Color(1f, 0.35f, 0.31f), Sky = new Color(0.19f, 0.78f, 0.96f),
                                     Grape = new Color(0.48f, 0.38f, 1f), Leaf = new Color(0.44f, 0.84f, 0.42f), Pink = new Color(1f, 0.48f, 0.72f),
                                     Orange = new Color(1f, 0.54f, 0.24f);
        public static readonly Color[] Confetti = { Sun, Coral, Sky, Grape, Leaf, Pink, Color.white };

        public sealed class Popup
        {
            public Vector3 At;
            public string Text;
            public Color Colour;
            public float Size, Age, Life = 0.9f;
        }

        public readonly List<Popup> Popups = new List<Popup>();
        ParticleSystem _stars, _sparks, _confetti, _juice, _puff, _splash;
        Mesh _glow, _shadow;
        Camera _cam;
        readonly List<Vector3> _v = new List<Vector3>(), _sv = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>(), _suv = new List<Vector2>();
        readonly List<Color> _c = new List<Color>(), _sc = new List<Color>();
        readonly List<int> _t = new List<int>(), _st = new List<int>();

        public static ArcadeFx Create(ArcadeKit kit, Camera cam, Transform parent)
        {
            var go = new GameObject("Arcade fx");
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<ArcadeFx>();
            fx._cam = cam;
            fx._stars = fx.Particles("Stars", kit.spark, 200, 2.5f, 1.5f);
            fx._sparks = fx.Particles("Sparks", kit.dot, 240, 4f, 2f);
            fx._confetti = fx.Particles("Confetti", kit.confetti, 360, 1.6f, 1.4f);
            fx._juice = fx.Particles("Juice", kit.puff, 260, 6f, 0.6f);
            fx._puff = fx.Particles("Puff", kit.puff, 120, -0.3f, 2.4f);
            fx._splash = fx.Particles("Splash", kit.puff, 260, 7f, 0.4f);
            fx._glow = fx.MeshOf("Glows", kit.trail != null ? kit.trail : kit.dot);
            fx._shadow = fx.MeshOf("Shadows", kit.puff);
            return fx;
        }

        Mesh MeshOf(string name, Material material)
        {
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            var g = new GameObject(name);
            g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return mesh;
        }

        ParticleSystem Particles(string name, Material material, int max, float gravity, float drag)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity / 9.81f;
            main.startLifetime = 0.6f;
            main.startSpeed = 0f;
            main.startSize = 0.1f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            if (drag > 0f)
            {
                var limit = ps.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.drag = drag;
                limit.limit = 1000f;
            }
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.4f));
            var rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-5f, 5f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static void Emit(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life, Color colour)
        {
            if (ps == null) return;
            ps.Emit(new ParticleSystem.EmitParams
            {
                position = at, velocity = velocity, startSize = size, startLifetime = life, startColor = colour,
                rotation3D = new Vector3(0f, 0f, Random.Range(0f, 360f)), applyShapeToPosition = false,
            }, 1);
        }

        public void Clear()
        {
            foreach (var ps in new[] { _stars, _sparks, _confetti, _juice, _puff, _splash })
                if (ps != null) ps.Clear();
            Popups.Clear();
        }

        // ---------------------------------------------------------------- bursts

        /// <summary>Stars flying out (a bonk, a basket), and sparks with them.</summary>
        public void Burst(Vector3 at, Color colour, int count = 10, float speed = 2.2f, float size = 0.12f)
        {
            for (int i = 0; i < count; i++)
            {
                var d = Random.onUnitSphere;
                d.z *= 0.4f;
                Emit(_stars, at, d * speed * Random.Range(0.6f, 1.1f) + Vector3.up * 0.8f, size * Random.Range(0.8f, 1.3f), Random.Range(0.45f, 0.7f), colour);
            }
            for (int i = 0; i < count; i++)
                Emit(_sparks, at, Random.onUnitSphere * speed * 1.4f, size * 0.35f, Random.Range(0.25f, 0.45f), Color.Lerp(colour, Color.white, 0.5f));
        }

        public void Juice(Vector3 at, Color colour, Vector3 cut, int count = 14)
        {
            var side = Vector3.Cross(cut.sqrMagnitude > 1e-6f ? cut.normalized : Vector3.right, Vector3.forward);
            for (int i = 0; i < count; i++)
            {
                var v = (side * Random.Range(-1f, 1f) + Random.insideUnitSphere * 0.6f + Vector3.up * 0.5f) * Random.Range(1.2f, 2.6f);
                Emit(_juice, at, v, Random.Range(0.04f, 0.09f), Random.Range(0.4f, 0.7f), colour);
            }
        }

        public void Puff(Vector3 at, Color colour, int count = 6, float size = 0.25f)
        {
            for (int i = 0; i < count; i++)
                Emit(_puff, at + Random.insideUnitSphere * size * 0.3f, Random.insideUnitSphere * 0.6f + Vector3.up * 0.3f, size * Random.Range(0.7f, 1.3f),
                     Random.Range(0.5f, 0.8f), colour);
        }

        public void Splash(Vector3 at, int count = 40, float width = 1f)
        {
            var water = new Color(0.72f, 0.92f, 1f, 0.9f);
            for (int i = 0; i < count; i++)
            {
                var v = new Vector3(Random.Range(-1f, 1f) * 1.6f * width, Random.Range(2.5f, 5.5f), Random.Range(-1.4f, 0.6f));
                Emit(_splash, at + new Vector3(Random.Range(-0.5f, 0.5f) * width, 0f, 0f), v, Random.Range(0.06f, 0.14f), Random.Range(0.6f, 1.0f), water);
            }
            Puff(at + Vector3.up * 0.2f, new Color(1f, 1f, 1f, 0.7f), 8, 0.45f * width);
        }

        public void ConfettiBurst(Vector3 at, int count = 30, float speed = 3f)
        {
            for (int i = 0; i < count; i++)
            {
                var d = Random.onUnitSphere;
                d.y = Mathf.Abs(d.y) + 0.4f;
                Emit(_confetti, at, d * speed * Random.Range(0.5f, 1.1f), Random.Range(0.05f, 0.09f), Random.Range(1.0f, 1.6f),
                     Confetti[Random.Range(0, Confetti.Length)]);
            }
        }

        /// <summary>Confetti falling across the camera's view (a record, a party won).</summary>
        public void ConfettiRain(int count = 90)
        {
            if (_cam == null) return;
            var t = _cam.transform;
            for (int i = 0; i < count; i++)
            {
                var at = t.position + t.forward * Random.Range(2.5f, 5f) + t.right * Random.Range(-3f, 3f) + t.up * Random.Range(1.6f, 3.2f);
                Emit(_confetti, at, new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-1.2f, 0f), Random.Range(-0.2f, 0.2f)), Random.Range(0.05f, 0.1f),
                     Random.Range(2.2f, 3.2f), Confetti[Random.Range(0, Confetti.Length)]);
            }
        }

        public void Points(Vector3 at, int points, float size = 56f)
        {
            if (points == 0) return;
            Popups.Add(new Popup { At = at, Text = points > 0 ? "+" + points : "-" + (-points), Colour = points > 0 ? Sun : Coral, Size = size });
        }

        public void Word(Vector3 at, string text, Color colour, float size = 64f, float life = 1.1f) =>
            Popups.Add(new Popup { At = at, Text = text, Colour = colour, Size = size, Life = life });

        // ---------------------------------------------------------------- drawn each frame

        /// <summary>A soft glow round a point this frame (additive).</summary>
        public void Glow(Vector3 at, float size, Color colour)
        {
            if (_cam == null) return;
            var t = _cam.transform;
            Quad(at, t.right * size, t.up * size, colour);
        }

        /// <summary>A trail along <paramref name="points"/> (oldest first) this frame: thin and faint at its tail.</summary>
        public void Trail(IList<Vector3> points, float width, Color colour)
        {
            if (_cam == null || points.Count < 2) return;
            var view = _cam.transform.forward;
            int n = points.Count;
            int start = _v.Count;
            for (int i = 0; i < n; i++)
            {
                float k = (float)i / (n - 1);
                var d = points[Mathf.Min(n - 1, i + 1)] - points[Mathf.Max(0, i - 1)];
                var side = Vector3.Cross(d, view);
                side = side.sqrMagnitude > 1e-8f ? side.normalized * width * (0.2f + 0.8f * k) : Vector3.zero;
                _v.Add(points[i] - side);
                _v.Add(points[i] + side);
                _uv.Add(new Vector2(0f, 0.5f));
                _uv.Add(new Vector2(1f, 0.5f));
                var c = colour;
                c.a *= k;
                _c.Add(c);
                _c.Add(c);
            }
            for (int i = 0; i < n - 1; i++)
            {
                int a = start + i * 2;
                _t.Add(a); _t.Add(a + 1); _t.Add(a + 3);
                _t.Add(a); _t.Add(a + 3); _t.Add(a + 2);
            }
        }

        /// <summary>A soft round shadow lying on the floor at <paramref name="at"/> (its height the floor's) this frame: a
        /// disc darkest in the middle, fading out to its rim (its own falloff: the soft dot texture's alpha only really
        /// shows at its very middle, and a chibi's shadow hid under its shoes).</summary>
        public void Shadow(Vector3 at, float radius, float alpha = 0.38f)
        {
            if (radius <= 0.01f || alpha <= 0.01f) return;
            const int n = 14;
            int b = _sv.Count;
            at.y += 0.012f;
            var dark = new Color(0.05f, 0.03f, 0.14f, alpha);
            var mid = new Color(0.05f, 0.03f, 0.14f, alpha * 0.62f);
            var rim = new Color(0.05f, 0.03f, 0.14f, 0f);
            var uv = new Vector2(0.5f, 0.5f);
            _sv.Add(at);
            _suv.Add(uv);
            _sc.Add(dark);
            for (int ring = 0; ring < 2; ring++)
                for (int k = 0; k < n; k++)
                {
                    float a = k * Mathf.PI * 2f / n, r = ring == 0 ? radius * 0.5f : radius;
                    _sv.Add(at + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                    _suv.Add(uv);
                    _sc.Add(ring == 0 ? mid : rim);
                }
            for (int k = 0; k < n; k++)
            {
                int k2 = (k + 1) % n;
                _st.Add(b); _st.Add(b + 1 + k); _st.Add(b + 1 + k2);
                _st.Add(b + 1 + k); _st.Add(b + 1 + n + k); _st.Add(b + 1 + n + k2);
                _st.Add(b + 1 + k); _st.Add(b + 1 + n + k2); _st.Add(b + 1 + k2);
            }
        }

        /// <summary>Stars going round a head (dizzy).</summary>
        public void DizzyStars(Vector3 head, float radius, float time)
        {
            for (int i = 0; i < 4; i++)
            {
                float a = time * 5f + i * Mathf.PI * 0.5f;
                Glow(head + new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a * 2f) * 0.03f, Mathf.Sin(a) * radius * 0.5f), 0.07f, Sun);
            }
        }

        void Quad(Vector3 at, Vector3 right, Vector3 up, Color colour)
        {
            int b = _v.Count;
            _v.Add(at - right - up);
            _v.Add(at - right + up);
            _v.Add(at + right + up);
            _v.Add(at + right - up);
            _uv.Add(new Vector2(0f, 0f));
            _uv.Add(new Vector2(0f, 1f));
            _uv.Add(new Vector2(1f, 1f));
            _uv.Add(new Vector2(1f, 0f));
            for (int k = 0; k < 4; k++) _c.Add(colour);
            _t.Add(b); _t.Add(b + 1); _t.Add(b + 2);
            _t.Add(b); _t.Add(b + 2); _t.Add(b + 3);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            for (int i = Popups.Count - 1; i >= 0; i--)
            {
                var p = Popups[i];
                p.Age += dt;
                p.At += Vector3.up * dt * 0.55f;
                if (p.Age > p.Life) Popups.RemoveAt(i);
            }
            Fill(_glow, _v, _uv, _c, _t);
            Fill(_shadow, _sv, _suv, _sc, _st);
        }

        static void Fill(Mesh mesh, List<Vector3> v, List<Vector2> uv, List<Color> c, List<int> t)
        {
            mesh.Clear();
            if (v.Count > 0)
            {
                mesh.SetVertices(v);
                mesh.SetUVs(0, uv);
                mesh.SetColors(c);
                mesh.SetTriangles(t, 0);
                mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            }
            v.Clear();
            uv.Clear();
            c.Clear();
            t.Clear();
        }
    }
}
