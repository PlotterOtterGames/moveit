using System.Collections.Generic;
using MoveIt.Games.Paint;
using MoveIt.Motion;
using UnityEngine;

namespace MoveIt.Games.Iks
{
    /// <summary>What one sees of Iks!: the booth, the mirror with the paint and the bodies' splats, the paintbrush, the photos, the screen.</summary>
    public sealed partial class IksGame
    {
        Transform _root;
        float _pp;
        IksInk _ink, _over, _stamp;
        IksSprites _doll, _under, _lampsLit, _top;
        IksHud _hud;
        PaintPal _pal;
        readonly IksMarks _marks = new IksMarks(), _name = new IksMarks();
        Material _overPaint;

        // the photos: the newest last
        const int Most = 12;
        const float BigWide = 1150f, StripWide = 214f;
        readonly List<IksPrint> _photos = new List<IksPrint>(), _spare = new List<IksPrint>();
        IksPrint _big;
        bool _away;
        float _landAt = -1f, _shake, _white;
        readonly float[] _lit = new float[3];

        // the brush
        Vector2 _from;
        /// <summary>What the last photo gave each.</summary>
        readonly int[] _gained = new int[2];
        float _sinceScore = 9f, _nobody, _small, _palSize = 300f;
        int _stroke = -1;
        const float PalSize = 300f, PalPaints = 235f;

        readonly float[] _touch = new float[32];
        readonly bool[] _on = new bool[32];

        struct Fleck
        {
            public Vector2 At, Speed;
            public float Size, Age, Life, Turn;
            public int Look;
            public bool Star;
        }
        readonly List<Fleck> _flecks = new List<Fleck>();
        readonly System.Random _r = new System.Random(3);
        float Rand(float a, float b) => a + (float)_r.NextDouble() * (b - a);

        void MakeScene()
        {
            cam.orthographic = true;
            _pp = cam.orthographicSize * 2f / 1080f;
            _root = new GameObject("Booth px").transform;
            _root.SetParent(transform, false);
            var c = cam.transform.position;
            _root.SetPositionAndRotation(new Vector3(c.x - 960f * _pp, c.y + 540f * _pp, 0f), Quaternion.identity);
            _root.localScale = new Vector3(_pp, -_pp, 1f);
            _mirror = new IksMirror(kit, _root);
            kit.paint.SetVector("_Clip", new Vector4(IksKit.Mirror.xMin, IksKit.Mirror.yMin, IksKit.Mirror.xMax, IksKit.Mirror.yMax));
            _overPaint = new Material(kit.paint);
            _doll = new IksSprites(kit.sprite, kit.sheet, "Doll", _root, 2);
            _ink = new IksInk(kit.paint, _root, 3);
            _under = new IksSprites(kit.sprite, kit.sheet, "Under", _root, 4);
            _lampsLit = new IksSprites(kit.sprite, kit.lamps, "Lamps", _root, 5);
            _over = new IksInk(_overPaint, _root, 18) { Inside = 0f };
            _stamp = new IksInk(kit.paint, null, 0) { Inside = 0f };
            _top = new IksSprites(kit.sprite, kit.sheet, "Screen", _root, 40);
            _hud = new IksHud(_top);
            _pal = new PaintPal(kit.pal, kit.palMaterial, transform) { Paint = IksKit.Red };
            _pal.Stand(IksKit.Stand, PalSize);
            _from = Tip0;
            _name.Name(new Vector2(960f, 520f), 1f, 0.7f, 3.6f);
        }

        void DropScene()
        {
            _mirror?.Destroy();
            _ink?.Destroy();
            _over?.Destroy();
            _stamp?.Destroy();
            _doll?.Destroy();
            _under?.Destroy();
            _lampsLit?.Destroy();
            _top?.Destroy();
            _pal?.Destroy();
            foreach (var p in _photos) p.Destroy();
            foreach (var p in _spare) p.Destroy();
            if (_overPaint != null) Destroy(_overPaint);
        }

