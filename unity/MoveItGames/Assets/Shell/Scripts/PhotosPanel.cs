using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using MoveIt.Games;
using UnityEngine;
using UnityEngine.Networking;
using static MoveIt.Games.CommonStrings;

namespace MoveIt.Shell
{
    /// <summary>
    /// The photos the box keeps (Pikturo!'s paintings, Vishu!'s looks: the app's own folder, nowhere else), eight a page, the newest first: OK shows one large, and there it can be deleted; all
    /// of them at once too. Deleting asks once more. Remote only.
    /// </summary>
    public sealed class PhotosPanel : IDisposable
    {
        const int Columns = 4, Page = 8;
        const float Wide = 1500f, High = 900f, TileW = 324f, TileH = 243f, Gap = 24f;

        /// <summary>Where the games put them.</summary>
        public static string Folder => _folder ?? Path.Combine(Application.persistentDataPath, "Photos");
        static string _folder;
        /// <summary>Another folder (tests).</summary>
        public static void Use(string folder) => _folder = folder;

        public bool Open { get; private set; }
        /// <summary>The photo lit in the grid, or -1: "delete all".</summary>
        public int Focus { get; private set; }
        /// <summary>One is shown large.</summary>
        public bool Large { get; private set; }
        /// <summary>It asked "delete?": OK does it.</summary>
        public bool Asking { get; private set; }
        public int Count => _files.Count;

        List<string> _files = new List<string>();
        readonly Dictionary<string, Texture> _small = new Dictionary<string, Texture>();
        UnityWebRequest _loading;
        string _loadingFile;
        bool _loadingLarge;
        Texture2D _large;
        string _largeFile;
        int _button;
        float _age;

        public static int HowMany()
        {
            try { return Directory.Exists(Folder) ? Directory.GetFiles(Folder, "*.png").Length : 0; }
            catch (Exception) { return 0; }
        }

        public void Show()
        {
            Open = true;
            Large = Asking = false;
            Focus = 0;
            _age = 0f;
            Read();
        }

        void Read()
        {
            try
            {
                _files = Directory.Exists(Folder) ? Directory.GetFiles(Folder, "*.png").OrderByDescending(Stamp).ToList() : new List<string>();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Photos] {e.Message}");
                _files.Clear();
            }
            Focus = _files.Count == 0 ? 0 : Mathf.Clamp(Focus, 0, _files.Count - 1);
        }

        /// <summary>The time in a photo's name (tundu-20261224-201530-123.png, tundu-vishu-...), as it stands there.</summary>
        static string Stamp(string file)
        {
            string n = Path.GetFileNameWithoutExtension(file);
            return n.Length > 19 ? n.Substring(n.Length - 19) : n;
        }

        public void Close()
        {
            Open = false;
            Forget();
        }

        public void Dispose() => Forget();

        void Forget()
        {
            _loading?.Dispose();
            _loading = null;
            foreach (var t in _small.Values) UnityEngine.Object.Destroy(t);
            _small.Clear();
            DropLarge();
        }

        void DropLarge()
        {
            if (_large != null) UnityEngine.Object.Destroy(_large);
            _large = null;
            _largeFile = null;
        }

        public void Update()
        {
            Load();
            if (Large) UpdateLarge();
            else UpdateGrid();
        }

        void UpdateGrid()
        {
            if (RemoteInput.Back)
            {
                GameAudio.Sfx("ui_back", vary: 0f);
                if (Asking) Asking = false;
                else Close();
                return;
            }
            if (_files.Count == 0) return;
            int to = Focus;
            if (Focus >= 0)
            {
                if (RemoteInput.Left) to = Mathf.Max(0, Focus - 1);
                if (RemoteInput.Right) to = Mathf.Min(_files.Count - 1, Focus + 1);
                if (RemoteInput.Up) to = Focus >= Columns ? Focus - Columns : Focus;
                if (RemoteInput.Down)
                {
                    // the row below, its last photo when it is shorter; under the last row: "delete all"
                    int row = Focus / Columns, last = (_files.Count - 1) / Columns;
                    to = row < last ? Mathf.Min(_files.Count - 1, Focus + Columns) : -1;
                }
            }
            else if (RemoteInput.Up) to = _files.Count - 1;
            if (to != Focus)
            {
                Focus = to;
                Asking = false;
                GameAudio.Sfx("ui_move");
            }
            if (!RemoteInput.Confirm) return;
            GameAudio.Sfx("ui_select", vary: 0f);
            if (Focus >= 0)
            {
                Large = true;
                Asking = false;
                _button = 0;
                return;
            }
            if (!Asking)
            {
                Asking = true;
                return;
            }
            Asking = false;
            foreach (string f in _files) Delete(f);
            try
            {
                string wall = Path.Combine(Folder, "wall");      // (Pikturo!'s small copies in the frames on its wall)
                if (Directory.Exists(wall)) foreach (string f in Directory.GetFiles(wall)) File.Delete(f);
            }
            catch (Exception e) { Debug.LogWarning($"[Photos] {e.Message}"); }
            Forget();
            Read();
        }

