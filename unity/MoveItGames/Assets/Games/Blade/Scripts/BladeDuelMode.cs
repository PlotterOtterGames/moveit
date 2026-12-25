using MoveIt.Motion;
using UnityEngine;

namespace MoveIt.Games.Blade
{
    /// <summary>
    /// The duel in the field (<see cref="BladeDuel"/>): the two come from under their trees, "Gati", "Lufto!", the fight from over your
    /// shoulder; whoever is hit with their back to their tree loses their sword: it turns over in the air and sticks in the ground, the
    /// blossom comes down on them; that is shown again, slowly; the winner under a tree. Each round is a later hour of the day. For one
    /// against the ladder (<see cref="BladeRoster"/>), or two against each other, a half of the screen each.
    /// </summary>
    public sealed class BladeDuelMode : BladeMode
    {
        enum Part { Teach, Intro, Fight, Lost, Replay, Over }

        public BladeDuel Duel { get; private set; }
        public int Opponent { get; private set; }
        public BladeCpu Cpu { get; private set; }
        public string PartNow => _part.ToString();
        public override int People => _people;
        public override bool Split => _people == 2 && _part == Part.Fight;

        readonly int _people;
        readonly BladeFigure[] _who = new BladeFigure[2];
        readonly BladeActor[] _act = { new BladeActor(), new BladeActor() };
        readonly BladePerson[] _self = new BladePerson[2];
        readonly BladeFilm _film = new BladeFilm();
        readonly float[] _hurt = new float[2], _lit = new float[2];
        readonly BladeShot[] _behind = new BladeShot[2];
        readonly bool[] _behindSet = new bool[2];
        Part _part;
        float _t, _since, _speed = 1f, _slowFor, _stop, _line, _shake, _after, _drawn, _replayAt, _replayTo, _pour;
        int _note, _loser = -1, _chosen, _newFoe = -1, _seed;
        bool _stuck, _overButtons;
        // the first lesson
        bool _guardSeen, _cutSeen;
        float _guardAt = 99f, _cutAt = 99f, _guardHeld;

        const float WalkFrom = 4.2f, IntroSeconds = 2.7f, LostCutAt = 0.15f, LostSeconds = 2.9f;

        public BladeDuelMode(BladeGame game, int opponent, int people) : base(game)
        {
            _people = people;
            Opponent = Mathf.Clamp(opponent, 0, BladeRoster.Opponents.Length - 1);
            _who[0] = new BladeFigure(G.Kit, BladeLooks.You, G.transform);
            _who[1] = new BladeFigure(G.Kit, people == 2 ? BladeLooks.You2 : BladeLooks.Ladder[Opponent], G.transform);
            _seed = Random.Range(1, 100000);
            if (people == 2) BoxGraphics.SetSplit(true);
            Begin();
            if (!G.Progress.TaughtDuel && people == 1 && !BladeGame.Autoplay && !G.HeldForTests.HasValue) Go(Part.Teach);
        }

        void Begin()
        {
            Duel = new BladeDuel { Holds = true };
            Duel.OnEvent += On;
            for (int i = 0; i < _people; i++) Duel.Duellists[i].LungeSeconds = BladeRules.PersonLungeSeconds;
            Cpu = _people == 1 ? new BladeCpu(BladeRoster.Opponents[Opponent].Clone(), 1, _seed++) : null;
            for (int i = 0; i < 2; i++) _self[i] = new BladePerson(BladePerson.Styles["good"], i, _seed++);
            G.Hud.ClearRounds();
            _newFoe = -1;
            _chosen = 0;
            _line = 0f;
            Go(Part.Intro);
        }

        public override void Leave()
        {
            foreach (var f in _who) f.Destroy();
            if (_people == 2) BoxGraphics.SetSplit(false);
            AndroidMotionService.SetFocus(0);
            G.Sounds.Drums(0f, 0f);
        }