        Vector3 ToWorld(Vector2 px)
        {
            var c = cam.transform.position;
            return new Vector3(c.x + (px.x - 960f) * _pp, c.y + (540f - px.y) * _pp, 0f);
        }

        /// <summary>The tip of its hair as it stands.</summary>
        Vector2 Tip0 => _pal.Feet - new Vector2(0f, _pal.Size);

        // ------------------------------------------------------------------------------------------------ what happens

        /// <summary>A page to paint.</summary>
        void Paints(Page page)
        {
            _marks.Of(page, _mirror);
            _from = Tip0;
            _palSize = _pal.Size;
            _stroke = -1;
            for (int i = 0; i < _touch.Length; i++) { _touch[i] = 0f; _on[i] = false; }
        }

        void Lamp(int n)
        {
            _lit[n - 1] = 1f;
            GameAudio.Sfx("iks_lamp", 0.6f, n == 3 ? 1.335f : 1f, 0f);
        }

        /// <summary>The photo: the mirror as it is, the bodies' paint where it was at that moment.</summary>
        void Taken(Verdict[] seen)
        {
            IksPrint p;
            if (_photos.Count >= Most) { p = _photos[0]; _photos.RemoveAt(0); }
            else if (_spare.Count > 0) { p = _spare[^1]; _spare.RemoveAt(_spare.Count - 1); }
            else p = new IksPrint(kit.print, _root, 800, 600);
            _stamp.Begin();
            _marks.Draw(_stamp, 99f);
            for (int k = 0; k < Players; k++) Wear(_stamp, k, _inPhoto[k], 9f);
            _stamp.End();
            _mirror.Take(p, _stamp, kit.paint, MadeUp ? _doll : null);
            bool painted = false, golden = false;
            foreach (var v in seen) { painted |= !v.Clean; golden |= v.Golden; }
            p.How = painted ? 0 : golden ? 2 : 1;
            p.From = -1e6f;
            p.Alpha = 1f;
            p.Order = 12;
            p.Put(IksKit.Mirror.center, IksKit.Mirror.width * 1.02f, 0f);
            p.Go(IksKit.Mirror.center + new Vector2(0f, 6f), BigWide, (_run.Number % 2 == 0 ? -1f : 1f) * 1.8f, 0.32f, 0.06f, true);
            _photos.Add(p);
            _big = p;
            _away = false;
        }

        void Told(Verdict[] seen)
        {
            _sinceScore = 0f;
            for (int k = 0; k < Players; k++) _gained[k] = seen[k].Golden ? 2 : seen[k].Clean ? 1 : 0;
            bool painted = false, golden = false;
            foreach (var v in seen) { painted |= !v.Clean; golden |= v.Golden; }
            _landAt = painted ? 0.55f : -1f;
            if (golden)
            {
                GameAudio.Sfx("iks_gold", 0.85f, 1f, 0f);
                _pal.Cheer(1.3f);
                // (round whose photo it is)
                for (int k = 0; k < Players; k++)
                    if (seen[k].Golden && _big != null)
                    {
                        var on = _big.Of(In01(_mirror.Px((_inPhoto[k].Shoulders + _inPhoto[k].Hips) * 0.5f)), out _);
                        for (int i = 0; i < 12; i++) Star(on + new Vector2(Rand(-230f, 230f), Rand(-260f, 220f)));
                    }
            }
            else if (!painted)
            {
                GameAudio.Sfx("iks_clean", 0.7f, 1f, 0f);
                _pal.Hop();
            }
            for (int k = 0; k < seen.Length; k++)
            {
                var v = seen[k];
                string what = v.Golden ? "golden" : v.Clean ? v.Os > 0 ? $"clean, {v.Got} of {v.Os} Os" : "clean" : $"painted: {v.Part}";
                Debug.Log($"[Iks] Photo {_run.Number + 1}, player {k + 1}: {what} ({_run.Page.Move[k]}, strength {_run.Who[k].Strength:0.00})");
            }
        }

