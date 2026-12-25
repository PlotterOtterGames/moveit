using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Fairy
{
    /// <summary>
    /// Zana: the fairy of the night sky (art/zana/zana.blend, the user's to change by hand: keep the bones' names). She hovers over the kids, looks where the
    /// player's wand is and points along with it, throws what they draw, is afraid for a kid and glad with them.
    /// Posed by code: her limbs are pointed where they should go (<see cref="To"/>: as one sees her from in front) and ease there; her long hair, the skirt and
    /// the ribbons swing after her on springs.
    /// </summary>
    public sealed class ZanaFairy
    {
        sealed class Bone
        {
            public string Name;
            public Transform At;
            public Quaternion Rest;
            public Vector3 Along;              // which way it points, as made, in her own axes
            public Bone Up;
            public Quaternion Turn = Quaternion.identity;
            public Vector3? Aim;               // where it is pointed now (eased)
            public Vector3 Want;
            public bool Aimed;
            public Quaternion By = Quaternion.identity;
        }

        static readonly string[] Order =
        {
            "Root", "Hips", "Skirt.F", "Skirt.B", "Skirt.L", "Skirt.R", "RibbonA.L", "RibbonB.L", "RibbonA.R", "RibbonB.R", "Spine", "Neck", "Head", "Arm.L", "Fore.L", "Hand.L", "Arm.R", "Fore.R", "Hand.R", "Leg.L", "Shin.L", "Foot.L", "Leg.R", "Shin.R", "Foot.R",
            "Wing.L", "Wing.R", "Winglet.L", "Winglet.R", "TailA", "TailB", "TailC", "TailD", "LockA.L", "LockB.L", "LockA.R", "LockB.R",
        };

        readonly Transform _root;
        readonly Material _material, _wing;
        readonly List<Bone> _bones = new List<Bone>();
        readonly Dictionary<string, Bone> _by = new Dictionary<string, Bone>();
        readonly Dictionary<string, Renderer> _faces = new Dictionary<string, Renderer>();
        float _time, _yaw, _nod, _lean, _spin, _spinTo, _castAt = -9f, _gladUntil = -9f, _wowUntil = -9f, _blinkAt = 2f, _flap;
        /// <summary>What swings after her: each a spring slower than the one before it (how far to the side, how far up).</summary>
        readonly Vector2[] _swing = new Vector2[4], _swings = new Vector2[4];
        Vector3 _at, _speed, _castDir;
        bool _placed;

        /// <summary>How tall she is to the top of her hair, as made; how much bigger she's shown.</summary>
        public const float Tall = 1.60f, Size = 1.22f, TitleSize = 1.36f;
        /// <summary>How high her heart is, as made.</summary>
        const float Heart = 1.10f;
        /// <summary>Where she hovers (her feet) when nothing calls her elsewhere.</summary>
        public static readonly Vector3 Place = new Vector3(0f, 0.64f, 0.80f), TitlePlace = new Vector3(0.34f, 0.44f, 0.45f);
        public Vector3 At => _at;
        public Vector3 Hand(bool right) => _by.TryGetValue(right ? "Hand.L" : "Hand.R", out var b) ? b.At.position : _at + Vector3.up;
        public bool Visible { set { if (_root.gameObject.activeSelf != value) _root.gameObject.SetActive(value); } }

        /// <summary>What she's in the middle of.</summary>
        public enum Mood { Calm, Brave, Afraid, Glad, Waves, Blows, Sleeps }
        public Mood Now;

        public ZanaFairy(ZanaKit kit, Transform parent)
        {
            var go = Object.Instantiate(kit.zana, parent);
            go.name = "Zana";
            _root = go.transform;
            _root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            _root.localScale = Vector3.one;
            _material = new Material(kit.toy);
            _wing = new Material(kit.wing);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = r.name.EndsWith("wings") ? _wing : _material;
                ZanaKit.Plain(r);
                if (r is SkinnedMeshRenderer s)
                {
                    s.updateWhenOffscreen = false;
                    s.localBounds = new Bounds(new Vector3(0f, 0.9f, 0f), Vector3.one * 5f);
                    s.quality = SkinQuality.Bone4;
                }
                string n = r.name.StartsWith("Zana_") ? r.name.Substring(5) : r.name;
                if (n.StartsWith("eyes") || n.StartsWith("mouth") || n.StartsWith("brows")) _faces[n] = r;
            }
            foreach (string name in Order)
            {
                var at = Find(_root, name);
                if (at == null) { Debug.LogError($"[Zana] she has no bone {name} (art/zana/README.md)"); continue; }
                var b = new Bone { Name = name, At = at, Rest = at.rotation, Along = at.rotation * Vector3.up };
                for (var up = at.parent; up != null && b.Up == null; up = up.parent) _by.TryGetValue(up.name, out b.Up);
                _by[name] = b;
                _bones.Add(b);
            }
        }

        static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var f = Find(c, name); if (f != null) return f; }
            return null;
        }

        public void Destroy()
        {
            Object.Destroy(_material);
            Object.Destroy(_wing);
            Object.Destroy(_root.gameObject);
        }

        /// <summary>She throws a sign toward that point of the garden.</summary>
        public void Cast(Vector3 to)
        {
            _castAt = _time;
            _castDir = to - (_at + Vector3.up * (Heart * Size));
        }

        public void Glad(float seconds) => _gladUntil = _time + seconds;
        public void Wow(float seconds) => _wowUntil = _time + seconds;
        /// <summary>Once round herself.</summary>
        public void Spin() => _spinTo += 360f;

        /// <summary>A direction as one sees her from in front: x to the right of the screen, y up, z toward us. Her left side is on the screen's right.</summary>
        static Vector3 To(float x, float y, float z) => new Vector3(-x, y, z).normalized;

        void Aim(string bone, Vector3 d) { if (_by.TryGetValue(bone, out var b)) { b.Want = d; b.Aimed = true; } }
        void By(string bone, Quaternion q) { if (_by.TryGetValue(bone, out var b)) b.By = q; }

        /// <summary>wand: where in the garden the player's wand is (null: none). worry: a kid is being carried off. home: where she hovers.</summary>
        public void Tick(float dt, Vector3? wand, Vector3 home, float size = Size)
        {
            _time += dt;
            float t = _time;
            foreach (var b in _bones) { b.Aimed = false; b.By = Quaternion.identity; }
            // ---- where: drifting, a little after the wand, up and down
            var want = home + new Vector3(0.10f * Mathf.Sin(t * 0.7f), 0.045f * Mathf.Sin(t * 1.9f) + 0.02f * Mathf.Sin(t * 3.1f), 0f);
            if (wand.HasValue && Now is Mood.Brave or Mood.Calm) want += new Vector3(Mathf.Clamp((wand.Value.x - home.x) * 0.16f, -0.34f, 0.34f), Mathf.Clamp((wand.Value.y - 1.4f) * 0.06f, -0.05f, 0.1f), 0f);
            if (Now == Mood.Glad) want.y += Mathf.Abs(Mathf.Sin(t * 4.6f)) * 0.14f;
            if (!_placed) { _at = want; _placed = true; }
            var last = _at;
            _at = Vector3.SmoothDamp(_at, want, ref _speed, 0.28f, 9f, Mathf.Max(1e-4f, dt));
            float ease = 1f - Mathf.Exp(-dt / 0.11f);
            float since = t - _castAt, cast = since < 0.42f ? Mathf.Sin(Mathf.Clamp01(since / 0.42f) * Mathf.PI) : 0f;
            // ---- which way: to the wand, else to us
            float yaw = 0f, nod = 0f;
            if (wand.HasValue)
            {
                var d = wand.Value - (_at + Vector3.up * (1.30f * size));
                yaw = Mathf.Clamp(d.x * 17f, -34f, 34f);
                nod = Mathf.Clamp(d.y * 12f, -14f, 18f);
            }
            if (Now == Mood.Glad) yaw = 12f * Mathf.Sin(t * 4.6f);
            _yaw = Mathf.Lerp(_yaw, yaw, ease);
            _nod = Mathf.Lerp(_nod, nod, ease);
            _lean = Mathf.Lerp(_lean, Mathf.Clamp(-_speed.x * 16f, -18f, 18f) + 2f * Mathf.Sin(t * 1.1f), ease);
            _spin = Mathf.MoveTowards(_spin, _spinTo, dt * Mathf.Max(120f, (_spinTo - _spin) * 6f + 200f));

            // ---- the body
            By("Hips", Quaternion.Euler(0f, 0f, 3f * Mathf.Sin(t * 1.3f)));
            By("Spine", Quaternion.Euler(-_nod * 0.25f + 3f * Mathf.Sin(t * 1.9f), -_yaw * 0.25f, -3f * Mathf.Sin(t * 1.3f)));
            By("Neck", Quaternion.Euler(-_nod * 0.25f, -_yaw * 0.25f, 0f));
            By("Head", Quaternion.Euler(-_nod * 0.6f - 5f, -_yaw * 0.55f, 4f * Mathf.Sin(t * 0.9f) + _yaw * 0.10f));

            // ---- the limbs, as one sees them (R on the screen's left, L on its right)
            float kick = 0.12f * Mathf.Sin(t * 2.1f), run = Mathf.Clamp(_speed.x * 0.5f, -0.5f, 0.5f);
            float breath = 0.06f * Mathf.Sin(t * 1.9f);
            Vector3 armR = To(-0.74f, -0.62f + breath, 0.10f), foreR = To(-0.86f, -0.26f + breath, 0.34f), armL = To(0.74f, -0.62f + breath, 0.10f), foreL = To(0.86f, -0.26f + breath, 0.34f);
            // (as a dancer in the air: one knee a little before her, the other leg long; both trail when she moves)
            Vector3 legR = To(-0.14f - run, -0.94f, 0.34f + kick), shinR = To(-0.02f - run, -0.84f, -0.52f), legL = To(0.08f - run, -1f, -0.02f - kick), shinL = To(0.12f - run, -0.96f, -0.22f);
            switch (Now)
            {
                case Mood.Calm:
                case Mood.Brave:
                    if (!wand.HasValue) break;
                    // the arm on the wand's side goes along with it
                    var s = wand.Value - (_at + Vector3.up * (Heart * size));
                    var p = To(s.x, s.y, 0.55f);
                    if (s.x < 0f) { armR = To(s.x, s.y * 0.8f, 0.55f); foreR = p; armL = To(0.66f, -0.30f, 0.05f); foreL = To(0.72f, 0.10f, 0.35f); }
                    else { armL = To(s.x, s.y * 0.8f, 0.55f); foreL = p; armR = To(-0.66f, -0.30f, 0.05f); foreR = To(-0.72f, 0.10f, 0.35f); }
                    break;
                case Mood.Afraid:
                    armR = To(-0.42f, -0.62f, 0.50f); foreR = To(0.44f, 0.74f, 0.42f);
                    armL = To(0.42f, -0.62f, 0.50f); foreL = To(-0.44f, 0.74f, 0.42f);
                    break;
                case Mood.Glad:
                    float w = 0.16f * Mathf.Sin(t * 11f);
                    armR = To(-0.62f + w, 0.72f, 0.10f); foreR = To(-0.34f + w, 0.94f, 0.12f);
                    armL = To(0.62f + w, 0.72f, 0.10f); foreL = To(0.34f + w, 0.94f, 0.12f);
                    legR = To(-0.22f, -0.95f, 0.2f); shinR = To(-0.12f, -0.66f, -0.74f);
                    break;
                case Mood.Waves:
                    armL = To(0.60f, 0.52f, 0.30f); foreL = To(0.22f + 0.34f * Mathf.Sin(t * 8f), 0.92f, 0.25f);
                    break;
                case Mood.Blows:
                    armR = To(-0.46f, 0.90f, 0.05f); foreR = To(-0.24f, 0.97f, 0.05f);
                    armL = To(0.46f, 0.90f, 0.05f); foreL = To(0.24f, 0.97f, 0.05f);
                    break;
            }
            if (cast > 0f)
            {
                // both arms out to where the sign goes
                var c = To(_castDir.x, _castDir.y, 0.35f);
                float k = cast;
                armR = Vector3.Slerp(armR, c, k); foreR = Vector3.Slerp(foreR, c, k); armL = Vector3.Slerp(armL, c, k); foreL = Vector3.Slerp(foreL, c, k);
                By("Spine", Quaternion.Euler(8f * k, -Mathf.Clamp(_castDir.x * 14f, -30f, 30f) * k, 0f));
            }
            Aim("Arm.R", armR); Aim("Fore.R", foreR); Aim("Hand.R", foreR); Aim("Arm.L", armL); Aim("Fore.L", foreL); Aim("Hand.L", foreL);
            Aim("Leg.R", legR); Aim("Shin.R", shinR); Aim("Leg.L", legL); Aim("Shin.L", shinL);
            Aim("Foot.R", (shinR + To(0f, -0.35f, 0.55f) * 0.55f).normalized); Aim("Foot.L", (shinL + To(0f, -0.35f, 0.55f) * 0.55f).normalized);

            // ---- her wings: slow beats, quick ones when she moves (never forward of her shoulders: her hair is there)
            float busy = Mathf.Clamp01(_speed.magnitude * 1.1f + cast + (Now == Mood.Glad ? 0.6f : 0f));
            _flap += dt * Mathf.Lerp(3.4f, 17f, busy);
            float beat = Mathf.Sin(_flap), after = Mathf.Sin(_flap - 0.8f), open = Mathf.Lerp(12f, 20f, busy);
            // (turned to a side she'd show one of them edge on: they stay turned to us more than she does)
            float to = 0.65f * (_yaw * 0.45f + Mathf.Lerp(_yaw * 0.25f, Mathf.Clamp(_castDir.x * 14f, -30f, 30f), cast));
            By("Wing.L", Quaternion.Euler(0f, to - open * (0.85f + beat), 4f * beat)); By("Wing.R", Quaternion.Euler(0f, to + open * (0.85f + beat), -4f * beat));
            By("Winglet.L", Quaternion.Euler(0f, to - open * 0.8f * (0.85f + after), 3f * after)); By("Winglet.R", Quaternion.Euler(0f, to + open * 0.8f * (0.85f + after), -3f * after));

            // ---- what swings after her: hair, skirt, ribbons
            var v = dt > 0f ? (_at - last) / dt : Vector3.zero;
            bool spins = _spin < _spinTo - 1f;
            var pull = new Vector2(Mathf.Clamp(v.x * 20f, -26f, 26f), Mathf.Clamp(-v.y * 16f, -8f, 24f) + (spins ? 26f : 0f));
            float h = Mathf.Min(dt, 0.04f);
            for (int i = 0; i < _swing.Length; i++)
            {
                _swings[i] += ((pull - _swing[i]) * (70f - 13f * i) - _swings[i] * (7f - 0.8f * i)) * h;
                _swing[i] += _swings[i] * h;
                pull = _swing[i];
            }
            for (int i = 0; i < 4; i++)
                By(Tail[i], Quaternion.Euler(2f * Mathf.Sin(t * 1.3f - i * 0.8f), 0f, _swing[i].x * 0.55f - _swing[i].y * (i == 0 ? 0.25f : 0.5f) + (1.5f + 1.7f * i) * Mathf.Sin(t * 1.5f - i * 0.75f)));
            foreach (var (L, o) in Sides)
            {
                float lift = _swing[1].y, sway = _swing[1].x;
                By("LockA" + L, Quaternion.Euler(-lift * 0.3f, 0f, sway * 0.5f + o * lift * 0.3f + 2f * Mathf.Sin(t * 1.6f + o))); By("LockB" + L, Quaternion.Euler(0f, 0f, _swing[2].x * 0.6f + o * lift * 0.35f + 3.5f * Mathf.Sin(t * 1.6f - 0.8f + o)));
                By("RibbonA" + L, Quaternion.Euler(4f * Mathf.Sin(t * 1.4f + o), 0f, _swing[2].x * 0.8f + o * lift * 0.5f + 4f * Mathf.Sin(t * 1.2f + o * 2f))); By("RibbonB" + L, Quaternion.Euler(0f, 0f, _swing[3].x * 0.9f + 9f * Mathf.Sin(t * 1.2f - 1f + o * 2f)));
                By("Skirt" + L, Quaternion.Euler(0f, 0f, o * (Mathf.Max(-4f, lift * 0.8f) + 2f * Mathf.Sin(t * 2.1f + o)) + sway * 0.45f));
            }
            // (the front of the skirt over the knee that is before her)
            By("Skirt.F", Quaternion.Euler(-Mathf.Max(-4f, _swing[1].y * 0.7f) - 5f - 2f * Mathf.Sin(t * 1.8f), 0f, _swing[1].x * 0.3f));
            By("Skirt.B", Quaternion.Euler(Mathf.Max(-4f, _swing[1].y * 0.8f) + 2f * Mathf.Sin(t * 1.7f + 1f), 0f, _swing[2].x * 0.4f));

            // ---- all of it put on her
            _root.localScale = Vector3.one * size;
            _root.rotation = Quaternion.AngleAxis(_lean, Vector3.forward) * Quaternion.Euler(0f, 180f - _yaw * 0.45f + _spin, 0f) * Quaternion.Euler(6f, 0f, 0f);   // (a little forward, as one flies)
            _root.position = _at;
            float limb = 1f - Mathf.Exp(-dt / (since < 0.42f ? 0.035f : 0.085f));
            foreach (var b in _bones)
            {
                var up = b.Up != null ? b.Up.Turn : Quaternion.identity;
                b.Turn = up * b.By;
                if (b.Aimed)
                {
                    b.Aim = b.Aim.HasValue ? Vector3.Slerp(b.Aim.Value, b.Want, limb).normalized : b.Want;
                    b.Turn = Quaternion.FromToRotation(b.Turn * b.Along, b.Aim.Value) * b.Turn;
                }
                b.At.rotation = _root.rotation * b.Turn * b.Rest;
            }
            Face();
        }

        static readonly (string, float)[] Sides = { (".L", -1f), (".R", 1f) };
        static readonly string[] Tail = { "TailA", "TailB", "TailC", "TailD" };

        void Face()
        {
            bool glad = Now is Mood.Glad or Mood.Blows || _time < _gladUntil, wow = _time < _wowUntil, afraid = Now == Mood.Afraid;
            if (_time > _blinkAt + 0.12f) _blinkAt = _time + Random.Range(1.8f, 4.8f);
            string eyes = glad && !wow && !afraid ? "eyes_happy" : _time > _blinkAt ? "eyes_shut" : "eyes_open";
            string mouth = wow || afraid ? "mouth_oh" : glad || Now == Mood.Waves ? "mouth_grin" : Now == Mood.Brave ? "mouth_brave" : "mouth_smile";
            string brows = afraid ? "brows_worried" : Now == Mood.Brave && !glad ? "brows_brave" : "brows_calm";
            foreach (var f in _faces) f.Value.enabled = f.Key == eyes || f.Key == mouth || f.Key == brows;
        }
    }
}