        void Go(Part part)
        {
            _part = part;
            _t = 0f;
            switch (part)
            {
                case Part.Teach:
                case Part.Intro:
                    _loser = -1;
                    _stuck = false;
                    _pour = 0f;
                    G.Stage.Light(Duel.Round - 1);
                    G.Fx.Clear();
                    _film.Clear();
                    for (int i = 0; i < 2; i++)
                    {
                        _who[i].Visible = true;
                        _who[i].Plant();
                        _act[i].Reset();
                        _behindSet[i] = false;
                        _hurt[i] = 0f;
                    }
                    _speed = 1f;
                    _slowFor = _stop = 0f;
                    if (part == Part.Intro)
                    {
                        G.Hud.Fade(0.25f);
                        G.Sounds.Drums(0.5f, 0f);
                        BladeSounds.Play("gong", 0.55f, Duel.Deciding ? 0.8f : 1f);
                    }
                    break;
                case Part.Fight:
                    G.Hud.Fade(0.22f);
                    G.Sounds.Drums(1f, 0f);
                    for (int i = 0; i < 2; i++) { _who[i].Plant(); foreach (var p in G.Players) p.Reader.Reset(); }
                    break;
                case Part.Replay:
                    G.Hud.Fade(0.25f);
                    G.Fx.Clear();
                    G.Sounds.Drums(0.35f, 0f);
                    _replayAt = Mathf.Max(_film.First, _drawn - 0.80f);
                    _replayTo = Mathf.Min(_film.Last, _drawn + 1.30f);
                    _note = 0;
                    break;
                case Part.Over:
                    Over();
                    break;
            }
        }

        // ---- the end of a match

        void Over()
        {
            G.Hud.Fade(0.3f);
            G.Fx.Clear();
            G.Sounds.Drums(0f, 0f);
            _overButtons = false;
            int w = Duel.Winner;
            for (int i = 0; i < 2; i++)
            {
                _who[i].Visible = i == w;
                _who[i].Plant();
                _act[i].Reset();
            }
            if (_people == 1 && w == 0)
            {
                int foe = Opponent;
                if (G.Progress.WonDuel(foe) && foe + 1 < BladeRoster.Opponents.Length) _newFoe = foe + 1;
                G.Save();
            }
            bool good = _people == 2 || w == 0;
            BladeSounds.Play(good ? "win" : "lose", 0.8f);
            if (good) { G.Stage.Stir(1, 0.8f); G.Fx.Shower(BladeStage.Crown(1), 60); }
        }

        // ---- what the duel says

