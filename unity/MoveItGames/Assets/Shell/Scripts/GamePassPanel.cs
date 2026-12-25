using System;
using MoveIt.Games;
using UnityEngine;
using UnityEngine.InputSystem;
using static MoveIt.Games.CommonStrings;

namespace MoveIt.Shell
{
    /// <summary>
    /// Game Pass screen on the home screen: shows whether Game Pass is active and lets a parent type the gift card
    /// code with the remote (an on-screen grid of the 32 code characters; a USB keyboard works too). The check
    /// character catches a typo at once, before anything is sent. Opened from Settings → Game Pass, or by choosing a
    /// locked game. On the home screen's white card (<see cref="HomePaint"/>).
    /// Later: read the QR code on the card with the box's camera instead of typing.
    /// </summary>
    public sealed class GamePassPanel
    {
        const int Columns = 8;
        const int Keys = 34; // 32 characters + Delete + OK
        const int DeleteKey = 32, OkKey = 33;
        // The last row holds Delete (drawn over columns 0-1) and OK (columns 2-3).
        const int Rows = 5, LastRow = Rows - 1, OkColumn = 2;

        public bool Open { get; private set; }
        public string Code { get; private set; } = "";
        public int Focus { get; private set; }

        string _forGame;
        string _message = "";
        bool _messageGood;
        bool _working;
        float _age, _shake = 9f, _joy = 9f;
        Vector2 _light = new Vector2(-1f, -1f);

        /// <param name="forGame">Title of the locked game the player chose, or null when opened from Settings.</param>
        public void Show(string forGame)
        {
            Open = true;
            _forGame = forGame;
            Code = "";
            Focus = 0;
            _message = "";
            _working = false;
            _age = 0f;
            _shake = _joy = 9f;
            _light = new Vector2(-1f, -1f);
            if (Keyboard.current != null) Keyboard.current.onTextInput += OnText;
        }

        public void Close()
        {
            Open = false;
            if (Keyboard.current != null) Keyboard.current.onTextInput -= OnText;
        }

        void OnText(char c)
        {
            if (!Open || _working) return;
            c = char.ToUpperInvariant(c);
            if (GiftCode.Alphabet.IndexOf(c) >= 0) Type(c);
        }

        public void Update()
        {
            if (_working)
            {
                var r = TunduCloud.PollRedeem();
                if (r.state == "done") Finish(r);
                return;
            }
            if (RemoteInput.BackNotBackspace)
            {
                GameAudio.Sfx("ui_back", vary: 0f);
                Close();
                return;
            }
            if (RemoteInput.Backspace) Delete();
            int row = RowOf(Focus), col = ColumnOf(Focus);
            if (RemoteInput.Left) Move(Focus == 0 ? Keys - 1 : Focus - 1);
            if (RemoteInput.Right) Move(Focus == Keys - 1 ? 0 : Focus + 1);
            if (RemoteInput.Up) Move(KeyAt((row + Rows - 1) % Rows, col));
            if (RemoteInput.Down) Move(KeyAt((row + 1) % Rows, col));
            if (RemoteInput.Confirm)
            {
                if (Focus == DeleteKey) Delete();
                else if (Focus == OkKey) Submit();
                else Type(GiftCode.Alphabet[Focus]);
            }
        }

        // ↑ ↓ go to the key drawn above or below: from columns 0-1 to Delete, from the others to OK, and back.
        static int RowOf(int key) => key >= DeleteKey ? LastRow : key / Columns;
        static int ColumnOf(int key) => key == DeleteKey ? 0 : key == OkKey ? OkColumn : key % Columns;
        static int KeyAt(int row, int col) => row < LastRow ? row * Columns + col : col < OkColumn ? DeleteKey : OkKey;

        void Move(int to)
        {
            Focus = to;
            GameAudio.Sfx("ui_move");
        }

        void Type(char c)
        {
            if (Code.Length >= GiftCode.Length) return;
            Code += c;
            _message = "";
            GameAudio.Sfx("ui_move");
            if (Code.Length == GiftCode.Length) Submit();
        }

        void Delete()
        {
            if (Code.Length == 0) return;
            Code = Code.Substring(0, Code.Length - 1);
            _message = "";
            GameAudio.Sfx("ui_back", vary: 0f);
        }

