using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Paint
{
    /// <summary>
    /// The living paintbrush of Pikturo! (2026-12-24, modelled in art/paint/pal.blend: the user's to change by hand): its body the brush's handle, its hair
    /// the bristles, their tip always in the colour one paints with. It shows what to do instead of a card with words (its arm goes up), follows one's
    /// hand with its eyes, is glad about a picture, and while nobody is there writes the game's name with its hair.
    ///
    /// All by code on the model's bones (by name; keep them): <see cref="Feet"/> and <see cref="Size"/> say where it stands (HUD pixels), the poses are
    /// worked out each frame in the model's own axes (x to its left on the screen, y up, z to the viewer) and its hair swings on a spring.
    /// </summary>
    public sealed class PaintPal
    {
        /// <summary>The model's height (m) and the tip of its hair, as it was modelled.</summary>
        const float Tall = 1.17f;
        static readonly Vector3 HairTip = new Vector3(0.10f, 1.15f, 0.033f);
        /// <summary>How the arms were modelled: this far under level (degrees).</summary>
        const float ArmRest = 15f;

        /// <summary>Where its feet are (HUD pixels) and how tall it is there.</summary>
        public Vector2 Feet { get; private set; }
        public float Size { get; private set; } = 300f;
        public bool Leaping => _leap < 1f;
        /// <summary>How high it is over where it stands (HUD pixels): its shadow.</summary>
        public float Air { get; private set; }
        public bool Visible { get => _root.gameObject.activeSelf; set { if (_root.gameObject.activeSelf != value) _root.gameObject.SetActive(value); } }
        /// <summary>The colour its hair is dipped in.</summary>
        public Color Paint = Color.red;
        /// <summary>What it looks at (HUD pixels); null = the player.</summary>
        public Vector2? Look;
        /// <summary>It shows raising an arm: 0 down .. 1 up. The one on the screen's right mirrors the player's right.</summary>
        public float RaiseRight, RaiseLeft;
        /// <summary>It writes: the tip of its hair is here (HUD pixels); null = it stands.</summary>
        public Vector2? Tip;

        readonly Transform _root;
        readonly Material _material;
        readonly Dictionary<string, Bone> _bones = new Dictionary<string, Bone>();
        readonly Dictionary<string, SkinnedMeshRenderer> _faces = new Dictionary<string, SkinnedMeshRenderer>();
        static readonly int PaintId = Shader.PropertyToID("_Paint");

        sealed class Bone
        {
            public Transform At;
            /// <summary>How it was turned in the model's axes as it was modelled.</summary>
            public Quaternion Rest;
            public Bone Parent;
            /// <summary>This frame's turn, its parents' included.</summary>
            public Quaternion Turn = Quaternion.identity;
        }

        float _time, _yaw, _tilt, _hair, _hairSpeed, _hopAt = -9f, _hopHigh, _cheerUntil = -9f, _waveUntil = -9f, _gladUntil = -9f, _wowUntil = -9f, _blinkAt = 1.5f, _dip, _writes;
        float _leap = 1f, _leapSeconds, _leapHigh, _fromSize, _toSize;
        Vector2 _fromFeet, _toFeet, _lastTop;
        float _armRight, _armLeft;
        bool _placed;

        public PaintPal(GameObject model, Material material, Transform parent)
        {
            var go = Object.Instantiate(model, parent);
            go.name = "Pal";
            _root = go.transform;
            _root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            _root.localScale = Vector3.one;
            _material = new Material(material);
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.sharedMaterial = _material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.sortingOrder = 20;
                r.updateWhenOffscreen = true;
                if (!r.name.EndsWith("body")) _faces[r.name.Substring(4)] = r;   // Pal_eyes_open -> eyes_open
            }
            foreach (string name in new[] { "Root", "Body", "Hair1", "Hair2", "Hair3", "Arm.L", "Fore.L", "Hand.L", "Arm.R", "Fore.R", "Hand.R", "Leg.L", "Foot.L", "Leg.R", "Foot.R" })
            {
                var at = Find(_root, name);
                if (at == null)
                {
                    Debug.LogWarning($"[Paint] The character has no bone {name} (art/paint/README.md)");
                    continue;
                }
                var bone = new Bone { At = at, Rest = at.rotation };
                for (var up = at.parent; up != null && bone.Parent == null; up = up.parent) _bones.TryGetValue(up.name, out bone.Parent);
                _bones[name] = bone;
            }
            _tipLocal = _bones.TryGetValue("Hair3", out var hair) ? hair.At.InverseTransformPoint(HairTip) : HairTip;
        }

        readonly Vector3 _tipLocal;

        static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var f = Find(c, name);
                if (f != null) return f;
            }
            return null;
        }

        public void Destroy()
        {
            if (_material != null) Object.Destroy(_material);
            if (_root != null) Object.Destroy(_root.gameObject);
        }

        // ---------------------------------------------------------------- what it does

        /// <summary>Stands here from now on (no leap).</summary>
        public void Stand(Vector2 feet, float size)
        {
            Feet = _toFeet = feet;
            Size = _toSize = size;
            _leap = 1f;
            _placed = true;
        }

        /// <summary>Leaps to another spot (and grows or shrinks on the way); nothing if it's there or on its way.</summary>
        public void GoTo(Vector2 feet, float size)
        {
            if (!_placed) { Stand(feet, size); return; }
            if (Vector2.Distance(feet, _toFeet) < 2f && Mathf.Abs(size - _toSize) < 2f) return;
            _fromFeet = Feet;
            _fromSize = Size;
            _toFeet = feet;
            _toSize = size;
            float way = Vector2.Distance(_fromFeet, feet);
            if (way < 40f)   // (the layout moved a little: it just shuffles over)
            {
                Stand(feet, size);
                return;
            }
            _leap = 0f;
            _leapSeconds = Mathf.Clamp(0.42f + way / 2600f, 0.5f, 0.95f);
            _leapHigh = Mathf.Clamp(way * 0.28f, 70f, 260f);
        }

        /// <summary>A little hop, glad (a shape came out clean).</summary>
        public void Hop(float high = 0.16f)
        {
            if (_time - _hopAt < 0.45f) return;
            _hopAt = _time;
            _hopHigh = high;
            _gladUntil = _time + 0.9f;
        }

        public void Cheer(float seconds) => _cheerUntil = _time + seconds;
        public void Wave(float seconds) => _waveUntil = _time + seconds;
        public void Wow(float seconds = 0.8f) => _wowUntil = _time + seconds;
        /// <summary>Its hair was dipped into another colour.</summary>
        public void Dip() => _dip = 1f;

        // ---------------------------------------------------------------- every frame

        /// <summary><paramref name="toWorld"/>: a point of the screen (HUD pixels) in the scene; <paramref name="perPixel"/>: scene units a HUD pixel.</summary>
        public void Update(float dt, System.Func<Vector2, Vector3> toWorld, float perPixel)
        {
            if (!Visible) return;
            dt = Mathf.Min(dt, 0.05f);
            _time += dt;
            bool writes = Tip.HasValue;
            _writes = Mathf.MoveTowards(_writes, writes ? 1f : 0f, dt / 0.25f);

            // where: on its way in an arc, hopping, cheering
            float up = 0f, squash = 0f;
            if (_leap < 1f)
            {
                _leap = Mathf.Min(1f, _leap + dt / _leapSeconds);
                float k = Mathf.SmoothStep(0f, 1f, _leap);
                Feet = Vector2.Lerp(_fromFeet, _toFeet, k);
                Size = Mathf.Lerp(_fromSize, _toSize, k);
                up = 4f * _leap * (1f - _leap) * _leapHigh;
                if (_leap >= 1f) _hopAt = _time - 0.42f;   // (lands: the squash below)
            }
            bool cheers = _time < _cheerUntil;
            float hop = (_time - _hopAt) / 0.42f;
            if (cheers)
            {
                float k = Mathf.Repeat(_time * 1.9f, 1f);
                up += 4f * k * (1f - k) * 0.24f * Size;
                squash = Mathf.Max(0f, 1f - 7f * Mathf.Min(k, 1f - k));
            }
            else if (hop < 1f) up += 4f * hop * (1f - hop) * _hopHigh * Size;
            else if (hop < 1.5f) squash = 1f - (hop - 1f) * 2f;
            if (writes) up = 0f;
            Air = up;

            // the way it faces
            float turn = 0f, nod = 0f;
            if (Look.HasValue && !cheers)
            {
                var to = Look.Value - (Feet - new Vector2(0f, 0.45f * Size));
                turn = Mathf.Clamp(to.x / 620f, -1f, 1f) * 46f;
                nod = Mathf.Clamp(-to.y / 700f, -0.4f, 1f) * 13f;
            }
            float ease = 1f - Mathf.Exp(-dt / 0.13f);
            _yaw = Mathf.Lerp(_yaw, writes ? -14f : turn, ease);
            _tilt = Mathf.Lerp(_tilt, nod, ease);
            float lean = writes ? 0f : Mathf.Sin(_time * 1.7f) * 1.6f;
            if (_leap < 1f) lean += Mathf.Clamp((_toFeet.x - _fromFeet.x) / 60f, -16f, 16f) * Mathf.Sin(_leap * Mathf.PI);
            lean = Mathf.Lerp(lean, -46f + 5f * Mathf.Sin(_time * 5f), _writes);   // the hair to the upper left: the body never covers what is written

            // the hair: a spring that lags behind its own top
            float s = Size / Tall * perPixel;
            var top = Feet - new Vector2(0f, up + Size);
            if (writes) top = Tip.Value;
            float side = dt > 0f ? (top.x - _lastTop.x) / dt / Mathf.Max(80f, Size) : 0f;
            if ((top - _lastTop).sqrMagnitude > 400f * 400f) side = 0f;
            _lastTop = top;
            float target = Mathf.Clamp(-side * 11f, -34f, 34f);
            _hairSpeed += ((target - _hair) * 150f - _hairSpeed * 10f) * dt;
            _hair += _hairSpeed * dt;
            _dip = Mathf.MoveTowards(_dip, 0f, dt / 0.45f);

            Pose(cheers, writes, squash);

            // in the scene
            float breathe = 1f + 0.012f * Mathf.Sin(_time * 2.3f) - 0.12f * squash - 0.10f * Mathf.Sin(_dip * Mathf.PI);
            if (_leap < 1f || (hop < 1f && !cheers)) breathe += 0.05f;
            _root.localScale = new Vector3(s * (2f - breathe), s * breathe, s * (2f - breathe));
            _root.rotation = Quaternion.AngleAxis(-lean, Vector3.forward) * Quaternion.Euler(0f, 180f - _yaw, 0f) * Quaternion.Euler(-_tilt * 0.6f, 0f, 0f);
            _root.position = toWorld(Feet - new Vector2(0f, up)) + new Vector3(0f, 0f, -3f);
            if (writes && _bones.TryGetValue("Hair3", out var hair))
            {
                var tip = hair.At.TransformPoint(_tipLocal);
                var at = toWorld(Tip.Value);
                _root.position += new Vector3(at.x - tip.x, at.y - tip.y, 0f);
                // where it would stand if it stopped now: a leap starts from there
                Feet = Tip.Value + new Vector2(0.62f, 0.66f) * Size;
                _toFeet = Feet;
            }
            _material.SetColor(PaintId, Paint);
            Face(cheers, writes);
        }

        void Pose(bool cheers, bool writes, float squash)
        {
            float t = _time;
            foreach (var b in _bones.Values) b.Turn = Quaternion.identity;
            Turn("Body", Quaternion.Euler(-_tilt * 0.4f, 0f, 0f));
            // the hair bends more toward its tip (model x is the screen's left: a bend to the right is +z)
            float sway = 3f * Mathf.Sin(t * 1.9f) + 24f * Mathf.Sin(_dip * Mathf.PI * 3f) * _dip;
            Turn("Hair1", Bend((_hair + sway) * 0.22f));
            Turn("Hair2", Bend((_hair + sway) * 0.36f));
            Turn("Hair3", Bend((_hair + sway) * 0.50f));

            // the arms: hanging, one up (the how-to, a wave), both up
            float hang = -66f + 3f * Mathf.Sin(t * 2.3f);
            bool waves = t < _waveUntil && !cheers;
            float right = Mathf.Lerp(hang, 64f, Mathf.SmoothStep(0f, 1f, RaiseRight)), left = Mathf.Lerp(hang, 40f, Mathf.SmoothStep(0f, 1f, RaiseLeft));
            float bendRight = 8f + 10f * RaiseRight, bendLeft = 8f + 24f * RaiseLeft;
            if (waves) { right = 50f + 10f * Mathf.Sin(t * 9f); bendRight = 22f + 26f * Mathf.Sin(t * 9f); }
            if (cheers) { right = left = 58f + 12f * Mathf.Sin(t * 13f); bendRight = bendLeft = 14f; }
            if (_leap < 1f) right = left = 18f;
            if (writes) { right = -12f + 8f * Mathf.Sin(t * 7f); left = 26f + 10f * Mathf.Sin(t * 6f + 1f); }
            float follow = 1f - Mathf.Exp(-Time.deltaTime / 0.07f);
            _armRight = Mathf.Lerp(_armRight, right, follow);
            _armLeft = Mathf.Lerp(_armLeft, left, follow);
            Arm(".L", -1f, _armRight, bendRight);   // (its left arm is on the screen's right, as in a mirror)
            Arm(".R", 1f, _armLeft, bendLeft);

            // the legs: standing, tucked in the air, kicking while it writes
            float kick = writes ? 26f * Mathf.Sin(t * 10f) : _leap < 1f ? 28f * Mathf.Sin(_leap * Mathf.PI) : 0f;
            Turn("Leg.L", Quaternion.Euler(kick, 0f, -4f * squash));
            Turn("Leg.R", Quaternion.Euler(_leap < 1f ? kick * 0.4f : -kick, 0f, 4f * squash));

            foreach (string name in Order)
            {
                if (!_bones.TryGetValue(name, out var b)) continue;
                if (b.Parent != null) b.Turn = b.Parent.Turn * b.Turn;
                b.At.rotation = _root.rotation * b.Turn * b.Rest;
            }
        }

        static readonly string[] Order = { "Root", "Body", "Hair1", "Hair2", "Hair3", "Arm.L", "Fore.L", "Hand.L", "Arm.R", "Fore.R", "Hand.R", "Leg.L", "Foot.L", "Leg.R", "Foot.R" };

        static Quaternion Bend(float degrees) => Quaternion.AngleAxis(degrees, Vector3.forward);

        void Turn(string bone, Quaternion q)
        {
            if (_bones.TryGetValue(bone, out var b)) b.Turn = q;
        }

        /// <summary>An arm <paramref name="up"/> degrees over level, its elbow bent <paramref name="bend"/> up. <paramref name="side"/>: +1 the model's +x.</summary>
        void Arm(string which, float side, float up, float bend)
        {
            Turn("Arm" + which, Bend(side * (up + ArmRest)) * Quaternion.AngleAxis(-side * 12f, Vector3.up));
            Turn("Fore" + which, Bend(side * bend));
        }

        void Face(bool cheers, bool writes)
        {
            bool glad = cheers || _time < _gladUntil, wow = _time < _wowUntil && !cheers;
            if (_time > _blinkAt + 0.13f) _blinkAt = _time + Random.Range(1.8f, 4.6f);
            string eyes = glad && !wow ? "eyes_happy" : _time > _blinkAt ? "eyes_shut" : "eyes_open";
            string mouth = wow ? "mouth_oh" : glad || writes || _time < _waveUntil || Leaping ? "mouth_grin" : "mouth_smile";
            foreach (var f in _faces) f.Value.enabled = f.Key == eyes || f.Key == mouth;
        }
    }
}