        void On(DuelEvent e)
        {
            int me = e.Duellist, other = 1 - me;
            switch (e.Kind)
            {
                case DuelEventKind.Fight:
                    G.Hud.Word(BladeSheet.Fight, 0.85f);
                    BladeSounds.Play("go", 0.8f);
                    break;
                case DuelEventKind.Windup:
                    BladeSounds.Play("tell", 0.45f, 0.95f);
                    break;
                case DuelEventKind.Cut:
                    _lit[me] = 0.30f;
                    if (me < _people) _act[me].Whip(e.Way);
                    BladeSounds.Swish(e.Speed, _people == 2 || me == 0);
                    break;
                case DuelEventKind.Hit:
                {
                    var a = Duel.Duellists[me];
                    var b = Duel.Duellists[other];
                    var way = World(a, e.Way);
                    var at = _who[other].ChestAt + (_who[me].ChestAt - _who[other].ChestAt).normalized * 0.34f - way * 0.05f;
                    G.Fx.Hit(at, way, e.Class, e.Counter, Sparks(me));
                    _film.Notes.Add(new BladeFilm.Note { At = _drawn, Event = e, Where = at, Way = way });
                    float hard = e.Class == 3 ? 1f : e.Class == 2 ? 0.6f : 0.3f;
                    if (e.Counter) hard = Mathf.Min(1f, hard + 0.25f);
                    _act[other].Struck(new Vector2(-e.Way.x * 0.9f, -0.75f + Mathf.Min(0f, e.Way.y) * -0.9f), hard);
                    _who[other].Flash(0.20f + 0.18f * hard);
                    _hurt[other] = 0.35f + 0.35f * hard;
                    _stop = Mathf.Max(_stop, e.Class == 3 ? 0.085f : e.Class == 2 ? 0.05f : 0.025f);
                    bool mine = _people == 2 || other == 0;
                    G.Sounds.Hit(e.Class, e.Counter, _people == 1 && other == 0);
                    if (mine) { G.Hud.Shock(other, hard); _shake = Mathf.Max(_shake, 0.5f + hard * 0.6f); }
                    else _shake = Mathf.Max(_shake, 0.25f * hard);
                    break;
                }
                case DuelEventKind.Blocked:
                {
                    var blade = (_who[other].TipAt - _who[other].HiltAt).normalized;
                    var at = Vector3.Lerp((_who[other].HiltAt + _who[other].TipAt) * 0.5f, _who[me].ChestAt, 0.12f);
                    G.Fx.Block(at, blade);
                    _film.Notes.Add(new BladeFilm.Note { At = _drawn, Event = e, Where = at, Way = blade });
                    BladeSounds.Play("block", 0.9f, other == 0 ? 1.03f : 0.96f);
                    _act[me].Jolt(1.4f);
                    _act[other].Jolt(0.35f);
                    _stop = Mathf.Max(_stop, 0.045f);
                    _shake = Mathf.Max(_shake, 0.25f);
                    break;
                }
                case DuelEventKind.Clash:
                {
                    var at = (_who[0].HiltAt + _who[1].HiltAt) * 0.5f + Vector3.up * 0.25f;
                    G.Fx.Clash(at, World(Duel.Duellists[me], e.Way));
                    _film.Notes.Add(new BladeFilm.Note { At = _drawn, Event = e, Where = at, Way = World(Duel.Duellists[me], e.Way) });
                    BladeSounds.Play("clash", 1f);
                    _act[0].Jolt(1.2f);
                    _act[1].Jolt(1.2f);
                    _stop = Mathf.Max(_stop, 0.07f);
                    _shake = Mathf.Max(_shake, 0.5f);
                    break;
                }
                case DuelEventKind.Cornered:
                    BladeSounds.Play("edge", _people == 2 || me == 0 ? 0.7f : 0.4f);
                    G.Stage.Stir(me, 0.35f);
                    G.Fx.Shower(BladeStage.Crown(me), 8);
                    break;
                case DuelEventKind.Against:
                {
                    // thrown against the trunk: the blossom comes down
                    float hard = Mathf.Clamp01(e.Speed / 9f);
                    BladeSounds.Play("trunk", 0.5f + 0.4f * hard);
                    G.Stage.Stir(me, 0.5f + 0.5f * hard);
                    G.Fx.Shower(BladeStage.Crown(me), 14 + Mathf.RoundToInt(20f * hard));
                    _shake = Mathf.Max(_shake, _people == 2 || me == 0 ? 0.6f : 0.35f);
                    break;
                }
                case DuelEventKind.Disarmed:
                {
                    _loser = me;
                    _drawn = _filmClock;
                    _speed = 0.24f;
                    _slowFor = 0.42f;
                    var d = Duel.Duellists[me];
                    // it comes down before them, on the side one sees it from
                    var to = new Vector3(0.62f, 0f, (me == 0 ? -1f : 1f) * (d.Back - 1.25f));
                    var hand = _who[me].Of(BladeFigure.Bone.Sword);
                    _act[me].Loses(hand.position, hand.rotation, to);
                    G.Fx.Glint(hand.position, 0.8f, Color.white);
                    BladeSounds.Play("clash", 1f, 0.85f);
                    BladeSounds.Play("fly", 0.8f);
                    G.Stage.Stir(me, d.Cornered ? 1f : 0.2f);
                    _pour = d.Cornered ? 1.5f : 0f;
                    break;
                }
                case DuelEventKind.LastHit:
                    BladeSounds.Play("gong", 0.7f, 1.12f);
                    G.Hud.Word(BladeSheet.LastHit, 1.7f, 0.1f);
                    break;
                case DuelEventKind.TimeUp:
                    BladeSounds.Play("gong", 0.7f);
                    break;
            }
        }

        static Vector3 World(Duellist d, Vector2 way)
        {
            var r = BladeActor.World(d.Right);
            return (r * way.x + Vector3.up * way.y).normalized;
        }

