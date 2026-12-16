using UnityEngine;

namespace MoveIt.Games.Boxing
{
    /// <summary>Where a glove is held: guarding nothing (hanging, out to a side, above the head), the body, the face.</summary>
    public enum GloveHold { Down, Body, Face }

    /// <summary>
    /// One of the hero's gloves read from the camera the way Wii Sports Boxing reads a controller (2026-12-14, the user:
    /// "the boxing hands to be tracked better, following the logic how the wii game does the boxing game"). On the Wii,
    /// where a controller is held (its tilt: a clean, slow signal) sets where its glove rests, smoothed, and a swing is a
    /// punch that plays a clip; the glove never follows the hand's every wobble. A camera's wrist is noisy, and worst exactly
    /// where a guard puts it: in front of the face and chest, where the pose model pulls a wrist onto its elbow for a few
    /// frames (docs/hardware.md). So each glove:
    /// <list type="bullet">
    /// <item><b>trusts the hand</b> only for moves a hand can make: a step of more than <see cref="JumpLimit"/> in one sample
    /// (faster than a guard is ever raised) waits until <see cref="ConfirmSamples"/> samples agree it really went there;
    /// unsure samples (<see cref="Visibility"/>) and the samples while the glove is out punching change nothing.</item>
    /// <item><b>holds</b> the face, the body or nothing (<see cref="Hold"/>, what the rules use): raising a glove into a
    /// higher hold counts at once (a guard is never late), lowering it out of one only after <see cref="LeaveSamples"/>
    /// samples in a row say so (the model's glitches drop a wrist), with <see cref="Margin"/> between on and off.</item>
    /// <item>is <b>drawn</b> at <see cref="Target"/>: the trusted hand kept inside its hold's band and pulled
    /// <see cref="Magnet"/> of the way to the hold's own place, so a guard looks like a clean guard (what looks like guarding
    /// is what guards), the hand still felt in it. The view eases toward it with a spring.</item>
    /// </list>
    /// Metres against the shoulders' middle (x = the screen's right, y up), as <see cref="HeroPose.LeftGlove"/>. Pure logic.
    /// </summary>
    public sealed class GloveTracker
    {
        /// <summary>-1 the screen's left glove (the player's left hand: the hero is seen from behind), 1 the right.</summary>
        public readonly int Side;

        /// <summary>A step farther than this in one sample (m; 4.5 m/s at 30 samples a second, quicker than a guard is
        /// raised) is the pose model's until <see cref="ConfirmSamples"/> samples in a row, within <see cref="ConfirmNear"/>
        /// of each other, say the hand is really there.</summary>
        public float JumpLimit = 0.15f, ConfirmNear = 0.1f;
        public int ConfirmSamples = 4;
        /// <summary>After a far move was taken, a sample back near where the hand was before it is taken at once for this
        /// many samples (the way back from a glitch that lasted long enough to pass must never be held up itself).</summary>
        public int WayBackSamples = 12;
        /// <summary>A wrist seen less surely than this keeps the glove where it was.</summary>
        public float Visibility = 0.45f;
        /// <summary>The holds' borders move this much (m) the other way once a glove is in a hold.</summary>
        public float Margin = 0.04f;
        /// <summary>Samples in a row a lower hold must be seen before the glove leaves its hold for it.</summary>
        public int LeaveSamples = 3;
        /// <summary>How much of the way from the hand to its hold's place the drawn glove is pulled (0 = the hand, 1 = the
        /// place).</summary>
        public float Magnet = 0f;
        /// <summary>Keep the drawn glove inside its hold's band (a guard drawn exactly where it guards; it lags each lowering
        /// by the hold's <see cref="LeaveSamples"/>: off by default, the bench of 2026-12-14).</summary>
        public bool Band;
        /// <summary>The drawn glove hangs on the hand by a rope this long (m: a drawing program's string stabilizer): the
        /// camera's tremble of a hand held still moves nothing, a move pulls it along. Off: on the box's recording it cost
        /// a frame of lag for little (tools/motion/box_bench/GloveBench.cs).</summary>
        public float Rope = 0f;

