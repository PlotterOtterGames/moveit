using MoveIt.Games;
using MoveIt.Motion;
using UnityEngine;
using static MoveIt.Games.CommonStrings;
using Item = MoveIt.Shell.MainMenu.SettingsItem;

namespace MoveIt.Shell
{
    /// <summary>
    /// Settings: remote only, and just what a family needs, on one white card. Android's own settings show after 7 presses on "Device" (like Android's developer-mode trick), or at once for the
    /// developer's shelf (<see cref="ShelfPanel"/>).
    /// </summary>
    public sealed class SettingsCard
    {
        public enum Did { Nothing, Closed, OpenPass, Install, TestCamera, OpenPhotos }
        public const string CameraTestScene = "MotionDebug";
        const int TapsNeeded = 7;
        const float Wide = 1180f;
        float RowHigh => AndroidShown ? 88f : 92f;

        public bool Open { get; private set; }
        public Item Focus { get; private set; }
        public bool AndroidShown { get; private set; }
        int _taps;
        float _age, _light = -1f;
        int Count => AndroidShown ? 9 : 8;
        int _photos;

        public void Show(Item focus)
        {
            Open = true;
            Focus = focus;
            AndroidShown = false;
            _taps = 0;
            _age = 0f;
            _light = -1f;
            _photos = PhotosPanel.HowMany();
        }

        public void Close()
        {
            Open = false;
            AndroidShown = false;
        }

        public Did Update()
        {
            if (RemoteInput.Back)
            {
                GameAudio.Sfx("ui_back", vary: 0f);
                Close();
                return Did.Closed;
            }
            int count = Count, step = (RemoteInput.Right ? 1 : 0) - (RemoteInput.Left ? 1 : 0);
            if (RemoteInput.Up) Focus = (Item)(((int)Focus + count - 1) % count);
            if (RemoteInput.Down) Focus = (Item)(((int)Focus + 1) % count);
            if (step != 0 && Focus == Item.Volume) AndroidDevice.Volume = Mathf.Clamp01(Mathf.Round((AndroidDevice.Volume + 0.1f * step) * 10f) / 10f);
            if (step != 0 && Focus == Item.Language) Albanian = !Albanian;
            if (RemoteInput.Up || RemoteInput.Down || step != 0 && Focus is Item.Volume or Item.Language) GameAudio.Sfx("ui_move");
            if (!RemoteInput.Confirm) return Did.Nothing;
            GameAudio.Sfx("ui_select", vary: 0f);
            switch (Focus)
            {
                case Item.Wifi:
                    AndroidDevice.OpenWifiSettings();
                    break;
                case Item.GamePass:
                    return Did.OpenPass;
                case Item.Language:
                    Albanian = !Albanian;
                    break;
                case Item.Camera:
                    if (!AndroidMotionService.NeedsPermission) return Did.TestCamera;
                    AndroidMotionService.RequestPermission();
                    break;
                case Item.Photos:
                    return Did.OpenPhotos;
                case Item.Version:
                    if (TunduCloud.Update.state == "ready" && TunduCloud.InstallNow()) return Did.Install;
                    TunduCloud.CheckNow();
                    break;
                case Item.Device:
                    if (++_taps >= TapsNeeded) AndroidShown = true;
                    break;
                case Item.AndroidSettings:
                    AndroidDevice.OpenAndroidSettings();
                    break;
            }
            return Did.Nothing;
        }

        static string Label(Item item) => item switch
        {
            Item.Wifi => "Wi-Fi",
            Item.GamePass => "Game Pass",
            Item.Volume => T("Zëri", "Sound"),
            Item.Language => T("Gjuha", "Language"),
            Item.Camera => T("Kamera", "Camera"),
            Item.Photos => T("Fotot", "Photos"),
            Item.Version => T("Versioni", "Version"),
            Item.Device => T("Pajisja", "Device"),
            _ => T("Cilësimet e Android-it", "Android settings"),
        };

        static HomePicture Icon(Item item) => item switch
        {
            Item.Wifi => AndroidDevice.IsOnline ? HomeSheet.Wifi : HomeSheet.WifiOff,
            Item.GamePass => HomeSheet.Ticket,
            Item.Volume => HomeSheet.Volume,
            Item.Language => HomeSheet.Language,
            Item.Camera => HomeSheet.Camera,
            Item.Photos => HomeSheet.Photo,
            Item.Version => HomeSheet.Version,
            Item.Device => HomeSheet.Device,
            _ => HomeSheet.Android,
        };

        /// <summary>What a row says on its right, and whether something is wrong with it.</summary>
        string Value(Item item, out bool wrong)
        {
            wrong = false;
            switch (item)
            {
                case Item.Wifi:
                    wrong = !AndroidDevice.IsOnline;
                    return wrong ? T("Pa lidhje", "Not connected") : T("I lidhur", "Connected");
                case Item.GamePass:
                    return GamePassPanel.StatusText();
                case Item.Camera:
                    return CameraValue(out wrong);
                case Item.Photos:
                    return _photos == 0 ? T("Asnjë", "None") : _photos.ToString();
                case Item.Version:
                    return VersionValue(out wrong);
                case Item.Device:
                    return AndroidDevice.Model;
                default:
                    return "";
            }
        }

