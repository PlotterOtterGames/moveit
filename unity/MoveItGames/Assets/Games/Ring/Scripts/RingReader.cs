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
        /// <summary>It goes at the body, and how far round it comes (0 = straight ahead .. 1 = a full swing).</summary>
        public bool Body;
        public float Round;
    }

    /// <summary>A hand that rushed like a punch and wasn't counted as one, and why (the game's list of punches: what to look at when
    /// somebody says theirs wasn't read).</summary>
    public struct NearMiss
    {
        public int Side;
        public string Why;
        public Vector3 From, At;
        public float Sure;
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
    /// <item><b>What kind of punch</b>, from how the recorded person really threw each (2026-12-17, after "the swings are not
    /// registering, everything looks like a punch to the face"). Real punches aren't boxes: their straights come round a little
    /// too, so a punch says <b>how far round</b> it comes (<see cref="SeenPunch.Round"/>: how far out at its own side the hand has
    /// just been) and is a <b>swing</b> from <see cref="HookWide"/>. An <b>uppercut</b>'s hand rises near the middle, from under
    /// the belly or quickly. And each goes <b>as high as its hand does</b>: at the body or the head. Most of that shows only
    /// as the punch is on its way: <see cref="Now"/> says so sample by sample, and the fight bends the punch to it.</item>
    /// <item><b>The pose model says when it's unsure</b> (a wrist's visibility): nine of fourteen false punches were the idle hand
    /// hidden behind the turned body, jumping between two such samples. A punch must be seen by samples it's sure of
    /// (<see cref="SureFrom"/>); an unsure one that jumps is waited out. And a big step it's sure of, the way a swing or an
    /// uppercut goes, is the hand (a swing crosses a torso length between two pictures), not a mistake.</item>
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
        /// <summary>The pose model is sure of a hand from this visibility. A punch is one only if it's sure of the hand now and was a
        /// sample before; unsure, a hand that steps more than <see cref="UnsureStep"/> (torso lengths) waits where it was.</summary>
        public float SureFrom = 0.6f, SureBefore = 0.5f, UnsureStep = 0.22f;
        /// <summary>A step bigger than <see cref="MaxStep"/> is the hand itself if the model is this sure of it, was within
        /// <see cref="SureSeconds"/>, and it goes the way a swing or an uppercut does.</summary>
        public float BigStepSure = 0.75f, SureSeconds = 0.11f;
        /// <summary>Right after the other hand punched (this long, s) the idle one swings along with the body: only a hand rushing this
        /// much is a punch then.</summary>
        public float OtherSeconds = 0.2f, OtherStrike = 2.6f;
        /// <summary>And this long after the other's it must have come this far in the picture: as the body turns into a punch the depth of
        /// a hand held still flickers.
        /// (From the guard it's a doubtful one if it goes this far ahead.)</summary>
        public float AlongSeconds = 0.4f, AlongTravel = 0.15f, AlongAhead = 0.3f;
        /// <summary>A swing by its two ends, whatever a blurred picture between them shows: the model was sure of the hand this far out
        /// at its own side, and within <see cref="SwungSeconds"/> it's sure of it this much further in (torso lengths), having come
        /// at least this fast (a second).</summary>
        public float SwungFrom = 0.55f, SwungAcross = 0.5f, SwungSpeed = 3.2f, SwungSeconds = 0.3f, SwungLow = -0.55f;
        /// <summary>An uppercut the same way: from this low, this much up, near the middle, this fast.</summary>
        public float RisenFrom = -0.5f, RisenUp = 0.6f, RisenSpeed = 3.2f, RisenSure = 0.75f;
        /// <summary>The same hand doesn't punch again sooner than this (s).</summary>
        public float RepeatSeconds = 0.25f;
        /// <summary>Where a punch ends (across its own middle: <see cref="HomeFrom"/>, or over the head, higher than
        /// <see cref="OverHead"/>) a hand comes home from, and the pose model's depth flickers. It comes home sideways or down; one that
        /// goes up by <see cref="HomeUp"/> punches (people hold a hand across their middle, or stand side on), also outward once its
        /// last punch is <see cref="HomeSeconds"/> ago: a doubtful one.</summary>
        public float OverHead = 0.4f, HomeSeconds = 1f, HomeUp = 0.12f, OverSeconds = 0.6f;
        /// <summary>A hand the picture shows before the body (this near the middle, between these heights) but the depth puts behind the
        /// hips, going ahead without the picture showing much of it (this far): the depth has flipped if within
        /// <see cref="FlickerSeconds"/> before that it was about where it is now (there and back: nothing). Else it may be somebody whose
        /// hands all sit further back (two of seven bouts): a doubtful one.</summary>
        public float FrontNear = 0.45f, FrontLow = -0.95f, FrontHigh = 0.35f, FlippedTravel = 0.15f, FlickerSeconds = 0.25f, FlickerNear = 0.3f;

        /// <summary>A hand that punched less than <see cref="AgainSeconds"/> ago punches again only if the picture shows it going out
        /// again (this far, torso lengths), and swings by its two ends not sooner than <see cref="SwungAgain"/>.</summary>
        public float AgainSeconds = 0.5f, AgainTravel = 0.3f, SwungAgain = 0.4f;
        /// <summary><b>A doubtful punch is a light one</b> (2026-12-17, the user: "some movements not being translated that well into
        /// punches"): yes or no made every rule a choice between lost punches and ones nobody threw. A hand the model is sure of that
        /// really went somewhere in the picture (this far, torso lengths) while a rule below says it's probably nothing throws a punch
        /// no harder than <see cref="DoubtfulMost"/>, until it has gone <see cref="ProvenTravel"/> (from the guard: ahead, and
        /// <see cref="ProvenGuard"/> in the picture).</summary>
        public float RealTravel = 0.25f, RealAhead = 0.4f, RealAheadSpeed = 3.5f, DoubtfulMost = 0.22f, ProvenTravel = 0.5f, ProvenGuard = 0.07f;
        /// <summary>Slower than <see cref="StrikeSpeed"/>, down to this: a doubtful one.</summary>
        public float SlowStrike = 1.8f, SlowOwn = 2f;

        /// <summary>A punch: at least this fast toward the other (torso lengths a second), the hand this fast about its own
        /// shoulder, having come this far since it set off.</summary>
        public float StrikeSpeed = 2.4f, OwnSpeed = 2.6f, MinTravel = 0.22f;
        /// <summary>The speed ahead counts up to the first, and this many times the speed across and up on top.</summary>
        public float DepthAlone = 0.8f, DepthWith = 1f;
        /// <summary>Of a hand held up in the guard (higher than this) the depth is steady and counts more: a jab straight at the
        /// TV hardly moves in the picture.</summary>
        public float HighFrom = -0.2f, DepthHigh = 1.6f;
        /// <summary>How hard a punch is: the hand's own speed, across, up and ahead together (torso lengths a second; ahead counts at
        /// most the first: the pose model's depth flickers), from a tap (<see cref="Tap"/>) at the kind's slow end to 1 at its full
        /// one. By kind: thrown as hard, a swing or an uppercut crosses two or three times as much of the picture as a straight. (Its
        /// speed toward the other, used until 2026-12-17, hardly follows how fast the hand really goes: 0.19 against the heavy pose
        /// model on the recording, its own speed 0.69.)</summary>
        /// <remarks>(Set off from the guard, where the depth is steady, ahead counts up to the second: a jab at the TV is nearly all ahead.)</remarks>
        public float DepthSpeed = 3f, DepthSpeedHigh = 6f, Tap = 0.12f, StraightSlow = 3.2f, StraightFull = 6.6f, SwingSlow = 4f, SwingFull = 14f,
            UpSlow = 4f, UpFull = 16f;
        /// <summary>No punch if the other hand moves the same way, or its mirror image (both hands up): their speeds differ by
        /// less than this share.</summary>
        public float AlikeShare = 0.5f;
        /// <summary>The same by where both went in the picture since this one set off (instant speeds are too noisy for it: both hands
        /// brought up to the chin read as two punches): within this share, and the other at least this far.</summary>
        public float TogetherShare = 0.55f, TogetherTravel = 0.1f;
        /// <summary>A hand going out to its own side at least this fast, and this many times faster than up, is going home.</summary>
        public float OutSpeed = 1.5f, OutShare = 1.5f;
        /// <summary>Moving down this steeply (the share of its speed) is dropping the hand; unless it rushes ahead at least as fast
        /// (this much, torso lengths a second), down at the other's belly.</summary>
        public float MaxDown = 0.45f, DownAhead = 2.5f;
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
        /// <summary>A hand at rest (its last step under the first) that steps this far at once has sprung there: hands speed up over a
        /// few pictures, the pose model's mistakes don't. No punch until the next picture shows it too.</summary>
        public float StillStep = 0.09f, SprungStep = 0.34f;
        /// <summary>A hand held up that is suddenly at the hip is nearly always the pose model's mistake (it loses hands before the
        /// face for up to 0.4 s; a real one dropped is seen on its way): waited out this long.</summary>
        public float LostFromGuardSeconds = 0.5f;

        /// <summary>Where a punch is going: a point this far ahead of the hips, before the player's face (torso lengths; beyond
        /// where a hand reaches, ~1-1.3, so that a jab straight at the TV counts to its end).</summary>
        public float OppositeAhead = 1.4f, OppositeLow = -0.5f;

        /// <summary>How far round a punch comes: not at all up to the first (how far out at its own side the hand was within the
        /// last <see cref="WideSeconds"/>, torso lengths), all the way from the second; a swing from <see cref="HookWide"/>.</summary>
        public float RoundFrom = 0.42f, RoundFull = 0.74f, HookWide = 0.64f, WideSeconds = 0.45f;
        /// <summary>An uppercut: it set off from below the first; or from below the second, near the middle
        /// (<see cref="UpNear"/>), shooting up this fast, more up than across or ahead.</summary>
        public float UpFrom = -0.66f, UpMaybeFrom = -0.35f, UpSpeed = 5.5f, UpNear = 0.42f, UpLeast = 1.5f;
        /// <summary>One from low that goes ahead more than up is a straight after all. Its first picture can't tell them apart; once it has
        /// gone <see cref="TellsFrom"/> (torso lengths, up and ahead) it can: the recording's uppercuts have risen 1.4-2.9 times as far as
        /// they went ahead by then, the straights that set off low 0.4-0.8 times.</summary>
        public float AheadAtFirst = 1.6f, AheadLater = 1.1f, TellsFrom = 0.6f;
        /// <summary>At the body: as it's first seen a hand this low near the middle, or coming round this low; later one that crosses
        /// the middle (<see cref="CrossNear"/>) lower than <see cref="BodyCross"/>. At the head after all once it's higher than
        /// <see cref="HeadFrom"/>.</summary>
        public float BodyLow = -0.33f, BodyNear = 0.3f, BodyRound = -0.28f, CrossNear = 0.2f, BodyCross = -0.12f, HeadFrom = 0.06f;
        /// <summary>An uppercut goes under the chin if its hand gets this high, or rises this fast from higher than
        /// <see cref="ChinRising"/>; else into the body.</summary>
        public float ChinFrom = -0.05f, ChinSpeed = 6.5f, ChinRising = -0.4f;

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
            /// <summary>Where the move under way set off; and that place about its own shoulder.</summary>
            public Vector3 From;
            internal Vector3 FromOwn;
            internal double FromAt;
            /// <summary>Its last punch is a doubtful one: light until the hand has shown more of it.</summary>
            public bool Doubtful;
            /// <summary>The hand's own speed, the depth's share of it limited (<see cref="DepthSpeed"/>).</summary>
            public float Speed;
            /// <summary>How far it has come in the picture since it set off, about the shoulders' middle and about its own shoulder (the
            /// less of the two: a body on the move shifts one of them).</summary>
            public float Went;
            /// <summary>What its last punch is, as far as it's known by now.</summary>
            internal PunchKind Kind;
            internal bool Armed = true;
            internal float Nearest, Peak;
            internal readonly float[] Wide = new float[32];
            internal readonly double[] WideAt = new double[32];
            /// <summary>Its places at those times, and how sure the model was.</summary>
            internal readonly Vector3[] Past = new Vector3[32];
            internal readonly float[] PastSure = new float[32];
            internal double PunchedAt = -10, RestingSince = double.PositiveInfinity, JumpedAt = -10, AwaySince = -1, SeenAt, SureAt = -10, ArmedAt = -10;
            /// <summary>How sure the pose model is of it, now and a sample before.</summary>
            public float Sure, SureWas;
            internal float LastStep;
            // a rush that isn't a punch (yet): since when, last seen when, why not
            internal double RushSince = -1, RushAt = -1;
            internal NearMiss Rush;
            internal bool Sprung;
            internal readonly HandInterpolator Shown = new HandInterpolator(GloveFilter.x, GloveFilter.y, GloveFilter.z) { AheadUnit = 1f };

            internal Hand(int side) { Side = side; }

            internal void Reset()
            {
                Count = 0;
                Armed = true;
                Peak = 0f;
                PunchedAt = JumpedAt = SureAt = ArmedAt = -10;
                Sure = SureWas = 0f;
                AwaySince = -1;
                RestingSince = double.PositiveInfinity;
                Velocity = Vector3.zero;
                Closing = OwnSpeed = 0f;
                Shown.Reset();
            }
        }

        public readonly Hand Left = new Hand(-1), Right = new Hand(1);
        public readonly List<SeenPunch> Punches = new List<SeenPunch>(2);
        /// <summary>The rushes that ended with this sample without having been a punch.</summary>
        public readonly List<NearMiss> NearMisses = new List<NearMiss>(2);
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
            NearMisses.Clear();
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
            Note(Left, Strike(Left, Right, time), time);
            Note(Right, Strike(Right, Left, time), time);
        }

        void Sample(Hand h, Joint wrist, Joint shoulder, double time, Vector3[] raw, Vector3[] world, float[] visibility,
            Vector3 shoulders, double localNow)
        {
            h.Closing = h.Speed = 0f;
            float sure = visibility[(int)wrist];
            h.SureWas = h.Sure;
            h.Sure = sure;
            if (sure < MinVisibility) return;  // unseen: the glove waits where it was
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
                float step = Vector2.Distance(at, h.Place), since = Mathf.Max(1f, (float)(time - h.SeenAt) * 30f);
                h.SeenAt = time;
                if (step > MaxStep * since && !Rushes(h, at, sure, time) || sure < SureBefore && step > UnsureStep * since)
                {
                    if (h.AwaySince < 0) { h.AwaySince = time; Jumps++; }
                    bool dropped = h.Place.y > GuardHigh && at.y < -0.5f;
                    if (time - h.AwaySince < (dropped ? LostFromGuardSeconds : JumpSeconds)) return;
                    h.Count = 0;  // it stayed there: the hand really is there
                    h.JumpedAt = time;
                    h.Shown.Reset();
                }
                // back from being away: nothing for a moment, unless the model is sure of it and it has gone on meanwhile
                else if (h.AwaySince >= 0 && (sure < SureFrom || step < UnsureStep)) h.JumpedAt = time;
            }
            h.AwaySince = -1;

            h.SeenAt = time;
            float stepped = h.Count > 0 ? Vector2.Distance(at, h.Place) : 0f;
            h.Sprung = h.LastStep < StillStep && stepped > SprungStep && !ComesRound(h, at, sure);
            if (sure >= SureFrom) h.SureAt = time;
            h.LastStep = stepped;
            int i = h.Count % 4;
            h.At[i] = at;
            h.Own[i] = own;
            h.Times[i] = time;
            h.Wide[h.Count % 32] = at.x * h.Side;
            h.WideAt[h.Count % 32] = time;
            h.Past[h.Count % 32] = at;
            h.PastSure[h.Count % 32] = sure;
            h.Count++;
            h.Place = at;
            h.Shown.Sample(time, at, true, localNow);

            // speeds over two samples (one at 15 a second): a single step is mostly noise
            h.Velocity = Vector3.zero;
            h.OwnSpeed = 0f;
            int back = h.Count >= 2 && time - h.Times[(h.Count - 2) % 4] > 0.05 ? 1 : 2;
            if (h.Count <= back) { h.From = at; h.FromOwn = own; h.FromAt = time; return; }
            int b = (h.Count - 1 - back) % 4;
            float span = (float)(time - h.Times[b]);
            if (span < 0.02f || span > 0.25f) { h.From = at; h.FromOwn = own; h.FromAt = time; return; }
            h.Velocity = (at - h.At[b]) / span;
            // the pose model's depth flips for a hand hanging at the waist (0.8 torso lengths in two samples while it doesn't
            // move in the picture): how far ahead a hand comes only counts along with what the picture shows of it
            var v = h.Velocity;
            float deep = h.From.y > GuardHigh ? DepthSpeedHigh : DepthSpeed;
            h.Speed = new Vector3(v.x, v.y, Mathf.Clamp(v.z, -deep, deep)).magnitude;
            var mine = (own - h.Own[b]) / span;
            float ahead = (Mathf.Min(at.y, h.At[b].y) > HighFrom ? DepthHigh : DepthAlone) + DepthWith * ((Vector2)mine).magnitude;
            v.z = Mathf.Min(v.z, ahead);
            mine.z = Mathf.Clamp(mine.z, -ahead, ahead);
            h.OwnSpeed = mine.magnitude;
            h.Closing = Vector3.Dot(v, (Opposite - at).normalized);
            // or at the other's belly, down from the guard: it goes ahead more than it goes down, near the middle
            if (v.y < -0.25f * v.z && v.z > -v.y && h.From.y > GuardHigh && h.From.x * h.Side > HomeFrom && at.x * h.Side < BodyNear && at.y < -0.05f)
                h.Closing = Mathf.Max(h.Closing, Vector3.Dot(v, (new Vector3(0f, OppositeLow, OppositeAhead) - at).normalized));
            if (h.Closing < 0.4f) { h.From = at; h.FromOwn = own; h.FromAt = time; }  // not coming: a move would set off from here
            h.Went = Mathf.Min(Vector2.Distance(at, h.From), Vector2.Distance(own, h.FromOwn));
            bool gone = h.Went >= ProvenTravel || h.From.y > GuardHigh && h.Went >= ProvenGuard && at.z - h.From.z >= ProvenTravel;
            if (h.Doubtful && !h.Armed && gone && sure >= SureFrom && (h.From.x * h.Side >= HomeFrom || at.y - h.From.y >= HomeUp)) h.Doubtful = false;
        }

        /// <summary>A step too big to be noise that is the hand all the same: the pose model is sure of it, and it comes round from
        /// its own side or shoots up from low. (A hand it loses before the face drops instead, or goes back where it was.)</summary>
        bool Rushes(Hand h, Vector3 at, float sure, double time)
        {
            if (sure < BigStepSure || time - h.SureAt > (ComesRound(h, at, sure) ? SwungSeconds : SureSeconds)) return false;
            float side = h.Place.x * h.Side, across = side - at.x * h.Side, up = at.y - h.Place.y;
            return ComesRound(h, at, sure) || h.Place.y < -0.3f && at.y > -0.25f && up > 0.8f * Mathf.Abs(across) && side < 0.5f;
        }

        /// <summary>A step in from far out at its own side.</summary>
        bool ComesRound(Hand h, Vector3 at, float sure)
        {
            float side = h.Place.x * h.Side, across = side - at.x * h.Side;
            return sure >= BigStepSure && side > 0.45f && across > 0f && Mathf.Abs(at.y - h.Place.y) < 0.8f * across;
        }

        /// <summary>Keeps why a hand that rushes isn't a punch, and tells once the rush is over without one.</summary>
        void Note(Hand h, string why, double time)
        {
            bool rushes = h.Closing >= StrikeSpeed || h.Velocity.x * h.Side < -4f;
            if (why != null && rushes && h.Place.x * h.Side > HomeFrom)
            {
                if (h.RushSince < 0) h.RushSince = time;
                h.RushAt = time;
                h.Rush = new NearMiss { Side = h.Side, Why = why, From = h.From, At = h.Place, Sure = h.Sure };
            }
            if (h.RushSince < 0 || time - h.RushAt < 0.2) return;
            if (h.PunchedAt < h.RushSince - 0.2) NearMisses.Add(h.Rush);
            h.RushSince = -1;
        }

        /// <summary>Counts this hand's punch if it is one; else why not.</summary>
        string Strike(Hand h, Hand other, double time)
        {
            if (h.Count == 0 || h.Times[(h.Count - 1) % 4] < time) return h.AwaySince >= 0 ? "jumped" : "unseen";  // no sample of it this time
            float near = Vector3.Distance(h.Place, Opposite);
            if (!h.Armed)
            {
                h.Nearest = Mathf.Min(h.Nearest, near);
                if (h.Closing > 0f) h.Peak = Mathf.Max(h.Peak, h.Speed);
                if (h.Velocity.magnitude > 1f) h.RestingSince = time;
                // (still on its way across to the far side isn't coming back)
                bool across = h.Velocity.x * h.Side < -1f && h.Place.x * h.Side < CrossNear;
                if (near - h.Nearest > ComeBack && h.Closing < 1f && !across || time - h.RestingSince > RestSeconds) h.Armed = true;
                if (!h.Armed) return "not back yet";
                h.ArmedAt = time;
            }
            double since = time - h.PunchedAt, others = time - other.PunchedAt;
            if (since < RepeatSeconds) return "too soon";
            if (h.Sure < SureFrom) return "unsure";
            if (since >= SwungAgain && CameThrough(h, other, time, out var ends, out float quick))
            {
                Punched(h, near, ends, quick, false, time);
                return null;
            }
            float speed = h.Velocity.magnitude;
            if (h.SureWas < SureBefore) return "unsure before";
            if (h.Sprung) return "sprang";
            // (a jab at the TV from the guard goes there in the depth only)
            bool real = h.Went >= RealTravel || h.From.y > GuardHigh && h.Place.z - h.From.z >= RealAhead && h.Velocity.z >= RealAheadSpeed && !BackWhereItWas(h), doubtful = false;
            if (_bodySpeed > DodgeSpeed && h.Closing < DodgeStrike)
            {
                if (!real) return "dodging";
                doubtful = true;
            }
            if (h.Closing < (others < OtherSeconds ? OtherStrike : StrikeSpeed) || h.OwnSpeed < OwnSpeed)
            {
                if (!real || others < AlongSeconds || h.Closing < SlowStrike || h.OwnSpeed < SlowOwn) return "slow";
                doubtful = true;
            }
            if (time - h.JumpedAt < SettleSeconds) return "after a jump";
            if (Vector3.Distance(h.Place, h.From) < (h.From.y > GuardHigh ? GuardTravel : MinTravel)) return "short";
            if (since < AgainSeconds && h.Went < AgainTravel) return "in the depth only";
            if (Flipped(h.From) && h.Went < FlippedTravel)
            {
                if (BackWhereItWas(h)) return "in the depth only";
                doubtful = true;
            }
            if (others < AlongSeconds && Vector2.Distance(h.Place, h.From) < AlongTravel)
            {
                // from the guard straight at the TV a hand hardly moves in the picture: the two of a quick one-two
                if (h.From.y < GuardHigh || h.Place.z - h.From.z < AlongAhead || h.Closing < OtherStrike) return "with the other's";
                doubtful = true;
            }
            if (Drops(h, speed)) return "dropping";
            float up = h.Place.y - h.From.y;
            bool out_ = h.Velocity.x * h.Side > OutSpeed && h.Velocity.x * h.Side > OutShare * h.Velocity.y;
            if (h.From.x * h.Side < HomeFrom)
            {
                if (!real || up < HomeUp || since < HomeSeconds && out_) return "coming home";
                doubtful = true;
            }
            else if (out_) return "going home";
            else if (h.From.y > OverHead && Mathf.Abs(h.From.x) < HookWide)
            {
                if (!real || since < OverSeconds) return "over the head";
                doubtful = true;
            }
            var shape = ShapeOf(h);
            if (shape.Kind == PunchKind.Straight && h.Place.y < WaitBelow) return "low";
            if (other.Count > 0 && Mathf.Min((other.Velocity - h.Velocity).magnitude, (Mirrored(other.Velocity) - h.Velocity).magnitude) <
                AlikeShare * speed || Alike(other, h.FromAt, h.Place - h.From, TogetherShare)) return "both hands";
            Punched(h, near, shape, h.Speed, doubtful, time);
            return null;
        }

        /// <summary>A swing or an uppercut told by its two ends (a fast one is a blur in between, and the model unsure of it).</summary>
        bool CameThrough(Hand h, Hand other, double time, out PunchShape shape, out float speed)
        {
            shape = default;
            speed = 0f;
            var at = h.Place;
            for (int i = 2; i <= Mathf.Min(h.Count, 32); i++)
            {
                int k = (h.Count - i) % 32;
                float ago = (float)(time - h.WideAt[k]);
                if (ago > SwungSeconds) return false;
                if (h.WideAt[k] < h.ArmedAt) return false;  // before it came back from the last one
                if (ago < 0.02f) continue;
                var from = h.Past[k];
                float across = (from.x - at.x) * h.Side, up = at.y - from.y, out_ = from.x * h.Side;
                bool swung = h.PastSure[k] >= SureFrom && out_ >= SwungFrom && at.y > SwungLow && across >= SwungAcross && across / ago >= SwungSpeed && Mathf.Abs(up) < across &&
                             !(up < 0f && h.Velocity.z < 0f);  // (taken back and down)
                bool risen = h.PastSure[k] >= RisenSure && h.Sure >= RisenSure && from.y <= RisenFrom && up >= RisenUp && up / ago >= RisenSpeed &&
                             at.x * h.Side < UpNear && out_ < SwungFrom && Mathf.Abs(across) < up;
                if (!swung && !risen || Alike(other, h.WideAt[k], at - from, AlikeShare)) continue;
                h.From = from;
                shape = risen ? new PunchShape { Kind = PunchKind.Uppercut, Body = !Chin(h) }
                    : new PunchShape { Kind = PunchKind.Hook, Round = Mathf.Max(0.5f, Mathf.InverseLerp(RoundFrom, RoundFull, WidestOf(h))), Body = at.y < BodyCross && from.y < -0.1f };
                speed = Mathf.Max(h.Speed, ((Vector2)(at - from)).magnitude / ago);
                return true;
            }
            return false;
        }

        /// <summary>The other hand went the same way, or its mirror image, over the same time (both hands coming down or together).</summary>
        bool Alike(Hand other, double since, Vector3 went, float share)
        {
            for (int i = 1; i <= Mathf.Min(other.Count, 32); i++)
            {
                int o = (other.Count - i) % 32;
                if (other.WideAt[o] > since + 0.01) continue;
                Vector2 did = other.Place - other.Past[o];
                return did.magnitude > TogetherTravel &&
                       Mathf.Min((did - (Vector2)went).magnitude, (new Vector2(-did.x, did.y) - (Vector2)went).magnitude) < share * ((Vector2)went).magnitude;
            }
            return false;
        }

        /// <summary><paramref name="speed"/>: this punch's own, as it's first seen (it goes on growing while the hand does).</summary>
        void Punched(Hand h, float near, PunchShape shape, float speed, bool doubtful, double time)
        {
            h.Armed = false;
            h.Doubtful = doubtful;
            h.Nearest = near;
            h.Peak = speed;
            h.Kind = shape.Kind;
            h.PunchedAt = h.RestingSince = time;
            Punches.Add(new SeenPunch { Side = h.Side, Kind = shape.Kind, Body = shape.Body, Round = shape.Round, Strength = Force(h.Side) });
        }

        /// <summary>It's about where it was just before it set off: there and back.</summary>
        bool BackWhereItWas(Hand h)
        {
            for (int i = 1; i <= Mathf.Min(h.Count, 32); i++)
            {
                int k = (h.Count - i) % 32;
                if (h.WideAt[k] >= h.FromAt) continue;
                if (h.WideAt[k] < h.FromAt - FlickerSeconds) return false;
                if (Vector3.Distance(h.Past[k], h.Place) < FlickerNear) return true;
            }
            return false;
        }

        bool Flipped(Vector3 at) => at.z < 0f && Mathf.Abs(at.x) < FrontNear && at.y > FrontLow && at.y < FrontHigh;

        bool Drops(Hand h, float speed)
        {
            var v = h.Velocity;
            if (-v.y <= MaxDown * speed) return false;
            return !(v.z > DownAhead && v.z > -1.2f * v.y && h.From.y > GuardHigh && h.Place.x * h.Side < BodyNear && h.Place.y > -0.6f);
        }

        /// <summary>What this hand is throwing, as it's first seen (the fight makes the weaker hand's lone straight a
        /// jab).</summary>
        PunchShape ShapeOf(Hand h)
        {
            float round = Mathf.InverseLerp(RoundFrom, RoundFull, WidestOf(h));
            if (ShootsUp(h)) return new PunchShape { Kind = PunchKind.Uppercut, Body = !Chin(h) };
            float side = h.Place.x * h.Side;
            if (WidestOf(h) >= HookWide)
                return new PunchShape { Kind = PunchKind.Hook, Round = Mathf.Max(0.5f, round), Body = h.Place.y + 0.06f * h.Velocity.y < BodyRound };
            bool body = h.Place.y <= BodyLow && side <= BodyNear || -h.Velocity.y > MaxDown * h.Velocity.magnitude;
            return new PunchShape { Kind = body ? PunchKind.BodyJab : PunchKind.Straight, Body = body, Round = round };
        }

        /// <summary>The farthest out at its own side the hand was within the last <see cref="WideSeconds"/>, since it came back from its
        /// last punch (else a swing's drawing back made a swing of whatever came after it).</summary>
        float WidestOf(Hand h)
        {
            double now = h.Times[(h.Count - 1) % 4];
            float widest = -1f;
            for (int i = 1; i <= Mathf.Min(h.Count, 32); i++)
            {
                int k = (h.Count - i) % 32;
                if (now - h.WideAt[k] > WideSeconds || h.WideAt[k] < h.ArmedAt) break;
                widest = Mathf.Max(widest, h.Wide[k]);
            }
            return widest;
        }

        bool ShootsUp(Hand h)
        {
            var v = h.Velocity;
            return h.From.y <= UpFrom && v.y > UpLeast && h.Place.x * h.Side < HookWide && (v.y > v.z || v.x * h.Side < 0f) && !GoesAhead(h) ||
                   h.From.y <= UpMaybeFrom && Steep(h);
        }

        /// <summary>Near the middle and straight up, fast.</summary>
        bool Steep(Hand h)
        {
            var v = h.Velocity;
            return h.Place.x * h.Side < UpNear && v.y > UpSpeed && v.y > 1.2f * Mathf.Abs(v.x) && v.y > 1.15f * v.z;
        }

        /// <summary>Since it set off from low it has gone ahead more than up.</summary>
        bool GoesAhead(Hand h)
        {
            float up = h.Place.y - h.From.y, ahead = h.Place.z - (Flipped(h.From) ? 0.1f : h.From.z);
            return ahead > (up + ahead > TellsFrom ? AheadLater : AheadAtFirst) * up;
        }

        bool Chin(Hand h) => h.Place.y > ChinFrom || h.Velocity.y > ChinSpeed && h.Place.y > ChinRising;

        /// <summary>What the punch on its way looks like now, sample by sample (the fight listens for the first part of its
        /// way): coming round after all, shooting up, or going lower or higher than it first seemed to.</summary>
        public PunchShape Now(int side, PunchKind was, bool body)
        {
            var now = Looks(side, was, body);
            Of(side).Kind = now.Kind;
            return now;
        }

        PunchShape Looks(int side, PunchKind was, bool body)
        {
            var h = Of(side);
            var now = new PunchShape { Kind = was, Body = body, Round = was == PunchKind.Hook ? 1f : 0f };
            if (h.Count == 0 || h.AwaySince >= 0) return now;
            float x = h.Place.x * side, widest = WidestOf(h);
            now.Round = Mathf.InverseLerp(RoundFrom, RoundFull, widest);
            if (was == PunchKind.Uppercut)
            {
                if (GoesAhead(h) && !Steep(h))
                {
                    now.Body = h.Place.y < BodyCross;
                    now.Kind = now.Body ? PunchKind.BodyJab : PunchKind.Straight;
                    return now;
                }
                now.Round = 0f;
                now.Body = body && !Chin(h);
                return now;
            }
            if (was == PunchKind.Hook) now.Round = Mathf.Max(0.5f, now.Round);
            else if (ShootsUp(h)) return new PunchShape { Kind = PunchKind.Uppercut, Body = !Chin(h) };
            else if (widest >= HookWide && !body) now = new PunchShape { Kind = PunchKind.Hook, Round = Mathf.Max(0.5f, now.Round), Body = false };
            if (h.Place.y > HeadFrom || was == PunchKind.Hook && h.Place.y + 0.06f * h.Velocity.y > BodyRound + 0.08f) now.Body = false;
            else if (x < CrossNear && h.Place.y < BodyCross && h.Velocity.y > -2.5f) now.Body = true;
            if (now.Kind != PunchKind.Hook) now.Kind = now.Body ? PunchKind.BodyJab : PunchKind.Straight;
            return now;
        }

        /// <summary>How hard this hand's punch is (0..1), its quickest so far.</summary>
        public float Force(int side)
        {
            var h = Of(side);
            float slow = h.Kind == PunchKind.Hook ? SwingSlow : h.Kind == PunchKind.Uppercut ? UpSlow : StraightSlow;
            float full = h.Kind == PunchKind.Hook ? SwingFull : h.Kind == PunchKind.Uppercut ? UpFull : StraightFull;
            float force = Mathf.Lerp(Tap, 1f, Mathf.InverseLerp(slow, full, h.Peak));
            return h.Doubtful ? Mathf.Min(force, DoubtfulMost) : force;
        }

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