        /// <summary>The splat lands where they were touched, on the photo, and from then on it is on them.</summary>
        void Lands()
        {
            _landAt = -1f;
            _shake = 1f;
            GameAudio.Sfx("iks_splat", 0.95f, 1f, 0.06f);
            _pal.Wow(1.1f);
            _stamp.Begin();
            for (int k = 0; k < Players; k++)
            {
                if (_verdicts[k].Clean) continue;
                var (at, size, look, turn) = Splatted(k);
                _stamp.Splat(at, size, look, turn, IksKit.Red);
                if (_big == null) continue;
                var on = _big.Of(In01(at), out float scale);
                for (int i = 0; i < 11; i++)
                {
                    float a = Rand(0f, 6.283f), v = Rand(260f, 900f);
                    _flecks.Add(new Fleck { At = on, Speed = new Vector2(Mathf.Cos(a), Mathf.Sin(a) - 0.5f) * v, Size = Rand(26f, 64f), Life = Rand(0.45f, 0.9f), Look = i, Turn = Rand(0f, 360f) });
                }
            }
            _stamp.End();
            if (_big != null) _mirror.Stamp(_big, _stamp, kit.paint);
        }

        static Vector2 In01(Vector2 px) => new Vector2((px.x - IksKit.Mirror.xMin) / IksKit.Mirror.width, (px.y - IksKit.Mirror.yMin) / IksKit.Mirror.height);

        /// <summary>A player's newest splat as it is on the photo (mirror pixels).</summary>
        (Vector2 at, float size, int look, float turn) Splatted(int k)
        {
            var list = _run.Who[k].Splats;
            var s = list.Count > 0 ? list[^1] : default;
            var (at, turn) = PlaceOf(_inPhoto[k], s);
            return (at, SplatSize(_inPhoto[k]), s.Look, turn);
        }

        float SplatSize(Figure f) => 0.86f * f.Unit * _mirror.PerUnit;

        /// <summary>Where a splat is on a body, and how it is turned with the part it is on.</summary>
        (Vector2 at, float turn) PlaceOf(Figure f, in Splat s)
        {
            var (_, along) = f.Frame(s.Part);
            return (_mirror.Px(IksRun.Place(f, s)), s.Look * 47f - Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg);
        }

        void Star(Vector2 at) => _flecks.Add(new Fleck { At = at, Speed = new Vector2(Rand(-120f, 120f), Rand(-420f, -120f)), Size = Rand(0.35f, 0.8f), Life = Rand(0.8f, 1.5f), Turn = Rand(-30f, 30f), Star = true });

        void ClearPhotos()
        {
            foreach (var p in _photos)
            {
                p.Alpha = 0f;
                p.Tick(0f);
                _spare.Add(p);
            }
            _photos.Clear();
            _big = null;
            _landAt = -1f;
            _flecks.Clear();
        }

        /// <summary>After a run its photos lie side by side.</summary>
        void Album()
        {
            _big = null;
            int n = _photos.Count, across = n <= 4 ? n : n <= 6 ? 3 : 4, down = Mathf.CeilToInt(n / (float)Mathf.Max(1, across));
            if (n == 0) return;
            const float left = 356f, right = 1564f, top = 300f, bottom = 1010f, gap = 20f;
            float wide = Mathf.Min((right - left) / across - gap, ((bottom - top) / down - gap) / 0.768f, 400f), high = IksPrint.High(wide);
            for (int i = 0; i < n; i++)
            {
                int row = i / across, col = i % across, here = row == down - 1 ? n - row * across : across;
                var at = new Vector2((left + right) * 0.5f + (col - (here - 1) * 0.5f) * (wide + gap), (top + bottom) * 0.5f + (row - (down - 1) * 0.5f) * (high + gap));
                _photos[i].From = -1e6f;
                _photos[i].Order = 7 + i;
                _photos[i].Alpha = 1f;
                _photos[i].Go(at, wide, Rand(-2.6f, 2.6f), 0.5f, 0.15f + 0.07f * i, true);
            }
            GameAudio.Sfx("iks_over", 0.85f, 1f, 0f);
            if (_run.Winner >= 0) _pal.Cheer(3f);
        }