        Color Sparks(int hitter) => _people == 2 ? (hitter == 0 ? BladeFx.Yours : new Color(1f, 0.55f, 0.45f)) : hitter == 0 ? BladeFx.Yours : BladeFx.Theirs;

        // ---- every frame

        float _filmClock;

        public override void Step(float dt)
        {
            _t += dt;
            _since += dt;
            _guardAt += dt;
            _cutAt += dt;
            _shake = Mathf.Max(0f, _shake - dt * 3.4f);
            Waiting = false;
            bool skip = _t > 0.4f && Skips();
            switch (_part)
            {
                case Part.Teach: Teach(dt, skip); break;
                case Part.Intro: Intro(dt, skip); break;
                case Part.Fight:
                case Part.Lost: Fight(dt, skip); break;
                case Part.Replay: Replay(dt, skip); break;
                case Part.Over: After(dt); break;
            }
        }

        /// <summary>OK, or a cut by whoever plays: on with it.</summary>
        bool Skips()
        {
            if (RemoteInput.Confirm) return true;
            foreach (var p in G.Players) foreach (var c in p.Cuts) if (p.Index < _people && c.Cut.Speed >= BladeRules.MediumFrom) return true;
            return false;
        }

        // the first time: hold it, swing it
        void Teach(float dt, bool skip)
        {
            var p = G.Players[0];
            Waiting = p.Source == "camera" && p.Away;
            for (int i = 0; i < 2; i++) { var d = Duel.Duellists[i]; if (!d.Input.Guard) d.Input = default; }
            // it only plays at duelling: nothing counts
            var me = Duel.Duellists[0];
            me.Input = p.Input;
            if (!Waiting)
            {
                if (p.Input.Guard) _guardHeld += dt; else _guardHeld = Mathf.Max(0f, _guardHeld - dt);
                if (_guardHeld > 0.35f && !_guardSeen) { _guardSeen = true; _guardAt = 0f; BladeSounds.Play("point", 0.7f); }
                if (p.Cuts.Count > 0 && !(p.Source == "keys" && RemoteInput.Confirm))
                {
                    _lit[0] = 0.3f;
                    BladeSounds.Swish(p.Cuts[0].Cut.Speed, true);
                    if (!_cutSeen && _t > 0.8f) { _cutSeen = true; _cutAt = 0f; BladeSounds.Play("point", 0.7f); }
                }
            }
            bool done = _guardSeen && _cutSeen && _guardAt > 1.1f && _cutAt > 1.1f;
            PoseBoth(dt, dt);
            Look(0, dt);
            G.Fx.Step(dt, G.View);
            if (!done && !(RemoteInput.Confirm && _t > 0.4f)) return;
            G.Progress.TaughtDuel = true;
            G.Save();
            Begin();
        }

        void Intro(float dt, bool skip)
        {
            float walk = Mathf.Clamp01((_t - 0.15f) / (IntroSeconds - 0.75f));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, z = Mathf.Lerp(WalkFrom, BladeRules.StartOffset, walk);
                var at = new Vector3(0f, 0f, side * z);
                float yaw = side < 0f ? 0f : 180f;
                var pose = walk < 1f ? _act[i].Walk(at, yaw, dt) : _act[i].Proud(at, yaw, dt);
                _who[i].Set(pose, dt);
                _who[i].Feel(FolkFace.Look);
                Tread(i, 0.3f);
            }
            foreach (var a in _act) a.Aside = true;
            BladeShots.WalkIn(Mathf.Clamp01(_t / IntroSeconds)).Use(G.View);
            Swords(dt, dt);
            G.Fx.Step(dt, G.View);
            if (_t >= IntroSeconds || skip) Go(Part.Fight);
        }

