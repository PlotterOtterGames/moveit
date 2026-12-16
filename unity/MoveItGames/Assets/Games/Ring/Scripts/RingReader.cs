using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Ring
{
    /// <summary>A punch the camera saw: which hand, its kind and how hard (0..1; <see cref="RingReader.Force"/> goes on
    /// growing while the hand gets quicker).</summary>
    public struct SeenPunch
    {
        public int Side;
        public PunchKind Kind;
        public float Strength;
    }

    /// <summary>
    /// A person in front of the camera as <b>two free gloves</b> (2026-12-15, the user on the version that read Wii's
    /// controllers: "it isn't working at all ... the hands are too linked to the arms, they should be freeform"). Rebuilt on
    /// a recording of them boxing as a TV prompted each move (docs/wii-boxing.md "The free gloves"):
    /// <list type="bullet">
    /// <item><b>Each glove is its hand, all the time</b>: across and up from the picture, ahead from the pose model's world
    /// joints (a hand's way from drawn back to punched out is ~1.2 torso lengths there), drawn on the camera's clock
    /// (<see cref="HandInterpolator"/>). Nothing freezes it while it moves fast. <see cref="Place"/> puts it in the ring: a
    /// wrist at the chin is held at the shoulders' height, the fist above it, so heights are read from there; above the face
    /// they're pressed together, since an arm stretched at a TV ends up over the face in the picture.</item>
    /// <item><b>A punch is the hand rushing at the other boxer</b> (its speed toward a point ahead of the player's face),
    /// from wherever it is: real people punch from the belly up and across, not from the chin. The way back goes the other
    /// way and is nothing. The hand must also move about its own shoulder: turning into a punch swings the idle hand forward
    /// too. Both hands moving alike are no punch (guard up, dodging), and after a punch the hand must come back before
    /// it punches again.</item>
    /// <item><b>The pose model's jumps</b>: a hand more than <see cref="MaxStep"/> away in one sample (it loses a hand that
    /// covers the face and puts it at the hip for up to a fifth of a second) waits where it was until it's back, or until it
    /// has stayed away for <see cref="JumpSeconds"/>; coming back from one is no punch.</item>
    /// <item><b>What kind of punch</b> is told as it's seen, from how the recorded person really threw each (2026-12-15
    /// night): a <b>hook</b>'s hand has just been far out at its own side (over 0.7 torso lengths; their straights' stayed
    /// within 0.62), an <b>uppercut</b>'s comes from below the belly or shoots up (seen ~60 ms later: <see cref="KindNow"/>), a
    /// <b>body punch</b> goes straight in from low, where one at the face first goes out and up.</item>
    /// </list>
    /// <b>The body is theirs too</b>: the lean is the shoulders' middle aside of where the hips stand (it stays within 0.1
    /// torso lengths while punching, a dodge takes it 0.5), a duck how far the shoulders drop (they duck 0.7), the turn the
    /// world shoulders' (60 degrees into every punch). Everything in torso lengths. Engine-free.
    /// </summary>
    public sealed class RingReader
    {
        /// <summary>The ring's metres per torso length of a lean aside and of a drop.</summary>
        public float LeanMetres = 0.8f, DownMetres = 0.55f;
        /// <summary>A drop smaller than this is how people stand (torso lengths).</summary>
        public float DownFrom = 0.06f;
        /// <summary>The middle the lean is measured from follows where the hips stand this slowly (s).</summary>
        public float CentreSeconds = 4f;
        public float MinVisibility = 0.3f;

        /// <summary>A punch: at least this fast toward the other (torso lengths a second), the hand this fast about its own
        /// shoulder, having come this far since it set off.</summary>
        public float StrikeSpeed = 2.4f, OwnSpeed = 2.6f, MinTravel = 0.22f;
        /// <summary>The speed ahead counts up to the first, and this many times the speed across and up on top.</summary>
        public float DepthAlone = 0.8f, DepthWith = 1f;
        /// <summary>Of a hand held up in the guard (higher than this) the depth is steady and counts more: a jab straight at the
        /// TV hardly moves in the picture.</summary>
        public float HighFrom = -0.2f, DepthHigh = 1.6f;
        /// <summary>Full strength at this speed.</summary>
        public float FullSpeed = 7f;
        /// <summary>No punch if the other hand moves the same way, or its mirror image (both hands up): their speeds differ by
        /// less than this share.</summary>
        public float AlikeShare = 0.5f;
        /// <summary>Moving down this steeply (the share of its speed) is dropping the hand.</summary>
        public float MaxDown = 0.45f;
        /// <summary>A hand that set off from this far across at the other side and moves home is coming back. And one still this
        /// low out at its own side isn't going anywhere yet (the idle hand swings there as the other one punches): it's a punch
        /// once it's higher.</summary>
        public float HomeFrom = -0.1f, WaitBelow = -0.3f;
        /// <summary>From the guard (a hand this high) a punch must have come this far: the pose model shakes hands held at the
        /// face.</summary>
        public float GuardHigh = -0.2f, GuardTravel = 0.3f;
        /// <summary>The shoulders moving this fast (torso lengths a second) is a dodge, and the hands swing with it: only a hand
        /// rushing this much is a punch then. (Punching, the recorded person's stayed under 0.95; leaning and ducking over
        /// 1.3.)</summary>
        public float DodgeSpeed = 1.15f, DodgeStrike = 5f;
        /// <summary>After a punch the hand punches again once it has come back this far, or has rested this long.</summary>
        public float ComeBack = 0.25f, RestSeconds = 0.25f;
        public float MaxStep = 0.6f, JumpSeconds = 0.24f, SettleSeconds = 0.12f;
        /// <summary>A hand held up that is suddenly at the hip is nearly always the pose model's mistake (it loses hands before the
        /// face for up to 0.4 s; a real one dropped is seen on its way): waited out this long.</summary>
        public float LostFromGuardSeconds = 0.5f;

        /// <summary>Where a punch is going: a point this far ahead of the hips, before the player's face (torso lengths; beyond
        /// where a hand reaches, ~1-1.3, so that a jab straight at the TV counts to its end).</summary>
        public float OppositeAhead = 1.4f;

        /// <summary>A hook: the hand was this far out at its own side within the last <see cref="WideSeconds"/>. An uppercut: it
        /// set off from below the first, or from below the second and shoots up this fast. A body punch: seen this low and this
        /// near the middle.</summary>
        public float HookWide = 0.7f, WideSeconds = 0.45f, UpFrom = -0.72f, UpMaybeFrom = -0.5f, UpSpeed = 8f, BodyLow = -0.33f, BodyNear = 0.28f;

        /// <summary>The gloves are drawn this many camera frames behind the newest sample and may run on past it this long (s);
        /// see <see cref="HandInterpolator"/>. (At the newest sample and 60 frames a second: 110 ms behind the hand, where half a camera
        /// frame behind it at 30 was 140, as steady held still.)</summary>
        public float GloveMargin = 0f, GloveGlide = 0.06f;

        Vector3 Opposite => new Vector3(0f, 0.35f, OppositeAhead);

        /// <summary>The gloves' One Euro filter (cutoff, beta, speed cutoff) as a reader is made.</summary>
        public static Vector3 GloveFilter = new Vector3(1.2f, 3f, 3f);

        public sealed class Hand
        {
            internal readonly int Side;
            internal readonly Vector3[] At = new Vector3[4], Own = new Vector3[4];
            internal readonly double[] Times = new double[4];
            internal int Count;
            /// <summary>The newest place: torso lengths, x and y about the shoulders' middle, z ahead of the hips.</summary>
            public Vector3 Place;
            /// <summary>Torso lengths a second; toward the other boxer; about its own shoulder.</summary>
            public Vector3 Velocity;
            public float Closing, OwnSpeed;
            /// <summary>Where the move under way set off.</summary>
            public Vector3 From;
            internal bool Armed = true;
            internal float Nearest, Peak;
            internal readonly float[] Wide = new float[32];
            internal readonly double[] WideAt = new double[32];
            internal double PunchedAt = -10, RestingSince = double.PositiveInfinity, JumpedAt = -10, AwaySince = -1, SeenAt;
            internal readonly HandInterpolator Shown = new HandInterpolator(GloveFilter.x, GloveFilter.y, GloveFilter.z);

            internal Hand(int side) { Side = side; }

            internal void Reset()
            {
                Count = 0;
                Armed = true;
                Peak = 0f;
                PunchedAt = JumpedAt = -10;
                AwaySince = -1;
                RestingSince = double.PositiveInfinity;
                Velocity = Vector3.zero;
                Closing = OwnSpeed = 0f;
                Shown.Reset();
            }
        }

        public readonly Hand Left = new Hand(-1), Right = new Hand(1);
        public readonly List<SeenPunch> Punches = new List<SeenPunch>(2);
        /// <summary>Jumps of the pose model waited out (the game's log).</summary>
        public int Jumps { get; private set; }

        readonly Vector2[] _mid = new Vector2[4];
        int _mids;
        float _bodySpeed;
        float _centre, _stand, _unit, _world, _lean, _down, _turn;
        bool _started;
        double _lastTime = double.NegativeInfinity;

        public Hand Of(int side) => side < 0 ? Left : Right;

        public void Reset()
        {
            _started = false;
            _lastTime = double.NegativeInfinity;
            Left.Reset();
            Right.Reset();
            Punches.Clear();
        }

        /// <summary>Reads <paramref name="body"/>'s newest camera sample (once per sample: false if it's the one read before).
        /// <paramref name="localNow"/>: the game's clock (Time.unscaledTimeAsDouble).</summary>
        public bool Read(Body body, double localNow)
        {
            if (body == null || body.SampleTime <= _lastTime) return false;
            Read(body.SampleTime, body.Joints, body.Raw, body.HasWorld ? body.RawWorld : null, body.Visibility, localNow);
            return true;
        }

        /// <summary>One camera sample: the smooth joints (the body's place), the raw ones and their world joints (the hands),
        /// their visibility.</summary>
        public void Read(double time, Vector3[] smooth, Vector3[] raw, Vector3[] world, float[] visibility, double localNow)
        {
            Punches.Clear();
            float dt = Mathf.Clamp((float)(time - _lastTime), 0f, 0.25f);
            if (time - _lastTime > 0.5) { Left.Reset(); Right.Reset(); }
            _lastTime = time;
            var shoulders = Mid(smooth, Joint.LeftShoulder, Joint.RightShoulder);
            var hips = Mid(smooth, Joint.LeftHip, Joint.RightHip);
            float torso = Vector2.Distance(shoulders, hips);
            if (torso < 1e-3f) return;
            float worldTorso = world == null ? 0f
                : Vector3.Distance(Mid(world, Joint.LeftShoulder, Joint.RightShoulder), Mid(world, Joint.LeftHip, Joint.RightHip));
            if (!_started)
            {
                _started = true;
                _centre = hips.x;
                _stand = shoulders.y;
                _unit = torso;
                _world = worldTorso;
            }
            // the body's size: slowly (a duck or a lean shortens the torso in the picture)
            float slow = 1f - Mathf.Exp(-dt / 2f);
            _unit = Mathf.Lerp(_unit, torso, slow);
            if (worldTorso > 0.1f) _world = _world > 0.1f ? Mathf.Lerp(_world, worldTorso, slow) : worldTorso;
            _centre = Mathf.Lerp(_centre, hips.x, 1f - Mathf.Exp(-dt / CentreSeconds));
            // the standing height: back up at once, down only slowly (a dodge is quick, settling lower isn't)
            _stand = shoulders.y > _stand ? shoulders.y : _stand - _unit * 0.03f * dt;
            _lean = Mathf.Clamp((shoulders.x - _centre) / _unit * LeanMetres, -RingRules.MaxLean, RingRules.MaxLean);
            _down = Mathf.Clamp(((_stand - shoulders.y) / _unit - DownFrom) * DownMetres, 0f, RingRules.MaxDown);
            if (world != null)
            {
                var across = world[(int)Joint.RightShoulder] - world[(int)Joint.LeftShoulder];
                float turn = Mathf.Clamp(Mathf.Atan2(-across.z, Mathf.Max(0.02f, Mathf.Abs(across.x))) * Mathf.Rad2Deg, -75f, 75f);
                _turn = Mathf.Lerp(_turn, turn, 1f - Mathf.Exp(-dt * 18f));
            }

            // how fast the body goes: over three samples, and for a moment after
            _mid[_mids++ % 4] = (Vector2)shoulders;
            float quick = _mids > 3 && dt > 0.01f ? Vector2.Distance(_mid[(_mids - 1) % 4], _mid[_mids % 4]) / (3f * dt * _unit) : 0f;
            _bodySpeed = Mathf.Max(quick, _bodySpeed - dt * 12f);

            Sample(Left, Joint.LeftWrist, Joint.LeftShoulder, time, raw, world, visibility, shoulders, localNow);
            Sample(Right, Joint.RightWrist, Joint.RightShoulder, time, raw, world, visibility, shoulders, localNow);
            Strike(Left, Right, time);
            Strike(Right, Left, time);
        }

        void Sample(Hand h, Joint wrist, Joint shoulder, double time, Vector3[] raw, Vector3[] world, float[] visibility,
            Vector3 shoulders, double localNow)
        {
            h.Closing = 0f;
            if (visibility[(int)wrist] < MinVisibility) return;  // unsure: the glove waits where it was
            var w = raw[(int)wrist];
            var s = raw[(int)shoulder];
            var at = new Vector3((w.x - shoulders.x) / _unit, (w.y - shoulders.y) / _unit, 0.5f);
            var own = new Vector3((w.x - s.x) / _unit, (w.y - s.y) / _unit, 0f);
            if (world != null && _world > 0.1f)
            {
                at.z = -world[(int)wrist].z / _world;
                own.z = -(world[(int)wrist].z - world[(int)shoulder].z) / _world;
            }
            if (h.Count > 0)
            {
                float step = Vector2.Distance(at, h.Place), since = (float)(time - h.SeenAt);
                h.SeenAt = time;
                if (step > MaxStep * Mathf.Max(1f, since * 30f))
                {
                    if (h.AwaySince < 0) { h.AwaySince = time; Jumps++; }
                    bool dropped = h.Place.y > GuardHigh && at.y < -0.5f;
                    if (time - h.AwaySince < (dropped ? LostFromGuardSeconds : JumpSeconds)) return;
                    h.Count = 0;  // it stayed there: the hand really is there
                    h.JumpedAt = time;
                    h.Shown.Reset();
                }
                else if (h.AwaySince >= 0) h.JumpedAt = time;
            }
            h.AwaySince = -1;

            h.SeenAt = time;
            int i = h.Count % 4;
            h.At[i] = at;
            h.Own[i] = own;
            h.Times[i] = time;
            h.Wide[h.Count % 32] = at.x * h.Side;
            h.WideAt[h.Count % 32] = time;
            h.Count++;
            h.Place = at;
            h.Shown.Sample(time, at, true, localNow);

            // speeds over two samples (one at 15 a second): a single step is mostly noise
            h.Velocity = Vector3.zero;
            h.OwnSpeed = 0f;
            int back = h.Count >= 2 && time - h.Times[(h.Count - 2) % 4] > 0.05 ? 1 : 2;
            if (h.Count <= back) { h.From = at; return; }
            int b = (h.Count - 1 - back) % 4;
            float span = (float)(time - h.Times[b]);
            if (span < 0.02f || span > 0.25f) { h.From = at; return; }
            h.Velocity = (at - h.At[b]) / span;
            // the pose model's depth flips for a hand hanging at the waist (0.8 torso lengths in two samples while it doesn't
            // move in the picture): how far ahead a hand comes only counts along with what the picture shows of it
            var v = h.Velocity;
            var mine = (own - h.Own[b]) / span;
            float ahead = (Mathf.Min(at.y, h.At[b].y) > HighFrom ? DepthHigh : DepthAlone) + DepthWith * ((Vector2)mine).magnitude;
            v.z = Mathf.Min(v.z, ahead);
            mine.z = Mathf.Clamp(mine.z, -ahead, ahead);
            h.OwnSpeed = mine.magnitude;
            h.Closing = Vector3.Dot(v, (Opposite - at).normalized);
            if (h.Closing < 0.4f) h.From = at;                                     // not coming: a move would set off from here
        }

        void Strike(Hand h, Hand other, double time)
        {
            if (h.Count == 0 || h.Times[(h.Count - 1) % 4] < time) return;         // no sample of it this time
            float near = Vector3.Distance(h.Place, Opposite);
            if (!h.Armed)
            {
                h.Nearest = Mathf.Min(h.Nearest, near);
                h.Peak = Mathf.Max(h.Peak, h.Closing);
                if (h.Velocity.magnitude > 1f) h.RestingSince = time;
                if (near - h.Nearest > ComeBack && h.Closing < 1f || time - h.RestingSince > RestSeconds) h.Armed = true;
                if (!h.Armed) return;
            }
            float speed = h.Velocity.magnitude;
            if (h.Closing < (_bodySpeed > DodgeSpeed ? DodgeStrike : StrikeSpeed) || h.OwnSpeed < OwnSpeed || time - h.JumpedAt < SettleSeconds) return;
            if (Vector3.Distance(h.Place, h.From) < (h.From.y > GuardHigh ? GuardTravel : MinTravel) || -h.Velocity.y > MaxDown * speed) return;
            if (h.From.x * h.Side < HomeFrom && h.Velocity.x * h.Side > 0f) return;
            var kind = KindOf(h);
            if (kind == PunchKind.Straight && h.Place.y < WaitBelow) return;
            if (other.Count > 0 && Mathf.Min((other.Velocity - h.Velocity).magnitude, (Mirrored(other.Velocity) - h.Velocity).magnitude) <
                AlikeShare * speed) return;

            h.Armed = false;
            h.Nearest = near;
            h.Peak = h.Closing;
            h.PunchedAt = h.RestingSince = time;
            Punches.Add(new SeenPunch { Side = h.Side, Kind = kind, Strength = Force(h.Side) });
        }

        /// <summary>What this hand is throwing, as it's first seen (the fight makes the weaker hand's lone straight a
        /// jab).</summary>
        PunchKind KindOf(Hand h)
        {
            if (ShootsUp(h)) return PunchKind.Uppercut;
            double now = h.Times[(h.Count - 1) % 4];
            for (int i = 1; i <= Mathf.Min(h.Count, 32); i++)
            {
                int k = (h.Count - i) % 32;
                if (now - h.WideAt[k] > WideSeconds) break;
                if (h.Wide[k] >= HookWide) return PunchKind.Hook;
            }
            if (h.Place.y <= BodyLow && h.Place.x * h.Side <= BodyNear) return PunchKind.BodyJab;
            return PunchKind.Straight;
        }

        bool ShootsUp(Hand h) => h.From.y <= UpFrom && h.Velocity.y > 0f ||
                                 h.From.y <= UpMaybeFrom && h.Velocity.y > UpSpeed && h.Velocity.y > 1.2f * Mathf.Abs(h.Velocity.x);

        /// <summary>What the punch on its way looks like now, if that's another than it was first taken for: an uppercut
        /// shooting up, or a low one that came up to the face after all. Null: as it was.</summary>
        public PunchKind? KindNow(int side, PunchKind was)
        {
            var h = Of(side);
            if (h.Count == 0 || was == PunchKind.Uppercut || was == PunchKind.Hook) return null;
            if (ShootsUp(h)) return PunchKind.Uppercut;
            if (was == PunchKind.BodyJab && Place(h.Place).y > RingRules.FreeFaceAfterAll) return PunchKind.Straight;
            return null;
        }

        /// <summary>How hard this hand's punch is (0..1), its quickest so far.</summary>
        public float Force(int side) => Mathf.Clamp(
            Mathf.Lerp(0.25f, 1f, Mathf.InverseLerp(StrikeSpeed, FullSpeed, Of(side).Peak)), RingRules.MinStrength, 1f);

        /// <summary>The input for the game frame at <paramref name="localNow"/>: each glove where its hand is now.</summary>
        public FighterInput InputAt(double localNow, float frameDt) => new FighterInput
        {
            Lean = _lean,
            Down = _down,
            Turn = _turn,
            LeftHeld = Held(Left, localNow, frameDt),
            RightHeld = Held(Right, localNow, frameDt),
        };

        Vector3 Held(Hand h, double localNow, float frameDt)
        {
            if (!h.Shown.HasSample) return new Vector3(h.Side * 0.2f, -0.35f, 0.15f);
            h.Shown.Margin = GloveMargin;
            h.Shown.MaxExtrapolation = GloveGlide;
            return Place(h.Shown.Evaluate(localNow, frameDt, out _));
        }

        /// <summary>A hand's place (torso lengths) as its glove's in the ring (metres about the shoulders). Measured on the
        /// recording: a wrist held at the chin is at 0.0 .. 0.1, at the chest -0.1, at the belly -0.47, at the end of a punch at
        /// the TV 0.2 .. 0.45.</summary>
        public static Vector3 Place(Vector3 hand)
        {
            float y = 0.13f + hand.y * 0.9f;
            if (y > 0.17f) y = 0.17f + (y - 0.17f) * 0.35f;
            if (y < -0.15f) y = -0.15f + (y + 0.15f) * 0.3f;  // hands at the belly cover the belly; hanging, they stay in the picture
            float z = Mathf.Lerp(0.1f, 0.42f, Mathf.InverseLerp(-0.4f, 1f, hand.z));
            return new Vector3(hand.x * 0.6f, y, z);
        }

        static Vector3 Mirrored(Vector3 v) => new Vector3(-v.x, v.y, v.z);

        static Vector3 Mid(Vector3[] joints, Joint a, Joint b) => (joints[(int)a] + joints[(int)b]) * 0.5f;
    }
}
