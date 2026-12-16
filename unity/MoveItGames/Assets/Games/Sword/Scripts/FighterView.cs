using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Sword
{
    /// <summary>
    /// A fighter on the screen (the overhaul of 2026-11-24): a chibi knight (art/chibi with the sword fighters' pieces) with
    /// a sword in its sword hand and a shield on the other arm (art/sword/swords.py's kit, held every frame where the hands
    /// are) and, for the hero and the champions, a cloth cape; posed procedurally like Superboks!'s boxers (two-bone arms with
    /// <see cref="Chibi.ReachArm"/>, the spine, the legs, the face) from what the rules say it does.
    /// <list type="bullet">
    /// <item>The opponent follows <see cref="Duel"/>'s state every frame (<see cref="FollowAi"/>): its shield where its guard
    /// is, the tell of each cut (the sword drawn back the way it will come: over the shoulder for a chop, out to the side for a
    /// slash, low for a sweep, back at the hip for a thrust; a power cut's big trembling wind-up), the cut sweeping through,
    /// the recovery, a block snapped up, covering, staggering, dizzy, the sidestep, the taunt.</item>
    /// <item>A player's fighter follows the player's body (<see cref="FollowHuman"/>: the shield the camera sees, the lean,
    /// the duck, the jump, a little of the sword hand) and plays each cut the moment the camera tells it
    /// (<see cref="Stroke"/>): the sword sweeps from where that cut starts to where it ends (Tenis!'s lesson: strokes, not a
    /// sword glued to a noisy wrist).</item>
    /// <item>Both: windmilling at the platform's edge, the tumble backward into the water, bobbing in it after, cheering.</item>
    /// </list>
    /// In the duel the hero is see-through (<see cref="SeeThrough"/>: Wii's look from behind), its sword and shield solid.
    /// Both face +Z in their own frame.
    /// </summary>
    public sealed class FighterView : MonoBehaviour
    {
        public Chibi Chibi { get; private set; }
        public float Size { get; private set; } = 1f;
        public bool IsHero { get; private set; }
        /// <summary>The hand holding the sword (1 = its right).</summary>
        public int SwordHand { get; private set; } = 1;
        public bool Posed { get; private set; }

        Transform _body, _sword, _shield;
        MeshRenderer _swordRenderer, _shieldRenderer;
        MaterialPropertyBlock _swordBlock, _shieldBlock;
        CapeCloth _cape;
        float _time, _kitFlash;

        // the sword arm's action: a stroke (a player's cut), a wind-up, a strike, a recovery
        enum ArmKind { None, Stroke, WindUp, Strike, Recover }

        struct ArmAction
        {
            public ArmKind Kind;
            public Cut Cut;
            public int From;       // the side of the attacker's body the cut starts from (+1 its right... in its frame: +x)
            public float Start, Duration;
        }

        ArmAction _arm;
        Vector3 _hand, _blade = Vector3.up, _flat = Vector3.right, _shieldHand, _shieldFace = Vector3.forward;
        bool _started;
        Vector3 _lean;     // x = side shift, y = drop (or rise), z = step (all smoothed)
        float _roll, _pitch, _yaw, _spin;
        float _hurt, _hurtSide, _flinch, _cheer, _teeter, _bob;
        Chibi.Face _face = Chibi.Face.Smile;

        // ------------------------------------------------------------------ making one

        public static FighterView Create(string name, Transform parent, ChibiLook look, float size, bool hero, int swordHand,
                                         Mesh sword, Vector4[] swordColours, Mesh shield, Vector4[] shieldColours, Material kitMaterial,
                                         Color? cape, Material capeMaterial)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            var view = root.gameObject.AddComponent<FighterView>();
            view.IsHero = hero;
            view.Size = size;
            view.SwordHand = swordHand;
            view._body = new GameObject("Body").transform;
            view._body.SetParent(root, false);
            // its head turns, its faces change (a grin as it winds up, sad when cut, happy when it wins) and it blinks (every
            // chibi since 2026-11-26)
            view.Chibi = Chibi.Create("Chibi", look, view._body);
            if (view.Chibi != null)
            {
                view.Chibi.transform.localScale = Vector3.one * size;
                view.Chibi.VertexLit = true;   // big on the screen: lit per pixel it cost the box 12-15 % of its frame (Superboks!)
            }
            view._swordBlock = new MaterialPropertyBlock();
            view._shieldBlock = new MaterialPropertyBlock();
            view._sword = view.Held("Sword", sword, kitMaterial, out view._swordRenderer);
            view._shield = view.Held("Shield", shield, kitMaterial, out view._shieldRenderer);
            view.SetKit(swordColours, shieldColours);
            if (cape.HasValue && capeMaterial != null) view._cape = new CapeCloth(root, capeMaterial, cape.Value, size);
            return view;
        }

        Transform Held(string name, Mesh mesh, Material material, out MeshRenderer renderer)
        {
            renderer = null;
            if (mesh == null) return null;
            var g = new GameObject(name);
            g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = g.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            return g.transform;
        }

        public void SetKit(Vector4[] sword, Vector4[] shield)
        {
            if (sword != null && _swordRenderer != null)
            {
                _swordBlock.SetVectorArray("_Regions", sword);
                _swordRenderer.SetPropertyBlock(_swordBlock);
            }
            if (shield != null && _shieldRenderer != null)
            {
                _shieldBlock.SetVectorArray("_Regions", shield);
                _shieldRenderer.SetPropertyBlock(_shieldBlock);
            }
        }

        /// <summary>A sword the hero switched to (the map's row).</summary>
        public void SetSword(Mesh mesh, Vector4[] colours)
        {
            if (_sword == null || mesh == null) return;
            _sword.GetComponent<MeshFilter>().sharedMesh = mesh;
            SetKit(colours, null);
        }

        /// <summary>The hero drawn see-through (Tundu/AthleteGhost on its low-detail copy) in the duel, the sword and the
        /// shield solid; solid again for the shots from the front (null materials). <paramref name="kitStencil"/>: the
        /// kit's material while see-through (Tundu/Athlete marking the stencil, so the ghost leaves the sword and the shield
        /// alone: its body in front of its own shield washed it out on the box, 2026-11-25).</summary>
        public void SeeThrough(Material depth, Material colour, Material cape, Material kitStencil = null)
        {
            bool on = depth != null && colour != null;
            if (Chibi != null) Chibi.OverrideMaterials = on ? new[] { depth, colour } : null;
            _cape?.SeeThrough(on ? depth : null, on ? colour : cape);
            if (_kitMaterial == null && _swordRenderer != null) _kitMaterial = _swordRenderer.sharedMaterial;
            var kit = on && kitStencil != null ? kitStencil : _kitMaterial;
            if (kit != null)
            {
                if (_swordRenderer != null) _swordRenderer.sharedMaterial = kit;
                if (_shieldRenderer != null) _shieldRenderer.sharedMaterial = kit;
            }
        }

        Material _kitMaterial;

        /// <summary>The sword and the shield hidden (the portraits: the head alone).</summary>
        public void ShowKit(bool on)
        {
            if (_swordRenderer != null) _swordRenderer.enabled = on;
            if (_shieldRenderer != null) _shieldRenderer.enabled = on;
        }

        public void Flash(Color colour, float amount = 1f)
        {
            Chibi?.Flash(colour, amount);
            _kitFlash = amount * 0.6f;
            KitFlash(colour, _kitFlash);
        }

        void KitFlash(Color colour, float amount)
        {
            var c = new Color(colour.r, colour.g, colour.b, amount);
            if (_swordRenderer != null) { _swordBlock.SetColor("_FlashColor", c); _swordRenderer.SetPropertyBlock(_swordBlock); }
            if (_shieldRenderer != null) { _shieldBlock.SetColor("_FlashColor", c); _shieldRenderer.SetPropertyBlock(_shieldBlock); }
        }

        // ------------------------------------------------------------------ where things are (effects)

        /// <summary>The sword's tip and its hilt (world): trails, sparks, glows.</summary>
        public Vector3 SwordTip => _sword != null ? _sword.position + _sword.up * 0.95f * KitScale : transform.position;
        public Vector3 SwordHilt => _sword != null ? _sword.position : transform.position;
        public Vector3 SwordMiddle => _sword != null ? _sword.position + _sword.up * 0.55f * KitScale : transform.position;
        public Vector3 ShieldCentre => _shield != null ? _shield.position + _shield.forward * 0.05f * Size : ChestPosition;
        public Vector3 HeadPosition => Chibi != null ? Chibi.HeadPosition : transform.TransformPoint(_lean + new Vector3(0f, 1.15f * Size, 0f));
        public Vector3 ChestPosition => transform.TransformPoint(_lean + new Vector3(0f, 0.72f * Size, 0f));
        float KitScale => 0.72f * Size;

        // ------------------------------------------------------------------ what happens (events)

        /// <summary>A player's cut the camera saw (or a key): the sword sweeps from where that cut starts (<paramref name="from"/>:
        /// the side of this fighter's body a slash starts from, +1 its right) to where it ends.</summary>
        public void Stroke(Cut cut, int from)
        {
            _arm = new ArmAction { Kind = ArmKind.Stroke, Cut = cut, From = from == 0 ? 1 : from, Start = _time, Duration = Duel.Travel(cut) + 0.4f };
        }

        /// <summary>Cut: the body snaps back, from a side (-1 its left, 1 its right, 0 straight).</summary>
        public void Hurt(int fromSide, float strength = 1f)
        {
            _hurt = Mathf.Max(_hurt, strength);
            _hurtSide = fromSide;
            Flash(new Color(1f, 0.35f, 0.3f), 0.7f * strength);
        }

        /// <summary>A cut into the shield (or blades meeting): a small push back.</summary>
        public void Blocked()
        {
            _flinch = 1f;
            Flash(new Color(0.75f, 0.9f, 1f), 0.35f);
        }

        /// <summary>Its cut went into a shield (Wii's recoil): the sword thrown up and back over the shoulder, the body
        /// jolted back, then the stance again (~0.6 s).</summary>
        public void Recoil()
        {
            _recoil = 1f;
            _flinch = 1.3f;
            if (_arm.Kind == ArmKind.Stroke) _arm.Kind = ArmKind.None;
            Flash(new Color(0.75f, 0.9f, 1f), 0.25f);
        }

        float _recoil, _blendUntil;

        /// <summary>A big happy moment: the sword up beside the head for a while.</summary>
        public void Cheer(float seconds = 2f) => _cheer = Mathf.Max(_cheer, seconds);

        /// <summary>A fencer's salute (the intro's close-up, the console polish of 2026-11-25): the hilt brought up to the
        /// chin, the blade straight up before the face, held a moment, then back to the guard.</summary>
        public void Salute(float seconds = 1.2f)
        {
            _salute = seconds;
            _saluteLength = seconds;
        }

        float _salute, _saluteLength;
        // footwork: the body's speed along its own forward (pushed back, stepping in), the stride's phase
        Vector3 _lastPos;
        bool _hasLast;
        float _speed, _stepPhase;

        // ------------------------------------------------------------------ following the rules

        /// <summary>What a player's body shows this frame (the camera's pose, or the keys').</summary>
        public struct Live
        {
            public Guard Shield;
            public float Lean, Duck, Jump;
            /// <summary>Where the sword hand is from its rest (body-relative, -1..1 each way): the sword leans a little with
            /// it.</summary>
            public Vector2 SwordHand;
            public bool ArmsUp;
        }

        /// <summary>A player's fighter: the live pose, the strokes, and the rules' state (hurt, staggered, the super, the
        /// fall, the end).</summary>
        public void FollowHuman(Duel d, int index, Live live, float dt)
        {
            var f = d.Fighters[index];
            bool broken = d.Phase == DuelPhase.Fighting && d.Time < f.ShieldBrokenUntil;
            bool teeter = d.Phase == DuelPhase.Fighting && d.RoomBehind(index) < Duel.TeeterZone && f.Act != Act.Falling;
            FollowPlayer(f.Act, f.ActTime, f.ActLength, f.Power, broken, teeter, live, dt);
        }

        /// <summary>A player's fighter from its act (the duel's, Showdown's hero): the live pose, the strokes, hurt,
        /// staggered, the super, the fall, the end; <paramref name="shieldBroken"/> its shield knocked aside.</summary>
        public void FollowPlayer(Act act, float actTime, float actLength, float power, bool shieldBroken, bool teeter, Live live, float dt)
        {
            _time += dt;
            float u = Mathf.Clamp01(actTime / Mathf.Max(0.01f, actLength));
            var lean = new Vector3(0.3f * live.Lean, -0.32f * live.Duck + 0.42f * live.Jump, 0f);
            float roll = 20f * live.Lean, pitch = 10f * live.Duck, yaw = 0f, crouch = 0.18f + 0.6f * live.Duck - 0.15f * live.Jump;
            var guard = shieldBroken ? Guard.Open : live.Shield;
            _face = Chibi.Face.Smile;
            bool flail = false, cheer = false;
            switch (act)
            {
                case Act.Staggered:
                    lean += new Vector3(0.12f * Mathf.Sin(actTime * 7f), 0f, -0.2f);
                    roll += 14f * Mathf.Sin(actTime * 5f);
                    pitch -= 10f;
                    guard = Guard.Open;
                    _face = Chibi.Face.Sad;
                    break;
                case Act.Hurt:
                    _face = Chibi.Face.Sad;
                    break;
                case Act.Frozen:
                    guard = Guard.Front;
                    _face = Chibi.Face.Sad;
                    break;
                case Act.Super:
                {
                    float rise = Mathf.Clamp01(actTime / Duel.SuperRise), dive = Mathf.Clamp01((actTime - Duel.SuperRise) / Duel.SuperDive);
                    lean = new Vector3(0f, 0.9f * Mathf.Sin(rise * Mathf.PI * 0.5f) * (1f - dive), 0.8f * Ease(dive));
                    pitch = -10f * rise + 35f * dive;
                    if (_arm.Kind != ArmKind.Strike || _arm.Cut != Cut.Smash)
                        _arm = new ArmAction { Kind = ArmKind.WindUp, Cut = Cut.Smash, From = 1, Start = _time, Duration = Duel.SuperRise };
                    if (dive > 0f && _arm.Kind == ArmKind.WindUp)
                        _arm = new ArmAction { Kind = ArmKind.Strike, Cut = Cut.Smash, From = 1, Start = _time, Duration = Duel.SuperDive };
                    _face = Chibi.Face.Grin;
                    guard = Guard.Open;
                    break;
                }
                case Act.Falling:
                case Act.Out:
                    flail = act == Act.Falling;
                    guard = Guard.Open;
                    _face = Chibi.Face.Sad;
                    break;
                case Act.Won:
                    cheer = true;
                    guard = Guard.Open;
                    _face = Chibi.Face.Happy;
                    break;
                case Act.Lost:
                    _face = Chibi.Face.Sad;
                    pitch = 14f;
                    guard = Guard.Open;
                    break;
            }
            if (cheer) _cheer = Mathf.Max(_cheer, 1f);
            if (live.ArmsUp && power >= 1f) _face = Chibi.Face.Grin;
            _teeter = Mathf.MoveTowards(_teeter, teeter ? 1f : 0f, dt * 4f);
            _liveSword = Vector2.Lerp(_liveSword, live.SwordHand, 1f - Mathf.Exp(-6f * dt));
            Compose(lean, roll, pitch, yaw, crouch, guard, false, flail, dt);
        }

        Vector2 _liveSword;

        /// <summary>The opponent's pose from what the rules say it's doing.</summary>
        public void FollowAi(Duel d, int index, float dt)
        {
            var f = d.Fighters[index];
            bool teeter = d.Phase == DuelPhase.Fighting && d.RoomBehind(index) < Duel.TeeterZone && f.Act != Act.Falling;
            FollowState(f.Act, f.ActTime, f.ActLength, f.Attack, f.Guard, d.Level.StrikeTime, d.Phase == DuelPhase.Rest, teeter, dt);
        }

        /// <summary>A computer fighter's pose from its act (the duel's opponent, Showdown's enemies): <paramref name="t"/> the
        /// time in it of <paramref name="length"/>, its cut, its stance guard, its strike's time, <paramref name="rest"/>
        /// between rounds, <paramref name="teeter"/> at the platform's edge.</summary>
        public void FollowState(Act act, float t, float length, DuelAttack a, Guard stance, float strikeTime, bool rest, bool teeter, float dt)
        {
            _time += dt;
            float len = Mathf.Max(0.01f, length);
            float u = Mathf.Clamp01(t / len);
            // the fencer's weave while it waits: a little side to side, never still
            var lean = new Vector3(Mathf.Sin(_time * 1.3f) * 0.04f, 0f, 0f);
            float roll = Mathf.Sin(_time * 1.3f) * 3f, pitch = 0f, yaw = 0f, crouch = 0.22f;
            var guard = stance;
            bool cover = false, flail = false;
            _face = Chibi.Face.Smile;
            if (_arm.Kind is ArmKind.WindUp or ArmKind.Strike && act is not (Act.WindUp or Act.Strike or Act.Impact)) _arm.Kind = ArmKind.None;
            switch (act)
            {
                case Act.WindUp:
                    // a feint turning the blade mid wind-up: glide to the new cut's pose
                    if (_arm.Kind == ArmKind.WindUp && _arm.Cut != a.Cut) _blendUntil = _time + 0.2f;
                    if (_arm.Kind != ArmKind.WindUp || _arm.Cut != a.Cut)
                        _arm = new ArmAction { Kind = ArmKind.WindUp, Cut = a.Cut, From = -a.Side, Start = _time - t, Duration = len };
                    _arm.Duration = len;
                    roll = 0f;
                    lean.x = 0f;
                    if (a.Cut is Cut.Chop or Cut.Smash or Cut.Cleave) { pitch = -8f * Ease(u); crouch = 0.15f; }
                    if (a.Cut is Cut.Sweep) crouch = 0.22f + 0.35f * Ease(u);
                    if (a.Cut is Cut.Thrust or Cut.Lunge) { lean.z = -0.12f * Ease(u); crouch = 0.3f + (a.Cut == Cut.Lunge ? 0.3f * Ease(u) : 0f); }
                    if (SwordCampaign.FromSide(a.Cut)) yaw = 26f * -a.Side * Ease(u) * (a.Cut == Cut.Spin ? 1.6f : 1f);
                    if (a.Cut is Cut.Bolt) pitch = -6f * Ease(u);
                    _face = a.Power ? Chibi.Face.Grin : Chibi.Face.Smile;
                    guard = a.Cut is Cut.Cleave or Cut.Smash ? Guard.Open : guard;
                    break;
                case Act.Strike:
                case Act.Impact:
                    if (_arm.Kind != ArmKind.Strike)
                        _arm = new ArmAction { Kind = ArmKind.Strike, Cut = a.Cut, From = -a.Side, Start = _time, Duration = Mathf.Max(0.06f, strikeTime) };
                    lean = new Vector3(0f, 0f, a.Cut == Cut.Lunge ? 0.45f : 0.2f);
                    roll = 0f;
                    if (SwordCampaign.FromSide(a.Cut)) yaw = -22f * -a.Side;
                    if (a.Cut is Cut.Chop or Cut.Smash or Cut.Cleave) pitch = 14f;
                    if (a.Cut is Cut.Sweep) crouch = 0.5f;
                    if (a.Cut == Cut.Spin) _spin = Mathf.Clamp01((_time - _arm.Start) / _arm.Duration) * 360f * -a.Side;
                    _face = Chibi.Face.Grin;
                    break;
                case Act.Recover:
                    if (_arm.Kind is ArmKind.Strike or ArmKind.None)
                        _arm = new ArmAction { Kind = ArmKind.Recover, Cut = a.Cut, From = -a.Side, Start = _time - t, Duration = len };
                    yaw = 6f * Mathf.Sin(u * Mathf.PI);
                    guard = Guard.Open;
                    break;
                case Act.Staggered:
                    lean = new Vector3(0.14f * Mathf.Sin(t * 7f), 0f, -0.22f);
                    roll = 16f * Mathf.Sin(t * 5f);
                    pitch = -10f;
                    guard = Guard.Open;
                    _face = Chibi.Face.Sad;
                    break;
                case Act.Hurt:
                    guard = Guard.Open;
                    break;
                case Act.Dizzy:
                    guard = Guard.Open;
                    roll = 14f * Mathf.Sin(t * 4.2f);
                    pitch = 8f + 5f * Mathf.Sin(t * 3.1f);
                    lean = new Vector3(0.1f * Mathf.Sin(t * 4.2f), 0f, -0.06f);
                    crouch = 0.35f;
                    _face = Chibi.Face.Happy;   // closed eyes: dizzy
                    break;
                case Act.Covering:
                    cover = true;
                    guard = Guard.Front;
                    crouch = 0.5f;
                    pitch = 14f;
                    lean = new Vector3(0f, 0f, -0.06f);
                    roll = 0f;
                    _face = Chibi.Face.Sad;
                    break;
                case Act.Blocking:
                    lean = new Vector3(0f, 0f, -0.06f);
                    break;
                case Act.Slipping:
                {
                    int side = _slipSide = _slipSide == 0 ? (Random.value < 0.5f ? -1 : 1) : _slipSide;
                    float k = Mathf.Sin(u * Mathf.PI);
                    lean = new Vector3(0.36f * side * k, 0f, 0f);
                    roll = 22f * side * k;
                    crouch = 0.22f + 0.2f * k;
                    break;
                }
                case Act.Taunt:
                    guard = Guard.Open;
                    _face = Chibi.Face.Grin;
                    _cheer = Mathf.Max(_cheer, 0.5f);
                    break;
                case Act.Throwing:
                    if (_arm.Kind != ArmKind.Strike)
                        _arm = new ArmAction { Kind = ArmKind.Strike, Cut = Cut.Bolt, From = 1, Start = _time, Duration = 0.2f };
                    lean = new Vector3(0f, 0f, 0.12f);
                    break;
                case Act.Frozen:
                    guard = Guard.Front;
                    lean = new Vector3(0f, 0f, -0.1f);
                    _face = Chibi.Face.Sad;
                    break;
                case Act.Falling:
                case Act.Out:
                    flail = act == Act.Falling;
                    guard = Guard.Open;
                    _face = Chibi.Face.Sad;
                    break;
                case Act.Won:
                    _face = Chibi.Face.Happy;
                    _cheer = Mathf.Max(_cheer, 1f);
                    guard = Guard.Open;
                    break;
                case Act.Lost:
                    _face = Chibi.Face.Sad;
                    guard = Guard.Open;
                    pitch = 14f;
                    break;
            }
            if (act != Act.Slipping) _slipSide = 0;
            if (act is not (Act.Strike or Act.Impact)) _spin = Mathf.MoveTowards(_spin, 0f, dt * 900f);
            if (rest) { guard = Guard.Open; _face = Chibi.Face.Smile; }
            _teeter = Mathf.MoveTowards(_teeter, teeter ? 1f : 0f, dt * 4f);
            Compose(lean, roll, pitch, yaw, crouch, guard, cover, flail, dt);
        }

        /// <summary>Between duels and on the map: the stance, a gentle weave.</summary>
        public void Idle(Guard guard, float dt)
        {
            _time += dt;
            _teeter = Mathf.MoveTowards(_teeter, 0f, dt * 4f);
            if (_arm.Kind is ArmKind.WindUp or ArmKind.Strike or ArmKind.Recover) _arm.Kind = ArmKind.None;
            _face = _cheer > 0.01f ? Chibi.Face.Happy : Chibi.Face.Smile;
            Compose(new Vector3(Mathf.Sin(_time * 1.3f) * 0.04f, 0f, 0f), Mathf.Sin(_time * 1.3f) * 3f, 0f, 0f, 0.2f, guard, false, false, dt);
        }

        int _slipSide;

        static float Ease(float u) => u * u * (3f - 2f * u);
        static float EaseOut(float u) => 1f - (1f - u) * (1f - u);

        // ------------------------------------------------------------------ the pose

        void Compose(Vector3 lean, float roll, float pitch, float yaw, float crouch, Guard guard, bool cover, bool flail, float dt)
        {
            if (Chibi == null) return;
            float k = 1f - Mathf.Exp(-14f * dt);
            _lean = Vector3.Lerp(_lean, lean, k);
            _roll = Mathf.Lerp(_roll, roll, k);
            _pitch = Mathf.Lerp(_pitch, pitch, k);
            _yaw = Mathf.Lerp(_yaw, yaw, k);
            _hurt = Mathf.MoveTowards(_hurt, 0f, dt * 3.5f);
            _flinch = Mathf.MoveTowards(_flinch, 0f, dt * 6f);
            _recoil = Mathf.MoveTowards(_recoil, 0f, dt * 1.6f);
            _cheer = Mathf.MoveTowards(_cheer, 0f, dt * 0.8f);
            if (_kitFlash > 0f)
            {
                _kitFlash = Mathf.MoveTowards(_kitFlash, 0f, dt * 3f);
                KitFlash(Color.white, _kitFlash);
            }

            Chibi.ResetPose();
            // footwork: shuffling steps while the body moves along the platform (pushed back, stepping in); not while
            // flailing in the air
            var pos = transform.localPosition;
            if (_hasLast && dt > 1e-4f)
            {
                float v = Vector3.Dot(pos - _lastPos, transform.localRotation * Vector3.forward) / dt;
                _speed = Mathf.Lerp(_speed, Mathf.Clamp(v, -4f, 4f), 1f - Mathf.Exp(-10f * dt));
            }
            _lastPos = pos;
            _hasLast = true;
            float moving = flail ? 0f : Mathf.Clamp01((Mathf.Abs(_speed) - 0.08f) / 0.3f);
            _stepPhase += Mathf.Abs(_speed) * dt * Mathf.PI * 2f * 3.2f;
            float stride = Mathf.Sin(_stepPhase) * moving;
            // the fencer's stance on bent knees, the sword foot forward, a little bounce
            float bounce = Mathf.Sin(_time * 5.5f) * 0.01f + Mathf.Abs(stride) * 0.018f;
            float knee = Mathf.Lerp(16f, 78f, Mathf.Clamp01(crouch));
            int front = SwordHand;
            Chibi.BendLeg(front, knee * 0.7f + 8f + 20f * stride, knee + 26f * Mathf.Max(0f, stride));
            Chibi.BendLeg(1 - front, knee * 0.4f - 6f - 20f * stride, knee * 0.8f + 26f * Mathf.Max(0f, -stride));
            float drop = Chibi.LegDrop(knee * 0.55f, knee);
            float hurt = Ease(Mathf.Clamp01(_hurt));
            float cheerBounce = _cheer > 0f ? Mathf.Abs(Mathf.Sin(_time * 6f)) * 0.1f * Mathf.Clamp01(_cheer) : 0f;
            // at the edge: rocking back and forth over it, arms windmilling
            float teeter = _teeter * Mathf.Sin(_time * 9f);
            var body = _lean + new Vector3(0f, -drop + bounce + cheerBounce, -0.08f * hurt - 0.05f * _flinch);
            _body.localPosition = body;
            _body.localRotation = Quaternion.Euler(-12f * teeter * _teeter, _spin, 0f);
            Chibi.TurnSpine(_yaw, _pitch - 15f * hurt - 6f * _flinch, _roll - 10f * hurt * _hurtSide);
            Chibi.TurnHead(-_yaw * 0.4f - 6f * hurt * _hurtSide, -_pitch * 0.3f - 10f * hurt);

            // the sword arm: the stance's place, then the action on top; the blade's direction and flat with it
            int s = SwordHand;
            float sx = s == 1 ? 1f : -1f;
            var sh = Shoulder(s);
            var chest = new Vector3(0f, 0.68f, 0.06f) * Size;
            Stance(sh, sx, out var hand, out var blade, out var flat);
            hand += new Vector3(_liveSword.x * 0.12f * sx, _liveSword.y * 0.1f, 0f) * Size;
            float w = 0f;
            if (_arm.Kind != ArmKind.None)
            {
                float u = Mathf.Clamp01((_time - _arm.Start) / Mathf.Max(0.01f, _arm.Duration));
                ActionPose(_arm, u, sh, chest, sx, out var ah, out var ab, out var af, out w);
                hand = Vector3.Lerp(hand, ah, w);
                blade = Vector3.Slerp(blade, ab, w);
                flat = Vector3.Slerp(flat, af, w);
                if (_arm.Kind == ArmKind.Stroke && u >= 1f) _arm.Kind = ArmKind.None;
                if (_arm.Kind == ArmKind.Recover && u >= 1f) _arm.Kind = ArmKind.None;
            }
            if (_salute > 0f)
            {
                // the salute: the hilt up to the chin, the blade straight up before the face
                float since = _saluteLength - _salute;
                float sal = Ease(Mathf.Clamp01(Mathf.Min(since / 0.22f, _salute / 0.3f)));
                if (_arm.Kind == ArmKind.None)
                {
                    hand = Vector3.Lerp(hand, sh + new Vector3(-sx * 0.17f, 0.1f, 0.22f) * Size, sal);
                    blade = Vector3.Slerp(blade, new Vector3(0f, 1f, 0.06f).normalized, sal);
                    flat = Vector3.Slerp(flat, Vector3.right, sal);
                }
                _salute = Mathf.Max(0f, _salute - dt);
            }
            if (_cheer > 0.01f && _arm.Kind == ArmKind.None)
            {
                float pump = Mathf.Abs(Mathf.Sin(_time * 6f)) * 0.08f;
                float c = Ease(Mathf.Clamp01(_cheer * 1.5f));
                hand = Vector3.Lerp(hand, sh + new Vector3(sx * 0.24f, 0.24f + pump, 0.16f) * Size, c);
                blade = Vector3.Slerp(blade, new Vector3(sx * 0.3f, 1f, 0.2f).normalized, c);
            }
            if (_recoil > 0.01f)
            {
                // Wii's recoil: the blade bounced off the shield, thrown up and back over the sword shoulder, then brought
                // back to the stance
                float r = Ease(Mathf.Clamp01(_recoil * 1.6f));
                hand = Vector3.Lerp(hand, sh + new Vector3(sx * 0.2f, 0.22f, -0.08f) * Size, r);
                blade = Vector3.Slerp(blade, new Vector3(sx * 0.35f, 0.8f, -0.5f).normalized, r);
            }
            if (flail || _teeter > 0.05f)
            {
                // windmilling: the hands circle beside the body
                float a = _time * (flail ? 14f : 11f);
                float amount = flail ? 1f : _teeter;
                hand = Vector3.Lerp(hand, sh + new Vector3(sx * 0.32f, 0.1f + 0.22f * Mathf.Sin(a), 0.22f * Mathf.Cos(a)) * Size, amount);
                blade = Vector3.Slerp(blade, new Vector3(sx * 0.6f, Mathf.Sin(a), Mathf.Cos(a)).normalized, amount * 0.7f);
            }
            // a feint's turn (or the recoil) glides between the two poses instead of jumping
            bool driven = _arm.Kind != ArmKind.None && w > 0.5f && _time >= _blendUntil && _recoil <= 0.01f;
            if (!_started || driven) { _hand = hand; _blade = blade; _flat = flat; }
            else
            {
                float e = 1f - Mathf.Exp(-16f * dt);
                _hand = Vector3.Lerp(_hand, hand, e);
                _blade = Vector3.Slerp(_blade, blade, e);
                _flat = Vector3.Slerp(_flat, flat, e);
            }
            Chibi.ReachArm(s, _body.TransformPoint(_hand), _body.TransformDirection(new Vector3(sx * 0.6f, -1f, -0.3f)));

            // the shield arm: where the guard is (a cover: tight in front, the body behind it)
            int o = 1 - s;
            float ox = -sx;
            var osh = Shoulder(o);
            Vector3 shieldHand, face, shieldUp;
            switch (cover ? Guard.Front : guard)
            {
                case Guard.High:
                    shieldHand = osh + new Vector3(-ox * 0.06f, 0.3f, 0.14f) * Size;
                    face = new Vector3(0f, 1f, 0.3f).normalized;
                    shieldUp = Vector3.forward;
                    break;
                case Guard.Front:
                    shieldHand = osh + new Vector3(-ox * (cover ? 0.2f : 0.16f), cover ? 0.02f : -0.06f, cover ? 0.22f : 0.28f) * Size;
                    face = new Vector3(0f, 0.05f, 1f).normalized;
                    shieldUp = Vector3.up;
                    break;
                default:
                    shieldHand = osh + new Vector3(ox * 0.1f, -0.34f, 0.14f) * Size;
                    face = new Vector3(ox * 0.6f, 0f, 1f).normalized;
                    shieldUp = Vector3.up;
                    break;
            }
            if (flail || _teeter > 0.05f)
            {
                float a = _time * (flail ? 14f : 11f) + 1.6f;
                float amount = flail ? 1f : _teeter;
                shieldHand = Vector3.Lerp(shieldHand, osh + new Vector3(ox * 0.32f, 0.1f + 0.22f * Mathf.Sin(a), 0.22f * Mathf.Cos(a)) * Size, amount);
            }
            if (_arm.Kind is ArmKind.Stroke or ArmKind.WindUp or ArmKind.Strike && _arm.Cut is Cut.Cleave or Cut.Smash)
            {
                // two hands on the sword: the shield arm comes to the hilt
                float u = Mathf.Clamp01((_time - _arm.Start) / Mathf.Max(0.01f, _arm.Duration));
                float two = _arm.Kind == ArmKind.Stroke ? 1f - Ease(Mathf.Clamp01((u - 0.7f) / 0.3f)) : 1f;
                shieldHand = Vector3.Lerp(shieldHand, _hand + new Vector3(-sx * 0.06f, -0.05f, 0f) * Size, two);
                face = Vector3.Slerp(face, new Vector3(ox, 0f, 0.3f).normalized, two);
            }
            float se = !_started ? 1f : 1f - Mathf.Exp(-22f * dt);
            _shieldHand = Vector3.Lerp(_shieldHand, shieldHand, se);
            _shieldFace = Vector3.Slerp(_shieldFace, face, se);
            Chibi.ReachArm(o, _body.TransformPoint(_shieldHand), _body.TransformDirection(new Vector3(ox * 0.6f, -1f, -0.3f)));
            _started = true;
            Posed = true;
            Chibi.SetFace(_hurt > 0.3f ? Chibi.Face.Sad : _face);

            // the sword in the sword hand, along its blade direction; the shield on the other hand, facing where it guards
            if (_sword != null)
            {
                var bladeW = _body.TransformDirection(_blade).normalized;
                var flatW = _body.TransformDirection(_flat);
                flatW = (flatW - bladeW * Vector3.Dot(flatW, bladeW)).normalized;
                if (flatW.sqrMagnitude < 1e-4f) flatW = Vector3.Cross(bladeW, _body.up).normalized;
                _sword.SetPositionAndRotation(Chibi.HandCenter(s), Quaternion.LookRotation(flatW, bladeW));
                _sword.localScale = Vector3.one * KitScale;
            }
            if (_shield != null)
            {
                var faceW = _body.TransformDirection(_shieldFace).normalized;
                var upW = _body.TransformDirection(shieldUp);
                _shield.SetPositionAndRotation(Chibi.HandCenter(o) + faceW * 0.05f * Size, Quaternion.LookRotation(faceW, upW));
                _shield.localScale = new Vector3(o == 0 ? -1f : 1f, 1f, 1f) * 0.85f * Size;
            }
            _cape?.Step(_body, Chibi, dt);
        }

        /// <summary>A shoulder in the body's frame (at this fighter's size).</summary>
        Vector3 Shoulder(int s) => new Vector3(s == 0 ? -0.2f : 0.2f, 0.86f, 0.02f) * Size;

        /// <summary>The stance: the sword hand low and forward, the blade up and forward, a little out.</summary>
        void Stance(Vector3 sh, float sx, out Vector3 hand, out Vector3 blade, out Vector3 flat)
        {
            hand = sh + new Vector3(-sx * 0.04f, -0.26f, 0.26f) * Size;
            blade = new Vector3(sx * 0.22f, 0.78f, 0.58f).normalized;
            flat = Vector3.right;
        }

        /// <summary>Where a cut starts (drawn back) and ends (followed through), in the body's frame: the hand, the blade's
        /// direction, the flat's normal. <paramref name="from"/>: the side of the body a cut from the side starts from.</summary>
        void CutPoses(Cut cut, int from, Vector3 sh, Vector3 chest, float sx, out Vector3 backHand, out Vector3 backBlade,
                      out Vector3 endHand, out Vector3 endBlade, out Vector3 flat, out Vector3 bulge)
        {
            float o = from >= 0 ? 1f : -1f;
            float S = Size;
            bulge = Vector3.zero;
            switch (cut)
            {
                case Cut.Chop:
                case Cut.Cleave:
                case Cut.Smash:
                {
                    // over the shoulder (the arm won't reach over the big head: beside it), down and forward through
                    float big = cut == Cut.Smash ? 1.2f : 1f;
                    backHand = sh + new Vector3(sx * 0.06f - (cut == Cut.Cleave ? sx * 0.14f : 0f), 0.3f * big, -0.04f) * S;
                    backBlade = new Vector3(sx * 0.12f, 0.62f, -0.78f).normalized;
                    endHand = sh + new Vector3(-sx * 0.12f, -0.26f, 0.44f) * S;
                    endBlade = new Vector3(0f, -0.5f, 0.86f).normalized;
                    flat = Vector3.right;
                    bulge = new Vector3(0f, 0.18f, 0.22f) * S;
                    break;
                }
                case Cut.Thrust:
                case Cut.Lunge:
                    backHand = sh + new Vector3(-sx * 0.02f, -0.26f, -0.12f) * S;
                    backBlade = new Vector3(0f, 0.12f, 1f).normalized;
                    endHand = chest + new Vector3(sx * 0.04f, 0.06f, 0.62f) * S;
                    endBlade = new Vector3(0f, 0.02f, 1f);
                    flat = Vector3.up;
                    break;
                case Cut.Sweep:
                    backHand = chest + new Vector3(o * 0.46f, -0.36f, -0.04f) * S;
                    backBlade = new Vector3(o * 0.9f, -0.3f, -0.3f).normalized;
                    endHand = chest + new Vector3(-o * 0.4f, -0.42f, 0.36f) * S;
                    endBlade = new Vector3(-o * 0.9f, -0.3f, 0.45f).normalized;
                    flat = Vector3.up;
                    bulge = new Vector3(0f, 0f, 0.34f) * S;
                    break;
                case Cut.Bolt:
                    // the staff raised, then pointed at the hero (the ball flies from its tip)
                    backHand = sh + new Vector3(sx * 0.08f, 0.26f, 0.02f) * S;
                    backBlade = new Vector3(0f, 1f, -0.12f).normalized;
                    endHand = chest + new Vector3(sx * 0.1f, 0.14f, 0.5f) * S;
                    endBlade = new Vector3(0f, 0.45f, 0.9f).normalized;
                    flat = Vector3.right;
                    break;
                default:   // Slash, Spin, Fire: out to the side, across through the middle
                    backHand = chest + new Vector3(o * 0.46f, 0.12f, -0.04f) * S;
                    backBlade = new Vector3(o * 0.88f, 0.22f, -0.42f).normalized;
                    endHand = chest + new Vector3(-o * 0.42f, 0.0f, 0.36f) * S;
                    endBlade = new Vector3(-o * 0.86f, 0.06f, 0.5f).normalized;
                    flat = Vector3.up;
                    bulge = new Vector3(0f, 0f, 0.36f) * S;
                    break;
            }
        }

        void ActionPose(ArmAction a, float u, Vector3 sh, Vector3 chest, float sx, out Vector3 hand, out Vector3 blade, out Vector3 flat, out float weight)
        {
            CutPoses(a.Cut, a.From, sh, chest, sx, out var backHand, out var backBlade, out var endHand, out var endBlade, out flat, out var bulge);
            Stance(sh, sx, out var restHand, out var restBlade, out _);
            weight = 1f;
            switch (a.Kind)
            {
                case ArmKind.WindUp:
                {
                    float k = Ease(u);
                    hand = Vector3.Lerp(restHand, backHand, k);
                    blade = Vector3.Slerp(restBlade, backBlade, k);
                    // a power cut's tell trembles at its end
                    if (SwordCampaign.IsPower(a.Cut)) hand += new Vector3(Mathf.Sin(_time * 60f), Mathf.Cos(_time * 53f), 0f) * 0.012f * k * Size;
                    break;
                }
                case ArmKind.Strike:
                {
                    float k = EaseOut(u);
                    hand = Vector3.Lerp(backHand, endHand, k) + bulge * (4f * k * (1f - k));
                    blade = Vector3.Slerp(backBlade, endBlade, k);
                    break;
                }
                case ArmKind.Recover:
                {
                    float k = Ease(u);
                    hand = Vector3.Lerp(endHand, restHand, k);
                    blade = Vector3.Slerp(endBlade, restBlade, k);
                    weight = 1f - k;
                    break;
                }
                default:
                {
                    // a player's stroke: a blink to where it starts, the cut through in its travel time, held, then back
                    float travel = Duel.Travel(a.Cut), total = Mathf.Max(0.01f, a.Duration);
                    float t = u * total;
                    if (t < 0.05f)
                    {
                        float k = t / 0.05f;
                        hand = Vector3.Lerp(restHand, backHand, k);
                        blade = Vector3.Slerp(restBlade, backBlade, k);
                    }
                    else if (t < 0.05f + travel)
                    {
                        float k = EaseOut((t - 0.05f) / travel);
                        hand = Vector3.Lerp(backHand, endHand, k) + bulge * (4f * k * (1f - k));
                        blade = Vector3.Slerp(backBlade, endBlade, k);
                    }
                    else
                    {
                        float k = Ease(Mathf.Clamp01((t - 0.05f - travel - 0.08f) / Mathf.Max(0.05f, total - 0.13f - travel)));
                        hand = Vector3.Lerp(endHand, restHand, k);
                        blade = Vector3.Slerp(endBlade, restBlade, k);
                        weight = 1f - k;
                    }
                    break;
                }
            }
        }

        /// <summary>Is the sword sweeping through a cut right now (for its trail)?</summary>
        public bool Cutting
        {
            get
            {
                if (_arm.Kind == ArmKind.Strike) return true;
                if (_arm.Kind != ArmKind.Stroke) return false;
                float t = _time - _arm.Start;
                return t > 0.03f && t < 0.08f + Duel.Travel(_arm.Cut);
            }
        }

        /// <summary>The cut being swung (for the trail's colour).</summary>
        public Cut CurrentCut => _arm.Cut;

        // ------------------------------------------------------------------ the cape

        /// <summary>
        /// A cape of cloth (Superboks!'s): a grid of points hanging from the back of the shoulders (pinned to the spine's
        /// frame), pulled down and back, kept their distance apart, pushed out of the body; drawn both sides (outside the
        /// colour, inside darker). 7 x 9 points, two passes a frame.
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
                var l = colour.linear;
                var dk = (colour * 0.6f).linear;
                _table[22] = new Vector4(l.r, l.g, l.b, 0.2f);
                _table[23] = new Vector4(dk.r, dk.g, dk.b, 0.1f);
                _block.SetVectorArray("_Regions", _table);
                _renderer.SetPropertyBlock(_block);
            }

            public void SeeThrough(Material depth, Material colour) =>
                _renderer.sharedMaterials = depth != null ? new[] { depth, colour } : new[] { colour };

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
                            var rel = _p[i] - chest;
                            float behind = Vector3.Dot(rel, back);
                            if (behind < 0.16f * _size) _p[i] += back * (0.16f * _size - behind);
                        }
                }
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
