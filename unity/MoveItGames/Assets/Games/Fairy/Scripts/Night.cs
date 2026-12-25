using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Fairy
{
    /// <summary>What a shadow does now.</summary>
    public enum Doing { Comes, Waits, Takes, Carries, Free, Left }

    public sealed class Shadow
    {
        public int Id;
        public Being Kind;
        public Animal Inside;
        public Sign[] Signs;
        /// <summary>How many of its signs have been drawn; the one worn now is Signs[Done].</summary>
        public int Done;
        public Doing Doing;
        public Vector3 At;
        public int Side;
        public float Pace, Stun, Age, Since;       // Since: seconds in what it does now
        public float Thrown;                       // metres a hit still throws it
        public bool Teach;
        /// <summary>The kid it carries, or goes for (-1: none).</summary>
        public int Kid = -1;
        public bool Alive => Doing < Doing.Free;
        public bool Seen => Alive && Mathf.Abs(At.x) < NightRules.Seen;
        public Sign Wears => Signs[Mathf.Min(Done, Signs.Length - 1)];
        public int Left => Signs.Length - Done;
        public float Height => Kind == Being.Moth ? 0.42f : 0f;
    }

    public enum KidIs { Home, Taken, Runs, Gone }

    public sealed class Kid
    {
        public KidIs Is;
        public Vector3 At;
        public float Fall, Quick = 1f;              // metres a second, falling out of somebody's arms; how much quicker than softly
    }

    public enum Told
    {
        WaveComes, ShadowComes, Hit, Freed, Grabbed, LetGo, KidHome, KidGone, KidBack, ClockFull, Blown, GreatComes, GreatFree, GreatCalls, HourTurns, FireflyComes, FireflyCaught, Won, Lost,
    }

    public struct News
    {
        public Told What;
        public int Shadow, Kid, Player;
        public Sign Sign;
        public Vector3 At;
        /// <summary>How many the same sign hit, and this one's place among them (from the nearest to the kids).</summary>
        public int Of, Nth;
    }

    /// <summary>
    /// One night in the garden (no engine: tested by itself). Shadows come out of the wood after the three golden-horned kids; each wears signs, and
    /// a sign drawn in the air (<see cref="Cast"/>) hits all in the picture that wear it. Out of signs it bursts and the animal in it is free. One
    /// that reaches the kids takes one and carries it off slowly: one more sign and it lets go. A kid carried out of the picture is lost; the last one
    /// lost ends the night, which goes on from the same hour (<see cref="Again"/>).
    /// </summary>
    public sealed class Night
    {
        public enum Stage { Waves, Great, Turning, Won, Lost }

        public readonly int Number, Players;
        public Hour Hour { get; private set; }
        public int Wave { get; private set; }
        public Stage Now { get; private set; }
        public readonly List<Shadow> Shadows = new List<Shadow>();
        public readonly Kid[] Kids = new Kid[NightRules.Kids];
        /// <summary>The animals freed tonight, in order.</summary>
        public readonly List<Animal> Freed = new List<Animal>();
        public readonly List<News> News = new List<News>();
        public int Seeds { get; private set; }
        public bool ClockIsFull => Seeds >= NightRules.ClockFull;
        public float Time { get; private set; }
        /// <summary>Seconds in this stage.</summary>
        public float Since { get; private set; }
        /// <summary>How often it was lost and went on.</summary>
        public int Lost { get; private set; }
        float Help => NightRules.Help(Lost);
        public int Signs { get; private set; }
        /// <summary>The signs drawn so far, ever (bits): a new one is shown first.</summary>
        public int Known { get; private set; }
        public Vector2? Firefly { get; private set; }
        public float FireflyAge { get; private set; }

        readonly int _seed;
        List<Coming>[] _plan;
        int _next, _ids;
        float _wave, _pause, _calls;
        System.Random _r;

        public Night(int number, int players = 1, int seed = 1, int known = 0)
        {
            Number = Mathf.Max(1, number);
            Players = players;
            _seed = seed;
            Known = known;
            _r = new System.Random(seed);
            for (int i = 0; i < Kids.Length; i++) Kids[i] = new Kid { At = NightRules.Home[i] };
            Begin(Hour.Dusk);
        }

        /// <summary>Kids at home or on their way there.</summary>
        public int KidsHere { get { int n = 0; foreach (var k in Kids) if (k.Is != KidIs.Gone) n++; return n; } }
        /// <summary>One to three golden bells for a night: the kids kept, less for every time it had to go on.</summary>
        public int Bells => Mathf.Clamp(KidsHere - Lost, 1, 3);

        void Begin(Hour hour)
        {
            Hour = hour;
            _plan = NightRules.Plan(Number, hour, Players, _seed + Lost * 17, Known, Help);
            Shadows.Clear();
            Wave = -1;
            Go(Stage.Waves);
            NextWave(1.2f);
        }

        void Go(Stage s)
        {
            Now = s;
            Since = 0f;
        }

        void NextWave(float pause)
        {
            Wave++;
            _next = 0;
            _wave = 0f;
            _pause = pause;
        }

        /// <summary>After a night was lost: all kids back, the same hour from its start.</summary>
        public void Again()
        {
            if (Now != Stage.Lost) return;
            Lost++;
            Seeds = Mathf.Max(Seeds, NightRules.ClockFull / 2);
            for (int i = 0; i < Kids.Length; i++) { Kids[i].Is = KidIs.Home; Kids[i].At = NightRules.Home[i]; }
            Firefly = null;
            Begin(Hour);
        }

        // ------------------------------------------------------------------------------------------------ what players do

        /// <summary>The signs worn in the picture now (bits).</summary>
        public int Wanted
        {
            get
            {
                int m = 0;
                foreach (var s in Shadows) if (s.Seen) m |= SignReader.Bit(s.Wears);
                return m;
            }
        }

        readonly List<Shadow> _hit = new List<Shadow>();

        /// <summary>A sign was drawn: everyone in the picture who wears it is hit. How many.</summary>
        public int Cast(Sign sign, int player = 0)
        {
            if (Now > Stage.Great) return 0;
            _hit.Clear();
            foreach (var s in Shadows) if (s.Seen && s.Wears == sign) _hit.Add(s);
            if (_hit.Count == 0) return 0;
            _hit.Sort((a, b) => Mathf.Abs(a.At.x).CompareTo(Mathf.Abs(b.At.x)));
            Signs++;
            Known |= SignReader.Bit(sign);
            for (int i = 0; i < _hit.Count; i++) Strike(_hit[i], sign, player, i, _hit.Count);
            return _hit.Count;
        }

        void Strike(Shadow s, Sign sign, int player, int nth, int of)
        {
            s.Done++;
            s.Stun = NightRules.Stun;
            s.Thrown += NightRules.Knock * (s.Kind == Being.Great ? 0.6f : s.Kind == Being.Lump ? 0.8f : 1f);
            Seed(1);
            Say(new News { What = Told.Hit, Shadow = s.Id, Sign = sign, At = s.At, Player = player, Nth = nth, Of = of });
            if (s.Doing == Doing.Takes || s.Doing == Doing.Carries) LetGo(s);
            if (s.Left > 0) return;
            To(s, Doing.Free);
            Freed.Add(s.Inside);
            Say(new News { What = s.Kind == Being.Great ? Told.GreatFree : Told.Freed, Shadow = s.Id, Sign = sign, At = s.At, Player = player, Nth = nth, Of = of });
            if (s.Kind != Being.Great) return;
            // the great one's own leave with it, and it brings a lost kid home
            foreach (var o in Shadows)
                if (o.Alive)
                {
                    if (o.Kid >= 0 && o.Doing != Doing.Comes && o.Doing != Doing.Waits) LetGo(o);
                    To(o, Doing.Free);
                    Freed.Add(o.Inside);
                    Say(new News { What = Told.Freed, Shadow = o.Id, Sign = o.Wears, At = o.At, Player = player });
                }
            for (int i = 0; i < Kids.Length; i++)
                if (Kids[i].Is == KidIs.Gone)
                {
                    Kids[i].Is = KidIs.Runs;
                    Kids[i].At = new Vector3(s.At.x, 0f, s.At.z);
                    Say(new News { What = Told.KidBack, Kid = i, At = s.At });
                    break;
                }
            Firefly = null;
            if (Hour == Hour.Dawn) { Go(Stage.Won); Say(new News { What = Told.Won }); }
            else { Go(Stage.Turning); Say(new News { What = Told.HourTurns }); }
        }

        void Seed(int n)
        {
            bool was = ClockIsFull;
            Seeds = Mathf.Min(NightRules.ClockFull, Seeds + n);
            if (!was && ClockIsFull) Say(new News { What = Told.ClockFull });
        }

        /// <summary>Both arms up with the clock full: its seeds fly, everyone in the picture loses two signs.</summary>
        public bool Blow(int player = 0)
        {
            if (!ClockIsFull || Now > Stage.Great) return false;
            Seeds = 0;
            Say(new News { What = Told.Blown, Player = player });
            _hit.Clear();
            foreach (var s in Shadows) if (s.Alive && Mathf.Abs(s.At.x) < NightRules.Seen + 0.5f) _hit.Add(s);
            _hit.Sort((a, b) => Mathf.Abs(a.At.x).CompareTo(Mathf.Abs(b.At.x)));
            for (int i = 0; i < _hit.Count; i++)
                for (int k = 0; k < 2 && _hit[i].Alive; k++) Strike(_hit[i], _hit[i].Wears, player, i, _hit.Count);
            Seeds = 0;
            return true;
        }

        /// <summary>The wand touched the firefly.</summary>
        public bool Catch(int player = 0)
        {
            if (Firefly == null) return false;
            Say(new News { What = Told.FireflyCaught, At = Firefly.Value, Player = player });
            Firefly = null;
            Seed(NightRules.FireflySeeds);
            return true;
        }

        // ------------------------------------------------------------------------------------------------ time

        public void Step(float dt)
        {
            Time += dt;
            Since += dt;
            MoveKids(dt);
            foreach (var s in Shadows) Move(s, dt);
            Shadows.RemoveAll(s => !s.Alive && s.Since > 2f);
            if (Firefly != null && (FireflyAge += dt) > NightRules.FireflySeconds) Firefly = null;
            if (Now == Stage.Turning)
            {
                if (Since > NightRules.HourSeconds) Begin(Hour + 1);
                return;
            }
            if (Now > Stage.Great) return;
            if (KidsHere == 0)
            {
                Go(Stage.Lost);
                Say(new News { What = Told.Lost });
                return;
            }
            if (_pause > 0f)
            {
                _pause -= dt;
                if (_pause > 0f) return;
                if (Now == Stage.Waves && Wave < NightRules.Waves) Say(new News { What = Told.WaveComes });
            }
            if (Now == Stage.Great)
            {
                Shadow great = null;
                foreach (var s in Shadows) if (s.Kind == Being.Great && s.Alive) great = s;
                if (great == null || great.Stun > 0f) return;
                _calls -= dt;
                if (_calls > 0f || Count() > 2 + Players) return;
                _calls = NightRules.GreatCalls(Number, Help) / (Players > 1 ? 1.4f : 1f);
                Say(new News { What = Told.GreatCalls, Shadow = great.Id, At = great.At });
                Come(NightRules.Called(Number, Hour, _r.Next(2) * 2 - 1, _r));
                return;
            }
            var wave = _plan[Wave];
            // (a new sign is learnt before anybody else comes)
            bool learning = false;
            foreach (var s in Shadows) learning |= s.Teach && s.Alive;
            if (!learning)
            {
                _wave += dt;
                while (_next < wave.Count && wave[_next].After <= _wave)
                {
                    Come(wave[_next++]);
                    if (wave[_next - 1].Teach) { _wave = wave[_next - 1].After; break; }
                }
            }
            if (_next < wave.Count || Count() > 0) return;
            if (Wave + 1 < NightRules.Waves)
            {
                NextWave(NightRules.Breather);
                Firefly = new Vector2(((float)_r.NextDouble() - 0.5f) * 2.4f, 1.9f + 0.6f * (float)_r.NextDouble());
                FireflyAge = 0f;
                Say(new News { What = Told.FireflyComes, At = Firefly.Value });
                return;
            }
            Go(Stage.Great);
            _pause = 1.6f;
            _calls = NightRules.GreatCalls(Number, Help) + 3f;
            Come(NightRules.Great(Number, Hour, Players, _seed, Help));
            Say(new News { What = Told.GreatComes, Shadow = _ids, At = Shadows[Shadows.Count - 1].At });
        }

        int Count()
        {
            int n = 0;
            foreach (var s in Shadows) if (s.Alive) n++;
            return n;
        }

        void Come(Coming c)
        {
            var s = new Shadow
            {
                Id = ++_ids, Kind = c.Kind, Inside = c.Inside, Signs = c.Signs, Side = c.Side, Teach = c.Teach, Pace = c.Pace * NightRules.Pace(Number, Hour, Help),
                At = new Vector3(c.Side * NightRules.From, c.Kind == Being.Moth ? 2.15f + 0.4f * (c.Z % 0.5f) : 0f, c.Z),
            };
            if (c.Kind == Being.Great) s.At.x = c.Side * (NightRules.From + 0.6f);
            Shadows.Add(s);
            Say(new News { What = Told.ShadowComes, Shadow = s.Id, At = s.At });
        }

        static void To(Shadow s, Doing d)
        {
            s.Doing = d;
            s.Since = 0f;
        }

        void Move(Shadow s, float dt)
        {
            s.Age += dt;
            s.Since += dt;
            if (!s.Alive) return;
            if (s.Thrown > 0f)
            {
                float by = Mathf.Min(s.Thrown, (0.6f + s.Thrown * 7f) * dt);
                s.Thrown -= by;
                s.At.x += Mathf.Sign(Mathf.Abs(s.At.x) > 0.05f ? s.At.x : s.Side) * by;
                s.At.x = Mathf.Clamp(s.At.x, -NightRules.Seen + 0.1f, NightRules.Seen - 0.1f);
            }
            if (s.Stun > 0f)
            {
                s.Stun -= dt;
                return;
            }
            switch (s.Doing)
            {
                case Doing.Comes:
                case Doing.Waits:
                    // a new sign waits where it's well seen; the great one where all of it is; others for a kid that's home
                    float x = Mathf.Abs(s.At.x);
                    if (s.Teach && x < 1.9f) { s.Doing = Doing.Waits; return; }
                    if (s.Kind == Being.Great && x < NightRules.GreatAt)
                    {
                        if (s.Doing != Doing.Waits) To(s, Doing.Waits);
                        // left alone it comes on in the end
                        if (s.Since < 9f) return;
                    }
                    s.Kid = Nearest(s);
                    if (s.Kid < 0)
                    {
                        s.Doing = Doing.Waits;
                        if (x < 1.1f) s.At.x += Mathf.Sign(s.At.x) * 0.3f * dt;
                        return;
                    }
                    if (s.Kind != Being.Great) s.Doing = Doing.Comes;
                    var to = Kids[s.Kid].At + new Vector3(Mathf.Sign(s.At.x - Kids[s.Kid].At.x) * 0.2f, s.Height, 0f);
                    var d = to - s.At;
                    float pace = s.Pace * (s.Kind == Being.Great && s.Doing == Doing.Waits ? 0.45f : 1f);
                    // they keep to their own way until near
                    float near = Mathf.Clamp01(1.4f - Mathf.Abs(d.x) / 1.3f);
                    float dx = Mathf.Clamp(d.x, -pace * dt, pace * dt);
                    s.At.x += dx;
                    s.At.z = Mathf.MoveTowards(s.At.z, to.z, near * pace * dt);
                    if (s.Kind == Being.Moth) s.At.y = Mathf.MoveTowards(s.At.y, Mathf.Lerp(2.0f, to.y, Mathf.Clamp01(1.25f - Mathf.Abs(d.x) / 2.0f)), 1.6f * pace * dt);
                    if (Mathf.Abs(d.x) < NightRules.Reach && Mathf.Abs(s.At.y - to.y) < 0.35f)
                    {
                        Kids[s.Kid].Is = KidIs.Taken;
                        To(s, Doing.Takes);
                        // it lets go for one sign, whatever it still wore
                        if (s.Kind != Being.Great && s.Left > 1) s.Signs = new[] { s.Wears };
                        if (s.Kind != Being.Great && s.Signs.Length == 1) s.Done = 0;
                        s.Side = s.At.x < 0f ? -1 : 1;
                        Say(new News { What = Told.Grabbed, Shadow = s.Id, Kid = s.Kid, At = s.At });
                    }
                    return;
                case Doing.Takes:
                    if (s.Since > NightRules.GrabSeconds) To(s, Doing.Carries);
                    Carry(s);
                    return;
                case Doing.Carries:
                    s.At.x += s.Side * s.Pace * NightRules.Burden * dt;
                    if (s.Kind == Being.Moth) s.At.y = Mathf.MoveTowards(s.At.y, 1.75f, 0.35f * dt);
                    Carry(s);
                    if (Mathf.Abs(s.At.x) > NightRules.From - 0.3f)
                    {
                        Kids[s.Kid].Is = KidIs.Gone;
                        Say(new News { What = Told.KidGone, Shadow = s.Id, Kid = s.Kid, At = s.At });
                        if (s.Kind == Being.Great)
                        {
                            s.Kid = -1;
                            To(s, Doing.Comes);
                        }
                        else To(s, Doing.Left);
                    }
                    return;
            }
        }

        void Carry(Shadow s)
        {
            // (over its head, where one sees it in a crowd; a flying one holds it under itself, a great one up in the hand that is behind as it goes)
            if (s.Kid >= 0) Kids[s.Kid].At = s.At + s.Kind switch
            {
                Being.Moth => new Vector3(0f, -0.42f, -0.05f),
                Being.Great => new Vector3(-s.Side * 1.02f, 1.62f, -0.15f),
                Being.Lump => new Vector3(0f, 0.98f, -0.03f),
                _ => new Vector3(0f, 0.84f, -0.03f),
            };
        }

        void LetGo(Shadow s)
        {
            if (s.Kid < 0) return;
            var k = Kids[s.Kid];
            if (k.Is == KidIs.Taken)
            {
                k.Is = KidIs.Runs;
                k.Fall = 0f;
                // (they hold it high, where one sees it; it is down as soon as from half as high: away from home for longer, the late nights were too hard for small children)
                k.Quick = s.Kind == Being.Drop ? 2f : s.Kind == Being.Lump ? 1.22f : 1f;
                Say(new News { What = Told.LetGo, Shadow = s.Id, Kid = s.Kid, At = k.At });
            }
            s.Kid = -1;
            if (s.Alive) To(s, Doing.Comes);
        }

        /// <summary>The nearest kid at home that nobody nearer goes for.</summary>
        int Nearest(Shadow s)
        {
            int best = -1;
            float far = 99f;
            for (int i = 0; i < Kids.Length; i++)
            {
                if (Kids[i].Is != KidIs.Home) continue;
                float d = Mathf.Abs(Kids[i].At.x - s.At.x) + (i == s.Kid ? -0.1f : 0f);
                foreach (var o in Shadows)
                    if (o != s && o.Alive && o.Kid == i && o.Doing <= Doing.Waits && Mathf.Abs(o.At.x - Kids[i].At.x) < Mathf.Abs(s.At.x - Kids[i].At.x)) d += 1.5f;
                if (d < far) { far = d; best = i; }
            }
            return best;
        }

        void MoveKids(float dt)
        {
            for (int i = 0; i < Kids.Length; i++)
            {
                var k = Kids[i];
                if (k.Is != KidIs.Runs) continue;
                if (k.At.y > 0f)
                {
                    // it falls softly
                    k.Fall = Mathf.Min(k.Fall + 6f * k.Quick * dt, 1.6f * k.Quick);
                    k.At.y = Mathf.Max(0f, k.At.y - k.Fall * dt);
                    if (k.At.y > 0.05f) continue;
                    k.At.y = 0f;
                }
                k.At = Vector3.MoveTowards(k.At, NightRules.Home[i], NightRules.KidPace * dt);
                if ((k.At - NightRules.Home[i]).sqrMagnitude > 1e-4f) continue;
                k.Is = KidIs.Home;
                Say(new News { What = Told.KidHome, Kid = i, At = k.At });
            }
        }

        public Shadow Find(int id)
        {
            foreach (var s in Shadows) if (s.Id == id) return s;
            return null;
        }

        void Say(News n) => News.Add(n);
    }
}
