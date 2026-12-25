using UnityEngine;

namespace MoveIt.Games.Space
{
    /// <summary>The jetpack's purr and the wind go on all the time, quicker and higher the faster he flies; everything else is a word when it happens (tools/music/yjet_sfx.py).</summary>
    public sealed class SpaceSounds
    {
        readonly AudioSource _purr, _wind;
        float _mute = 1f;

        public SpaceSounds(Transform parent)
        {
            _purr = Loop("yjet_purr", parent);
            _wind = Loop("yjet_wind", parent);
        }

        static AudioSource Loop(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = Resources.Load<AudioClip>("Sfx/" + name);
            s.loop = true;
            s.volume = 0f;
            s.spatialBlend = 0f;
            s.playOnAwake = false;
            if (s.clip != null) s.Play();
            return s;
        }

        /// <summary>The jetpack that burns (null: none does); quieter behind the title and out in space.</summary>
        public void Step(float dt, Flyer jet, float loud)
        {
            _mute = Mathf.MoveTowards(_mute, loud, dt * 1.6f);
            float v = GameAudio.SfxVolume * _mute, fast = 0f, dive = 0f;
            if (jet != null)
            {
                fast = Mathf.InverseLerp(Flyer.Cruise, Flyer.Fastest, jet.Speed);
                dive = Mathf.Max(0f, -jet.Slope);
                // climbing the engine works, diving it races
                float pitch = 0.92f + 0.55f * fast + 0.10f * Mathf.Clamp(jet.Slope, -0.5f, 0.6f) + 0.06f * Mathf.Abs(jet.Bank);
                _purr.pitch = Mathf.Lerp(_purr.pitch, pitch, 1f - Mathf.Exp(-dt * 6f));
            }
            _purr.volume = Mathf.MoveTowards(_purr.volume, jet != null ? 0.20f * v : 0f, dt);
            _wind.pitch = 0.85f + 0.5f * fast;
            _wind.volume = Mathf.MoveTowards(_wind.volume, (0.05f + 0.34f * fast + 0.22f * Mathf.Clamp01(dive)) * v, dt * 0.8f);
        }

        // a scale that goes up with the dust, in the song's key
        static readonly float[] Steps = { 0f, 2f, 4f, 7f, 9f, 12f, 14f, 16f, 19f, 21f, 24f };

        public static void Dust(int row) => GameAudio.Sfx("yjet_dust", 0.42f, Mathf.Pow(2f, Steps[Mathf.Min(row, Steps.Length - 1)] / 12f), 0f);
        public static void Star(int nth) => GameAudio.Sfx("yjet_star", 0.95f, Mathf.Pow(2f, Steps[Mathf.Min(nth, 5)] / 24f), 0f);
        public static void Ding(int nth) => GameAudio.Sfx("yjet_ding", 0.8f, Mathf.Pow(2f, Steps[Mathf.Min(nth, 6)] / 12f), 0f);
    }
}
