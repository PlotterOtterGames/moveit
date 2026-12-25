using MoveIt.Games;
using MoveIt.Motion;
using UnityEngine;
using static MoveIt.Games.CommonStrings;

namespace MoveIt.Shell
{
    /// <summary>
    /// The first time a box is switched on, after the boot film: the language, the Wi-Fi (the games need none), and the camera: where it goes, how much room, and the live picture until somebody
    /// is seen from head to knees. Remote only; every step can be left for later. Settings opens the camera's step again by itself (a family's box).
    /// </summary>
    public sealed class FirstStart
    {
        public enum Step { Language, Wifi, Camera }

        const string DoneKey = "start.done";
        const float Wide = 1500f, High = 860f, SeenFor = 0.8f;
        static readonly PlayArea Whole = new PlayArea(BodyPart.Knees, side: 0.5f, above: 0.2f);

        /// <summary>This box hasn't been through it yet.</summary>
        public static bool Needed
        {
            get => PlayerPrefs.GetInt(DoneKey, 0) == 0;
            set
            {
                PlayerPrefs.SetInt(DoneKey, value ? 0 : 1);
                PlayerPrefs.Save();
            }
        }

        public bool Open { get; private set; }
        public Step Now { get; private set; }
        /// <summary>Which of the step's two buttons is lit.</summary>
        public int Focus { get; private set; }
        /// <summary>Somebody stands where the camera sees them well.</summary>
        public bool Seen => _seen >= SeenFor;

        bool _alone;
        float _age, _seen, _light = -1f;
        BodyInput _input;
        PlayArea _before;
        CameraFeed _feed;

        public void Show(BodyInput input)
        {
            _input = input;
            _alone = false;
            Open = true;
            Go(Step.Language);
            Focus = Albanian ? 0 : 1;
        }

        /// <summary>Only the camera's step (Settings).</summary>
        public void ShowCamera(BodyInput input)
        {
            _input = input;
            _alone = true;
            Open = true;
            Go(Step.Camera);
        }

        public void Close()
        {
            if (!Open) return;
            Watch(false);
            Open = false;
        }

        void Go(Step step)
        {
            Watch(step == Step.Camera);
            Now = step;
            Focus = 0;
            _age = _seen = 0f;
            _light = -1f;
        }

        /// <summary>The camera's picture and the place it is judged by, only while this step shows.</summary>
        void Watch(bool on)
        {
            if (on == (_feed != null)) return;
            var g = _input != null ? _input.Gestures : null;
            if (on)
            {
                CameraFeed.RequestWidth = 640;
                _feed = CameraFeed.Request();
                if (g == null) return;
                _before = g.Area;
                g.Area = Whole;
            }
            else
            {
                CameraFeed.Release();
                _feed = null;
                if (g != null) g.Area = _before;
            }
        }

        static bool NoCamera => AndroidMotionService.Current.state is "no-camera" or "no-permission" or "error";

        int Buttons => Now switch { Step.Language => 2, Step.Wifi => AndroidDevice.IsOnline ? 1 : 2, _ => 1 };

        public void Update(float dt)
        {
            if (!Open) return;
            if (Now == Step.Camera)
            {
                var g = _input != null ? _input.Gestures : null;
                bool well = !NoCamera && g != null && g.HasPlayer && !g.Placement.Blocks;
                bool was = Seen;
                _seen = well ? Mathf.Min(SeenFor, _seen + dt) : Mathf.Max(0f, _seen - 2f * dt);
                if (g != null) g.PlacementShownFrame = Time.frameCount;
                if (Seen && !was) GameAudio.Sfx("home_play", 0.6f, 1.12f, 0f);
            }
            Focus = Mathf.Min(Focus, Buttons - 1);
            int to = Mathf.Clamp(Focus + (RemoteInput.Right ? 1 : 0) - (RemoteInput.Left ? 1 : 0), 0, Buttons - 1);
            if (to != Focus)
            {
                Focus = to;
                GameAudio.Sfx("ui_move");
            }
            if (RemoteInput.Back)
            {
                GameAudio.Sfx("ui_back", vary: 0f);
                if (_alone) Close();
                else if (Now != Step.Language) Go(Now - 1);
                return;
            }
            if (!RemoteInput.Confirm) return;
            GameAudio.Sfx("ui_select", vary: 0f);
            switch (Now)
            {
                case Step.Language:
                    Albanian = Focus == 0;
                    Go(Step.Wifi);
                    break;
                case Step.Wifi when Focus == 0 && !AndroidDevice.IsOnline:
                    AndroidDevice.OpenWifiSettings();
                    break;
                case Step.Wifi:
                    Go(Step.Camera);
                    break;
                default:
                    if (AndroidMotionService.NeedsPermission)
                    {
                        AndroidMotionService.RequestPermission();
                        break;
                    }
                    if (!_alone) Needed = false;
                    Close();
                    break;
            }
        }