        // ------------------------------------------------------------------------------------------------ a frame

        void Draw(float dt, float real)
        {
            var stage = _run != null ? _run.Now : IksRun.Stage.Ready;
            bool playing = _state == State.Playing;
            Photos(dt, stage);

            // where there is no camera, the body itself
            _doll.Begin();
            if (_state != State.Title)
                for (int k = 0; k < Players; k++)
                    if (_players[k].Pilot != null && _state == State.Playing)
                    {
                        _players[k].Live.Capsules(_caps);
                        var colour = k == 0 ? new Color32(74, 104, 150, 255) : new Color32(150, 104, 74, 255);
                        foreach (var c in _caps) _doll.Limb(_mirror.Px(c.A), _mirror.Px(c.B), c.R * _mirror.PerUnit, colour);
                    }
            _doll.End();

            // the paint on the glass, and on the bodies
            _ink.Begin();
            if (_state == State.Title) Title(real);
            if (playing && stage is IksRun.Stage.Painting or IksRun.Stage.Lamps or IksRun.Stage.Flash)
            {
                Touches(dt);
                _marks.Draw(_ink, _run.At, 1f, Moves);
            }
            if (playing)
                for (int k = 0; k < Players; k++)
                    if (_players[k].Seen) Wear(_ink, k, _players[k].Live, _landAt >= 0f ? 0f : 9f);
            _ink.End();

            Brush(dt, stage, playing);
            Lights(real, stage, playing);
            Flecks(dt);
            Screen(real, stage, playing);
        }

        /// <summary>The splats on a player. <paramref name="newest"/>: seconds the newest has been on them (it lands on the photo first).</summary>
        void Wear(IksInk ink, int k, Figure f, float newest)
        {
            var list = _run.Who[k].Splats;
            float size = SplatSize(f);
            for (int i = 0; i < list.Count; i++)
            {
                bool fresh = i == list.Count - 1 && newest <= 0f && !_verdicts[k].Clean;
                if (fresh) continue;
                var (a, b) = Figure.Ends(list[i].Part);
                if (!f.Seen(a) || !f.Seen(b)) continue;            // (a limb the camera isn't sure of: its paint waits)
                var (at, turn) = PlaceOf(f, list[i]);
                ink.Splat(at, size, list[i].Look, turn, IksKit.Red);
            }
        }

        /// <summary>What is touched shows it before the photo does: an X trembles, an O swells.</summary>
        void Touches(float dt)
        {
            var page = _run.Page;
            for (int i = 0; i < page.Marks.Count && i < _on.Length; i++) _on[i] = false;
            for (int k = 0; k < Players; k++)
            {
                if (!_players[k].Seen) continue;
                var f = _players[k].Live;
                f.Capsules(_caps);
                for (int i = 0; i < page.Marks.Count && i < _on.Length; i++)
                {
                    var m = page.Marks[i];
                    if (_run.At < m.End || m.Kind == Kind.O && m.Player != k) continue;
                    _on[i] |= m.Gap(_caps) < (m.Kind == Kind.O ? 0.04f : -0.05f) * f.Unit;
                }
            }
            for (int i = 0; i < page.Marks.Count && i < _on.Length; i++)
            {
                if (_on[i] && _touch[i] <= 0.02f) GameAudio.Sfx(page.Marks[i].Kind == Kind.O ? "iks_touch" : "iks_squelch", page.Marks[i].Kind == Kind.O ? 0.6f : 0.4f);
                _touch[i] = Mathf.MoveTowards(_touch[i], _on[i] ? 1f : 0f, dt / (_on[i] ? 0.10f : 0.25f));
            }
        }