        /// <summary>The hand as trusted (m against the shoulders' middle).</summary>
        public Vector2 Hand { get; private set; }
        public GloveHold Hold { get; private set; }
        /// <summary>Where to draw the glove (before the view's spring).</summary>
        public Vector2 Target { get; private set; }
        /// <summary>The place the rules see the glove at: its hold's own place (inside the zone it guards).</summary>
        public Vector2 RulePlace => PlaceOf(Hold, Side);
        /// <summary>Samples taken as the pose model's jumps, and how often the hold changed (the bench and the log).</summary>
        public int JumpsIgnored { get; private set; }
        public int HoldChanges { get; private set; }

        bool _started, _wasOut;
        int _farRun, _lowerRun, _wayBack;
        Vector2 _far, _before;
        GloveHold _lower;

        public GloveTracker(int side)
        {
            Side = side < 0 ? -1 : 1;
            Reset();
        }

        public void Reset()
        {
            _started = _wasOut = false;
            _farRun = _lowerRun = _wayBack = 0;
            Hold = GloveHold.Face;
            Hand = PlaceOf(GloveHold.Face, Side);
            Target = Hand;
        }

        /// <summary>A hold's own place (m): up in front of the face on its side, in front of the belly, hanging.</summary>
        public static Vector2 PlaceOf(GloveHold hold, int side) => hold switch
        {
            GloveHold.Face => HeroPose.FacePlace(side),
            GloveHold.Body => HeroPose.BodyPlace(side),
            _ => new Vector2(0.2f * side, -0.62f),
        };

        /// <summary>
        /// One camera sample of this glove's hand (after the moves reader's median): <paramref name="hand"/> (m against the
        /// shoulders' middle), how sure the camera is, and whether the glove is out punching (its hand's way out and back
        /// moves nothing: the punch is a clip).
        /// </summary>
        public void Sample(Vector2 hand, float visibility, bool punching)
        {
            if (punching)
            {
                _wasOut = true;
                _farRun = _lowerRun = 0;
                return;
            }
            if (visibility >= Visibility)
            {
                if (!_started || _wasOut)
                {
                    // the first sample, or the hand back from a punch (it moved all through it): taken as it is
                    Hand = hand;
                    _started = true;
                    _farRun = 0;
                }
                else if ((hand - Hand).sqrMagnitude <= JumpLimit * JumpLimit)
                {
                    Hand = hand;
                    _farRun = 0;
                }
                else if (_wayBack > 0 && (hand - _before).sqrMagnitude <= ConfirmNear * ConfirmNear)
                {
                    // back to where it was before the last far move: that move was the model's after all
                    Hand = hand;
                    _farRun = _wayBack = 0;
                }
                else
                {
                    // too far for one sample: the pose model's, unless it stays there
                    _farRun = _farRun > 0 && (hand - _far).sqrMagnitude <= ConfirmNear * ConfirmNear ? _farRun + 1 : 1;
                    _far = hand;
                    if (_farRun >= ConfirmSamples)
                    {
                        _before = Hand;
                        _wayBack = WayBackSamples;
                        Hand = hand;
                        _farRun = 0;
                    }
                    else JumpsIgnored++;
                }
                _wasOut = false;
                if (_wayBack > 0) _wayBack--;
            }
            var hold = Hold;
            UpdateHold();
            var want = Draw(Hand, Hold);
            // the rope: the glove stays while what it follows trembles within the rope's length (a new hold moves it at once)
            var pull = want - Target;
            float len = pull.magnitude;
            if (Hold != hold || Rope <= 0f) Target = want;
            else if (len > Rope) Target += pull * ((len - Rope) / len);
        }

        void UpdateHold()
        {
            var zone = ZoneOf(Hand, Hold);
            if (zone == Hold)
            {
                _lowerRun = 0;
                return;
            }
            if (zone > Hold)
            {
                // a glove raised into a higher hold: at once
                Set(zone);
                return;
            }
            // lower: only once seen that many samples in a row
            _lowerRun = _lower == zone ? _lowerRun + 1 : 1;
            _lower = zone;
            if (_lowerRun >= LeaveSamples) Set(zone);
        }

        void Set(GloveHold hold)
        {
            if (hold != Hold) HoldChanges++;
            Hold = hold;
            _lowerRun = 0;
        }