        static string VersionValue(out bool wrong)
        {
            var u = TunduCloud.Update;
            wrong = u.state == "failed";
            return u.state switch
            {
                "downloading" => T($"Po shkarkohet {u.version}: {Mathf.RoundToInt(u.progress * 100f)}%", $"Downloading {u.version}: {Mathf.RoundToInt(u.progress * 100f)}%"),
                "ready" => T($"Instalo {u.version}", $"Install {u.version}"),
                "installing" => T("Po instalohet…", "Installing…"),
                "failed" => T("Përditësimi nuk u krye", "The update didn't go through"),
                _ => T($"{Application.version}, i fundit", $"{Application.version}, up to date"),
            };
        }

        static string CameraValue(out bool wrong)
        {
            var android = AndroidMotionService.Current;
            var motion = MotionSystem.Instance;
            wrong = true;
            if (AndroidMotionService.NeedsPermission) return T("Lejo kamerën", "Allow the camera");
            if (android.state == "no-camera") return T("Lidhe kamerën në USB", "Plug the camera into USB");
            if (motion == null || !motion.IsConnected) return android.state == "error" ? T("Nuk punon: lidhe përsëri", "Not working: plug it in again") : T("Nuk u gjet", "Not found");
            wrong = false;
            return HomeAdmin.IsAdmin ? $"{motion.Model}, {motion.ServiceFps:0} fps, {motion.InferenceMs:0} ms" : T("Punon", "Working");
        }

        public void Draw(HomePaint p, float w, float dt)
        {
            _age += dt;
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(_age / 0.28f), 3f);
            p.Fade = Mathf.Clamp01(_age / 0.16f);
            p.Down = (1f - e) * 90f;
            int count = Count;
            float high = 148f + count * RowHigh + 34f, x = (w - Wide) / 2f, y = (1080f - high) / 2f;
            var card = new Rect(x, y, Wide, high);
            p.Shade(card, 60f, 0.45f, 18f);
            p.Round(card, 48f, HomePaint.Paper);
            p.Text(new Rect(x + 64f, y + 26f, 700f, 110f), T("Cilësimet", "Settings"), 62, HomePaint.Night);

            float want = y + 140f + (int)Focus * RowHigh;
            _light = _light < 0f ? want : Mathf.Lerp(_light, want, 1f - Mathf.Exp(-dt * 26f));
            var row = new Rect(x + 32f, _light, Wide - 64f, RowHigh - 8f);
            p.Round(row, 30f, HomePaint.Sun);
            for (int i = 0; i < count; i++)
            {
                var item = (Item)i;
                bool on = item == Focus;
                float cy = y + 140f + i * RowHigh + (RowHigh - 8f) / 2f, right = x + Wide - 64f;
                p.Pic(Icon(item), x + 92f, cy, on ? HomePaint.Night : HomePaint.Quiet, 0.60f);
                p.Text(new Rect(x + 146f, cy - 42f, 480f, 84f), Label(item), 40, HomePaint.Night);
                if (item == Item.Volume) Volume(p, right, cy, on);
                else if (item == Item.Language) Language(p, right, cy, on);
                else
                {
                    string value = Value(item, out bool wrong);
                    float end = right;
                    if (item is Item.Wifi or Item.GamePass or Item.Camera or Item.Photos or Item.Version or Item.AndroidSettings)
                    {
                        p.Pic(HomeSheet.Right, right - 12f, cy, on ? HomePaint.Night : HomePaint.A(HomePaint.Quiet, 0.55f), 0.36f);
                        end = right - 46f;
                    }
                    p.Text(new Rect(end - 700f, cy - 42f, 700f, 84f), value, 34, on ? HomePaint.Night : wrong ? new Color(0.80f, 0.20f, 0.16f) : HomePaint.Quiet, TextAnchor.MiddleRight);
                }
            }
        }

        static void Volume(HomePaint p, float right, float y, bool on)
        {
            float v = AndroidDevice.Volume;
            const int steps = 10;
            const float wide = 26f, gap = 9f;
            float x = right - steps * wide - (steps - 1) * gap;
            for (int i = 0; i < steps; i++)
            {
                bool full = i < Mathf.RoundToInt(v * steps);
                float h = 18f + i * 3.2f;
                p.Round(new Rect(x + i * (wide + gap), y + 23f - h, wide, h), 7f, full ? on ? HomePaint.Night : HomePaint.Quiet : HomePaint.A(HomePaint.Night, on ? 0.18f : 0.12f));
            }
        }

        static void Language(HomePaint p, float right, float y, bool on)
        {
            const float wide = 176f, high = 60f;
            var r = new Rect(right - 2f * wide, y - high / 2f, 2f * wide, high);
            p.Round(r, high / 2f, HomePaint.A(HomePaint.Night, on ? 0.14f : 0.08f));
            int now = Albanian ? 0 : 1;
            p.Round(new Rect(r.x + now * wide + 4f, r.y + 4f, wide - 8f, high - 8f), high / 2f - 4f, on ? HomePaint.Night : HomePaint.Quiet);
            p.Text(new Rect(r.x, r.y, wide, high), "Shqip", 32, now == 0 ? Color.white : HomePaint.Night, TextAnchor.MiddleCenter);
            p.Text(new Rect(r.x + wide, r.y, wide, high), "English", 32, now == 1 ? Color.white : HomePaint.Night, TextAnchor.MiddleCenter);
        }
    }
}
