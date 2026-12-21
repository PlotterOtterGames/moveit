using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Ring
{
    /// <summary>The ring and the hall round it (art/ring/arena.py), and its people, who hop as they get worked up. The side of the
    /// ropes the camera stands at is only there for the pictures taken from inside the ring.</summary>
    public sealed class RingArena
    {
        readonly Transform _root;
        readonly GameObject[] _near;
        readonly GameObject _pale, _blue, _lamps;
        readonly Material _pad;
        static readonly int Cheer = Shader.PropertyToID("_RingCheer"), Clock = Shader.PropertyToID("_RingClock");
        float _cheer, _clock;

        public RingArena(RingArt art)
        {
            _root = new GameObject("Arena").transform;
            _root.position = new Vector3(0f, 0f, RingStage.RingAhead);
            _pad = RingBoxer.Stuff(art.shine, RingStuff.Pad);
            foreach (var name in new[] { "Ring", "Hall" }) Add(art, name, art.hall);
            foreach (var name in new[] { "Posts", "Ropes" }) Add(art, name, _pad);
            _pale = Add(art, "PostPale", _pad);
            _blue = Add(art, "PostBlue", _pad);
            Corner(false);
            foreach (var name in new[] { "Crowd_Back", "Crowd_Left", "Crowd_Right" }) Add(art, name, art.people, 1.2f);
            _lamps = Add(art, "Lamps", art.lamps);
            _near = new[] { Add(art, "PostsNear", _pad), Add(art, "RopesNear", _pad) };
            NearSide(false);
        }

        GameObject Add(RingArt art, string name, Material material, float grows = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = RingArt.Piece(art.arena, name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (grows > 0f)
            {
                var b = r.localBounds;  // (they hop in the shader)
                b.Expand(grows);
                r.localBounds = b;
            }
            return go;
        }

        /// <summary>The far left corner: blue while the two stand before the bout (yours, as the red one is theirs), else pale.</summary>
        public void Corner(bool yours)
        {
            _pale.SetActive(!yours);
            _blue.SetActive(yours);
        }

        /// <summary>The roof's lamps: out of the picture while they box.</summary>
        public void Lamps(bool shown) => _lamps.SetActive(shown);

        /// <summary>The ropes and posts at the camera's own side.</summary>
        public void NearSide(bool shown)
        {
            foreach (var go in _near) if (go.activeSelf != shown) go.SetActive(shown);
        }

        /// <summary><paramref name="excited"/>: how worked up the people are (0..1).</summary>
        public void Step(float dt, float excited)
        {
            _clock += dt;
            _cheer = Mathf.MoveTowards(_cheer, excited, dt * (excited > _cheer ? 3f : 0.6f));
            Shader.SetGlobalFloat(Cheer, _cheer);
            Shader.SetGlobalFloat(Clock, _clock);
        }

        public void Destroy() => Object.Destroy(_pad);
    }
}