        void UpdateLarge()
        {
            if (RemoteInput.Back)
            {
                GameAudio.Sfx("ui_back", vary: 0f);
                if (Asking) Asking = false;
                else Back();
                return;
            }
            int step = (RemoteInput.Right ? 1 : 0) - (RemoteInput.Left ? 1 : 0);
            if (step != 0 && _button == 0 && Focus + step >= 0 && Focus + step < _files.Count)
            {
                Focus += step;
                GameAudio.Sfx("ui_move");
            }
            if (RemoteInput.Down && _button == 0 || RemoteInput.Up && _button == 1)
            {
                _button = 1 - _button;
                Asking = false;
                GameAudio.Sfx("ui_move");
            }
            if (!RemoteInput.Confirm) return;
            GameAudio.Sfx("ui_select", vary: 0f);
            if (_button == 0)
            {
                Back();
                return;
            }
            if (!Asking)
            {
                Asking = true;
                return;
            }
            Asking = false;
            string file = _files[Focus];
            Delete(file);
            DeleteFromWall(file);
            if (_small.TryGetValue(file, out var t)) UnityEngine.Object.Destroy(t);
            _small.Remove(file);
            Read();
            if (_files.Count == 0) Back();
            _button = 0;
        }

        void Back()
        {
            Large = Asking = false;
            DropLarge();
        }

        static void Delete(string file)
        {
            try
            {
                File.Delete(file);
                Debug.Log($"[Photos] deleted {Path.GetFileName(file)}");
            }
            catch (Exception e) { Debug.LogWarning($"[Photos] {e.Message}"); }
        }

        /// <summary>The small copy Pikturo! hung on its wall the moment it took the photo.</summary>
        static void DeleteFromWall(string file)
        {
            string wall = Path.Combine(Folder, "wall");
            if (!Directory.Exists(wall) || !When(Stamp(file), out var at)) return;
            foreach (string f in Directory.GetFiles(wall, "*.jpg"))
                if (When(Stamp(f), out var hung) && Math.Abs((hung - at).TotalSeconds) < 0.6) Delete(f);
        }

        static bool When(string stamp, out DateTime at) =>
            DateTime.TryParseExact(stamp, "yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture, DateTimeStyles.None, out at);

        // ---------- the pictures: one after another, unpacked beside the game

        void Load()
        {
            if (_loading != null)
            {
                if (!_loading.isDone) return;
                if (_loading.result == UnityWebRequest.Result.Success)
                {
                    var t = DownloadHandlerTexture.GetContent(_loading);
                    t.wrapMode = TextureWrapMode.Clamp;
                    if (_loadingLarge)
                    {
                        DropLarge();
                        _large = t;
                        _largeFile = _loadingFile;
                    }
                    else
                    {
                        var small = new RenderTexture((int)TileW, (int)TileH, 0) { name = "Photo", useMipMap = false };
                        // the middle of it, as wide as the tile
                        float a = (float)t.width / t.height, want = TileW / TileH;
                        var scale = a > want ? new Vector2(want / a, 1f) : new Vector2(1f, a / want);
                        Graphics.Blit(t, small, scale, (Vector2.one - scale) / 2f);
                        UnityEngine.Object.Destroy(t);
                        _small[_loadingFile] = small;
                    }
                }
                else
                {
                    Debug.LogWarning($"[Photos] {Path.GetFileName(_loadingFile)}: {_loading.error}");
                    if (!_loadingLarge) _small[_loadingFile] = new Texture2D(2, 2);
                    else _largeFile = _loadingFile;
                }
                _loading.Dispose();
                _loading = null;
            }
            if (_files.Count == 0) return;
            string next = null;
            bool large = false;
            if (Large)
            {
                if (_largeFile != _files[Focus]) (next, large) = (_files[Focus], true);
            }
            else
            {
                int first = First();
                for (int i = first; i < Mathf.Min(first + Page, _files.Count) && next == null; i++)
                    if (!_small.ContainsKey(_files[i])) next = _files[i];
            }
            if (next == null) return;
            _loadingFile = next;
            _loadingLarge = large;
            _loading = UnityWebRequestTexture.GetTexture(new Uri(next).AbsoluteUri, true);
            _loading.SendWebRequest();
        }

        int First() => Mathf.Max(0, Focus < 0 ? _files.Count - 1 : Focus) / Page * Page;

        // ---------- drawing

        public void Draw(HomePaint p, float w, float dt)
        {
            _age += dt;
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(_age / 0.28f), 3f);
            p.Fade = Mathf.Clamp01(_age / 0.16f);
            p.Down = (1f - e) * 90f;
            var card = new Rect((w - Wide) / 2f, (1080f - High) / 2f, Wide, High);
            p.Shade(card, 60f, 0.45f, 18f);
            p.Round(card, 48f, HomePaint.Paper);
            if (Large)
            {
                DrawLarge(p, card);
                return;
            }
            p.Pic(HomeSheet.Photo, card.x + 96f, card.y + 82f, HomePaint.Night, 0.66f);
            p.Text(new Rect(card.x + 146f, card.y + 28f, 700f, 110f), T("Fotot", "Photos"), 62, HomePaint.Night);
            if (_files.Count == 0)
            {
                p.Pic(HomeSheet.Photo, card.center.x, card.center.y - 40f, HomePaint.A(HomePaint.Night, 0.18f), 2f);
                p.Text(new Rect(card.x, card.center.y + 70f, Wide, 80f), T("Ende asnjë foto", "No photos yet"), 44, HomePaint.Quiet, TextAnchor.MiddleCenter);
                return;
            }
            int first = First(), pages = (_files.Count + Page - 1) / Page;
            for (int i = first; i < Mathf.Min(first + Page, _files.Count); i++)
            {
                var r = Tile(card, i - first);
                if (i == Focus) p.Round(new Rect(r.x - 12f, r.y - 12f, r.width + 24f, r.height + 24f), 34f, HomePaint.Sun);
                p.Round(r, 22f, HomePaint.Mist);
            }
            if (pages > 1)
                p.Text(new Rect(card.xMax - 364f, card.y + 28f, 300f, 110f), $"{first / Page + 1} / {pages}", 38, HomePaint.Quiet, TextAnchor.MiddleRight);
            var all = new Rect(card.center.x - 260f, card.yMax - 124f, 520f, 84f);
            Button(p, all, Focus < 0, Asking, HomeSheet.Trash, Asking ? T("Po, fshiji të gjitha", "Yes, delete them all") : T("Fshiji të gjitha", "Delete all"));
        }

