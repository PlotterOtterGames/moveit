using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("MoveIt.Games.Common.Tests")]

namespace MoveIt.Games
{
    /// <summary>
    /// One of Tundu's chibi characters (art/chibi: a big round head with bean eyes, a small body, mitten hands, big
    /// sneakers; about 1.52 m tall at scale 1, feet at the object's origin, facing +Z), dressed in a <see cref="ChibiLook"/>:
    /// its pieces merged into one skinned mesh (one draw call; colours per region with a property block, Tundu/Athlete).
    /// Games pose it themselves through the bones: <see cref="AimArm"/> points an arm, <see cref="SwingLeg"/> swings a leg,
    /// <see cref="TurnHead"/> turns the head, all from the rest pose (arms hanging a little out). Faces: <see cref="SetFace"/>
    /// (a smile, a grin, happy closed eyes, sad), blinking by itself; <see cref="Flash"/>.
    /// The model and its material are loaded from Resources/Chibi (made by art/chibi/build.py --export).
    /// <para>
    /// Making one is cheap (2026-11-25: a new opponent froze Shpata!'s map for 0.17-0.71 s on the box). A character is a copy
    /// of its model's armature alone (<see cref="RigOf"/>, made once; copying the whole wardrobe of ~90 skinned pieces and
    /// destroying all but its own was the old way), its pieces' meshes are read from the model itself and merged once per
    /// set of pieces (<see cref="MergedOf"/>), and which pieces are closed surfaces comes from the table the import writes
    /// (Resources/Chibi/ChibiClosed, <see cref="IsClosed"/>): working that out on the box was ~93 % of a new look's time.
    /// </para>
    /// </summary>
    public sealed class Chibi : MonoBehaviour
    {
        public enum Face { Smile, Grin, Happy, Sad }

        // ---------------------------------------------------------------- the models, their pieces, the merged looks

        /// <summary>A figure's model (Resources/Chibi/&lt;Name&gt;: the chibi, its low-detail copy, Zana!'s tall
        /// "Heroine"): its pieces by name and, made the first time a character needs it, its armature alone.</summary>
        sealed class Model
        {
            public string Name;
            public GameObject Asset;
            public GameObject Rig;
            public Dictionary<string, SkinnedMeshRenderer> Renderers;   // the pieces by name
            public readonly Dictionary<string, Piece> Pieces = new Dictionary<string, Piece>();
        }

        /// <summary>What merging a piece needs, read from its model once: the mesh, its skin's bones by name (in its order)
        /// and their bind poses, whether it's a closed surface (-1: not looked up yet).</summary>
        sealed class Piece
        {
            public string Name;
            public Mesh Mesh;
            public string[] Bones;
            public Matrix4x4[] Bindposes;
            public int Closed = -1;
        }

        /// <summary>A set of pieces merged into one mesh, and its skin's bones by name, in its order.</summary>
        sealed class MergedMesh
        {
            public Mesh Mesh;
            public string[] Bones;
        }

        const string LowModel = "Chibi_Low";
        const string ClosedTablePath = "Chibi/ChibiClosed";
        static readonly Dictionary<string, Model> Models = new Dictionary<string, Model>();
        static readonly Dictionary<string, MergedMesh> Merged = new Dictionary<string, MergedMesh>();
        static Dictionary<string, (int vertices, long indices, bool closed)> _closedTable;
        static Material _material;
        static bool _lowMissing;

        ChibiLook _look;
        SkinnedMeshRenderer _renderer, _lowRenderer;
        bool _low;
        string[] _pieces;                       // the look's pieces, outermost first
        Dictionary<string, Transform> _boneMap; // this character's bones (its armature's transforms) by name
        MaterialPropertyBlock _block;
        readonly Vector4[] _regions = new Vector4[24];

        Transform _hips, _spine, _head, _eyes, _eyesHappy, _mouth, _mouthOpen, _mouthSad;
        readonly Transform[] _upper = new Transform[2], _fore = new Transform[2], _hand = new Transform[2];
        readonly Transform[] _thigh = new Transform[2], _shin = new Transform[2], _foot = new Transform[2];
        // the rest pose, in this object's frame: each bone's rotation, and the limbs' directions
        readonly Dictionary<Transform, Quaternion> _rest = new Dictionary<Transform, Quaternion>();
        readonly Vector3[] _armRest = new Vector3[2];
        readonly Quaternion[] _upperRest = new Quaternion[2], _thighRest = new Quaternion[2], _shinRest = new Quaternion[2], _footRest = new Quaternion[2];
        float _thighLength, _shinLength;
        Quaternion _headRest, _spineRest = Quaternion.identity, _hipsRest = Quaternion.identity;
        float _armLength;
        Material[] _override;

        Face _face = Face.Smile;
        float _nextBlink, _blinkUntil;
        Color _flash;
        float _flashAmount;
        // the property block goes to the renderers only when it changed (it went every frame: ~2 KB of uniforms per
        // character and frame through the driver)
        bool _blockDirty = true;
        float _appliedFlash = -1f;

        // The materials (2026-11-13, measured on the hot box in Volejboll!'s split screen: the chibis' cost was their
        // pixels, not their skinning). The full model: [0] the open pieces (clothes: two-sided, their insides show), [1]
        // the closed ones (head, hair, shoes, most hats: back faces culled, every hidden back face was shaded before), lit
        // per pixel. The low-detail one (small on the screen): one submesh, two-sided, lit per vertex (a second submesh
        // would cost a draw call for ~2 %, and Gara!'s split screen is short of CPU). PerfLab on the box:
        // chibilit=pixel|vertex lights all of them one way, chibicull=off|all culls nothing or everything. Switches read
        // once a frame for all of them.
        static Material[] _pixelPair, _vertexPair, _pixelOne, _vertexOne;
        static int _switchFrame = -1;
        static string _litSwitch = "", _cullSwitch = "";
        Material[] _appliedFull, _appliedLow;

