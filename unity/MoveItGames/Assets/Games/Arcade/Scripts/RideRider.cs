using MoveIt.Games.Volley;
using UnityEngine;

namespace MoveIt.Games.Arcade
{
    /// <summary>What somebody in the car does just now, in torso lengths as the rules have it; <see cref="Free"/>: how much their hands are their own (0: they hold on to the bar).</summary>
    public struct RiderDoes
    {
        public Vector2 HandL, HandR, ElbowL, ElbowR;
        public bool Bent;           // (the elbows are known: a shape)
        public float Free, Down, Lean;
    }

    /// <summary>
    /// One of the two in the car: Volejboll!'s figure, standing in it. The figure thinks it stands on flat ground at the world's middle; it is posed there and then carried into the car, whichever
    /// way that hangs. Hands go to the balloon they get, arms into the very shape of a board as it goes by.
    /// </summary>
    public sealed class RideRider
    {
        public const float Size = 1.04f, Floor = 0.29f, Seat = 0.76f, Back = -0.42f;       // (Back: art/ride/kit.py)
        /// <summary>A torso length of the rules on the figure (m, before <see cref="Size"/>).</summary>
        public const float Torso = VolleyFigure.ShoulderOut / RideRules.Shoulder;
        const float Whole = VolleyFigure.Upper + VolleyFigure.Fore;

        public readonly VolleyFigure Figure;
        readonly Transform _holder;
        readonly Vector3[] _hand = new Vector3[2], _pole = new Vector3[2];
        float _down, _glad, _oh, _shape, _lean, _nod;
        int _shapeIs;
        readonly float[] _pull = { 0f, 0f };
        readonly Vector3[] _pullTo = new Vector3[2];
        bool _began;

        public RideRider(RideKit kit, PlayerLook who, Transform parent)
        {
            _holder = new GameObject("Rider " + who.Name).transform;
            _holder.SetParent(parent, false);
            Figure = new VolleyFigure(kit.Folks, who, _holder);
            var shade = Figure.Root.Find("Shade");
            if (shade != null) shade.gameObject.SetActive(false);       // (no ground under them)
        }

        public void Destroy() { Figure.Destroy(); Object.Destroy(_holder.gameObject); }
        public bool Visible { get => _holder.gameObject.activeSelf; set { if (_holder.gameObject.activeSelf != value) _holder.gameObject.SetActive(value); } }

        /// <summary>A hand's place (torso lengths from between the shoulders) in the figure's own frame.</summary>
        public static Vector3 Own(Vector2 hand, int side, float reach = 1.16f)
        {
            float scale = Whole / reach;
            var shoulder = new Vector2(side * VolleyFigure.ShoulderOut, 0f);
            var d = new Vector2(hand.x - side * RideRules.Shoulder, hand.y) * scale;
            float r = d.magnitude;
            if (r > Whole) { d *= Whole / r; r = Whole; }
            float ahead = Mathf.Sqrt(Mathf.Max(0f, Whole * Whole * 0.86f - r * r)) * Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(-0.36f, -0.20f, d.y));
            return new Vector3(shoulder.x + d.x, VolleyFigure.ShoulderUp + d.y, 0.02f + ahead * 0.9f);
        }

        /// <summary>Where a balloon hangs for its rider (their own frame): a hand held out there just touches it.</summary>
        public static Vector3 Balloon(Vector2 place)
        {
            int side = place.x < 0f ? -1 : 1;
            var d = (place - new Vector2(side * RideRules.Shoulder, 0f)).normalized;
            const float far = 0.60f;
            return new Vector3(side * VolleyFigure.ShoulderOut + d.x * far, VolleyFigure.ShoulderUp + d.y * far, 0.02f);
        }

        /// <summary>A hand has it: it goes there for a moment.</summary>
        public void Touch(int side, Vector3 own) { int i = side < 0 ? 0 : 1; _pull[i] = 1f; _pullTo[i] = own; }
        public void Glad(float seconds) { _glad = Mathf.Max(_glad, seconds); _oh = 0f; }
        public void Oh(float seconds) { _oh = seconds; _glad = 0f; }
        /// <summary>The board goes by and they make its shape: exactly it.</summary>
        public void Shape(int shape) { _shapeIs = shape; _shape = 1f; }

