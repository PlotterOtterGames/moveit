using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.Rendering;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Dress
{
    /// <summary>
    /// Draws who wears the outfit and the outfit on them. The garments are real meshes (<see cref="Wardrobe"/>) carried by the body's bones
    /// (<see cref="OutfitBody"/>) on the graphics chip: a frame costs the CPU 24 matrices, whatever is worn. Back to front:
    /// what hangs behind (wings, a cape, long hair), the player (the camera's picture inside soft shapes round the joints), the body (the doll; for a
    /// player only its depth and the shade the clothes throw on them), the clothes. The depths sort out everything else: a crown goes round the
    /// head, an arm passes in front of the skirt. Nothing is drawn where nothing shows. World units are the HUD's pixels (1080 high, y up).
    /// </summary>
    public sealed class OutfitRenderer
    {
        /// <summary>Drawing order (render queues): the room is 2990, the sparkles 3001 and up.</summary>
        public const int RoomQueue = 2985, BehindQueue = 2986, PersonQueue = 2988, BodyQueue = 2989, ClothesQueue = 2990, GlassQueue = 2996;
        /// <summary>Depths are squeezed between the camera and the room: only their order counts.</summary>
        const float Squeeze = 0.012f;

        /// <summary>One mesh of a worn item.</summary>
        sealed class Part
        {
            public GameObject Go;
            public MeshRenderer Renderer;
            public MeshFilter Filter;
            public Material Material;
            public Wardrobe.Piece Piece;
            public Color Tint = new Color(-1f, 0f, 0f);
            public Finish Finish = Finish.Plain;
            public float Flash = -1f, Grow = -1f;
            public int Queue = -1;
        }

        readonly Wardrobe _wardrobe;
        readonly Material _garment, _bodyMaterial, _personMaterial, _lineMaterial;
        readonly GameObject _go, _bodyGo, _personGo, _stringGo;
        readonly MeshRenderer _bodyRenderer;
        readonly Material[] _whole, _upper;
        /// <summary>The doll's eyes and mouths (DollEyes, DollMouth), the ones that show.</summary>
        readonly GameObject[] _eyes = new GameObject[3], _mouths = new GameObject[3];
        /// <summary>The doll's face this frame.</summary>
        public DollEyes Eyes;
        public DollMouth Mouth;
        readonly Mesh _person, _string;
        readonly Mesh _bodyMesh;
        readonly byte[] _shade;
        readonly Color32[] _shadeColours;
        /// <summary>What the shade was last worked out for: every slot's item, the last the doll's bob.</summary>
        readonly int[] _shadeFor = new int[DressCatalog.SlotCount + 1];
        bool _shaded, _legs;
        readonly List<Part>[] _parts = new List<Part>[DressCatalog.SlotCount + 1];
        readonly OutfitBody _body = new OutfitBody();
        readonly Vector4[] _rows = new Vector4[OutfitBody.BoneCount * 3], _sway = new Vector4[3];
        readonly List<Vector3> _verts = new List<Vector3>(512);
        readonly List<Color32> _colors = new List<Color32>(512);
        readonly List<int> _tris = new List<int>(1536);
        readonly List<Vector2> _poly = new List<Vector2>(32);
        static readonly int BonesId = Shader.PropertyToID("_DressBones"), SwayId = Shader.PropertyToID("_DressSway"), TintId = Shader.PropertyToID("_Tint"),
                            DeepId = Shader.PropertyToID("_Deep"), PopId = Shader.PropertyToID("_Pop"), FlashId = Shader.PropertyToID("_Flash");
        static readonly string[] Fabrics = { "_FABRIC_PLAIN", "_FABRIC_RAINBOW", "_FABRIC_GLITTER", "_FABRIC_GOLD", "_FABRIC_GALAXY" };

        /// <summary>Places on the worn pieces that may sparkle this frame (body space, z = size): the crown's points, the wand's star, a magic fabric.</summary>
        public readonly List<Vector3> Glints = new List<Vector3>(16);
        /// <summary>Where the wand's star is (body space), if a wand is held.</summary>
        public Vector2? WandTip { get; private set; }
        /// <summary>A point on each slot's piece (body space, for the "poof" when it is put on), and whether it was drawn.</summary>
        public readonly Vector2[] SlotCenter = new Vector2[DressCatalog.SlotCount];
        public readonly bool[] SlotDrawn = new bool[DressCatalog.SlotCount];

        public bool RightHandHolds = true;
        public OutfitBody Body => _body;
        /// <summary>The player's picture (Tundu/DressPerson): the game sets the camera's picture on it.</summary>
        public Material Person => _personMaterial;

        public OutfitRenderer(Wardrobe wardrobe, Material garment, Material body, Material person, Material line, Transform parent)
        {
            _wardrobe = wardrobe;
            _garment = garment;
            _go = new GameObject("Outfit");
            _go.transform.SetParent(parent, false);
            for (int i = 0; i < _parts.Length; i++) _parts[i] = new List<Part>();

            var doll = wardrobe.Get("doll");
            _bodyMesh = wardrobe.Mesh(doll.pieces[0]);
            _shade = new byte[doll.pieces[0].corners];
            _shadeColours = new Color32[_shade.Length];
            _bodyMaterial = new Material(body) { renderQueue = BodyQueue };
            _bodyMaterial.SetTexture("_MainTex", doll.Picture);
            _bodyGo = Child("Body", _bodyMesh, _bodyMaterial, out _bodyRenderer);
            _whole = new[] { _bodyMaterial, _bodyMaterial };
            _upper = new[] { _bodyMaterial };
            for (int i = 0; i < 3; i++)
            {
                _eyes[i] = FacePart(doll, "doll.eyes " + ((DollEyes)i).ToString().ToLowerInvariant());
                _mouths[i] = FacePart(doll, "doll.mouth " + ((DollMouth)i).ToString().ToLowerInvariant());
            }

            _person = new Mesh { name = "Player" };
            _person.MarkDynamic();
            _personMaterial = new Material(person) { renderQueue = PersonQueue };
            _personGo = Child("Player", _person, _personMaterial, out _);
            _string = new Mesh { name = "Balloon string" };
            _string.MarkDynamic();
            _lineMaterial = new Material(line) { renderQueue = ClothesQueue };
            _lineMaterial.mainTexture = Texture2D.whiteTexture;
            _stringGo = Child("Balloon string", _string, _lineMaterial, out _);
            _stringGo.SetActive(false);
        }

        GameObject FacePart(Wardrobe.Item doll, string name)
        {
            foreach (var p in doll.pieces)
                if (p.name == name)
                {
                    var go = Child(name, _wardrobe.Mesh(p), _bodyMaterial, out _);
                    go.SetActive(false);
                    return go;
                }
            throw new System.InvalidOperationException($"The doll has no \"{name}\": an object of that name belongs in art/dress/wardrobe.blend");
        }

        GameObject Child(string name, Mesh mesh, Material material, out MeshRenderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_go.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        public void Dispose()
        {
            foreach (var list in _parts)
                foreach (var p in list) Object.Destroy(p.Material);
            Object.Destroy(_bodyMaterial);
            Object.Destroy(_personMaterial);
            Object.Destroy(_lineMaterial);
            Object.Destroy(_person);
            Object.Destroy(_string);
            Object.Destroy(_go);
        }

        /// <summary>
        /// This frame's outfit. The pose is in the camera picture's space (1000 units per picture height, y up); <paramref name="toWorld"/> puts that
        /// space on the screen (the framing). <paramref name="flash"/>: per slot, 0..1 white flash of a piece just put on; <paramref name="pop"/>: per
        /// slot, 0..1 growing in. <paramref name="doll"/>: the doll wears it; <paramref name="person"/>: how much of the player's picture shows.
        /// </summary>
        public void Build(DressLook look, OutfitPose pose, OutfitMotion motion, float[] flash, float[] pop, bool doll, float person, Matrix4x4 toWorld)
        {
            Glints.Clear();
            WandTip = null;
            for (int s = 0; s < SlotDrawn.Length; s++) SlotDrawn[s] = false;
            _go.SetActive(pose.Valid);
            if (!pose.Valid) return;
            _go.transform.localPosition = toWorld.GetColumn(3);
            _go.transform.localScale = new Vector3(toWorld.m00, toWorld.m11, toWorld.m00);
            _body.Pose(OutfitBody.Reach(pose, motion.Flap * 0.30f));
            var held = look.Worn(Slot.Hand);
            if (held != null) HoldItem(held, pose, motion);
            else Show(_stringGo, false);
            SendBones(_body, _rows, Squeeze);
            _sway[0] = motion.Skirt;
            _sway[1] = motion.Cape;
            _sway[2] = motion.Hair;
            Shader.SetGlobalVectorArray(SwayId, _sway);

            // facing away, wings, capes and the hair behind the head come in front of the player
            bool behind = Mathf.Cos(pose.Yaw) >= 0f;
            _hat = look.Worn(Slot.Head)?.Id == "head_sunhat";
            string over = look.Worn(Slot.Top)?.Id;
            _under = over == "top_winter" ? UnderTheCoat : over == "top_fairy" ? UnderThePetals : Vector4.zero;
            _tuck = _under == Vector4.zero && look.Worn(Slot.Bottom) != null ? 1f : 0f;
            float facing = Mathf.Cos(pose.Yaw), away = Mathf.InverseLerp(0.35f, 0.8f, -facing);
            string back = look.Worn(Slot.Back)?.Id;
            bool cape = back == "back_cape" || back == "back_cloak";
            // from behind a cape hangs over everything, and long hair over the cape
            _cape = 0.9f * away * pose.T * Squeeze;
            _capeMode = facing > 0.5f ? BehindQueue : facing > -0.35f ? ClothesQueue : GlassQueue;
            _yoke = _cape + 0.09f * pose.T * Squeeze;
            // hair lies on a top from the front and from behind, half turned and side on too: a grown-up's chest, back and near shoulder are broader than it
            float lies = (Mathf.Lerp(0.22f, 0.11f, Mathf.InverseLerp(0.15f, 0.6f, facing)) + (over == "top_winter" || back == "back_cloak" ? 0.07f : 0f)) * Mathf.InverseLerp(-0.35f, -0.05f, facing);   // (fur collars are thick)
            _front = lies * pose.T * Squeeze + (cape ? _yoke + 0.12f * away * pose.T * Squeeze : 0f);
            _hairFrom = Mathf.Lerp(0.42f, 0.46f, away);
            _wings = back != null && !cape ? 0.28f * away * pose.T * Squeeze : 0f;
            _backHair = cape && facing > 0f ? 0.16f * facing * pose.T * Squeeze : Mathf.Max(cape ? _front : 0f, 0.16f * pose.T * Squeeze * Mathf.InverseLerp(0.05f, 0.5f, -facing) + _wings);
            string skirt = look.Worn(Slot.Bottom)?.Id;
            _hidden = _under == UnderTheCoat && (skirt == "bottom_hero" || skirt == "bottom_tutu");
            for (int s = 0; s < DressCatalog.SlotCount; s++)
            {
                var item = look.Worn((Slot)s);
                DressCatalog.Rgb(item != null ? look.ColorOf((Slot)s) : 0xFFFFFF, out float r, out float g, out float b);
                Wear(s, item?.Id, new Color(r, g, b), item != null ? look.FinishOf((Slot)s) : Finish.Plain, flash[s], pop[s], behind);
                if (item == null) continue;
                var piece = _wardrobe.Get(item.Id).pieces[0];
                SlotDrawn[s] = true;
                SlotCenter[s] = _body.Bones[piece.bone].MultiplyPoint3x4(piece.Middle);
                if (item.Id == "head_crown" || item.Id == "head_tiara")     // the metal's points catch the light now and then
                    for (int k = -1; k <= 1; k++)
                    {
                        Vector3 q = _body.Bones[(int)Bone.Head].MultiplyPoint3x4(new Vector3(k * 0.12f, item.Id == "head_crown" ? 0.79f : 0.72f - 0.05f * k * k, -0.13f));
                        Glints.Add(new Vector3(q.x, q.y, 0.05f * pose.HeadScale));
                    }
                if (look.FinishOf((Slot)s) == Finish.Glitter || look.FinishOf((Slot)s) == Finish.Galaxy)
                    Glints.Add(new Vector3(SlotCenter[s].x + Random.Range(-0.2f, 0.2f) * pose.T, SlotCenter[s].y + Random.Range(-0.2f, 0.2f) * pose.T, 0.05f * pose.T));
            }
            // the doll's own bob while no hair is chosen, or until the chosen one is there
            bool bob = doll && (look.Worn(Slot.Hair) == null || pop[(int)Slot.Hair] <= 0f);
            Wear(DressCatalog.SlotCount, bob ? "dollhair" : null, DollHair, Finish.Plain, 0f, 1f, behind);

            // the body inside: the doll, or a player's depth and the clothes' shade on them
            string bottom = look.Worn(Slot.Bottom)?.Id;
            Shade(look, pop, bob);
            bool legs = bottom != "bottom_ballgown";
            if (_legs != legs) _bodyRenderer.sharedMaterials = (_legs = legs) ? _whole : _upper;
            _bodyMaterial.SetFloat("_Doll", doll ? 1f : 0f);
            _bodyMaterial.SetFloat("_Behind", 0.055f * pose.T * Squeeze);
            _bodyMaterial.SetFloat("_Sleeve", Mathf.Max(0.34f, TopOf(look)?.sleeve ?? 0f));
            _bodyMaterial.SetFloat("_SrcBlend", (float)(doll ? BlendMode.One : BlendMode.DstColor));
            _bodyMaterial.SetFloat("_DstBlend", (float)BlendMode.Zero);
            for (int i = 0; i < 3; i++)
            {
                Show(_eyes[i], doll && i == (int)Eyes);
                Show(_mouths[i], doll && i == (int)Mouth);
            }
            bool showPerson = !doll && person > 0.001f;
            _personGo.SetActive(showPerson);
            if (showPerson) BuildPerson(pose, look);
            if (WandTip.HasValue) Glints.Add(new Vector3(WandTip.Value.x, WandTip.Value.y, 0.09f * pose.T));
        }

        Wardrobe.Piece TopOf(DressLook look)
        {
            var top = look.Worn(Slot.Top);
            return top != null ? _wardrobe.Get(top.Id).pieces[0] : null;
        }

        static void Show(GameObject go, bool on)
        {
            if (go.activeSelf != on) go.SetActive(on);
        }

        static readonly Color DollHair = new Color(0.36f, 0.22f, 0.16f);

        /// <summary>Gives the shaders the bones (three rows each).</summary>
        public static void SendBones(OutfitBody body, Vector4[] rows, float squeeze)
        {
            for (int i = 0; i < OutfitBody.BoneCount; i++)
            {
                ref var m = ref body.Bones[i];
                rows[i * 3] = new Vector4(m.m00, m.m01, m.m02, m.m03);
                rows[i * 3 + 1] = new Vector4(m.m10, m.m11, m.m12, m.m13);
                rows[i * 3 + 2] = new Vector4(m.m20, m.m21, m.m22, m.m23) * squeeze;
            }
            Shader.SetGlobalVectorArray(BonesId, rows);
        }

        /// <summary>What a garment's material needs that never changes while it's worn.</summary>
        public static Material MakeMaterial(Material from, Wardrobe.Item item, Wardrobe.Piece piece)
        {
            var m = new Material(from);
            m.SetTexture("_MainTex", item.Picture);
            m.SetFloat("_Cull", (float)(piece.both ? CullMode.Off : CullMode.Back));
            m.SetFloat("_Swing", piece.ties switch { "skirt" => 0f, "tail" => 0f, "cape" => 1f, "hair" => 2f, _ => -1f });
            bool clear = piece.alpha < 0.99f;
            m.SetFloat("_Alpha", piece.alpha);
            m.SetFloat("_SrcBlend", (float)(clear ? BlendMode.SrcAlpha : BlendMode.One));
            m.SetFloat("_DstBlend", (float)(clear ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            if (clear) m.SetFloat("_Cull", (float)CullMode.Back);
            return m;
        }

        /// <summary>The chosen colour and the deeper one of its folds (linear), and the fabric.</summary>
        public static void Colour(Material m, Color tint, Finish finish)
        {
            Color c = tint.linear;
            float max = Mathf.Max(0.12f, Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
            // the light that reaches a fold has met the cloth once already: the same colour, twice; white cloth goes a little cool
            m.SetVector(TintId, new Vector4(c.r, c.g, c.b, 1f));
            m.SetVector(DeepId, new Vector4(c.r * Mathf.Lerp(0.90f, c.r / max, 0.6f), c.g * Mathf.Lerp(0.88f, c.g / max, 0.6f), c.b * Mathf.Lerp(1.0f, c.b / max, 0.6f), 1f));
            for (int i = 0; i < Fabrics.Length; i++)
                if (i == (int)finish) m.EnableKeyword(Fabrics[i]);
                else m.DisableKeyword(Fabrics[i]);
        }

        /// <summary>The tops that hang over a skirt, inside (the hem's height, half the width there, the body's middle in depth, how much wider than deep):
        /// the skirt stays in them down to there.</summary>
        static readonly Vector4 UnderTheCoat = new Vector4(-1.38f, 0.41f, 0.011f, 1.43f), UnderThePetals = new Vector4(-1.12f, 0.362f, 0.012f, 1.62f);
        Vector4 _under;
        bool _hat;
        /// <summary>A short skirt under the long coat: the coat hides all of it (its edge peeped out in splinters).</summary>
        bool _hidden;
        /// <summary>1: the top is tucked into the skirt's waistband.</summary>
        float _tuck;
        /// <summary>How far hair hanging in front is drawn before the chest (world units of depth): a broad chest never cuts into it.</summary>
        float _front;
        /// <summary>The same for the hair behind the head, seen from behind or with a cape, and for the cape itself seen from behind.</summary>
        float _backHair, _cape;
        /// <summary>The same for wings seen from behind: no sleeve or arm comes through them.</summary>
        float _wings;
        /// <summary>And for what a cape hangs from: it lies over the shoulders, whatever they do.</summary>
        float _yoke;
        /// <summary>Down from where hair comes nearer: the chin (raised shoulders and a collar reach that high), seen from behind the nape.</summary>
        float _hairFrom = 0.42f;
        /// <summary>When a cape is drawn: behind the player, among the clothes when they stand side on (it lies round the near shoulder), over everything.</summary>
        int _capeMode;
        static readonly int HatId = Shader.PropertyToID("_Hat"), CoatId = Shader.PropertyToID("_Coat"), FrontId = Shader.PropertyToID("_Front"), FrontFromId = Shader.PropertyToID("_FrontFrom"), TuckId = Shader.PropertyToID("_Tuck"), SlimId = Shader.PropertyToID("_Slim");
        /// <summary>The sun hat inside (template: the brim's height, the head's middle in depth, how wide, how high its crown is): hair stays in it.</summary>
        static readonly Vector4 InTheHat = new Vector4(0.563f, 0.020f, 0.187f, 0.125f);

        void Wear(int slot, string id, Color tint, Finish finish, float flash, float pop, bool behind)
        {
            var parts = _parts[slot];
            if ((parts.Count > 0 ? parts[0].Piece.Item : null) != id)
            {
                foreach (var p in parts)
                {
                    Object.Destroy(p.Material);
                    Object.Destroy(p.Go);
                }
                parts.Clear();
                var item = _wardrobe.Get(id);
                if (item == null) return;
                foreach (var piece in item.pieces)
                {
                    var part = new Part { Piece = piece, Material = MakeMaterial(_garment, item, piece) };
                    part.Go = Child(piece.name, _wardrobe.Mesh(piece), part.Material, out part.Renderer);
                    parts.Add(part);
                }
            }
            float grow = pop >= 1f ? 1f : Mathf.Max(0.001f, Back(pop));
            foreach (var p in parts)
            {
                if (p.Tint != tint || p.Finish != finish)
                {
                    p.Tint = tint;
                    p.Finish = finish;
                    Colour(p.Material, tint, finish);
                }
                if (p.Flash != flash) p.Material.SetFloat(FlashId, p.Flash = flash);
                if (p.Grow != grow)
                {
                    p.Grow = grow;
                    var c = p.Piece.Middle;
                    p.Material.SetVector(PopId, new Vector4(c.x, c.y, c.z, grow));
                }
                if (slot == (int)Slot.Hair || slot == DressCatalog.SlotCount)       // (her own hair stays in a hat as well)
                {
                    p.Material.SetVector(HatId, _hat ? InTheHat : Vector4.zero);
                    if (slot == (int)Slot.Hair)
                    {
                        p.Material.SetFloat(FrontId, p.Piece.Back ? _backHair : _front);
                        p.Material.SetFloat(FrontFromId, _hairFrom);
                    }
                }
                if (slot == (int)Slot.Bottom)
                {
                    Show(p.Go, !_hidden);
                    p.Material.SetVector(CoatId, _under);
                    p.Material.SetFloat(SlimId, id == "bottom_tutu" ? 0.74f : 1f);
                }
                if (slot == (int)Slot.Top) p.Material.SetFloat(TuckId, _tuck);
                bool hangs = slot == (int)Slot.Back && parts[0].Piece.ties == "cape";
                if (hangs)
                {
                    p.Material.SetFloat(FrontId, p == parts[0] ? _cape : _yoke);
                    p.Material.SetFloat(FrontFromId, 0.42f);
                }
                else if (slot == (int)Slot.Back)
                {
                    p.Material.SetFloat(FrontId, _wings);
                    p.Material.SetFloat(FrontFromId, 9f);     // (all of them)
                }
                int queue = !p.Piece.Back ? (hangs && _capeMode == GlassQueue ? GlassQueue : ClothesQueue) : hangs ? _capeMode : behind ? BehindQueue : GlassQueue;
                if (p.Queue != queue) p.Material.renderQueue = p.Queue = queue;
            }
        }

        /// <summary>The thing in the hand: how it hangs, points or floats, the wand's star, the balloon's string.</summary>
        void HoldItem(DressItem item, OutfitPose pose, OutfitMotion motion)
        {
            var piece = _wardrobe.Get(item.Id).pieces[0];
            bool right = RightHandHolds;
            Vector2 grip = OutfitMotion.Grip(pose, right);
            Vector2 w = pose.J[(int)(right ? Joint.RightWrist : Joint.LeftWrist)], e = pose.J[(int)(right ? Joint.RightElbow : Joint.LeftElbow)];
            Vector2 fore = (w - e).sqrMagnitude > 1f ? (w - e).normalized : Vector2.down;
            float depth = _body.Bones[(int)(right ? Bone.HandR : Bone.HandL)].MultiplyPoint3x4(new Vector3((right ? 1f : -1f) * 1.2f, -0.95f, 0f)).z;
            Vector3 at = new Vector3(grip.x, grip.y, depth - 0.05f * pose.T);
            Vector2 up;
            switch (piece.Mode)
            {
                // a wand or a microphone points along the forearm, but never down: held up like a child holds it
                case HandMode.Along: up = (fore + Vector2.up * 1.2f).normalized; break;
                case HandMode.Upright: up = (Vector2.up + fore * 0.3f).normalized; break;
                case HandMode.Hang: up = -motion.BagDirection(right); break;
                default:
                    Vector2 b = motion.BalloonPosition(right);
                    up = (b - grip).sqrMagnitude > 1f ? (b - grip).normalized : Vector2.up;
                    String(at, new Vector3(b.x, b.y, at.z), pose.T);
                    at = new Vector3(b.x, b.y, at.z);
                    break;
            }
            _stringGo.SetActive(piece.Mode == HandMode.Float);
            _body.Hold(at, up, pose.T);
            if (piece.tip.Length == 2 && piece.tip[1] > 0f) WandTip = _body.Bones[(int)Bone.Held].MultiplyPoint3x4(new Vector3(piece.tip[0], piece.tip[1], 0f));
        }

        /// <summary>A balloon's string: a thin strip from the hand to the knot, a little slack.</summary>
        void String(Vector3 from, Vector3 to, float t)
        {
            Vector3 d = to - from;
            Vector3 n = new Vector3(-d.y, d.x, 0f).normalized;
            const int Segments = 10;
            _verts.Clear();
            _colors.Clear();
            _tris.Clear();
            for (int k = 0; k <= Segments; k++)
            {
                float f = k / (float)Segments;
                Vector3 p = Vector3.Lerp(from, to, f) + n * (Mathf.Sin(f * Mathf.PI) * 0.03f * t);
                p.z *= Squeeze;
                _verts.Add(p - n * (0.0045f * t));
                _verts.Add(p + n * (0.0045f * t));
                _colors.Add(new Color32(244, 240, 236, 235));
                _colors.Add(new Color32(244, 240, 236, 235));
                if (k == Segments) break;
                int i = k * 2;
                _tris.Add(i); _tris.Add(i + 2); _tris.Add(i + 1);
                _tris.Add(i + 1); _tris.Add(i + 2); _tris.Add(i + 3);
            }
            Send(_string);
        }

        void Send(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(_verts);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_tris, 0, false);
            mesh.bounds = Wardrobe.Everywhere;
        }

        const float Shades = 0.35f;

        /// <summary>The shade everything worn throws on the body, once whenever something is put on or taken off. A piece just put on throws its
        /// shade once it is there (the body was dark before its new top showed).</summary>
        void Shade(DressLook look, float[] pop, bool bob)
        {
            bool same = _shaded;
            for (int s = 0; s <= DressCatalog.SlotCount; s++)
            {
                int now = s < DressCatalog.SlotCount ? (pop[s] > Shades ? look.Item[s] : int.MinValue) : bob ? 1 : 0;
                same &= _shadeFor[s] == now;
                _shadeFor[s] = now;
            }
            if (same) return;
            _shaded = true;
            for (int i = 0; i < _shade.Length; i++) _shade[i] = 255;
            for (int s = 0; s < DressCatalog.SlotCount; s++)
                if (look.Worn((Slot)s) != null && pop[s] > Shades && s != (int)Slot.Hand) _wardrobe.AddShade(_wardrobe.Get(look.Worn((Slot)s).Id), _shade);
            if (bob) _wardrobe.AddShade(_wardrobe.Get("dollhair"), _shade);
            for (int i = 0; i < _shade.Length; i++) _shadeColours[i] = new Color32(_shade[i], _shade[i], _shade[i], 255);
            _bodyMesh.SetVertexBufferData(_shadeColours, 0, 0, _shadeColours.Length, 1, MeshUpdateFlags.DontRecalculateBounds);
        }

        static float Back(float t)
        {
            t = Mathf.Clamp01(t);
            const float s = 1.9f;
            t -= 1f;
            return t * t * ((s + 1f) * t + s) + 1f;
        }

        // ---------------------------------------------------------------- the player's shape

        /// <summary>Soft shapes round the joints: the camera's picture shows inside them (colour alpha: how much).</summary>
        void BuildPerson(OutfitPose pose, DressLook look)
        {
            // what the clothes cover isn't shown: a grown-up is wider than a dress cut for a child, and would stick out beside it
            bool wig = look.Worn(Slot.Hair) != null, bottom = look.Worn(Slot.Bottom) != null;
            var top = TopOf(look);
            bool longSleeves = top != null && top.sleeve > 0.9f;
            _verts.Clear();
            _colors.Clear();
            _tris.Clear();
            var J = pose.J;
            float t = pose.T, feather = 0.075f * t;
            // the torso: as wide as the body looks turned, a little wider than the joints
            Vector2 across = pose.Across, down = pose.Down;
            float turned = Mathf.Sqrt(Mathf.Pow(Mathf.Cos(pose.Yaw), 2f) + 0.38f * Mathf.Pow(Mathf.Sin(pose.Yaw), 2f));
            float sw = pose.FrontShoulderHalf * turned + 0.08f * t, hw = pose.FrontHipHalf * turned + 0.16f * t;
            Vector2 Side(float along, float half) => Vector2.LerpUnclamped(pose.ShoulderC, pose.HipC, along) + across * half;
            // turned, a chest reaches less far in front of the shoulders than a belly: the room behind showed there as a strip
            float Chest(float along, float half, float sign) => sign * Mathf.Sin(pose.Yaw) > 0f ? half - 0.145f * t * Mathf.Abs(Mathf.Sin(pose.Yaw)) * Mathf.Clamp01(1f - along / 0.42f) : half;
            // with something hanging behind them their back ends where a back does: side on, the soft shape would hide the cape and the wings' roots
            float sin = Mathf.Sin(pose.Yaw), backTo = look.Worn(Slot.Back) != null ? Mathf.Abs(sin) : 0f;
            float Out(float half, float sign) => sign * sin < 0f ? Mathf.Lerp(half, Mathf.Min(half, 0.24f * t + 0.10f * t * Mathf.Abs(Mathf.Cos(pose.Yaw))), backTo) : half;
            // under a top their own clothes show from its hem on, and no wider than it is there: never beside it
            float from = top != null ? top.hem - 0.07f : -0.06f, to = bottom ? 0.80f : 1.14f;
            if (from < to && (top == null || !bottom))
            {
                float a = Mathf.Lerp(sw, hw, Mathf.Clamp01(from)), b = Mathf.Lerp(sw, hw, Mathf.Clamp01(to));
                if (top != null) a = Mathf.Min(a, top.wide / 0.24f * pose.FrontHipHalf * turned);
                _poly.Clear();
                _poly.Add(Side(from, -Chest(from, Out(a, -1f), -1f)));
                _poly.Add(Side(from, Chest(from, Out(a, 1f), 1f)));
                if (top == null) _poly.Add(Side(0.42f, Out(Mathf.Lerp(sw, hw, 0.42f), 1f)));
                _poly.Add(Side(to, Out(b, 1f)));
                _poly.Add(Side(to, -Out(b, -1f)));
                if (top == null) _poly.Add(Side(0.42f, -Out(Mathf.Lerp(sw, hw, 0.42f), -1f)));
                Polygon(feather, 1f);
            }
            // from the neck down to the shoulders: a slope, not a post on a plank
            _poly.Clear();
            float slope = (top != null ? 0.27f : 0.34f) * t * turned, throat = Mathf.Min(0.115f * t, slope);
            _poly.Add(Side(top != null ? 0.02f : 0.05f, -slope));
            _poly.Add(Side(-0.20f, -throat));
            _poly.Add(Side(-0.20f, throat));
            _poly.Add(Side(top != null ? 0.02f : 0.05f, slope));
            Polygon(feather * 0.6f, 1f);
            // the head and its own hair (less of it under a wig), the neck
            float s = pose.HeadScale;
            Vector2 hx = new Vector2(Mathf.Cos(pose.HeadRoll), Mathf.Sin(pose.HeadRoll)), hy = new Vector2(-hx.y, hx.x);
            Vector2 hc = pose.SkullCenter + hy * ((wig ? -0.01f : 0.01f) * s);
            float rx = (wig ? 0.170f : 0.205f) * s, ry = (wig ? 0.220f : 0.255f) * s;
            _poly.Clear();
            for (int k = 0; k < 20; k++)
            {
                float a = k / 20f * Mathf.PI * 2f;
                _poly.Add(hc + hx * (Mathf.Cos(a) * rx) + hy * (Mathf.Sin(a) * ry));
            }
            Polygon(feather * 0.7f, 1f);
            Capsule(pose.ShoulderC, pose.HeadCenter - hy * (0.15f * s), 0.095f * s, feather, 1f);
            for (int side = 0; side < 2; side++)
            {
                bool right = side == 1;
                Vector2 sh = J[(int)(right ? Joint.RightShoulder : Joint.LeftShoulder)], el = J[(int)(right ? Joint.RightElbow : Joint.LeftElbow)],
                        wr = J[(int)(right ? Joint.RightWrist : Joint.LeftWrist)];
                float seen = pose.Seen[(int)(right ? Joint.RightElbow : Joint.LeftElbow)];
                if (seen > 0.05f)
                {
                    // (a rounded end reaches its own thickness further: it starts that much later, just inside the sleeve)
                    if (top == null) Capsule(sh, el, 0.125f * t, feather, seen);
                    else if (!longSleeves)
                    {
                        // (frills stay down when the arm goes up: it comes out at the shoulder then)
                        float raised = top.frill ? Mathf.Clamp01(Vector2.Dot((el - sh).normalized, -down) + 0.45f) : 0f;
                        Capsule(Vector2.Lerp(sh, el, Mathf.Min(0.95f, top.sleeve / 0.64f + 0.12f) * (1f - raised)), el, 0.105f * t, feather, seen);
                    }
                    Capsule(longSleeves ? Vector2.Lerp(el, wr, 0.95f) : el, wr, (longSleeves ? 0.075f : 0.10f) * t, feather, seen);
                    Capsule(wr, wr + (wr - el).normalized * (0.2f * t), 0.115f * t, feather, seen);
                }
                Vector2 hp = J[(int)(right ? Joint.RightHip : Joint.LeftHip)], kn = J[(int)(right ? Joint.RightKnee : Joint.LeftKnee)],
                        an = J[(int)(right ? Joint.RightAnkle : Joint.LeftAnkle)];
                // the legs come out from under the hem as wide as they are, never wider than it (a rounded start showed the room in its corners)
                var over = bottom && !_hidden ? _wardrobe.Get(look.Worn(Slot.Bottom).Id).pieces[0] : top;
                if (over == null) Capsule(hp, kn, 0.165f * t, feather, 1f);
                else
                {
                    float hem = top != null && _under != Vector4.zero ? Mathf.Max(top.hem, over.hem) : over.hem, start = Mathf.Clamp((hem - 1.06f) / 0.92f, 0f, 0.9f);
                    float wide = over != top && hem != over.hem ? top.wide : over.wide;
                    Vector2 leg = (kn - hp).normalized, n = new Vector2(-leg.y, leg.x);
                    if (Vector2.Dot(n, hp - pose.HipC) < 0f) n = -n;
                    float r = 0.165f * t, outer = Mathf.Clamp((wide / 0.24f - 1f) * pose.FrontHipHalf, 0.06f * t, r);
                    Vector2 h = Vector2.Lerp(hp, kn, start);
                    _poly.Clear();
                    _poly.Add(h - n * r);
                    _poly.Add(h + n * outer);
                    _poly.Add(kn + n * r);
                    _poly.Add(kn + (leg + n * 0.6f).normalized * r);
                    _poly.Add(kn + (leg - n * 0.6f).normalized * r);
                    _poly.Add(kn - n * r);
                    Polygon(feather, 1f);
                }
                Capsule(kn, an, 0.125f * t, feather, 1f);
            }
            Send(_person);
        }

        /// <summary>The convex shape in <see cref="_poly"/>, soft over its last <paramref name="feather"/>.</summary>
        void Polygon(float feather, float alpha)
        {
            Vector2 c = Vector2.zero;
            foreach (var p in _poly) c += p;
            c /= _poly.Count;
            var full = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(alpha)));
            var none = new Color32(255, 255, 255, 0);
            int center = _verts.Count, n = _poly.Count;
            _verts.Add(c);
            _colors.Add(full);
            for (int k = 0; k < n; k++)
            {
                Vector2 p = _poly[k], d = p - c;
                float len = d.magnitude;
                _verts.Add(len > feather ? c + d * ((len - feather) / len) : c);
                _colors.Add(full);
                _verts.Add(c + d * (1f + 0.25f * feather / Mathf.Max(len, 1f)));
                _colors.Add(none);
            }
            for (int k = 0; k < n; k++)
            {
                int a = center + 1 + 2 * k, b = center + 1 + 2 * ((k + 1) % n);
                _tris.Add(center); _tris.Add(a); _tris.Add(b);
                _tris.Add(a); _tris.Add(a + 1); _tris.Add(b);
                _tris.Add(b); _tris.Add(a + 1); _tris.Add(b + 1);
            }
        }

        /// <summary>A limb from a to b, <paramref name="r"/> thick to each side.</summary>
        void Capsule(Vector2 a, Vector2 b, float r, float feather, float alpha)
        {
            Vector2 d = b - a;
            Vector2 along = d.sqrMagnitude > 1e-4f ? d.normalized : Vector2.up, n = new Vector2(-along.y, along.x);
            _poly.Clear();
            const int Cap = 5;
            for (int k = 0; k <= Cap; k++)
            {
                float ang = Mathf.PI * k / Cap;
                _poly.Add(b + (n * Mathf.Cos(ang) + along * Mathf.Sin(ang)) * r);
            }
            for (int k = 0; k <= Cap; k++)
            {
                float ang = Mathf.PI * k / Cap;
                _poly.Add(a - (n * Mathf.Cos(ang) + along * Mathf.Sin(ang)) * r);
            }
            Polygon(Mathf.Min(feather, r * 0.7f), alpha);
        }
    }
}
