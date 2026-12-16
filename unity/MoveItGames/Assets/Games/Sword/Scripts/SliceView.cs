using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Sword
{
    /// <summary>
    /// Speed Slice's things in the world (2026-12-08): the wooden stand in the middle of the platform between the two
    /// knights, each thing dropping onto it (art/sword/slice.py's, from Resources/Slice.fbx, lit like the places by
    /// Tundu/Place), shaking when a blade bounces off it, cut open along the winner's cut (<see cref="MeshSlicer"/>: the cut
    /// face in the thing's inside colours, <see cref="Inside"/>) and its halves tumbling apart onto the planks, or off their
    /// edge into the water; taken away when nobody cut it.
    /// </summary>
    public sealed class SliceView : MonoBehaviour
    {
        /// <summary>The stand's top above the platform (slice.py's STAND_TOP): where a thing's origin sits.</summary>
        public const float StandTop = 0.72f;
        /// <summary>The things drawn this much bigger than slice.py made them (read on a TV across the room).</summary>
        public const float ThingScale = 1.5f;
        const float DropHeight = 1.5f, Gravity = 9.81f;

        Material _material;
        SwordFx _fx;
        SwordWorld _world;
        readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();
        GameObject _stand, _thing;
        SliceThing _kind;
        float _dropAt = -10f, _dropLength = 0.6f, _wobble, _gone = -1f;
        Vector3 _thingCentre;

        sealed class Piece
        {
            public Transform T;
            public Vector3 V, Spin;
            public bool Landed, Wet;
            public float Age, Radius;
        }

        readonly List<Piece> _pieces = new List<Piece>();

        public static SliceView Create(SwordWorld world, Material place, SwordFx fx)
        {
            var go = new GameObject("Speed Slice");
            go.transform.SetParent(world.transform, false);
            var v = go.AddComponent<SliceView>();
            v._world = world;
            v._material = place;
            v._fx = fx;
            foreach (var m in Resources.LoadAll<Mesh>("Slice")) v._meshes[m.name] = m;
            if (v._meshes.Count == 0) Debug.LogWarning("[Slice] Resources/Slice.fbx has no meshes");
            v._stand = v.Make("Slice_Stand", "Stand");
            if (v._stand != null) v._stand.transform.localPosition = new Vector3(0f, SwordWorld.PlatformY, 0f);
            v.Show(false);
            return v;
        }

        GameObject Make(string mesh, string name, Mesh m = null)
        {
            if (m == null && !_meshes.TryGetValue(mesh, out m)) return null;
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        public void Show(bool on)
        {
            gameObject.SetActive(on);
            if (!on) Clear();
        }

        /// <summary>The thing on the stand now (null: none, or cut).</summary>
        public bool HasThing => _thing != null;
        /// <summary>Its middle in the world (where the arrow and the sparks go).</summary>
        public Vector3 ThingCentre => transform.TransformPoint(new Vector3(0f, SwordWorld.PlatformY + StandTop, 0f) + _thingCentre * ThingScale);
        /// <summary>The stand's top in the world.</summary>
        public Vector3 StandTopWorld => transform.TransformPoint(new Vector3(0f, SwordWorld.PlatformY + StandTop, 0f));
        /// <summary>The thing has landed and sits still.</summary>
        public bool Settled => _thing != null && Time.time - _dropAt >= _dropLength;

        public void Clear()
        {
            if (_thing != null) Destroy(_thing);
            _thing = null;
            foreach (var p in _pieces) if (p.T != null) Destroy(p.T.gameObject);
            _pieces.Clear();
        }

        /// <summary>A new thing drops onto the stand (the last one's halves sink away).</summary>
        public void NewThing(SliceThing kind, float dropSeconds)
        {
            if (_thing != null) Destroy(_thing);
            foreach (var p in _pieces) p.Age = Mathf.Max(p.Age, 30f);   // they shrink away (Update)
            _kind = kind;
            _thing = Make("Slice_" + kind, kind.ToString());
            if (_thing == null) return;
            var mesh = _thing.GetComponent<MeshFilter>().sharedMesh;
            _thingCentre = mesh.bounds.center;
            _dropAt = Time.time;
            _dropLength = Mathf.Max(0.2f, dropSeconds);
            _wobble = 0f;
            _gone = -1f;
            Place(0f);
        }

        /// <summary>A blade bounced off it: it shakes.</summary>
        public void Wobble(float strength = 1f) => _wobble = Mathf.Max(_wobble, strength);

        /// <summary>Nobody cut it: it pops away.</summary>
        public void TakeAway()
        {
            if (_thing == null) return;
            _gone = Time.time;
            _fx?.Whoosh(ThingCentre);
        }

        /// <summary>
        /// The cut: the thing opens along the plane through its middle whose normal is <paramref name="normal"/> (world),
        /// the halves pushed apart along it and up, spinning, with the thing's insides bursting from the cut.
        /// </summary>
        public void Cut(Vector3 normal, float strength = 1f)
        {
            if (_thing == null) return;
            var src = _thing.GetComponent<MeshFilter>().sharedMesh;
            var (rim, middle) = Inside(_kind);
            var local = _thing.transform.InverseTransformDirection(normal);
            if (!MeshSlicer.Cut(src, _thingCentre, local, rim.linear, middle.linear, out var a, out var b, out var ca, out var cb))
            {
                TakeAway();
                return;
            }
            var at = ThingCentre;
            float radius = src.bounds.extents.magnitude * 0.6f * ThingScale;
            for (int k = 0; k < 2; k++)
            {
                var m = k == 0 ? a : b;
                var c = k == 0 ? ca : cb;
                float sign = k == 0 ? 1f : -1f;
                var go = Make(null, $"{_kind} {(k == 0 ? "A" : "B")}", m);
                go.transform.position = _thing.transform.TransformPoint(c);
                go.transform.rotation = _thing.transform.rotation;
                go.transform.localScale = Vector3.one * ThingScale;
                var push = normal.normalized * sign * Random.Range(1.4f, 2.3f) * strength + Vector3.up * Random.Range(1.2f, 1.9f);
                var spin = Vector3.Cross(Vector3.up, normal).normalized * sign * Random.Range(240f, 420f) + Random.insideUnitSphere * 80f;
                _pieces.Add(new Piece { T = go.transform, V = push, Spin = spin, Radius = radius * 0.7f });
            }
            Destroy(_thing);
            _thing = null;
            // the insides burst from the cut, the colour of the flesh, the crumb, the yolk
            _fx?.Hit(at, true, middle, "", 0.9f);
            _fx?.Shockwave(at, Color.Lerp(middle, Color.white, 0.4f), 1.2f);
        }

        void Place(float wobble)
        {
            if (_thing == null) return;
            float t = Time.time - _dropAt;
            float y = 0f, squash = 1f;
            if (t < _dropLength)
            {
                // falling: eased in like a drop, a tiny squash as it lands
                float u = t / _dropLength;
                y = DropHeight * (1f - u * u);
            }
            else if (t < _dropLength + 0.22f)
            {
                float u = (t - _dropLength) / 0.22f;
                squash = 1f - 0.12f * Mathf.Sin(u * Mathf.PI) * (1f - u);
            }
            float gone = _gone > 0f ? Mathf.Clamp01((Time.time - _gone) / 0.3f) : 0f;
            var tr = _thing.transform;
            tr.localPosition = new Vector3(0f, SwordWorld.PlatformY + StandTop + y + 0.25f * gone, 0f);
            float sway = Mathf.Sin(Time.time * 1.6f) * 2.5f;
            tr.localRotation = Quaternion.Euler(wobble * 14f * Mathf.Sin(Time.time * 38f), 18f + sway, wobble * 10f * Mathf.Sin(Time.time * 31f));
            float s = ThingScale * (1f - gone) * (1f + 0.04f * wobble);
            tr.localScale = new Vector3(s / Mathf.Sqrt(squash), s * squash, s / Mathf.Sqrt(squash));
            if (gone >= 1f)
            {
                Destroy(_thing);
                _thing = null;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _wobble = Mathf.MoveTowards(_wobble, 0f, dt * 2.2f);
            Place(_wobble);
            // the halves: thrown, they land on the planks (or splash into the water past the platform's edge) and lie there;
            // when the next thing comes they shrink away
            float waterY = _world != null && _world.Place == 3 ? -4.2f : 0f;
            for (int i = _pieces.Count - 1; i >= 0; i--)
            {
                var p = _pieces[i];
                if (p.T == null) { _pieces.RemoveAt(i); continue; }
                p.Age += dt;
                var pos = p.T.position;
                bool over = Mathf.Abs(pos.x) < 1.2f && Mathf.Abs(pos.z) < SwordWorld.Half;
                float floor = over ? SwordWorld.PlatformY + p.Radius * 0.55f : waterY - 0.4f;
                if (!p.Landed)
                {
                    p.V.y -= Gravity * dt;
                    pos += p.V * dt;
                    p.T.rotation = Quaternion.Euler(p.Spin * dt) * p.T.rotation;
                    if (pos.y <= floor)
                    {
                        if (over && p.V.y < -1.2f)
                        {
                            // a bounce on the planks
                            pos.y = floor;
                            p.V = new Vector3(p.V.x * 0.45f, -p.V.y * 0.3f, p.V.z * 0.45f);
                            p.Spin *= 0.4f;
                        }
                        else if (over)
                        {
                            pos.y = floor;
                            p.Landed = true;
                        }
                    }
                    if (!over && !p.Wet && pos.y <= waterY + 0.05f)
                    {
                        p.Wet = true;
                        var at = new Vector3(pos.x, waterY, pos.z);
                        _fx?.Splash(at, waterY < -1f);
                        if (waterY > -1f) _world?.Splash(at, 0.5f);
                        GameAudio.Sfx(waterY < -1f ? "sword_poof" : "sword_splash", 0.45f, 1.4f);
                    }
                    p.T.position = pos;
                }
                // shrinking away: the next thing came, or it sank
                float shrink = p.Age > 30f ? Mathf.Clamp01((p.Age - 30f) / 0.3f) : p.Wet ? Mathf.Clamp01((p.Age - 1.2f) / 0.6f) : 0f;
                if (shrink > 0f) p.T.localScale = Vector3.one * ThingScale * (1f - shrink);
                if (shrink >= 1f)
                {
                    Destroy(p.T.gameObject);
                    _pieces.RemoveAt(i);
                }
            }
        }

        /// <summary>The cut face's colours: round the edge (the rind, the crust, the white) and in the middle (the flesh,
        /// the crumb, the yolk), sRGB.</summary>
        public static (Color rim, Color middle) Inside(SliceThing t) => t switch
        {
            SliceThing.Watermelon => (Hex("#E6F4C4"), Hex("#F2384A")),
            SliceThing.Melon => (Hex("#CDE8A0"), Hex("#FFB347")),
            SliceThing.Orange => (Hex("#FFF2D2"), Hex("#FF9A2E")),
            SliceThing.Apple => (Hex("#FFEFC0"), Hex("#FFF7E0")),
            SliceThing.Pumpkin => (Hex("#E8780E"), Hex("#FFB24A")),
            SliceThing.Pineapple => (Hex("#E8B83A"), Hex("#FFE27A")),
            SliceThing.Cake => (Hex("#FF8AB8"), Hex("#F7DDA8")),
            SliceThing.Bread => (Hex("#A8622A"), Hex("#FFF0CC")),
            SliceThing.Cheese => (Hex("#E8A82A"), Hex("#FFE27A")),
            SliceThing.Log => (Hex("#5A3A22"), Hex("#E8C88A")),
            SliceThing.Candle => (Hex("#FFF0D6"), Hex("#FFF9EE")),
            _ => (Hex("#FFFFFF"), Hex("#FFC81E")),
        };

        static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;
    }
}