        static Rect Tile(Rect card, int i) => new Rect(card.x + (Wide - Columns * TileW - (Columns - 1) * Gap) / 2f + i % Columns * (TileW + Gap), card.y + 150f + i / Columns * (TileH + Gap + 8f), TileW, TileH);

        void DrawLarge(HomePaint p, Rect card)
        {
            var r = Window(card);
            p.Round(r, 24f, HomePaint.Mist);
            if (_button == 0)
            {
                if (Focus > 0) Way(p, card.x + 60f, r.center.y, HomeSheet.Left);
                if (Focus < _files.Count - 1) Way(p, card.xMax - 60f, r.center.y, HomeSheet.Right);
            }
            Button(p, new Rect(card.center.x - 220f, card.yMax - 124f, 440f, 84f), _button == 1, Asking, HomeSheet.Trash, Asking ? T("Po, fshije", "Yes, delete it") : T("Fshije", "Delete"));
        }

        static Rect Window(Rect card) => new Rect(card.center.x - 472f, card.y + 44f, 944f, 708f);

        static void Way(HomePaint p, float x, float y, HomePicture sign)
        {
            p.Disc(x, y, 34f, HomePaint.Sun);
            p.Pic(sign, x, y, HomePaint.Night, 0.45f);
        }

        static void Button(HomePaint p, Rect r, bool on, bool asking, HomePicture icon, string text)
        {
            p.Round(r, 34f, on ? asking ? HomePaint.Coral : HomePaint.Sun : HomePaint.Mist);
            var ink = on && asking ? Color.white : HomePaint.Night;
            float words = p.Width(text, 36), x = r.center.x - (words + 60f) / 2f;
            p.Pic(icon, x + 20f, r.center.y, ink, 0.52f);
            p.Text(new Rect(x + 60f, r.y, words + 20f, r.height), text, 36, ink);
        }

        /// <summary>The photos themselves, over the card.</summary>
        public void DrawPictures(float w)
        {
            if (_age < 0.24f || _files.Count == 0) return;
            var card = new Rect((w - Wide) / 2f, (1080f - High) / 2f, Wide, High);
            if (Large)
            {
                if (_large == null) return;
                var to = Window(card);
                float a = (float)_large.width / _large.height, wide = Mathf.Min(to.width, to.height * a), high = wide / a;
                GUI.DrawTexture(new Rect(to.center.x - wide / 2f, to.center.y - high / 2f, wide, high), _large, ScaleMode.StretchToFill, false, 0f, Color.white, 0f, 20f);
                return;
            }
            int first = First();
            for (int i = first; i < Mathf.Min(first + Page, _files.Count); i++)
                if (_small.TryGetValue(_files[i], out var t)) GUI.DrawTexture(Tile(card, i - first), t, ScaleMode.StretchToFill, false, 0f, Color.white, 0f, 20f);
        }
    }
}
