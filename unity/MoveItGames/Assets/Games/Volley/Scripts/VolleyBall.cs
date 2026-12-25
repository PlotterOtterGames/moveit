using UnityEngine;

namespace MoveIt.Games.Volley
{
    /// <summary>The ball as drawn: a round cube with a leather tile on each side, turning as it flies, pressed flat for a blink where it's hit, drawn out a little when it's fast.</summary>
    public sealed class VolleyBall
    {
        /// <summary>Half as big again as a real one: it is what everybody looks at.</summary>
        public const float Radius = 0.165f;
        readonly Transform _ball, _leather;
        readonly Mesh _mesh;
        Quaternion _turn = Quaternion.identity;
        Vector3 _press;
        float _pressed;

        public VolleyBall(VolleyKit kit, Transform parent)
        {
            _mesh = Make();
            _ball = new GameObject("Ball").transform;
            _ball.SetParent(parent, false);
            var go = new GameObject("Leather");      // (it turns inside what's pressed and drawn out)
            go.transform.SetParent(_ball, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = kit.ball;
            VolleyKit.Plain(r);
            _leather = go.transform;
        }

        public void Destroy() => Object.Destroy(_mesh);
        public bool Visible { get => _ball.gameObject.activeSelf; set { if (_ball.gameObject.activeSelf != value) _ball.gameObject.SetActive(value); } }
        public Vector3 At => _ball.position;

        /// <summary>It was struck along <paramref name="way"/>, that hard (0..1).</summary>
        public void Press(Vector3 way, float hard) { _press = way.sqrMagnitude > 0.01f ? way.normalized : Vector3.up; _pressed = Mathf.Lerp(0.16f, 0.42f, hard); }

        public void Show(Vector3 at, Vector3 velocity, float dt, bool held)
        {
            _pressed *= Mathf.Exp(-dt * 16f);
            float speed = velocity.magnitude;
            if (!held && speed > 0.2f)
            {
                // it rolls over itself, forward
                var axis = Vector3.Cross(Vector3.up, velocity);
                if (axis.sqrMagnitude > 0.01f) _turn = Quaternion.AngleAxis(speed * dt * 62f, axis.normalized) * _turn;
            }
            var along = _pressed > 0.02f ? _press : speed > 0.1f ? velocity / speed : Vector3.up;
            float much = _pressed > 0.02f ? 1f - _pressed : 1f + 0.16f * Mathf.InverseLerp(7f, 20f, speed), other = 1f / Mathf.Sqrt(much);
            var look = Quaternion.FromToRotation(Vector3.up, along);
            _ball.position = at;
            _ball.rotation = look;
            _ball.localScale = new Vector3(other, much, other) * Radius;
            _leather.localRotation = Quaternion.Inverse(look) * _turn;
        }

        static Mesh Make()
        {
            const int n = 9;
            var at = new Vector3[6 * (n + 1) * (n + 1)];
            var uv = new Vector2[at.Length];
            var colour = new Color32[at.Length];
            var tri = new int[6 * n * n * 6];
            Vector3[] outs = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down };
            // (each side's strips lie across its neighbours')
            Vector3[] ups = { Vector3.up, Vector3.up, Vector3.forward, Vector3.forward, Vector3.right, Vector3.right };
            int v = 0, t = 0;
            for (int f = 0; f < 6; f++)
            {
                var side = Vector3.Cross(ups[f], outs[f]);
                int from = v;
                for (int i = 0; i <= n; i++)
                    for (int j = 0; j <= n; j++, v++)
                    {
                        float a = Mathf.Tan(((float)j / n - 0.5f) * Mathf.PI * 0.5f), b = Mathf.Tan(((float)i / n - 0.5f) * Mathf.PI * 0.5f);
                        at[v] = (outs[f] + side * a + ups[f] * b).normalized;
                        uv[v] = new Vector2((f % 3 + 0.012f + 0.976f * j / n) / 3f, 1f - (f / 3 + 1 - (0.012f + 0.976f * i / n)) / 2f);
                        colour[v] = new Color32(255, 255, 255, VolleyRig.Cloth);
                        if (i == n || j == n) continue;
                        int p = from + i * (n + 1) + j;
                        tri[t++] = p; tri[t++] = p + n + 1; tri[t++] = p + 1;
                        tri[t++] = p + 1; tri[t++] = p + n + 1; tri[t++] = p + n + 2;
                    }
            }
            var mesh = new Mesh { name = "Ball", vertices = at, normals = at, uv = uv, colors32 = colour, triangles = tri };
            // (whichever way round the sides came out: they face outward)
            var c = Vector3.Cross(at[tri[1]] - at[tri[0]], at[tri[2]] - at[tri[0]]);
            if (Vector3.Dot(c, at[tri[0]]) < 0f) { System.Array.Reverse(tri); mesh.triangles = tri; }
            return mesh;
        }
    }
}
