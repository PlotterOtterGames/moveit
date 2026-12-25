using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Blade
{
    public enum DuelPhase { Ready, Fighting, RoundOver, Over }

    /// <summary>What a duellist is doing. Free to act: <see cref="Ready"/>, <see cref="Guard"/>, <see cref="Returning"/>.</summary>
    public enum Stance { Ready, Guard, Windup, Cutting, Returning, Recoil, Hurt, Clash, Disarmed }

    public enum DuelEventKind
    {
        RoundStart, Fight, Windup, Cut, Hit, Blocked, Clash, Missed,
        /// <summary>Driven back to its tree: the next hit disarms it. Thrown against the trunk itself.</summary>
        Cornered, Against,
        Disarmed,
        /// <summary>The round's time is over with nobody ahead: the next hit decides.</summary>
        LastHit, TimeUp, RoundWon, MatchWon,
    }

    /// <summary>A cut: the way the blade goes across, in its own duellist's view (x its right, y up; unit), and how fast in
    /// Wii's measure (the blade's turn in degrees a 60 Hz frame: <see cref="BladeRules.ClassOf"/>). <see cref="Reaches"/>:
    /// its path crosses the other's body (a camera's cut can go past beside or over it). A feint (the computer's) shows
    /// <see cref="ShownWay"/> in its wind-up and turns into <see cref="Way"/> at its end.</summary>
    public struct Cut
    {
        public Vector2 Way;
        public float Speed;
        public bool Reaches;
        public Vector2 ShownWay;
        public bool Feint;

        public static Cut Of(Vector2 way, float speed) => new Cut { Way = way.normalized, Speed = speed, Reaches = true, ShownWay = way.normalized };

        /// <summary>The way as an angle in degrees (0 = toward its right, 90 = up, -90 = down).</summary>
        public float Angle => Mathf.Atan2(Way.y, Way.x) * Mathf.Rad2Deg;
    }

    /// <summary>What a duellist's player holds just now: a guard (its blade's angle in the duellist's own view, 0 = level,
    /// 90 = upright) or not; and where the sword is held when it isn't guarding or cutting, for the picture (the hand's place
    /// in torso lengths about the shoulders, the blade's angle).</summary>
    public struct DuelInput
    {
        public bool Guard;
        public float GuardAngle;
        public Vector2 Hand;
        /// <summary>The sword's line in the holder's view (0..180, 0 = level) and how much of it lies across the view (0 =
        /// pointing straight at the other, 1 = flat across): what the other duellist sees of it.</summary>
        public float SwordAngle, SwordShown;
        /// <summary>Walking round the other, -1..1 (the computer circles; a person doesn't, as in Wii).</summary>
        public float Circle;

        public static DuelInput Guarding(float angle) => new DuelInput { Guard = true, GuardAngle = angle, Hand = new Vector2(0f, -0.3f), SwordAngle = angle, SwordShown = 1f };
        public static DuelInput Holding(Vector2 hand, float swordAngle, float shown = 0.8f) => new DuelInput { Hand = hand, SwordAngle = swordAngle, SwordShown = shown };
    }

    public struct DuelEvent
    {
        public DuelEventKind Kind;
        /// <summary>Who acted: the cutter, the one who lost its sword, the round's or match's winner.</summary>
        public int Duellist;
        public int Class;
        public Vector2 Way;
        public float Speed;
        /// <summary>It landed while the other was open: in its recoil, wind-up or return.</summary>
        public bool Counter;
        public int Round;
        public float Time;

        public override string ToString() => Kind switch
        {
            DuelEventKind.Hit => $"{Time:0.00} D{Duellist} HIT class {Class} way {Mathf.Atan2(Way.y, Way.x) * Mathf.Rad2Deg:0} speed {Speed:0.0}{(Counter ? " counter" : "")}",
            DuelEventKind.Blocked => $"{Time:0.00} D{Duellist} blocked (way {Mathf.Atan2(Way.y, Way.x) * Mathf.Rad2Deg:0})",
            DuelEventKind.Cut => $"{Time:0.00} D{Duellist} cut way {Mathf.Atan2(Way.y, Way.x) * Mathf.Rad2Deg:0} speed {Speed:0.0}",
            _ => $"{Time:0.00} {Kind} D{Duellist}",
        };
    }

    /// <summary>One duellist in the field: a place on the ground (x across the way, y along it, metres; 0 its middle, the first
    /// one's tree at -y, the other's at +y), the way it
    /// faces (always at the other), its stance and timers, the cut it's making, a push it's sliding with.</summary>
    public sealed class Duellist
    {
        public readonly int Index;
        public Vector2 Position, Velocity, Facing = Vector2.up;
        public Stance Stance;
        /// <summary>Seconds into the stance.</summary>
        public float Clock;
        /// <summary>How long the stance lasts (wind-up, recoil, hurt, clash).</summary>
        public float Length;
        public DuelInput Input;
        /// <summary>The guard it holds (while <see cref="Stance.Guard"/>).</summary>
        public float GuardAngle;
        public Cut Cut;
        /// <summary>How long its lunge takes until the blade is there.</summary>
        public float LungeSeconds = BladeRules.LungeSeconds;
        internal Cut Waiting;
        internal float WaitsUntil = -1f;
        /// <summary>The cut has met the other (or missed): it's in its follow-through.</summary>
        public bool Resolved;
        /// <summary>How far its lunge goes (m), set as it starts, and where it set off from: it walks back there after.</summary>
        public float LungeTotal;
        public Vector2 LungeFrom;
        /// <summary>How far it'll still walk back in after a push it took (m); mending the gap to the hover gap just now.</summary>
        public float WalkBack;
        public bool Mending;
        /// <summary>It has lunged and not walked back yet.</summary>
        public bool Away;
        public int Wins;
        /// <summary>The last hit's class it took and when (fight seconds), for the picture.</summary>
        public int HurtClass;
        public float HurtAt = -10f, BlockedAt = -10f;
        /// <summary>At its tree: the next hit takes its sword.</summary>
        public bool Cornered;

        public Duellist(int index) { Index = index; }

        /// <summary>Free to guard or start a cut.</summary>
        public bool Free => Stance == Stance.Ready || Stance == Stance.Guard || Stance == Stance.Returning;
        public bool Cutting => Stance == Stance.Windup || Stance == Stance.Cutting;
        /// <summary>Open to a counter: it can't guard just now.</summary>
        public bool Open => Stance == Stance.Recoil || Stance == Stance.Windup || Stance == Stance.Hurt || Stance == Stance.Clash;
        /// <summary>How far it's been driven back from the field's middle toward its own tree.</summary>
        public float Back => Index == 0 ? -Position.y : Position.y;
        /// <summary>Its own right on the floor.</summary>
        public Vector2 Right => new Vector2(Facing.y, -Facing.x);
        /// <summary>A way in its own view (x right, y up) as a direction on the floor (y dropped).</summary>
        public Vector2 OnFloor(Vector2 way) => Right * way.x;

        internal void Enter(Stance stance, float length = 0f)
        {
            Stance = stance;
            Clock = 0f;
            Length = length;
        }
    }

    /// <summary>
    /// A duel after Wii Sports Resort's Swordplay (docs/wii-sword.md "Running the duel in Dolphin"), engine-free: two
    /// <see cref="Duellist"/>s in a field, each with an old tree at its back. They hover out of reach (<see cref="BladeRules.HoverGap"/>);
    /// a cut carries its duellist in (<see cref="BladeRules.LungeMax"/>) and meets the other at the end of its lunge: a
    /// guard lying across it stops it (<see cref="BladeRules.Stops"/>) and the cutter recoils, open; a cut into another cut
    /// clashes; else it's a hit, its class from its speed, and it pushes the other back. Driven back to its tree a duellist is
    /// cornered, and the next hit knocks the sword out of its hand: the round is the other's. After 45 s it goes to whoever has gained
    /// ground, with nobody ahead to the next hit; first to two. Nothing here knows who
    /// plays: the camera's reader and the computer both set <see cref="Duellist.Input"/> and call <see cref="StartCut"/>.
    /// </summary>
    public sealed class BladeDuel
    {
        public readonly Duellist[] Duellists = { new Duellist(0), new Duellist(1) };
        public DuelPhase Phase { get; private set; } = DuelPhase.Ready;
        public int Round { get; private set; } = 1;
        /// <summary>The round's time left (s).</summary>
        public float Clock { get; private set; }
        /// <summary>Duel seconds since it started.</summary>
        public float Time { get; private set; }
        /// <summary>The match's winner: -1 while it goes on.</summary>
        public int Winner { get; private set; } = -1;
        /// <summary>One round each: this one decides.</summary>
        public bool Deciding => Duellists[0].Wins == BladeRules.RoundsToWin - 1 && Duellists[1].Wins == BladeRules.RoundsToWin - 1;
        /// <summary>The time was up with nobody ahead: the next hit decides the round.</summary>
        public bool LastHit { get; private set; }
        /// <summary>How far the first one has driven the other back (the middle between them, metres; negative: the other way).</summary>
        public float Ground => (Duellists[0].Position.y + Duellists[1].Position.y) * 0.5f;
        /// <summary>The next round waits for <see cref="GoOn"/> (the game shows the sword's flight again first).</summary>
        public bool Holds;
        /// <summary>Who won each round so far.</summary>
        public readonly List<int> Results = new List<int>();

        public event Action<DuelEvent> OnEvent;
        /// <summary>The events of the last <see cref="Step"/>.</summary>
        public readonly List<DuelEvent> Events = new List<DuelEvent>();

        float _accumulator, _phaseClock;
        /// <summary>Tests: this many seconds of the round are left.</summary>
        public void SkipTo(float left) { Clock = left; }
        int _eventsBefore, _loser = -1;

        public BladeDuel()
        {
            StartRound();
        }

        /// <summary>On to the next round (while it <see cref="Holds"/>).</summary>
        public void GoOn()
        {
            if (Phase == DuelPhase.RoundOver) NextRound();
        }

        public Duellist Other(Duellist d) => Duellists[1 - d.Index];
        public float Gap => Vector2.Distance(Duellists[0].Position, Duellists[1].Position);

        void StartRound()
        {
            Phase = DuelPhase.Ready;
            _phaseClock = 0f;
            _loser = -1;
            LastHit = false;
            Clock = BladeRules.RoundSeconds;
            for (int i = 0; i < 2; i++)
            {
                var d = Duellists[i];
                d.Position = new Vector2(0f, i == 0 ? -BladeRules.StartOffset : BladeRules.StartOffset);
                d.Velocity = Vector2.zero;
                d.Enter(Stance.Ready);
                d.Resolved = false;
                d.HurtAt = d.BlockedAt = -10f;
                d.WalkBack = 0f;
                d.WaitsUntil = -1f;
                d.Cornered = d.Away = d.Mending = false;
            }
            Face();
            Emit(new DuelEvent { Kind = DuelEventKind.RoundStart, Duellist = -1, Round = Round });
        }

        /// <summary>Advances the duel by <paramref name="seconds"/> in Wii's 60 Hz frames.</summary>
        public void Step(float seconds)
        {
            Events.RemoveRange(0, Mathf.Min(_eventsBefore, Events.Count));
            _accumulator += Mathf.Max(0f, seconds);
            while (_accumulator >= BladeRules.Frame)
            {
                _accumulator -= BladeRules.Frame;
                Frame(BladeRules.Frame);
            }
            _eventsBefore = Events.Count;
        }

        /// <summary>
        /// Duellist <paramref name="who"/> starts a cut, if it's free and the round is on: held drawn back for
        /// <paramref name="windup"/> seconds first (the computer's tell; a person's own arm is theirs), then a lunge at the
        /// other and the blade across it. The camera's reader may still refine it (<see cref="Refine"/>) until it meets.
        /// </summary>
        public bool StartCut(int who, Cut cut, float windup = 0f)
        {
            var d = Duellists[who];
            d.WaitsUntil = -1f;
            if (Phase != DuelPhase.Fighting || !Can(d)) return false;
            if (cut.Way.sqrMagnitude < 1e-6f) cut.Way = Vector2.down;
            cut.Way = cut.Way.normalized;
            if (!cut.Feint || cut.ShownWay.sqrMagnitude < 1e-6f) cut.ShownWay = cut.Way;
            d.Cut = cut;
            d.Resolved = false;
            if (windup > 0f)
            {
                d.Enter(Stance.Windup, windup);
                Emit(new DuelEvent { Kind = DuelEventKind.Windup, Duellist = who, Way = cut.ShownWay, Speed = cut.Speed });
            }
            else Lunge(d);
            return true;
        }

        static bool Can(Duellist d) => d.Free && !(d.Stance == Stance.Returning && d.Clock < BladeRules.ReturnBeforeCut);

        /// <summary>A person's cut: at once, or as soon as they're through with their last one (<see cref="BladeRules.CutWaits"/>). False
        /// if it has to wait.</summary>
        public bool Want(int who, Cut cut)
        {
            if (StartCut(who, cut)) return true;
            var d = Duellists[who];
            if (Phase != DuelPhase.Fighting) return false;
            d.Waiting = cut;
            d.WaitsUntil = Time + BladeRules.CutWaits;
            return false;
        }

        /// <summary>A cut under way before it meets the other: the camera saw more of it (its way, its speed).</summary>
        public void Refine(int who, Cut cut)
        {
            var d = Duellists[who];
            if (d.WaitsUntil >= Time && cut.Way.sqrMagnitude > 1e-6f) { d.Waiting.Way = cut.Way.normalized; d.Waiting.Speed = Mathf.Max(d.Waiting.Speed, cut.Speed); return; }
            if (d.Stance != Stance.Cutting || d.Resolved) return;
            d.Cut.Way = cut.Way.sqrMagnitude > 1e-6f ? cut.Way.normalized : d.Cut.Way;
            d.Cut.Speed = Mathf.Max(d.Cut.Speed, cut.Speed);
            d.Cut.Reaches |= cut.Reaches;
        }

        void Lunge(Duellist d)
        {
            var o = Other(d);
            d.Enter(Stance.Cutting, d.LungeSeconds);
            d.LungeTotal = Mathf.Clamp(Vector2.Distance(o.Position, d.Position) - BladeRules.LungeGap, 0f, BladeRules.LungeMax);
            d.LungeFrom = d.Position;
            d.Away = true;
            Emit(new DuelEvent { Kind = DuelEventKind.Cut, Duellist = d.Index, Way = d.Cut.Way, Speed = d.Cut.Speed });
        }

        void Frame(float dt)
        {
            Time += dt;
            _phaseClock += dt;
            switch (Phase)
            {
                case DuelPhase.Ready:
                    if (_phaseClock >= BladeRules.ReadySeconds)
                    {
                        Phase = DuelPhase.Fighting;
                        _phaseClock = 0f;
                        Emit(new DuelEvent { Kind = DuelEventKind.Fight, Duellist = -1, Round = Round });
                    }
                    Move(dt);
                    return;
                case DuelPhase.RoundOver:
                    Loses(dt);
                    Move(dt);
                    if (!Holds && _phaseClock >= BladeRules.AfterSeconds) NextRound();
                    return;
                case DuelPhase.Over:
                    Loses(dt);
                    Move(dt);
                    return;
            }

            Clock = Mathf.Max(0f, Clock - dt);
            foreach (var d in Duellists) Act(d, dt);
            Move(dt);
            foreach (var d in Duellists) AtTree(d);
            if (_loser < 0 && Clock <= 0f && !LastHit)
            {
                if (Mathf.Abs(Ground) >= BladeRules.Ground)
                {
                    Emit(new DuelEvent { Kind = DuelEventKind.TimeUp, Duellist = -1, Round = Round });
                    EndRound(Ground > 0f ? 0 : 1);
                }
                else
                {
                    LastHit = true;
                    Emit(new DuelEvent { Kind = DuelEventKind.LastHit, Duellist = -1, Round = Round });
                }
            }
        }

        /// <summary>A duellist's stance going on: its player's guard, a wind-up ending, a cut meeting the other, a recoil or
        /// a hurt wearing off.</summary>
        void Act(Duellist d, float dt)
        {
            d.Clock += dt;
            if (d.Stance == Stance.Disarmed)
            {
                if (d.Clock >= BladeRules.DisarmSeconds) EndRound(1 - d.Index);
                return;
            }
            if (d.WaitsUntil >= Time && Can(d)) StartCut(d.Index, d.Waiting);
            switch (d.Stance)
            {
                case Stance.Ready:
                case Stance.Guard:
                    d.Enter(d.Input.Guard ? Stance.Guard : Stance.Ready);
                    if (d.Input.Guard) d.GuardAngle = Mathf.Repeat(d.Input.GuardAngle, 180f);
                    break;
                case Stance.Returning:
                    if (d.Clock >= BladeRules.ReturnSeconds || Gap >= BladeRules.HoverGap - 0.02f || Vector2.Distance(d.Position, d.LungeFrom) < 0.02f)
                    {
                        d.Enter(d.Input.Guard ? Stance.Guard : Stance.Ready);
                        d.Away = false;
                    }
                    if (d.Input.Guard) d.GuardAngle = Mathf.Repeat(d.Input.GuardAngle, 180f);
                    break;
                case Stance.Windup:
                    // its player guards instead (the computer, seeing a cut coming): the attack is dropped
                    if (d.Input.Guard) { d.Enter(Stance.Guard); d.GuardAngle = Mathf.Repeat(d.Input.GuardAngle, 180f); break; }
                    // a feint shows another cut first and turns into its own this far through (Wii turns it during the swing;
                    // ours earlier: the camera's lag)
                    if (d.Cut.Feint && d.Clock >= d.Length * FeintTurnsAt) d.Cut.ShownWay = d.Cut.Way;
                    if (d.Clock >= d.Length) Lunge(d);
                    break;
                case Stance.Cutting:
                    if (!d.Resolved && d.Clock >= d.Length) Meet(d);
                    // the follow-through, then back
                    if (d.Resolved && d.Clock >= d.Length + 0.15f) d.Enter(Stance.Returning);
                    break;
                case Stance.Recoil:
                    // late in the recoil its guard can come up again (Wii's stagger defence), else it walks back open
                    if (d.Input.Guard && d.Clock >= BladeRules.StaggerGuardAfter)
                    {
                        d.Enter(Stance.Guard);  // still away: it walks back to its spot behind the guard
                        d.GuardAngle = Mathf.Repeat(d.Input.GuardAngle, 180f);
                    }
                    else if (d.Clock >= d.Length) d.Enter(Stance.Returning);
                    break;
                case Stance.Clash:
                    // a lunge that was stopped walks back as one that went through
                    if (d.Clock >= d.Length) d.Enter(Stance.Returning);
                    break;
                case Stance.Hurt:
                    // hit while lunged in: it walks back to its spot as any lunge does
                    if (d.Clock >= d.Length) d.Enter(d.Away ? Stance.Returning : Stance.Ready);
                    break;
            }
        }

        /// <summary>The cut reaches the end of its lunge: what's there decides.</summary>
        void Meet(Duellist d)
        {
            d.Resolved = true;
            var o = Other(d);
            var cut = d.Cut;
            if (o.Stance == Stance.Disarmed || Gap > BladeRules.Reach + 0.05f || !cut.Reaches)
            {
                Emit(new DuelEvent { Kind = DuelEventKind.Missed, Duellist = d.Index, Way = cut.Way, Speed = cut.Speed });
                return;
            }
            // the other's cut on its way too: the blades meet
            if (o.Stance == Stance.Cutting && !o.Resolved && o.Length - o.Clock <= BladeRules.ClashWindow)
            {
                o.Resolved = true;
                Clash(d);
                Clash(o);
                var apart = (d.Position - o.Position).normalized;
                d.Velocity += apart * (BladeRules.BlockPush / BladeRules.PushSeconds);
                o.Velocity -= apart * (BladeRules.BlockPush / BladeRules.PushSeconds);
                Emit(new DuelEvent { Kind = DuelEventKind.Clash, Duellist = d.Index, Way = cut.Way, Speed = cut.Speed });
                return;
            }
            if (o.Stance == Stance.Guard && BladeRules.Stops(o.GuardAngle, BladeRules.AsOtherSees(cut.Way)))
            {
                d.Enter(Stance.Recoil, BladeRules.RecoilSeconds);
                d.BlockedAt = Time;
                o.Velocity += (o.Position - d.Position).normalized * (BladeRules.BlockPush / BladeRules.PushSeconds);
                Emit(new DuelEvent { Kind = DuelEventKind.Blocked, Duellist = d.Index, Way = cut.Way, Speed = cut.Speed });
                return;
            }
            int cls = BladeRules.ClassOf(cut.Speed);
            bool counter = o.Open || o.Stance == Stance.Returning;
            // pushed along the cut: straight back from the cutter and across the way the blade went
            var back = (o.Position - d.Position).normalized;
            var across = d.OnFloor(cut.Way);
            var push = (back * (1f - BladeRules.PushAcross) + across * BladeRules.PushAcross).normalized;
            float distance = Mathf.Max(BladeRules.MinPush, BladeRules.PushPerSpeed * cut.Speed) * (counter ? BladeRules.CounterPush : 1f);
            o.Velocity += push * (distance / BladeRules.PushSeconds);
            // standing where it stands, it walks back in part of the push; hit out of its own lunge, the push only undoes that
            bool home = o.Stance == Stance.Ready || o.Stance == Stance.Guard || o.Stance == Stance.Hurt;
            o.WalkBack = home ? o.WalkBack + distance * BladeRules.WalkBackShare : 0f;
            if (o.Cutting) o.Resolved = true;  // its own cut is lost
            bool loses = o.Cornered || LastHit;
            o.Enter(loses ? Stance.Disarmed : Stance.Hurt, BladeRules.HurtSeconds[cls]);
            o.HurtClass = cls;
            o.HurtAt = Time;
            Emit(new DuelEvent { Kind = DuelEventKind.Hit, Duellist = d.Index, Class = cls, Way = cut.Way, Speed = cut.Speed, Counter = counter });
            if (!loses) return;
            _loser = o.Index;
            o.WaitsUntil = d.WaitsUntil = -1f;
            Emit(new DuelEvent { Kind = DuelEventKind.Disarmed, Duellist = o.Index, Class = cls, Way = cut.Way, Speed = cut.Speed, Round = Round });
        }

        /// <summary>The one without a sword goes on after its round is over (the picture's clock).</summary>
        void Loses(float dt)
        {
            foreach (var d in Duellists)
                if (d.Stance == Stance.Disarmed) d.Clock += dt;
        }

        void Clash(Duellist d) => d.Enter(Stance.Clash, BladeRules.ClashSeconds);

        /// <summary>Everyone's feet: lunges, pushes sliding off, and walking to the hover gap (and round, the computer).</summary>
        void Move(float dt)
        {
            float slide = Mathf.Exp(-dt / BladeRules.PushSeconds);
            for (int i = 0; i < 2; i++)
            {
                var d = Duellists[i];
                var o = Duellists[1 - i];
                if (d.Stance == Stance.Cutting && !d.Resolved)
                {
                    // the lunge: eased out, at the other wherever it is now, never closer than the lunge's gap (two lunging
                    // at each other stop face to face)
                    float t1 = Mathf.Clamp01(d.Clock / d.LungeSeconds), t0 = Mathf.Clamp01((d.Clock - dt) / d.LungeSeconds);
                    float step = d.LungeTotal * ((1f - (1f - t1) * (1f - t1)) - (1f - (1f - t0) * (1f - t0)));
                    var to = o.Position - d.Position;
                    float now = to.magnitude;
                    step = Mathf.Min(step, Mathf.Max(0f, now - BladeRules.LungeGap));
                    if (now > 1e-4f) d.Position += to / now * step;
                }
                d.Position += d.Velocity * dt;
                d.Velocity *= slide;
                Keep(d, dt);
                if (Phase == DuelPhase.Ready) continue;
                bool walking = d.Free && d.Velocity.sqrMagnitude < 0.25f;
                if (!walking) continue;
                var toward = o.Position - d.Position;
                float gap = toward.magnitude;
                if (gap < 1e-4f) continue;
                if (d.Stance == Stance.Returning || d.Away)
                {
                    // back toward where it lunged from until the gap is the hover gap again (Wii's slid back 0.8 m of its
                    // 1.4 m lunge after a hit that pushed the other 0.76 m): a hit's ground is kept, a blocked lunge gains none
                    // (also one that put its guard up out of a recoil)
                    var back = d.LungeFrom - d.Position;
                    float speed = BladeRules.LungeMax / BladeRules.ReturnSeconds * 1.5f;
                    float go = Mathf.Min(speed * dt, back.magnitude, Mathf.Max(0f, BladeRules.HoverGap - gap));
                    if (back.magnitude > 1e-4f) d.Position += back / back.magnitude * go;
                    if (d.Stance != Stance.Returning && (gap >= BladeRules.HoverGap - 0.02f || back.magnitude < 0.02f)) d.Away = false;
                    continue;
                }
                // a pushed duellist walks back in part of its push (Wii's)
                if (d.WalkBack > 0f)
                {
                    float walkIn = Mathf.Min(BladeRules.WalkSpeed * dt, d.WalkBack, Mathf.Max(0f, gap - BladeRules.LungeGap - 0.3f));
                    d.Position += toward / gap * walkIn;
                    d.WalkBack -= BladeRules.WalkSpeed * dt;
                    continue;
                }
                // the gap mended only once it's well off (else it would undo the pushes): each its half, all of it if the
                // other is busy; never backing off from one who is lunging or recoiling into it
                bool otherBusy = !o.Free || o.Stance == Stance.Returning || o.WalkBack > 0f;
                if (gap > BladeRules.HoverGap + BladeRules.HoverBandOut || gap < BladeRules.HoverGap - BladeRules.HoverBandIn) d.Mending = true;
                float error = gap - BladeRules.HoverGap;
                if (Mathf.Abs(error) < 0.03f || error < 0f && otherBusy) d.Mending = false;
                if (!d.Mending) goto circle;
                error *= otherBusy ? 1f : 0.5f;
                float walk = Mathf.Clamp(error, -BladeRules.WalkSpeed * dt, BladeRules.WalkSpeed * dt);
                d.Position += toward / gap * walk;
            circle:
                if (Mathf.Abs(d.Input.Circle) > 0.01f)
                    d.Position += new Vector2(toward.y, -toward.x) / gap * (d.Input.Circle * CircleSpeed * dt);
            }
            Face();
        }

        /// <summary>The way's sides and the tree: nobody goes past them.</summary>
        void Keep(Duellist d, float dt)
        {
            var p = d.Position;
            float back = d.Back;
            if (back > BladeRules.BackAt)
            {
                float hard = Mathf.Max(0f, d.Index == 0 ? -d.Velocity.y : d.Velocity.y);
                if (hard > 1.5f) Emit(new DuelEvent { Kind = DuelEventKind.Against, Duellist = d.Index, Speed = hard });
                p.y = d.Index == 0 ? -BladeRules.BackAt : BladeRules.BackAt;
                d.Velocity.y = 0f;
            }
            float side = Mathf.Lerp(BladeRules.Side, BladeRules.SideAtTree, Mathf.InverseLerp(BladeRules.BackAt - BladeRules.Corner, BladeRules.BackAt, back));
            if (d.Free) p.x = Mathf.MoveTowards(p.x, 0f, BladeRules.SideBack * dt * Mathf.Clamp01(Mathf.Abs(p.x) * 2f));
            // eased, never a jump: pushed past the side it slides along it
            if (Mathf.Abs(p.x) > side) { p.x = Mathf.Lerp(p.x, Mathf.Sign(p.x) * side, 1f - Mathf.Exp(-dt * 14f)); d.Velocity.x *= 0.8f; }
            d.Position = p;
        }

        /// <summary>A feint's wind-up shows its real cut from this share of the way through (ours).</summary>
        public static float FeintTurnsAt = 0.6f;

        /// <summary>How fast the computer walks round the other (m/s; Wii's drifted ~0.2).</summary>
        public static float CircleSpeed = 0.3f;

        void Face()
        {
            for (int i = 0; i < 2; i++)
            {
                var toward = Duellists[1 - i].Position - Duellists[i].Position;
                if (toward.sqrMagnitude > 1e-6f) Duellists[i].Facing = toward.normalized;
            }
        }

        void AtTree(Duellist d)
        {
            // (a little further out before it counts as free again: no flicker at the line)
            bool now = d.Back > BladeRules.BackAt - BladeRules.Corner - (d.Cornered ? 0.12f : 0f);
            if (now && !d.Cornered && d.Stance != Stance.Disarmed) Emit(new DuelEvent { Kind = DuelEventKind.Cornered, Duellist = d.Index });
            d.Cornered = now;
        }

        void EndRound(int winner)
        {
            Phase = DuelPhase.RoundOver;
            _phaseClock = 0f;
            Results.Add(winner);
            Duellists[winner].Wins++;
            Emit(new DuelEvent { Kind = DuelEventKind.RoundWon, Duellist = winner, Round = Round });
            if (Duellists[winner].Wins < BladeRules.RoundsToWin) return;
            Phase = DuelPhase.Over;
            Winner = winner;
            Emit(new DuelEvent { Kind = DuelEventKind.MatchWon, Duellist = Winner, Round = Round });
        }

        void NextRound()
        {
            Round++;
            StartRound();
        }

        void Emit(DuelEvent e)
        {
            e.Time = Time;
            if (e.Round == 0) e.Round = Round;
            Events.Add(e);
            OnEvent?.Invoke(e);
        }
    }
}
