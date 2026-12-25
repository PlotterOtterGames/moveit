using UnityEngine;

namespace MoveIt.Games.Blade
{
    /// <summary>
    /// What Dueli! sounds like, after Wii's Swordplay as measured (docs/wii-sword.md): no tune in a duel, two drum streams (calm; hot
    /// as it gets close), a swish with every swing, a deep thump for a hit, a bright ring for a block, the wind in the grass and a few birds under all of it. The
    /// sounds: tools/music/blade_sfx.py.
    /// </summary>
    public sealed class BladeSounds
    {
        readonly AudioSource _calm, _hot, _wind;
        float _heat, _drums, _drumsNow;
        static readonly string[] Names =
        {
            "swish", "swish_big", "hit_light", "hit", "hit_heavy", "hurt", "block", "clash", "step", "edge", "trunk", "fly", "stick", "gong", "ready", "go", "win", "lose",
            "arrow", "slice", "wrong", "point", "land", "tick", "pick", "choose", "tell",
        };
        readonly AudioClip[] _kept = new AudioClip[Names.Length];

        /// <summary>Every sound is there (tests).</summary>
        public bool Complete => _wind.clip != null && _calm.clip != null && _hot.clip != null && System.Array.TrueForAll(_kept, c => c != null);
        public string Missing
        {
            get
            {
                string s = "";
                for (int i = 0; i < Names.Length; i++) if (_kept[i] == null) s += Names[i] + " ";
                return s + (_wind.clip == null ? "wind " : "") + (_calm.clip == null ? "drums " : "") + (_hot.clip == null ? "drums_hot" : "");
            }
        }

        public BladeSounds(GameObject on)
        {
            for (int i = 0; i < Names.Length; i++) _kept[i] = Resources.Load<AudioClip>("Sfx/blade_" + Names[i]);
            _wind = Loop(on, "blade_wind");
            _calm = Loop(on, "blade_drums");
            _hot = Loop(on, "blade_drums_hot");
        }

        static AudioSource Loop(GameObject on, string clip)
        {
            var a = on.AddComponent<AudioSource>();
            a.clip = Resources.Load<AudioClip>("Sfx/" + clip);
            a.loop = true;
            a.playOnAwake = false;
            a.spatialBlend = 0f;
            a.volume = 0f;
            return a;
        }

        public static void Play(string name, float volume, float pitch = 1f) => GameAudio.Sfx("blade_" + name, volume, pitch, 0.04f);

        /// <summary>The drums play (0..1), and how hot it is.</summary>
        public void Drums(float level, float heat)
        {
            if (level > 0f && _drums <= 0f && _drumsNow <= 0.001f && _calm.clip != null && _hot.clip != null)
            {
                // both from their first beat together: one fades into the other in time
                double at = AudioSettings.dspTime + 0.06;
                _calm.Stop(); _hot.Stop();
                _calm.PlayScheduled(at);
                _hot.PlayScheduled(at);
            }
            _drums = level;
            _heat = heat;
        }

        /// <summary>A swing leaves: its speed in Wii's measure.</summary>
        public static void Swish(float speed, bool mine) =>
            Play(speed >= BladeRules.HeavyFrom ? "swish_big" : "swish", (mine ? 0.55f : 0.38f) * Mathf.Lerp(0.6f, 1f, speed / 20f), Mathf.Lerp(0.9f, 1.18f, speed / 24f) * (mine ? 1f : 0.92f));

        public void Hit(int cls, bool counter, bool onMe)
        {
            Play(cls == 3 ? "hit_heavy" : cls == 2 ? "hit" : "hit_light", cls == 3 ? 1f : 0.85f, counter ? 0.94f : 1f);
            if (onMe) Play("hurt", 0.65f);
        }

        public void Step(float dt, bool quiet)
        {
            Go(_wind, (quiet ? 0.05f : 0.09f) * GameAudio.SfxVolume, dt * 0.5f);
            _drumsNow = Mathf.MoveTowards(_drumsNow, _drums, dt * (_drums > _drumsNow ? 2.5f : 1.4f));
            float music = GameAudio.MusicVolume;
            _calm.volume = Mathf.MoveTowards(_calm.volume, _drumsNow * 0.62f * music * (1f - 0.75f * _heat), dt * 1.2f);
            _hot.volume = Mathf.MoveTowards(_hot.volume, _drumsNow * 0.72f * music * _heat, dt * 1.2f);
            if (_drumsNow <= 0f && _calm.isPlaying && _calm.volume <= 0f && _hot.volume <= 0f) { _calm.Stop(); _hot.Stop(); }
        }

        static void Go(AudioSource a, float to, float by)
        {
            if (a.clip == null) return;
            if (to > 0f && !a.isPlaying) a.Play();
            a.volume = Mathf.MoveTowards(a.volume, to, by);
        }
    }
}