        /// <summary>That player touches one of their own Xs.</summary>
        bool InTheirs(int k)
        {
            var marks = _run.Page.Marks;
            for (int i = 0; i < marks.Count && i < _touch.Length; i++) if (marks[i].Player == k && marks[i].Kind != Kind.O && _touch[i] > 0f) return true;
            return false;
        }

        (Vector2, float) Moves(int i)
        {
            if (i >= _touch.Length || _touch[i] <= 0f) return (Vector2.zero, 1f);
            float t = _run.At, k = _touch[i];
            return _run.Page.Marks[i].Kind == Kind.O
                ? (Vector2.zero, 1f + k * (0.13f + 0.04f * Mathf.Sin(t * 11f)))
                : (new Vector2(Mathf.Sin(t * 41f) * 5f, Mathf.Cos(t * 33f) * 3f) * k, 1f + 0.04f * k * Mathf.Sin(t * 27f));
        }

        void Title(float dt)
        {
            bool there = Anybody;
            _nobody = there ? 0f : _nobody + dt;
            float was = _small;
            _small = Mathf.MoveTowards(_small, there ? 1f : 0f, dt / 0.55f);
            if (was != _small)
            {
                float k = Mathf.SmoothStep(0f, 1f, _small);
                bool written = _time > 4.6f || there;
                _name.Name(Vector2.Lerp(new Vector2(960f, 520f), new Vector2(960f, 158f), k), Mathf.Lerp(1f, 0.30f, k), written ? -20f : 0.7f, 3.6f);     // (up between the two)
            }
            _name.Draw(_ink, _time);
        }

        void Brush(float dt, IksRun.Stage stage, bool playing)
        {
            IksMarks what = null;
            float t = 0f, off = 0f;
            if (playing && stage == IksRun.Stage.Painting) { what = _marks; t = _run.At; }
            else if (_state == State.Title && _small <= 0f && _time < _name.Done && _name.All[0].Begin > 0f) { what = _name; t = _time; off = 0.25f; }
            if (what != null)
            {
                var tip = what.Tip(t, _from, off, out var on, out bool paints);
                _palSize = Mathf.MoveTowards(_palSize, PalPaints, dt * 300f);
                _pal.Stand(_pal.Feet, _palSize);
                if (_pal.Paint != on.Colour) { _pal.Paint = on.Colour; _pal.Dip(); }
                int i = what.All.IndexOf(on);
                if (paints && i != _stroke)
                {
                    _stroke = i;
                    if (on.Mark >= 0 && on.Colour == IksKit.Green) GameAudio.Sfx("iks_ring", 0.5f);
                    else GameAudio.Sfx($"iks_stroke_{1 + i % 3}", on.Mark >= 0 ? 0.55f : 0.35f);
                }
                _pal.Tip = tip;
                _pal.Look = null;
            }
            else
            {
                if (_pal.Tip != null)
                {
                    _pal.Tip = null;
                    if (_state == State.Title) _pal.Wave(2.2f);
                }
                _pal.GoTo(IksKit.Stand, PalSize);
                Vector2? look = null;
                if (playing && stage == IksRun.Stage.Shown && _big != null) look = _big.At;
                else
                    foreach (var p in _players)
                        if (p.Seen && p.Live.Whole) { look = _mirror.Px(p.Live[Motion.Joint.Nose]); break; }
                _pal.Look = look;
            }
            // it shows what to do: both arms up
            bool shows = _state == State.Title && _small > 0.5f && _slots.BothCanPlay;
            float up = shows ? 1f : 0f;
            _pal.RaiseRight = Mathf.MoveTowards(_pal.RaiseRight, up, dt * 3f);
            _pal.RaiseLeft = Mathf.MoveTowards(_pal.RaiseLeft, up, dt * 3f);
            _pal.Update(dt, ToWorld, _pp);
        }