        // ---------- drawing

        /// <summary>The card (p), then the camera's picture, then what lies over it (over).</summary>
        public void Draw(HomePaint p, float w, float dt)
        {
            _age += dt;
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(_age / 0.28f), 3f);
            p.Fade = 1f;
            var card = new Rect((w - Wide) / 2f, (1080f - High) / 2f, Wide, High);
            p.Shade(card, 60f, 0.45f, 18f);
            p.Round(card, 48f, HomePaint.Paper);
            p.Fade = Mathf.Clamp01(_age / 0.16f);
            p.Down = (1f - e) * 40f;
            switch (Now)
            {
                case Step.Language:
                    DrawLanguage(p, card, dt);
                    break;
                case Step.Wifi:
                    DrawWifi(p, card, dt);
                    break;
                default:
                    DrawCamera(p, card, dt);
                    break;
            }
            p.Down = 0f;
            p.Fade = 1f;
            if (_alone) return;
            for (int i = 0; i < 3; i++)
                p.Disc(card.center.x + (i - 1) * 40f, card.yMax - 36f, i == (int)Now ? 11f : 7f, i == (int)Now ? HomePaint.Coral : HomePaint.A(HomePaint.Night, 0.22f));
        }

        void DrawLanguage(HomePaint p, Rect card, float dt)
        {
            const float high = 150f;
            p.Logo(card.center.x - HomeSheet.LogoWide * high / 2f, card.y + 130f, high, false);
            Row(p, card, card.y + 440f, 460f, 190f, 60, dt, "Shqip", "English");
        }

        void DrawWifi(HomePaint p, Rect card, float dt)
        {
            bool on = AndroidDevice.IsOnline;
            float x = card.center.x;
            p.Disc(x, card.y + 230f, 112f, on ? HomePaint.Leaf : HomePaint.Night);
            p.Pic(on ? HomeSheet.Wifi : HomeSheet.WifiOff, x, card.y + 222f, Color.white, 1.35f);
            p.Text(new Rect(card.x, card.y + 370f, Wide, 90f), on ? T("Wi-Fi i lidhur", "Wi-Fi connected") : "Wi-Fi", 60, HomePaint.Night, TextAnchor.MiddleCenter);
            p.Text(new Rect(card.x, card.y + 456f, Wide, 60f), T("Lojërat punojnë edhe pa internet", "The games work without the internet too"), 36, HomePaint.Quiet, TextAnchor.MiddleCenter);
            if (on) Row(p, card, card.y + 590f, 420f, 110f, 42, dt, T("Vazhdo", "Go on"));
            else Row(p, card, card.y + 590f, 420f, 110f, 42, dt, T("Zgjidh rrjetin", "Choose a network"), T("Më vonë", "Later"));
        }

        Rect _picture;

