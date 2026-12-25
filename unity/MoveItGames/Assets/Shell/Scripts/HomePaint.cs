using System;
using MoveIt.Games;
using MoveIt.Motion;
using UnityEngine;

namespace MoveIt.Shell
{
    /// <summary>
    /// The home screen's pencil: round shapes, signs, words and the small person, all into one batch (tools/home/hud.py's sheet; drawn inside OnGUI). Screen pixels, 1080 high, y down.
    /// Words lie over everything else of the same batch, so what comes in front (a panel) has a batch of its own.
    /// </summary>
    public sealed class HomePaint : IDisposable
    {
        public static readonly Color Night = Hex("#141938"), Cream = Hex("#FFF6E3"), Paper = Hex("#FFFDF7"), Sun = Hex("#FFC93C"), Coral = Hex("#FF5A4E"), Sky = Hex("#31C6F4"),
                                     Grape = Hex("#7B61FF"), Leaf = Hex("#3FA85A"), Mist = Hex("#ECE9F3"), Quiet = Hex("#6A6E8C");

        readonly HudBatch _batch;
        readonly Font _font;
        readonly float _sheetW, _sheetH;
        /// <summary>Everything drawn from here on shows so much, and lies so much lower.</summary>
        public float Fade = 1f, Down;

        public HomePaint(HomeKit kit)
        {
            _batch = new HudBatch(kit.sheet, kit.shelf);
            _font = kit.font;
            _sheetW = kit.sheet.width;
            _sheetH = kit.sheet.height;
        }

        public void Dispose() => _batch.Dispose();
        public void Begin()
        {
            _batch.Clear();
            Fade = 1f;
            Down = 0f;
        }
        public void End() => _batch.Draw(GUI.matrix);

        Color C(Color c) => new Color(c.r, c.g, c.b, c.a * Fade);
        public static Color A(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);
        static Color Hex(string s) => ColorUtility.TryParseHtmlString(s, out var c) ? c : Color.magenta;

        // ---------- pictures

        /// <summary>A picture of the sheet with its middle here.</summary>
        public void Pic(HomePicture p, float x, float y, Color c, float size = 1f, float turn = 0f, float wide = 1f)
        {
            float w = p.W * size * wide, h = p.H * size;
            _batch.Image(new Rect(x - w / 2f, y + Down - h / 2f, w, h), p.Uv, C(c), turn);
        }

        /// <summary>One of the second texture's pictures, its corners left to the picture itself.</summary>
        public void Shelf(Rect r, Rect uv, Color c)
        {
            r.y += Down;
            _batch.Shape(r, uv, C(c));
        }

        public void Block(Rect r, Color c)
        {
            r.y += Down;
            var uv = HomeSheet.White.Uv;
            _batch.Image(r, new Rect(uv.center, Vector2.zero), C(c));
        }

        const float Cell = 96f, Inset = 2f, Arc = 46f;      // the sheet's round cell: its corner's arc starts so far in

        /// <summary>A shape with round corners.</summary>
        public void Round(Rect r, float radius, Color c)
        {
            r.y += Down;
            radius = Mathf.Min(radius, Mathf.Min(r.width, r.height) / 2f);
            float k = radius / Arc, m = Inset * k, half = Cell / 2f - 0.5f;
            _batch.Nine(new Rect(r.x - m, r.y - m, r.width + 2f * m, r.height + 2f * m), half * k, HomeSheet.Round.Uv, new Vector2(half / _sheetW, half / _sheetH), C(c), true, true);
        }

        /// <summary>The shade under a shape: soft, a little lower.</summary>
        public void Shade(Rect r, float soft, float strength, float lower = 8f)
        {
            // the sheet's shade: 160 across, solid from 46 in, blurred by 14
            float k = Mathf.Min(soft / 28f, Mathf.Min(r.width, r.height) / 2f / 34.5f);
            var at = new Rect(r.x - 46f * k, r.y - 46f * k + lower + Down, r.width + 92f * k, r.height + 92f * k);
            _batch.Nine(at, 79.5f * k, HomeSheet.Shade.Uv, new Vector2(79.5f / _sheetW, 79.5f / _sheetH), C(A(Night, strength)), true, true);
        }

