using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Ring
{
    /// <summary>
    /// Where they box (2026-12-25; art/boks/places.py, scenes.py, bake.py): the neighbourhood's club, the square by the sea, the big night.
    /// Each is one mesh with its light painted on, the ropes and posts of the two sides one looks over (a camera behind a boxer doesn't see
    /// its own), the people on each side, who hop as they get worked up, and a sky; and how that light falls on the boxers.
    /// </summary>
    public sealed class RingArena
    {
        sealed class Place
        {
            public GameObject Root;
            public Texture Light;
        }

        /// <summary>Where the shadows go (across and ahead, a metre for every metre up), and how the canvas looks in them.</summary>
        static readonly (Vector2 sun, Color shade)[] Lights =
        {
            (new Vector2(1.25f, -0.22f), new Color(0.60f, 0.62f, 0.74f)),  // the club: the sun through its tall windows
            (new Vector2(1.08f, 0.25f), new Color(0.56f, 0.66f, 0.80f)),   // the sea: a low sun
            (new Vector2(0.02f, 0.26f), new Color(0.60f, 0.52f, 0.66f)),   // the night: the lamps above
        };

        readonly RingArt _art;
        readonly Place[] _places;
        static readonly int Cheer = Shader.PropertyToID("_RingCheer"), Clock = Shader.PropertyToID("_RingClock"), LightId = Shader.PropertyToID("_RingLight"),
            SunId = Shader.PropertyToID("_RingSun"), ShadeId = Shader.PropertyToID("_RingShade");
        float _cheer, _clock;

        /// <summary>Which place it is now, and how far the ring's middle lies ahead of the bout's.</summary>
        public int Now { get; private set; } = -1;
        public float Middle { get; private set; }

        public RingArena(RingArt art)
        {
            _art = art;
            _places = new Place[art.places.Length];
        }

        Place Built(int i)
        {
            if (_places[i] != null) return _places[i];
            var from = _art.places[i];
            var p = new Place { Root = new GameObject("Place " + i), Light = from.light };
            foreach (var f in from.model.GetComponentsInChildren<MeshFilter>(true))
            {
                bool people = f.name.StartsWith("Crowd");
                var go = new GameObject(f.name);
                go.transform.SetParent(p.Root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = people ? _art.crowd : from.stage;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                if (people)
                {
                    var b = r.localBounds;  // (they hop in the shader)
                    b.Expand(1f);
                    r.localBounds = b;
                }
                // (the ropes a camera looks over from behind aren't in its picture)
                if (f.name == "Near") go.layer = RingFigure.LayerOf + 1;
                if (f.name == "Far") go.layer = RingFigure.LayerOf;
            }
            return _places[i] = p;
        }

        /// <summary>To a place. Against the computer they box on the person's side of the ring's middle (the whole ring lies before them),
        /// <paramref name="two"/> people round it (each has the same).</summary>
        public void Go(int place, bool two)
        {
            Middle = two ? 0f : RingStage.RingAhead;
            var p = Built(place);
            p.Root.transform.position = new Vector3(0f, 0f, Middle);
            if (place == Now) return;
            Now = place;
            for (int i = 0; i < _places.Length; i++) _places[i]?.Root.SetActive(i == place);
            Shader.SetGlobalTexture(LightId, p.Light);
            var (sun, shade) = Lights[place];
            Shader.SetGlobalVector(SunId, new Vector4(sun.x, 0f, sun.y, 0f));
            Shader.SetGlobalColor(ShadeId, shade);
        }

        /// <summary><paramref name="excited"/>: how worked up the people are (0..1).</summary>
        public void Step(float dt, float excited)
        {
            _clock += dt;
            _cheer = Mathf.MoveTowards(_cheer, excited, dt * (excited > _cheer ? 3f : 0.6f));
            Shader.SetGlobalFloat(Cheer, _cheer);
            Shader.SetGlobalFloat(Clock, _clock);
        }
    }
}