        void DrawCamera(HomePaint p, Rect card, float dt)
        {
            // left: where the camera goes, and the room before it
            float x = card.x + 390f;
            p.Text(new Rect(card.x, card.y + 36f, Wide, 90f), T("Vendose kamerën te televizori", "Put the camera at the TV"), 54, HomePaint.Night, TextAnchor.MiddleCenter);
            bool gone = AndroidMotionService.Current.state == "no-camera";
            SystemArt.Telly(p, new Vector2(x - 40f, card.y + 290f), 0.72f, gone ? SystemArt.Cable.Out : SystemArt.Cable.In, _age);
            float floor = card.y + 640f, from = x - 40f;
            for (int i = 0; i < 9; i++) p.Disc(from, card.y + 440f + i * 13f, 3.5f, HomePaint.A(HomePaint.Night, 0.35f));
            p.Showing(new Vector2(from, floor - 24f), 74f, 0f, HomePaint.Coral);
            p.Text(new Rect(from + 60f, card.y + 456f, 300f, 70f), "2–3 m", 46, HomePaint.Night);
            // right: what it sees
            _picture = new Rect(card.xMax - 64f - 640f, card.y + 150f, 640f, 480f);
            p.Round(_picture, 32f, HomePaint.Night);
            bool live = _feed != null && _feed.IsLive && !NoCamera;
            if (!live) p.Pic(gone ? HomeSheet.Plug : HomeSheet.Camera, _picture.center.x, _picture.center.y, HomePaint.A(Color.white, 0.55f), 1.5f);
            string text = Says(out Color ink);
            p.Text(new Rect(_picture.x - 60f, _picture.yMax + 4f, _picture.width + 120f, 74f), text, 40, ink, TextAnchor.MiddleCenter);
            string button = AndroidMotionService.NeedsPermission ? T("Lejo kamerën", "Allow the camera") : Seen || _alone ? T("Gati", "Done") : T("Më vonë", "Later");
            Row(p, card, card.y + 716f, 360f, 84f, 40, dt, button);
        }

        string Says(out Color ink)
        {
            ink = HomePaint.Night;
            string state = AndroidMotionService.Current.state;
            if (state == "no-camera") return T("Lidhe kamerën në USB", "Plug the camera into USB");
            if (state == "no-permission") return T("Lejo kamerën", "Allow the camera");
            if (state == "error") return T("Kamera nuk punon: hiqe dhe lidhe përsëri", "The camera isn't working: plug it in again");
            var g = _input != null ? _input.Gestures : null;
            if (g == null || !g.HasPlayer) return T("Dil para kamerës", "Step in front of the camera");
            if (g.Placement.Blocks)
                return g.Placement.Issue switch { PlacementIssue.MoveLeft => MoveLeft, PlacementIssue.MoveRight => MoveRight, _ => StepBack };
            if (!Seen) return T("Qëndro drejt", "Stand still");
            ink = HomePaint.Leaf;
            return T("Të shoh shumë mirë!", "I can see you very well!");
        }

        /// <summary>The camera's picture as a mirror, with round corners, over the card's dark window.</summary>
        public void DrawPicture(HomePaint over)
        {
            if (Now != Step.Camera || _feed == null || !_feed.IsLive || NoCamera || _age < 0.2f) return;
            var to = _picture;
            float aspect = _feed.Aspect, wide = Mathf.Min(to.width, to.height * aspect), high = wide / aspect;
            var r = new Rect(to.center.x - wide / 2f, to.center.y - high / 2f, wide, high);
            var before = GUI.matrix;
            GUI.matrix = before * Matrix4x4.TRS(new Vector3(2f * r.center.x, 0f, 0f), Quaternion.identity, new Vector3(-1f, 1f, 1f));
            GUI.DrawTexture(r, _feed.Texture, ScaleMode.StretchToFill, false, 0f, Color.white, 0f, 28f);
            GUI.matrix = before;
            if (!Seen) return;
            float pop = 1f;
            over.Disc(to.xMax - 10f, to.y + 10f, 44f * pop, HomePaint.Leaf);
            over.Pic(HomeSheet.Check, to.xMax - 10f, to.y + 10f, Color.white, 0.62f * pop);
        }

        void Row(HomePaint p, Rect card, float y, float wide, float high, int size, float dt, params string[] words)
        {
            const float gap = 32f;
            int n = words.Length;
            float x0 = card.center.x - (n * wide + (n - 1) * gap) / 2f, want = x0 + Focus * (wide + gap);
            _light = _light < 0f ? want : Mathf.Lerp(_light, want, 1f - Mathf.Exp(-dt * 26f));
            for (int i = 0; i < n; i++) p.Round(new Rect(x0 + i * (wide + gap), y, wide, high), 40f, HomePaint.Mist);
            p.Round(new Rect(_light, y, wide, high), 40f, HomePaint.Sun);
            for (int i = 0; i < n; i++) p.Text(new Rect(x0 + i * (wide + gap), y, wide, high), words[i], size, HomePaint.Night, TextAnchor.MiddleCenter);
        }
    }
}
