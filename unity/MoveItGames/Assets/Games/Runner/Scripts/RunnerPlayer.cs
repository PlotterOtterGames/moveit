using System;
using UnityEngine;

namespace MoveIt.Games.Runner
{
    /// <summary>
    /// Dino: where he is (his lane, the jump, the slide) and how he shows it. He is the player's mirror: between the lanes and between
    /// the moves he shifts, sinks and stretches with the body (<see cref="RunnerInput.Aside"/>, <see cref="RunnerInput.Up"/>), so there is never a
    /// moment in which one moves and nothing answers. He stays at z = 0; the world comes to him.
    /// </summary>
    public sealed class RunnerPlayer : MonoBehaviour
    {
        public enum Mood { Title, Ready, Running, Down, Cheering, Dancing }

        [SerializeField] Transform visual;
        [SerializeField] Animator animator;
        [SerializeField] SkinnedMeshRenderer skin;

        // sideways: off at once, easing in
        const float LaneSnap = 19f, LaneLeast = 9f;
        const float RunClipSpeed = 9.5f;                 // the speed (m/s) at which the Run clip's feet stay on the ground
        const float JumpClip = 20f / 30f;
        const float AsideMost = 0.36f, AsideFollows = 0.5f;
        const float FlipChance = 0.2f;

        public float RunSpeed { get; set; }
        /// <summary>The rules' place: the lane (and on the way to it), the feet's height, how high he reaches.</summary>
        public float X { get; private set; }
        public float FeetY { get; private set; }
        public float Top => FeetY + (IsSliding ? RunnerRules.SlideHeight : RunnerRules.StandHeight);
        public bool InAir => _jump >= 0f;
        public bool IsSliding { get; private set; }
        public Mood Current { get; private set; }
        public bool Tripping => _trip > 0f;
        /// <summary>Where he is drawn (the lane and the body's own shift).</summary>
        public Vector3 Shown => new Vector3(X + _aside, FeetY, 0f);
        public Animator Animator => animator;

        public event Action<Vector3> Footstep, Landed, TookOff;
        public event Action<Vector3, float> LaneChanged;

        float _jump = -1f, _slideUntil, _kept, _targetX, _aside, _sink, _trip, _flash;
        bool _duckedInAir;
        float _yaw, _roll, _pitch, _stretch = 1f, _stretchSpeed;
        string _state;
        float _stateTime, _titleClock, _lastRunPhase, _nextBlink = 2f, _blinkUntil;
        Transform[] _eyes;
        MaterialPropertyBlock _block;
        static readonly int FlashId = Shader.PropertyToID("_Flash");

        void Awake()
        {
            _block = new MaterialPropertyBlock();
            if (visual == null) return;
            _eyes = new[] { Find("Eye.L"), Find("Eye.R") };
        }

