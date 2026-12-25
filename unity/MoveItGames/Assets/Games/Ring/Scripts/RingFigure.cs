using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Ring
{
    /// <summary>
    /// One boxer on the graphics chip (2026-12-25): the body, both gloves and the shadow, each one mesh whose corners know which joint they
    /// hang on (Shaders/RingBones.hlsl), so posing somebody is eleven matrices and nothing else. A person's own is drawn see-through for
    /// their own camera and solid for everybody else's: each half of a split screen looks at a layer of its own.
    /// </summary>
    public sealed class RingFigure
    {
        /// <summary>The joints, as art/boks/export.py numbers them.</summary>
        public const int Hips = 0, Body = 1, Head = 2, LeftLeg = 3, RightLeg = 6, LeftGlove = 9, RightGlove = 10, Joints = 11;
        /// <summary>What only the first camera sees, and only the second (and both).</summary>
        public const int LayerOf = 20;
        public static int Mask(int camera) => ~(1 << (LayerOf + 1 - camera));

        readonly RingArt _art;
        readonly Transform _root;
        readonly Vector4[] _rows = new Vector4[Joints * 3];
        readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        readonly MeshRenderer _solid, _ghost, _gloves, _shade;
        readonly int _index;
        Matrix4x4 _stands = Matrix4x4.identity;
        Vector4 _look = new Vector4(0f, 1f, 0f, 0f);
        static readonly int BonesId = Shader.PropertyToID("_Bones"), LookId = Shader.PropertyToID("_Look");

        public string Name { get; private set; }

        public RingFigure(int index, RingArt art)
        {
            _index = index;
            _art = art;
            _root = new GameObject(index == 0 ? "Boxer" : "Opponent").transform;
            _solid = Part("Body", art.body);
            _ghost = Part("See-through", art.depth, art.ghost);
            _gloves = Part("Gloves", art.gloves);
            _shade = Part("Shadow", art.shade);
            _ghost.gameObject.layer = LayerOf + index;
            SeeThrough(false);
        }

        MeshRenderer Part(string name, params Material[] materials)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = materials;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return r;
        }

        static void Is(Renderer r, Mesh mesh)
        {
            r.GetComponent<MeshFilter>().sharedMesh = mesh;
            r.localBounds = new Bounds(Vector3.up, Vector3.one * 5f);  // (its corners are where the joints put them)
        }

        /// <summary>Somebody else from now on.</summary>
        public void Be(string name)
        {
            if (name == Name) return;
            Name = name;
            var body = RingArt.Piece(_art.boxers, name);
            Is(_solid, body);
            Is(_ghost, body);
            Is(_gloves, RingArt.Piece(_art.boxers, name + " Gloves"));
            Is(_shade, RingArt.Piece(_art.boxers, name + " Shade"));
        }

        /// <summary>See-through for its own camera (else solid for everybody).</summary>
        public void SeeThrough(bool on)
        {
            _ghost.enabled = on;
            _solid.gameObject.layer = on ? LayerOf + 1 - _index : 0;
        }

        /// <summary>How solid the see-through one is, and how much more at its edge.</summary>
        public void Solid(float a, float edge) { _look.y = a; _look.z = edge; }

        public void Face(RingFace face) => _look.x = (int)face / 8f;

        public void Shown(bool on) => _root.gameObject.SetActive(on);

        /// <summary>Where it stands: every joint is given relative to this.</summary>
        public void Stands(Vector3 at, Quaternion turn) => _stands = Matrix4x4.TRS(at, turn, Vector3.one);

        public Vector3 World(Vector3 own) => _stands.MultiplyPoint3x4(own);

        public void Set(int joint, Vector3 at, Quaternion turn, Vector3 scale)
        {
            var m = _stands * Matrix4x4.TRS(at, turn, scale);
            _rows[joint * 3] = m.GetRow(0);
            _rows[joint * 3 + 1] = m.GetRow(1);
            _rows[joint * 3 + 2] = m.GetRow(2);
        }

        /// <summary>Once a frame, when every joint is where it belongs.</summary>
        public void Draw()
        {
            _block.SetVectorArray(BonesId, _rows);
            _block.SetVector(LookId, _look);
            _solid.SetPropertyBlock(_block);
            if (_ghost.enabled) _ghost.SetPropertyBlock(_block);
            _gloves.SetPropertyBlock(_block);
            _shade.SetPropertyBlock(_block);
        }
    }
}
