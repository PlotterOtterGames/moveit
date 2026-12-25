using UnityEngine;

namespace MoveIt.Games.Volley
{
    /// <summary>What Volejboll! sounds like: the ball, the sand, the sea and the people along the court (tools/music/volley_sfx.py); no tune while the ball is up.</summary>
    public sealed class VolleySounds
    {
        static readonly string[] Names =
        {
            "bump", "set", "smack", "smash", "block", "shank", "net", "sand", "slide", "step", "swing", "whistle", "whistle_long", "cheer", "clap", "ooh", "aww", "pick", "choose", "point",
        };
        readonly AudioClip[] _kept = new AudioClip[Names.Length];      // (loaded beforehand: the first smash doesn't wait for its sound)
        readonly AudioSource _sea, _people;
        float _crowd;
        /// <summary>Everything a little quieter (the title's own match).</summary>
        public float Level = 1f;

        public VolleySounds(GameObject on)
        {
            for (int i = 0; i < Names.Length; i++) _kept[i] = Resources.Load<AudioClip>("Sfx/volley_" + Names[i]);
            _sea = Loop(on, "volley_sea");
            _people = Loop(on, "volley_people");
        }

        /// <summary>What isn't there (tests).</summary>
        public string Missing
        {
            get
            {
                string s = "";
                for (int i = 0; i < Names.Length; i++) if (_kept[i] == null) s += Names[i] + " ";
                return s + (_sea.clip == null ? "sea " : "") + (_people.clip == null ? "people" : "");
            }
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

        public void Play(string name, float volume = 1f, float pitch = 1f) => GameAudio.Sfx("volley_" + name, volume * Level, pitch, 0.04f);

        /// <summary><paramref name="crowd"/>: how lively the people are (0..1).</summary>
        public void Step(float dt, float crowd)
        {
            _crowd = Mathf.MoveTowards(_crowd, crowd, dt * 0.6f);
            Go(_sea, 0.30f * GameAudio.SfxVolume, dt * 0.5f);
            Go(_people, _crowd * 0.34f * Level * GameAudio.SfxVolume, dt * 0.5f);
        }

        static void Go(AudioSource a, float to, float by)
        {
            if (a.clip == null) return;
            if (to > 0f && !a.isPlaying) a.Play();
            a.volume = Mathf.MoveTowards(a.volume, to, by);
        }
    }
}