        void Fight(float real, bool skip)
        {
            _slowFor -= real;
            if (_slowFor <= 0f) _speed = Mathf.MoveTowards(_speed, 1f, real * 5f);
            float dt = real * _speed;
            if (_stop > 0f) { _stop -= real; dt = 0f; }

            bool ready = Duel.Phase == DuelPhase.Ready;
            bool on = Duel.Phase == DuelPhase.Fighting && _loser < 0;
            for (int i = 0; i < 2; i++) Person(i, dt);
            if (on || ready)
                for (int i = 0; i < _people; i++) Waiting |= !BladeGame.Autoplay && G.Players[i].Source == "camera" && G.Players[i].Away;
            if (Waiting) dt = 0f;
            if (dt > 0f)
            {
                Cpu?.Think(Duel, dt);
                Duel.Step(dt);
                _filmClock += dt;
            }
            if (ready && !Waiting && _t > 0.12f && _t - real <= 0.12f) { G.Hud.Word(BladeSheet.Ready, 1.1f); BladeSounds.Play("ready", 0.6f); }

            PoseBoth(dt, real);
            if (_loser >= 0 && Duel.Duellists[_loser].Clock >= LostCutAt) Lost(real);
            else for (int i = 0; i < _people; i++) Look(i, real);
            if (_pour > 0f)
            {
                _pour -= dt;
                if (Random.value < dt * 34f) G.Fx.Shower(BladeStage.Crown(_loser), 2);
            }
            Swords(dt, real);
            G.Fx.Step(_stop > 0f ? real * 0.15f : Waiting ? 0f : dt, G.View);
            if (!Waiting && dt > 0f) _film.Keep(_filmClock, _who[0], _who[1]);

            _line = Mathf.MoveTowards(_line, _part == Part.Fight && !Waiting ? 1f : 0f, real * 3f);
            float close = Duel.LastHit ? 1f : 0f;
            foreach (var d in Duel.Duellists)
            {
                close = Mathf.Max(close, Mathf.InverseLerp(2.6f, BladeRules.BackAt - BladeRules.Corner * 0.5f, d.Back));
                // somebody stands at their tree: it goes on shedding a little
                if (d.Cornered && dt > 0f && Random.value < dt * 2.6f) G.Fx.Shower(BladeStage.Crown(d.Index), 1);
            }
            if (Duel.Deciding) close = Mathf.Max(close, 0.5f);
            G.Sounds.Drums(Waiting ? 0.15f : _loser >= 0 ? 0f : 1f, close);
            Focus();

            if (_loser >= 0)
            {
                float since = Duel.Duellists[_loser].Clock;
                if (since > LostSeconds || skip && _stuck && since > BladeRules.DisarmSeconds + 0.1f) Go(Part.Replay);
            }
            else if (Duel.Phase is DuelPhase.RoundOver or DuelPhase.Over)
            {
                // the time was up: whoever gained ground has it
                _after += real;
                if (_part == Part.Fight) { _part = Part.Lost; G.Hud.Fade(0.2f); }
                BladeShots.WalkIn(1f).Use(G.View);
                if (_after > 2.6f) Next();
            }
            else _after = 0f;
        }

        void Next()
        {
            _after = 0f;
            if (Duel.Phase == DuelPhase.Over) { Go(Part.Over); return; }
            Duel.GoOn();
            Go(Part.Intro);
        }

        /// <summary>Tests: a round to each, on to the third.</summary>
        public void ToTheThird()
        {
            while (Duel.Round < 3)
            {
                while (Duel.Phase != DuelPhase.Fighting) Duel.Step(0.1f);
                foreach (var d in Duel.Duellists) d.Position = new Vector2(0f, (d.Index == 0 ? -1f : 1f) * BladeRules.HoverGap * 0.5f + (Duel.Round == 1 ? 1f : -1f));
                Duel.SkipTo(0.01f);
                while (Duel.Phase != DuelPhase.RoundOver) Duel.Step(0.05f);
                Duel.GoOn();
            }
            G.Hud.NoWord();
            Go(Part.Intro);
        }

        /// <summary>What person <paramref name="i"/> does goes into the duel.</summary>
        void Person(int i, float dt)
        {
            if (i >= _people) return;
            var d = Duel.Duellists[i];
            if (i == 0 && G.HeldForTests.HasValue) { d.Input = G.HeldForTests.Value; return; }
            if (BladeGame.Autoplay) { if (dt > 0f) _self[i].Think(Duel, dt); return; }
            var p = G.Players[i];
            foreach (var c in p.Cuts)
            {
                _act[i].Whip(c.Cut.Way);   // (seen at once, whatever comes of it)
                bool started = Duel.Want(i, c.Cut);
                if (p.Source == "camera")
                    Debug.Log($"[Blade] P{i + 1} cut {(c.Hand < 0 ? "L" : c.Hand > 0 ? "R" : "both")} way {c.Cut.Angle:0} speed {c.Cut.Speed:0.0}{(c.Cut.Reaches ? "" : " (past)")}{(started ? "" : " (waits)")}");
            }
            if (p.Current.HasValue) { Duel.Refine(i, p.Current.Value.Cut); _act[i].WhipOn(p.Current.Value.Cut.Way); }
            d.Input = p.Input;
        }

