using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Arcade
{
    /// <summary>
    /// Where each player's body is, for the booths' rules: in their own torso lengths from where their hips stood when the
    /// booth started (<see cref="Lock"/>), x to the screen's right (the camera's view is a mirror: the player's left hand
    /// is on the screen's left), y up. Their parts are followed on the camera's clock (a <see cref="HandInterpolator"/>
    /// each, on the raw samples: ~75 ms from the picture), in virtual pixels (<see cref="PxPerTorso"/> to a torso length,
    /// the scale the filters were tuned at over the camera picture until 2026-11-22), and handed to the rules in stage
    /// units (<see cref="Bodies"/>). The booths' rules filter the pose model's glitches themselves. Before the rework the
    /// booths were drawn over the camera picture framed on the player; the 3D booths need no picture.
    /// </summary>
    public sealed class ArcadeStage
    {
        public const float PxPerTorso = 300f;

        public readonly Vector2[] Origin = { new Vector2(0.89f, 0.35f), new Vector2(0.89f, 0.35f) };
        public readonly float[] Torso = { 0.2f, 0.2f };
        public readonly StageBody[] Bodies = { new StageBody(), new StageBody() };
        readonly PartTrack[] _tracks = { new PartTrack(), new PartTrack() };

        sealed class PartTrack
        {
            public readonly HandInterpolator[] Parts = new HandInterpolator[StageBody.PartCount];
            public double LastSample;
            public Body Body;

            public PartTrack()
            {
                for (int i = 0; i < Parts.Length; i++)
                {
                    bool hand = i == (int)Part.LeftHand || i == (int)Part.RightHand;
                    Parts[i] = hand ? new HandInterpolator(1f, 4f, 2f) { Margin = 0.5f, MaxExtrapolation = 0.08f, AheadUnit = PxPerTorso }
                                    : new HandInterpolator(1f, 2f, 1f) { Margin = 0.5f, MaxExtrapolation = 0.05f };
                }
            }

            public void Reset()
            {
                foreach (var p in Parts) p.Reset();
                LastSample = 0;
            }
        }

        /// <summary>Fixes each player's stage where they stand now: its origin their hips, its unit their torso length. A
        /// player not in view gets one in the middle of the picture (side by side for two).</summary>
        public void Lock(IList<Body> bodies, int players)
        {
            for (int p = 0; p < 2; p++)
            {
                var b = p < players && bodies != null && p < bodies.Count ? bodies[p] : null;
                if (b != null && b.IsTracking && b.TorsoLength > 0.02f)
                {
                    Origin[p] = b.HipCenter;
                    Torso[p] = b.TorsoLength;
                }
                else
                {
                    float aspect = b != null ? b.Aspect : 16f / 9f;
                    Torso[p] = 0.2f;
                    Origin[p] = new Vector2(players == 2 ? aspect * (p == 0 ? 0.33f : 0.67f) : aspect * 0.5f, 0.38f);
                }
                _tracks[p].Reset();
            }
        }

        /// <summary>Between booths (the hall): the stage follows the player, so the chibi mirrors them wherever they
        /// stand.</summary>
        public void Follow(int p, Body body, float dt)
        {
            if (body == null || !body.IsTracking || body.TorsoLength < 0.02f) return;
            float k = 1f - Mathf.Exp(-dt / 0.5f);
            Origin[p] = Vector2.Lerp(Origin[p], body.HipCenter, k);
            Torso[p] = Mathf.Lerp(Torso[p], body.TorsoLength, k);
        }

        Vector2 ToPx(int p, Vector2 view) => (view - Origin[p]) / Torso[p] * PxPerTorso;

        /// <summary>Player <paramref name="p"/>'s body this frame (null = nobody): their parts in stage units.</summary>
        public void Track(int p, Body body, double now, float dt)
        {
            var t = _tracks[p];
            var stage = Bodies[p];
            if (body != t.Body)
            {
                t.Reset();
                t.Body = body;
            }
            if (body == null || !body.IsTracking || body.TorsoLength < 0.02f)
            {
                stage.Present = false;
                return;
            }
            if (body.SampleTime != t.LastSample)
            {
                t.LastSample = body.SampleTime;
                var raw = body.Raw;
                float torso = body.FastTorsoLength;
                Sample(p, t, Part.Head, (Vector2)raw[(int)Joint.Nose] + new Vector2(0f, 0.1f * torso), body, now);
                Sample(p, t, Part.LeftShoulder, raw[(int)Joint.LeftShoulder], body, now);
                Sample(p, t, Part.RightShoulder, raw[(int)Joint.RightShoulder], body, now);
                Sample(p, t, Part.LeftElbow, raw[(int)Joint.LeftElbow], body, now);
                Sample(p, t, Part.RightElbow, raw[(int)Joint.RightElbow], body, now);
                // (Body.HandPoint: the wrist carried on along the arm from the steady shoulder, 2026-11-17)
                Sample(p, t, Part.LeftHand, body.HandPoint(raw, Joint.LeftShoulder, Joint.LeftWrist), body, now);
                Sample(p, t, Part.RightHand, body.HandPoint(raw, Joint.RightShoulder, Joint.RightWrist), body, now);
                Sample(p, t, Part.LeftHip, raw[(int)Joint.LeftHip], body, now);
                Sample(p, t, Part.RightHip, raw[(int)Joint.RightHip], body, now);
                Sample(p, t, Part.LeftKnee, raw[(int)Joint.LeftKnee], body, now);
                Sample(p, t, Part.RightKnee, raw[(int)Joint.RightKnee], body, now);
                Sample(p, t, Part.LeftFoot, raw[(int)Joint.LeftAnkle], body, now);
                Sample(p, t, Part.RightFoot, raw[(int)Joint.RightAnkle], body, now);
            }
            var vis = body.Visibility;
            stage.Seen[(int)Part.Head] = vis[(int)Joint.Nose];
            stage.Seen[(int)Part.LeftShoulder] = vis[(int)Joint.LeftShoulder];
            stage.Seen[(int)Part.RightShoulder] = vis[(int)Joint.RightShoulder];
            stage.Seen[(int)Part.LeftElbow] = vis[(int)Joint.LeftElbow];
            stage.Seen[(int)Part.RightElbow] = vis[(int)Joint.RightElbow];
            stage.Seen[(int)Part.LeftHand] = vis[(int)Joint.LeftWrist];
            stage.Seen[(int)Part.RightHand] = vis[(int)Joint.RightWrist];
            stage.Seen[(int)Part.LeftHip] = vis[(int)Joint.LeftHip];
            stage.Seen[(int)Part.RightHip] = vis[(int)Joint.RightHip];
            stage.Seen[(int)Part.LeftKnee] = vis[(int)Joint.LeftKnee];
            stage.Seen[(int)Part.RightKnee] = vis[(int)Joint.RightKnee];
            stage.Seen[(int)Part.LeftFoot] = vis[(int)Joint.LeftAnkle];
            stage.Seen[(int)Part.RightFoot] = vis[(int)Joint.RightAnkle];
            bool any = false;
            for (int i = 0; i < StageBody.PartCount; i++)
            {
                var interp = t.Parts[i];
                if (!interp.HasSample)
                {
                    stage.Seen[i] = 0f;
                    continue;
                }
                any = true;
                stage.At[i] = (Vector2)interp.Evaluate(now, dt, out _) / PxPerTorso;
            }
            stage.Present = any;
        }

        void Sample(int p, PartTrack t, Part part, Vector2 view, Body body, double now) =>
            t.Parts[(int)part].Sample(body.SampleTime, ToPx(p, view), false, now);
    }

    /// <summary>
    /// Muri!'s holes as a distance field (RG8: R 0.5 on a hole's edge, toward 1 inside, toward 0 outside, over
    /// <see cref="Range"/> metres either way; G the player whose hole is nearest, 0 or 1), rastered on the CPU when a wall
    /// appears from the poses' shapes built of capsules (in the wall's metres), each capsule only over the pixels within its
    /// reach of the field (~1-2 ms on the box).
    /// </summary>
    public sealed class WallMask
    {
        /// <summary>Metres the field covers either way from an edge (Tundu/WallPanel's RANGE: keep the two in step).</summary>
        public const float Range = 0.12f;

        public struct Capsule
        {
            public Vector2 A, B;
            public float Radius;
            /// <summary>Whose hole (0 or 1).</summary>
            public int Owner;
        }

        public Texture2D Texture { get; private set; }
        byte[] _data;
        float[] _dist;
        byte[] _owner;
        int _w, _h;

        public void Draw(Rect wall, List<Capsule> shape, int width, int height)
        {
            if (Texture == null || _w != width || _h != height)
            {
                if (Texture != null) Object.Destroy(Texture);
                _w = width;
                _h = height;
                Texture = new Texture2D(width, height, TextureFormat.RG16, false, true)
                {
                    name = "Wall holes", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                };
                _data = new byte[width * height * 2];
                _dist = new float[width * height];
                _owner = new byte[width * height];
            }
            for (int i = 0; i < _dist.Length; i++)
            {
                _dist[i] = Range;
                _owner[i] = 0;
            }
            float px = wall.width / _w, py = wall.height / _h;
            foreach (var cap in shape)
            {
                float reach = cap.Radius + Range;
                int x0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(cap.A.x, cap.B.x) - reach - wall.xMin) / px), 0, _w - 1);
                int x1 = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(cap.A.x, cap.B.x) + reach - wall.xMin) / px), 0, _w - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(cap.A.y, cap.B.y) - reach - wall.yMin) / py), 0, _h - 1);
                int y1 = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(cap.A.y, cap.B.y) + reach - wall.yMin) / py), 0, _h - 1);
                byte owner = (byte)(cap.Owner > 0 ? 1 : 0);
                for (int y = y0; y <= y1; y++)
                {
                    float wy = wall.yMin + (y + 0.5f) * py;
                    int row = y * _w;
                    for (int x = x0; x <= x1; x++)
                    {
                        float d = Geo.SegmentDistance(new Vector2(wall.xMin + (x + 0.5f) * px, wy), cap.A, cap.B) - cap.Radius;
                        if (d < _dist[row + x])
                        {
                            _dist[row + x] = d;
                            _owner[row + x] = owner;
                        }
                    }
                }
            }
            float scale = 1f / (2f * Range);
            for (int i = 0; i < _dist.Length; i++)
            {
                _data[i * 2] = (byte)(Mathf.Clamp01(0.5f - _dist[i] * scale) * 255f);
                _data[i * 2 + 1] = (byte)(_owner[i] * 255);
            }
            Texture.SetPixelData(_data, 0);
            Texture.Apply(false);
        }

        public void Dispose()
        {
            if (Texture != null) Object.Destroy(Texture);
            Texture = null;
        }
    }
}
