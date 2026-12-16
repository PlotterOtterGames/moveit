using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Boxing
{
    /// <summary>
    /// A boxer on the screen: a chibi (art/chibi, the boxers' pieces) wearing boxing gloves (art/boxing's Glove, on its
    /// hands every frame) and, for a hero or a villain, a cloth cape; posed procedurally like the other games' chibis
    /// (two-bone arms with <see cref="Chibi.ReachArm"/>, the spine, the legs, the face), from what the rules say it's
    /// doing. The opponent follows <see cref="Bout"/>'s state every frame (<see cref="FollowFoe"/>: its guard, the tell of
    /// each punch (the arm drawn back the way it will come, a power punch's big trembling wind-up), the strike, the hit,
    /// covering up, dizzy, the fall); the hero follows the player's body (<see cref="FollowHero"/>: the guard, the lean and
    /// the duck the camera sees) and plays each punch the moment the camera tells it (<see cref="Punch"/>). In the fight
    /// the hero is see-through (<see cref="SeeThrough"/>: Wii Sports Boxing's look from behind). Both face +Z in their own
    /// frame.
    /// </summary>
    public sealed class BoxerView : MonoBehaviour
    {
        public Chibi Chibi { get; private set; }
        public bool IsHero { get; private set; }
        public float Size { get; private set; } = 1f;

        Transform _body;
        readonly Transform[] _gloves = new Transform[2];
        readonly MeshRenderer[] _gloveRenderers = new MeshRenderer[2];
        MaterialPropertyBlock _gloveBlock;
        Vector4[] _gloveTable;
        CapeCloth _cape;

        // the arms' actions: a punch thrown (the hero), an opponent's punch in its phases
        struct ArmAction
        {
            public int Kind;   // 0 none, 1 the hero's punch, 2 a wind-up, 3 a strike
            public Blow Blow;
            public Attack Attack;
            public bool Body;
            public float Start, Duration;
        }

        readonly ArmAction[] _arm = new ArmAction[2];
        /// <summary>Where each glove was when its action began (the body's frame): every action starts from there, so a
        /// glove never jumps from one pose to the next.</summary>
        readonly Vector3[] _armFrom = new Vector3[2];
        /// <summary>Each glove's speed (the body's frame): between actions it eases on springs, carrying it.</summary>
        readonly Vector3[] _gloveVel = new Vector3[2];
        readonly bool[] _actionSet = new bool[2];
        /// <summary>Where the opponent's punch goes (world): the hero's head as it aimed, or the glove that will block it;
        /// none = straight ahead.</summary>
        public Vector3? StrikeAt;
        /// <summary>Where the hero's punches go (world): the opponent's face (a body blow: its belly, <see cref="BodyAt"/>).</summary>
        public Vector3? PunchAt, BodyAt;
        /// <summary>Where a hero's punch down a lane (-1 the screen's left, 1 its right) goes instead, asked every frame of
        /// its way out (the opponent's glove when it guards that lane; null = <see cref="PunchAt"/>).</summary>
        public System.Func<int, Blow, bool, Vector3?> AimFor;
        float _hurt, _hurtBody, _hurtSide, _flinch, _cheer;
        // the head and body snapping back from a hit and settling (an under-damped spring: a punch's weight you can see)
        float _snap, _snapV, _bounce;
        readonly GloveAt[] _holds = { GloveAt.Face, GloveAt.Face };
        // the hero: where the player's hands put each glove (the body's frame), and each glove's punch under way
        readonly Vector3[] _handAt = new Vector3[2];
        bool _hands;
        Vector3 _lean;   // x = side shift, y = drop, z = forward step (all smoothed)
        float _roll, _pitch, _yaw;
        float _fall;     // 0 standing .. 1 lying
        float _time;
        int _slipSide;
        Chibi.Face _face = Chibi.Face.Smile;

        // ------------------------------------------------------------------ making one

        /// <summary>A boxer in <paramref name="look"/> at <paramref name="size"/>, its gloves (<paramref name="gloveMesh"/>,
        /// coloured by <paramref name="gloveTable"/> with <paramref name="gloveMaterial"/>) and, with a colour, a cape.</summary>
        public static BoxerView Create(string name, Transform parent, ChibiLook look, float size, bool hero, Mesh gloveMesh, Material gloveMaterial,
                                       Vector4[] gloveTable, Color? cape, Material capeMaterial)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            var view = root.gameObject.AddComponent<BoxerView>();
            view.IsHero = hero;
            view.Size = size;
            view._body = new GameObject("Body").transform;
            view._body.SetParent(root, false);
            view.Chibi = Chibi.Create("Chibi", look, view._body);
            if (view.Chibi != null)
            {
                view.Chibi.transform.localScale = Vector3.one * size;
                view.Chibi.VertexLit = true;   // big on the screen: lit per pixel it cost the box 12-15 % of its frame
            }
            view._gloveBlock = new MaterialPropertyBlock();
            view._gloveTable = gloveTable;
            for (int s = 0; s < 2; s++)
            {
                var g = new GameObject(s == 0 ? "Glove L" : "Glove R");
                g.transform.SetParent(root, false);
                g.AddComponent<MeshFilter>().sharedMesh = gloveMesh;
                var r = g.AddComponent<MeshRenderer>();
                r.sharedMaterial = gloveMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                view._gloves[s] = g.transform;
                view._gloveRenderers[s] = r;
            }
            view.SetGloves(gloveTable);
            if (cape.HasValue && capeMaterial != null) view._cape = new CapeCloth(root, capeMaterial, cape.Value, size);
            return view;
        }

        public void SetGloves(Vector4[] table)
        {
            _gloveTable = table;
            _gloveBlock.SetVectorArray("_Regions", table);
            foreach (var r in _gloveRenderers) if (r != null) r.SetPropertyBlock(_gloveBlock);
        }

        /// <summary>The hero drawn see-through (two materials of Tundu/AthleteGhost on its low-detail copy) in a fight, the
        /// gloves solid; solid again for the shots from the front (null materials).</summary>
        public void SeeThrough(Material depth, Material colour, Material cape)
        {
            bool on = depth != null && colour != null;
            if (Chibi != null) Chibi.OverrideMaterials = on ? new[] { depth, colour } : null;
            _cape?.SeeThrough(on ? depth : null, on ? colour : cape);
        }

        public void Flash(Color colour, float amount = 1f)
        {
            Chibi?.Flash(colour, amount);
            _gloveBlock.SetColor("_FlashColor", new Color(colour.r, colour.g, colour.b, amount * 0.6f));
            foreach (var r in _gloveRenderers) if (r != null) r.SetPropertyBlock(_gloveBlock);
            _gloveFlash = amount * 0.6f;
        }

        float _gloveFlash;
        readonly Vector3[] _glove = new Vector3[2];
        bool _gloveStarted;

        /// <summary>Where a glove is (world): effects at the fist.</summary>
        public Vector3 GlovePosition(int side) => _gloves[side] != null ? _gloves[side].position + _gloves[side].forward * 0.13f * Size : transform.position;
        /// <summary>The head's middle (world).</summary>
        public Vector3 HeadPosition => Chibi != null ? Chibi.HeadPosition : transform.TransformPoint(_lean + new Vector3(0f, 1.15f * Size, 0f));
        public Vector3 ChestPosition => transform.TransformPoint(_lean + new Vector3(0f, 0.72f * Size - _lean.y, 0f));

        // ------------------------------------------------------------------ what happens (events)

        /// <summary>The hero throws a punch now (the camera saw it): straight, a hook or an uppercut, at the body or the head.</summary>
        public void Punch(bool right, Blow blow, bool body)
        {
            int s = right ? 1 : 0;
            // Wii's clip: out as the punch travels (it lands then: Bout.PunchTravel), held a moment on the target, back
            _arm[s] = new ArmAction { Kind = 1, Blow = blow, Body = body, Start = _time, Duration = HeroPunchLength(blow) };
            _armFrom[s] = _glove[s];
        }

        /// <summary>The hero's punch clip (s): out in the punch's travel, held, back.</summary>
        static float HeroPunchLength(Blow blow) => Bout.PunchTravel(blow) + PunchHold + PunchBack;
        const float PunchHold = 0.07f, PunchBack = 0.24f;

        /// <summary>Hit: the head (or the body) snaps back, from a side (-1 left, 1 right, 0 straight), and settles.</summary>
        public void Hurt(bool body, int fromSide, float strength = 1f)
        {
            _hurt = Mathf.Max(_hurt, strength);
            _hurtBody = body ? 1f : 0f;
            _hurtSide = fromSide;
            _snapV += 11f * strength;
            // a quick warm flash (the snap carries the hit; a full red body was loud on every punch)
            Flash(new Color(1f, 0.45f, 0.35f), 0.35f * strength);
        }

        /// <summary>A punch into the guard: a small push back.</summary>
        public void Blocked()
        {
            _flinch = 1f;
            Flash(new Color(0.75f, 0.9f, 1f), 0.4f);
        }

        /// <summary>A big happy moment (a win, a knockdown it caused): arms up for a while.</summary>
        public void Cheer(float seconds = 2f) => _cheer = Mathf.Max(_cheer, seconds);

        /// <summary>It has been posed at least once (before that it stands in the model's import pose).</summary>
        public bool Posed { get; private set; }

        // ------------------------------------------------------------------ following the rules

        /// <summary>The opponent's pose from what the rules say it's doing.</summary>
        public void FollowFoe(Bout b, float dt)
        {
            _time += dt;
            float t = b.StateTime, len = Mathf.Max(0.01f, b.StateLength);
            float u = Mathf.Clamp01(t / len);
            var a = b.Attack;
            int arm = ArmFor(a);
            // a boxer waiting is never still: it weaves side to side, shifts its weight in and out and turns its shoulders
            // a little with it (slow, readable: the tells are what moves fast)
            float weave = Mathf.Sin(_time * 1.15f), shuffle = Mathf.Sin(_time * 0.7f + 1.3f);
            var targetLean = new Vector3(weave * 0.07f, 0f, shuffle * 0.05f);
            float roll = weave * 5f, pitch = shuffle * 3f, yaw = Mathf.Sin(_time * 1.15f - 0.8f) * 6f, fall = 0f, crouch = 0.2f;
            _face = Chibi.Face.Smile;
            // each glove where it holds (its arm s = its own side: its left arm is on the screen's right)
            _holds[0] = b.HoldOf(1);
            _holds[1] = b.HoldOf(-1);
            bool guardUp = true, cover = false;
            _actionSet[0] = _actionSet[1] = false;
            switch (b.State)
            {
                case Foe.WindUp:
                    SetAction(arm, 2, a.Attack, _time - t, len);
                    if (a.Attack is Attack.Sweep or Attack.Fireball) SetAction(1 - arm, 2, a.Attack, _time - t, len);
                    yaw = (a.Side == 0 ? (arm == 1 ? 18f : -18f) : 30f * a.Side) * Ease(u);
                    if (a.Attack == Attack.Uppercut) crouch = 0.18f + 0.4f * Ease(u);
                    if (a.Attack == Attack.Body) { crouch = 0.18f + 0.25f * Ease(u); pitch = 8f * Ease(u); }
                    if (a.Attack is Attack.Haymaker or Attack.Lightning) { yaw *= 1.4f; pitch = -10f * Ease(u); }
                    if (a.Attack == Attack.Sweep) { pitch = -8f * Ease(u); crouch = 0.3f; }
                    targetLean.x = 0f;
                    roll = 0f;
                    _face = a.Special ? Chibi.Face.Grin : Chibi.Face.Smile;
                    break;
                case Foe.Strike:
                case Foe.Impact:
                    SetAction(arm, 3, a.Attack, _time - (b.State == Foe.Strike ? t : len + t), Mathf.Max(0.05f, b.Level.StrikeTime));
                    if (a.Attack is Attack.Sweep or Attack.Fireball) SetAction(1 - arm, 3, a.Attack, _arm[arm].Start, _arm[arm].Duration);
                    // stepping into it: the weight goes forward with the fist
                    targetLean = new Vector3(0f, 0f, 0.32f);
                    roll = 0f;
                    yaw = (a.Side == 0 ? (arm == 1 ? -16f : 16f) : -24f * a.Side);
                    if (a.Attack == Attack.Uppercut) crouch = 0.05f;
                    if (a.Attack == Attack.Body) crouch = 0.35f;
                    _face = Chibi.Face.Grin;
                    break;
                case Foe.Recover:
                    // the glove it punched with comes back low (its side open), the other keeps its place
                    _holds[arm] = GloveAt.Down;
                    yaw = 6f * Mathf.Sin(u * Mathf.PI);
                    break;
                case Foe.Staggered:
                    // its punch met nothing: off balance, open (the counter's moment)
                    guardUp = false;
                    targetLean = new Vector3(0.14f * Mathf.Sin(t * 7f), 0f, -0.22f);
                    roll = 16f * Mathf.Sin(t * 5f);
                    pitch = -10f;
                    _face = Chibi.Face.Sad;
                    break;
                case Foe.Hurt:
                    guardUp = false;
                    break;
                case Foe.Dizzy:
                    guardUp = false;
                    roll = 14f * Mathf.Sin(t * 4.2f);
                    pitch = 8f + 5f * Mathf.Sin(t * 3.1f);
                    targetLean = new Vector3(0.1f * Mathf.Sin(t * 4.2f), 0.04f, -0.06f);
                    crouch = 0.35f;
                    _face = Chibi.Face.Happy;   // closed eyes: dizzy
                    break;
                case Foe.Covering:
                    // the shell: both gloves tight in front of the face, elbows in, bent forward
                    cover = true;
                    crouch = 0.42f;
                    pitch = 14f;
                    targetLean = new Vector3(0f, 0f, -0.06f);
                    roll = 0f;
                    _face = Chibi.Face.Sad;
                    break;
                case Foe.Blocking:
                    guardUp = true;
                    targetLean = new Vector3(0f, 0f, -0.06f);
                    break;
                case Foe.Slipping:
                {
                    int side = _slipSide = _slipSide == 0 ? (Random.value < 0.5f ? -1 : 1) : _slipSide;
                    float k = Mathf.Sin(u * Mathf.PI);
                    targetLean = new Vector3(0.34f * side * k, 0f, 0f);
                    roll = 24f * side * k;
                    crouch = 0.18f + 0.22f * k;
                    break;
                }
                case Foe.Taunt:
                    guardUp = false;
                    _face = Chibi.Face.Grin;
                    _cheer = Mathf.Max(_cheer, 0.6f);
                    break;
                case Foe.Throwing:
                    SetAction(0, 3, Attack.Fireball, _time - t, 0.15f);
                    SetAction(1, 3, Attack.Fireball, _time - t, 0.15f);
                    targetLean = new Vector3(0f, 0f, 0.12f);
                    break;
                case Foe.Frozen:
                    guardUp = true;
                    _holds[0] = _holds[1] = GloveAt.Face;
                    targetLean = new Vector3(0f, 0f, -0.1f);
                    _face = Chibi.Face.Sad;
                    break;
                case Foe.Down:
                case Foe.Out:
                    fall = 1f;
                    _face = Chibi.Face.Happy;
                    break;
                case Foe.GettingUp:
                    fall = 1f - Ease(u);
                    _face = Chibi.Face.Sad;
                    break;
                case Foe.Won:
                    _face = Chibi.Face.Happy;
                    _cheer = Mathf.Max(_cheer, 1f);
                    break;
                case Foe.Lost:
                    _face = Chibi.Face.Sad;
                    guardUp = false;
                    pitch = 14f;
                    break;
            }
            // an action not asked for this frame is over (the hero's punches end by themselves)
            for (int s = 0; s < 2; s++) if (!_actionSet[s] && _arm[s].Kind != 1) _arm[s].Kind = 0;
            if (b.State != Foe.Slipping) _slipSide = 0;
            if (b.Phase == BoutPhase.Down && b.DownFighter == 0) { _face = Chibi.Face.Grin; _cheer = Mathf.Max(_cheer, 0.6f); }
            if (b.Phase == BoutPhase.Rest) { guardUp = false; _face = Chibi.Face.Smile; }
            Compose(targetLean, roll, pitch, yaw, fall, crouch, guardUp, cover, dt);
        }

        /// <summary>
        /// The hero's pose with each glove where the player's own hand holds it (Wii's: each glove its controller;
        /// 2026-12-14 read by <see cref="GloveTracker"/>, smoothed on the camera's clock by the game): <paramref name="left"/>
        /// and <paramref name="right"/> in the fight's metres against the shoulders' middle (<see cref="HeroPose.LeftGlove"/>).
        /// Seen from behind, the left hand moves the left glove. A punch (<see cref="Punch"/>) is a clip from where its glove
        /// is, out to the opponent and back.
        /// </summary>
        public void FollowHero(Bout b, Vector2 left, Vector2 right, float lean, float duck, float dt)
        {
            _hands = true;
            for (int s = 0; s < 2; s++) _handAt[s] = HandOnChibi(s == 0 ? left : right, s == 0 ? -1 : 1) * Size;
            FollowHeroPose(b, true, lean, duck, dt);
        }

        /// <summary>
        /// A hand's metres (against the shoulders' middle) onto the hero chibi's body (at size 1): a boxer's guard, the
        /// gloves at its cheeks beside its big head (seen from behind they frame the opponent, not cover it), the face's zone
        /// squeezed into the height of the face, the body's zone in front of the chest and the belly; a hanging hand's glove
        /// at the hip (the short arm can't reach the knee).
        /// </summary>
        public static Vector3 HandOnChibi(Vector2 h, int side)
        {
            float rise = h.y - HeroPose.FaceLow;
            float y = rise >= 0f ? ChinY + Mathf.Min(rise, 0.56f) * FaceUp : ChinY + Mathf.Max(rise, -0.5f) * BodyUp;
            float x = side * Mathf.Clamp(Cheek + HandAcross * Mathf.Max(h.x * side, -0.12f), 0.06f, 0.45f);
            return new Vector3(x, Mathf.Max(y, LowestY), rise >= 0f ? GuardDepth : GuardDepth - 0.04f);
        }

        /// <summary>The hands' metres onto the chibi's (its arms are short, its head big).</summary>
        const float Cheek = 0.27f, HandAcross = 0.7f, ChinY = 0.98f, FaceUp = 0.38f, BodyUp = 0.75f, LowestY = 0.62f, GuardDepth = 0.26f;
        /// <summary>The hero's gloves drawn this much bigger: they are the player's hands, seen from behind and above.</summary>
        const float HeroGloveScale = 1.2f;

        /// <summary>The hero's pose: the guard, the lean and the duck the camera sees, and the rules' state (down, the super,
        /// the end).</summary>
        public void FollowHero(Bout b, bool guard, float lean, float duck, float dt)
        {
            _hands = false;
            FollowHeroPose(b, guard, lean, duck, dt);
        }

        void FollowHeroPose(Bout b, bool guard, float lean, float duck, float dt)
        {
            _time += dt;
            _holds[0] = _holds[1] = GloveAt.Face;
            float fall = 0f, pitch, roll;
            var targetLean = new Vector3(0.34f * lean, 0f, 0f);
            roll = 24f * lean;
            float crouch = 0.15f + 0.65f * duck;
            pitch = 10f * duck;
            _face = Chibi.Face.Smile;
            switch (b.Hero)
            {
                case HeroState.Super:
                {
                    float t = b.HeroStateTime;
                    float rise = Mathf.Clamp01(t / Bout.SuperRise), dive = Mathf.Clamp01((t - Bout.SuperRise) / Bout.SuperDive);
                    targetLean = new Vector3(0f, -0.9f * Mathf.Sin(rise * Mathf.PI * 0.5f) * (1f - dive), 0.7f * Ease(dive));
                    pitch = -10f * rise + 40f * dive;
                    // the right fist straight out all the way (held at the punch's full reach)
                    _arm[1] = new ArmAction { Kind = 1, Blow = Blow.Straight, Start = _time - Bout.PunchTravel(Blow.Straight) - 0.01f, Duration = 1f };
                    _face = Chibi.Face.Grin;
                    break;
                }
                case HeroState.Down:
                    fall = Mathf.Clamp01(b.PhaseTime / 0.5f);
                    _face = Chibi.Face.Happy;
                    break;
                case HeroState.GettingUp:
                    fall = 1f - Ease(Mathf.Clamp01(b.HeroStateTime / Bout.GetUpTime));
                    break;
                case HeroState.Out:
                    fall = 1f;
                    _face = Chibi.Face.Happy;
                    break;
                case HeroState.Won:
                    _cheer = Mathf.Max(_cheer, 1f);
                    _face = Chibi.Face.Happy;
                    break;
                case HeroState.Lost:
                    _face = Chibi.Face.Sad;
                    pitch = 14f;
                    guard = false;
                    break;
            }
            // a punch carries the body into it: the weight forward, the punching shoulder turned in (Wii's Mii leans into
            // every punch)
            float left = PunchReach(0), right = PunchReach(1);
            targetLean.z += 0.13f * Size * Mathf.Max(left, right);
            float yaw = 16f * (left - right);
            Compose(targetLean, roll, pitch, yaw, fall, crouch, guard, false, dt);
        }

        /// <summary>The arm an opponent's attack comes from (0 = its left): the glove on the screen's left is its right
        /// hand (it faces the camera).</summary>
        public static int ArmFor(PlannedAttack a)
        {
            int hand = a.Hand != 0 ? a.Hand : a.Side;
            if (hand < 0) return 1;
            if (hand > 0) return 0;
            return a.Attack switch { Attack.Jab => 0, Attack.Body => 0, _ => 1 };
        }

        /// <summary>Arm <paramref name="s"/> does an action (2 a wind-up, 3 a strike) that started at
        /// <paramref name="start"/>: a new one starts from where the glove is now; the same one, asked again each frame,
        /// keeps its start.</summary>
        void SetAction(int s, int kind, Attack attack, float start, float duration)
        {
            var now = _arm[s];
            bool same = now.Kind == kind && now.Attack == attack && Mathf.Abs(now.Start - start) < 0.05f;
            if (!same) _armFrom[s] = _glove[s];
            _arm[s] = new ArmAction { Kind = kind, Attack = attack, Start = same ? now.Start : start, Duration = duration };
            _actionSet[s] = true;
        }

        static float Ease(float u) => u * u * (3f - 2f * u);
        static float EaseOut(float u) => 1f - (1f - u) * (1f - u);

        // ------------------------------------------------------------------ the pose

        void Compose(Vector3 targetLean, float roll, float pitch, float yaw, float fall, float crouch, bool guardUp, bool cover, float dt)
        {
            if (Chibi == null) return;
            float k = 1f - Mathf.Exp(-14f * dt);
            _lean = Vector3.Lerp(_lean, targetLean, k);
            _roll = Mathf.Lerp(_roll, roll, k);
            _pitch = Mathf.Lerp(_pitch, pitch, k);
            _yaw = Mathf.Lerp(_yaw, yaw, k);
            _fall = Mathf.MoveTowards(_fall, fall, dt * (fall > _fall ? 2.2f : 1.4f));
            _hurt = Mathf.MoveTowards(_hurt, 0f, dt * 3.5f);
            _flinch = Mathf.MoveTowards(_flinch, 0f, dt * 6f);
            _cheer = Mathf.MoveTowards(_cheer, 0f, dt * 0.8f);
            if (_gloveFlash > 0f)
            {
                _gloveFlash = Mathf.MoveTowards(_gloveFlash, 0f, dt * 3f);
                _gloveBlock.SetColor("_FlashColor", new Color(1f, 1f, 1f, _gloveFlash));
                foreach (var r in _gloveRenderers) if (r != null) r.SetPropertyBlock(_gloveBlock);
            }

            // the hit: the head and the body snap back on an under-damped spring and settle (a punch's weight you can see)
            Spring.Bouncy(ref _snap, ref _snapV, 0f, 15f, 0.42f, dt);
            float snap = Mathf.Clamp(_snap, -0.5f, 1.3f);

            Chibi.ResetPose();
            // a boxer's bounce on the balls of its feet, about twice a second (the hero's smaller: the camera is behind it)
            float bob = (Mathf.Abs(Mathf.Sin(_time * 5.4f)) - 0.6f) * 0.026f * (IsHero ? 0.45f : 1f) * (1f - _fall);
            float knee = Mathf.Lerp(18f, 70f, Mathf.Clamp01(crouch));
            for (int s = 0; s < 2; s++) Chibi.BendLeg(s, knee * 0.55f + (s == 0 ? 6f : -4f), knee);
            float drop = Chibi.LegDrop(knee * 0.55f, knee);
            float hurtPitch = _hurtBody > 0.5f ? 20f * snap : -18f * snap;
            float hurtRoll = -12f * snap * _hurtSide;
            float flinch = -6f * _flinch;
            float cheerBounce = _cheer > 0f ? Mathf.Abs(Mathf.Sin(_time * 6f)) * 0.12f * Mathf.Clamp01(_cheer) : 0f;
            var body = _lean + new Vector3(0f, -drop + bob + cheerBounce, -0.1f * snap - 0.04f * _flinch);
            _body.localPosition = body;
            // falling flat on its back, round its heels
            _body.localRotation = Quaternion.AngleAxis(-82f * EaseOut(_fall), Vector3.right);
            Chibi.TurnSpine(_yaw, _pitch + hurtPitch + flinch, _roll + hurtRoll);
            Chibi.TurnHead(-_yaw * 0.4f + hurtRoll * 0.5f, -_pitch * 0.3f + (_hurtBody > 0.5f ? 0f : -16f * snap));

            // the arms: where each glove wants to be (the stance, the player's hand, cheering, falling), and each arm's action
            // on top: an action is a curve from where its glove was when it began; between actions the glove eases there on
            // a spring, carrying its speed (no jumps from pose to pose)
            bool heroHands = IsHero && _hands;
            for (int s = 0; s < 2; s++)
            {
                var rest = cover ? CoverPlace(s) : heroHands ? _handAt[s] : GlovePlace(s, guardUp ? _holds[s] : GloveAt.Down);
                // a waiting guard is alive: each glove circles a little, out of step with the other
                if (!IsHero && !cover && guardUp)
                    rest += new Vector3(Mathf.Sin(_time * 2.1f + s * 1.7f), 0.7f * Mathf.Sin(_time * 2.7f + s * 0.9f), 0f) * 0.016f * Size;
                // cheering: both fists pumped beside the big head, out and forward (a chibi's arms don't reach over its head:
                // straight up, or in a V, the fists hid behind it), pumping with the bounce
                if (_cheer > 0.01f)
                {
                    float pump = Mathf.Abs(Mathf.Sin(_time * 6f + s * 0.9f)) * 0.08f;
                    rest = Vector3.Lerp(rest, Shoulder(s) + new Vector3(s == 0 ? -0.22f : 0.22f, 0.26f + pump, 0.2f) * Size, Ease(Mathf.Clamp01(_cheer * 1.5f)));
                }
                if (_fall > 0.01f) rest = Vector3.Lerp(rest, Shoulder(s) + new Vector3(s == 0 ? -0.4f : 0.4f, 0.1f, 0f), _fall);
                var arm = _arm[s];
                if (!_gloveStarted)
                {
                    _glove[s] = rest;
                    _gloveVel[s] = Vector3.zero;
                }
                else if (arm.Kind != 0 && _fall < 0.5f)
                {
                    float elapsed = _time - arm.Start;
                    float u = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, arm.Duration));
                    var local = arm.Kind == 1 ? HeroPunch(s, arm, elapsed, rest) : ActionPlace(s, arm, u);
                    if (arm.Kind == 1 && u >= 1f) _arm[s].Kind = 0;
                    // (its speed carried into the spring after it; a hit-stop's tiny steps must not make it huge)
                    if (dt > 1e-3f) _gloveVel[s] = Vector3.ClampMagnitude((local - _glove[s]) / dt, 5f);
                    _glove[s] = local;
                }
                else
                {
                    if (arm.Kind == 1) _arm[s].Kind = 0;
                    // the player's hand leads (smoothed on the camera's clock already): a quick spring so a punch's end and
                    // the hand meet smoothly; the opponent's guard changes ease in a tenth of a second or so
                    Spring.Step(ref _glove[s], ref _gloveVel[s], rest, heroHands && _fall < 0.01f && _cheer < 0.01f ? 45f : IsHero ? 26f : 20f, dt);
                }
                var world = _body.TransformPoint(_glove[s]);
                var pole = _body.TransformDirection(new Vector3(s == 0 ? -0.6f : 0.6f, -1f, -0.25f));
                Chibi.ReachArm(s, world, pole);
            }
            _gloveStarted = true;
            Posed = true;
            Chibi.SetFace(_hurt > 0.3f ? Chibi.Face.Sad : _face);
            PlaceGloves();
            _cape?.Step(_body, Chibi, dt);
        }

        /// <summary>A shoulder in the body's frame (at this boxer's size).</summary>
        Vector3 Shoulder(int s) => new Vector3(s == 0 ? -0.2f : 0.2f, 0.86f, 0.02f) * Size;

        /// <summary>Where a glove rests: in front of the chin on its side (the face), in front of the belly (the body), or
        /// hanging loose (down).</summary>
        Vector3 GlovePlace(int s, GloveAt at)
        {
            float inward = s == 0 ? 1f : -1f;
            var sh = Shoulder(s);
            if (at == GloveAt.Down) return sh + new Vector3(-inward * 0.05f, -0.24f, 0.13f) * Size;
            if (at == GloveAt.Body) return sh + new Vector3(inward * 0.07f, -0.17f, 0.25f) * Size;
            // a boxer's guard: the gloves at the chin and apart, its eyes over them (2026-12-14: both in front of its nose
            // hid the face the player reads)
            return sh + new Vector3(inward * 0.045f, 0.08f, 0.24f) * Size;
        }

        /// <summary>
        /// The hero's punch, Wii's clip: from where its glove was when the camera saw the punch, out to the opponent (its
        /// face, or its belly for a body blow) in the punch's travel (it lands then: <see cref="Bout.PunchTravel"/>) along
        /// the punch's way (a straight ahead, a hook round from outside, an uppercut up from under), held a moment on the
        /// target, then back to where the hand is now. The camera sees a jab at the TV hardly move, so the clip goes forward
        /// whatever the hand did in the picture.
        /// </summary>
        Vector3 HeroPunch(int s, ArmAction a, float t, Vector3 hand)
        {
            float inward = s == 0 ? 1f : -1f;
            var sh = Shoulder(s);
            Vector3 to;
            var aim = AimFor?.Invoke(s == 0 ? -1 : 1, a.Blow, a.Body) ?? (a.Body ? BodyAt : PunchAt);
            if (aim.HasValue)
            {
                var target = _body.InverseTransformPoint(aim.Value);
                // as far as the arm goes toward it (the body lunges in as it punches)
                to = sh + Vector3.ClampMagnitude(target - sh, 0.62f * Size);
            }
            else to = sh + (a.Body ? new Vector3(inward * 0.08f, -0.22f, 0.55f) : new Vector3(inward * 0.12f, 0.12f, 0.6f)) * Size;
            var from = _armFrom[s];
            float travel = Bout.PunchTravel(a.Blow);
            if (t <= travel)
            {
                float u = EaseOut(Mathf.Clamp01(t / travel));
                return a.Blow switch
                {
                    Blow.Hook => Arc(from, to, u, new Vector3(-inward * 0.2f, 0.03f, 0.04f) * Size),
                    Blow.Uppercut => Arc(from, to, u, new Vector3(0f, -0.14f, -0.02f) * Size),
                    _ => Vector3.Lerp(from, to, u),
                };
            }
            if (t <= travel + PunchHold) return to;
            return Vector3.Lerp(to, hand, Ease(Mathf.Clamp01((t - travel - PunchHold) / PunchBack)));
        }

        /// <summary>How far into its punch arm <paramref name="s"/> is (0 at rest, 1 on the target): the body's lunge.</summary>
        float PunchReach(int s)
        {
            var a = _arm[s];
            if (a.Kind != 1) return 0f;
            float t = _time - a.Start, travel = Bout.PunchTravel(a.Blow);
            if (t <= travel) return EaseOut(Mathf.Clamp01(t / travel));
            if (t <= travel + PunchHold) return 1f;
            return 1f - Ease(Mathf.Clamp01((t - travel - PunchHold) / PunchBack));
        }

        /// <summary>The shell: both gloves pressed together in front of the face, the forearms covering the body.</summary>
        Vector3 CoverPlace(int s)
        {
            float inward = s == 0 ? 1f : -1f;
            return Shoulder(s) + new Vector3(inward * 0.15f, 0.1f, 0.16f) * Size;
        }

        /// <summary>An opponent's action at progress <paramref name="u"/> (2 a wind-up, 3 a strike): its curve, eased in from
        /// where the glove was when the action began (the wind-up from wherever the guard had it, the strike from where the
        /// wind-up left it).</summary>
        Vector3 ActionPlace(int s, ArmAction a, float u)
        {
            var curve = ActionCurve(s, a, u);
            float blendIn = a.Kind == 2 ? 0.35f : 0.3f;
            return Vector3.Lerp(_armFrom[s], curve, Ease(Mathf.Clamp01(u / blendIn)));
        }

        /// <summary>An opponent's action's curve at progress <paramref name="u"/>: where its glove goes.</summary>
        Vector3 ActionCurve(int s, ArmAction a, float u)
        {
            float inward = s == 0 ? 1f : -1f;
            var sh = Shoulder(s);
            switch (a.Kind)
            {
                case 2:   // a wind-up: the arm drawn back the way the punch will come
                {
                    float k = Ease(u);
                    Vector3 back = a.Attack switch
                    {
                        Attack.Jab => sh + new Vector3(inward * 0.06f, 0.1f, 0.02f),
                        Attack.Cross => sh + new Vector3(-inward * 0.08f, 0.1f, -0.2f),
                        Attack.Hook or Attack.Haymaker => sh + new Vector3(-inward * 0.42f, 0.16f, -0.08f) * (a.Attack == Attack.Haymaker ? 1.25f : 1f),
                        Attack.Uppercut => sh + new Vector3(inward * 0.02f, -0.4f, 0.04f),
                        Attack.Body => sh + new Vector3(-inward * 0.08f, -0.26f, -0.16f),
                        Attack.Sweep => sh + new Vector3(-0.55f, 0.1f, -0.1f),
                        Attack.Rocket => sh + new Vector3(-inward * 0.08f, 0.06f, -0.34f),
                        Attack.Lightning => sh + new Vector3(-inward * 0.12f, 0.58f, -0.05f),
                        Attack.Fireball => new Vector3(0f, 0.86f, 0.32f),
                        _ => sh + new Vector3(-inward * 0.05f, 0.08f, -0.18f),
                    } * 1f;
                    back = sh + (back - sh) * Size;
                    // a power punch's tell trembles at its end
                    if (Campaign.IsSpecial(a.Attack)) back += new Vector3(Mathf.Sin(_time * 60f), Mathf.Cos(_time * 53f), 0f) * 0.012f * k;
                    return Vector3.Lerp(GlovePlace(s, _holds[s]), back, k);
                }
                default:  // the strike: from the wind-up to the hero (to where it aimed, when the game says where)
                {
                    float k = EaseOut(Mathf.Clamp01(u));
                    Vector3 from, to;
                    if (StrikeAt.HasValue && a.Attack is not (Attack.Sweep or Attack.Fireball))
                    {
                        var target = _body.InverseTransformPoint(StrikeAt.Value);
                        var reach = target - sh;
                        to = sh + Vector3.ClampMagnitude(reach, 0.8f * Size);
                        switch (a.Attack)
                        {
                            case Attack.Hook:
                            case Attack.Haymaker:
                            case Attack.Lightning:
                                from = sh + new Vector3(-inward * 0.42f, 0.16f, -0.05f) * Size;
                                return Arc(from, to, k, new Vector3(-inward * 0.12f, 0f, 0.1f) * Size);
                            case Attack.Uppercut:
                                from = sh + new Vector3(inward * 0.02f, -0.4f, 0.1f) * Size;
                                return Arc(from, to, k, new Vector3(0f, -0.12f, 0f) * Size);
                            case Attack.Body:
                                from = sh + new Vector3(-inward * 0.08f, -0.26f, -0.12f) * Size;
                                return Vector3.Lerp(from, to, k);
                            default:
                                from = sh + new Vector3(-inward * 0.05f, 0.08f, -0.18f) * Size;
                                return Vector3.Lerp(from, to, k);
                        }
                    }
                    switch (a.Attack)
                    {
                        case Attack.Hook:
                        case Attack.Haymaker:
                        case Attack.Lightning:
                            from = sh + new Vector3(-inward * 0.42f, 0.16f, -0.05f) * Size;
                            to = sh + new Vector3(inward * 0.3f, 0.14f, 0.58f) * Size;
                            return Arc(from, to, k, new Vector3(0f, 0f, 0.18f) * Size);
                        case Attack.Uppercut:
                            from = sh + new Vector3(inward * 0.02f, -0.4f, 0.1f) * Size;
                            to = sh + new Vector3(inward * 0.12f, 0.28f, 0.55f) * Size;
                            return Vector3.Lerp(from, to, k);
                        case Attack.Body:
                            from = sh + new Vector3(-inward * 0.08f, -0.26f, -0.12f) * Size;
                            to = sh + new Vector3(inward * 0.1f, -0.2f, 0.62f) * Size;
                            return Vector3.Lerp(from, to, k);
                        case Attack.Sweep:
                            from = sh + new Vector3(-0.55f, 0.1f, -0.1f) * Size;
                            to = sh + new Vector3(0.55f, 0.12f, 0.5f) * Size;
                            return Arc(from, to, k, new Vector3(0f, 0f, 0.25f) * Size);
                        case Attack.Fireball:
                            return Vector3.Lerp(new Vector3(0f, 0.86f, 0.32f) * Size, sh + new Vector3(inward * 0.15f, 0.06f, 0.55f) * Size, k);
                        default:
                            from = sh + new Vector3(-inward * 0.05f, 0.08f, -0.18f) * Size;
                            to = sh + new Vector3(inward * 0.12f, 0.12f, 0.66f) * Size;
                            return Vector3.Lerp(from, to, k);
                    }
                }
            }
        }

        /// <summary>From a to b bulging by <paramref name="bulge"/> in the middle (a swing round the body).</summary>
        static Vector3 Arc(Vector3 a, Vector3 b, float u, Vector3 bulge) => Vector3.Lerp(a, b, u) + bulge * (4f * u * (1f - u));

        /// <summary>The gloves on the hands: each on its mitten, along the forearm, the thumb up and inward.</summary>
        void PlaceGloves()
        {
            for (int s = 0; s < 2; s++)
            {
                if (_gloves[s] == null) continue;
                var dir = Chibi.ForearmDirection(s);
                var up = _body.up;
                if (Mathf.Abs(Vector3.Dot(dir, up)) > 0.95f) up = _body.forward;
                _gloves[s].position = Chibi.HandCenter(s) - dir * 0.02f * Size;
                _gloves[s].rotation = Quaternion.LookRotation(dir, up);
                _gloves[s].localScale = new Vector3(s == 0 ? -1f : 1f, 1f, 1f) * Size * (IsHero ? HeroGloveScale : 1f);
            }
        }

        // ------------------------------------------------------------------ the cape

        /// <summary>
        /// A cape of cloth: a grid of points hanging from the back of the shoulders (pinned to the spine's frame), pulled down
        /// and back, kept their distance apart, pushed out of the body; drawn both sides (outside the colour, inside darker).
        /// Cheap: 7 x 9 points, two passes a frame.
        /// </summary>
        sealed class CapeCloth
        {
            const int Cols = 7, Rows = 9;
            readonly Vector3[] _p = new Vector3[Cols * Rows], _old = new Vector3[Cols * Rows];
            readonly Mesh _mesh;
            readonly Vector3[] _verts = new Vector3[Cols * Rows * 2];
            readonly MeshRenderer _renderer;
            readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
            readonly Vector4[] _table = new Vector4[24];
            readonly float _size, _rowGap, _colGap;
            bool _started;

            public CapeCloth(Transform parent, Material material, Color colour, float size)
            {
                _size = size;
                _rowGap = 0.075f * size;
                _colGap = 0.07f * size;
                var go = new GameObject("Cape");
                go.transform.SetParent(parent, false);
                _mesh = new Mesh { name = "Cape" };
                _mesh.MarkDynamic();
                var uv1 = new Vector2[_verts.Length];
                var tris = new int[(Cols - 1) * (Rows - 1) * 12];
                int t = 0;
                for (int side = 0; side < 2; side++)
                {
                    int o = side * Cols * Rows;
                    for (int r = 0; r < Rows; r++)
                        for (int c = 0; c < Cols; c++)
                            uv1[o + r * Cols + c] = new Vector2(side == 0 ? 22f : 23f, 1f - 0.3f * r / (Rows - 1f));
                    for (int r = 0; r < Rows - 1; r++)
                        for (int c = 0; c < Cols - 1; c++)
                        {
                            int a = o + r * Cols + c, b = a + 1, d = a + Cols, e = d + 1;
                            if (side == 0) { tris[t++] = a; tris[t++] = d; tris[t++] = b; tris[t++] = b; tris[t++] = d; tris[t++] = e; }
                            else { tris[t++] = a; tris[t++] = b; tris[t++] = d; tris[t++] = b; tris[t++] = e; tris[t++] = d; }
                        }
                }
                _mesh.vertices = _verts;
                _mesh.uv2 = uv1;
                _mesh.triangles = tris;
                _mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh = _mesh;
                _renderer = go.AddComponent<MeshRenderer>();
                _renderer.sharedMaterial = material;
                _renderer.shadowCastingMode = ShadowCastingMode.Off;
                SetColour(colour);
            }

            public void SetColour(Color c)
            {
                var l = c.linear;
                var d = (c * 0.6f).linear;
                _table[22] = new Vector4(l.r, l.g, l.b, 0.2f);
                _table[23] = new Vector4(d.r, d.g, d.b, 0.1f);
                _block.SetVectorArray("_Regions", _table);
                _renderer.SetPropertyBlock(_block);
            }

            public void SeeThrough(Material depth, Material colour) =>
                _renderer.sharedMaterials = depth != null ? new[] { depth, colour } : new[] { colour };

            /// <summary>The top row on the shoulders' back (the spine's frame), the rest hanging and swinging.</summary>
            public void Step(Transform body, Chibi chibi, float dt)
            {
                var root = body;
                var up = root.up;
                var back = -root.forward;
                var right = root.right;
                var top = root.TransformPoint(new Vector3(0f, 0.86f * _size, -0.13f * _size));
                if (!_started)
                {
                    for (int r = 0; r < Rows; r++)
                        for (int c = 0; c < Cols; c++)
                        {
                            var p = top + right * ((c - (Cols - 1) * 0.5f) * _colGap) - up * (r * _rowGap) + back * (0.02f * r);
                            _p[r * Cols + c] = _old[r * Cols + c] = p;
                        }
                    _started = true;
                }
                dt = Mathf.Clamp(dt, 0.001f, 0.05f);
                var gravity = (-up * 5.5f + back * 2.2f) * _size;
                for (int r = 1; r < Rows; r++)
                    for (int c = 0; c < Cols; c++)
                    {
                        int i = r * Cols + c;
                        var v = (_p[i] - _old[i]) * 0.94f;
                        _old[i] = _p[i];
                        _p[i] += v + gravity * dt * dt + right * (Mathf.Sin(Time.time * 3.1f + r * 0.6f + c) * 0.0008f * r);
                    }
                for (int c = 0; c < Cols; c++)
                {
                    _p[c] = top + right * ((c - (Cols - 1) * 0.5f) * _colGap * 0.75f);
                    _old[c] = _p[c];
                }
                var chest = root.TransformPoint(new Vector3(0f, 0.6f * _size, 0.0f));
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int r = 1; r < Rows; r++)
                        for (int c = 0; c < Cols; c++)
                        {
                            int i = r * Cols + c;
                            Keep(i, i - Cols, _rowGap, true);
                            if (c > 0) Keep(i, i - 1, _colGap * (0.75f + 0.35f * r / (Rows - 1f)), false);
                            // out of the body (a capsule down the back)
                            var rel = _p[i] - chest;
                            float behind = Vector3.Dot(rel, back);
                            if (behind < 0.16f * _size) _p[i] += back * (0.16f * _size - behind);
                        }
                }
                // draw: both sides, a hair apart
                for (int i = 0; i < _p.Length; i++)
                {
                    var local = body.parent.InverseTransformPoint(_p[i]);
                    _verts[i] = local;
                    _verts[i + _p.Length] = local + body.parent.InverseTransformDirection(-back) * 0.004f;
                }
                _mesh.vertices = _verts;
                _mesh.RecalculateNormals();
                _mesh.RecalculateBounds();
            }

            void Keep(int i, int j, float rest, bool pinnedJ)
            {
                var d = _p[i] - _p[j];
                float len = d.magnitude;
                if (len < 1e-5f) return;
                float diff = (len - rest) / len;
                if (pinnedJ) _p[i] -= d * diff;
                else
                {
                    _p[i] -= d * diff * 0.5f;
                    _p[j] += d * diff * 0.5f;
                }
            }
        }
    }
}