        void Submit()
        {
            if (Code.Length < GiftCode.Length)
            {
                Say(T("Kodi ka 16 shkronja e shifra", "The code has 16 letters and digits"), false);
                return;
            }
            if (!GiftCode.IsValid(Code))
            {
                Say(T("Një shkronjë është gabim: kontrollo kodin në kartë", "One character is wrong: check the code on the card"), false);
                return;
            }
            GameAudio.Sfx("ui_select", vary: 0f);
            _working = true;
            _message = "";
            TunduCloud.Redeem(Code);
        }

        void Finish(TunduCloud.RedeemResult r)
        {
            _working = false;
            bool ok = r.result == "ok";
            if (ok)
            {
                Code = "";
                _joy = 0f;
            }
            Say(Message(r), ok || r.result == "already_yours");
            GameAudio.Sfx(ok ? "ui_select" : "ui_back", vary: 0f);
        }

        void Say(string text, bool good)
        {
            _message = text;
            _messageGood = good;
            if (!good) _shake = 0f;
        }

        static string Message(TunduCloud.RedeemResult r) => r.result switch
        {
            "ok" => T($"U aktivizua! +{r.days} ditë Game Pass", $"Activated! +{r.days} days of Game Pass"),
            "already_yours" => T("Ky kod është aktivizuar tashmë në këtë kuti", "This code is already active on this box"),
            "used" => T("Ky kod është përdorur tashmë", "This code has already been used"),
            "not_active" => T("Ky kod nuk është aktivizuar ende: pyet dyqanin", "This code isn't activated yet: ask the shop"),
            "void" => T("Ky kod është bllokuar: pyet dyqanin", "This code was blocked: ask the shop"),
            "invalid" => T("Kod i panjohur: kontrollo shkronjat", "Unknown code: check the characters"),
            "check_code" => T("Një shkronjë është gabim: kontrollo kodin në kartë", "One character is wrong: check the code on the card"),
            "limit" => T("Game Pass është paguar tashmë për shumë vite", "Game Pass is already paid for years ahead"),
            "locked" => T("Shumë kode të gabuara: provo përsëri nesër", "Too many wrong codes: try again tomorrow"),
            "slow_down" => T("Prit një minutë dhe provo përsëri", "Wait a minute and try again"),
            "blocked" => T("Kjo kuti është bllokuar: kontakto Tundu", "This box is blocked: contact Tundu"),
            // no_identity: the box couldn't register with the cloud yet (it has never been online)
            "network" or "no_identity" => T("Nuk ka internet: kontrollo Wi-Fi dhe provo përsëri", "No internet: check Wi-Fi and try again"),
            _ => T("Nuk u arrit: provo përsëri", "That didn't work: try again"),
        };

        public static string StatusText()
        {
            var pass = TunduCloud.Pass;
            if (pass.blocked) return T("Kjo kuti është bllokuar", "This box is blocked");
            if (!pass.active) return T("Jo aktive", "Not active");
            var until = DateTimeOffset.FromUnixTimeSeconds(pass.until).ToLocalTime();
            return T($"Aktive deri më {until:dd.MM.yyyy}", $"Active until {until:dd.MM.yyyy}");
        }

        public void Draw(HomePaint p, float w, float dt)
        {
            _age += dt;
            _shake += dt;
            _joy += dt;
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(_age / 0.28f), 3f);
            p.Fade = Mathf.Clamp01(_age / 0.16f);
            p.Down = (1f - e) * 90f;
            const float wide = 1240f, high = 930f;
            float x = (w - wide) / 2f, y = (1080f - high) / 2f;
            var card = new Rect(x, y, wide, high);
            p.Shade(card, 60f, 0.45f, 18f);
            p.Round(card, 48f, HomePaint.Paper);

            // whose card it is: the ticket, the game it is for, whether it runs
            bool active = TunduCloud.Pass.active;
            float hop = _joy < 0.9f ? Mathf.Abs(Mathf.Sin(_joy / 0.9f * Mathf.PI * 2f)) * (1f - _joy / 0.9f) * 26f : 0f;
            p.Disc(x + 116f, y + 94f - hop, 52f, HomePaint.Grape);
            p.Pic(HomeSheet.Ticket, x + 116f, y + 94f - hop, Color.white, 0.76f, _joy < 0.9f ? Mathf.Sin(_joy * 24f) * 10f * (1f - _joy / 0.9f) : 0f);
            p.Text(new Rect(x + 194f, y + 32f, wide - 260f, 76f), _forGame == null ? "Game Pass" : T($"{_forGame} është në Game Pass", $"{_forGame} is in Game Pass"), 56, HomePaint.Night);
            p.Text(new Rect(x + 194f, y + 100f, wide - 260f, 50f), active ? StatusText() : T("Shkruaj kodin nga karta Tundu", "Type the code from a Tundu card"), 34, active ? HomePaint.Leaf : HomePaint.Quiet);

