using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Boxing
{
    /// <summary>
    /// The trainings on the screen (2026-12-07): the coach (the referee's chibi, <see cref="RefereeView.FollowCoach"/>)
    /// in front of the see-through hero, and what each drill needs, all from art/boxing's kit (Boxing.fbx) coloured by
    /// region with Tundu/Athlete:
    /// <list type="bullet">
    /// <item><b>dodging</b>: the coach winds up (a ball in his hand, a bowling ball in both), lets go and the ball flies at
    /// where the hero's head was, its path bowed by the level's spin (a ping-pong ball wobbles); dodged it flies on past and
    /// bounces away on the canvas, a hit bounces off the head;</item>
    /// <item><b>the mitts</b>: he holds the pattern up where each punch lands (a straight's in front at head height, a
    /// hook's beside the head turned in, an uppercut's low turned down), the open ones' targets toward the hero, a closed one
    /// turned away; a free hand rests at his side; a punched mitt jumps back;</item>
    /// <item><b>the sandbag</b>: hung on a rope where the opponent stands, swinging by every punch (a pendulum from the rope's
    /// top), flying off when the whistle goes, the coach watching beside it, clapping at the end.</item>
    /// </list>
    /// Everything follows the drill's rules (<see cref="Follow"/>) and its events (<see cref="Event"/>).
    /// </summary>
    public sealed class TrainingView : MonoBehaviour
    {
        BoxingArt _art;
        BoxingFx _fx;
        RefereeView _coach;
        MaterialPropertyBlock _block;
        DrillKind _kind;
        float _time;

        // the balls (a pool)
        sealed class BallView
        {
            public Transform T;
            public MeshRenderer R;
            public MeshFilter F;
            public int Index = -1;
            public Vector3 From, Pos, Vel, SpinAxis;
            public float Spin, Gone;
            public bool Free, Released, Bounced;
        }

        readonly List<BallView> _balls = new List<BallView>();
        readonly Vector4[][] _ballTables = new Vector4[5][];

        // the mitts
        readonly Transform[] _mitts = new Transform[2];
        readonly Vector3[] _mittPos = new Vector3[2];
        readonly Quaternion[] _mittRot = new Quaternion[2];
        readonly float[] _mittPop = new float[2];
        readonly bool[] _mittHeld = new bool[2];
        MittCall _shown;

        // the sandbag: a pendulum from the rope's top
        Transform _bag, _rope;
        Vector2 _swing, _swingVel;   // x: side to side (round z), y: to and fro (round x), radians
        float _squash;
        bool _flying;
        Vector3 _flyPos, _flyVel, _flySpin;
        Quaternion _flyRot;
        float _flyTime;

        // where things are (world: the stage's frame, the world at the origin)
        const float Ring = BoxingWorld.RingHeight;
        /// <summary>The coach's places: throwing (dodging), holding the mitts, beside the bag.</summary>
        public static readonly Vector3 ThrowSpot = new Vector3(0.35f, Ring, 1.45f), MittSpot = new Vector3(0f, Ring, 0.27f),
                                       BagSpot = new Vector3(1.05f, Ring, 0.5f);
        /// <summary>The bag's rope hangs from here; the bag's middle hangs <see cref="BagDrop"/> below it, its bottom
        /// <see cref="BagBottom"/> above the canvas.</summary>
        public static readonly Vector3 BagPivot = new Vector3(0f, 4.4f, 0.3f);
        const float BagBottom = 0.3f, BagLength = 1.06f, ChainTop = 1.65f;
        static float BagDrop => BagPivot.y - (Ring + BagBottom + BagLength * 0.5f);

        static readonly Color Sun = new Color(1f, 0.79f, 0.24f), Coral = new Color(1f, 0.35f, 0.31f), Leaf = new Color(0.44f, 0.84f, 0.42f),
                              Sky = new Color(0.19f, 0.78f, 0.96f);

        public static TrainingView Create(Transform parent, BoxingArt art, BoxingFx fx, RefereeView coach)
        {
            var go = new GameObject("Training");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<TrainingView>();
            v._art = art;
            v._fx = fx;
            v._coach = coach;
            v._block = new MaterialPropertyBlock();
            v._ballTables[(int)BallKind.PingPong] = BoxingLooks.Table((19, "#FF9A40", 0.6f), (20, "#FFFFFF", 0.4f));
            v._ballTables[(int)BallKind.Tennis] = BoxingLooks.Table((19, "#D7F24A", 0.05f), (20, "#FFFFFF", 0.2f));
            v._ballTables[(int)BallKind.Baseball] = BoxingLooks.Table((19, "#FBF7EE", 0.15f), (20, "#E8403A", 0.2f));
            v._ballTables[(int)BallKind.Golf] = BoxingLooks.Table((19, "#FFFFFF", 0.5f), (20, "#D3D7E3", 0.3f));
            v._ballTables[(int)BallKind.Bowling] = BoxingLooks.Table((19, "#5A3FD0", 0.95f), (20, "#FFC93C", 0.7f), (21, "#1E1A2C", 0.2f));
            var mittTable = BoxingLooks.Table((BoxingLooks.Glove, "#E8403A", 0.45f), (BoxingLooks.GloveCuff, "#2A2D3E", 0.25f),
                                              (BoxingLooks.GloveTrim, "#F4F2F8", 0.3f), (1, "#E8403A", 0.5f), (2, "#F4F2F8", 0.4f));
            for (int s = 0; s < 2; s++)
            {
                v._mitts[s] = v.Part(s == 0 ? "Mitt L" : "Mitt R", art.mitt, mittTable).transform;
                v._mittRot[s] = Quaternion.identity;
            }
            var bagTable = BoxingLooks.Table((19, "#E8403A", 0.35f), (20, "#22202E", 0.3f), (12, "#B9BDCC", 0.8f), (21, "#3A3346", 0.2f));
            v._bag = v.Part("Sandbag", art.bag, bagTable).transform;
            // the rope from the chain's top to the pivot: a thin dark box
            v._rope = v.Part("Rope", Rope(), bagTable).transform;
            v.gameObject.SetActive(false);
            return v;
        }

        MeshRenderer Part(string name, Mesh mesh, Vector4[] table)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _art.athlete;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            _block.Clear();
            _block.SetVectorArray("_Regions", table);
            r.SetPropertyBlock(_block);
            return r;
        }

        /// <summary>The rope above the chain: a thin square column a metre long (scaled to length), the region "dark".</summary>
        static Mesh Rope()
        {
            var m = new Mesh { name = "Rope" };
            const float w = 0.012f;
            var v = new List<Vector3>();
            var uv1 = new List<Vector2>();
            var t = new List<int>();
            var corners = new[] { new Vector2(-w, -w), new Vector2(w, -w), new Vector2(w, w), new Vector2(-w, w) };
            for (int k = 0; k < 4; k++)
            {
                var a = corners[k];
                var b = corners[(k + 1) % 4];
                int i = v.Count;
                v.Add(new Vector3(a.x, 0f, a.y));
                v.Add(new Vector3(b.x, 0f, b.y));
                v.Add(new Vector3(b.x, 1f, b.y));
                v.Add(new Vector3(a.x, 1f, a.y));
                for (int q = 0; q < 4; q++) uv1.Add(new Vector2(21f, 0.8f));
                t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            m.SetVertices(v);
            m.SetUVs(1, uv1);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ a drill starts and ends

        /// <summary>A new drill: its props in place, the rest hidden.</summary>
        public void Begin(Drill d)
        {
            _kind = d.Kind;
            gameObject.SetActive(true);
            foreach (var b in _balls) Hide(b);
            for (int s = 0; s < 2; s++)
            {
                _mitts[s].gameObject.SetActive(_kind == DrillKind.Mitts);
                _mittPop[s] = 0f;
                _mittPos[s] = MittSpot + new Vector3(s == 0 ? 0.22f : -0.22f, 0.5f, -0.1f);
            }
            _shown = null;
            _bag.gameObject.SetActive(_kind == DrillKind.Bag);
            _rope.gameObject.SetActive(_kind == DrillKind.Bag);
            _swing = _swingVel = Vector2.zero;
            _flying = false;
            _squash = 0f;
            PlaceBag();
        }

        public void End()
        {
            gameObject.SetActive(false);
        }

        /// <summary>Where the coach stands for <paramref name="kind"/>.</summary>
        public static Vector3 CoachSpot(DrillKind kind) => kind switch
        {
            DrillKind.Dodge => ThrowSpot,
            DrillKind.Mitts => MittSpot,
            _ => BagSpot,
        };

        /// <summary>Where a punch lands on the bag (world): its front at chest height.</summary>
        public Vector3 BagFront(float side = 0f) =>
            _bag != null ? _bag.position + _bag.up * (BagLength * 0.5f) - Vector3.forward * 0.24f + Vector3.right * side * 0.08f : Vector3.zero;

        public Vector3 MittPosition(int i) => _mitts[Mathf.Clamp(i, 0, 1)].position;

        // ------------------------------------------------------------------ every frame

        /// <summary>Everything where the rules say, the coach posed. <paramref name="head"/> = the hero's head where it stands
        /// (world): balls fly at it plus their aim, the mitts are held round it.</summary>
        public void Follow(Drill d, Vector3 head, bool over, float dt, bool poseCoach = true)
        {
            _time += dt;
            _poseCoach = poseCoach;
            switch (d)
            {
                case DodgeDrill dodge: Dodging(dodge, head, over, dt); break;
                case MittsDrill mitts: Mitts(mitts, head, over, dt); break;
                case BagDrill bag: Bag(bag, head, over, dt); break;
            }
        }

        // ------------------------------------------------------------------ dodging

        void Dodging(DodgeDrill d, Vector3 head, bool over, float dt)
        {
            var left = new RefereeView.CoachArm();
            var right = new RefereeView.CoachArm();
            // the coach's arms: the newest throw's balls, each from its hand (both: an underhand lob)
            for (int i = d.ThrowStart; i < d.Balls.Count; i++)
            {
                var b = d.Balls[i];
                float u = (float)((d.Time - b.WindUpAt) / System.Math.Max(0.05, b.ReleaseAt - b.WindUpAt));
                if (u > 2.2f) continue;
                var arm = new RefereeView.CoachArm { Mode = b.Hand == 2 ? 4 : 1, U = u };
                if (b.Hand != 1) left = arm;
                if (b.Hand != 0) right = arm;
            }
            if (over) left = right = new RefereeView.CoachArm { Mode = 3 };
            Coach(ThrowSpot, head, left, right, over ? Chibi.Face.Happy : d.Hits > 0 && Recent(d) ? Chibi.Face.Grin : Chibi.Face.Smile, 0f, dt);

            // the balls
            for (int i = 0; i < d.Balls.Count; i++)
            {
                var b = d.Balls[i];
                var v = ViewOf(i);
                if (v == null)
                {
                    if (b.State is not (BallState.Coming or BallState.Flying)) continue;
                    v = Take(i, b.Kind);
                }
                float r = DodgeDrill.RadiusOf(b.Kind);
                var target = head + new Vector3(b.Aim.x, b.Aim.y, 0.14f);
                if (b.State == BallState.Coming)
                {
                    // in his hand (both hands: between them)
                    var hand = b.Hand == 2 ? (_coach.HandPosition(0) + _coach.HandPosition(1)) * 0.5f + Vector3.forward * 0.05f
                             : _coach.HandPosition(b.Hand) + Vector3.down * 0.02f;
                    v.Pos = hand;
                    v.From = hand;
                    v.Released = false;
                }
                else if (b.State == BallState.Flying || !v.Free)
                {
                    if (!v.Released)
                    {
                        v.Released = true;
                        v.From = v.Pos;
                    }
                    float flight = (float)(b.ArrivesAt - b.ReleaseAt);
                    float u = Mathf.Clamp01((float)((d.Time - b.ReleaseAt) / System.Math.Max(0.05, flight)));
                    var to = target;
                    var p = Vector3.Lerp(v.From, to, u) + Vector3.up * (0.22f * 4f * u * (1f - u)) + Vector3.right * (b.Curve * Mathf.Sin(Mathf.PI * u));
                    if (b.Kind == BallKind.PingPong) p += new Vector3(Mathf.Sin(u * 21f), Mathf.Cos(u * 17f), 0f) * 0.025f * Mathf.Sin(Mathf.PI * u);
                    var vel = (to - v.From) / Mathf.Max(0.05f, flight);
                    v.Pos = p;
                    if (b.State is BallState.Dodged or BallState.Hit)
                    {
                        // judged: free from here
                        v.Free = true;
                        v.Pos = to;
                        if (b.State == BallState.Hit)
                        {
                            v.Vel = -vel * 0.28f + Vector3.up * 1.9f + Vector3.right * Random.Range(-0.8f, 0.8f);
                        }
                        else v.Vel = vel;
                        v.Gone = 0f;
                    }
                }
                if (v.Free)
                {
                    v.Gone += dt;
                    v.Vel += Vector3.down * 9.8f * dt * (b.Kind == BallKind.PingPong ? 0.6f : 1f);
                    v.Pos += v.Vel * dt;
                    float floor = Mathf.Abs(v.Pos.x) < BoxingWorld.Edge && Mathf.Abs(v.Pos.z) < BoxingWorld.Edge ? Ring + r : r;
                    if (v.Pos.y < floor && v.Vel.y < 0f)
                    {
                        v.Pos.y = floor;
                        v.Vel = new Vector3(v.Vel.x * 0.7f, -v.Vel.y * (b.Kind == BallKind.Bowling ? 0.2f : b.Kind == BallKind.PingPong ? 0.8f : 0.55f), v.Vel.z * 0.7f);
                        if (!v.Bounced && v.Vel.y > 0.6f) Bounce(b.Kind, v.Pos, 0.35f);
                        v.Bounced = true;
                    }
                    if (v.Gone > 2.2f)
                    {
                        Hide(v);
                        continue;
                    }
                }
                v.Spin += dt * (b.Kind == BallKind.Bowling ? 200f : 720f);
                v.T.position = v.Pos;
                v.T.rotation = Quaternion.AngleAxis(v.Spin, v.SpinAxis);
            }
        }

        static bool Recent(DodgeDrill d)
        {
            for (int i = d.Balls.Count - 1; i >= 0 && i >= d.Balls.Count - 3; i--)
                if (d.Balls[i].State == BallState.Hit && d.Time - d.Balls[i].JudgedAt < 1.2) return true;
            return false;
        }

        BallView ViewOf(int index)
        {
            foreach (var v in _balls) if (v.Index == index) return v;
            return null;
        }

        BallView Take(int index, BallKind kind)
        {
            BallView v = null;
            foreach (var b in _balls) if (b.Index < 0) { v = b; break; }
            if (v == null)
            {
                var r = Part("Ball", _art.balls != null && _art.balls.Length > 0 ? _art.balls[0] : null, _ballTables[1]);
                v = new BallView { T = r.transform, R = r, F = r.GetComponent<MeshFilter>() };
                _balls.Add(v);
            }
            v.Index = index;
            v.Free = v.Released = v.Bounced = false;
            v.Gone = 0f;
            v.SpinAxis = Random.onUnitSphere;
            if (_art.balls != null && (int)kind < _art.balls.Length) v.F.sharedMesh = _art.balls[(int)kind];
            _block.Clear();
            _block.SetVectorArray("_Regions", _ballTables[(int)kind]);
            v.R.SetPropertyBlock(_block);
            v.T.gameObject.SetActive(true);
            return v;
        }

        static void Hide(BallView v)
        {
            v.Index = -1;
            v.T.gameObject.SetActive(false);
        }

        void Bounce(BallKind kind, Vector3 at, float volume)
        {
            GameAudio.Sfx(BallSound(kind), volume, kind == BallKind.Bowling ? 0.8f : 1.1f + Random.Range(-0.08f, 0.08f));
            if (kind == BallKind.Bowling) _fx.Dust(at);
        }

        public static string BallSound(BallKind kind) => kind switch
        {
            BallKind.PingPong => "box_ball_pingpong",
            BallKind.Baseball => "box_ball_baseball",
            BallKind.Golf => "box_ball_golf",
            BallKind.Bowling => "box_ball_bowling",
            _ => "box_ball_tennis",
        };

        // ------------------------------------------------------------------ the mitts

        /// <summary>Where a mitt for <paramref name="m"/> is held (world) and the way its target faces, round the hero's
        /// head <paramref name="head"/>: a straight's in front at head height, a hook's beside the head turned to meet the
        /// fist coming across, an uppercut's under the chin turned down.</summary>
        public static void MittPlace(Mitt m, Vector3 head, out Vector3 pos, out Vector3 facing)
        {
            float side = m.Right ? 1f : -1f;
            switch (m.Blow)
            {
                case Blow.Hook:
                    pos = head + new Vector3(side * 0.26f, 0.0f, 0.5f);
                    facing = new Vector3(side * 0.75f, 0f, -0.66f).normalized;
                    break;
                case Blow.Uppercut:
                    pos = head + new Vector3(side * 0.12f, -0.27f, 0.48f);
                    facing = new Vector3(0f, -0.78f, -0.62f).normalized;
                    break;
                default:
                    pos = head + new Vector3(side * 0.17f, 0.03f, 0.56f);
                    facing = Vector3.back;
                    break;
            }
        }

        void Mitts(MittsDrill d, Vector3 head, bool over, float dt)
        {
            var c = d.Current;
            if (c != null && c.Resolved && d.Time - c.ResolvedAt > 0.22) c = null;   // being lowered: the next pattern comes
            if (over) c = null;
            if (c != _shown) _shown = c;
            var arms = new RefereeView.CoachArm[2];
            for (int s = 0; s < 2; s++)
            {
                // the coach's left hand (s 0) holds the mitt on the screen's right (the hero's right hand's), his right the left
                bool forRight = s == 0;
                Mitt m = null;
                if (c != null) foreach (var x in c.Mitts) if (x.Right == forRight) m = x;
                Vector3 pos;
                Quaternion rot;
                if (m != null)
                {
                    MittPlace(m, head, out pos, out var facing);
                    // an open one's target toward the hero; a closed one turned away (its back, the dark pocket, toward the hero)
                    rot = Quaternion.LookRotation(m.Open ? facing : -facing + Vector3.up * 0.3f, Vector3.up);
                    if (m.Hit && m.Open) pos -= facing * 0.05f;
                }
                else
                {
                    // resting at his side, the target down
                    pos = MittSpot + new Vector3(forRight ? 0.24f : -0.24f, 0.62f, -0.1f);
                    rot = Quaternion.LookRotation(Vector3.down + Vector3.back * 0.3f, Vector3.forward);
                }
                float k = 1f - Mathf.Exp(-16f * dt);
                _mittPos[s] = Vector3.Lerp(_mittPos[s], pos, k);
                _mittRot[s] = Quaternion.Slerp(_mittRot[s], rot, k);
                _mittPop[s] = Mathf.MoveTowards(_mittPop[s], 0f, dt * 4f);
                var t = _mitts[s];
                var back = _mittRot[s] * Vector3.forward;
                t.position = _mittPos[s] - back * (0.07f * Ease(_mittPop[s]));
                t.rotation = _mittRot[s];
                t.localScale = Vector3.one * (1f + 0.15f * _mittPop[s]);
                // the coach's hand in the pocket behind the pad
                arms[s] = new RefereeView.CoachArm { Mode = 2, Target = t.position - back * 0.075f };
            }
            if (over) arms[0] = arms[1] = new RefereeView.CoachArm { Mode = 3 };
            var face = over ? Chibi.Face.Happy : _noUntil > _time ? Chibi.Face.Sad : _goodUntil > _time ? Chibi.Face.Happy : Chibi.Face.Smile;
            Coach(MittSpot, head, arms[0], arms[1], face, _noUntil > _time ? (_noUntil - _time) : 0f, dt);
        }

        float _noUntil, _goodUntil;
        /// <summary>This frame the view poses the coach (the results pose him beside the hero instead).</summary>
        bool _poseCoach = true;

        void Coach(Vector3 spot, Vector3 lookAt, RefereeView.CoachArm left, RefereeView.CoachArm right, Chibi.Face face, float shake, float dt)
        {
            if (_poseCoach) _coach.FollowCoach(spot, lookAt, left, right, face, shake, dt);
        }

        // ------------------------------------------------------------------ the sandbag

        void Bag(BagDrill d, Vector3 head, bool over, float dt)
        {
            var clap = new RefereeView.CoachArm { Mode = over || _flying ? 3 : 0 };
            Coach(BagSpot, _bag.position + Vector3.up * 0.6f, clap, clap, _flying ? Chibi.Face.Happy : Chibi.Face.Smile, 0f, dt);
            if (_flying)
            {
                _flyTime += dt;
                _flyVel += Vector3.down * 9.8f * dt;
                _flyPos += _flyVel * dt;
                _flyRot = Quaternion.Euler(_flySpin * dt) * _flyRot;
                bool inRing = Mathf.Abs(_flyPos.x) < BoxingWorld.Edge && Mathf.Abs(_flyPos.z) < BoxingWorld.Edge;
                float floor = (inRing ? Ring : 0f) + 0.22f;
                if (_flyPos.y < floor && _flyVel.y < 0f)
                {
                    _flyPos.y = floor;
                    if (_flyVel.y < -2f)
                    {
                        GameAudio.Sfx("box_bag", 0.9f, 0.7f);
                        _fx.Dust(_flyPos);
                    }
                    _flyVel = new Vector3(_flyVel.x * 0.5f, -_flyVel.y * 0.3f, _flyVel.z * 0.5f);
                    _flySpin *= 0.5f;
                }
                // the ropes at the ring's far edge: it hits them and drops
                if (_flyPos.z > BoxingWorld.Posts && _flyPos.y < Ring + 1.2f && _flyVel.z > 0f)
                {
                    _flyVel.z = -_flyVel.z * 0.35f;
                    GameAudio.Sfx("box_block", 0.8f, 0.6f);
                }
                _bag.position = _flyPos;
                _bag.rotation = _flyRot;
                _rope.gameObject.SetActive(false);
                return;
            }
            // the pendulum: back to hanging straight, swinging
            const float g = 9.8f;
            float L = Mathf.Max(0.5f, BagDrop);
            _swingVel += -(g / L) * _swing * dt - _swingVel * (0.55f * dt);
            _swing += _swingVel * dt;
            _swing = Vector2.ClampMagnitude(_swing, 0.5f);
            _squash = Mathf.MoveTowards(_squash, 0f, dt * 5f);
            PlaceBag();
        }

        void PlaceBag()
        {
            if (_bag == null) return;
            var tilt = Quaternion.Euler(_swing.y * Mathf.Rad2Deg, 0f, -_swing.x * Mathf.Rad2Deg);
            // the bag's top (the chain's) hangs from the rope: the whole thing turns round the pivot
            var chainTop = BagPivot + tilt * new Vector3(0f, -(BagDrop - BagLength * 0.5f - (ChainTop - BagLength)), 0f);
            var bottom = BagPivot + tilt * new Vector3(0f, -(BagDrop + BagLength * 0.5f), 0f);
            _bag.position = bottom;
            _bag.rotation = tilt;
            _bag.localScale = new Vector3(1f + 0.12f * _squash, 1f - 0.06f * _squash, 1f - 0.18f * _squash);
            _rope.position = chainTop;
            _rope.rotation = tilt;
            _rope.localScale = new Vector3(1f, Vector3.Distance(chainTop, BagPivot) + 0.4f, 1f);
        }

        // ------------------------------------------------------------------ what happened

        /// <summary>Effects and sounds for a drill's event (the game's HUD does the words).</summary>
        public void Event(Drill d, DrillEvent e, Vector3 head)
        {
            switch (e.Kind)
            {
                case DrillEventKind.Release:
                    GameAudio.Sfx("box_throw", e.BallKind == BallKind.Bowling ? 0.8f : 0.55f, e.BallKind == BallKind.Bowling ? 0.75f : 1f + Random.Range(-0.08f, 0.08f));
                    break;
                case DrillEventKind.Hit:
                {
                    var at = head + new Vector3(e.Aim.x, e.Aim.y, 0.1f);
                    GameAudio.Sfx(BallSound(e.BallKind), 0.95f, 0.95f);
                    _fx.Hit(at, e.BallKind == BallKind.Bowling, Coral, e.BallKind == BallKind.Bowling ? "boom" : "", 0.8f);
                    break;
                }
                case DrillEventKind.Dodged:
                    _fx.Whoosh(head + new Vector3(e.Aim.x, e.Aim.y, 0.05f));
                    break;
                case DrillEventKind.MittHit:
                {
                    int s = e.Right ? 0 : 1;
                    _mittPop[s] = 1f;
                    var at = _mitts[s].position;
                    GameAudio.Sfx(e.Perfect ? "box_mitt_perfect" : "box_mitt", 0.9f, 1f + Random.Range(-0.05f, 0.05f));
                    _fx.Hit(at, e.Perfect, e.Perfect ? Sun : Color.white, e.Perfect ? ((_word++ & 1) == 0 ? "pow" : "bam") : "", e.Perfect ? 0.8f : 0.55f);
                    _goodUntil = _time + 0.6f;
                    break;
                }
                case DrillEventKind.MittNo:
                {
                    int s = e.Right ? 0 : 1;
                    _mittPop[s] = 0.6f;
                    GameAudio.Sfx("box_block", 0.7f, 0.8f);
                    GameAudio.Sfx("box_mitt_no", 0.9f);
                    _noUntil = _time + 0.9f;
                    break;
                }
                case DrillEventKind.MittsUp:
                    GameAudio.Sfx("box_swish", 0.25f, 1.4f);
                    break;
                case DrillEventKind.BagHit:
                {
                    // the bag swings away from the punch: a straight or an uppercut back, a hook across (a left hook to the
                    // screen's right)
                    float push = (0.16f + 0.2f * e.Power) * (e.Blow == Blow.Straight ? 1f : 1.3f);
                    var kick = e.Blow == Blow.Hook ? new Vector2(e.Right ? -push : push, push * 0.35f) : new Vector2((e.Right ? -1f : 1f) * push * 0.15f, push);
                    _swingVel += kick;
                    _squash = 1f;
                    var at = BagFront(e.Right ? 1f : -1f);
                    GameAudio.Sfx("box_bag", 0.55f + 0.4f * e.Power, 1.05f - 0.15f * e.Power + Random.Range(-0.05f, 0.05f));
                    if (e.Combo % 5 == 0) GameAudio.Sfx("box_bag_chain", 0.4f);
                    bool big = e.Power > 0.6f || e.Blow != Blow.Straight;
                    _fx.Hit(at, big, big ? Sun : Color.white, e.Combo >= 10 && e.Combo % 5 == 0 ? "wham" : big ? "" : "", big ? 0.8f : 0.55f);
                    break;
                }
            }
        }

        int _word;

        /// <summary>The whistle: the bag flies off its chain, as far as the score sends it.</summary>
        public void FlyBag(int score)
        {
            if (_bag == null || _flying) return;
            _flying = true;
            _flyTime = 0f;
            _flyPos = _bag.position + _bag.up * (BagLength * 0.5f);
            float k = Mathf.Clamp01(score / 2600f);
            _flyVel = new Vector3(Random.Range(-0.4f, 0.4f), 2.6f + 2.5f * k, 2.2f + 3.2f * k);
            _flyRot = _bag.rotation;
            _flySpin = new Vector3(260f + 200f * k, Random.Range(-60f, 60f), Random.Range(-80f, 80f));
            // the bag's pivot is its bottom: fly from its middle
            _flyPos -= _bag.up * (BagLength * 0.5f);
            GameAudio.Sfx("box_bag_fly", 1f);
            _fx.Hit(BagFront(), true, Sun, "boom", 1.4f);
        }

        public bool BagFlying => _flying;
        public float BagFlyTime => _flyTime;
        public Vector3 BagPosition => _bag != null ? _bag.position + _bag.up * (BagLength * 0.5f) : Vector3.zero;

        static float Ease(float u) => u * u * (3f - 2f * u);
    }
}