        public void Disc(float x, float y, float radius, Color c)
        {
            float s = radius * 2f * 64f / 62f;
            _batch.Image(new Rect(x - s / 2f, y + Down - s / 2f, s, s), HomeSheet.Disc.Uv, C(c));
        }

        /// <summary>A disc pressed flat or drawn out: half as wide, half as high.</summary>
        public void Oval(float x, float y, float wide, float high, Color c)
        {
            const float edge = 64f / 62f;
            _batch.Image(new Rect(x - wide * edge, y + Down - high * edge, wide * 2f * edge, high * 2f * edge), HomeSheet.Disc.Uv, C(c));
        }

        public void Glow(float x, float y, float radius, Color c) =>
            _batch.Image(new Rect(x - radius, y + Down - radius, radius * 2f, radius * 2f), HomeSheet.Glow.Uv, C(c));

        /// <summary>A stroke with round ends.</summary>
        public void Stroke(Vector2 a, Vector2 b, float wide, Color c)
        {
            a.y += Down;
            b.y += Down;
            var uv = HomeSheet.Disc.Uv;
            float h = wide / 2f * 64f / 62f, mid = uv.center.x;
            var d = b - a;
            d = d.sqrMagnitude < 1e-6f ? Vector2.right : d.normalized;
            Vector2 n = new Vector2(d.y, -d.x) * h, e = d * h;      // n: up, where d is right
            void Part(Vector2 p, Vector2 q, float u0, float u1) =>
                _batch.Corners(p + n, q + n, q - n, p - n, new Vector2(u0, uv.yMax), new Vector2(u1, uv.yMax), new Vector2(u1, uv.yMin), new Vector2(u0, uv.yMin), C(c), false);
            Part(a - e, a, uv.xMin, mid);
            Part(a, b, mid, mid);
            Part(b, b + e, mid, uv.xMax);
        }

