using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Arcade
{
    /// <summary>Where the game's camera looks from for a booth (or a moment).</summary>
    public struct Shot
    {
        public Vector3 Position, Target;
        public float Fov;

        public Shot(Vector3 position, Vector3 target, float fov)
        {
            Position = position;
            Target = target;
            Fov = fov;
        }

        public static Shot Lerp(Shot a, Shot b, float t) =>
            new Shot(Vector3.Lerp(a.Position, b.Position, t), Vector3.Lerp(a.Target, b.Target, t), Mathf.Lerp(a.Fov, b.Fov, t));
    }

    /// <summary>
    /// How a booth looks in 3D (the rework of 2026-11-22): its rules' state drawn every frame with art/arcade's things at
    /// its stall in the fair, the players' chibis posed from their bodies, its events turned into effects, popups and
    /// sounds. Each booth maps its rules' stage (the players' torso lengths) onto its own machine: the mallets over the
    /// cabinet's holes, the fruit in front of the stall, the basket at the chibi's belly.
    /// </summary>
    public abstract class BoothView : System.IDisposable
    {
        protected readonly ArcadeWorld World;
        protected readonly ArcadeFx Fx;
        protected readonly ArcadeAvatar[] Avatars;
        protected readonly Transform Root;
        public abstract MachineRules Rules { get; }
        public int Booth => (int)Rules.Booth;
        public Vector3 Centre => ArcadeWorld.BoothCentre(Booth);
        protected int Players => Rules.Players;
        protected const float DeckH = ArcadeWorld.DeckH;

        protected BoothView(ArcadeWorld world, ArcadeFx fx, ArcadeAvatar[] avatars, string name)
        {
            World = world;
            Fx = fx;
            Avatars = avatars;
            Root = new GameObject(name).transform;
            Root.SetParent(world.Things, false);
        }

        /// <summary>The booth's camera (it can move: Zogu!'s follows the bird).</summary>
        public abstract Shot Camera { get; }
        public virtual bool ShowsAvatars => true;
        public abstract void Update(StageBody[] bodies, float time, float dt);
        public virtual void OnEvent(ArcadeEvent e) { }

        public virtual void Dispose()
        {
            if (Root != null) Object.Destroy(Root.gameObject);
        }

        protected Transform Make(string mesh, Vector3 at, Quaternion rotation, float scale = 1f) => World.Make(mesh, Root, at, rotation, scale);

        /// <summary>The players' places across the stall (two side by side, one in the middle).</summary>
        protected float SlotX(int p) => Players == 2 ? (p == 0 ? -1f : 1f) * SlotSpread : 0f;
        protected virtual float SlotSpread => 1f;

        public static Color PlayerColour(int p) => p == 0 ? ArcadeFx.Coral : ArcadeFx.Sky;

        protected static StageBody BodyOf(StageBody[] bodies, int p) => bodies != null && p < bodies.Length && bodies[p] != null && bodies[p].Present ? bodies[p] : null;

        protected static void SetActive(Transform t, bool on)
        {
            if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
        }

        protected void Chase(Transform t, float rate)
        {
            if (t == null) return;
            var r = t.GetComponent<Renderer>();
            if (r == null) return;
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetFloat("_ChaseRate", rate);
            block.SetFloat("_ChaseDim", 0.25f);
            r.SetPropertyBlock(block);
        }
    }

    // ------------------------------------------------------------------------------------------------ Godit!

    /// <summary>
    /// The whack-a-mole cabinet at the coral stall: five holes in a row in front of the chibi, a foam mallet in each of its
    /// hands. The hand leads (2026-11-23, the user: "the hammers are not being held correctly"; before, each mallet was
    /// put over the row first and the short arm reached for it and fell short, so the mallets floated off the mittens):
    /// the head wants to be over the row where the player's hand is, as high above the table as the hand is above the
    /// strike line; the arm reaches for the grip a handle's length back from it toward the shoulder (as far as it goes),
    /// and the mallet is put in the mitten from where the hand got to, its handle pointing at that spot, its face turned
    /// down. A strike brings it down onto the table at once (the camera's hand may be past the line already).
    /// </summary>
    public sealed class WhackBooth : BoothView
    {
        const float TableY = 0.8f, CabZ = -0.3f, StrikeTime = 0.2f, MalletScale = 0.72f;
        /// <summary>The mallet (items.py): the grip on its handle from the head's middle, the face from the middle.</summary>
        const float Grip = 0.67f * MalletScale, Face = 0.16f * MalletScale;
        /// <summary>How high the head goes for the hand above the strike line (metres a stage metre), and at most (more
        /// and the raised heads came up in front of the chibi's face).</summary>
        const float LiftScale = 0.6f, MaxLift = 0.17f;
        readonly WhackRules _rules;
        readonly Transform[] _cabinets;
        readonly Transform[,] _moles, _mallets;
        readonly MeshFilter[,] _moleMesh;
        readonly float[,] _dip;
        readonly Mesh _mole, _moleDizzy, _gold, _goldDizzy, _hedgehog;
        float _rate = -1f;
        public override MachineRules Rules => _rules;

        float Spacing => Players == 2 ? 0.26f : 0.32f;
        float K => Spacing / (0.6f * _rules.Spread);
        float CabX(int p) => Centre.x + SlotX(p);

        public WhackBooth(WhackRules rules, ArcadeWorld world, ArcadeFx fx, ArcadeAvatar[] avatars) : base(world, fx, avatars, "Godit!")
        {
            _rules = rules;
            int n = WhackRules.Holes.Length;
            _cabinets = new Transform[Players];
            _moles = new Transform[Players, n];
            _moleMesh = new MeshFilter[Players, n];
            _mallets = new Transform[Players, 2];
            _dip = new float[Players, 2];
            _mole = world.Mesh("Godit_Mole");
            _moleDizzy = world.Mesh("Godit_MoleDizzy");
            _gold = world.Mesh("Godit_MoleGold");
            _goldDizzy = world.Mesh("Godit_MoleGoldDizzy");
            _hedgehog = world.Mesh("Godit_Hedgehog");
            for (int p = 0; p < Players; p++)
            {
                _cabinets[p] = Make(Players == 2 ? "Godit_CabinetSmall" : "Godit_Cabinet", new Vector3(CabX(p), 0f, CabZ), Quaternion.identity);
                for (int h = 0; h < n; h++)
                {
                    _moles[p, h] = Make("Godit_Mole", HolePos(p, h), Quaternion.identity);
                    _moleMesh[p, h] = _moles[p, h].GetComponent<MeshFilter>();
                    SetActive(_moles[p, h], false);
                }
                for (int hand = 0; hand < 2; hand++)
                {
                    _mallets[p, hand] = Make("Godit_Mallet", new Vector3(CabX(p) + (hand == 0 ? -0.3f : 0.3f), TableY + 0.2f, CabZ), Quaternion.identity, MalletScale);
                    _dip[p, hand] = 9f;
                }
                var a = avatars[p];
                a.Front = true;
                a.Home = new Vector3(CabX(p), DeckH, 0.3f);
                a.SideScale = 0.3f;
                a.Place(a.Home);
            }
        }

        /// <summary>From in front, above and a little to the right, so the mallets' handles show (straight on they pointed
        /// at the camera and the mallets read as red cylinders at the fists).</summary>
        public override Shot Camera => Players == 2
            ? new Shot(Centre + new Vector3(0.35f, 3.15f, -3.35f), Centre + new Vector3(0f, 0.95f, 0.15f), 48f)
            : new Shot(Centre + new Vector3(0.6f, 2.8f, -2.4f), Centre + new Vector3(0f, 0.95f, 0.05f), 46f);

        /// <summary>Tests: player <paramref name="p"/>'s mallet in hand <paramref name="hand"/>, and where on it the
        /// mitten should be.</summary>
        public Transform MalletOf(int p, int hand) => _mallets[p, hand];
        public Vector3 GripOf(int p, int hand) => _mallets[p, hand].position + _mallets[p, hand].up * Grip;

        Vector3 HolePos(int p, int h) => new Vector3(CabX(p) + _rules.HoleX(h) * K, TableY, CabZ);

        public override void Update(StageBody[] bodies, float time, float dt)
        {
            float rate = _rules.Frenzy ? 10f : 3f;
            if (rate != _rate)
            {
                _rate = rate;
                for (int p = 0; p < Players; p++) Chase(_cabinets[p], rate);
                World.SetChase(Booth, rate);
            }
            for (int p = 0; p < Players; p++)
            {
                var b = _rules.Boards[p];
                for (int h = 0; h < WhackRules.Holes.Length; h++)
                {
                    WhackRules.Critter critter = null;
                    foreach (var c in b.Critters)
                        if (c.Hole == h) critter = c;
                    var t = _moles[p, h];
                    if (critter == null)
                    {
                        SetActive(t, false);
                        continue;
                    }
                    SetActive(t, true);
                    bool hit = critter.State == WhackRules.State.Hit;
                    var mesh = critter.Kind switch
                    {
                        WhackRules.Kind.Gold => hit ? _goldDizzy : _gold,
                        WhackRules.Kind.Hedgehog => _hedgehog,
                        _ => hit ? _moleDizzy : _mole,
                    };
                    if (mesh != null && _moleMesh[p, h].sharedMesh != mesh) _moleMesh[p, h].sharedMesh = mesh;
                    float k = critter.Out;
                    float squash = hit ? 1f - 0.3f * Mathf.Sin(Mathf.Clamp01(critter.StateTime / 0.18f) * Mathf.PI) : 1f;
                    float wiggle = critter.State == WhackRules.State.Up ? Mathf.Sin(critter.StateTime * 9f) * 7f : 0f;
                    t.localPosition = HolePos(p, h) + Vector3.down * (0.37f * (1f - k));
                    t.localRotation = Quaternion.Euler(0f, 0f, wiggle);
                    t.localScale = new Vector3(1f + (1f - squash) * 0.5f, squash, 1f) * (Players == 2 ? 0.85f : 1f);
                    if (critter.Kind == WhackRules.Kind.Gold && !hit) Fx.Glow(t.position + Vector3.up * 0.12f, 0.22f, new Color(1f, 0.85f, 0.4f, 0.5f));
                }
                var avatar = Avatars[p];
                var body = BodyOf(bodies, p);
                // a step toward where the mallets reach (the outer holes are beyond a chibi's arm from the middle), bowed a
                // little over the cabinet, leaning that way
                float reachX = 0f;
                for (int hand = 0; hand < 2; hand++) reachX += HeadX(p, hand, b.Hands[hand]) * 0.5f;
                avatar.Nudge = Mathf.Lerp(avatar.Nudge, Mathf.Clamp(reachX * 0.55f, -0.3f, 0.3f) * (Players == 2 ? 0.6f : 1f), 1f - Mathf.Exp(-dt / 0.12f));
                avatar.Mirror(body, dt, arms: false);
                avatar.Bow(11f, Mathf.Clamp(-reachX * 20f, -10f, 10f));
                for (int hand = 0; hand < 2; hand++) Mallet(p, hand, b.Hands[hand], avatar, dt);
                if (b.Dazed > 0f) Fx.DizzyStars(avatar.HeadPosition + Vector3.up * 0.42f, 0.25f, time);
            }
        }

        /// <summary>Where along the row the mallet's head wants to be (metres from the cabinet's middle).</summary>
        float HeadX(int p, int hand, WhackRules.HandState s)
        {
            float edge = Players == 2 ? 0.78f : 0.95f;
            return s.Seen ? Mathf.Clamp(s.At.x * K, -edge, edge) : (hand == 0 ? -0.36f : 0.36f) * (Players == 2 ? 0.8f : 1f);
        }

        void Mallet(int p, int hand, WhackRules.HandState s, ArcadeAvatar avatar, float dt)
        {
            int c = avatar.ChibiSide(hand);
            var shoulder = avatar.Chibi.Shoulder(c);
            var side = hand == 0 ? Vector3.left : Vector3.right;
            // where the head wants to be: over the row where the hand is, raised as the hand is raised over the strike line
            // (a hand resting low lays the mallet on the table), brought down on a strike
            float lift = s.Seen ? Mathf.Clamp((s.At.y - WhackRules.TableY) * K * LiftScale, 0f, MaxLift) : 0.03f;
            _dip[p, hand] += dt;
            if (_dip[p, hand] < StrikeTime) lift *= 1f - Mathf.Sin(_dip[p, hand] / StrikeTime * Mathf.PI);
            var target = new Vector3(CabX(p) + HeadX(p, hand, s), TableY + Face + 0.012f + lift, CabZ + lift * 0.3f);
            // the grip a handle's length back toward the shoulder, the wrist a little cocked; as far as the arm reaches
            var want = ((shoulder - target).normalized + Vector3.up * 0.18f).normalized;
            var grip = target + want * Grip;
            float reach = (ArcadeAvatar.UpperArm + ArcadeAvatar.Forearm) * avatar.Root.lossyScale.x * 0.98f;
            var arm = grip - shoulder;
            if (arm.magnitude > reach) grip = shoulder + arm.normalized * reach;
            avatar.Reach(hand, grip, Vector3.down * 0.7f + side * 0.6f + Vector3.forward * 0.3f);
            // the mallet in the mitten: the grip where the hand got to, the handle pointing at the head's spot, the face down
            var held = avatar.Chibi.HandCenter(c);
            var h = held - target;
            h = h.sqrMagnitude > 1e-6f ? h.normalized : want;
            var a = Vector3.down - h * Vector3.Dot(Vector3.down, h);
            a = a.sqrMagnitude > 1e-4f ? a.normalized : Vector3.back;
            _mallets[p, hand].SetPositionAndRotation(held - h * Grip, Quaternion.LookRotation(Vector3.Cross(a, h), h));
        }

        public override void Dispose()
        {
            for (int p = 0; p < Players; p++) Avatars[p].Nudge = 0f;
            base.Dispose();
        }

        public override void OnEvent(ArcadeEvent e)
        {
            int p = e.Player;
            var at = new Vector3(CabX(p) + e.At.x * K, TableY + 0.2f, CabZ - 0.05f);
            if (e.Hand >= 0 && e.Hand < 2) _dip[p, e.Hand] = 0f;
            var avatar = Avatars[p];
            switch (e.Kind)
            {
                case EventKind.Hit:
                case EventKind.Gold:
                    bool gold = e.Kind == EventKind.Gold;
                    Fx.Burst(at, gold ? ArcadeFx.Sun : Color.white, gold ? 18 : 10, 2.2f, 0.09f);
                    Fx.Points(at + Vector3.up * 0.3f, e.Points, gold ? 70f : 54f);
                    if (e.Combo >= 4 && e.Combo % 4 == 0) Fx.Word(at + Vector3.up * 0.55f, "x" + (1 + Mathf.Min(3, e.Combo / 4)), ArcadeFx.Sky, 66f);
                    avatar.Feel(Chibi.Face.Grin, 0.5f);
                    GameAudio.Sfx("arcade_bonk", 0.9f, 1f + 0.04f * Mathf.Min(e.Combo, 8));
                    if (gold) GameAudio.Sfx("kart_star", 0.8f);
                    break;
                case EventKind.Bad:
                    Fx.Burst(at, ArcadeFx.Coral, 12, 2.6f, 0.1f);
                    Fx.Points(at + Vector3.up * 0.3f, e.Points);
                    avatar.Feel(Chibi.Face.Sad, WhackRules.Daze + 0.3f);
                    GameAudio.Sfx("arcade_ouch");
                    break;
                case EventKind.Thunk:
                    Fx.Puff(new Vector3(at.x, TableY + 0.03f, CabZ), new Color(1f, 0.95f, 0.85f, 0.55f), 3, 0.12f);
                    GameAudio.Sfx("sport_thud", 0.35f, 1.3f, 0.1f);
                    break;
                case EventKind.Spawn:
                    GameAudio.Sfx("arcade_pop", 0.3f, e.Variant == (int)WhackRules.Kind.Hedgehog ? 0.8f : 1f, 0.12f);
                    break;
                case EventKind.Frenzy:
                    Fx.ConfettiBurst(Centre + new Vector3(0f, 1.6f, -0.2f), 30, 2.5f);
                    GameAudio.Sfx("kart_final", 0.8f);
                    break;
            }
        }
    }

    // ------------------------------------------------------------------------------------------------ Fruta!

    /// <summary>The fruit stall: fruit tossed up from behind the counter in front of the chibi, the player's hands two
    /// glowing blades; cut fruit falls apart in halves and splashes juice on the board behind.</summary>
    public sealed class SliceBooth : BoothView
    {
        const float PlaneZ = 0.62f, K = 0.55f, ShoulderY = DeckH + 0.795f, AvatarZ = 0.9f, BoardZ = ArcadeWorld.BackZ - 0.23f;
        static readonly string[] Kinds = { "Apple", "Orange", "Melon", "Banana", "Berry", "Pear", "Star", "Bomb" };
        static readonly Color[] JuiceColours =
        {
            new Color(1f, 0.92f, 0.62f), new Color(1f, 0.62f, 0.2f), new Color(1f, 0.28f, 0.34f), new Color(1f, 0.92f, 0.5f),
            new Color(1f, 0.25f, 0.38f), new Color(0.88f, 0.95f, 0.55f), new Color(1f, 0.9f, 0.4f), new Color(0.6f, 0.6f, 0.7f),
        };

        sealed class FruitView
        {
            public Transform Whole, A, B;
            public float Tumble;
        }

        readonly SliceRules _rules;
        readonly Dictionary<int, FruitView> _fruit = new Dictionary<int, FruitView>();
        readonly HashSet<int> _seen = new HashSet<int>();
        readonly List<(Transform t, float born, float scale)> _splats = new List<(Transform, float, float)>();
        readonly List<(Vector3 at, float time)>[] _trails = new List<(Vector3, float)>[4];
        readonly List<Vector3> _points = new List<Vector3>();
        public override MachineRules Rules => _rules;
        protected override float SlotSpread => 1.15f;

        public SliceBooth(SliceRules rules, ArcadeWorld world, ArcadeFx fx, ArcadeAvatar[] avatars) : base(world, fx, avatars, "Fruta!")
        {
            _rules = rules;
            for (int i = 0; i < 4; i++) _trails[i] = new List<(Vector3, float)>();
            for (int p = 0; p < Players; p++)
            {
                var a = avatars[p];
                a.Front = true;
                a.Home = new Vector3(Centre.x + SlotX(p), DeckH, AvatarZ);
                a.SideScale = 0.3f;
                a.Place(a.Home);
            }
        }

        public override Shot Camera => Players == 2
            ? new Shot(Centre + new Vector3(0f, 1.78f, -4.1f), Centre + new Vector3(0f, 1.4f, 0.6f), 48f)
            : new Shot(Centre + new Vector3(0f, 1.7f, -3.3f), Centre + new Vector3(0f, 1.42f, 0.6f), 44f);

        Vector3 W(int p, Vector2 v) => new Vector3(Centre.x + SlotX(p) + v.x * K, ShoulderY + (v.y - 1f) * K, PlaneZ);

        public override void Update(StageBody[] bodies, float time, float dt)
        {
            _seen.Clear();
            for (int p = 0; p < Players; p++)
            {
                foreach (var f in _rules.Boards[p].Fruit)
                {
                    _seen.Add(f.Id);
                    if (!_fruit.TryGetValue(f.Id, out var v))
                    {
                        v = new FruitView { Whole = Make("Fruta_" + Kinds[(int)f.Kind], W(p, f.Pos), Quaternion.identity), Tumble = Random.Range(-90f, 90f) };
                        _fruit[f.Id] = v;
                    }
                    var at = W(p, f.Pos);
                    float size = Players == 2 ? 0.85f : 1f;
                    if (!f.Sliced)
                    {
                        v.Whole.localPosition = at;
                        v.Whole.localRotation = Quaternion.Euler(0f, v.Tumble * Mathf.Sin(time * 0.7f + f.Id), f.Angle);
                        v.Whole.localScale = Vector3.one * size;
                        if (f.Kind == SliceRules.FruitKind.Star) Fx.Glow(at, 0.3f, new Color(1f, 0.85f, 0.4f, 0.5f));
                        if (f.Kind == SliceRules.FruitKind.Bomb)
                            Fx.Glow(at + v.Whole.rotation * new Vector3(0.06f, 0.24f, 0f), 0.07f + 0.03f * Mathf.Sin(time * 40f), new Color(1f, 0.8f, 0.3f));
                        continue;
                    }
                    SetActive(v.Whole, false);
                    if (f.Kind is SliceRules.FruitKind.Bomb or SliceRules.FruitKind.Star) continue;
                    if (v.A == null)
                    {
                        string half = "Fruta_" + Kinds[(int)f.Kind] + "_Half";
                        v.A = Make(half, at, Quaternion.identity);
                        v.B = Make(half, at, Quaternion.identity);
                    }
                    var n = new Vector3(-f.Cut.y, f.Cut.x, 0f);
                    if (n.sqrMagnitude < 1e-6f) n = Vector3.right;
                    n.Normalize();
                    float apart = (0.03f + f.SlicedAge * 0.5f) * K;
                    float spin = f.SlicedAge * 160f;
                    float shrink = Mathf.Clamp01((1.4f - f.SlicedAge) / 0.35f) * size;
                    v.A.localPosition = at + n * apart;
                    v.A.localRotation = Quaternion.AngleAxis(spin, Vector3.forward) * Quaternion.FromToRotation(Vector3.right, n);
                    v.A.localScale = Vector3.one * shrink;
                    v.B.localPosition = at - n * apart;
                    v.B.localRotation = Quaternion.AngleAxis(-spin, Vector3.forward) * Quaternion.FromToRotation(Vector3.right, -n);
                    v.B.localScale = Vector3.one * shrink;
                }
                Hands(p, BodyOf(bodies, p), time, dt);
            }
            // fruit gone from the rules: their objects go too
            List<int> gone = null;
            foreach (var kv in _fruit)
                if (!_seen.Contains(kv.Key)) (gone ??= new List<int>()).Add(kv.Key);
            if (gone != null)
                foreach (int id in gone)
                {
                    var v = _fruit[id];
                    if (v.Whole != null) Object.Destroy(v.Whole.gameObject);
                    if (v.A != null) Object.Destroy(v.A.gameObject);
                    if (v.B != null) Object.Destroy(v.B.gameObject);
                    _fruit.Remove(id);
                }
            for (int i = _splats.Count - 1; i >= 0; i--)
            {
                var (t, born, scale) = _splats[i];
                float age = Time.time - born;
                if (age > 4f)
                {
                    Object.Destroy(t.gameObject);
                    _splats.RemoveAt(i);
                }
                else if (age > 3f) t.localScale = Vector3.one * scale * Mathf.Max(0.01f, 4f - age);
            }
        }

        void Hands(int p, StageBody body, float time, float dt)
        {
            var avatar = Avatars[p];
            avatar.Mirror(body, dt, arms: false);
            for (int hand = 0; hand < 2; hand++)
            {
                var part = hand == 0 ? Part.LeftHand : Part.RightHand;
                var trail = _trails[p * 2 + hand];
                if (body != null && body.Sees(part)) trail.Add((W(p, body[part]), time));
                while (trail.Count > 0 && time - trail[0].time > 0.12f) trail.RemoveAt(0);
                if (body != null && body.Sees(part))
                {
                    var target = W(p, body[part]);
                    var side = hand == 0 ? Vector3.left : Vector3.right;
                    avatar.Reach(hand, target, Vector3.down * 0.5f + side);
                }
                else avatar.Hang(avatar.ChibiSide(hand));
                if (trail.Count < 2) continue;
                float length = 0f;
                for (int i = 1; i < trail.Count; i++) length += Vector3.Distance(trail[i - 1].at, trail[i].at);
                float speed = length / Mathf.Max(0.02f, trail[trail.Count - 1].time - trail[0].time) / K;
                if (speed < SliceRules.SliceSpeed * 0.8f) continue;
                _points.Clear();
                foreach (var (at, _) in trail) _points.Add(at + Vector3.back * 0.05f);
                var colour = Players == 2 ? PlayerColour(p) : new Color(0.7f, 0.95f, 1f);
                Fx.Trail(_points, 0.09f, colour);
                Fx.Trail(_points, 0.03f, Color.white);
                Fx.Glow(_points[_points.Count - 1], 0.16f, colour);
            }
        }

        public override void OnEvent(ArcadeEvent e)
        {
            var at = W(e.Player, e.At);
            switch (e.Kind)
            {
                case EventKind.Slice:
                    var juice = JuiceColours[Mathf.Clamp(e.Variant, 0, JuiceColours.Length - 1)];
                    Fx.Juice(at, juice, new Vector3(e.Direction.x, e.Direction.y, 0f));
                    if (e.Variant == (int)SliceRules.FruitKind.Star) Fx.Burst(at, ArcadeFx.Sun, 16, 2.4f, 0.1f);
                    Fx.Points(at + Vector3.up * 0.25f, e.Points);
                    Splat(at, juice);
                    Avatars[e.Player].Feel(Chibi.Face.Grin, 0.4f);
                    GameAudio.Sfx("arcade_slice", 0.9f, 1f + 0.05f * Mathf.Min(e.Combo, 5));
                    break;
                case EventKind.Combo:
                    Fx.Word(at + Vector3.up * 0.45f, "x" + e.Combo, ArcadeFx.Sky, 84f);
                    Fx.Burst(at, ArcadeFx.Sky, 14, 2.4f, 0.1f);
                    GameAudio.Sfx("kart_trick", 0.8f);
                    break;
                case EventKind.Boom:
                    Fx.Burst(at, new Color(1f, 0.6f, 0.2f), 22, 3.2f, 0.14f);
                    Fx.Puff(at, new Color(0.3f, 0.3f, 0.38f, 0.85f), 9, 0.4f);
                    Fx.Points(at + Vector3.up * 0.3f, e.Points, 64f);
                    Avatars[e.Player].Feel(Chibi.Face.Sad, 1f);
                    GameAudio.Sfx("crash", 0.8f);
                    break;
                case EventKind.Spawn:
                    GameAudio.Sfx("whoosh", 0.16f, 1.2f, 0.15f);
                    break;
            }
        }

        void Splat(Vector3 at, Color juice)
        {
            if (_splats.Count >= 14)
            {
                Object.Destroy(_splats[0].t.gameObject);
                _splats.RemoveAt(0);
            }
            float scale = Random.Range(0.7f, 1.2f);
            var t = Make("Fruta_Splat", new Vector3(at.x + Random.Range(-0.15f, 0.15f), at.y + Random.Range(-0.1f, 0.2f), BoardZ),
                         Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)), scale);
            World.Paint(t.GetComponent<Renderer>(), juice, new Color(0f, 0f, 0f, 0f));
            _splats.Add((t, Time.time, scale));
        }

        public override void Dispose()
        {
            _fruit.Clear();
            base.Dispose();
        }
    }

    // ------------------------------------------------------------------------------------------------ Muri!

    /// <summary>
    /// The hole-in-the-wall show, staged like the TV show (2026-11-23, the user: "make more defined the silhouette"; before,
    /// the chibi faced us with the walls coming from behind it, so the hole hid behind a see-through chibi): the chibi stands
    /// on the platform's edge facing the gate, its back to us and the pool behind it; the walls come down the runway at it
    /// with a hole for each player cut in the shape to make, in plain sight all the way, a crisp dark lip round each hole in
    /// the player's colour (green while the shape is held, gold when it's exact). A wall stops a hand's breadth in front of
    /// the chibi until the camera has seen the shape (the rules' check), then goes on: through, the chibi slips into the
    /// hole's exact shape as it passes and the wall topples into the pool; not through, it shoves the chibi backward into the
    /// pool (it pops back up on the platform).
    /// </summary>
    public sealed class WallBooth : BoothView
    {
        const float AvatarZ = 0.45f, TrackEnd = 15.4f, Height = 2.6f, Thick = 0.24f, Pad = 0.06f;
        /// <summary>Where a wall's middle waits for the verdict (a hand's breadth in front of the chibi's face), and where it
        /// goes on to before it topples (past the platform's edge, over the pool).</summary>
        const float WaitZ = AvatarZ + 0.5f, EdgeZ = -0.42f;
        const float SideScale = 0.6f;

        sealed class WallView
        {
            public Transform Root;
            public Material Material;
            public WallMask Mask = new WallMask();
            public int Id = -1;
            public float Spawn, Arrive, CheckedAt;
            public bool Checked, Splashed;
            /// <summary>Each hole's lip once the shape was judged (gold, green or coral).</summary>
            public readonly Color[] Verdict = new Color[2];
        }

        readonly WallRules _rules;
        readonly WallView[] _walls = new WallView[2];
        readonly Mesh _panel;
        readonly List<WallMask.Capsule> _shape = new List<WallMask.Capsule>();
        readonly float[] _fallAt = { -9f, -9f };
        readonly bool[] _splashed = new bool[2];
        readonly StageBody[] _shown = { new StageBody(), new StageBody() };
        public override MachineRules Rules => _rules;
        protected override float SlotSpread => 1.05f;
        float Width => Players == 2 ? 4.2f : 3.8f;

        public WallBooth(WallRules rules, ArcadeWorld world, ArcadeFx fx, ArcadeAvatar[] avatars) : base(world, fx, avatars, "Muri!")
        {
            _rules = rules;
            _panel = PanelMesh(Width, Height, Thick);
            for (int i = 0; i < _walls.Length; i++) _walls[i] = MakeWall(world);
            for (int p = 0; p < Players; p++)
            {
                var a = avatars[p];
                a.Front = false;
                a.Home = new Vector3(Centre.x + SlotX(p), DeckH, AvatarZ);
                a.SideScale = SideScale;
                a.Held = false;
                a.Place(a.Home);
            }
        }

        WallView MakeWall(ArcadeWorld world)
        {
            var v = new WallView { Root = new GameObject("Wall").transform };
            v.Root.SetParent(Root, false);
            var panel = new GameObject("Panel");
            panel.transform.SetParent(v.Root, false);
            panel.AddComponent<MeshFilter>().sharedMesh = _panel;
            var r = panel.AddComponent<MeshRenderer>();
            v.Material = new Material(world.Kit.wallPanel);
            if (world.Kit.wallBoard != null) v.Material.SetTexture("_BaseMap", world.Kit.wallBoard);

            r.sharedMaterial = v.Material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            world.Make("Muri_Post", v.Root, Vector3.zero, Quaternion.identity).localPosition = new Vector3(-Width / 2f - 0.12f, 0f, 0f);
            world.Make("Muri_Post", v.Root, Vector3.zero, Quaternion.identity).localPosition = new Vector3(Width / 2f + 0.12f, 0f, 0f);
            world.Make(Players == 2 ? "Muri_Beam42" : "Muri_Beam38", v.Root, Vector3.zero, Quaternion.identity).localPosition = new Vector3(0f, Height + 0.13f, 0f);
            v.Root.gameObject.SetActive(false);
            return v;
        }

        /// <summary>A board: x across (-w/2 .. w/2), y up (0 .. h), z through (the front at -t/2, facing the chibi and the
        /// camera). uv0 over the front and back (the hole's field), uv1.x = 1 there, 0 on the edges.</summary>
        static Mesh PanelMesh(float w, float h, float t)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var uv1 = new List<Vector2>();
            var tris = new List<int>();
            void Face(Vector3 o, Vector3 a, Vector3 b, Vector3 normal, bool hole, bool flip)
            {
                int s = v.Count;
                v.Add(o); v.Add(o + a); v.Add(o + a + b); v.Add(o + b);
                for (int k = 0; k < 4; k++) n.Add(normal);
                foreach (var c in new[] { o, o + a, o + a + b, o + b })
                {
                    uv.Add(new Vector2(c.x / w + 0.5f, c.y / h));
                    uv1.Add(new Vector2(hole ? 1f : 0f, 0f));
                }
                if (flip) { tris.Add(s); tris.Add(s + 2); tris.Add(s + 1); tris.Add(s); tris.Add(s + 3); tris.Add(s + 2); }
                else { tris.Add(s); tris.Add(s + 1); tris.Add(s + 2); tris.Add(s); tris.Add(s + 2); tris.Add(s + 3); }
            }
            float x0 = -w / 2f, z0 = -t / 2f;
            Face(new Vector3(x0, 0f, z0), new Vector3(w, 0f, 0f), new Vector3(0f, h, 0f), Vector3.back, true, true);
            Face(new Vector3(x0, 0f, -z0), new Vector3(w, 0f, 0f), new Vector3(0f, h, 0f), Vector3.forward, true, false);
            Face(new Vector3(x0, h, z0), new Vector3(w, 0f, 0f), new Vector3(0f, 0f, t), Vector3.up, false, true);
            Face(new Vector3(x0, 0f, z0), new Vector3(0f, 0f, t), new Vector3(0f, h, 0f), Vector3.left, false, true);
            Face(new Vector3(-x0, 0f, z0), new Vector3(0f, 0f, t), new Vector3(0f, h, 0f), Vector3.right, false, false);
            var mesh = new Mesh { name = "Wall panel" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, uv1);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>From behind the pool, over the chibi's head, down the runway to the gate.</summary>
        public override Shot Camera => Players == 2
            ? new Shot(Centre + new Vector3(0f, 2.75f, -6.3f), Centre + new Vector3(0f, 1.38f, 3.4f), 50f)
            : new Shot(Centre + new Vector3(0f, 2.8f, -5.5f), Centre + new Vector3(0f, 1.32f, 3.4f), 46f);

        public override void Update(StageBody[] bodies, float time, float dt)
        {
            float t = _rules.Time;
            // a new wall: a view of its own with its holes
            foreach (var w in _rules.Walls)
            {
                bool shown = false;
                foreach (var v in _walls)
                    if (v.Id == w.Id) shown = true;
                if (!shown) Begin(w);
            }
            foreach (var v in _walls)
            {
                if (v.Id < 0) continue;
                var rw = Find(v.Id);
                if (rw != null && rw.Checked && !v.Checked)
                {
                    v.Checked = true;
                    v.CheckedAt = t;
                    for (int p = 0; p < Players; p++)
                    {
                        if (!rw.Passed[p]) Knock(p, t);
                        v.Verdict[p] = rw.Perfect[p] ? ArcadeFx.Sun : rw.Passed[p] ? ArcadeFx.Leaf : ArcadeFx.Coral;
                    }
                }
                Animate(v, t, rw);
            }
            for (int p = 0; p < Players; p++)
            {
                var a = Avatars[p];
                Fall(p, a, t);
                a.Mirror(Assisted(p, BodyOf(bodies, p), t), dt);
            }
        }

        WallRules.Wall Find(int id)
        {
            foreach (var w in _rules.Walls)
                if (w.Id == id) return w;
            return null;
        }

        void Begin(WallRules.Wall w)
        {
            WallView v = null;
            foreach (var c in _walls)
                if (c.Id < 0) v = c;
            // (both busy: the older goes)
            v ??= _walls[0].Spawn < _walls[1].Spawn ? _walls[0] : _walls[1];
            v.Id = w.Id;
            v.Spawn = w.Spawn;
            v.Arrive = w.Arrive;
            v.Checked = v.Splashed = false;
            _shape.Clear();
            for (int p = 0; p < Players; p++) Silhouette(w.Poses[p], SlotX(p) + w.Poses[p].Step * SideScale, p, _shape);
            v.Mask.Draw(new Rect(-Width / 2f, 0f, Width, Height), _shape, Players == 2 ? 256 : 224, 144);
            v.Material.SetTexture("_HoleTex", v.Mask.Texture);
            v.Root.gameObject.SetActive(true);
            v.Root.localRotation = Quaternion.identity;
        }

        /// <summary>The chibi making <paramref name="pose"/> (its own proportions, standing on the deck, as the chibi draws
        /// a raised arm: <see cref="ArcadeAvatar.Splay"/>), as capsules in the wall's metres, a little roomy.</summary>
        static void Silhouette(WallPose pose, float x, int owner, List<WallMask.Capsule> into)
        {
            float hipY = pose.Squat ? 0.31f : 0.47f;
            var hips = new Vector2(x, hipY);
            var shoulders = hips + new Vector2(0f, 0.325f);
            var head = shoulders + new Vector2(0f, 0.385f);
            void Add(Vector2 a, Vector2 b, float r) => into.Add(new WallMask.Capsule { A = a, B = b, Radius = r + Pad, Owner = owner });
            Add(head + new Vector2(-0.05f, 0.02f), head + new Vector2(0.05f, 0.02f), 0.33f);
            Add(hips + new Vector2(0f, 0.05f), shoulders + new Vector2(0f, -0.04f), 0.17f);
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0;
                var shoulder = shoulders + new Vector2(left ? -0.168f : 0.168f, 0f);
                var elbow = shoulder + Geo.Limb(left, ArcadeAvatar.Splay(left ? pose.LeftUpper : pose.RightUpper)) * ArcadeAvatar.UpperArm;
                var hand = elbow + Geo.Limb(left, ArcadeAvatar.Splay(left ? pose.LeftFore : pose.RightFore)) * ArcadeAvatar.Forearm;
                Add(shoulder, elbow, 0.075f);
                Add(elbow, hand, 0.068f);
                Add(hand, hand, 0.085f);
                var hip = hips + new Vector2(left ? -0.09f : 0.09f, 0f);
                float thigh = pose.Squat ? 55f : left ? pose.LeftThigh : pose.RightThigh;
                var knee = hip + Geo.Limb(left, pose.Legs || pose.Squat ? thigh : 4f) * 0.17f;
                var foot = knee + Geo.Limb(left, pose.Squat ? 8f : pose.Legs ? thigh : 2f) * 0.2f;
                Add(hip, knee, 0.08f);
                Add(knee, foot, 0.075f);
                Add(foot, foot + new Vector2(0f, -0.03f), 0.09f);
            }
        }

        void Animate(WallView v, float t, WallRules.Wall rw)
        {
            float z, y = 0f, pitch = 0f;
            if (!v.Checked)
            {
                // down the runway, easing in to wait a hand's breadth in front of the chibi
                float a = Mathf.Clamp01((t - v.Spawn) / Mathf.Max(0.01f, v.Arrive - v.Spawn));
                z = Mathf.Lerp(TrackEnd, WaitZ, 1f - (1f - a) * (1f - a) * (1f - 0.6f * a));
                // rising out of the runway at the gate
                y = -Height * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - v.Spawn) / 0.45f)));
            }
            else
            {
                float after = t - v.CheckedAt;
                // on through the chibi (or shoving it), over the platform's edge, toppling into the pool
                const float through = 0.36f, topple = 0.42f;
                if (after < through) z = Mathf.Lerp(WaitZ, EdgeZ, after / through * (after / through));
                else
                {
                    z = EdgeZ;
                    float k = Mathf.Clamp01((after - through) / topple);
                    pitch = -95f * k * k;
                    if (k >= 1f && !v.Splashed)
                    {
                        v.Splashed = true;
                        Fx.Splash(new Vector3(Centre.x, 0f, -1.6f), 56, Width / 3.4f);
                        GameAudio.Sfx("arcade_splash", 0.9f);
                    }
                    if (after > through + topple + 0.3f) y = -1.6f * (after - through - topple - 0.3f);
                }
                if (after > through + topple + 1.1f)
                {
                    v.Id = -1;
                    v.Root.gameObject.SetActive(false);
                    return;
                }
            }
            // the wall turns about its bottom edge nearest the camera when it topples (toward the camera, into the pool)
            var pivot = new Vector3(Centre.x, DeckH, z - Thick / 2f);
            v.Root.localPosition = pivot + Quaternion.Euler(pitch, 0f, 0f) * new Vector3(0f, y, Thick / 2f);
            v.Root.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            // each hole's lip: the player's colour, green while the shape is held, gold when exact (or as it went)
            for (int p = 0; p < 2; p++)
            {
                Color c;
                if (p >= Players) c = Color.clear;
                else if (v.Checked) c = v.Verdict[p];
                else
                {
                    float m = _rules.Boards[p].MatchNow;
                    c = m >= 0.999f ? ArcadeFx.Sun : m >= WallRules.PassAt ? ArcadeFx.Leaf : Players == 2 ? PlayerColour(p) : LipColour;
                }
                v.Material.SetColor(p == 0 ? "_RimColor" : "_RimColor2", c);
            }
        }

        static readonly Color LipColour = new Color(0.24f, 0.16f, 0.5f);

        /// <summary>The body the chibi mirrors: the player's, drawn into the shape of the hole as a wall it fits goes past
        /// (the chibi is the hole's shape exactly, so nothing of it pokes through the wall), and a little toward it while
        /// the shape is held as the wall comes.</summary>
        StageBody Assisted(int p, StageBody body, float t)
        {
            if (body == null) return null;
            WallPose pose = null;
            float k = 0f;
            var coming = _rules.Coming;
            if (coming != null)
            {
                pose = coming.Poses[p];
                if (_rules.Boards[p].MatchNow >= WallRules.PassAt) k = 0.6f * Mathf.SmoothStep(0f, 1f, (t - (coming.Arrive - 0.5f)) / 0.45f);
            }
            foreach (var v in _walls)
            {
                if (v.Id < 0 || !v.Checked) continue;
                var rw = Find(v.Id);
                if (rw == null || !rw.Passed[p]) continue;
                float after = t - v.CheckedAt;
                float through = after < 0.45f ? 1f : 1f - Mathf.Clamp01((after - 0.45f) / 0.3f);
                if (through > k)
                {
                    k = through;
                    pose = rw.Poses[p];
                }
            }
            if (pose == null || k <= 0.001f) return body;
            var shown = _shown[p];
            Shape(body, pose, k, shown);
            return shown;
        }

        /// <summary><paramref name="body"/> drawn <paramref name="k"/> of the way into <paramref name="pose"/> (its arms by
        /// their angles at the player's own bone lengths, the hips where the hole is, a squat, the legs apart). The hips go
        /// to the hole's middle even for a shape without a side step: the rules don't ask where a player stands for those,
        /// and a chibi left where its player stood had the wall go through it (seen on the box, 2026-11-23).</summary>
        static void Shape(StageBody body, WallPose pose, float k, StageBody into)
        {
            into.CopyFrom(body);
            var hips = body.Hips;
            var want = new Vector2(pose.Step, pose.Squat ? Mathf.Min(hips.y, -0.45f) : Mathf.Max(hips.y, -0.05f));
            var move = (want - hips) * k;
            for (int i = 0; i < StageBody.PartCount; i++) into.At[i] = body.At[i] + move;
            void Arm(Part s, Part e, Part h, bool left, float upper, float fore)
            {
                float lu = Mathf.Max(0.3f, (body[e] - body[s]).magnitude), lf = Mathf.Max(0.3f, (body[h] - body[e]).magnitude);
                var elbow = into[s] + Geo.Limb(left, upper) * lu;
                var hand = elbow + Geo.Limb(left, fore) * lf;
                into[e] = Vector2.Lerp(into[e], elbow, k);
                into[h] = Vector2.Lerp(into[h], hand, k);
                if (k > 0.5f) into.Seen[(int)s] = into.Seen[(int)e] = into.Seen[(int)h] = 1f;
            }
            Arm(Part.LeftShoulder, Part.LeftElbow, Part.LeftHand, true, pose.LeftUpper, pose.LeftFore);
            Arm(Part.RightShoulder, Part.RightElbow, Part.RightHand, false, pose.RightUpper, pose.RightFore);
            if (pose.Legs && !pose.Squat)
            {
                into[Part.LeftKnee] = Vector2.Lerp(into[Part.LeftKnee], into[Part.LeftHip] + Geo.Limb(true, pose.LeftThigh) * 0.92f, k);
                into[Part.RightKnee] = Vector2.Lerp(into[Part.RightKnee], into[Part.RightHip] + Geo.Limb(false, pose.RightThigh) * 0.92f, k);
                if (k > 0.5f) into.Seen[(int)Part.LeftKnee] = into.Seen[(int)Part.RightKnee] = 1f;
            }
        }

        void Knock(int p, float t)
        {
            _fallAt[p] = t;
            _splashed[p] = false;
            var a = Avatars[p];
            a.Held = true;
            a.Feel(Chibi.Face.Sad, 2f);
            GameAudio.Sfx("arcade_bonk", 1f, 0.8f);
        }

        /// <summary>A chibi the wall shoves: it flies backward off the platform, tumbling, into the pool, splashes, and pops
        /// back up on the platform a moment later.</summary>
        void Fall(int p, ArcadeAvatar a, float t)
        {
            if (!a.Held) return;
            float s = t - _fallAt[p];
            var from = a.Home;
            var to = new Vector3(a.Home.x, -0.35f, -1.45f);
            if (s < 0.6f)
            {
                float k = s / 0.6f;
                var at = Vector3.Lerp(from, to, k) + Vector3.up * (0.85f * 4f * k * (1f - k));
                // backward: its head goes over toward the pool (the camera)
                a.Root.SetPositionAndRotation(at, Quaternion.Euler(-300f * k, a.Front ? 180f : 0f, 0f));
            }
            else if (s < 1.6f)
            {
                if (!_splashed[p])
                {
                    _splashed[p] = true;
                    Fx.Splash(new Vector3(a.Home.x, 0f, -1.5f), 46, 1f);
                    GameAudio.Sfx("arcade_splash", 1f, 1.05f);
                }
                a.Root.SetPositionAndRotation(to + Vector3.down * 0.9f, Quaternion.Euler(0f, a.Front ? 180f : 0f, 0f));
            }
            else
            {
                a.Held = false;
                Fx.Puff(a.Home + Vector3.up * 0.6f, new Color(0.85f, 0.95f, 1f, 0.8f), 8, 0.35f);
                GameAudio.Sfx("arcade_pop", 0.7f);
            }
        }

        public override void OnEvent(ArcadeEvent e)
        {
            var a = Avatars[e.Player];
            var chest = a.Root.position + Vector3.up * 0.9f;
            switch (e.Kind)
            {
                case EventKind.Spawn:
                    GameAudio.Sfx("arcade_wall", 0.8f);
                    break;
                case EventKind.Pass:
                case EventKind.Perfect:
                    bool perfect = e.Kind == EventKind.Perfect;
                    // over the wall's top (it stands between the camera and the chibi as it goes past)
                    var over = new Vector3(a.Root.position.x, DeckH + Height + 0.55f, AvatarZ);
                    Fx.ConfettiBurst(over, perfect ? 40 : 22, 3f);
                    Fx.Points(over + Vector3.up * 0.2f, e.Points, perfect ? 80f : 64f);
                    Fx.Word(over + Vector3.up * 0.6f, perfect ? ArcadeStrings.Perfect : ArcadeStrings.Through, perfect ? ArcadeFx.Sun : ArcadeFx.Leaf, 70f);
                    a.Feel(Chibi.Face.Happy, 1f);
                    GameAudio.Sfx(perfect ? "kart_trick" : "kart_star", 0.9f);
                    break;
                case EventKind.Fail:
                    Fx.Burst(chest, Color.white, 10, 2f, 0.1f);
                    break;
            }
        }

        public override void Dispose()
        {
            foreach (var v in _walls)
            {
                v.Mask.Dispose();
                if (v.Material != null) Object.Destroy(v.Material);
            }
            if (_panel != null) Object.Destroy(_panel);
            for (int p = 0; p < Players; p++)
            {
                Avatars[p].Held = false;
                Avatars[p].Front = true;
            }
            base.Dispose();
        }
    }

    // ------------------------------------------------------------------------------------------------ Kap!

    /// <summary>The sweet shop: sweets and bombs fall from a candy-floss cloud, the chibi catches them in the basket at
    /// its belly by stepping side to side; balloons float by at head height to pop with a hand.</summary>
    public sealed class CatchBooth : BoothView
    {
        const float AvatarZ = 0.55f, RimY = DeckH + 0.62f, Kx = 0.5f, Ky = 0.75f;
        readonly CatchRules _rules;
        readonly Dictionary<int, Transform> _items = new Dictionary<int, Transform>();
        readonly HashSet<int> _seen = new HashSet<int>();
        readonly Transform[] _baskets;
        readonly List<Transform>[] _pile;
        readonly float[] _shake = new float[2];
        public override MachineRules Rules => _rules;
        protected override float SlotSpread => 1.15f;
        float ItemZ => AvatarZ - 0.32f;

        public CatchBooth(CatchRules rules, ArcadeWorld world, ArcadeFx fx, ArcadeAvatar[] avatars) : base(world, fx, avatars, "Kap!")
        {
            _rules = rules;
            _baskets = new Transform[Players];
            _pile = new List<Transform>[Players];
            for (int p = 0; p < Players; p++)
            {
                var a = avatars[p];
                a.Front = true;
                a.Home = new Vector3(Centre.x + SlotX(p), DeckH, AvatarZ);
                a.SideScale = Kx;
                a.Place(a.Home);
                _baskets[p] = Make("Kap_Basket", a.Home + new Vector3(0f, 0.62f, -0.32f), Quaternion.identity, Players == 2 ? 0.85f : 1f);
                _pile[p] = new List<Transform>();
                for (int k = 0; k < 6; k++)
                {
                    var c = World.Make("Kap_Candy" + (k % 4), _baskets[p], Vector3.zero, Quaternion.identity, 0.7f);
                    c.localPosition = new Vector3((k % 3 - 1) * 0.12f, -0.05f + (k / 3) * 0.06f, (k % 2) * 0.05f);
                    c.localRotation = Quaternion.Euler(0f, k * 47f, (k * 31) % 40 - 20f);
                    SetActive(c, false);
                    _pile[p].Add(c);
                }
                Make("Kap_Cloud", new Vector3(Centre.x + SlotX(p), 2.72f, ItemZ + 0.08f), Quaternion.identity, Players == 2 ? 1.05f : 1.3f);
            }
        }

        public override Shot Camera => Players == 2
            ? new Shot(Centre + new Vector3(0f, 1.95f, -4.6f), Centre + new Vector3(0f, 1.6f, 0.4f), 50f)
            : new Shot(Centre + new Vector3(0f, 1.85f, -3.9f), Centre + new Vector3(0f, 1.62f, 0.4f), 48f);

        Vector3 W(int p, Vector2 v) => new Vector3(Centre.x + SlotX(p) + v.x * Kx, RimY + (v.y - CatchRules.RimY) * Ky, ItemZ);

        static string MeshOf(CatchRules.Item it) => it.Kind switch
        {
            CatchRules.ItemKind.Candy => "Kap_Candy" + (it.Variant % 4),
            CatchRules.ItemKind.Lollipop => "Kap_Lollipop",
            CatchRules.ItemKind.Floss => "Kap_Floss",
            CatchRules.ItemKind.Star => "Item_Star",
            CatchRules.ItemKind.Bomb => "Item_Bomb",
            _ => "Item_Balloon" + (it.Variant % 4),
        };

        public override void Update(StageBody[] bodies, float time, float dt)
        {
            _seen.Clear();
            for (int p = 0; p < Players; p++)
            {
                var b = _rules.Boards[p];
                var a = Avatars[p];
                a.Mirror(BodyOf(bodies, p), dt);
                _shake[p] = Mathf.Max(0f, _shake[p] - dt);
                var basket = _baskets[p];
                float shake = _shake[p] > 0f ? Mathf.Sin(time * 55f) * 0.04f : 0f;
                basket.position = a.Root.position + new Vector3(shake, 0.62f, -0.32f);
                basket.rotation = Quaternion.Euler(0f, 0f, shake * 120f);
                for (int k = 0; k < _pile[p].Count; k++) SetActive(_pile[p][k], k < Mathf.Min(6, b.Caught));
                foreach (var it in b.Items)
                {
                    _seen.Add(it.Id);
                    if (!_items.TryGetValue(it.Id, out var t))
                    {
                        t = Make(MeshOf(it), W(p, it.Pos), Quaternion.identity);
                        _items[it.Id] = t;
                    }
                    var at = W(p, it.Pos);
                    float scale = (Players == 2 ? 0.85f : 1f) * (it.Kind == CatchRules.ItemKind.Balloon ? 1.6f : 1.25f);
                    if (it.Done)
                    {
                        if (it.Caught && it.Kind != CatchRules.ItemKind.Balloon && it.Kind != CatchRules.ItemKind.Bomb)
                            at = Vector3.Lerp(at, basket.position + Vector3.up * 0.05f, Mathf.Clamp01(it.DoneAge / 0.15f));
                        float k = Mathf.Clamp01(1f - it.DoneAge / 0.25f);
                        if (it.Kind == CatchRules.ItemKind.Balloon && it.Caught) k = 0f;
                        scale *= k;
                    }
                    SetActive(t, scale > 0.01f);
                    t.localPosition = at;
                    t.localRotation = Quaternion.Euler(0f, Mathf.Sin(it.Phase * 1.3f) * 40f, Mathf.Sin(it.Phase * 2.5f) * 20f);
                    t.localScale = Vector3.one * scale;
                    if (it.Kind == CatchRules.ItemKind.Star && !it.Done) Fx.Glow(at, 0.32f, new Color(1f, 0.85f, 0.4f, 0.55f));
                    // its shadow on the deck: where it comes down (darker as it gets near)
                    if (!it.Done && it.Kind != CatchRules.ItemKind.Balloon)
                    {
                        float h = Mathf.Max(0f, at.y - DeckH);
                        Fx.Shadow(new Vector3(at.x, DeckH, AvatarZ - 0.12f), 0.1f * scale, Mathf.Lerp(0.45f, 0.1f, Mathf.Clamp01(h / 2.6f)));
                    }
                }
            }
            List<int> gone = null;
            foreach (var kv in _items)
                if (!_seen.Contains(kv.Key)) (gone ??= new List<int>()).Add(kv.Key);
            if (gone != null)
                foreach (int id in gone)
                {
                    Object.Destroy(_items[id].gameObject);
                    _items.Remove(id);
                }
        }

        public override void OnEvent(ArcadeEvent e)
        {
            var at = W(e.Player, e.At);
            switch (e.Kind)
            {
                case EventKind.Catch:
                    Fx.Burst(_baskets[e.Player].position + Vector3.up * 0.15f, ArcadeFx.Sun, 5, 1.4f, 0.07f);
                    Fx.Points(_baskets[e.Player].position + Vector3.up * 0.45f, e.Points);
                    if (e.Combo > 0 && e.Combo % 6 == 0)
                        Fx.Word(_baskets[e.Player].position + Vector3.up * 0.8f, "x" + (1 + Mathf.Min(2, e.Combo / 6)), ArcadeFx.Sky, 64f);
                    GameAudio.Sfx("egg_" + Mathf.Clamp(e.Combo - 1, 0, 49) % 8, 0.8f, 1f, 0f);
                    break;
                case EventKind.Boom:
                    _shake[e.Player] = CatchRules.Shake;
                    Fx.Burst(at, new Color(1f, 0.6f, 0.2f), 16, 2.6f, 0.12f);
                    Fx.Puff(at, new Color(0.3f, 0.3f, 0.38f, 0.85f), 7, 0.3f);
                    Fx.Points(at + Vector3.up * 0.35f, e.Points, 64f);
                    Avatars[e.Player].Feel(Chibi.Face.Sad, 1f);
                    GameAudio.Sfx("crash", 0.8f);
                    break;
                case EventKind.Pop:
                    Fx.ConfettiBurst(at, 26, 2.6f);
                    Fx.Points(at + Vector3.up * 0.3f, e.Points, 72f);
                    Avatars[e.Player].Feel(Chibi.Face.Grin, 0.6f);
                    GameAudio.Sfx("arcade_pop");
                    break;
            }
        }

        public override void Dispose()
        {
            _items.Clear();
            base.Dispose();
        }
    }

    // ------------------------------------------------------------------------------------------------ Zogu!

    /// <summary>The flight over the fair at night: the players' birds in the sky; the stars (gold, or each player's own in
    /// their colour), balloons and rings; the fair's obstacles (striped poles rising from below, hot-air balloons, gates of
    /// both: 2026-11-23, instead of storm clouds), wobbling when a bird bumps into them; the fair passing below (art/arcade's
    /// strips, tiled as the camera goes).</summary>
    public sealed class FlapBooth : BoothView
    {
        static readonly Vector3 Origin = new Vector3(0f, 0f, 400f);
        const float U = 8f, H = 8f, Ahead = 0.54f;
        readonly FlapRules _rules;
        readonly Transform[] _birds, _wingsL, _wingsR;
        readonly Dictionary<int, Transform> _things = new Dictionary<int, Transform>();
        readonly Dictionary<int, float> _wobble = new Dictionary<int, float>();
        readonly HashSet<int> _seen = new HashSet<int>();
        readonly (Transform[] copies, float tile, float z)[] _strips;
        public override MachineRules Rules => _rules;
        public override bool ShowsAvatars => false;

        public FlapBooth(FlapRules rules, ArcadeWorld world, ArcadeFx fx, ArcadeAvatar[] avatars) : base(world, fx, avatars, "Zogu!")
        {
            _rules = rules;
            _birds = new Transform[Players];
            _wingsL = new Transform[Players];
            _wingsR = new Transform[Players];
            for (int p = 0; p < Players; p++)
            {
                _birds[p] = Make("Zogu_Bird" + p, Origin, Quaternion.identity, 2.1f);
                _wingsL[p] = World.Make($"Zogu_Wing{p}L", _birds[p], Vector3.zero, Quaternion.identity);
                _wingsR[p] = World.Make($"Zogu_Wing{p}R", _birds[p], Vector3.zero, Quaternion.identity);
                _wingsL[p].localPosition = new Vector3(0.0f, 0.06f, -0.16f);
                _wingsR[p].localPosition = new Vector3(0.0f, 0.06f, 0.16f);
            }
            // (no clouds: anything soft in the bird's sky read as something in its way)
            _strips = new[]
            {
                (Copies("Zogu_Fair", 3), 40f, 0f),
                (Copies("Zogu_Hills", 3), 120f, 0f),
            };
        }

        Transform[] Copies(string mesh, int n)
        {
            var t = new Transform[n];
            for (int i = 0; i < n; i++) t[i] = Make(mesh, Origin, Quaternion.identity);
            return t;
        }

        float CamX => (_rules.Distance + Ahead) * U;

        public override Shot Camera => new Shot(new Vector3(CamX, 4.1f, Origin.z - 13f), new Vector3(CamX, 3.85f, Origin.z), 40f);

        Vector3 Sky(float x, float y) => new Vector3(x * U, Origin.y + y * H, Origin.z);

        static string MeshOf(FlapRules.Thing th) => th.Kind switch
        {
            FlapRules.ThingKind.Star => th.Owner == 0 ? "Item_StarCoral" : th.Owner == 1 ? "Item_StarSky" : "Item_Star",
            FlapRules.ThingKind.Balloon => "Item_Balloon" + (th.Variant % 4),
            FlapRules.ThingKind.Ring => "Zogu_Ring",
            FlapRules.ThingKind.Pole => "Zogu_Pole",
            _ => "Zogu_HotAir" + (th.Variant % 3),
        };

        public override void Update(StageBody[] bodies, float time, float dt)
        {
            float cam = CamX;
            foreach (var (copies, tile, z) in _strips)
            {
                float start = Mathf.Floor(cam / tile) * tile - tile;
                for (int i = 0; i < copies.Length; i++) copies[i].localPosition = new Vector3(start + i * tile, Origin.y, Origin.z + z);
            }
            _seen.Clear();
            foreach (var th in _rules.Things)
            {
                _seen.Add(th.Id);
                if (!_things.TryGetValue(th.Id, out var t))
                {
                    t = Make(MeshOf(th), Sky(th.X, th.Y), Quaternion.identity);
                    _things[th.Id] = t;
                }
                var at = Sky(th.X, th.Y);
                float fade = th.Done ? Mathf.Clamp01(1f - th.DoneAge / 0.25f) : 1f;
                _wobble.TryGetValue(th.Id, out float wob);
                if (wob > 0f) _wobble[th.Id] = Mathf.Max(0f, wob - dt);
                float shake = wob > 0f ? Mathf.Sin(wob * 38f) * wob * 9f : 0f;
                switch (th.Kind)
                {
                    case FlapRules.ThingKind.Star:
                        t.localPosition = at;
                        t.localRotation = Quaternion.Euler(0f, Mathf.Sin(time * 2.2f + th.X * 7f) * 28f, Mathf.Sin(time * 3f + th.X * 9f) * 12f);
                        t.localScale = Vector3.one * 3.2f * (th.Done ? 0f : 1f);
                        if (!th.Done)
                            Fx.Glow(at, 0.7f, th.Owner < 0 ? new Color(1f, 0.85f, 0.4f, 0.45f) : WithAlpha(PlayerColour(th.Owner), 0.45f));
                        break;
                    case FlapRules.ThingKind.Balloon:
                        t.localPosition = at + Vector3.up * (Mathf.Sin(th.Phase * 2f) * 0.1f);
                        t.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(th.Phase) * 8f);
                        t.localScale = Vector3.one * 4f * (th.Done ? 0f : 1f);
                        break;
                    case FlapRules.ThingKind.Ring:
                        t.localPosition = at;
                        t.localRotation = Quaternion.Euler(0f, 42f, 0f);
                        t.localScale = Vector3.one * 1.15f * (th.Done ? 1f + (1f - fade) * 0.4f : 1f) * Mathf.Max(0.01f, fade);
                        if (th.Done) Fx.Glow(at, 1.4f, new Color(1f, 0.8f, 0.3f, 0.5f * fade));
                        break;
                    case FlapRules.ThingKind.Pole:
                        // its pivot at the top: it rises from below the picture; a bump sets it swaying from its foot
                        t.localPosition = Sky(th.X, th.Top);
                        t.localRotation = Quaternion.Euler(0f, 0f, shake * 0.5f);
                        break;
                    default:
                        // a hot-air balloon swaying gently on its own, rocking when bumped
                        t.localPosition = at;
                        t.localRotation = Quaternion.Euler(0f, th.Phase * 6f, Mathf.Sin(th.Phase * 0.7f) * 2.5f + shake);
                        break;
                }
            }
            List<int> gone = null;
            foreach (var kv in _things)
                if (!_seen.Contains(kv.Key)) (gone ??= new List<int>()).Add(kv.Key);
            if (gone != null)
                foreach (int id in gone)
                {
                    Object.Destroy(_things[id].gameObject);
                    _things.Remove(id);
                    _wobble.Remove(id);
                }
            for (int p = 0; p < Players; p++)
            {
                var bird = _rules.Birds[p];
                var t = _birds[p];
                t.localPosition = Sky(_rules.BirdAt(p), bird.Y);
                float angle = bird.Stunned > 0f ? bird.Stunned * 900f : bird.Tilt;
                t.localRotation = Quaternion.Euler(0f, 0f, angle);
                float fa = bird.FlapAge;
                // the wings: down quickly on a flap, back up, gliding level between
                float wing = fa < 0.1f ? Mathf.Lerp(55f, -45f, fa / 0.1f) : fa < 0.32f ? Mathf.Lerp(-45f, 50f, (fa - 0.1f) / 0.22f)
                    : bird.Vy > 0.05f ? 40f : 10f + Mathf.Sin(time * 6f) * 6f;
                _wingsL[p].localRotation = Quaternion.Euler(wing, 0f, 0f);
                _wingsR[p].localRotation = Quaternion.Euler(-wing, 0f, 0f);
                if (bird.Stunned > 0f) Fx.DizzyStars(t.position + Vector3.up * 0.7f, 0.4f, time);
                // a halo in its player's colour (two birds: whose is whose)
                if (Players == 2) Fx.Glow(t.position + Vector3.back * 0.3f, 0.9f, WithAlpha(PlayerColour(p), 0.22f));
            }
        }

        static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }

        public override void OnEvent(ArcadeEvent e)
        {
            var at = Sky(e.At.x, e.At.y);
            switch (e.Kind)
            {
                case EventKind.Flap:
                    Fx.Puff(at + new Vector3(-0.5f, -0.3f, 0f), new Color(1f, 1f, 1f, 0.45f), 2, 0.35f);
                    GameAudio.Sfx("arcade_flap", 0.7f, 1f, 0.1f);
                    break;
                case EventKind.Star:
                    Fx.Burst(at, e.Points > FlapRules.StarPoints ? ArcadeFx.Sun : Color.white, 8, 3f, 0.25f);
                    Fx.Points(at + Vector3.up * 0.8f, e.Points, 48f);
                    if (e.Combo > 0 && e.Combo % FlapRules.ChainStep == 0 && e.Combo <= FlapRules.ChainStep * 3)
                        Fx.Word(at + Vector3.up * 1.6f, "x" + (1 + e.Combo / FlapRules.ChainStep), ArcadeFx.Sky, 60f);
                    GameAudio.Sfx("kart_star", 0.7f, 1f + 0.03f * Mathf.Min(e.Combo % 10, 8));
                    break;
                case EventKind.Pop:
                    Fx.ConfettiBurst(at, 24, 4f);
                    Fx.Points(at + Vector3.up * 0.8f, e.Points, 56f);
                    GameAudio.Sfx("arcade_pop");
                    break;
                case EventKind.Ring:
                    Fx.Burst(at, ArcadeFx.Sun, 18, 4f, 0.3f);
                    Fx.Points(at + Vector3.up * 1f, e.Points, 64f);
                    GameAudio.Sfx("kart_trick", 0.8f);
                    break;
                case EventKind.Bump:
                    _wobble[e.Item] = 0.6f;
                    Fx.Burst(at + Vector3.right * 0.4f, Color.white, 10, 3f, 0.22f);
                    Fx.Puff(at, new Color(1f, 1f, 1f, 0.6f), 5, 0.5f);
                    Fx.Points(at + Vector3.up * 0.9f, e.Points, 52f);
                    GameAudio.Sfx("kart_bump");
                    GameAudio.Sfx("arcade_ouch", 0.6f, 1.2f);
                    break;
                case EventKind.Touch:
                    Fx.Puff(at, new Color(1f, 1f, 1f, 0.55f), 4, 0.4f);
                    Fx.Burst(at, Color.white, 6, 2.5f, 0.18f);
                    GameAudio.Sfx("arcade_bonk", 0.5f, 1.3f);
                    break;
            }
        }

        public override void Dispose()
        {
            _things.Clear();
            _wobble.Clear();
            base.Dispose();
        }
    }

    // ------------------------------------------------------------------------------------------------ Koshi!

    /// <summary>The basketball machines at the orange stall, seen from behind the chibi: a ball in its hands, the hoop at
    /// the end of the lane (sliding side to side later), the ball flown where the shot was aimed and landing as the rules
    /// say: through the net, off the rim, or short.</summary>
    public sealed class HoopBooth : BoothView
    {
        const float RimY = DeckH + 1.95f, RimZ = 2.33f, Slide = 0.3f, AvatarZ = -0.42f, Apex = 0.85f;

        sealed class BallView
        {
            public Transform T;
            public Vector3 From, To;
            public HoopRules.Outcome Outcome;
            public float Thrown, Arrive, Side;
            public bool Fire, Sounded, Scored;
            public readonly List<Vector3> Trail = new List<Vector3>();
        }

        readonly HoopRules _rules;
        readonly Transform[] _machines, _hoops, _held;
        readonly Dictionary<int, BallView> _balls = new Dictionary<int, BallView>();
        readonly HashSet<int> _seen = new HashSet<int>();
        readonly float[] _rate = { -1f, -1f };
        public override MachineRules Rules => _rules;
        protected override float SlotSpread => 0.82f;

        float MachineX(int p) => Centre.x + SlotX(p);

        public HoopBooth(HoopRules rules, ArcadeWorld world, ArcadeFx fx, ArcadeAvatar[] avatars) : base(world, fx, avatars, "Koshi!")
        {
            _rules = rules;
            _machines = new Transform[Players];
            _hoops = new Transform[Players];
            _held = new Transform[Players];
            for (int p = 0; p < Players; p++)
            {
                _machines[p] = Make("Koshi_Machine", new Vector3(MachineX(p), DeckH, 0.05f), Quaternion.identity);
                _hoops[p] = Make("Koshi_Hoop", new Vector3(MachineX(p), RimY, RimZ), Quaternion.identity);
                _held[p] = Make("Koshi_Ball", Vector3.zero, Quaternion.identity);
                var a = avatars[p];
                a.Front = false;
                // one player stands a little left of the lane's middle (the camera looks past their right shoulder)
                a.Home = new Vector3(MachineX(p) - (Players == 1 ? 0.15f : 0f), 0f, AvatarZ);
                a.SideScale = 0.2f;
                a.Place(a.Home);
            }
        }

        /// <summary>From behind and above, over the chibi's right shoulder (straight behind, its big head hid the lane).</summary>
        public override Shot Camera => Players == 2
            ? new Shot(Centre + new Vector3(0f, 3.35f, -4.9f), Centre + new Vector3(0f, 1.75f, 2.3f), 50f)
            : new Shot(Centre + new Vector3(1.15f, 2.95f, -4.7f), Centre + new Vector3(-0.2f, 1.8f, 2.3f), 40f);

        Vector3 Rim(int p, float time) => new Vector3(MachineX(p) + _rules.HoopX(time) * Slide, RimY, RimZ);

        public override void Update(StageBody[] bodies, float time, float dt)
        {
            float now = _rules.Time;
            _seen.Clear();
            for (int p = 0; p < Players; p++)
            {
                var b = _rules.Boards[p];
                float rate = b.Fire ? 10f : 3f;
                if (rate != _rate[p])
                {
                    _rate[p] = rate;
                    Chase(_machines[p], rate);
                }
                _hoops[p].localPosition = Rim(p, now);
                var a = Avatars[p];
                a.Mirror(BodyOf(bodies, p), dt);
                // the ball in the hands while it's ready
                bool ready = now >= b.ReadyAt;
                SetActive(_held[p], ready && !_rules.Finished);
                var hands = (a.Chibi.HandCenter(0) + a.Chibi.HandCenter(1)) * 0.5f;
                _held[p].position = hands + Vector3.up * 0.08f + Vector3.forward * 0.05f;
                _held[p].rotation = Quaternion.Euler(0f, time * 40f, 0f);
                if (b.Fire && ready) Fx.Glow(_held[p].position, 0.25f, new Color(1f, 0.5f, 0.15f, 0.7f));
                // the aim marker on the backboard
                if (ready && BodyOf(bodies, p) != null)
                    Fx.Glow(new Vector3(MachineX(p) + b.Detector.AimNow * Slide, RimY + 0.28f, RimZ + 0.28f), 0.075f, new Color(1f, 0.95f, 0.6f, 0.8f));
                foreach (var ball in b.Balls)
                {
                    _seen.Add(ball.Id);
                    if (!_balls.TryGetValue(ball.Id, out var v))
                    {
                        v = new BallView
                        {
                            T = Make("Koshi_Ball", _held[p].position, Quaternion.identity), From = _held[p].position, Thrown = ball.Thrown,
                            Arrive = ball.Arrive, Outcome = _rules.Predict(ball), Fire = ball.OnFire,
                        };
                        var rim = Rim(p, ball.Arrive);
                        v.Side = Mathf.Sign(ball.Aim - _rules.HoopX(ball.Arrive));
                        if (v.Side == 0f) v.Side = 1f;
                        v.To = v.Outcome switch
                        {
                            HoopRules.Outcome.Swish or HoopRules.Outcome.Clean => rim + new Vector3(0f, 0.03f, 0f),
                            HoopRules.Outcome.Air => new Vector3(MachineX(p) + ball.Aim * Slide, RimY - 0.35f, RimZ - 0.45f),
                            _ => rim + new Vector3(v.Side * 0.17f, 0.06f, 0f),
                        };
                        _balls[ball.Id] = v;
                    }
                    Fly(p, v, now, dt);
                }
            }
            List<int> gone = null;
            foreach (var kv in _balls)
                if (!_seen.Contains(kv.Key)) (gone ??= new List<int>()).Add(kv.Key);
            if (gone != null)
                foreach (int id in gone)
                {
                    Object.Destroy(_balls[id].T.gameObject);
                    _balls.Remove(id);
                }
        }

        void Fly(int p, BallView v, float now, float dt)
        {
            var t = v.T;
            float flight = Mathf.Max(0.05f, v.Arrive - v.Thrown);
            float s = now - v.Arrive;
            Vector3 at;
            if (s < 0f)
            {
                float k = Mathf.Clamp01((now - v.Thrown) / flight);
                at = Vector3.Lerp(v.From, v.To, k) + Vector3.up * (Apex * 4f * k * (1f - k));
            }
            else
            {
                var rim = v.To;
                switch (v.Outcome)
                {
                    case HoopRules.Outcome.Swish:
                    case HoopRules.Outcome.Clean:
                        at = Drop(p, rim, s);
                        break;
                    case HoopRules.Outcome.RimIn:
                        if (s < 0.28f)
                        {
                            float k = s / 0.28f;
                            at = Vector3.Lerp(rim, rim - new Vector3(v.Side * 0.17f, 0f, 0f), k) + Vector3.up * (0.18f * 4f * k * (1f - k));
                        }
                        else at = Drop(p, rim - new Vector3(v.Side * 0.17f, 0.03f, 0f), s - 0.28f);
                        break;
                    case HoopRules.Outcome.RimOut:
                        at = rim + new Vector3(v.Side * 1.1f * s, 1.3f * s - 4.5f * s * s, -0.6f * s);
                        if (at.y < DeckH + 1.05f) at = Roll(p, at, s);
                        break;
                    default:
                        at = v.To + new Vector3(0f, -3.5f * s * s, -0.4f * s);
                        if (at.y < DeckH + 1.05f) at = Roll(p, at, s);
                        break;
                }
                if (!v.Sounded)
                {
                    v.Sounded = true;
                    if (v.Outcome == HoopRules.Outcome.Swish) GameAudio.Sfx("sport_net", 0.9f, 1.15f);
                    else if (v.Outcome != HoopRules.Outcome.Air) GameAudio.Sfx("arcade_rim", 0.8f, v.Outcome == HoopRules.Outcome.Clean ? 1.2f : 1f);
                }
            }
            t.position = at;
            t.rotation = Quaternion.Euler((now - v.Thrown) * 520f, 0f, 0f);
            if (v.Fire)
            {
                v.Trail.Add(at);
                if (v.Trail.Count > 9) v.Trail.RemoveAt(0);
                Fx.Trail(v.Trail, 0.1f, new Color(1f, 0.45f, 0.1f, 0.8f));
                Fx.Glow(at, 0.22f, new Color(1f, 0.55f, 0.15f, 0.7f));
            }
        }

        /// <summary>A ball through the net: down through it, onto the lane, rolling back.</summary>
        Vector3 Drop(int p, Vector3 rim, float s)
        {
            var at = rim + Vector3.down * (0.9f * s + 4f * s * s);
            return at.y < DeckH + 1.12f ? Roll(p, new Vector3(rim.x, DeckH + 1.12f, rim.z), s) : at;
        }

        /// <summary>On the lane, rolling back down to the player.</summary>
        Vector3 Roll(int p, Vector3 from, float s)
        {
            float k = Mathf.Clamp01((s - 0.35f) / 0.9f);
            var to = new Vector3(MachineX(p), DeckH + 0.98f, 0.45f);
            return Vector3.Lerp(new Vector3(from.x, DeckH + 1.12f, Mathf.Min(from.z, RimZ)), to, k * k);
        }

        public override void OnEvent(ArcadeEvent e)
        {
            int p = e.Player;
            var rim = Rim(p, _rules.Time);
            var a = Avatars[p];
            switch (e.Kind)
            {
                case EventKind.Shot:
                    GameAudio.Sfx("whoosh", 0.35f, 1.1f, 0.1f);
                    break;
                case EventKind.Basket:
                    bool swish = e.Variant == 0;
                    Fx.Burst(rim + Vector3.down * 0.15f, swish ? ArcadeFx.Sun : Color.white, swish ? 16 : 10, 2f, 0.09f);
                    // beside the hoop (over it the popups hid the hoop and the ball going in)
                    Fx.Points(rim + new Vector3(-0.75f, 0.2f, 0f), e.Points, swish ? 70f : 58f);
                    if (swish) Fx.Word(rim + new Vector3(-0.75f, 0.55f, 0f), ArcadeStrings.Swish, ArcadeFx.Sun, 64f, 0.9f);
                    a.Feel(Chibi.Face.Grin, 0.6f);
                    break;
                case EventKind.Miss:
                    a.Feel(Chibi.Face.Sad, 0.5f);
                    break;
                case EventKind.Fire:
                    Fx.Burst(a.Root.position + Vector3.up * 1.3f, ArcadeFx.Orange, 20, 2.6f, 0.12f);
                    Fx.Word(rim + Vector3.up * 0.9f, ArcadeStrings.OnFire, ArcadeFx.Orange, 80f, 1.3f);
                    GameAudio.Sfx("kart_boost", 0.9f);
                    break;
                case EventKind.FireOut:
                    Fx.Puff(rim, new Color(0.4f, 0.4f, 0.45f, 0.7f), 5, 0.25f);
                    break;
                case EventKind.Stage:
                    Fx.ConfettiBurst(Centre + new Vector3(0f, 2.6f, 2.0f), 30, 2.5f);
                    GameAudio.Sfx(e.Variant == 2 ? "kart_final" : "milestone", 0.8f);
                    break;
            }
        }

        public override void Dispose()
        {
            _balls.Clear();
            base.Dispose();
        }
    }
}