        void Photos(float dt, IksRun.Stage stage)
        {
            _shake = Mathf.MoveTowards(_shake, 0f, dt / 0.45f);
            if (_big != null && _run != null)
            {
                if (_landAt >= 0f && _run.Since >= _landAt && stage != IksRun.Stage.Flash) Lands();
                if (!_away && stage == IksRun.Stage.Shown && _run.Since > IksRun.Look(_landAt >= 0f || _big.How == 0) - 0.42f)
                {
                    _away = true;
                    _big.Go(new Vector2(IksKit.Slot.x, IksKit.Slot.y - IksPrint.High(StripWide) * 0.5f - 20f), StripWide, 0f, 0.36f);
                    GameAudio.Sfx("iks_slide", 0.5f);
                }
                else if (_away && !_big.Moves)
                {
                    // out of the slot it comes, the others move down
                    _big.From = IksKit.Slot.y + 4f;
                    _big.Order = 6;
                    float high = IksPrint.High(StripWide) + 14f, y = IksKit.Slot.y + 28f + high * 0.5f;
                    for (int i = 0; i < _photos.Count; i++)
                    {
                        int from = _photos.Count - 1 - i;
                        _photos[i].Go(new Vector2(IksKit.Slot.x, y + from * high), StripWide, 0f, 0.42f);
                    }
                    _big = null;
                }
            }
            for (int i = 0; i < _photos.Count; i++)
            {
                var p = _photos[i];
                // (five hang there, the older ones have been taken off)
                if (_state == State.Playing) p.Alpha = Mathf.MoveTowards(p.Alpha, _photos.Count - 1 - i - (_big != null ? 1 : 0) < 5 ? 1f : 0f, dt * 4f);
                p.Tick(dt);
                if (p == _big && _shake > 0f && !p.Moves) p.Turn += Mathf.Sin(_time * 60f) * _shake * 0.5f;
            }
        }

        void Lights(float dt, IksRun.Stage stage, bool playing)
        {
            _lampsLit.Begin();
            int lit = playing ? _run.Lamps : 0;
            if (playing && stage == IksRun.Stage.Shown) lit = 0;
            for (int i = 0; i < 3; i++)
            {
                bool on = i < lit;
                if (_state == State.Title) on = Mathf.Repeat(_time * 0.9f, 3f) >= i && Mathf.Repeat(_time * 0.9f, 3f) < i + 1;
                _lit[i] = Mathf.MoveTowards(_lit[i], on ? 1f : 0f, dt / (on ? 0.05f : 0.3f));
                float x = IksKit.Lamp[i].x - 42f;
                var uv = new Rect((x - IksKit.Lamps.x) / IksKit.Lamps.width, 0f, 84f / IksKit.Lamps.width, 1f);
                if (_lit[i] > 0f) _lampsLit.Part(new Rect(x, 0f, 84f, 64f), uv, _lit[i]);
            }
            _lampsLit.End();
        }

        void Flecks(float dt)
        {
            _over.Begin();
            // the splat on its way onto the photo
            if (_landAt >= 0f && _big != null && _run.Now == IksRun.Stage.Shown && _run.Since > _landAt - 0.10f)
            {
                float k = Mathf.Clamp01((_run.Since - _landAt + 0.10f) / 0.10f);
                for (int i = 0; i < Players; i++)
                {
                    if (_verdicts[i].Clean) continue;
                    var (at, size, look, turn) = Splatted(i);
                    _over.Splat(_big.Of(In01(at), out float scale), size * scale * Mathf.Lerp(2.4f, 1f, k), look, turn, IksKit.Red, k);
                }
            }
            for (int i = _flecks.Count - 1; i >= 0; i--)
            {
                var f = _flecks[i];
                f.Age += dt;
                if (f.Age >= f.Life) { _flecks.RemoveAt(i); continue; }
                f.Speed.y += (f.Star ? 520f : 1900f) * dt;
                f.At += f.Speed * dt;
                _flecks[i] = f;
                if (!f.Star)
                {
                    float fast = f.Speed.magnitude;
                    _over.Drop(f.At, f.Size * (1f - 0.4f * f.Age / f.Life), f.Look, Mathf.Atan2(f.Speed.y, f.Speed.x) * Mathf.Rad2Deg - 90f, IksKit.Red, 1f, 1f + Mathf.Min(0.7f, fast / 1500f));
                }
            }
            _over.End();
        }