        public ChibiLook Look => _look;
        /// <summary>The renderer drawing it now (the low-detail one while <see cref="Low"/>).</summary>
        public Renderer Renderer => _low && _lowRenderer != null ? _lowRenderer : _renderer;
        /// <summary>The full model's renderer and the low-detail one (null until <see cref="Low"/> is first asked for).</summary>
        public Renderer FullRenderer => _renderer;
        public Renderer LowRenderer => _lowRenderer;

        /// <summary>
        /// Draws the low-detail copy instead: the same pieces from Resources/Chibi/Chibi_Low (art/chibi/build.py --low:
        /// about a third of the triangles, 13k instead of 34k for a dressed character), skinned to the same bones, so
        /// posing, faces and colours carry on. For characters small on the screen: Tenis!'s far team, and all four in the
        /// two players' split screen on the TV box (each drawn twice). Made the first time it's asked for; without that
        /// model the full one stays.
        /// </summary>
        public bool Low
        {
            get => _low;
            set
            {
                if (value == _low) return;
                if (value && _lowRenderer == null && !BuildLow()) return;
                _low = value;
                if (_renderer != null) _renderer.enabled = !_low;
                if (_lowRenderer != null) _lowRenderer.enabled = _low;
            }
        }

        /// <summary>Shoulder to the middle of the mitten, metres at this object's scale.</summary>
        public float ArmLength => _armLength * transform.lossyScale.x;

        public static bool Ready
        {
            get
            {
                if (_material == null) _material = Resources.Load<Material>("Chibi/ChibiMaterial");
                return ModelOf(ChibiLook.ChibiModel) != null && _material != null;
            }
        }

        /// <summary>The figure <paramref name="name"/> draws with: the chibi, its low-detail copy, or another made with its
        /// bones and regions (Resources/Chibi/&lt;name&gt;; art/fairy/heroine.py's "Heroine"). Null when it's missing.</summary>
        static Model ModelOf(string name)
        {
            if (string.IsNullOrEmpty(name)) name = ChibiLook.ChibiModel;
            // (an asset gone: reimported in the editor while play sessions keep these)
            if (Models.TryGetValue(name, out var m) && (m == null || m.Asset != null)) return m;
            var asset = Resources.Load<GameObject>($"Chibi/{name}");
            if (asset == null && name != ChibiLook.ChibiModel && name != LowModel) Debug.LogError($"[Chibi] Resources/Chibi/{name} is missing");
            m = asset != null ? new Model { Name = name, Asset = asset } : null;
            Models[name] = m;
            return m;
        }

        /// <summary>A piece of a model by name (null: the model has none), read from the model the first time.</summary>
        static Piece PieceOf(Model model, string name)
        {
            if (model.Pieces.TryGetValue(name, out var p)) return p;
            if (model.Renderers == null)
            {
                model.Renderers = new Dictionary<string, SkinnedMeshRenderer>();
                foreach (var r in model.Asset.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (!model.Renderers.ContainsKey(r.name)) model.Renderers[r.name] = r;
            }
            if (model.Renderers.TryGetValue(name, out var smr) && smr.sharedMesh != null)
            {
                var bones = smr.bones;
                var names = new string[bones.Length];
                for (int i = 0; i < bones.Length; i++) names[i] = bones[i] != null ? bones[i].name : "";
                p = new Piece { Name = name, Mesh = smr.sharedMesh, Bones = names, Bindposes = smr.sharedMesh.bindposes };
            }
            model.Pieces[name] = p;
            return p;
        }

        /// <summary>
        /// The model's armature alone: a copy of the model without its pieces or its animator, inactive, kept for the whole
        /// run (made once per model). Each character is a copy of it, so a character never holds the other ~90 pieces of the
        /// wardrobe, not even for a frame (a camera drawing in the frame a character was made drew them all, uncoloured).
        /// </summary>
        static GameObject RigOf(Model model)
        {
            if (model.Rig != null) return model.Rig;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            // copied under an inactive holder: none of the pieces wakes up (registers, skins) before it goes
            var holder = new GameObject("Chibi rig (making)");
            holder.SetActive(false);
            var rig = Instantiate(model.Asset, holder.transform, false);
            foreach (var smr in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true)) DestroyImmediate(smr.gameObject);
            var animator = rig.GetComponent<Animator>();
            if (animator != null) DestroyImmediate(animator);
            rig.SetActive(false);
            rig.transform.SetParent(null, false);
            DestroyImmediate(holder);
            rig.name = $"{model.Name} (rig)";
            if (Application.isPlaying) DontDestroyOnLoad(rig);
            else rig.hideFlags = HideFlags.HideAndDontSave;   // tests in edit mode
            model.Rig = rig;
            Debug.Log($"[Chibi] {model.Name}'s armature ready in {watch.ElapsedMilliseconds} ms");
            return rig;
        }

