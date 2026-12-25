using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Fairy
{
    /// <summary>The meshes of art/zana/folk.blend by name, and how tall each stands in the garden (metres).</summary>
    public sealed class FolkModels
    {
        static readonly Dictionary<string, float> Tall = new Dictionary<string, float>
        {
            ["Bunny"] = 0.44f, ["Hedgehog"] = 0.30f, ["Frog"] = 0.27f, ["Ladybird"] = 0.25f, ["Bee"] = 0.27f, ["Robin"] = 0.24f, ["Bear"] = 1.05f, ["Owl"] = 0.66f, ["Mother"] = 1.22f,
            ["Imp"] = 0.98f, ["Snapper"] = 0.94f, ["Lump"] = 1.12f, ["TrollMoss"] = 1.98f, ["TrollCrystal"] = 1.96f, ["TrollBlossom"] = 2.02f, ["Kid0"] = 0.50f, ["Kid1"] = 0.50f, ["Kid2"] = 0.50f,
        };

        readonly GameObject _folk;
        readonly Material _toy;
        readonly Dictionary<string, Mesh> _mesh = new Dictionary<string, Mesh>();
        readonly Dictionary<string, Stack<Piece>> _pool = new Dictionary<string, Stack<Piece>>();
        readonly Dictionary<string, Stack<Boned>> _resting = new Dictionary<string, Stack<Boned>>();
        readonly Transform _parent;

        /// <summary>One thing of one mesh that isn't bent by bones.</summary>
        public sealed class Piece
        {
            public string Name;
            public Transform At;
            public MeshRenderer Shown;
            public MaterialPropertyBlock Look = new MaterialPropertyBlock();
            /// <summary>The scale at which it is as tall as it should be; its height then.</summary>
            public float Size, High;
        }

        public FolkModels(ZanaKit kit, Transform parent)
        {
            _folk = kit.folk;
            _toy = kit.toy;
            _parent = parent;
            foreach (var f in kit.folk.GetComponentsInChildren<MeshFilter>(true)) _mesh[f.name] = f.sharedMesh;
        }

        public Material Toy => _toy;

        public Piece Take(string name)
        {
            if (_pool.TryGetValue(name, out var s) && s.Count > 0)
            {
                var old = s.Pop();
                old.At.gameObject.SetActive(true);
                return old;
            }
            if (!_mesh.TryGetValue(name, out var mesh))
            {
                Debug.LogError($"[Zana] Folk.fbx has no {name} (art/zana/README.md)");
                mesh = new Mesh();
            }
            var go = new GameObject(name);
            go.transform.SetParent(_parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _toy;
            ZanaKit.Plain(r);
            float high = Mathf.Max(0.01f, mesh.bounds.max.y);
            var p = new Piece { Name = name, At = go.transform, Shown = r, High = Tall.TryGetValue(name, out float t) ? t : high };
            p.Size = p.High / high;
            return p;
        }

        public void Back(Piece p)
        {
            p.At.gameObject.SetActive(false);
            if (!_pool.TryGetValue(p.Name, out var s)) _pool[p.Name] = s = new Stack<Piece>();
            s.Push(p);
        }

        /// <summary>One with bones: a kid, their mother, one of the wood's.</summary>
        public Boned TakeBoned(string name)
        {
            if (_resting.TryGetValue(name, out var s) && s.Count > 0) { var old = s.Pop(); old.Visible = true; return old; }
            return new Boned(_folk, name, _toy, _parent, Tall[name]);
        }

        public void Rest(Boned b)
        {
            b.Visible = false;
            if (!_resting.TryGetValue(b.Name, out var s)) _resting[b.Name] = s = new Stack<Boned>();
            s.Push(b);
        }

        /// <summary>Made beforehand, so that nobody's first coming holds a picture up.</summary>
        public void Prepare()
        {
            var made = new List<Boned>();
            foreach (var (name, many) in new[] { ("Imp", 5), ("Snapper", 4), ("Lump", 2), ("TrollMoss", 1), ("TrollCrystal", 1), ("TrollBlossom", 1) })
                for (int i = 0; i < many; i++) made.Add(TakeBoned(name));
            foreach (var b in made) Rest(b);
            var runes = new List<Piece>();
            foreach (string r in ShadowView.Runes) for (int i = 0; i < 3; i++) runes.Add(Take(r));
            foreach (var r in runes) Back(r);
        }
    }

    static class ToyIds
    {
        public static readonly int Flash = Shader.PropertyToID("_Flash"), Rim = Shader.PropertyToID("_Rim"), Flap = Shader.PropertyToID("_Flap"), TintA = Shader.PropertyToID("_TintA"), TintB = Shader.PropertyToID("_TintB");
    }

    /// <summary>Somebody on bones (named in Blender: Body, Head, Tail, Ear.L ...), posed by code.</summary>
    public sealed class Boned
    {
        public readonly Transform Root;
        public readonly string Name;
        public readonly float Size, High;
        public readonly MaterialPropertyBlock Look = new MaterialPropertyBlock();
        readonly Dictionary<string, (Transform at, Quaternion rest)> _bones = new Dictionary<string, (Transform, Quaternion)>();
        readonly Renderer _shown;

        public Boned(GameObject folk, string name, Material toy, Transform parent, float tall)
        {
            // the mesh and its bones lie side by side in the file: a copy of both
            Name = name;
            Root = new GameObject(name).transform;
            Root.SetParent(parent, false);
            SkinnedMeshRenderer from = null;
            foreach (var r in folk.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.name == name) from = r;
            if (from == null) { Debug.LogError($"[Zana] Folk.fbx has no {name} on bones"); return; }
            var top = from.rootBone != null ? from.rootBone : from.bones[0];
            while (top.parent != null && top.parent != folk.transform && top.name != name + " bones") top = top.parent;
            var rig = Object.Instantiate(top.gameObject, Root).transform;
            rig.name = top.name;
            foreach (var r in rig.GetComponentsInChildren<Renderer>(true)) { r.enabled = false; if (r.gameObject != rig.gameObject) Object.Destroy(r.gameObject); }
            var by = new Dictionary<string, Transform>();
            foreach (var t in rig.GetComponentsInChildren<Transform>(true)) if (!by.ContainsKey(t.name)) by[t.name] = t;
            var go = new GameObject(name + " skin");
            go.transform.SetParent(Root, false);
            var skin = go.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = from.sharedMesh;
            var bones = new Transform[from.bones.Length];
            for (int i = 0; i < bones.Length; i++) bones[i] = by[from.bones[i].name];
            skin.bones = bones;
            skin.rootBone = rig;
            skin.localBounds = new Bounds(new Vector3(0f, 0.5f, 0f), Vector3.one * 3f);
            skin.sharedMaterial = toy;
            skin.quality = SkinQuality.Bone2;
            ZanaKit.Plain(skin);
            _shown = skin;
            foreach (var t in rig.GetComponentsInChildren<Transform>(true)) if (t != rig) _bones[t.name] = (t, t.localRotation);
            High = tall;
            Size = tall / Mathf.Max(0.01f, from.sharedMesh.bounds.max.y);
        }

        public bool Visible { set { if (Root.gameObject.activeSelf != value) Root.gameObject.SetActive(value); } }

        /// <summary>A bone turned from how it was made, in the animal's own axes (x its right, y up, z ahead).</summary>
        public void Turn(string bone, float x, float y = 0f, float z = 0f)
        {
            if (!_bones.TryGetValue(bone, out var b)) return;
            b.at.localRotation = b.rest;
            var q = Root.rotation * Quaternion.Euler(x, y, z) * Quaternion.Inverse(Root.rotation);
            b.at.rotation = q * b.at.rotation;
        }

        public Transform Bone(string name) => _bones.TryGetValue(name, out var b) ? b.at : Root;
        public void Shown() => _shown.SetPropertyBlock(Look);
    }

    /// <summary>A kid: hops about at home, trembles when a shadow is near, kicks in its arms, sinks down in a bubble, gallops home.</summary>
    public sealed class KidView
    {
        readonly Boned _b;
        readonly int _i;
        float _hop = 9f, _hopHigh = 0.2f, _nextHop, _yaw = 160f, _look, _afraid, _time;
        KidIs _was;
        Vector3 _at;
        /// <summary>It falls: the seed over it is drawn.</summary>
        public bool Falls { get; private set; }
        public Vector3 At => _at;
        public float High => _b.High;
        public float Air { get; private set; }

        public KidView(FolkModels folk, int i)
        {
            _b = folk.TakeBoned("Kid" + i);
            _i = i;
            _nextHop = 1f + i * 0.8f;
        }

        public void Hop(float high = 0.22f, float wait = 0f)
        {
            _hop = -wait;
            _hopHigh = high;
        }

        /// <summary>One frame. look: where it looks in the garden; near: how near the nearest shadow is (metres).</summary>
        public void Tick(Kid k, float dt, Vector3 look, float near, bool glad)
        {
            _time += dt;
            _b.Visible = k.Is != KidIs.Gone;
            if (k.Is == KidIs.Gone) { _was = k.Is; return; }
            bool home = k.Is == KidIs.Home, taken = k.Is == KidIs.Taken;
            Falls = k.Is == KidIs.Runs && k.At.y > 0.05f;
            bool runs = k.Is == KidIs.Runs && !Falls;
            _at = k.Is != _was && _was == KidIs.Gone ? k.At : Vector3.Lerp(_at, k.At, 1f - Mathf.Exp(-dt / 0.05f));
            if (_was == KidIs.Runs && home) Hop(0.3f);
            _was = k.Is;
            _afraid = Mathf.MoveTowards(_afraid, home && near < 1.35f && !glad ? 1f : 0f, dt * 4f);
            _hop += dt / 0.42f;
            _nextHop -= dt;
            if (home && _nextHop < 0f)
            {
                _nextHop = Random.Range(glad ? 0.5f : 2.2f, glad ? 0.9f : 5f);
                if (_afraid < 0.3f) Hop(Random.Range(0.10f, glad ? 0.34f : 0.2f));
            }
            float up = _hop > 0f && _hop < 1f && home ? 4f * _hop * (1f - _hop) * _hopHigh : 0f, land = home && _hop >= 1f && _hop < 1.4f ? 1f - (_hop - 1f) / 0.4f : 0f;
            // three quarters to us at home; the way it runs
            var d = look - _at;
            float want = runs ? (NightRules.Home[_i].x > _at.x ? 90f : -90f) : 180f - Mathf.Clamp(d.x * 34f, -62f, 62f);
            _yaw = Mathf.LerpAngle(_yaw, want, 1f - Mathf.Exp(-dt / 0.12f));
            _look = Mathf.Lerp(_look, Mathf.Clamp(d.y * 16f, -8f, 30f), 1f - Mathf.Exp(-dt / 0.15f));
            float gallop = _time * 24f, shiver = _afraid * Mathf.Sin(_time * 55f) * 1.6f;
            if (runs) up = Mathf.Abs(Mathf.Sin(gallop * 0.5f)) * 0.09f;
            Air = up;
            float swing = taken || Falls ? Mathf.Sin(_time * (taken ? 21f : 6f)) * (taken ? 24f : 14f) : 0f;
            var root = _b.Root;
            root.position = _at + Vector3.up * up;
            root.rotation = Quaternion.Euler(0f, _yaw + shiver, 0f) * Quaternion.Euler(runs ? Mathf.Sin(gallop) * 9f : up > 0f ? -14f * Mathf.Cos(_hop * Mathf.PI) : 0f, 0f, taken ? Mathf.Sin(_time * 9f) * 7f : shiver * 0.6f);
            float s = _b.Size, q = 1f - 0.16f * land - 0.10f * _afraid + (up > 0.05f && home ? 0.05f : 0f);
            root.localScale = new Vector3(s * (2f - q), s * q, s * (2f - q));
            _b.Turn("Head", -_look + (runs ? -Mathf.Sin(gallop) * 10f : 4f * Mathf.Sin(_time * 1.7f + _i)) + 10f * _afraid, 5f * Mathf.Sin(_time * 0.9f + _i * 2f), 6f * Mathf.Sin(_time * 1.1f + _i));
            float flick = Mathf.Max(0f, Mathf.Sin(_time * 1.3f + _i * 1.9f) - 0.93f) * 300f, ears = 26f * _afraid - up * 90f - (Falls ? 40f : 0f);
            _b.Turn("Ear.L", 0f, 0f, -ears - flick);
            _b.Turn("Ear.R", 0f, 0f, ears + (runs ? 14f * Mathf.Sin(gallop) : 0f));
            _b.Turn("Tail", _afraid * 40f, 0f, Mathf.Sin(_time * (glad ? 22f : 9f)) * (home ? 18f : 26f) * (1f - _afraid));
            float a = runs ? Mathf.Sin(gallop) * 46f : swing, b = runs ? Mathf.Sin(gallop + 2.6f) * 46f : -swing, tuck = up * 130f;
            _b.Turn("Fore.L", a - tuck); _b.Turn("Fore.R", runs ? a * 0.8f : -a - tuck);
            _b.Turn("Hind.L", b + tuck); _b.Turn("Hind.R", runs ? b * 0.8f : -b + tuck);
        }
    }

    /// <summary>
    /// One of the wood's mischief, by its bones: an imp or a snapping flower on foot, the flower flying, a young troll, a great one. It wears its signs as shining runes: the
    /// one to draw now large before it, the next ones small on its arms. A sign throws and squashes it; with the last one the spell is gone, and it with it.
    /// </summary>
    public sealed class ShadowView
    {
        public static readonly string[] Runes = { "Rune_dash", "Rune_bar", "Rune_vee", "Rune_roof", "Rune_ring", "Rune_bolt" };
        // what stands out from each sign's own colour: crests and eyes
        static readonly Color32[] Accents = { new Color32(255, 180, 60, 255), new Color32(63, 208, 224, 255), new Color32(255, 127, 180, 255), new Color32(138, 92, 240, 255), new Color32(123, 224, 160, 255), new Color32(184, 240, 90, 255) };

        sealed class Rune
        {
            public Transform On;                // where it hangs on its owner
            public float Size, Out;             // as made: how large, how far before that place
            public FolkModels.Piece Shown;
            public int Sign = -1;
            public float Age = 9f;
        }

        public readonly int Id;
        public readonly Being Kind;
        readonly FolkModels _folk;
        readonly Boned _b;
        readonly bool _flower, _flies;
        readonly Rune[] _runes;
        float _time, _hit = 9f, _yaw, _gone = -1f, _took = 9f, _call = 9f, _born, _holds, _off;
        Color _hide, _accent;
        Vector3 _at;
        bool _placed;
        /// <summary>The signs drawn on it that the player has seen arrive.</summary>
        public int Done;
        public bool Finished => _gone >= 0.07f;
        public bool Bursts => _gone >= 0f;
        public Vector3 At => _at;
        public Vector3 Middle => _at + Vector3.up * _b.High * 0.5f;
        public Vector3 Top => _at + Vector3.up * _b.High * (Kind == Being.Great ? 0.72f : 0.85f);
        /// <summary>The rune to be drawn now, in the garden.</summary>
        public Vector3 RuneAt => _runes[0].Shown != null ? _runes[0].Shown.At.position : Middle;
        public Doing Doing { get; private set; }
        /// <summary>(a flying one is smaller: it must fit over the others)</summary>
        float Scale => _b.Size * (_flies ? 0.84f : 1f);

        public ShadowView(FolkModels folk, Shadow s)
        {
            Id = s.Id;
            Kind = s.Kind;
            Done = s.Done;
            _folk = folk;
            _flies = Kind == Being.Moth;
            _flower = _flies || Kind == Being.Drop && !s.Teach && s.Id % 3 == 0;
            _b = folk.TakeBoned(Kind == Being.Lump ? "Lump" : Kind == Being.Great ? s.Inside == Animal.Bear ? "TrollMoss" : s.Inside == Animal.Owl ? "TrollCrystal" : "TrollBlossom" : _flower ? "Snapper" : "Imp");
            _runes = Kind switch
            {
                Being.Great => new[] { Hang("Rune", 0.235f, 0.02f), Hang("Rune.R", 0.125f, 0.03f), Hang("Rune.L", 0.125f, 0.03f) },
                Being.Lump => new[] { Hang("Rune", 0.180f, 0.02f), Hang("Fist.R", 0.092f, 0.15f), Hang("Fist.L", 0.092f, 0.15f) },
                _ => _flower ? new[] { Hang("Rune", 0.155f, 0.02f), Hang("Leaf.R", 0.090f, 0.12f, 0.20f), Hang("Leaf.L", 0.090f, 0.12f, 0.20f) } : new[] { Hang("Rune", 0.155f, 0.02f), Hang("Hand.R", 0.090f, 0.09f), Hang("Hand.L", 0.090f, 0.09f) },
            };
            _time = s.Id * 1.7f;
            _yaw = 180f + (s.Side < 0 ? -30f : 30f);
            Colours(s, 1f);
        }

        /// <summary>A place for a rune on a bone; along: how far out on it.</summary>
        Rune Hang(string bone, float size, float before, float along = 0f)
        {
            var b = _b.Bone(bone);
            var at = b.Find("rune");
            if (at == null)
            {
                at = new GameObject("rune").transform;
                at.position = b.position + b.up * (along * _b.Root.lossyScale.x);
                at.SetParent(b, true);
            }
            return new Rune { On = at, Size = size, Out = before };
        }

        public void Hit() => _hit = 0f;
        public void Call() => _call = 0f;
        public void Burst() { if (_gone < 0f) _gone = 0f; }

        public void Leave()
        {
            foreach (var r in _runes) Take(r, -1);
            _folk.Rest(_b);
        }

        /// <summary>The kids are gone and it goes after them: off the way it came. True once it's out of the picture.</summary>
        public bool Slinks(float dt)
        {
            float side = _at.x == 0f ? 1f : Mathf.Sign(_at.x);
            _off += side * dt * 1.5f;
            return Mathf.Abs(_at.x + _off) > 4.6f;
        }

        void Take(Rune r, int sign)
        {
            if (r.Sign == sign) return;
            if (r.Shown != null) _folk.Back(r.Shown);
            r.Shown = sign >= 0 ? _folk.Take(Runes[sign]) : null;
            r.Sign = sign;
            r.Age = 0f;
        }

        /// <summary>The wood's small ones are the colour of the sign they wear.</summary>
        void Colours(Shadow s, float quick)
        {
            int sign = (int)s.Signs[Mathf.Min(Done, s.Signs.Length - 1)];
            _hide = Color.Lerp(_hide, Color.Lerp(ZanaSheet.Colours[sign], Color.white, 0.16f), quick);
            _accent = Color.Lerp(_accent, Accents[sign], quick);
        }

        public void Tick(Shadow s, float dt)
        {
            _time += dt;
            _born += dt;
            _hit += dt;
            _call += dt;
            if (_gone >= 0f) _gone += dt;
            if (s != null)
            {
                if (Doing != Doing.Takes && s.Doing == Doing.Takes) _took = 0f;
                Doing = s.Doing;
                _at = _placed ? Vector3.Lerp(_at, s.At, 1f - Mathf.Exp(-dt / 0.045f)) : s.At;
                _placed = true;
                Colours(s, 1f - Mathf.Exp(-dt / 0.08f));
            }
            _took += dt;
            bool stunned = s != null && s.Stun > 0f, walks = s != null && !stunned && (Doing == Doing.Comes || Doing == Doing.Carries) || _off != 0f;
            bool holds = Doing is Doing.Takes or Doing.Carries;
            _holds = Mathf.MoveTowards(_holds, holds && !stunned ? 1f : 0f, dt * 5f);
            float side = s == null ? 0f : Doing == Doing.Carries ? s.Side : -Mathf.Sign(_at.x);
            _yaw = Mathf.LerpAngle(_yaw, 180f - side * (Doing == Doing.Waits ? 10f : Doing == Doing.Carries ? 42f : 32f), 1f - Mathf.Exp(-dt / 0.14f));
            float quick = Mathf.Clamp(s != null ? s.Pace / 0.36f : 1f, 0.8f, 2.6f), step = _time * 7.5f * Mathf.Sqrt(quick), go = walks ? 1f : 0f;
            float up = 0f, tilt = 0f, nod = 0f, squash = 0f, shock = _hit < 0.7f ? Mathf.Exp(-_hit * 5f) : 0f;
            if (_flies) { up = 0.07f * Mathf.Sin(_time * 3.1f); tilt = 6f * Mathf.Sin(_time * 2.3f); }
            else if (Kind == Being.Great)
            {
                if (walks) { up = Mathf.Abs(Mathf.Sin(step * 0.42f)) * 0.05f; tilt = 4f * Mathf.Sin(step * 0.42f); }
                squash = 0.012f * Mathf.Sin(_time * 2.2f);
            }
            else
            {
                if (walks) { up = Mathf.Abs(Mathf.Sin(step * 0.5f)) * 0.06f; tilt = 6f * Mathf.Sin(step * 0.5f); }
                else if (Doing == Doing.Waits && Kind == Being.Drop) up = Mathf.Max(0f, Mathf.Sin(_time * 5f)) * 0.07f;      // (hops on the spot, full of itself)
                squash = 0.02f * Mathf.Sin(_time * 3.4f);
            }
            // hit: flat, then long, then still
            if (_hit < 0.6f) { squash += 0.26f * Mathf.Exp(-_hit * 9f) * Mathf.Cos(_hit * 26f); tilt += 15f * Mathf.Sign(_at.x) * Mathf.Exp(-_hit * 7f); }
            if (_took < 0.4f) nod = 24f * Mathf.Sin(_took / 0.4f * Mathf.PI);
            float roar = Kind == Being.Great && _call < 0.9f ? Mathf.Sin(_call / 0.9f * Mathf.PI) : 0f;
            float grow = Mathf.Min(1f, 0.6f + _born * 2.5f);
            if (_gone >= 0f) { grow = 1f + 2.4f * _gone; squash = -0.06f; }
            var t = _b.Root;
            t.position = _at + new Vector3(_off, up, 0f);
            t.rotation = Quaternion.AngleAxis(-tilt, Vector3.forward) * Quaternion.Euler(0f, _yaw, 0f) * Quaternion.Euler(nod, 0f, 0f);
            float k = Scale * grow;
            t.localScale = new Vector3(k * (1f + squash * 0.7f), k * (1f - squash), k * (1f + squash * 0.7f));
            Pose(step, go, shock, roar, s);

            float white = Mathf.Max(_hit < 0.16f ? (Kind == Being.Great ? 0.40f : 0.60f) * (1f - _hit / 0.16f) : 0f, _gone >= 0f ? 0.6f : 0f);
            // (brighter than white: half of it still reads as light, not as grey)
            _b.Look.SetColor(ToyIds.Flash, new Color(1.5f, 1.38f, 1.2f, white));
            _b.Look.SetColor(ToyIds.Rim, new Color(1f, 0.95f, 0.85f, 0.16f));
            _b.Look.SetColor(ToyIds.TintA, _hide);
            _b.Look.SetColor(ToyIds.TintB, _accent);
            _b.Shown();
            Wear(s, dt, grow);
        }

        /// <summary>Arms, legs, ears, leaves.</summary>
        void Pose(float step, float go, float shock, float roar, Shadow s)
        {
            float a = Mathf.Sin(step * 0.5f + 1.57f), idle = Mathf.Sin(_time * 2.6f), w = Mathf.Sin(_time * 9f);
            float hold = _holds * _holds * (3f - 2f * _holds);
            if (Kind == Being.Great)
            {
                a = Mathf.Sin(step * 0.42f + 1.57f);
                // it holds a kid up in the hand that is behind as it goes
                bool left = s != null && s.Side > 0;
                float up = roar * 95f;
                _b.Turn("Leg.L", a * 20f * go); _b.Turn("Leg.R", -a * 20f * go);
                _b.Turn("Arm.L", -a * 10f * go - 16f * roar, 0f, -(5f + 3f * idle) - up - 26f * shock - (left ? 118f * hold : 0f));
                _b.Turn("Arm.R", a * 10f * go - 16f * roar, 0f, 5f + 3f * idle + up + 26f * shock + (left ? 0f : 118f * hold));
                _b.Turn("Fore.L", -14f - a * 8f * go, 0f, left ? -20f * hold : 0f); _b.Turn("Fore.R", -14f + a * 8f * go, 0f, left ? 0f : 20f * hold);
                _b.Turn("Head", -12f * roar + 14f * shock, 4f * Mathf.Sin(_time * 0.8f), 3f * Mathf.Sin(_time * 1.1f) + 5f * roar * w);
                return;
            }
            if (Kind == Being.Lump)
            {
                _b.Turn("Leg.L", a * 26f * go); _b.Turn("Leg.R", -a * 26f * go);
                _b.Turn("Arm.L", -a * 24f * go, 0f, -(8f + 4f * idle) - 40f * shock - 128f * hold); _b.Turn("Arm.R", a * 24f * go, 0f, 8f + 4f * idle + 40f * shock + 128f * hold);
                _b.Turn("Crest", 0f, 0f, 10f * Mathf.Sin(_time * 3.1f) + a * 12f * go + 20f * shock * w);
                return;
            }
            if (_flower)
            {
                float beat = Mathf.Sin(_time * 21f);
                _b.Turn("Stem", _flies ? 10f : 0f, 0f, (_flies ? 3f : 7f) * Mathf.Sin(_flies ? _time * 2.3f : step * 0.5f));
                _b.Turn("Head", -8f * go - 24f * hold * Mathf.Abs(w) * 0.4f + 20f * shock, 6f * idle, 7f * Mathf.Sin(_time * 3.3f));
                if (_flies)
                {
                    _b.Turn("Leaf.L", 0f, 0f, -14f - 36f * beat); _b.Turn("Leaf.R", 0f, 0f, 14f + 36f * beat);
                    _b.Turn("Root.L", 22f + 8f * idle, 0f, 34f - 10f * idle - 20f * hold); _b.Turn("Root.R", 22f - 8f * idle, 0f, -34f - 10f * idle + 20f * hold);
                }
                else
                {
                    _b.Turn("Leaf.L", 0f, 0f, -8f * idle - 30f * shock - 62f * hold - 10f * a * go); _b.Turn("Leaf.R", 0f, 0f, 8f * idle + 30f * shock + 62f * hold - 10f * a * go);
                    _b.Turn("Root.L", a * 16f * go, 0f, 6f * a * go); _b.Turn("Root.R", -a * 16f * go, 0f, 6f * a * go);
                }
                return;
            }
            // an imp: scurries, its ears flying after it; both paws up under a kid
            float wave = Doing == Doing.Waits ? 1f : 0f;
            _b.Turn("Leg.L", a * 38f * go); _b.Turn("Leg.R", -a * 38f * go);
            _b.Turn("Arm.L", -a * 34f * go, 0f, -(6f + 5f * idle) - 60f * shock - 112f * hold); _b.Turn("Arm.R", a * 34f * go, 0f, 6f + 5f * idle + 60f * shock + 112f * hold + wave * (88f + 10f * w));
            _b.Turn("Hand.L", -18f * go, 0f, -26f * hold); _b.Turn("Hand.R", -18f * go, 0f, 26f * hold + wave * (34f + 16f * w));
            _b.Turn("Head", 6f * go + 18f * shock, 0f, 7f * Mathf.Sin(_time * 2.2f) * (1f - go) - 4f * a * go);
            float ear = 9f * Mathf.Sin(step + 0.9f) * go + 5f * idle + 26f * shock;
            _b.Turn("Ear.L", 0f, 14f * go, ear); _b.Turn("Ear.R", 0f, -14f * go, -ear);
            _b.Turn("Crest", -30f * hold - 8f * go * Mathf.Abs(a));
        }

        /// <summary>Its runes: before it, turned to us more than it is itself.</summary>
        void Wear(Shadow s, float dt, float grow)
        {
            if (Bursts) { foreach (var r in _runes) Take(r, -1); return; }
            float yaw = Mathf.LerpAngle(_yaw, 180f, 0.6f);
            bool takes = Doing is Doing.Takes or Doing.Carries;
            for (int i = 0; i < _runes.Length; i++)
            {
                var r = _runes[i];
                if (s != null) Take(r, Done + i < s.Signs.Length && Doing != Doing.Left ? (int)s.Signs[Done + i] : -1);
                r.Age += dt;
                if (r.Shown == null) continue;
                float pop = 1f - Mathf.Exp(-r.Age * 9f) * Mathf.Cos(r.Age * 16f), beat = i > 0 ? 1f : takes ? 1f + 0.14f * Mathf.Abs(Mathf.Sin(_time * 9f)) : 1f + 0.025f * Mathf.Sin(_time * 4f);
                var turn = Quaternion.Euler(0f, yaw, 0f);
                var t = r.Shown.At;
                t.position = r.On.position + turn * Vector3.forward * (r.Out * Scale);
                t.rotation = turn;
                t.localScale = Vector3.one * (r.Size * Scale * grow * beat * Mathf.Max(0.02f, pop));
                r.Shown.Look.SetColor(ToyIds.Flash, new Color(1.6f, 1.6f, 1.5f, r.Age < 0.18f && i == 0 && _born > 0.5f ? 0.8f * (1f - r.Age / 0.18f) : 0f));
                r.Shown.Look.SetColor(ToyIds.Rim, Color.clear);
                r.Shown.Shown.SetPropertyBlock(r.Shown.Look);
            }
        }
    }

    /// <summary>An animal that had been turned into mischief: tumbles out, hops to a place in the meadow and stays to watch.</summary>
    public sealed class AnimalView
    {
        public readonly Animal Kind;
        readonly FolkModels _folk;
        readonly FolkModels.Piece _p;
        readonly Boned _goat;
        Vector3 _from, _to;
        float _go, _seconds, _time, _hop = 9f, _next;
        bool _leaves;
        public bool Gone => _leaves && _go >= 1f;
        public Vector3 At { get; private set; }
        public float Air { get; private set; }
        public float High => _goat != null ? _goat.High : _p.High;
        public int Spot;

        static string NameOf(Animal a) => a == Animal.Goat ? "Mother" : a.ToString();
        public static bool Flies(Animal a) => a is Animal.Ladybird or Animal.Bee or Animal.Robin or Animal.Owl;

        public AnimalView(FolkModels folk, Animal kind, Vector3 from, Vector3 to, int spot)
        {
            Kind = kind;
            _folk = folk;
            Spot = spot;
            if (kind == Animal.Goat) _goat = folk.TakeBoned("Mother"); else _p = folk.Take(NameOf(kind));
            At = _from = from;
            _to = to;
            _seconds = Mathf.Clamp(Vector3.Distance(from, to) / 1.9f, 0.7f, 1.7f);
            _time = Random.Range(0f, 9f);
            _next = Random.Range(2f, 6f);
        }

        public void Hop(float wait) => _hop = -wait;

        /// <summary>Makes room for others: off into the wood.</summary>
        public void Off()
        {
            if (_leaves) return;
            _leaves = true;
            _from = At;
            _to = new Vector3(Mathf.Sign(At.x) * 5.2f, Flies(Kind) ? 2.4f : 0f, At.z + 0.6f);
            _go = 0f;
            _seconds = Mathf.Max(0.8f, Vector3.Distance(_from, _to) / 1.8f);
        }

        public void Leave() { if (_goat != null) _folk.Rest(_goat); else _folk.Back(_p); }

        public void Tick(float dt)
        {
            _time += dt;
            _hop += dt / 0.4f;
            _next -= dt;
            if (_next < 0f) { _next = Random.Range(2.5f, 7f); if (_hop > 1.4f) _hop = 0f; }
            bool flies = Flies(Kind);
            float up = 0f, yaw = 180f - Mathf.Clamp(At.x * -13f, -34f, 34f), nod = 0f;
            if (_go < 1f)
            {
                _go = Mathf.Min(1f, _go + dt / _seconds);
                float hops = Mathf.Max(2f, Mathf.Round(_seconds / 0.34f));
                var p = Vector3.Lerp(_from, _to, _go);
                float arc = Mathf.Sin(_go * Mathf.PI) * (flies ? 0.5f : 0.12f);
                up = arc + (flies ? 0f : Mathf.Abs(Mathf.Sin(_go * Mathf.PI * hops)) * 0.30f);
                At = p;
                float way = _to.x - _from.x;
                if (Mathf.Abs(way) > 0.2f) yaw = Mathf.LerpAngle(way > 0f ? 105f : -105f, yaw, Mathf.Clamp01((_go - 0.8f) / 0.2f));
            }
            else if (_hop > 0f && _hop < 1f) up = 4f * _hop * (1f - _hop) * (flies ? 0.10f : 0.16f);
            float land = _hop >= 1f && _hop < 1.35f ? 1f - (_hop - 1f) / 0.35f : 0f, flap = 0f;
            if (flies)
            {
                bool air = _go < 1f || _to.y > 0.3f && Kind is Animal.Bee or Animal.Ladybird;
                flap = air || up > 0.01f ? Mathf.Sin(_time * (Kind == Animal.Bee ? 60f : 26f)) * 0.8f : 0f;
                if (air) up += 0.05f * Mathf.Sin(_time * 2.6f);
            }
            nod = 3f * Mathf.Sin(_time * 1.3f);
            Air = up;
            float q = 1f + 0.018f * Mathf.Sin(_time * 2.4f) - 0.14f * land + (up > 0.06f ? 0.06f : 0f);
            var t = _goat != null ? _goat.Root : _p.At;
            float k = _goat != null ? _goat.Size : _p.Size;
            t.position = At + Vector3.up * up;
            t.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(nod, 0f, 2f * Mathf.Sin(_time * 1.9f));
            t.localScale = new Vector3(k * (2f - q), k * q, k * (2f - q));
            if (_goat != null)
            {
                float g = _go < 1f ? Mathf.Sin(_time * 15f) * 30f : 0f;
                _goat.Turn("Head", 4f * Mathf.Sin(_time * 1.2f) + 6f, 8f * Mathf.Sin(_time * 0.7f));
                _goat.Turn("Tail", 0f, 0f, 16f * Mathf.Sin(_time * 8f));
                _goat.Turn("Fore.L", g); _goat.Turn("Fore.R", -g); _goat.Turn("Hind.L", -g); _goat.Turn("Hind.R", g);
                return;
            }
            _p.Look.SetColor(ToyIds.Flash, new Color(1f, 0.95f, 0.8f, _go < 0.12f && !_leaves ? 0.7f : 0f));
            _p.Look.SetColor(ToyIds.Rim, Color.clear);
            _p.Look.SetFloat(ToyIds.Flap, flap);
            _p.Shown.SetPropertyBlock(_p.Look);
        }
    }
}
