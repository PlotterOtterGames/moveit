using MoveIt.Motion;
using UnityEngine;

namespace MoveIt.Games
{
    /// <summary>
    /// How far ahead the hands are drawn (<see cref="HandInterpolator.LookAhead"/>): the box's setting, remembered. For
    /// comparing on the TV (2026-12-21): the remote's up arrow in Boks! and Dueli! goes on to the next one, and it's said on the
    /// screen for a moment; Lunapark!'s hands take it too. PerfLab: ahead= (ms), not remembered.
    /// </summary>
    public static class HandAhead
    {
        /// <summary>The settings to compare (ms): 0 = as before 2026-12-21.</summary>
        static readonly int[] Steps = { 0, 40, 70 };
        public const int Default = 40;
        const string Saved = "hand.ahead";

        public static int Milliseconds => Mathf.RoundToInt(HandInterpolator.LookAhead * 1000f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init() => Remembered();

        /// <summary>The remembered setting.</summary>
        public static void Remembered() => Use(PlayerPrefs.GetInt(Saved, Default));

        /// <summary>This one, not remembered (PerfLab, tests).</summary>
        public static void Use(int milliseconds) => HandInterpolator.LookAhead = Mathf.Clamp(milliseconds, 0, 150) / 1000f;

        /// <summary>On to the next setting, remembered and said on the screen.</summary>
        public static void Next()
        {
            int now = Milliseconds, next = Steps[0];
            foreach (int step in Steps)
                if (step > now) { next = step; break; }
            Use(next);
            PlayerPrefs.SetInt(Saved, next);
            PlayerPrefs.Save();
            Debug.Log($"[HandAhead] {next} ms");
            Label.Show(CommonStrings.HandAhead(next));
        }

        sealed class Label : MonoBehaviour
        {
            const float Seconds = 3f;
            static Label _label;
            string _text;
            float _until;

            public static void Show(string text)
            {
                if (_label == null)
                {
                    var go = new GameObject("Hand Ahead") { hideFlags = HideFlags.HideAndDontSave };
                    DontDestroyOnLoad(go);
                    _label = go.AddComponent<Label>();
                    _label.useGUILayout = false;
                }
                _label._text = text;
                _label._until = Time.unscaledTime + Seconds;
                _label.enabled = true;
            }

            void OnGUI()
            {
                if (Time.unscaledTime > _until) { enabled = false; return; }
                if (Event.current.type != EventType.Repaint) return;
                float s = Screen.height / 1080f;
                GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
                GUI.depth = -100;
                var r = new Rect(40f, 140f, 820f, 100f);   // (free in Boks! and Dueli!: the clocks are in the middle)
                GameHud.Box(r, new Color(0.08f, 0.1f, 0.22f, 0.85f));
                GameHud.Text(r, _text, GameHud.Medium);
            }
        }
    }
}