        /// <summary>The hold a hand at <paramref name="p"/> is in: the zones' borders (<see cref="HeroPose.Covers"/>'s) to
        /// get in, a <see cref="Margin"/> further to get out of the hold the glove has (it stays a little longer).</summary>
        public GloveHold ZoneOf(Vector2 p, GloveHold current)
        {
            float m = Margin;
            // out to a side (its own side's reach, or crossed far over), or above the head: guarding nothing
            float across = p.x * Side;
            float reach = HeroPose.Reach + (current != GloveHold.Down ? m : 0f);
            if (Mathf.Abs(p.x) > reach || across < -(HeroPose.Reach * 0.6f)) return GloveHold.Down;
            if (p.y > HeroPose.FaceHigh + (current == GloveHold.Face ? m : 0f)) return GloveHold.Down;
            float faceLow = HeroPose.FaceLow - (current == GloveHold.Face ? m : 0f);
            if (p.y >= faceLow) return GloveHold.Face;
            float bodyLow = HeroPose.BodyLow - (current >= GloveHold.Body ? m : 0f);
            return p.y >= bodyLow ? GloveHold.Body : GloveHold.Down;
        }

        /// <summary>Where the glove is drawn: the hand inside its hold's band, pulled toward the hold's place.</summary>
        Vector2 Draw(Vector2 hand, GloveHold hold)
        {
            var place = PlaceOf(hold, Side);
            var p = hand;
            if (!Band) return Magnet > 0f ? Vector2.Lerp(p, place, Magnet) : p;
            switch (hold)
            {
                case GloveHold.Face:
                    p.y = Mathf.Clamp(p.y, HeroPose.FaceLow + 0.02f, HeroPose.FaceHigh - 0.12f);
                    p.x = Side * Mathf.Clamp(p.x * Side, 0f, HeroPose.Reach - 0.06f);
                    break;
                case GloveHold.Body:
                    p.y = Mathf.Clamp(p.y, HeroPose.BodyLow + 0.04f, HeroPose.FaceLow - 0.02f);
                    p.x = Side * Mathf.Clamp(p.x * Side, 0f, HeroPose.Reach - 0.04f);
                    break;
                default:
                    // hanging loose: by its side, whatever the hand does out there
                    p = new Vector2(Side * Mathf.Clamp(p.x * Side, 0.1f, 0.3f), Mathf.Clamp(p.y, -0.7f, -0.4f));
                    break;
            }
            return Vector2.Lerp(p, place, Magnet);
        }
    }

    /// <summary>A critically damped spring (exact for any step): a glove, a camera, a head easing to where it should be
    /// without overshoot or jumps, carrying its speed when what it follows changes.</summary>
    public static class Spring
    {
        public static void Step(ref Vector3 x, ref Vector3 v, Vector3 target, float omega, float dt)
        {
            if (dt <= 0f) return;
            float e = Mathf.Exp(-omega * dt);
            var change = x - target;
            var temp = (v + omega * change) * dt;
            v = (v - omega * temp) * e;
            x = target + (change + temp) * e;
        }

        public static void Step(ref Vector2 x, ref Vector2 v, Vector2 target, float omega, float dt)
        {
            if (dt <= 0f) return;
            float e = Mathf.Exp(-omega * dt);
            var change = x - target;
            var temp = (v + omega * change) * dt;
            v = (v - omega * temp) * e;
            x = target + (change + temp) * e;
        }

        public static void Step(ref float x, ref float v, float target, float omega, float dt)
        {
            if (dt <= 0f) return;
            float e = Mathf.Exp(-omega * dt);
            float change = x - target;
            float temp = (v + omega * change) * dt;
            v = (v - omega * temp) * e;
            x = target + (change + temp) * e;
        }

        /// <summary>An under-damped spring (<paramref name="damping"/> under 1 overshoots: a head snapping back from a punch
        /// and settling), semi-implicit in small sub-steps.</summary>
        public static void Bouncy(ref float x, ref float v, float target, float omega, float damping, float dt)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(dt / 0.008f), 1, 8);
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                v += (omega * omega * (target - x) - 2f * damping * omega * v) * h;
                x += v * h;
            }
        }
    }
}
