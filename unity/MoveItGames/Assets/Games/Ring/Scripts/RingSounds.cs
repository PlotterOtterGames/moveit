using UnityEngine;

namespace MoveIt.Games.Ring
{
    /// <summary>
    /// What a bout sounds like (2026-12-16), after Wii Sports Boxing: no music, a swish the moment a punch leaves, one sound for
    /// each size of hit (a bright slap, a thump, a boom), a dry thud for a block, everything lower while time is slowed, and a
    /// crowd that murmurs and gets louder with every clean hit. The sounds: tools/music/ring_sfx.py.
    /// </summary>
    public sealed class RingSounds
    {
        readonly AudioSource _crowd;
        float _excited, _oohAt = -10f, _slowAt = -10f;
        // loaded as the scene starts: the first punch of each kind mustn't wait for its sound
        static readonly string[] Names =
        {
            "swish", "swish_hook", "swish_up", "by", "hit_small", "hit_mid", "hit_big", "hit_counter", "body", "block", "slow", "mat", "bell", "bell_ko", "ooh", "cheer",
        };
        readonly AudioClip[] _kept = new AudioClip[Names.Length];

        /// <summary>Every sound is there (tests).</summary>
        public bool Complete => _crowd.clip != null && System.Array.TrueForAll(_kept, c => c != null);

        /// <summary>How worked up the crowd is (0..1; tests).</summary>
        public float Excited => _excited;

        public RingSounds(GameObject on)
        {
            for (int i = 0; i < Names.Length; i++) _kept[i] = Resources.Load<AudioClip>("Sfx/ring_" + Names[i]);
            _crowd = on.AddComponent<AudioSource>();
            _crowd.clip = Resources.Load<AudioClip>("Sfx/ring_crowd");
            _crowd.loop = true;
            _crowd.playOnAwake = false;
            _crowd.spatialBlend = 0f;
            _crowd.volume = 0f;
            if (_crowd.clip != null) _crowd.Play();
        }

        static void Play(string name, float volume, float pitch = 1f) => GameAudio.Sfx("ring_" + name, volume, pitch, 0.05f);

        /// <summary>Something happened in the bout, which runs at <paramref name="speed"/> (1, less in a slow moment);
        /// <paramref name="two"/>: both are people, neither is "the other".</summary>
        public void On(in FightEvent e, float speed, bool two = false)
        {
            float low = Mathf.Lerp(0.72f, 1f, speed);
            bool them = e.Fighter == 1 && !two;
            switch (e.Kind)
            {
                case FightEventKind.Thrown:
                    // the other's a little lower and quieter: your own are the ones you feel
                    Play(e.Punch == PunchKind.Hook ? "swish_hook" : e.Punch == PunchKind.Uppercut ? "swish_up" : "swish",
                        // (a person's is heard as it's first seen, before the hand is at its quickest: what it shows by then counts more)
                        (them ? 0.22f : 0.34f) * Mathf.Lerp(0.5f, 1f, them ? e.Strength : e.Strength * 1.8f), (them ? 0.86f : 1f) * Mathf.Lerp(0.92f, 1.1f, e.Strength) * low);
                    break;
                case FightEventKind.Landed:
                    Landed(e, them ? low * 0.9f : low);
                    break;
                case FightEventKind.Blocked:
                    Play("block", Mathf.Lerp(0.5f, 0.8f, e.Strength), (them ? 0.94f : 1.04f) * low);
                    break;
                case FightEventKind.Knockdown:
                    Play("hit_big", 1f, 0.85f);
                    Play("cheer", 0.75f);
                    _excited = 1f;
                    break;
                case FightEventKind.Count:
                    GameAudio.Sfx("count", 0.5f);
                    break;
                case FightEventKind.GotUp:
                    Play("ooh", 0.45f, 1.1f);
                    break;
                case FightEventKind.RoundStart:
                    Play("bell", 0.6f);
                    break;
                case FightEventKind.RoundEnd:
                case FightEventKind.KnockedOut:
                    Play("bell_ko", 0.65f);
                    if (e.Kind == FightEventKind.KnockedOut) Play("cheer", 0.8f, 1.05f);
                    break;
            }
        }

        void Landed(in FightEvent e, float pitch)
        {
            // a tap is a light, high pat; the harder, the louder and the deeper
            float hard = Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(e.Damage / 8f));
            pitch *= Mathf.Lerp(1.14f, 1f, Mathf.Clamp01(e.Damage / 4f));
            if (e.Body) Play("body", 0.8f * hard, pitch);
            switch (e.Class)
            {
                case HitClass.Small:
                    if (e.Body) break;
                    Play("hit_small", 0.7f * hard, pitch);
                    if (e.Damage > 2f) Play("hit_mid", Mathf.Lerp(0.2f, 0.55f, (e.Damage - 2f) / 3f), pitch);  // a hard one has some weight under its slap
                    break;
                case HitClass.Medium: if (!e.Body) Play("hit_mid", 0.85f * hard, pitch); break;
                case HitClass.Big: Play("hit_big", (e.Body ? 0.75f : 1f) * Mathf.Lerp(0.75f, 1f, (e.Damage - RingRules.BigFrom) / 8f), pitch * Mathf.Lerp(1.06f, 0.95f, (e.Damage - RingRules.BigFrom) / 8f)); break;
                default: Play("hit_counter", 1f, pitch); break;
            }
            _excited = Mathf.Min(1f, _excited + (e.Class == HitClass.Small ? 0.06f : e.Class == HitClass.Medium ? 0.16f : 0.35f));
            if (e.Class >= HitClass.Big && Time.unscaledTime - _oohAt > 1.3f)
            {
                _oohAt = Time.unscaledTime;
                Play("ooh", 0.5f);
            }
        }

        /// <summary>A punch goes past the one it was meant for.</summary>
        public void Past() => Play("by", 0.6f);

        /// <summary>Gloves together before the bout.</summary>
        public void Touch() => Play("block", 0.6f, 1.12f);

        /// <summary>A boss comes: the crowd's on its feet.</summary>
        public void Boss()
        {
            Play("bell_ko", 0.7f);
            Play("cheer", 0.7f);
            _excited = 1f;
        }

        /// <summary>Someone lands on the mat.</summary>
        public void Mat() => Play("mat", 0.95f);

        /// <summary>Every frame: the crowd, and the sinking sound as a slow moment starts.</summary>
        public void Step(float real, float speed, bool waiting)
        {
            if (speed < 0.6f && Time.unscaledTime - _slowAt > 1.5f)
            {
                _slowAt = Time.unscaledTime;
                Play("slow", speed < 0.3f ? 0.7f : 0.45f);
            }
            _excited = Mathf.Max(0f, _excited - real * 0.22f);
            float level = (waiting ? 0.05f : 0.1f + 0.3f * _excited) * GameAudio.SfxVolume;
            _crowd.volume = Mathf.MoveTowards(_crowd.volume, level, real * 0.8f);
            _crowd.pitch = Mathf.MoveTowards(_crowd.pitch, Mathf.Lerp(0.8f, 1f, speed), real * 3f);
        }
    }
}