        /// <summary>Two people: the pose AI looks more often at whoever is being cut at (their guard decides).</summary>
        void Focus()
        {
            if (_people != 2) return;
            int who = Duel.Duellists[0].Cutting ? 1 : Duel.Duellists[1].Cutting ? 0 : -1;
            var body = who >= 0 ? G.Slots[who].Body : null;
            AndroidMotionService.SetFocus(body != null ? body.ServiceTrack : 0, 0.6f);
        }

        void PoseBoth(float dt, float real)
        {
            foreach (var a in _act) a.Aside = _part != Part.Fight && _part != Part.Teach;
            for (int i = 0; i < 2; i++)
            {
                var d = Duel.Duellists[i];
                SwordPose? held = i < _people && !BladeGame.Autoplay && !(i == 0 && G.HeldForTests.HasValue) ? G.Players[i].Held : null;
                bool lost = d.Stance == Stance.Disarmed, over = _loser >= 0 && !lost && Duel.Duellists[_loser].Clock > 0.7f || _loser < 0 && Duel.Phase is DuelPhase.RoundOver or DuelPhase.Over;
                bool won = over && (_loser >= 0 ? _loser != i : Duel.Results.Count > 0 && Duel.Results[^1] == i);
                float yaw = Mathf.Atan2(d.Facing.x, d.Facing.y) * Mathf.Rad2Deg;
                var pose = won ? _act[i].Cheer(BladeActor.World(d.Position), yaw, dt, _loser >= 0 ? Duel.Duellists[_loser].Clock - 0.7f : _after) : over && !lost ? _act[i].Sad(BladeActor.World(d.Position), yaw, dt) : _act[i].Duel(d, lost ? null : held, dt);
                _who[i].Set(pose, dt);
                if (lost && d.Clock > BladeActor.FlySeconds && !_stuck)
                {
                    _stuck = true;
                    BladeSounds.Play("stick", 1f);
                    var foot = pose.SwordAt; foot.y = 0f;
                    G.Fx.Turf(foot, 1f);
                    _shake = Mathf.Max(_shake, 0.4f);
                }
                _hurt[i] -= real;
                _who[i].Feel(lost || _hurt[i] > 0f || d.Stance == Stance.Recoil && d.Clock < 0.5f ? FolkFace.Hurt : won || d.Stance == Stance.Windup && d.Clock > d.Length * 0.5f ? FolkFace.Glad : FolkFace.Look);
                Tread(i, 0.22f);
            }
        }

        void Tread(int i, float volume)
        {
            var f = _who[i];
            if (f.Tread < 0.25f || !f.Visible) return;
            BladeSounds.Play("step", volume * f.Tread, i == 0 ? 1f : 0.94f);
            if (f.Tread > 0.5f) G.Fx.Turf(f.TreadAt, 0.35f * f.Tread);
        }

        void Swords(float dt, float real)
        {
            for (int i = 0; i < 2; i++)
            {
                _lit[i] -= dt;
                float show = !_who[i].Visible ? 0f : i == _loser ? 0.6f : _lit[i] > 0f ? 1f : i < _people && G.Players[i].Held.HasValue && !BladeGame.Autoplay ? 0.35f : 0f;
                G.Fx.Sword(i, _who[i].HiltAt, _who[i].TipAt, _who[i].Look.Team, show, dt);
            }
        }

        // ---- the pictures