        /// <summary>A new chibi in <paramref name="look"/> under <paramref name="parent"/>, standing in its rest pose.</summary>
        public static Chibi Create(string name, ChibiLook look, Transform parent)
        {
            var model = Ready ? ModelOf(look.Model) : null;
            if (model == null)
            {
                Debug.LogError("[Chibi] Resources/Chibi/Chibi (the model) or ChibiMaterial is missing: run art/chibi/build.py --export");
                var empty = new GameObject(name).AddComponent<Chibi>();
                empty.transform.SetParent(parent, false);
                return empty;
            }
            // made inactive (the armature is), woken once dressed; without a parent, in the scene (not the armature's:
            // it outlives scene loads)
            var go = Instantiate(RigOf(model), parent, false);
            if (parent == null && go.scene != SceneManager.GetActiveScene()) SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());
            go.name = name;
            var c = go.AddComponent<Chibi>();
            c.Build(look, model);
            go.SetActive(true);
            return c;
        }

        void Build(ChibiLook look, Model model)
        {
            _look = look;
            FindBones();
            // outermost first: drawn in that order, the depth test skips what they cover
            var pieces = look.Pieces();
            System.Array.Reverse(pieces);
            _pieces = pieces;
            var parts = new List<Piece>(pieces.Length);
            foreach (string piece in pieces)
            {
                var p = PieceOf(model, piece);
                if (p != null) parts.Add(p);
                else Debug.LogWarning($"[Chibi] No piece {piece}");
            }
            string key = (look.IsChibi ? "" : look.Model + ":") + string.Join("+", pieces);
            var merged = MergedOf(key, parts, model, split: true, look.Name);
            _renderer = NewRenderer("Mesh", merged.Mesh, BonesOf(merged.Bones));
            _block = new MaterialPropertyBlock();
            Recolour(look);

            // the rest pose in this object's frame
            foreach (var t in GetComponentsInChildren<Transform>(true)) _rest[t] = t.localRotation;
            var inv = Quaternion.Inverse(transform.rotation);
            for (int s = 0; s < 2; s++)
            {
                if (_upper[s] == null) continue;
                _armRest[s] = transform.InverseTransformDirection(_hand[s].position - _upper[s].position).normalized;
                _upperRest[s] = inv * _upper[s].rotation;
                if (_thigh[s] != null) _thighRest[s] = inv * _thigh[s].rotation;
                if (_shin[s] != null) _shinRest[s] = inv * _shin[s].rotation;
                if (_foot[s] != null) _footRest[s] = inv * _foot[s].rotation;
                if (_thigh[s] != null && _shin[s] != null && _foot[s] != null)
                {
                    float scale = Mathf.Max(1e-4f, transform.lossyScale.x);
                    _thighLength = Vector3.Distance(_thigh[s].position, _shin[s].position) / scale;
                    _shinLength = Vector3.Distance(_shin[s].position, _foot[s].position) / scale;
                }
                _armLength = Vector3.Distance(_upper[s].position, HandCenter(s)) / Mathf.Max(1e-4f, transform.lossyScale.x);
            }
            if (_head != null) _headRest = inv * _head.rotation;
            if (_spine != null) _spineRest = inv * _spine.rotation;
            if (_hips != null) _hipsRest = inv * _hips.rotation;
            SetFace(Face.Smile);
            _nextBlink = Time.time + Random.Range(1f, 4f);
        }

