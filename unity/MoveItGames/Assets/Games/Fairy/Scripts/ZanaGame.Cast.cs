using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Fairy
{
    // Everybody one sees, and what the night tells them (Night.News); then the picture of a frame.
    public sealed partial class ZanaGame
    {
        FolkModels _folk;
        ZanaFairy _zana;
        ZanaFx _fx;
        readonly KidView[] _kids = new KidView[NightRules.Kids];
        readonly Kid[] _titleKids = new Kid[NightRules.Kids];
        readonly List<ShadowView> _shadows = new List<ShadowView>();
        readonly List<AnimalView> _animals = new List<AnimalView>();
        float _gladUntil, _blow = 9f, _dark, _bleatAt;

        /// <summary>Where the freed ones watch from: on the ground, and in the air for those who stay there.</summary>
        static readonly Vector3[] Ground =
        {
            new Vector3(-1.62f, 0f, 1.55f), new Vector3(1.72f, 0f, 1.60f), new Vector3(-2.32f, 0f, 1.35f), new Vector3(2.45f, 0f, 1.40f), new Vector3(-1.10f, 0f, 1.95f), new Vector3(1.25f, 0f, 2.0f),
        };
        static readonly Vector3[] Air = { new Vector3(-1.75f, 1.45f, 1.9f), new Vector3(1.85f, 1.40f, 1.9f), new Vector3(-1.15f, 1.85f, 2.0f), new Vector3(1.25f, 1.80f, 2.0f) };
        static readonly Vector3[] Big = { new Vector3(-1.95f, 0f, 2.15f), new Vector3(2.05f, 0f, 2.10f), new Vector3(1.10f, 0f, 0.75f) };

        void MakeCast()
        {
            _folk = new FolkModels(kit, transform);
            _folk.Prepare();
            _fx = new ZanaFx { Arrived = Arrived };
            _zana = new ZanaFairy(kit, transform);
            for (int i = 0; i < _kids.Length; i++)
            {
                _kids[i] = new KidView(_folk, i);
                _titleKids[i] = new Kid { At = NightRules.Home[i] };
            }
        }

        void ClearCast()
        {
            foreach (var s in _shadows) s.Leave();
            _shadows.Clear();
            foreach (var a in _animals) a.Leave();
            _animals.Clear();
            _fx.Clear();
            _gladUntil = 0f;
        }

        ShadowView ViewOf(int id)
        {
            foreach (var s in _shadows) if (s.Id == id) return s;
            return null;
        }

        Vector2 FireflyPx() => _night.Firefly.HasValue ? _stage.Px(new Vector3(_night.Firefly.Value.x, _night.Firefly.Value.y + 0.08f * Mathf.Sin(_now * 3f), 0f)) : default;

        /// <summary>The notes of a run of signs: up a pentatonic scale.</summary>
        static readonly int[] Scale = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21, 24 };

        void Note(int step, float volume = 0.7f) => GameAudio.Sfx("zana_note", volume, Mathf.Pow(2f, Scale[Mathf.Clamp(step, 0, Scale.Length - 1)] / 12f), 0f);

        // ------------------------------------------------------------------------------------------------ what happened

        void Tell()
        {
            bool counted = false;
            foreach (var n in _night.News)
            {
                switch (n.What)
                {
                    case Told.ShadowComes:
                        _shadows.Add(new ShadowView(_folk, _night.Find(n.Shadow)));
                        break;
                    case Told.Hit:
                        if (!counted)
                        {
                            counted = true;
                            _combo = _now - _comboAt < 3.2f ? _combo + 1 : 0;
                            _comboAt = _now;
                            _zana.Cast(n.At + Vector3.up * 0.4f);
                            GameAudio.Sfx("zana_swish", 0.55f, 1f, 0.06f);
                        }
                        var from = _blow < 0.05f ? _stage.Px(_zana.At + Vector3.up * 1.3f) : _players[n.Player].At;
                        _fx.Send(from, SignAt(n.Shadow, n.At), n.Shadow, _combo + n.Nth, 0.015f + 0.055f * n.Nth, _players[n.Player].DrawnIn);
                        break;
                    case Told.Freed:
                    case Told.GreatFree:
                        break;                                          // (seen when the star arrives)
                    case Told.Grabbed:
                        GameAudio.Sfx("zana_grab", 0.75f, 1f, 0.03f);
                        GameAudio.Sfx("zana_bleat", 0.8f, 1.12f + 0.08f * n.Kid, 0.03f);
                        _combo = 0;
                        break;
                    case Told.LetGo:
                        GameAudio.Sfx("zana_bleat", 0.6f, 1.3f + 0.08f * n.Kid, 0.03f);
                        break;
                    case Told.KidHome:
                        GameAudio.Sfx("zana_bell", 0.5f, 1f + 0.12f * n.Kid, 0f);
                        _fx.Sparks(_stage.Px(n.At + Vector3.up * 0.4f), 7, 260f, ZanaFx.Gold);
                        break;
                    case Told.KidGone:
                        GameAudio.Sfx("zana_gone", 0.8f, 1f, 0f);
                        break;
                    case Told.KidBack:
                        GameAudio.Sfx("zana_bleat", 0.8f, 1.25f, 0.03f);
                        break;
                    case Told.ClockFull:
                        GameAudio.Sfx("zana_full", 0.85f, 1f, 0f);
                        for (int k = 0; k < Players; k++) _fx.Ring(_players[k].At, 0.4f, 1.6f, 0.5f, ZanaFx.Gold);
                        break;
                    case Told.Blown:
                        _blow = 0f;
                        _zana.Spin();
                        _zana.Glad(1.6f);
                        _stage.Shake(0.7f);
                        GameAudio.Sfx("zana_blow", 1f, 1f, 0f);
                        for (int k = 0; k < Players; k++)
                        {
                            _players[k].DrawnIn = ZanaFx.Gold;
                            _fx.Stars(_players[k].At, 26, 900f, 0.75f);
                        }
                        _fx.Stars(_stage.Px(_zana.At + Vector3.up * 1.4f), 24, 820f, 0.7f);
                        break;
                    case Told.GreatComes:
                        Song("zana_great");
                        GameAudio.Sfx("zana_great", 0.85f, 1f, 0f);
                        _stage.Shake(0.5f);
                        break;
                    case Told.GreatCalls:
                        ViewOf(n.Shadow)?.Call();
                        GameAudio.Sfx("zana_growl", 0.6f, 1f, 0.05f);
                        _stage.Shake(0.35f);
                        break;
                    case Told.HourTurns:
                        GameAudio.StopMusic(1.4f);
                        break;
                    case Told.Won:
                        GameAudio.StopMusic(1.0f);
                        break;
                    case Told.FireflyComes:
                        GameAudio.Sfx("fairy_sparkle", 0.35f, 1.2f, 0f);
                        break;
                    case Told.FireflyCaught:
                        var px = _stage.Px(new Vector3(n.At.x, n.At.y, 0f));
                        _fx.Flash(px, 1.1f, ZanaFx.Gold);
                        _fx.Stars(px, 7, 260f, 0.5f);
                        GameAudio.Sfx("zana_catch", 0.8f, 1f, 0f);
                        break;
                }
            }
            _night.News.Clear();
        }

        Vector2 SignAt(int shadow, Vector3 fallback)
        {
            var v = ViewOf(shadow);
            return v != null && !v.Bursts ? _stage.Px(v.RuneAt) : _stage.Px(fallback + Vector3.up * 0.5f);
        }

        /// <summary>A star is there: the rune on that one breaks, and the spell with its last one.</summary>
        void Arrived(int id, int step, Vector2 at)
        {
            var v = ViewOf(id);
            if (v == null) return;
            var s = _night?.Find(id);
            int sign = s != null ? (int)s.Signs[Mathf.Min(v.Done, s.Signs.Length - 1)] : 0;
            v.Done++;
            v.Hit();
            var colour = (Color)ZanaSheet.Colours[sign];
            _fx.Flash(at, 0.75f, Color.Lerp(colour, Color.white, 0.45f));
            _fx.Sparks(at, 8, 460f, Color.Lerp(colour, Color.white, 0.35f), 0.42f);
            Note(step);
            _stage.Shake(0.18f);
            if (s == null || s.Doing == Doing.Free && v.Done >= s.Signs.Length) Burst(v, s);
        }

        void Burst(ShadowView v, Shadow s)
        {
            if (v.Bursts) return;
            v.Burst();
            bool great = v.Kind == Being.Great;
            var px = _stage.Px(v.Middle);
            _fx.Pop(px, great ? 2.8f : v.Kind == Being.Lump ? 1.6f : 1.15f, ZanaSheet.Colours[(int)(s != null ? s.Signs[s.Signs.Length - 1] : Sign.Dash)]);
            _fx.Petals(px, great ? 40 : 9, great ? 820f : 460f, great ? 0.62f : 0.42f);
            _fx.Stars(px, great ? 26 : 5, great ? 760f : 380f, great ? 0.60f : 0.40f);
            _stage.Shake(great ? 1f : 0.3f);
            GameAudio.Sfx("zana_free", great ? 1f : 0.65f, great ? 0.8f : 1f, 0.05f);
            Comes(s != null ? s.Inside : Animal.Bunny, v.At);
            foreach (var k in _kids) k.Hop(Random.Range(0.12f, 0.24f), Random.Range(0.1f, 0.6f));
            _zana.Glad(0.8f);
            if (!great) return;
            Glad(3.5f);
            _zana.Spin();
            GameAudio.Sfx("zana_greatfree", 0.9f, 1f, 0f);
        }

        void Glad(float seconds)
        {
            _gladUntil = Mathf.Max(_gladUntil, _now + seconds);
            foreach (var a in _animals) a.Hop(Random.Range(0f, 1.2f));
        }

        /// <summary>The animal out of a shadow finds a place; the one longest there makes room.</summary>
        void Comes(Animal kind, Vector3 from)
        {
            bool big = kind >= Animal.Bear, air = kind is Animal.Bee or Animal.Ladybird;
            var spots = big ? Big : air ? Air : Ground;
            int first = big ? 100 : air ? 50 : 0, spot = -1;
            if (big) spot = kind - Animal.Bear;
            for (int i = 0; i < spots.Length && spot < 0; i++)
            {
                int j = (i + (from.x > 0f ? 1 : 0)) % spots.Length;
                if (!_animals.Exists(a => a.Spot == first + j)) spot = j;
            }
            if (spot < 0)
            {
                var old = _animals.Find(a => a.Spot >= first && a.Spot < first + 50);
                spot = old.Spot - first;
                old.Spot = -1;
                old.Off();
            }
            _animals.Add(new AnimalView(_folk, kind, new Vector3(from.x, Mathf.Max(0f, from.y - 0.1f), from.z), spots[spot], first + spot));
        }

        // ------------------------------------------------------------------------------------------------ everybody moves

        void MoveCast(float dt)
        {
            _blow += dt;
            bool title = _night == null, glad = _now < _gladUntil || _state == State.Won;
            var hour = title ? Hour.Dusk : _night.Hour;
            _dark = Mathf.MoveTowards(_dark, hour == Hour.Night && !(_night.Now == Night.Stage.Turning) || hour == Hour.Dusk && !title && _night.Now == Night.Stage.Turning ? 1f : hour == Hour.Dusk ? 0.35f : 0.15f, dt * 0.35f);
            if (!title && _night.Now == Night.Stage.Turning && _night.Since > 1.2f && !_turning)
            {
                _turning = true;
                _stage.Turn(hour + 1, 3.2f);
                GameAudio.Sfx("zana_turn", 0.7f, 1f, 0f);
                Song(SongOf(hour + 1));
            }
            if (title || _night.Now != Night.Stage.Turning) _turning = false;

            // ---- the kids
            bool worry = false;
            for (int i = 0; i < _kids.Length; i++)
            {
                var k = title ? _titleKids[i] : _night.Kids[i];
                worry |= k.Is == KidIs.Taken;
                float near = 99f;
                var look = _players[0].Held ? _stage.World(_players[0].At, -0.5f) : new Vector3(0f, 1.2f, -3f);
                foreach (var s in _shadows)
                {
                    if (s.Bursts) continue;
                    float d = Mathf.Abs(s.At.x - k.At.x);
                    if (d < near) { near = d; if (d < 2.2f) look = s.Top; }
                }
                if (_state == State.Won || glad) look = new Vector3(0f, 0.9f, -4f);
                _kids[i].Tick(k, dt, look, near, glad);
            }
            if (worry && _now > _bleatAt)
            {
                _bleatAt = _now + 2.4f;
                GameAudio.Sfx("zana_bleat", 0.45f, 1.2f, 0.06f);
            }

            // ---- the shadows
            for (int i = _shadows.Count - 1; i >= 0; i--)
            {
                var v = _shadows[i];
                var s = _night?.Find(v.Id);
                if (s != null && s.Doing == Doing.Free && s.Since > 0.45f && !v.Bursts) Burst(v, s);
                v.Tick(s, dt);
                if (_state == State.Lost && v.Slinks(dt)) s = null;
                if (v.Bursts ? !v.Finished : s != null && s.Doing != Doing.Left) continue;
                v.Leave();
                _shadows.RemoveAt(i);
            }
            for (int i = _animals.Count - 1; i >= 0; i--)
            {
                _animals[i].Tick(dt);
                if (!_animals[i].Gone) continue;
                _animals[i].Leave();
                _animals.RemoveAt(i);
            }

            // ---- Zana
            _zana.Now = _state == State.Won || glad ? ZanaFairy.Mood.Glad : _blow < 1.1f ? ZanaFairy.Mood.Blows : worry || _state == State.Lost ? ZanaFairy.Mood.Afraid
                : title ? (_time < 3.4f || Mathf.Repeat(_time, 14f) < 2.4f ? ZanaFairy.Mood.Waves : ZanaFairy.Mood.Calm) : _shadows.Count > 0 ? ZanaFairy.Mood.Brave : ZanaFairy.Mood.Calm;
            Vector3? wand = null;
            for (int k = 0; k < Players; k++) if (_players[k].Held && (wand == null || _players[k].CastAge < _players[1 - k].CastAge)) wand = _stage.World(_players[k].At, -0.6f);
            _zana.Tick(dt, wand, title ? ZanaFairy.TitlePlace : ZanaFairy.Place, title ? ZanaFairy.TitleSize : ZanaFairy.Size);
        }

        bool _turning;

        // ------------------------------------------------------------------------------------------------ the picture

        void Draw(float dt)
        {
            float w = _stage.Width, t = Time.unscaledTime;
            _fx.Aim(id => { var v = ViewOf(id); return v == null || v.Bursts ? (Vector2?)null : SignAt(id, v.At); });
            _fx.Tick(dt * _speedUp, w);

            // ---- soft shades under their feet
            _under.Begin();
            foreach (var k in _kids) if (k.At != default || _night == null) Shade(k.At, 0.36f, k.Air + k.At.y);
            foreach (var s in _shadows) Shade(new Vector3(s.At.x, 0f, s.At.z), s.Kind == Being.Great ? 1.25f : s.Kind == Being.Lump ? 0.75f : 0.5f, s.At.y);
            foreach (var a in _animals) Shade(new Vector3(a.At.x, 0f, a.At.z), a.High * (a.Kind == Animal.Goat ? 0.6f : 0.85f), a.At.y + a.Air);
            Shade(new Vector3(_zana.At.x, 0f, _zana.At.z), 0.70f, 0.75f);
            _under.End();

            _over.Begin();
            _fx.Motes(_over, w, _dark);
            if (_night != null)
            {
                DrawFalls();
                DrawFirefly();
                if (_state == State.Playing) DrawTeaching();
            }
            _fx.Draw(_over);
            for (int k = Players - 1; k >= 0; k--) DrawWand(k, t);
            switch (_state)
            {
                case State.Title:
                    _hud.Title(w, _time, _progress, _number, _two, _changed);
                    if (_two && !Keys) for (int k = 0; k < 2; k++) _hud.GateOf(_slots[k], _slots.TooClose, w * (0.755f + 0.125f * k), 760f, t, 0.95f);
                    else _hud.Gate(_input, Mathf.Min(w - 230f, w * 0.83f), 760f, t, 1.15f);
                    break;
                case State.Playing:
                    if (_night.Lost == 0 && _night.Hour == Hour.Dusk && _time < 2f) _hud.Begins(w, _time, _night.Number);
                    if (_paused)
                    {
                        if (_two) for (int k = 0; k < 2; k++) _hud.GateOf(_slots[k], false, w * (0.40f + 0.20f * k), 470f, t, 1.35f);
                        else _hud.Gate(_input, w * 0.5f, 470f, t, 1.6f);
                    }
                    else
                    {
                        if (_clockFullFor > 1.6f) _hud.ArmsUp(w, t, ZanaHud.Ease((_clockFullFor - 1.6f) * 3f));
                        if (!_two) _hud.Edge(_input, w, t);
                    }
                    break;
                case State.Lost:
                    if (_time > 1.2f) Way(w * 0.5f, 905f, t, 1.15f);
                    break;
                case State.Won:
                    _hud.Won(w, _time, _night.Number, _wonBells);
                    if (_time > 3.2f) Way(Mathf.Min(w - 230f, w * 0.83f), 760f, t, 1.15f);
                    break;
            }
            _over.End();
        }

        void Way(float x, float y, float t, float size)
        {
            if (_two && !Keys) for (int k = 0; k < 2; k++) _hud.GateOf(_slots[k], false, x + (k == 0 ? -100f : 100f), y, t, size * 0.85f);
            else _hud.Gate(_input, x, y, t, size);
        }

        void Shade(Vector3 at, float wide, float up)
        {
            // (blended as light, a dark shade shows far less than its alpha says: a wide soft one and a tight one under the feet)
            float s = _stage.Scale(at) / 128f, high = Mathf.Clamp01(1f - up * 0.55f);
            var px = _stage.Px(new Vector3(at.x, 0.015f, at.z));
            var dark = new Color(0.03f, 0.07f, 0.10f);
            _under.Put(ZanaSheet.Shade, px, wide * 2.3f * s * (0.7f + 0.3f * high), 0.85f * high, 0f, dark, 0f, 1f, 0.30f);
            _under.Put(ZanaSheet.Shade, px, wide * 1.35f * s * (0.7f + 0.3f * high), 0.95f * high * high, 0f, dark, 0f, 1f, 0.28f);
        }

        /// <summary>A kid that falls sinks down in a bubble.</summary>
        void DrawFalls()
        {
            foreach (var k in _kids)
                if (k.Falls) _over.Put(ZanaSheet.Bubble, _stage.Px(k.At + Vector3.up * (k.High * 0.5f)), 1.02f + 0.03f * Mathf.Sin(_now * 9f), 1f, 6f * Mathf.Sin(_now * 5f));
        }

        void DrawFirefly()
        {
            if (_night.Firefly == null) return;
            var at = FireflyPx();
            float a = Mathf.Clamp01(Mathf.Min(_night.FireflyAge * 3f, (NightRules.FireflySeconds - _night.FireflyAge) * 2f)), beat = 1f + 0.14f * Mathf.Sin(_now * 7f);
            _over.Put(ZanaSheet.Glow, at, 1.7f * beat, 0.9f * a, 0f, ZanaFx.Gold, 0.85f);
            _over.Put(ZanaSheet.Halo, at, 0.42f * (1.1f + 0.25f * Mathf.Repeat(_now, 1f)), (1f - Mathf.Repeat(_now, 1f)) * a, 0f, ZanaFx.Cream, 0.7f);
            _over.Put(ZanaSheet.Spark, at, 0.62f * beat, a, 12f * Mathf.Sin(_now * 2.5f));
        }

        /// <summary>A sign nobody has drawn before: a small wand draws it beside the shadow, again and again.</summary>
        void DrawTeaching()
        {
            foreach (var s in _night.Shadows)
            {
                if (!s.Teach || !s.Alive || s.Doing != Doing.Waits) continue;
                float w = _stage.Width, age = Mathf.Min(1f, s.Since * 2f);
                // (on Zana's other side: across her neither can be seen)
                var mid = new Vector2(w * 0.5f - Mathf.Sign(s.At.x) * 430f, 420f);
                const float size = 300f;
                _path.Clear();
                for (int i = 0; i <= 40; i++) _path.Add(mid + SignShapes.At(s.Wears, i / 40f) * size);
                var c = (Color)ZanaSheet.Colours[(int)s.Wears];
                _over.Ribbon(_path, 0, _path.Count, ZanaSheet.Core, _ => 50f, _ => 0.32f * age, ZanaFx.Ink);
                _over.Ribbon(_path, 0, _path.Count, ZanaSheet.Core, _ => 32f, _ => 0.80f * age, ZanaFx.Cream);
                float t = Mathf.Repeat(_now, 1.7f) / 1.05f;
                int to = Mathf.RoundToInt(ZanaHud.Ease(t) * 40f);
                float fade = Mathf.Clamp01((1.62f - t) * 4f) * age;
                if (to > 1)
                {
                    _over.Ribbon(_path, 0, to + 1, ZanaSheet.Band, _ => 74f, _ => 0.7f * fade, c, 0.5f, true);
                    _over.Ribbon(_path, 0, to + 1, ZanaSheet.Core, _ => 26f, _ => fade, c);
                }
                Clock(_path[Mathf.Clamp(to, 0, 40)], 0.46f, fade, 12f, 5);
                return;
            }
        }
        readonly List<Vector2> _path = new List<Vector2>(64);

        void Clock(Vector2 at, float size, float alpha, float turn, int stage, bool flipped = true) =>
            _over.Put(ZanaSheet.Wands[stage], at, size, alpha, turn, null, 0f, flipped ? -1f : 1f, 1f, new Vector2(0.5f, ZanaSheet.WandHeart));

        /// <summary>The trail as the hand went: a point a picture is far apart where the hand is quick, so a curve goes through
        /// them. A sharp corner stays one (nothing swings round it).</summary>
        void Rounded(IReadOnlyList<Vector2> pts, IReadOnlyList<float> at)
        {
            _way.Clear(); _wayAt.Clear();
            int n = pts.Count;
            Vector2 Goes(int i)
            {
                if (i <= 0 || i >= n - 1) return default;
                Vector2 a = pts[i] - pts[i - 1], b = pts[i + 1] - pts[i];
                float la = a.magnitude, lb = b.magnitude;
                if (la < 1f || lb < 1f || Vector2.Dot(a, b) < 0.2f * la * lb) return default;
                return (a / la + b / lb).normalized;
            }
            for (int i = 0; i < n; i++)
            {
                _way.Add(pts[i]); _wayAt.Add(at[i]);
                if (i == n - 1) break;
                float far = (pts[i + 1] - pts[i]).magnitude;
                int more = Mathf.Min(8, (int)(far / 22f));
                if (more < 1) continue;
                var straight = pts[i + 1] - pts[i];
                Vector2 from = Goes(i), to = Goes(i + 1);
                from = from == default ? straight : from * far;
                to = to == default ? straight : to * far;
                for (int j = 1; j <= more; j++)
                {
                    float u = (float)j / (more + 1), u2 = u * u, u3 = u2 * u;
                    _way.Add((2f * u3 - 3f * u2 + 1f) * pts[i] + (u3 - 2f * u2 + u) * from + (3f * u2 - 2f * u3) * pts[i + 1] + (u3 - u2) * to);
                    _wayAt.Add(Mathf.Lerp(at[i], at[i + 1], u));
                }
            }
        }
        readonly List<Vector2> _way = new List<Vector2>(256);
        readonly List<float> _wayAt = new List<float>(256);

        void DrawWand(int k, float t)
        {
            var p = _players[k];
            // ---- the sign just drawn: it flashes in its colour and spreads
            if (p.Drawn != null && p.CastAge < 0.42f)
            {
                float a = 1f - p.CastAge / 0.42f, e = 1f - a;
                _over.Ribbon(p.Drawn, 0, p.Drawn.Length, ZanaSheet.Band, _ => 90f + 130f * e, _ => 0.9f * a, p.DrawnIn, 0.6f, true);
                _over.Ribbon(p.Drawn, 0, p.Drawn.Length, ZanaSheet.Core, _ => 26f * a + 4f, _ => a, Color.Lerp(p.DrawnIn, Color.white, 0.55f));
            }
            if (p.Show <= 0f) return;
            // ---- its trail: thin where it's old
            Rounded(p.Trail, p.TrailAt);
            int n = _way.Count;
            if (n > 2)
            {
                float now = Time.unscaledTime;
                float Age(float q) => Mathf.Clamp01(1f - (now - _wayAt[Mathf.Clamp(Mathf.RoundToInt(q * (n - 1)), 0, n - 1)]) / 0.42f);
                _over.Ribbon(_way, 0, n, ZanaSheet.Band, q => 18f + 62f * Age(q), q => 0.75f * Age(q) * p.Show, Lights[k], 0.65f, true);
                _over.Ribbon(_way, 0, n, ZanaSheet.Core, q => 2f + 9f * Age(q), q => 0.85f * Age(q) * p.Show, ZanaFx.Cream, 0.6f);
            }
            int seeds = _night != null ? _night.Seeds : NightRules.ClockFull;
            bool full = seeds >= NightRules.ClockFull;
            int stage = full ? 5 : seeds == 0 ? 0 : 1 + (seeds - 1) * 4 / (NightRules.ClockFull - 1);
            float beat = full && _night != null ? 0.5f + 0.5f * Mathf.Sin(t * 7f) : 0f, turn = p.Tilt + 3f * Mathf.Sin(t * 1.7f);
            _over.Put(ZanaSheet.Glow, p.At, 1.25f + 0.75f * beat, (0.60f + 0.35f * beat) * p.Show, 0f, Lights[k], 0.85f);
            if (full && _night != null) _over.Put(ZanaSheet.Halo, p.At, 0.44f + 0.35f * Mathf.Repeat(t * 1.1f, 1f), (1f - Mathf.Repeat(t * 1.1f, 1f)) * p.Show, 0f, ZanaFx.Cream, 0.8f);
            Clock(p.At, 0.50f * (1f + 0.06f * beat) * (0.6f + 0.4f * p.Show), p.Show, turn, stage, p.Wand.Hand == 1);
        }
    }
}