        /// <summary>Part of a ring, from the top round to the right.</summary>
        public void Arch(float x, float y, float radius, float wide, float share, Color c)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(40f * share));
            Vector2 P(int i)
            {
                float a = 2f * Mathf.PI * share * i / n;
                return new Vector2(x + Mathf.Sin(a) * radius, y - Mathf.Cos(a) * radius);
            }
            for (int i = 0; i < n; i++) Stroke(P(i), P(i + 1), wide, c);
        }

        // ---------- words

        public void Text(Rect r, string text, int size, Color c, TextAnchor anchor = TextAnchor.MiddleLeft, float grow = 1f)
        {
            r.y += Down;
            _batch.Text(_font, r, text, size, FontStyle.Normal, C(c), anchor, null, grow);
        }

        GUIStyle _style;
        public float Width(string text, int size)
        {
            _style ??= new GUIStyle { wordWrap = false, padding = new RectOffset(), margin = new RectOffset(), border = new RectOffset() };
            _style.font = _font;
            _style.fontSize = size;
            return _style.CalcSize(Content(text)).x;
        }

        readonly GUIContent _content = new GUIContent();
        GUIContent Content(string text)
        {
            _content.text = text;
            return _content;
        }

        // ---------- the logo

        /// <summary>The logo, so high, its left top corner here.</summary>
        public void Logo(float x, float y, float high, bool dark, float show = 1f)
        {
            Color letters = dark ? Color.white : Night, figure = dark ? Sun : Coral, head = dark ? Coral : Grape;
            for (int i = 0; i < HomeSheet.LogoPieces.Length; i++) LogoPiece(i, x, y, high, i < 4 ? letters : figure, show);
            var h = HomeSheet.LogoAt[5];
            Disc(x + (h.x + h.width / 2f) * high, y + (h.y + h.height / 2f) * high, h.width / 2f * high, A(head, show));
        }

        /// <summary>One letter of it, <paramref name="tall"/> times its height (it stands on its foot).</summary>
        public void LogoPiece(int i, float x, float y, float high, Color c, float show = 1f, float tall = 1f)
        {
            var p = HomeSheet.LogoPieces[i];
            var at = HomeSheet.LogoAt[i];
            float edge = 2f * at.height * high / (p.H - 4f);      // the picture is two pixels wider all round
            float w = at.width * high, h = at.height * high * tall, wide = w * (2f - tall);
            float left = x + at.x * high + (w - wide) / 2f, foot = y + (at.y + at.height) * high;
            _batch.Image(new Rect(left - edge, foot - h - edge + Down, wide + 2f * edge, h + 2f * edge), p.Uv, C(A(c, show)));
        }

        // ---------- the small person

        static readonly Vector2[] Pose = new Vector2[Skeleton.JointCount];
        static readonly Vector2[] Drawn = new Vector2[Skeleton.JointCount];

        /// <summary>
        /// A body as a small round person in a round window (its middle, its radius), whole in it whatever they do. What the camera isn't sure of hangs as it does on anybody.
        /// </summary>
        public void Person(Vector2 middle, float window, Body body, Color c)
        {
            Vector2 s = Mid(body, Motion.Joint.LeftShoulder, Motion.Joint.RightShoulder), h = Mid(body, Motion.Joint.LeftHip, Motion.Joint.RightHip);
            float unit = Mathf.Max(0.02f, Vector2.Distance(s, h));
            bool legs = body.HipsVisible;
            for (int j = 0; j < Pose.Length; j++)
            {
                var p = (Vector2)body.Shown[j] - (legs ? h : s + Vector2.down * unit);
                Pose[j] = p / unit;
            }
            bool Sure(Motion.Joint j) => body.IsVisible(j, 0.35f);
            void Hang(Motion.Joint j, Motion.Joint from, float x, float y)
            {
                if (!Sure(j)) Pose[(int)j] = Pose[(int)from] + new Vector2(x, y);
            }
            if (!legs)
            {
                float left = Mathf.Sign(Pose[(int)Motion.Joint.LeftShoulder].x - Pose[(int)Motion.Joint.RightShoulder].x);
                Pose[(int)Motion.Joint.LeftHip] = new Vector2(0.18f * left, 0f);
                Pose[(int)Motion.Joint.RightHip] = new Vector2(-0.18f * left, 0f);
            }
            float side = Mathf.Sign(Pose[(int)Motion.Joint.LeftShoulder].x - Pose[(int)Motion.Joint.RightShoulder].x);
            Hang(Motion.Joint.LeftElbow, Motion.Joint.LeftShoulder, 0.10f * side, -0.55f);
            Hang(Motion.Joint.RightElbow, Motion.Joint.RightShoulder, -0.10f * side, -0.55f);
            Hang(Motion.Joint.LeftWrist, Motion.Joint.LeftElbow, 0.04f * side, -0.5f);
            Hang(Motion.Joint.RightWrist, Motion.Joint.RightElbow, -0.04f * side, -0.5f);
            Hang(Motion.Joint.LeftKnee, Motion.Joint.LeftHip, 0.05f * side, -0.8f);
            Hang(Motion.Joint.RightKnee, Motion.Joint.RightHip, -0.05f * side, -0.8f);
            Hang(Motion.Joint.LeftAnkle, Motion.Joint.LeftKnee, 0.03f * side, -0.8f);
            Hang(Motion.Joint.RightAnkle, Motion.Joint.RightKnee, -0.03f * side, -0.8f);
            In(middle, window, c);
        }

        static Vector2 Mid(Body b, Motion.Joint x, Motion.Joint y) => ((Vector2)b.Shown[(int)x] + (Vector2)b.Shown[(int)y]) / 2f;

        /// <summary>The person who shows what to do: both hands go up (up 0 .. 1).</summary>
        public void Showing(Vector2 middle, float window, float up, Color c)
        {
            void Put(Motion.Joint left, Motion.Joint right, float x, float y)
            {
                Pose[(int)left] = new Vector2(-x, y);
                Pose[(int)right] = new Vector2(x, y);
            }
            Put(Motion.Joint.LeftShoulder, Motion.Joint.RightShoulder, 0.36f, 1f);
            Put(Motion.Joint.LeftHip, Motion.Joint.RightHip, 0.18f, 0f);
            Put(Motion.Joint.LeftKnee, Motion.Joint.RightKnee, 0.24f, -0.8f);
            Put(Motion.Joint.LeftAnkle, Motion.Joint.RightAnkle, 0.26f, -1.6f);
            float a = Mathf.Lerp(-78f, 62f, up) * Mathf.Deg2Rad, b = Mathf.Lerp(-84f, 80f, up) * Mathf.Deg2Rad;
            var elbow = new Vector2(0.36f + 0.55f * Mathf.Cos(a), 1f + 0.55f * Mathf.Sin(a));
            Put(Motion.Joint.LeftElbow, Motion.Joint.RightElbow, elbow.x, elbow.y);
            Put(Motion.Joint.LeftWrist, Motion.Joint.RightWrist, elbow.x + 0.52f * Mathf.Cos(b), elbow.y + 0.52f * Mathf.Sin(b));
            Pose[(int)Motion.Joint.Nose] = new Vector2(0f, 1.62f);
            In(middle, window, c);
        }

        /// <summary>The pose in its window: smaller while hands or feet would come out of it, and a joint the camera sees far off stays at its edge.</summary>
        void In(Vector2 middle, float window, Color c)
        {
            float torso = window * 0.41f;
            var hips = middle + new Vector2(0f, window * 0.09f);
            float far = 0f, room = window * 0.86f;
            for (int j = (int)Motion.Joint.LeftShoulder; j < Pose.Length; j++)
                far = Mathf.Max(far, (hips + new Vector2(Pose[j].x, -Pose[j].y) * torso - middle).magnitude + 0.15f * torso);
            torso *= Mathf.Clamp(room / Mathf.Max(far, 1f), 0.75f, 1f);
            for (int j = (int)Motion.Joint.LeftShoulder; j < Pose.Length; j++)
            {
                var at = hips + new Vector2(Pose[j].x, -Pose[j].y) * torso - middle;
                float over = at.magnitude / (room - 0.15f * torso);
                if (over <= 1f) continue;
                at = (at / over - (hips - middle)) / torso;
                Pose[j] = new Vector2(at.x, -at.y);
            }
            Person(hips, torso, Pose, c);
        }

        void Person(Vector2 hips, float torso, Vector2[] pose, Color c)
        {
            for (int j = 0; j < pose.Length; j++) Drawn[j] = new Vector2(hips.x + pose[j].x * torso, hips.y - pose[j].y * torso);
            Vector2 P(Motion.Joint j) => Drawn[(int)j];
            Vector2 neck = (P(Motion.Joint.LeftShoulder) + P(Motion.Joint.RightShoulder)) / 2f, low = (P(Motion.Joint.LeftHip) + P(Motion.Joint.RightHip)) / 2f;
            var up = (neck - low).sqrMagnitude > 1e-4f ? (neck - low).normalized : Vector2.down;
            float limb = 0.30f * torso;
            for (int s = 0; s < 2; s++)
            {
                var hip = Vector2.Lerp(low, P(Motion.Joint.LeftHip + s), 0.8f);
                Stroke(hip, P(Motion.Joint.LeftKnee + s), limb * 1.05f, c);
                Stroke(P(Motion.Joint.LeftKnee + s), P(Motion.Joint.LeftAnkle + s), limb * 0.98f, c);
                var shoulder = Vector2.Lerp(neck, P(Motion.Joint.LeftShoulder + s), 0.85f);
                Stroke(shoulder, P(Motion.Joint.LeftElbow + s), limb * 0.86f, c);
                Stroke(P(Motion.Joint.LeftElbow + s), P(Motion.Joint.LeftWrist + s), limb * 0.80f, c);
            }
            Stroke(neck - up * torso * 0.18f, low, 0.62f * torso, c);
            // the head follows the nose a little, never far from the neck
            var head = neck + up * torso * 0.56f;
            head = Vector2.Lerp(head, new Vector2(Mathf.Clamp(P(Motion.Joint.Nose).x, head.x - 0.3f * torso, head.x + 0.3f * torso), head.y), 0.7f);
            Disc(head.x, head.y, 0.37f * torso, c);
        }
    }
}