        void Screen(float dt, IksRun.Stage stage, bool playing)
        {
            _sinceScore += dt;
            _under.Begin();
            if (_state == State.Results) _under.Fill(IksKit.Mirror, new Color(0.13f, 0.09f, 0.18f, 0.86f * IksHud.Ease(_time * 2.5f)));
            else if (playing && _paused) _under.Fill(IksKit.Mirror, new Color(0.13f, 0.09f, 0.18f, 0.7f));
            _under.End();

            _top.Begin();
            foreach (var f in _flecks)
                if (f.Star) _top.Put(IksSheet.Star, f.At, f.Size * IksHud.Pop(f.Age * 1.6f), 1f - IksHud.Ease(f.Age / f.Life * 1.6f - 0.6f), f.Turn + f.Speed.x * f.Age * 0.4f);
            float gateX = IksKit.Mirror.xMax - 150f, gateY = IksKit.Mirror.yMax - 160f;
            float SideOf(int k) => k == 0 ? IksKit.Mirror.xMin + 150f : gateX;
            switch (_state)
            {
                case State.Title:
                    _hud.ForTwo(_time);
                    float shown = IksHud.Ease((_time - (_small > 0f ? 0f : 4.2f)) * 2f);      // (the name is written first)
                    if (MadeUp) _hud.Press(gateX, gateY, _time, 1.1f, shown);
                    else for (int k = 0; k < Players; k++) _hud.GateOf(_slots[k], _slots.TooClose, SideOf(k), gateY, _time, 1.1f, shown);
                    break;
                case State.Playing:
                    _hud.Scores(Score(0), Score(1), _gained, _run.Who[0].Photos, _sinceScore);
                    if (_run.Deciding) _hud.Decides(_time);
                    // the first page: whoever is still in their X is shown the way out of it
                    if (!_paused && _run.Number == 0 && _run.Page != null && stage is IksRun.Stage.Lamps)
                        for (int k = 0; k < Players; k++)
                            if (InTheirs(k)) _hud.Aside(SideOf(k), gateY, _time, 1.1f * IksHud.Pop(_run.Since * 1.4f), _run.Page.Way[k].X < 0f);
                    if (!_paused && Close)
                        for (int k = 0; k < Players; k++)
                            if (_close[k]) _hud.GoBack(SideOf(k), gateY, _time, 1.2f);
                    if (_paused)
                        for (int k = 0; k < Players; k++)
                            if (!Here(k)) _hud.GateOf(_slots[k], false, k == 0 ? 700f : 1220f, 560f, _time, 1.4f);
                    break;
                case State.Results:
                    _hud.After(_time, Score(0), Score(1), _run.Winner);
                    if (_time < 2.4f) break;
                    if (MadeUp) _hud.Press(IksKit.Slot.x, 560f, _time, 1.1f);
                    else for (int k = 0; k < Players; k++) _hud.GateOf(_slots[k], false, IksKit.Slot.x, k == 0 ? 420f : 720f, _time, 1f);
                    break;
            }
            if (stage != IksRun.Stage.Flash || !playing) _white = Mathf.MoveTowards(_white, 0f, dt / 0.28f);
            if (_white > 0f)
            {
                _top.Fill(IksKit.Booth, new Color(1f, 1f, 1f, 0.35f * _white));
                _top.Fill(IksKit.Mirror, new Color(1f, 1f, 1f, 0.95f * _white));
            }
            _top.End();
        }
    }
}