        Transform Find(string name)
        {
            foreach (var t in visual.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        /// <summary>What he does outside the run.</summary>
        public void Show(Mood mood)
        {
            Current = mood;
            if (animator == null) return;
            switch (mood)
            {
                case Mood.Title: _titleClock = 0f; Play("Idle", 1f, 0.3f); break;
                case Mood.Ready: Play("Ready", 1f, 0.2f); break;
                case Mood.Down: Play("Hit", 1f, 0.03f); break;
                case Mood.Cheering: Play("Cheer", 1f, 0.2f); break;
                case Mood.Dancing: Play("Dance", 1f, 0.25f); break;
            }
        }

        public void ResetPlayer()
        {
            _jump = -1f;
            _slideUntil = _kept = _targetX = _aside = _sink = _trip = _flash = 0f;
            _duckedInAir = IsSliding = false;
            FeetY = X = 0f;
            transform.position = Vector3.zero;
        }

        public void FaceAway() => _yaw = 0f;

        /// <summary>One frame of moving: <paramref name="speed"/> 0 on the title, where he hops and ducks on the spot.</summary>
        public void Tick(float dt, RunnerInput input, bool running = true)
        {
            if (running) Current = Mood.Running;
            Move(dt, running ? input.Lane : 0, input.Jump, input.Duck);
            // the body between the moves
            bool mirror = input.ByCamera;
            _aside = Mathf.Lerp(_aside, mirror ? Mathf.Clamp(input.Aside * AsideFollows, -AsideMost, AsideMost) : 0f, 1f - Mathf.Exp(-22f * dt));
            _sink = Mathf.Lerp(_sink, mirror && !InAir && !IsSliding ? Mathf.Clamp(-input.Up * 0.9f, 0f, 0.22f) : 0f, 1f - Mathf.Exp(-30f * dt));
        }

        /// <summary>The rules' part (tests drive it without a camera).</summary>
        public void Move(float dt, int lane, bool jump, bool duck)
        {
            float target = lane * RunnerRules.LaneWidth;
            if (!Mathf.Approximately(target, _targetX))
            {
                GameAudio.Sfx("whoosh", 0.45f);
                LaneChanged?.Invoke(Shown, Mathf.Sign(target - _targetX));
                _targetX = target;
            }
            X = Mathf.MoveTowards(X, _targetX, Mathf.Max(LaneLeast, Mathf.Abs(_targetX - X) * LaneSnap) * dt);

            if (jump) _kept = RunnerRules.JumpKept;
            else _kept -= dt;
            if (_kept > 0f && !InAir)
            {
                _kept = 0f;
                _jump = 0f;
                _slideUntil = 0f;
                _duckedInAir = false;
                GameAudio.Sfx("jump", 0.9f);
                _stretchSpeed += 5.5f;
                TookOff?.Invoke(Shown);
                Play(UnityEngine.Random.value < FlipChance && Current == Mood.Running ? "Flip" : "Jump", JumpClip / RunnerRules.JumpTime, 0.02f, restart: true);
            }
            if (InAir)
            {
                if (duck) _duckedInAir = true;
                _jump += _duckedInAir ? dt * RunnerRules.FastFall : dt;
                FeetY = RunnerRules.JumpAt(_jump);
                if (_jump >= RunnerRules.JumpTime)
                {
                    _jump = -1f;
                    FeetY = 0f;
                    _duckedInAir = false;
                    GameAudio.Sfx("land", 0.6f);
                    _stretchSpeed -= 6f;
                    Landed?.Invoke(Shown);
                    // (a jump kept for now goes off next frame)
                }
            }
            if (duck && !InAir) _slideUntil = Time.time + RunnerRules.SlideLeast;
            bool was = IsSliding;
            IsSliding = !InAir && Time.time < _slideUntil;
            if (IsSliding && !was) GameAudio.Sfx("slide", 0.6f);
            if (_trip > 0f) _trip -= dt;
        }

        /// <summary>He ran into something but his eggs saved him: three stumbling steps, white for a moment.</summary>
        public void Trip()
        {
            _trip = RunnerRules.TripSeconds;
            _flash = 1f;
            _jump = -1f;
            FeetY = 0f;
            _slideUntil = 0f;
            IsSliding = false;
            _stretchSpeed -= 5f;
            Play("Trip", 24f / 30f / RunnerRules.TripSeconds, 0.03f, restart: true);
        }

        public void Flash() => _flash = 1f;

        void Animate()
        {
            if (animator == null) return;
            bool moving = Current == Mood.Running;
            if (InAir)
            {
                if (_state != "Jump" && _state != "Flip") Play("Jump", 1f, 0.03f, restart: true);
                animator.speed = JumpClip / RunnerRules.JumpTime * (_duckedInAir ? RunnerRules.FastFall : 1f);
            }
            else if (_trip > 0f) { }
            else if (IsSliding) Play("Slide", 1f, 0.05f);
            else if (moving)
            {
                Play("Run", Mathf.Max(0.7f, RunSpeed / RunClipSpeed), 0.07f);
                var info = animator.GetCurrentAnimatorStateInfo(0);
                if (!info.IsName("Run")) return;
                float phase = Mathf.Repeat(info.normalizedTime, 1f);
                if (Crossed(_lastRunPhase, phase, 0.02f) || Crossed(_lastRunPhase, phase, 0.52f))
                    Footstep?.Invoke(Shown + new Vector3(phase < 0.5f ? -0.25f : 0.25f, 0f, 0.05f));
                _lastRunPhase = phase;
            }
            else if (Current == Mood.Title && _state is "Jump" or "Flip" or "Slide") Play("Idle", 1f, 0.12f);
        }

        static bool Crossed(float before, float now, float mark) => before <= now ? before < mark && now >= mark : before < mark || now >= mark;

        void Play(string state, float speed, float fade, bool restart = false)
        {
            animator.speed = speed;
            if (_state == state && !restart) return;
            _state = state;
            _stateTime = 0f;
            animator.CrossFadeInFixedTime(state, fade, 0, 0f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _stateTime += dt;
            Animate();
            if (animator != null && !InAir && !IsSliding)
            {
                if (Current == Mood.Title)
                {
                    // waiting: a look around, now and then a wave at whoever is there
                    _titleClock += dt;
                    if (_state == "Idle" && _stateTime > 4.5f) Play(_titleClock > 7f && UnityEngine.Random.value < 0.6f ? "Wave" : "LookAround", 1f, 0.35f);
                    else if (_state is "Wave" or "LookAround" && _stateTime > 3f) Play("Idle", 1f, 0.35f);
                }
                else if (Current == Mood.Down && _state == "Hit" && _stateTime > 1.15f) Play("Dizzy", 1f, 0.2f);
            }
            if (visual == null) return;
            transform.position = new Vector3(X + _aside, 0f, 0f);
            visual.localPosition = new Vector3(0f, FeetY, 0f);
            // springy height; the body's own dip on top. Wider as he gets lower
            _stretchSpeed += ((1f - _stretch) * 320f - _stretchSpeed * 17f) * dt;
            _stretch = Mathf.Clamp(_stretch + _stretchSpeed * dt, 0.74f, 1.28f);
            float tall = Mathf.Max(0.6f, _stretch - _sink), wide = 1f / Mathf.Sqrt(tall);
            visual.localScale = new Vector3(wide, tall, wide);
            // he faces the player except while he runs; leans into a change of lane
            bool away = Current is Mood.Ready or Mood.Running;
            float toGo = Current == Mood.Running ? _targetX - X : 0f;
            _yaw = Mathf.LerpAngle(_yaw, away ? Mathf.Clamp(toGo * 13f, -24f, 24f) : 180f, 1f - Mathf.Exp(-(away ? 14f : 6f) * dt));
            _roll = Mathf.Lerp(_roll, Mathf.Clamp(-toGo * 9f - _aside * 22f, -15f, 15f), 1f - Mathf.Exp(-14f * dt));
            _pitch = Mathf.Lerp(_pitch, Current == Mood.Running && !InAir ? Mathf.InverseLerp(9f, 20f, RunSpeed) * 6f : 0f, 1f - Mathf.Exp(-4f * dt));
            visual.localRotation = Quaternion.Euler(_pitch, _yaw, away ? _roll : -_roll);
            if (skin != null)
            {
                _flash = Mathf.Max(0f, _flash - dt * 5f);
                _block.SetFloat(FlashId, _flash * 0.85f);
                skin.SetPropertyBlock(_block);
            }
        }

        void LateUpdate()
        {
            if (_eyes == null || _eyes[0] == null) return;
            _nextBlink -= Time.deltaTime;
            if (_nextBlink <= 0f)
            {
                _blinkUntil = Time.time + 0.12f;
                _nextBlink = UnityEngine.Random.Range(1.8f, 4.6f);
            }
            if (Time.time < _blinkUntil)
                foreach (var e in _eyes)
                    if (e != null && e.localScale.x > 0.5f) e.localScale = new Vector3(e.localScale.x, e.localScale.y * 0.08f, e.localScale.z);
        }
    }
}
