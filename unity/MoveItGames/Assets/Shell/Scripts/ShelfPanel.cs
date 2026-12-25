using MoveIt.Games;
using UnityEngine;
using static MoveIt.Games.CommonStrings;

namespace MoveIt.Shell
{
    /// <summary>
    /// The developer's shelf (<see cref="HomeAdmin"/>): the seven games families don't get, the camera's test, and two switches: Game Pass as a family sees it, and Android's own settings. A
    /// family's box has no way here.
    /// </summary>
    public sealed class ShelfPanel
    {
        const int Columns = 4, Tiles = 8, AsFamily = 8, Android = 9;
        const float TileW = 330f, TileH = 204f, Gap = 28f, Label = 58f;

        public bool Open { get; private set; }
        /// <summary>0-6 the games, 7 the camera's test, 8 Game Pass as a family sees it, 9 Android's settings.</summary>
        public int Focus { get; private set; }
        float _age;

        public void Show()
        {
            Open = true;
            _age = 0f;
        }

        public void Close() => Open = false;

        /// <summary>The scene to open, or null.</summary>
        public string Update()
        {
            if (RemoteInput.Back)
            {
                GameAudio.Sfx("ui_back", vary: 0f);
                Close();
                return null;
            }
            int to = Focus;
            if (RemoteInput.Left) to = Focus == Android ? AsFamily : Focus < Tiles && Focus % Columns > 0 ? Focus - 1 : Focus;
            if (RemoteInput.Right) to = Focus == AsFamily ? Android : Focus < Tiles && Focus % Columns < Columns - 1 ? Focus + 1 : Focus;
            if (RemoteInput.Down) to = Focus < Columns ? Focus + Columns : Focus < Tiles ? Focus % Columns < 2 ? AsFamily : Android : Focus;
            if (RemoteInput.Up) to = Focus >= Tiles ? Focus == AsFamily ? Columns : Columns + 2 : Focus >= Columns ? Focus - Columns : Focus;
            if (to != Focus)
            {
                Focus = to;
                GameAudio.Sfx("ui_move");
            }
            if (!RemoteInput.Confirm) return null;
            if (Focus < HomeGames.Shelf.Length) return HomeGames.Shelf[Focus].Scene;
            if (Focus == Tiles - 1) return SettingsCard.CameraTestScene;
            GameAudio.Sfx("ui_select", vary: 0f);
            if (Focus == AsFamily) HomeAdmin.AsFamily = !HomeAdmin.AsFamily;
            else AndroidDevice.OpenAndroidSettings();
            return null;
        }

        public void Draw(HomePaint p, float w, float dt)
        {
            _age += dt;
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(_age / 0.28f), 3f);
            p.Fade = Mathf.Clamp01(_age / 0.16f);
            p.Down = (1f - e) * 90f;
            float wide = Columns * TileW + (Columns - 1) * Gap + 128f, high = 146f + 2f * (TileH + Label + 14f) + 142f, x = (w - wide) / 2f, y = (1080f - high) / 2f;
            var card = new Rect(x, y, wide, high);
            p.Shade(card, 60f, 0.45f, 18f);
            p.Round(card, 48f, HomePaint.Paper);
            p.Pic(HomeSheet.Key, x + 92f, y + 80f, HomePaint.Night, 0.62f);
            p.Text(new Rect(x + 134f, y + 26f, 900f, 110f), "Admin", 62, HomePaint.Night);
            for (int i = 0; i < Tiles; i++)
            {
                var r = new Rect(x + 64f + i % Columns * (TileW + Gap), y + 146f + i / Columns * (TileH + Label + 14f), TileW, TileH);
                bool on = i == Focus;
                if (on) p.Round(new Rect(r.x - 9f, r.y - 9f, r.width + 18f, r.height + Label + 12f), 30f, HomePaint.Sun);
                bool game = i < HomeGames.Shelf.Length;
                if (game) p.Shelf(r, new Rect(i % 4 / 4f, 1f - (i / 4 + 1) / 2f, 1f / 4f, 1f / 2f), Color.white);
                else
                {
                    p.Round(r, 22f, HomePaint.Night);
                    p.Pic(HomeSheet.Camera, r.center.x, r.center.y, Color.white, 1.1f);
                }
                p.Text(new Rect(r.x + 8f, r.yMax, r.width - 16f, Label), game ? HomeGames.Shelf[i].Name : T("Prova e kamerës", "Camera test"), 32, HomePaint.Night, TextAnchor.MiddleCenter);
            }
            float by = y + high - 122f, half = (wide - 128f - Gap) / 2f;
            Button(p, new Rect(x + 64f, by, half, 84f), Focus == AsFamily, HomeSheet.Lock, T("Kyç Game Pass si te familjet", "Lock Game Pass as families see it"));
            bool set = HomeAdmin.AsFamily;
            var sw = new Rect(x + 64f + half - 112f, by + 20f, 84f, 44f);
            p.Round(sw, 22f, set ? HomePaint.Grape : HomePaint.A(HomePaint.Night, 0.25f));
            p.Disc(set ? sw.xMax - 22f : sw.x + 22f, sw.center.y, 17f, Color.white);
            Button(p, new Rect(x + 64f + half + Gap, by, half, 84f), Focus == Android, HomeSheet.Android, T("Cilësimet e Android-it", "Android settings"));
        }

        static void Button(HomePaint p, Rect r, bool on, HomePicture icon, string text)
        {
            p.Round(r, 30f, on ? HomePaint.Sun : HomePaint.Mist);
            p.Pic(icon, r.x + 50f, r.center.y, HomePaint.Night, 0.56f);
            p.Text(new Rect(r.x + 92f, r.y, r.width - 110f, r.height), text, 32, HomePaint.Night);
        }
    }
}