        /// <summary>Over a duellist's shoulder, following it softly.</summary>
        void Look(int i, float dt)
        {
            var d = Duel.Duellists[i];
            var to = BladeShots.Behind(BladeActor.World(d.Position), BladeActor.World(d.Facing), d.Back, Duel.Gap, Split);
            _behind[i] = _behindSet[i] ? BladeShot.Lerp(_behind[i], to, Smooth(7f, dt)) : to;
            _behindSet[i] = true;
            var s = _behind[i];
            if (_shake > 0f)
            {
                float k = _shake * _shake * 0.055f, c = Time.unscaledTime * 43f;
                var j = new Vector3(Mathf.Sin(c), Mathf.Cos(c * 1.31f), 0f) * k;
                s.Eye += j;
                s.Look += j * 0.4f;
            }
            s.Use(G.Half(i));
        }

        /// <summary>Beside whoever has lost their sword.</summary>
        void Lost(float real)
        {
            if (_part == Part.Fight)
            {
                _part = Part.Lost;
                G.Hud.Fade(0.12f);
                G.Hud.NoWord();
            }
            var d = Duel.Duellists[_loser];
            var shot = BladeShots.Lost(_loser, d.Back, d.Clock);
            if (_shake > 0f) shot.Look += Vector3.up * (Mathf.Sin(Time.unscaledTime * 50f) * _shake * _shake * 0.06f);
            shot.Use(G.View);
        }

        void Replay(float dt, bool skip)
        {
            // slowly round the blow itself
            float near = Mathf.Clamp01(1f - Mathf.Abs(_replayAt - _drawn - 0.10f) / 0.34f), go = dt * Mathf.Lerp(0.85f, 0.26f, near);
            _replayAt += go;
            _film.Show(_replayAt, _who[0], _who[1]);
            while (_note < _film.Notes.Count && _film.Notes[_note].At <= _replayAt)
            {
                var n = _film.Notes[_note++];
                if (n.At < _replayAt - 0.2f) continue;
                if (n.Event.Kind == DuelEventKind.Hit) { G.Fx.Hit(n.Where, n.Way, n.Event.Class, n.Event.Counter, Sparks(n.Event.Duellist)); BladeSounds.Play("hit_heavy", 0.45f, 0.72f); if (Mathf.Abs(n.At - _drawn) < 0.05f && Duel.Duellists[_loser].Cornered) { G.Stage.Stir(_loser, 1f); _pour = 0.9f; } }
                else if (n.Event.Kind == DuelEventKind.Blocked) { G.Fx.Block(n.Where, n.Way); BladeSounds.Play("block", 0.4f, 0.75f); }
                else G.Fx.Clash(n.Where, n.Way);
            }
            if (_pour > 0f && _replayAt > _drawn) { _pour -= go; if (Random.value < go * 60f) G.Fx.Shower(BladeStage.Crown(_loser), 2); }
            BladeShots.Replay(_loser, Duel.Duellists[_loser].Back, Mathf.Clamp01(_t / 3.6f)).Use(G.View);
            for (int i = 0; i < 2; i++) G.Fx.Sword(i, _who[i].HiltAt, _who[i].TipAt, _who[i].Look.Team, 0.9f, go);
            G.Fx.Step(go, G.View);
            if (_replayAt >= _replayTo || skip) Next();
        }

        void After(float dt)
        {
            int w = Duel.Winner;
            _who[w].Set(_act[w].Cheer(BladeShots.WinnerAt, 180f, dt, _t), dt);
            _act[w].Aside = false;
            _who[w].Feel(FolkFace.Glad);
            BladeShots.Winner(BladeShots.WinnerAt, Vector3.back, _t).Use(G.View);
            if (Random.value < dt * (_people == 2 || w == 0 ? 9f : 2f)) G.Fx.Shower(BladeStage.Crown(1), 1);
            Swords(dt, dt);
            G.Fx.Step(dt, G.View);
            if (BladeGame.Autoplay && _t > 6f) { if (_people == 1 && w == 0) G.Open(BladeModeKind.Duel, (Opponent + 1) % BladeRoster.Opponents.Length); else Begin(); return; }
            if (_t < 1.7f) return;
            _overButtons = true;
            if (RemoteInput.Left || RemoteInput.Right) { _chosen = 1 - _chosen; BladeSounds.Play("pick", 0.5f); }
            bool go = RemoteInput.Confirm;
            for (int k = 0; k < _people; k++)
                foreach (var c in G.Players[k].Cuts)
                {
                    if (G.Players[k].Source != "camera" || c.Cut.Speed < BladeRules.MediumFrom || _t < 2.4f) continue;
                    if (Mathf.Abs(c.Cut.Way.x) > 0.8f) { _chosen = c.Cut.Way.x > 0f ? 1 : 0; BladeSounds.Play("pick", 0.5f); }
                    else if (c.Cut.Way.y < -0.75f) go = true;
                }
            if (!go) return;
            BladeSounds.Play("choose", 0.7f);
            if (_chosen == 1) { G.Open(BladeModeKind.Menu); return; }
            if (NextFoe >= 0) G.Open(BladeModeKind.Duel, NextFoe); else Begin();
        }

