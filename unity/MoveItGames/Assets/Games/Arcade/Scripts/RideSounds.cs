using UnityEngine;

namespace MoveIt.Games.Arcade
{
    /// <summary>What the ride sounds like (tools/music/ride_sfx.py): the chain up the lift, wheels and wind that go with its speed, and the balloons, whose pops climb the song's own scale as long as
    /// none is missed.</summary>
    public sealed class RideSounds
    {
        static readonly string[] Names = { "pop", "big", "bonk", "under", "through", "crash", "bell", "splash", "woo", "shutter", "star", "pick", "brake", "cheer" };
        readonly AudioClip[] _kept = new AudioClip[Names.Length];
        readonly AudioSource _chain, _wheels, _wind, _fair;

        public RideSounds(GameObject on)
        {
            for (int i = 0; i < Names.Length; i++) _kept[i] = Resources.Load<AudioClip>("Sfx/ride_" + Names[i]);
            _chain = Loop(on, "ride_chain"); _wheels = Loop(on, "ride_wheels"); _wind = Loop(on, "ride_wind"); _fair = Loop(on, "ride_fair");
        }

        /// <summary>What isn't there (tests).</summary>
        public string Missing
        {
            get
            {
                string s = "";
                for (int i = 0; i < Names.Length; i++) if (_kept[i] == null) s += Names[i] + " ";
                foreach (var (a, n) in new[] { (_chain, "chain"), (_wheels, "wheels"), (_wind, "wind"), (_fair, "fair") }) if (a.clip == null) s += n + " ";
                return s;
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

        public void Play(string name, float volume = 1f, float pitch = 1f) => GameAudio.Sfx("ride_" + name, volume, pitch, 0.03f);

        // the song's scale (five notes that go with every chord of it), from its key's middle note
        static readonly int[] Scale = { 0, 2, 4, 7, 9 };
        /// <summary>A balloon: the higher the longer the row.</summary>
        public void Pop(int row, float volume = 1f)
        {
            int n = Mathf.Min(row - 1, 13);
            GameAudio.Sfx("ride_pop", volume, Mathf.Pow(2f, (Scale[n % 5] + 12 * (n / 5)) / 12f), 0f);
        }

        /// <summary><paramref name="speed"/> m/s; how much of the lift's chain, of the tent's walls is there (0..1).</summary>
        public void Step(float dt, float speed, float chain, float fair)
        {
            float v = Mathf.InverseLerp(3f, 16f, speed);
            Go(_chain, chain * 0.55f, dt * 2.5f);
            Go(_wheels, speed > 0.4f ? 0.12f + 0.40f * v : 0f, dt * 1.5f);
            _wheels.pitch = 0.72f + 0.5f * v;
            Go(_wind, v * v * 0.55f, dt * 1.2f);
            _wind.pitch = 0.85f + 0.3f * v;
            Go(_fair, fair * 0.28f, dt * 0.4f);
        }

        static void Go(AudioSource a, float to, float by)
        {
            if (a.clip == null) return;
            to *= GameAudio.SfxVolume;
            if (to > 0f && !a.isPlaying) a.Play();
            a.volume = Mathf.MoveTowards(a.volume, to, by);
            if (a.volume <= 0f && to <= 0f && a.isPlaying) a.Stop();
        }
    }
}