            // The code in 16 fixed places, in groups of four like on the card (characters don't shift while typing).
            const float slotW = 56f, slotH = 80f, slotGap = 8f, groupGap = 34f;
            float codeW = GiftCode.Length * slotW + (GiftCode.Length - 4) * slotGap + 3 * groupGap;
            float sx = x + (wide - codeW) / 2f, sy = y + 190f;
            if (_shake < 0.4f) sx += Mathf.Sin(_shake * 55f) * 13f * (1f - _shake / 0.4f);
            for (int i = 0; i < GiftCode.Length; i++)
            {
                if (i > 0) sx += i % 4 == 0 ? groupGap : slotGap;
                var slot = new Rect(sx, sy, slotW, slotH);
                bool next = i == Code.Length && !_working, full = i < Code.Length;
                if (next) p.Round(new Rect(slot.x - 5f, slot.y - 5f, slotW + 10f, slotH + 10f), 21f, HomePaint.Grape);
                p.Round(slot, 16f, next ? HomePaint.Paper : full ? HomePaint.A(HomePaint.Grape, 0.16f) : HomePaint.Mist);
                if (full) p.Text(slot, Code[i].ToString(), 48, HomePaint.Night, TextAnchor.MiddleCenter);
                sx += slotW;
            }

            const float keyW = 118f, keyH = 82f, gap = 12f;
            float gridW = Columns * keyW + (Columns - 1) * gap;
            float gx = x + (wide - gridW) / 2f, gy = y + 312f;
            Rect At(int i)
            {
                var r = new Rect(gx + ColumnOf(i) * (keyW + gap), gy + RowOf(i) * (keyH + gap), keyW, keyH);
                if (i >= DeleteKey) r.width = keyW * 2f + gap;
                return r;
            }
            for (int i = 0; i < Keys; i++) p.Round(At(i), 24f, HomePaint.Mist);
            if (!_working)
            {
                var to = At(Focus);
                _light = _light.x < 0f ? to.position : Vector2.Lerp(_light, to.position, 1f - Mathf.Exp(-dt * 30f));
                var lit = new Rect(_light.x - 4f, _light.y - 4f, to.width + 8f, to.height + 8f);
                p.Shade(lit, 16f, 0.30f, 5f);
                p.Round(lit, 27f, HomePaint.Sun);
            }
            for (int i = 0; i < Keys; i++)
            {
                var r = At(i);
                Color ink = _working ? HomePaint.A(HomePaint.Night, 0.35f) : HomePaint.Night;
                if (i == DeleteKey) p.Pic(HomeSheet.Erase, r.center.x, r.center.y, ink, 0.62f);
                else p.Text(r, i == OkKey ? "OK" : GiftCode.Alphabet[i].ToString(), i == OkKey ? 38 : 42, ink, TextAnchor.MiddleCenter);
            }

            var line = new Rect(gx + 4f * (keyW + gap), gy + LastRow * (keyH + gap), 4f * keyW + 3f * gap, keyH);
            if (_working)
                for (int i = 0; i < 3; i++) p.Disc(line.center.x + (i - 1) * 34f, line.center.y - 13f * Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * 6.5f - i * 0.8f)), 9f, HomePaint.Grape);
            if (!string.IsNullOrEmpty(_message) && !_working)
            {
                var m = new Rect(x + 60f, y + high - 122f, wide - 120f, 74f);
                p.Round(m, 26f, _messageGood ? new Color(0.88f, 0.96f, 0.88f) : new Color(1f, 0.90f, 0.88f));
                p.Pic(_messageGood ? HomeSheet.Check : HomeSheet.Cross, m.x + 46f, m.center.y, _messageGood ? HomePaint.Leaf : new Color(0.80f, 0.20f, 0.16f), 0.44f);
                p.Text(new Rect(m.x + 84f, m.y, m.width - 100f, m.height), _message, 34, HomePaint.Night);
            }
            string id = TunduCloud.DeviceId;   // empty until the box has registered with the cloud
            if (id.Length > 0) p.Text(new Rect(x + wide - 460f, y + high - 44f, 420f, 34f), id, 20, HomePaint.A(HomePaint.Quiet, 0.7f), TextAnchor.MiddleRight);
        }
    }
}