        /// <summary>After a win, the next one up the ladder (−1: the same again).</summary>
        int NextFoe => _people == 1 && Duel.Winner == 0 && Opponent + 1 < BladeRoster.Opponents.Length ? Opponent + 1 : -1;

        // ---- the screen

        public override void Draw(BladeHud hud)
        {
            float w = hud.W;
            var face1 = _people == 2 ? BladeSheet.FaceYou2 : BladeSheet.Faces[Opponent];
            if (Split)
            {
                hud.Fill(new Rect(w * 0.5f - 3f, 0f, 6f, 1080f), BladeHud.Cream);
                hud.Struck(0, new Rect(0f, 0f, w * 0.5f, 1080f));
                hud.Struck(1, new Rect(w * 0.5f, 0f, w * 0.5f, 1080f));
            }
            else if (_part == Part.Fight) hud.Struck(0, new Rect(0f, 0f, w, 1080f));
            switch (_part)
            {
                case Part.Teach:
                    if (Waiting) hud.StepIn(w * 0.5f, 1f); else hud.Teach(_t, _guardSeen, _cutSeen, _guardAt, _cutAt);
                    return;
                case Part.Intro:
                    hud.Meet(_people == 2 ? BladeSheet.P1.Now : BladeSheet.You.Now, _people == 2 ? BladeSheet.P2.Now : BladeSheet.Names[Opponent], BladeSheet.Rounds[Mathf.Clamp(Duel.Round - 1, 0, 2)].Now, Duel, _t - 0.3f, IntroSeconds - 0.1f - _t);
                    break;
                case Part.Fight:
                    hud.Way(BladeSheet.FaceYou, face1, Duel, _line);
                    if (Duel.Phase == DuelPhase.Fighting && _loser < 0 && !Duel.LastHit) hud.Seconds(Duel.Clock);
                    hud.BigWord();
                    if (Waiting)
                        for (int i = 0; i < _people; i++)
                            if (G.Players[i].Source == "camera" && G.Players[i].Away) hud.StepIn(_people == 1 ? w * 0.5f : w * (0.25f + 0.5f * i), 1f);
                    break;
                case Part.Lost:
                    if (Duel.Results.Count > 0) hud.Rounds(Duel, 1f);
                    break;
                case Part.Replay:
                    hud.ReplayTag(_t);
                    break;
                case Part.Over:
                {
                    int win = Duel.Winner;
                    hud.Over((_people == 2 ? BladeSheet.Wins : win == 0 ? BladeSheet.Won : BladeSheet.Lost).Now, _t - 0.35f, NextFoe >= 0 ? BladeSheet.Next.Now : BladeSheet.Again.Now, BladeSheet.Menu.Now, _chosen, _overButtons ? Mathf.Clamp01((_t - 1.7f) * 3f) : 0f, _newFoe);
                    break;
                }
            }
        }

        public string Details()
        {
            var me = Duel.Duellists[0];
            var cpu = Duel.Duellists[1];
            return $"{_part} round {Duel.Round} {Duel.Phase} {Duel.Clock:0.0}\nyou: {me.Stance} back {me.Back:0.00} m guard {me.GuardAngle:0}\nthem: {cpu.Stance} back {cpu.Back:0.00} m guard {cpu.GuardAngle:0}  gap {Duel.Gap:0.00}";
        }
    }
}