        SkinnedMeshRenderer NewRenderer(string name, Mesh mesh, Transform[] bones)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(transform, false);
            var r = holder.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = mesh;
            r.bones = bones;
            r.rootBone = _hips;
            // the full model per pixel with its closed pieces culled, the low one per vertex (ApplySwitches keeps them so)
            r.sharedMaterials = mesh.subMeshCount > 1 ? Materials(false, true) : Materials(true, false);
            r.localBounds = _look != null && !_look.IsChibi
                ? new Bounds(new Vector3(0f, 0.4f, 0f), new Vector3(2.4f, 3.4f, 2.4f))   // a tall figure round her hips
                : new Bounds(new Vector3(0f, 0.3f, 0f), new Vector3(2.2f, 2.4f, 2.2f));
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
            r.updateWhenOffscreen = false;
            return r;
        }

        /// <summary>The low-detail copy (see <see cref="Low"/>): the same pieces from Chibi_Low, their bones found by name
        /// among this character's.</summary>
        bool BuildLow()
        {
            if (_look != null && !_look.IsChibi) return false;   // only the chibi has a low-detail copy
            var low = ModelOf(LowModel);
            if (low == null)
            {
                if (!_lowMissing) Debug.LogWarning("[Chibi] Resources/Chibi/Chibi_Low is missing (art/chibi/build.py --low): full detail only");
                _lowMissing = true;
                return false;
            }
            if (_renderer == null || _pieces == null) return false;
            var parts = new List<Piece>(_pieces.Length);
            foreach (string piece in _pieces)
            {
                var p = PieceOf(low, piece);
                if (p != null) parts.Add(p);
            }
            foreach (var p in parts)
                foreach (string b in p.Bones)
                    if (!_boneMap.ContainsKey(b))
                    {
                        Debug.LogWarning($"[Chibi] Chibi_Low's bone {b} isn't in Chibi: full detail only");
                        return false;
                    }
            var merged = MergedOf("low:" + string.Join("+", _pieces), parts, low, split: false, _look != null ? _look.Name : "");
            _lowRenderer = NewRenderer("Mesh (low)", merged.Mesh, BonesOf(merged.Bones));
            _lowRenderer.enabled = _low;
            ApplyBlock();
            return true;
        }

        /// <summary>This character's bones for a merged mesh's skin, found by name in its armature.</summary>
        Transform[] BonesOf(string[] names)
        {
            var bones = new Transform[names.Length];
            for (int i = 0; i < names.Length; i++)
                if (!_boneMap.TryGetValue(names[i], out bones[i])) Debug.LogWarning($"[Chibi] No bone {names[i]}");
            return bones;
        }

        /// <summary>
        /// The bones games pose and the face's, by name in the armature (its transforms' names are unique). Until 2026-11-26
        /// they were looked up among the whole copied model, pieces too, the last one winning: the pieces named "Head",
        /// "Eyes", "EyesHappy", "Mouth", "MouthOpen" and "MouthSad" came after the armature and won, and went with the pieces
        /// at the frame's end, so on the chibis the head never turned, every face showed all its expressions at once (eyes
        /// with the happy arcs over them, three mouths) and nobody blinked (on Zana!'s Heroine only the mouths were lost).
        /// </summary>
        void FindBones()
        {
            var map = new Dictionary<string, Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true)) map[t.name] = t;
            _boneMap = map;
            Transform B(string n) => map.TryGetValue(n, out var t) ? t : map.TryGetValue(n.Replace('.', '_'), out t) ? t : null;
            _hips = B("Hips");
            _spine = B("Spine");
            _head = B("Head");
            _eyes = B("Eyes");
            _eyesHappy = B("EyesHappy");
            _mouth = B("Mouth");
            _mouthOpen = B("MouthOpen");
            _mouthSad = B("MouthSad");
            for (int s = 0; s < 2; s++)
            {
                string side = s == 0 ? "L" : "R";
                _upper[s] = B($"UpperArm.{side}");
                _fore[s] = B($"Forearm.{side}");
                _hand[s] = B($"Hand.{side}");
                _thigh[s] = B($"Thigh.{side}");
                _shin[s] = B($"Shin.{side}");
                _foot[s] = B($"Foot.{side}");
            }
        }

        /// <summary>The pieces merged (made the first time a set of pieces is asked for, then kept for the run).</summary>
        static MergedMesh MergedOf(string key, List<Piece> parts, Model model, bool split, string who)
        {
            if (Merged.TryGetValue(key, out var m) && m.Mesh != null) return m;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            m = Merge(parts, model, key, split, readable: false);
            Merged[key] = m;
            Debug.Log($"[Chibi] {(string.IsNullOrEmpty(who) ? "A look" : who)}: {parts.Count} pieces of {model.Name} merged " +
                      $"({m.Mesh.vertexCount} vertices) in {watch.Elapsed.TotalMilliseconds:0.0} ms");
            return m;
        }

        /// <summary>
        /// The pieces as one mesh: vertices, normals, both UV channels (the second = region, occlusion), triangles (with
        /// <paramref name="split"/> submesh 0 the open pieces, 1 the closed ones: <see cref="IsClosed"/>; else one) and skin
        /// weights, the bones each once in the order the pieces name them (later pieces' bind poses win). Each piece's data
        /// copied straight into arrays of the final sizes. <paramref name="readable"/> keeps the mesh's CPU copy (tests);
        /// else it goes once the mesh is on the GPU.
        /// </summary>
        static MergedMesh Merge(List<Piece> parts, Model model, string key, bool split, bool readable)
        {
            var names = new List<string>();
            var index = new Dictionary<string, int>();
            foreach (var p in parts)
                foreach (string b in p.Bones)
                    if (!index.ContainsKey(b))
                    {
                        index[b] = names.Count;
                        names.Add(b);
                    }
            var bind = new Matrix4x4[names.Count];
            var closed = new bool[parts.Count];
            int vertices = 0, weights = 0, openIndices = 0, closedIndices = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                var mesh = parts[i].Mesh;
                vertices += mesh.vertexCount;
                weights += mesh.GetAllBoneWeights().Length;
                closed[i] = split && IsClosed(model, parts[i]);
                if (closed[i]) closedIndices += (int)IndexCount(mesh);
                else openIndices += (int)IndexCount(mesh);
            }
            var verts = new Vector3[vertices];
            var normals = new Vector3[vertices];
            var uv1 = new Vector2[vertices];
            var open = new int[openIndices];
            var shut = new int[closedIndices];
            var perVertex = new NativeArray<byte>(vertices, Allocator.Temp);
            var skin = new NativeArray<BoneWeight1>(weights, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            var v3 = new List<Vector3>();
            var v2 = new List<Vector2>();
            var tris = new List<int>();
            int start = 0, w = 0, o = 0, s = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                var mesh = p.Mesh;
                int n = mesh.vertexCount;
                var map = new int[p.Bones.Length];
                for (int b = 0; b < map.Length; b++)
                {
                    map[b] = index[p.Bones[b]];
                    bind[map[b]] = p.Bindposes[b];
                }
                mesh.GetVertices(v3);
                v3.CopyTo(0, verts, start, n);
                mesh.GetNormals(v3);
                if (v3.Count == n) v3.CopyTo(0, normals, start, n);
                mesh.GetUVs(1, v2);
                if (v2.Count == n) v2.CopyTo(0, uv1, start, n);   // none: region 0, no occlusion
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    mesh.GetTriangles(tris, sub);
                    if (closed[i])
                        for (int t = 0; t < tris.Count; t++) shut[s++] = start + tris[t];
                    else
                        for (int t = 0; t < tris.Count; t++) open[o++] = start + tris[t];
                }
                var counts = mesh.GetBonesPerVertex();
                if (counts.Length == n) NativeArray<byte>.Copy(counts, 0, perVertex, start, n);
                var from = mesh.GetAllBoneWeights();
                for (int k = 0; k < from.Length; k++)
                {
                    var x = from[k];
                    skin[w++] = new BoneWeight1 { boneIndex = map[x.boneIndex], weight = x.weight };
                }
                start += n;
            }
            // (a submesh that isn't triangles has indices GetTriangles doesn't give)
            if (o != open.Length) System.Array.Resize(ref open, o);
            if (s != shut.Length) System.Array.Resize(ref shut, s);
            var merged = new Mesh { name = $"Chibi {key}" };
            if (vertices > 65000) merged.indexFormat = IndexFormat.UInt32;
            merged.SetVertices(verts);
            merged.SetNormals(normals);
            merged.SetUVs(1, uv1);
            merged.subMeshCount = split ? 2 : 1;
            merged.SetTriangles(open, 0);
            if (split) merged.SetTriangles(shut, 1);
            merged.SetBoneWeights(perVertex, skin);
            perVertex.Dispose();
            skin.Dispose();
            merged.bindposes = bind;
            merged.RecalculateBounds();
            merged.UploadMeshData(!readable);
            return new MergedMesh { Mesh = merged, Bones = names.ToArray() };
        }

        /// <summary>All of a mesh's indices, every submesh.</summary>
        static long IndexCount(Mesh mesh)
        {
            long n = 0;
            for (int sub = 0; sub < mesh.subMeshCount; sub++) n += mesh.GetIndexCount(sub);
            return n;
        }

        /// <summary>Its materials and colours applied now rather than in its LateUpdate: for a camera that draws it in the
        /// frame it was made (Superboks!'s portraits drew new opponents black: their colours weren't set yet).</summary>
        public void ApplyNow()
        {
            ReadSwitches();
            ApplySwitches();
            ApplyBlock();
        }

        /// <summary>New colours (the same pieces).</summary>
        public void Recolour(ChibiLook look)
        {
            _look = look;
            look.Fill(_regions);
            ApplyBlock();
        }

        void ApplyBlock()
        {
            if (_renderer == null) return;
            _block.SetVectorArray("_Regions", _regions);
            _block.SetColor("_FlashColor", new Color(_flash.r, _flash.g, _flash.b, _flashAmount));
            if (_rim.HasValue) _block.SetColor("_RimColor", _rim.Value);
            _renderer.SetPropertyBlock(_block);
            if (_lowRenderer != null) _lowRenderer.SetPropertyBlock(_block);
            _blockDirty = false;
            _appliedFlash = _flashAmount;
        }

        // ---------------------------------------------------------------- the materials

        /// <summary>A renderer's materials, lit per pixel or per vertex: for a mesh with the closed pieces in a second
        /// submesh (<paramref name="split"/>) the open pieces' and the closed ones' (back faces culled), else one.</summary>
        static Material[] Materials(bool vertex, bool split)
        {
            if (_pixelPair == null)
            {
                var closed = new Material(_material) { name = "ChibiMaterial (closed)" };
                closed.SetFloat("_Cull", (float)CullMode.Back);
                var open = new Material(_material) { name = "ChibiMaterial (lit per vertex)" };
                open.EnableKeyword("_VERTEX_LIT");
                var closedVertex = new Material(closed) { name = "ChibiMaterial (closed, lit per vertex)" };
                closedVertex.EnableKeyword("_VERTEX_LIT");
                _pixelPair = new[] { _material, closed };
                _vertexPair = new[] { open, closedVertex };
                _pixelOne = new[] { _material };
                _vertexOne = new[] { open };
            }
            return split ? (vertex ? _vertexPair : _pixelPair) : (vertex ? _vertexOne : _pixelOne);
        }

        static void ReadSwitches()
        {
            if (_switchFrame == Time.frameCount) return;
            _switchFrame = Time.frameCount;
            _litSwitch = PerfSwitches.Get("chibilit");
            string cull = PerfSwitches.Get("chibicull");
            if (cull == _cullSwitch || _pixelPair == null) return;
            _cullSwitch = cull;
            float open = cull == "all" ? (float)CullMode.Back : (float)CullMode.Off;
            float closed = cull == "off" ? (float)CullMode.Off : (float)CullMode.Back;
            foreach (var pair in new[] { _pixelPair, _vertexPair })
            {
                pair[0].SetFloat("_Cull", open);
                pair[1].SetFloat("_Cull", closed);
            }
        }

        /// <summary>The full model lit per vertex too (Superboks!'s boxers, big on the screen: their pixels lit per pixel
        /// were 12-15 % of the box's frame, 2026-11-19); PerfLab chibilit=pixel lights it per pixel again.</summary>
        public bool VertexLit
        {
            get => _vertexLit;
            set
            {
                _vertexLit = value;
                ApplySwitches();
            }
        }

        bool _vertexLit;

        void ApplySwitches()
        {
            var full = Materials(_litSwitch == "vertex" || _vertexLit && _litSwitch != "pixel", true);
            if (full != _appliedFull && _renderer != null)
            {
                _appliedFull = full;
                _renderer.sharedMaterials = full;
            }
            var low = _override ?? Materials(_litSwitch != "pixel", false);
            if (low != _appliedLow && _lowRenderer != null)
            {
                _appliedLow = low;
                _lowRenderer.sharedMaterials = low;
            }
        }

        /// <summary>
        /// Whether a piece is a closed surface (<see cref="IsClosedSurface"/>), from the table the import wrote
        /// (Resources/Chibi/ChibiClosed, <see cref="ClosedTableText"/>: worked out on the box it was ~93 % of a new look's
        /// time, 0.1-0.65 s for a few pieces). A piece the table doesn't have as it is now (a model exported without the
        /// editor importing it since) is worked out here, with a warning.
        /// </summary>
        static bool IsClosed(Model model, Piece p)
        {
            if (p.Closed < 0)
            {
                if (ClosedInTable(model.Name, p.Name, p.Mesh, out bool known)) p.Closed = known ? 1 : 0;
                else
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    p.Closed = IsClosedSurface(p.Mesh) ? 1 : 0;
                    Debug.LogWarning($"[Chibi] {model.Name}'s {p.Name} isn't in Resources/Chibi/ChibiClosed as it is now " +
                                     $"(MoveIt → Chibi → Write Closed Table): worked out in {watch.ElapsedMilliseconds} ms");
                }
            }
            return p.Closed == 1;
        }

        /// <summary>What the import's table says about a piece: false when it isn't there, or its mesh has changed since
        /// (another vertex or index count).</summary>
        internal static bool ClosedInTable(string model, string piece, Mesh mesh, out bool closed)
        {
            if (_closedTable == null)
            {
                _closedTable = new Dictionary<string, (int, long, bool)>();
                var text = Resources.Load<TextAsset>(ClosedTablePath);
                if (text == null) Debug.LogWarning($"[Chibi] Resources/{ClosedTablePath} is missing (MoveIt → Chibi → Write Closed Table)");
                else
                    foreach (string line in text.text.Split('\n'))
                    {
                        var f = line.Trim().Split(' ');
                        if (f.Length != 5 || f[0].Length == 0 || f[0][0] == '#') continue;
                        _closedTable[f[0] + " " + f[1]] = (int.Parse(f[2], CultureInfo.InvariantCulture),
                                                           long.Parse(f[3], CultureInfo.InvariantCulture), f[4] == "1");
                    }
            }
            closed = false;
            if (!_closedTable.TryGetValue(model + " " + piece, out var entry) || entry.vertices != mesh.vertexCount ||
                entry.indices != IndexCount(mesh)) return false;
            closed = entry.closed;
            return true;
        }

        /// <summary>
        /// The table of closed pieces for <paramref name="models"/> (what Resources/Chibi/ChibiClosed holds: a line a piece,
        /// "model piece vertices indices closed"). Assets/Editor/ChibiArtImport.cs writes it whenever a model in that folder
        /// is imported.
        /// </summary>
        public static string ClosedTableText(IEnumerable<GameObject> models)
        {
            var text = new StringBuilder();
            text.Append("# Which pieces of the chibi models are closed surfaces (Chibi.IsClosedSurface: their back faces are culled).\n");
            text.Append("# Written by Assets/Editor/ChibiArtImport.cs when a model in this folder is imported: don't edit.\n");
            text.Append("# model piece vertices indices closed\n");
            foreach (var model in models)
                foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mesh = smr.sharedMesh;
                    if (mesh == null) continue;
                    text.Append(model.name).Append(' ').Append(smr.name).Append(' ')
                        .Append(mesh.vertexCount.ToString(CultureInfo.InvariantCulture)).Append(' ')
                        .Append(IndexCount(mesh).ToString(CultureInfo.InvariantCulture)).Append(' ')
                        .Append(IsClosedSurface(mesh) ? '1' : '0').Append('\n');
                }
            return text.ToString();
        }

        /// <summary>
        /// Whether a mesh is a closed surface (every edge between two triangles, once the vertices split for the regions
        /// and normals are joined by position): its back faces never show, so they can be culled. Clothes have open hems
        /// and necks (two-sided, the inside shows); the head, hair, shoes and most hats are closed (2026-11-13: in the low
        /// and the full model alike). Slow on the box (dictionaries a vertex and an edge): the import works it out
        /// (<see cref="ClosedTableText"/>).
        /// </summary>
        public static bool IsClosedSurface(Mesh mesh)
        {
            var verts = new List<Vector3>();
            mesh.GetVertices(verts);
            var weld = new int[verts.Count];
            var byPosition = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < verts.Count; i++)
            {
                var key = Vector3Int.RoundToInt(verts[i] * 1e5f);   // 0.01 mm
                if (!byPosition.TryGetValue(key, out int first)) byPosition[key] = first = i;
                weld[i] = first;
            }
            var edges = new Dictionary<long, int>();
            var tris = new List<int>();
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                mesh.GetTriangles(tris, sub);
                for (int t = 0; t + 2 < tris.Count; t += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int a = weld[tris[t + e]], b = weld[tris[t + (e + 1) % 3]];
                        if (a == b) continue;
                        long edge = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                        edges.TryGetValue(edge, out int n);
                        edges[edge] = n + 1;
                    }
            }
            bool closed = edges.Count > 0;
            foreach (var n in edges.Values)
                if (n == 1)
                {
                    closed = false;
                    break;
                }
            return closed;
        }

        // ---------------------------------------------------------------- for tests (MoveIt.Games.Common.Tests)

        /// <summary>Pieces of a model merged as a character gets them (<paramref name="pieces"/> outermost first), the mesh
        /// kept readable, not kept for the run; <paramref name="bones"/> = its skin's bones by name.</summary>
        internal static Mesh MergeForTests(string model, string[] pieces, bool split, out string[] bones)
        {
            var m = ModelOf(model);
            var parts = new List<Piece>();
            foreach (string piece in pieces)
            {
                var p = PieceOf(m, piece);
                if (p != null) parts.Add(p);
            }
            var merged = Merge(parts, m, "test", split, readable: true);
            bones = merged.Bones;
            return merged.Mesh;
        }

        /// <summary>The bones this character found by name for posing and its face (null: none).</summary>
        internal Dictionary<string, Transform> NamedBonesForTests()
        {
            var named = new Dictionary<string, Transform>
            {
                ["Hips"] = _hips, ["Spine"] = _spine, ["Head"] = _head, ["Eyes"] = _eyes, ["EyesHappy"] = _eyesHappy,
                ["Mouth"] = _mouth, ["MouthOpen"] = _mouthOpen, ["MouthSad"] = _mouthSad,
            };
            for (int s = 0; s < 2; s++)
            {
                string side = s == 0 ? "L" : "R";
                named[$"UpperArm.{side}"] = _upper[s];
                named[$"Forearm.{side}"] = _fore[s];
                named[$"Hand.{side}"] = _hand[s];
                named[$"Thigh.{side}"] = _thigh[s];
                named[$"Shin.{side}"] = _shin[s];
                named[$"Foot.{side}"] = _foot[s];
            }
            return named;
        }

        /// <summary>The armatures made (in edit mode they'd outlive the test), gone.</summary>
        internal static void ForgetArmatures()
        {
            foreach (var m in Models.Values)
                if (m != null && m.Rig != null)
                {
                    DestroyImmediate(m.Rig);
                    m.Rig = null;
                }
        }

        // ---------------------------------------------------------------- posing (games call these every frame)

        /// <summary>Back to the rest pose: arms hanging a little out, legs straight, the head forward.</summary>
        public void ResetPose()
        {
            foreach (var kv in _rest)
                if (kv.Key != null && kv.Key != _eyes && kv.Key != _eyesHappy && kv.Key != _mouth && kv.Key != _mouthOpen && kv.Key != _mouthSad)
                    kv.Key.localRotation = kv.Value;
        }

        /// <summary>The shoulder joint of an arm (0 = the character's left, 1 = its right), world.</summary>
        public Vector3 Shoulder(int side) => _upper[side] != null ? _upper[side].position : transform.position;

        /// <summary>The middle of a mitten (where it holds a handle), world.</summary>
        public Vector3 HandCenter(int side)
        {
            if (_hand[side] == null) return transform.position;
            var d = (_hand[side].position - _fore[side].position).normalized;
            return _hand[side].position + d * (0.058f * transform.lossyScale.x);
        }

        /// <summary>Points an arm (straight; 0 = the character's left, 1 = its right) along <paramref name="direction"/>
        /// in this object's frame (+Z the way it faces, +X its right, +Y up).</summary>
        public void AimArm(int side, Vector3 direction)
        {
            if (_upper[side] == null || direction.sqrMagnitude < 1e-8f) return;
            var turn = Quaternion.FromToRotation(_armRest[side], direction.normalized);
            _upper[side].rotation = transform.rotation * turn * _upperRest[side];
            if (_fore[side] != null) _fore[side].localRotation = _rest[_fore[side]];
            if (_hand[side] != null) _hand[side].localRotation = _rest[_hand[side]];
        }

        /// <summary>Swings a leg forward (+) or back (-) round the hip, degrees.</summary>
        public void SwingLeg(int side, float degrees)
        {
            if (_thigh[side] == null) return;
            _thigh[side].rotation = transform.rotation * Quaternion.Euler(-degrees, 0f, 0f) * _thighRest[side];
        }

        /// <summary>
        /// A bent leg (a crouch, a landing, a dig): the thigh swung forward (+) round the hip by <paramref name="thigh"/>
        /// degrees and the knee bent back by <paramref name="knee"/> (0, 0 = straight), the foot kept flat. The body sinks by
        /// <see cref="LegDrop"/> to keep the foot on the ground (the game lowers the character).
        /// </summary>
        public void BendLeg(int side, float thigh, float knee)
        {
            if (_thigh[side] == null) return;
            _thigh[side].rotation = transform.rotation * Quaternion.Euler(-thigh, 0f, 0f) * _thighRest[side];
            if (_shin[side] != null) _shin[side].rotation = transform.rotation * Quaternion.Euler(knee - thigh, 0f, 0f) * _shinRest[side];
            if (_foot[side] != null) _foot[side].rotation = transform.rotation * _footRest[side];
        }

        /// <summary>
        /// A leg in the air (a fairy's flight, a leap): like <see cref="BendLeg"/>, the whole leg also turned out (+) or in
        /// (-) round the hip by <paramref name="outward"/> degrees, and the foot pointed down by <paramref name="point"/>
        /// degrees from square to the shin (0 = square, ~50 = a pointed toe). Side 0 is the left.
        /// </summary>
        public void FlyLeg(int side, float thigh, float knee, float outward, float point)
        {
            if (_thigh[side] == null) return;
            var turn = transform.rotation * Quaternion.Euler(0f, 0f, side == 0 ? -outward : outward);
            _thigh[side].rotation = turn * Quaternion.Euler(-thigh, 0f, 0f) * _thighRest[side];
            if (_shin[side] != null) _shin[side].rotation = turn * Quaternion.Euler(knee - thigh, 0f, 0f) * _shinRest[side];
            if (_foot[side] != null) _foot[side].rotation = turn * Quaternion.Euler(knee - thigh + point, 0f, 0f) * _footRest[side];
        }

        /// <summary>How much lower the hips are (metres at this object's scale) with a leg bent like
        /// <see cref="BendLeg"/>.</summary>
        public float LegDrop(float thigh, float knee) =>
            (_thighLength * (1f - Mathf.Cos(thigh * Mathf.Deg2Rad)) + _shinLength * (1f - Mathf.Cos((thigh - knee) * Mathf.Deg2Rad))) *
            transform.lossyScale.x;

        /// <summary>
        /// Bends an arm (0 = the character's left, 1 = its right) so the middle of its mitten reaches <paramref name="target"/>
        /// (world; as near as the arm reaches), the elbow bending toward <paramref name="pole"/> (a world direction from the
        /// shoulder): two-bone IK on the upper arm and the forearm from the rest pose (Superboks!'s guard and punches).
        /// </summary>
        public void ReachArm(int side, Vector3 target, Vector3 pole)
        {
            if (_upper[side] == null || _fore[side] == null || _hand[side] == null) return;
            _upper[side].localRotation = _rest[_upper[side]];
            _fore[side].localRotation = _rest[_fore[side]];
            _hand[side].localRotation = _rest[_hand[side]];
            Vector3 s = _upper[side].position, e = _fore[side].position, h = HandCenter(side);
            float a = Vector3.Distance(s, e), b = Vector3.Distance(e, h);
            var to = target - s;
            var dir = to.sqrMagnitude > 1e-8f ? to.normalized : transform.forward;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 1e-3f, (a + b) * 0.999f);
            float x = (a * a - b * b + d * d) / (2f * d);
            float y = Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));
            var bend = pole - dir * Vector3.Dot(pole, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = -transform.up;
            var elbow = s + dir * x + bend.normalized * y;
            _upper[side].rotation = Quaternion.FromToRotation(e - s, elbow - s) * _upper[side].rotation;
            Vector3 e2 = _fore[side].position, h2 = HandCenter(side);
            _fore[side].rotation = Quaternion.FromToRotation(h2 - e2, s + dir * d - e2) * _fore[side].rotation;
        }

        /// <summary>The hand bone of an arm (0 = the left): things held follow it.</summary>
        public Transform Hand(int side) => _hand[side];

        /// <summary>The way the forearm points (world, from the elbow to the hand).</summary>
        public Vector3 ForearmDirection(int side) =>
            _hand[side] != null && _fore[side] != null ? (_hand[side].position - _fore[side].position).normalized : transform.forward;

        /// <summary>Turns the upper body round the spine from the rest pose (degrees: yaw + = toward its right, pitch + =
        /// bowing forward, roll + = leaning to its right).</summary>
        public void TurnSpine(float yaw, float pitch = 0f, float roll = 0f)
        {
            if (_spine == null) return;
            _spine.rotation = transform.rotation * Quaternion.Euler(pitch, yaw, -roll) * _spineRest;
        }

        /// <summary>Turns the whole body round the hips from the rest pose (the legs too): degrees as
        /// <see cref="TurnSpine"/>.</summary>
        public void TurnHips(float yaw, float pitch = 0f, float roll = 0f)
        {
            if (_hips == null) return;
            _hips.rotation = transform.rotation * Quaternion.Euler(pitch, yaw, -roll) * _hipsRest;
        }

        /// <summary>
        /// Materials drawn instead of the chibi's own, on its low-detail copy (one submesh: every material draws all of it):
        /// Superboks!'s see-through hero is a depth material and a colour one (Tundu/AthleteGhost), its colours from the
        /// same property block. Setting it turns <see cref="Low"/> on; null = its own again.
        /// </summary>
        public Material[] OverrideMaterials
        {
            get => _override;
            set
            {
                _override = value;
                if (value != null) Low = true;
                _appliedLow = null;
                ApplySwitches();
            }
        }

        /// <summary>The head's middle (world): 0.295 m (at scale 1) up the neck from the head bone's root, wherever the
        /// spine has bent it (Superboks!'s effects and camera aim at it).</summary>
        public Vector3 HeadPosition
        {
            get
            {
                float scale = transform.lossyScale.y;
                if (_head == null) return transform.position + transform.up * 1.175f * scale;
                var along = _spine != null ? (_head.position - _spine.position).normalized : transform.up;
                return _head.position + along * 0.295f * scale;
            }
        }

        /// <summary>Turns the head (degrees: yaw + = toward its right, pitch + = down).</summary>
        public void TurnHead(float yaw, float pitch = 0f)
        {
            if (_head == null) return;
            _head.rotation = transform.rotation * Quaternion.Euler(pitch, yaw, 0f) * _headRest;
        }

        // ---------------------------------------------------------------- face and flash

        public void SetFace(Face face)
        {
            _face = face;
            Show(_eyes, face is Face.Smile or Face.Grin or Face.Sad);
            Show(_eyesHappy, face == Face.Happy);
            Show(_mouth, face == Face.Smile);
            Show(_mouthOpen, face is Face.Grin or Face.Happy);
            Show(_mouthSad, face == Face.Sad);
        }

        static void Show(Transform bone, bool on)
        {
            if (bone != null) bone.localScale = on ? Vector3.one : Vector3.one * 0.001f;
        }

        /// <summary>The rim light (alpha = strength) instead of the material's (Yjet!: a cool light from the nebulae all
        /// round the astronaut); null = the material's own.</summary>
        public Color? Rim
        {
            get => _rim;
            set
            {
                _rim = value;
                _blockDirty = true;
            }
        }

        Color? _rim;

        public void Flash(Color color, float amount = 1f)
        {
            _flash = color;
            _flashAmount = amount;
            _blockDirty = true;
        }

        void LateUpdate()
        {
            // blinking: the open eyes squashed flat for a moment every few seconds
            if (_eyes != null && _face != Face.Happy)
            {
                if (Time.time >= _nextBlink)
                {
                    _blinkUntil = Time.time + 0.11f;
                    _nextBlink = Time.time + Random.Range(2.2f, 5.5f);
                }
                _eyes.localScale = Time.time < _blinkUntil ? new Vector3(1f, 0.12f, 1f) : Vector3.one;
            }
            if (_flashAmount > 0f) _flashAmount = Mathf.Max(0f, _flashAmount - Time.deltaTime * 3f);
            ReadSwitches();
            ApplySwitches();
            if (_blockDirty || _flashAmount != _appliedFlash) ApplyBlock();
        }
    }
}
