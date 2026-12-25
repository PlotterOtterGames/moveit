using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Arcade
{
    /// <summary>
    /// What stands on the way of the ride just now: the next few seconds' balloons, bars and boards at their places over the rails. Each comes up small far ahead and is gone behind the car; a
    /// balloon that is had bursts, a bar that is hit swings, a board whose shape isn't made breaks into foam.
    /// </summary>
    public sealed class RideShow
    {
        public static readonly Color[] Colours = { Hex("#F4604F"), Hex("#FFC02E"), Hex("#2FB5AC"), Hex("#3F9CF0") };
        static Color Hex(string s) => ColorUtility.TryParseHtmlString(s, out var c) ? c : Color.magenta;
        const float Seconds = 7f, Metres = 85f;

        sealed class One
        {
            public RideThing Thing;
            public int Index;
            public readonly List<(Transform t, string mesh)> Parts = new List<(Transform, string)>();
            public RideFrame Frame;
            public Vector3 Own;
            public bool Gone0, Gone1;
            public float Hit = -1f, Since;
            public Vector3 Dinos;
            public readonly bool[] Made = new bool[2];
        }

        readonly RideKit _kit;
        readonly Transform _root;
        readonly List<One> _shown = new List<One>();
        readonly Dictionary<string, Stack<Transform>> _spare = new Dictionary<string, Stack<Transform>>();
        RideRun _run;
        int _next;
        float _time;

        public RideShow(RideKit kit, Transform parent)
        {
            _kit = kit;
            _root = new GameObject("On the way").transform;
            _root.SetParent(parent, false);
            // everything drawn once somewhere it can't be seen? the first of each is made here, so none is made while the ride goes on
            foreach (var n in new[] { "BigBalloon", "Beam", "BeamPosts", "BoardPosts" }) Give(Take(n, 0), n);
            for (int i = 0; i < 4; i++) { var q = new List<Transform>(); for (int k = 0; k < 8; k++) q.Add(Take("Balloon", i)); foreach (var t in q) Give(t, Key("Balloon", i)); }
        }

        static string Key(string mesh, int colour) => mesh == "Balloon" ? mesh + colour : mesh;

        Transform Take(string mesh, int colour)
        {
            string key = Key(mesh, colour);
            if (_spare.TryGetValue(key, out var s) && s.Count > 0) { var t = s.Pop(); t.gameObject.SetActive(true); return t; }
            var m = mesh == "Balloon" ? _kit.Toy(Colours[colour], 0.55f) : mesh == "BigBalloon" ? _kit.Toy(Color.white, 0.55f) : _kit.Toy(Color.white);
            var r = _kit.Put(mesh, m, _root);
            r.gameObject.layer = RideWorld.WayLayer;        // (the picture the ride takes is of the two in the car, no balloon before their faces)
            return r.transform;
        }
        void Give(Transform t, string key)
        {
            t.gameObject.SetActive(false);
            if (!_spare.TryGetValue(key, out var s)) _spare[key] = s = new Stack<Transform>();
            s.Push(t);
        }

        public void Begin(RideRun run)
        {
            foreach (var o in _shown) Away(o);
            _shown.Clear();
            _run = run;
            _next = 0;
        }
        void Away(One o) { foreach (var (t, key) in o.Parts) Give(t, key); o.Parts.Clear(); }

        One Add(RideThing t, int index)
        {
            var o = new One { Thing = t, Index = index, Frame = _run.Course.Track.At(t.S), Since = _time };
            void Part(string mesh, int colour = 0) => o.Parts.Add((Take(mesh, colour), Key(mesh, colour)));
            switch (t.Kind)
            {
                case RideKind.Balloon:
                    Part("Balloon", t.Colour);
                    o.Own = Car(RideRider.Balloon(t.Place), t.Seat);
                    if (_run.Players == 1 && !t.Both) { Part("Balloon", t.Colour); o.Dinos = DinosPlace(t.Place); }
                    break;
                case RideKind.Big:
                    Part("BigBalloon");
                    o.Own = _run.Players == 2 ? new Vector3(0f, RideRider.Floor + 1.52f, RideRider.Back) : new Vector3(-RideRider.Seat, RideRider.Floor + 2.10f, RideRider.Back + 0.05f);
                    break;
                case RideKind.Bar:
                    Part("Beam"); Part("BeamPosts");
                    break;
                default:
                    Part(RideShape.All[t.Shape[0]].Name + "L");
                    Part(_run.Players == 2 ? RideShape.All[t.Shape[1]].Name + "R" : "DinoR");
                    Part("BoardPosts");
                    break;
            }
            _shown.Add(o);
            return o;
        }

        /// <summary>Where Dino's balloon hangs (the car's frame): beside the player's, as far as his arm goes.</summary>
        static Vector3 DinosPlace(Vector2 place)
        {
            int side = place.x < 0f ? -1 : 1;
            var d = DinosWay(place);
            return new Vector3(RideRider.Seat + side * 0.18f + d.x * 0.52f, RideDino.Up + 0.70f + d.y * 0.52f, RideRider.Back + 0.06f);
        }
        /// <summary>Which way his arm goes for it.</summary>
        public static Vector2 DinosWay(Vector2 place) => (place - new Vector2((place.x < 0f ? -1 : 1) * RideRules.Shoulder, 0f)).normalized;
        /// <summary>Balloons Dino has just had (places in the world, colours); whoever draws them clears it.</summary>
        public readonly List<(Vector3 at, int colour)> DinoHad = new List<(Vector3, int)>();

        /// <summary>A place in a rider's own frame, in the car's.</summary>
        static Vector3 Car(Vector3 own, int seat) => own * RideRider.Size + new Vector3(seat == 1 ? RideRider.Seat : -RideRider.Seat, RideRider.Floor, RideRider.Back);

        public Vector3 Place(RideThing t, out Vector3 own)
        {
            foreach (var o in _shown) if (o.Thing == t) { own = o.Own; return o.Frame.Place(o.Own); }
            own = Vector3.up * 1.5f;
            return _run.Course.Track.At(t.S).Place(own);
        }

        /// <summary>A rider has had it, or not.</summary>
        public void Had(RideThing t) { foreach (var o in _shown) if (o.Thing == t) { o.Gone0 = true; o.Parts[0].t.gameObject.SetActive(false); } }
        public void Hit(RideThing t) { foreach (var o in _shown) if (o.Thing == t) o.Hit = _time; }
        /// <summary>That seat's half of a board is gone.</summary>
        public void Broken(RideThing t, int seat)
        {
            foreach (var o in _shown)
                if (o.Thing == t) { if (seat == 0) o.Gone0 = true; else o.Gone1 = true; o.Parts[seat].t.gameObject.SetActive(false); }
        }

        /// <summary>The things of the next seconds are there, what is behind is gone. <paramref name="makes"/>: the seats that make the next board's shape just now.</summary>
        public void Step(float dt, bool makes0, bool makes1)
        {
            _time += dt;
            if (_run == null) return;
            var things = _run.Course.Things;
            float gone = _run.Gone;
            while (_next < things.Count)
            {
                var t = things[_next];
                if (t.At - _run.Clock > Seconds || _run.Course.Track.Wrap(t.S - _run.Course.Track.Stand) - gone > Metres) break;
                Add(t, _next);
                _next++;
            }
            for (int i = _shown.Count - 1; i >= 0; i--)
            {
                var o = _shown[i];
                float ahead = _run.Course.Track.Wrap(o.Thing.S - _run.Course.Track.Stand) - gone;
                if (ahead < -4.6f) { Away(o); _shown.RemoveAt(i); continue; }
                float k = Mathf.Clamp01((_time - o.Since) / 0.45f), come = k >= 1f ? 1f : 1f - Mathf.Exp(-7f * k) * Mathf.Cos(9f * k);
                var turn = Quaternion.LookRotation(o.Frame.Ahead, o.Frame.Up);
                switch (o.Thing.Kind)
                {
                    case RideKind.Balloon:
                    case RideKind.Big:
                    {
                        float w = _time * 1.9f + o.Index * 1.7f, size = come * Mathf.Clamp01((ahead + 3.2f) / 1.4f);
                        var at = o.Frame.Place(o.Own + new Vector3(0.025f * Mathf.Sin(w), 0.03f * Mathf.Sin(w * 0.8f), 0f));
                        o.Parts[0].t.SetPositionAndRotation(at, turn * Quaternion.Euler(4f * Mathf.Sin(w * 0.9f), o.Index * 40f, 5f * Mathf.Sin(w)));
                        o.Parts[0].t.localScale = Vector3.one * Mathf.Max(0.001f, size);
                        if (o.Parts.Count > 1 && !o.Gone1)
                        {
                            var own = o.Frame.Place(o.Dinos + new Vector3(0.025f * Mathf.Sin(w + 2f), 0.03f * Mathf.Sin(w * 0.8f + 1f), 0f));
                            o.Parts[1].t.SetPositionAndRotation(own, turn * Quaternion.Euler(4f * Mathf.Sin(w * 0.9f + 1f), o.Index * 40f + 90f, 5f * Mathf.Sin(w + 1f)));
                            o.Parts[1].t.localScale = Vector3.one * Mathf.Max(0.001f, size);
                            if (ahead < 0.15f) { o.Gone1 = true; o.Parts[1].t.gameObject.SetActive(false); DinoHad.Add((own, o.Thing.Colour)); }
                        }
                        break;
                    }
                    case RideKind.Bar:
                    {
                        float hit = o.Hit < 0f ? 0f : Mathf.Exp(-3f * (_time - o.Hit)) * Mathf.Sin((_time - o.Hit) * 14f);
                        o.Parts[0].t.SetPositionAndRotation(o.Frame.Place(new Vector3(0f, 1.80f + 0.35f * Mathf.Abs(hit), RideRider.Back + 0.5f * hit)), turn * Quaternion.Euler(0f, 0f, 9f * hit));
                        o.Parts[0].t.localScale = new Vector3(1f, 1f, 1f) * come;
                        o.Parts[1].t.SetPositionAndRotation(o.Frame.Place(new Vector3(0f, 0f, RideRider.Back)), turn);
                        o.Parts[1].t.localScale = new Vector3(1f, come, 1f);
                        break;
                    }
                    default:
                    {
                        // through: it drops out of the camera's way
                        float drop = ahead < 0f ? Mathf.Min(1.7f, ahead * ahead * 0.35f) : 0f;
                        for (int p = 0; p < 2; p++)
                        {
                            var t = o.Parts[p].t;
                            t.SetPositionAndRotation(o.Frame.Place(new Vector3(0f, -drop, RideRider.Back)), turn);
                            t.localScale = Vector3.one * come;
                            if (ahead > 0.05f) o.Made[p] = ahead < 60f && Next(o) && (p == 0 ? makes0 : makes1);      // (going by it stays as it was)
                            var r = t.GetComponent<MeshRenderer>();
                            var m = o.Made[p] ? Made : Plain;
                            if (r.sharedMaterial != m) r.sharedMaterial = m;
                        }
                        o.Parts[2].t.SetPositionAndRotation(o.Frame.Place(new Vector3(0f, 0f, RideRider.Back)), turn);
                        o.Parts[2].t.localScale = new Vector3(1f, come, 1f);
                        break;
                    }
                }
            }
        }

        Material _made;
        Material Plain => _kit.Toy(Color.white);
        /// <summary>A board whose shape is being made turns green.</summary>
        Material Made => _made != null ? _made : _made = _kit.Toy(new Color(0.42f, 1.12f, 0.95f));

        bool Next(One o)
        {
            foreach (var q in _shown) if (q.Thing.Kind == RideKind.Board && q.Thing.At > _run.Clock - 0.05 && q.Thing.At < o.Thing.At) return false;
            return true;
        }

        /// <summary>The first thing that is still to come within so many seconds, for a seat (null: none).</summary>
        public static RideThing Coming(RideRun run, int seat, float seconds)
        {
            for (int i = run.From; i < run.Course.Things.Count; i++)
            {
                var t = run.Course.Things[i];
                if (t.At - run.Clock > seconds) return null;
                if (t.At > run.Clock - 0.05 && run.Takes(t, seat) && !run.Done(i, seat)) return t;
            }
            return null;
        }
    }
}
