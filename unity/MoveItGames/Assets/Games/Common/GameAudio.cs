using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games
{
    /// <summary>
    /// Music and sound effects, loaded by NAME from <c>Assets/Resources/Music</c> and <c>Assets/Resources/Sfx</c>.
    /// To change a track, replace the file with any audio file of the same name (ogg, wav or mp3): no code changes.
    /// The sources (editable MIDI + the synth that renders them) live in <c>music/</c>; see music/README.md.
    ///
    /// Music crossfades between tracks and loops; jingles play once over a ducked track; sound effects come from a
    /// small pool. Volumes are remembered (PlayerPrefs). Missing files are skipped with one warning.
    /// </summary>
    public static class GameAudio
    {
        const string MusicKey = "audio.music", SfxKey = "audio.sfx";

        static AudioRig _rig;

        static AudioRig Rig
        {
            get
            {
                if (_rig == null)
                {
                    var go = new GameObject("GameAudio") { hideFlags = HideFlags.DontSave };
                    Object.DontDestroyOnLoad(go);
                    _rig = go.AddComponent<AudioRig>();
                }
                return _rig;
            }
        }

        // Read once: on Android a PlayerPrefs read is a trip into Java's preferences, and the music's level is set every
        // frame (2 % of Gara!'s main thread on the box, 2026-11-13). Only these setters write the keys.
        static float _musicVolume = -1f, _sfxVolume = -1f;

        /// <summary>0..1, remembered.</summary>
        public static float MusicVolume
        {
            get => _musicVolume >= 0f ? _musicVolume : _musicVolume = PlayerPrefs.GetFloat(MusicKey, 0.7f);
            set
            {
                _musicVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(MusicKey, _musicVolume);
                PlayerPrefs.Save();
            }
        }

        /// <summary>0..1, remembered.</summary>
        public static float SfxVolume
        {
            get => _sfxVolume >= 0f ? _sfxVolume : _sfxVolume = PlayerPrefs.GetFloat(SfxKey, 1f);
            set
            {
                _sfxVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(SfxKey, _sfxVolume);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Plays Resources/Music/&lt;track&gt; in a loop (crossfading from the current one). Same track: nothing.</summary>
        public static void PlayMusic(string track, float fadeSeconds = 1f) => Rig.PlayMusic(track, fadeSeconds);

        public static void StopMusic(float fadeSeconds = 0.6f) => Rig.PlayMusic(null, fadeSeconds);

        /// <summary>Plays a short tune once (Resources/Music/&lt;name&gt;), the music ducks underneath it.</summary>
        public static void Jingle(string name, float duckTo = 0.2f) => Rig.Jingle(name, duckTo);

        /// <summary>Plays Resources/Sfx/&lt;name&gt;. vary: random pitch spread (0.05 = ±5%) so repeats don't sound robotic.</summary>
        public static void Sfx(string name, float volume = 1f, float pitch = 1f, float vary = 0.04f) =>
            Rig.Sfx(name, volume, pitch * (1f + Random.Range(-vary, vary)));

        /// <summary>A sound of the system's own screens: it is heard while the game stands still and all its sounds with it (<see cref="GamePause"/>).</summary>
        public static void Ui(string name, float volume = 1f, float pitch = 1f) => Rig.Ui(name, volume, pitch);

        /// <summary>
        /// Nobody there for a while (<see cref="BoxGraphics"/>'s rest): the music fades out over a few seconds, then on
        /// Android the audio output stops, so neither Unity's mixer nor the box's audio service keeps working for silence
        /// (on the empty home screen they took ~25 % of a core between them, 2026-12-04). false, or any sound asked for,
        /// starts the output again and the music fades back in where it paused. Cheap to call every frame.
        /// </summary>
        public static void Rest(bool rest)
        {
            if (_rig == null && !rest) return;
            Rig.SetRest(rest);
        }
    }

    sealed class AudioRig : MonoBehaviour
    {
        const int SfxVoices = 10;

        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        readonly HashSet<string> _missing = new HashSet<string>();
        AudioSource[] _music;
        AudioSource _jingle, _ui;
        AudioSource[] _sfx;
        int _active, _nextVoice;
        string _track;
        float _fade = 1f, _fadeSpeed = 1f, _duck = 1f, _restLevel = 1f;
        bool _resting, _outputStopped;
        const float RestFadeSeconds = 3f;

        public void SetRest(bool rest)
        {
            if (rest == _resting) return;
            _resting = rest;
            if (!rest) Wake();
        }

        /// <summary>Someone's back (or a sound is wanted): the output on again, the music where it paused.</summary>
        void Wake()
        {
            _resting = false;
            if (!_outputStopped) return;
            _outputStopped = false;
            if (Application.platform == RuntimePlatform.Android) AudioSettings.Mobile.StartAudioOutput();
            foreach (var m in _music) m.UnPause();
            Debug.Log("[GameAudio] Audio output on again");
        }

        void Awake()
        {
            _music = new[] { NewSource(true), NewSource(true) };
            _jingle = NewSource(false);
            _ui = NewSource(false);
            _ui.ignoreListenerPause = true;
            _sfx = new AudioSource[SfxVoices];
            for (int i = 0; i < SfxVoices; i++) _sfx[i] = NewSource(false);
        }

        AudioSource NewSource(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            return s;
        }

        AudioClip Clip(string folder, string name)
        {
            string key = folder + "/" + name;
            if (_clips.TryGetValue(key, out var clip)) return clip;
            clip = Resources.Load<AudioClip>(key);
            if (clip == null && _missing.Add(key)) Debug.LogWarning($"[GameAudio] No sound at Resources/{key}");
            _clips[key] = clip;
            return clip;
        }

        public void PlayMusic(string track, float fadeSeconds)
        {
            if (track == _track) return;
            Wake();
            _track = track;
            var clip = track != null ? Clip("Music", track) : null;
            _active = 1 - _active;                 // the old source fades out, the new one fades in
            var next = _music[_active];
            next.Stop();
            next.clip = clip;
            if (clip != null) next.Play();
            _fade = 0f;
            _fadeSpeed = 1f / Mathf.Max(0.05f, fadeSeconds);
        }

        public void Jingle(string name, float duckTo)
        {
            var clip = Clip("Music", name);
            if (clip == null) return;
            Wake();
            _jingle.clip = clip;
            _jingle.volume = GameAudio.MusicVolume;
            _jingle.Play();
            _duck = duckTo;
        }

        public void Sfx(string name, float volume, float pitch)
        {
            var clip = Clip("Sfx", name);
            if (clip == null) return;
            Wake();
            var voice = _sfx[_nextVoice];
            _nextVoice = (_nextVoice + 1) % SfxVoices;
            voice.pitch = pitch;
            voice.PlayOneShot(clip, volume * GameAudio.SfxVolume);
        }

        public void Ui(string name, float volume, float pitch)
        {
            var clip = Clip("Sfx", name);
            if (clip == null) return;
            Wake();
            _ui.pitch = pitch;
            _ui.PlayOneShot(clip, volume * GameAudio.SfxVolume);
        }

        void Update()
        {
            if (_outputStopped || AudioListener.pause) return;
            float dt = Time.unscaledDeltaTime;
            _fade = Mathf.MoveTowards(_fade, 1f, _fadeSpeed * dt);
            if (!_jingle.isPlaying) _duck = Mathf.MoveTowards(_duck, 1f, dt * 1.5f);
            _restLevel = Mathf.MoveTowards(_restLevel, _resting ? 0f : 1f, dt / RestFadeSeconds);
            float level = GameAudio.MusicVolume * _duck * _restLevel;
            _music[_active].volume = level * _fade;
            var old = _music[1 - _active];
            old.volume = level * (1f - _fade);
            if (_fade >= 1f && old.isPlaying) old.Stop();
            if (_resting && _restLevel <= 0f && !_jingle.isPlaying && !AnySfxPlaying()) StopOutput();
        }

        bool AnySfxPlaying()
        {
            foreach (var s in _sfx) if (s.isPlaying) return true;
            return false;
        }

        void StopOutput()
        {
            foreach (var m in _music) m.Pause();
            if (Application.platform == RuntimePlatform.Android) AudioSettings.Mobile.StopAudioOutput();
            _outputStopped = true;
            Debug.Log("[GameAudio] Nobody there: music faded out, audio output stopped");
        }
    }
}