        /// <summary><paramref name="sway"/>: how the way throws them (x aside, y up; m/s², about); <paramref name="mirrored"/>: seen from in front, as in a mirror.</summary>
        public void Pose(in RiderDoes d, Vector2 sway, float dt, bool mirrored = false)
        {
            _glad -= dt; _oh -= dt;
            _shape = Mathf.MoveTowards(_shape, 0f, dt * 4f);
            float follow = _began ? 1f - Mathf.Exp(-26f * dt) : 1f;
            _began = true;
            _down = Mathf.Lerp(_down, Mathf.Clamp(d.Down, 0f, 0.95f), 1f - Mathf.Exp(-24f * dt));
            _lean = Mathf.Lerp(_lean, Mathf.Clamp(sway.x * 1.1f, -16f, 16f) + Mathf.Clamp(d.Lean * (mirrored ? -40f : 40f), -18f, 18f), 1f - Mathf.Exp(-5f * dt));
            _nod = Mathf.Lerp(_nod, Mathf.Clamp(-sway.y * 0.7f, -9f, 9f), 1f - Mathf.Exp(-6f * dt));
            var p = PlayerPose.Standing(Vector3.zero, 0f);
            float low = Mathf.InverseLerp(0.05f, 0.42f, _down);
            p.Crouch = 0.30f * low;
            p.Torso = new Vector3(4f + 26f * low + _nod, 0f, _lean);
            p.Head = new Vector3(-6f * low - _nod * 0.5f, 0f, -_lean * 0.4f);
            p.Apart = 0.03f;
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1, from = mirrored ? -side : side;
                Vector2 hand = from < 0 ? d.HandL : d.HandR, elbow = from < 0 ? d.ElbowL : d.ElbowR;
                if (mirrored) { hand.x = -hand.x; elbow.x = -elbow.x; }
                var hold = new Vector3(side * 0.20f, 0.70f, 0.30f);
                var want = Vector3.Lerp(hold, Own(hand, side), d.Free);
                Vector3 pole = new Vector3(side * 0.8f, -0.7f, -0.5f);
                if (d.Bent)
                {
                    var e = new Vector2(elbow.x - side * RideRules.Shoulder, elbow.y);
                    pole = Vector3.Lerp(pole, new Vector3(e.x, e.y, 0f).normalized, d.Free);
                }
                if (_shape > 0f)
                {
                    var s = RideShape.All[_shapeIs];
                    float a = (side < 0 ? s.UpperL : s.UpperR) * Mathf.Deg2Rad, b = (side < 0 ? s.LowerL : s.LowerR) * Mathf.Deg2Rad, k = Mathf.Clamp01(_shape * 2f);
                    var up = new Vector3(side * Mathf.Cos(a), Mathf.Sin(a), 0.02f);
                    var exact = new Vector3(side * VolleyFigure.ShoulderOut, VolleyFigure.ShoulderUp, 0f) + up * VolleyFigure.Upper + new Vector3(side * Mathf.Cos(b), Mathf.Sin(b), 0.02f) * VolleyFigure.Fore;
                    want = Vector3.Lerp(want, exact, k);
                    pole = Vector3.Slerp(pole, s.Straight ? new Vector3(0f, -1f, -0.3f) : up, k);
                }
                if (_pull[i] > 0f)
                {
                    want = Vector3.Lerp(want, _pullTo[i], Mathf.Clamp01(_pull[i] * 1.6f));
                    _pull[i] = Mathf.MoveTowards(_pull[i], 0f, dt * 7f);
                }
                _hand[i] = d.Free > 0.95f && _shape <= 0f && _pull[i] <= 0f ? want : Vector3.Lerp(_hand[i], want, follow);
                _pole[i] = Vector3.Slerp(_pole[i], pole, follow);
                var shoulder = new Vector3(side * VolleyFigure.ShoulderOut, VolleyFigure.ShoulderUp, 0f);
                var way = (_hand[i] - shoulder).normalized;
                // (a duck takes the shoulders along: the hands go with them)
                var at = _hand[i] + new Vector3(0f, -p.Crouch - 0.10f * low, 0.18f * low);
                if (i == 0) { p.HandL = at; p.ElbowL = _pole[i]; p.FingerL = way; p.PalmL = new Vector3(0.2f, -0.25f, 1f); }
                else { p.HandR = at; p.ElbowR = _pole[i]; p.FingerR = way; p.PalmR = new Vector3(-0.2f, -0.25f, 1f); }
            }
            _holder.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            _holder.localScale = Vector3.one;
            Figure.Set(p, dt);
            Figure.Feel(_oh > 0f ? Look.Strain : _glad > 0f ? Look.Glad : Look.Look);
        }

        /// <summary>Into the car: <paramref name="at"/> under their feet.</summary>
        public void Carry(Vector3 at, Quaternion turn)
        {
            _holder.SetPositionAndRotation(at, turn);
            _holder.localScale = Vector3.one * Size;
        }
        public Vector3 Head => Figure.HeadAt;
    }

    /// <summary>Dino, who keeps the other seat warm until somebody takes it. He does what is to be done a moment before it is time: that's the whole how-to.</summary>
    public sealed class RideDino
    {
        public const float Size = 0.70f, Up = 0.37f;
        readonly Transform _root, _upperL, _upperR, _handL, _handR;
        readonly Transform[] _tail = new Transform[5];
        readonly Animator _animator;
        readonly Transform[] _eyes = new Transform[2];
        string _state = "";
        float _low, _liftL, _liftR, _blink, _hop, _hopGo;

        public RideDino(RideKit kit, Transform parent)
        {
            var go = Object.Instantiate(kit.dino, parent, false);
            go.name = "Dino";
            _root = go.transform;
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.sharedMaterial = kit.dinoSkin;
                r.localBounds = new Bounds(Vector3.zero, Vector3.one * 6f);
                VolleyKit.Plain(r);
            }
            _animator = go.GetComponent<Animator>();
            if (_animator == null) _animator = go.AddComponent<Animator>();
            _animator.runtimeAnimatorController = kit.dinoMoves;
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                switch (t.name)
                {
                    case "UpperArm.L": _upperL = t; break;
                    case "UpperArm.R": _upperR = t; break;
                    case "Hand.L": _handL = t; break;
                    case "Hand.R": _handR = t; break;
                    case "Eye.L": _eyes[0] = t; break;
                    case "Eye.R": _eyes[1] = t; break;
                    default: if (t.name.Length == 5 && t.name.StartsWith("Tail") && t.name[4] is >= '1' and <= '5') _tail[t.name[4] - '1'] = t; break;
                }
            Play("Idle");
        }

        public void Destroy() => Object.Destroy(_root.gameObject);
        public bool Visible { get => _root.gameObject.activeSelf; set { if (_root.gameObject.activeSelf != value) { _root.gameObject.SetActive(value); _state = ""; if (value) Play("Idle"); } } }
        public void Play(string state, float fade = 0.2f)
        {
            if (_state == state || !Visible) return;
            _state = state;
            _animator.CrossFadeInFixedTime(state, fade, 0, 0f);
        }
        public void Hop() { if (_hop < 0.02f) _hopGo = 1.7f; }
        public Transform Root => _root;

        /// <summary>After the animator. The arms' ways as seen from behind him (x right, y up); nothing: his own.</summary>
        public void Pose(Vector3 at, Quaternion turn, Vector2? left, Vector2? right, float down, Vector2 sway, float dt)
        {
            if (!Visible) return;
            float k = 1f - Mathf.Exp(-14f * dt);
            _low = Mathf.Lerp(_low, down, 1f - Mathf.Exp(-18f * dt));
            _hopGo -= 9f * dt;
            _hop = Mathf.Max(0f, _hop + _hopGo * dt);
            if (_hop <= 0f && _hopGo < 0f) _hopGo = 0f;
            float tall = 1f - 0.34f * _low, wide = 1f / Mathf.Sqrt(tall);
            _root.SetPositionAndRotation(at + turn * new Vector3(0f, _hop, 0f), turn * Quaternion.Euler(8f * _low, 0f, -Mathf.Clamp(sway.x, -12f, 12f)));
            _root.localScale = new Vector3(wide, tall, wide) * Size;
            _liftL = Mathf.Lerp(_liftL, left.HasValue ? 1f : 0f, k);
            _liftR = Mathf.Lerp(_liftR, right.HasValue ? 1f : 0f, k);
            if (left.HasValue) _wayL = Vector2.Lerp(_wayL, left.Value, k);
            if (right.HasValue) _wayR = Vector2.Lerp(_wayR, right.Value, k);
            // his tail lies curled up in the car
            var up = turn * Vector3.up;
            for (int i = 0; i < 5; i++) if (_tail[i] != null) _tail[i].rotation = Quaternion.AngleAxis(i == 0 ? 22f : 40f, up) * _tail[i].rotation;
            Aim(_upperL, _handL, _wayL, _liftL, turn);
            Aim(_upperR, _handR, _wayR, _liftR, turn);
            _blink -= dt;
            if (_blink < 0f) _blink = Random.Range(1.8f, 4.6f);
            if (_blink < 0.12f) foreach (var e in _eyes) if (e != null && e.localScale.x > 0.5f) e.localScale = new Vector3(e.localScale.x, e.localScale.y * 0.08f, e.localScale.z);
        }
        Vector2 _wayL = new Vector2(-0.6f, 0.8f), _wayR = new Vector2(0.6f, 0.8f);

        static void Aim(Transform upper, Transform hand, Vector2 way, float much, Quaternion turn)
        {
            if (upper == null || hand == null || much < 0.01f) return;
            var now = hand.position - upper.position;
            var want = turn * new Vector3(way.x, way.y, 0.25f);
            upper.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(now, want), much) * upper.rotation;
        }
    }
}
