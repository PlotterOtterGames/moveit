using UnityEngine;

namespace MoveIt.Games.Blade
{
    /// <summary>
    /// Prerja: cutting by the arrow in the field (<see cref="BladeSlice"/>). The judge throws the same thing to both, holds
    /// up a flag for whoever was first; you against the ladder, or two side by side, both on one screen (Wii's).
    /// </summary>
    public sealed class BladeCutMode : BladeMode
    {
        enum Part { Intro, Play, Over }

        public BladeSlice Slice { get; private set; }
        public int Opponent { get; private set; }
        public string PartNow => _part.ToString();
        public override int People => _people;

        readonly int _people;
        readonly BladeFigure[] _who = new BladeFigure[2];
        readonly BladeActor[] _act = { new BladeActor(), new BladeActor() };
        readonly Duellist[] _d = { new Duellist(0), new Duellist(1) };
        readonly BladeFigure _judge;
        readonly BladeActor _judging = new BladeActor();
        readonly BladeThingView[] _thing = new BladeThingView[2];
        readonly Transform[] _blocks = new Transform[2];
        readonly float[] _pointAt = { 99f, 99f }, _wrongAt = { 99f, 99f }, _tickAt = { 99f, 99f }, _lit = new float[2];
        readonly int[] _ticked = new int[2];
        /// <summary>A swing each being looked at, for how long.</summary>
        readonly SeenCut?[] _seen = new SeenCut?[2];
        readonly float[] _seenAt = new float[2];
        Part _part;
        float _t, _arrowAt = 99f, _shake, _stop, _names;
        int _chosen, _newFoe = -1, _seed, _flag = -1;
        bool _buttons, _lesson;

        /// <summary>The two stand outside, their stumps further in: from behind, neither hides what it cuts.</summary>
        const float Out = 1.42f, BlockOut = 0.74f, BlockZ = 1.12f, BlockTop = 0.42f, Inward = 30f;
        static readonly Vector3 JudgeAt = new Vector3(0f, 0f, 2.5f);

        public BladeCutMode(BladeGame game, int opponent, int people) : base(game)
        {
            _people = people;
            Opponent = Mathf.Clamp(opponent, 0, BladeRoster.Opponents.Length - 1);
            G.Stage.Light(1);
            _who[0] = new BladeFigure(G.Kit, BladeLooks.You, G.transform);
            _who[1] = new BladeFigure(G.Kit, (people == 2 ? BladeLooks.You2 : BladeLooks.Ladder[Opponent]), G.transform);
            _judge = new BladeFigure(G.Kit, BladeLooks.Judge, G.transform);
            for (int i = 0; i < 2; i++)
            {
                _thing[i] = new BladeThingView(G.Kit, G.transform);
                _blocks[i] = G.Kit.Put(G.Kit.field, "Stump", G.transform, G.Kit.far);
                _blocks[i].localPosition = new Vector3(Side(i) * BlockOut, 0f, BlockZ);
            }
            _seed = Random.Range(1, 100000);
            _lesson = !G.Progress.TaughtCut;
            Begin();
        }

        static float Side(int i) => i == 0 ? -1f : 1f;

        void Begin()
        {
            var foe = BladeRoster.Opponents[Opponent];
            Slice = new BladeSlice(_people == 2 ? null : foe, BladeLooks.Things.Length, _seed++, slants: _people == 2 || Opponent >= 1);
            Slice.OnEvent += On;
            _part = Part.Intro;
            _t = 0f;
            _flag = -1;
            _newFoe = -1;
            _chosen = 0;
            _buttons = false;
            _judge.Visible = true;
            foreach (var b in _blocks) b.gameObject.SetActive(true);
            for (int i = 0; i < 2; i++)
            {
                _d[i].Enter(Stance.Ready);
                _d[i].Position = new Vector2(Side(i) * Out, 0f);
                _d[i].Facing = Facing(i);
                _who[i].Visible = true;
                _who[i].Plant();
                _act[i].Reset();
                _thing[i].Hide();
                _pointAt[i] = _wrongAt[i] = _tickAt[i] = 99f;
            }
            _arrowAt = 99f;
            G.Sounds.Drums(0.7f, 0f);
            BladeSounds.Play("gong", 0.5f);
            G.Hud.Word(BladeSheet.Ready, 1.1f, 0.5f);
        }

        public override void Leave()
        {
            foreach (var f in _who) f.Destroy();
            _judge.Destroy();
            foreach (var t in _thing) t.Destroy();
            foreach (var b in _blocks) Object.Destroy(b.gameObject);
            G.Sounds.Drums(0f, 0f);
        }

        Vector3 Foot(int i) => new Vector3(Side(i) * BlockOut, BlockTop, BlockZ);
        static Vector2 Facing(int i) => new Vector2(-Side(i) * Mathf.Sin(Inward * Mathf.Deg2Rad), Mathf.Cos(Inward * Mathf.Deg2Rad));

        void On(SliceEvent e)
        {
            switch (e.Kind)
            {
                case SliceEventKind.Comes:
                    for (int i = 0; i < 2; i++) _thing[i].Show(BladeLooks.Things[e.Thing]);
                    _flag = -1;
                    _arrowAt = 99f;
                    BladeSounds.Play("swish", 0.3f, 0.7f);
                    break;
                case SliceEventKind.Lands:
                    BladeSounds.Play("land", 0.7f);
                    for (int i = 0; i < 2; i++) G.Fx.Turf(Foot(i), 0.25f);
                    break;
                case SliceEventKind.Arrow:
                    _arrowAt = 0f;
                    BladeSounds.Play("arrow", 0.8f);
                    if (_people == 1)
                    {
                        _d[1].Cut = Cut.Of(Slice.CpuWay, 14f);
                        _d[1].Enter(Stance.Windup, Mathf.Max(0.1f, Slice.CpuAt));
                    }
                    break;
                case SliceEventKind.Point:
                {
                    int s = e.Side;
                    _pointAt[s] = 0f;
                    _flag = s;
                    _stop = 0.06f;
                    _shake = 0.45f;
                    var way = new Vector3(e.Way.x, e.Way.y, 0f).normalized;
                    var look = BladeLooks.Things[e.Thing];
                    G.Fx.Slice(_thing[s].Middle, way, _thing[s].Size, look.Drops);
                    _thing[s].Cut(way, new Vector3(Side(s) * 0.5f, 1.7f, -2.5f), 0.04f);
                    Swing(s, e.Way);
                    BladeSounds.Play("slice", 1f);
                    BladeSounds.Play("point", 0.6f, s == 0 ? 1f : 0.89f);
                    break;
                }
                case SliceEventKind.Wrong:
                case SliceEventKind.Early:
                    _wrongAt[e.Side] = 0f;
                    _ticked[e.Side] = Mathf.CeilToInt(Slice.Caution[e.Side]);
                    BladeSounds.Play("wrong", 0.8f);
                    _d[e.Side].Enter(Stance.Recoil, 1f);
                    G.Fx.Block(_thing[e.Side].Middle, Vector3.right);
                    break;
                case SliceEventKind.MatchPoint:
                    BladeSounds.Play("edge", 0.5f);
                    break;
            }
        }

        void Swing(int i, Vector2 way)
        {
            _d[i].Cut = Cut.Of(way, 16f);
            _d[i].Enter(Stance.Cutting, BladeRules.LungeSeconds);
            _lit[i] = 0.3f;
            BladeSounds.Swish(15f, i == 0 || _people == 2);
        }

        public override void Step(float dt)
        {
            _t += dt;
            _names = Mathf.MoveTowards(_names, _part == Part.Over ? 0f : 1f, dt * 2.5f);
            _shake = Mathf.Max(0f, _shake - dt * 3f);
            Waiting = false;
            for (int i = 0; i < 2; i++) { _pointAt[i] += dt; _wrongAt[i] += dt; _tickAt[i] += dt; _lit[i] -= dt; }
            _arrowAt += dt;
            if (_part == Part.Over) { After(dt); return; }

            for (int i = 0; i < _people; i++) Waiting |= !BladeGame.Autoplay && G.Players[i].Source == "camera" && G.Players[i].Away;
            float go = Waiting ? 0f : dt;
            if (_stop > 0f) { _stop -= dt; go = 0f; }
            if (_part == Part.Intro)
            {
                float intro = _lesson && !BladeGame.Autoplay ? 5.5f : 1.7f;
                if (Waiting) _t = Mathf.Min(_t, 0.3f);
                if (_t > intro || _t > 0.8f && RemoteInput.Confirm) { _part = Part.Play; _t = 0f; _lesson = false; if (!G.Progress.TaughtCut) { G.Progress.TaughtCut = true; G.Save(); } for (int i = 0; i < 2; i++) _thing[i].Show(BladeLooks.Things[Slice.Thing]); }
            }
            else
            {
                Cuts();
                if (go > 0f) Slice.Step(go);
                for (int i = 0; i < 2; i++)
                {
                    int left = Mathf.CeilToInt(Slice.Caution[i]);
                    if (left < _ticked[i]) { _ticked[i] = left; BladeSounds.Play("tick", 0.5f, left == 0 ? 1.4f : 1f); }
                }
                if (Slice.Phase == SlicePhase.Over && _t > 0f && _pointAt[Slice.Winner] > 1.9f) { Over(); return; }
            }
            Things(go);
            Pose(go, dt);
            G.Sounds.Drums(Waiting ? 0.15f : 0.8f, Mathf.Max(Slice.Points[0], Slice.Points[1]) >= BladeSlice.To - 1 ? 1f : Mathf.InverseLerp(3f, 9f, Slice.Points[0] + Slice.Points[1]) * 0.4f);
            View();
            G.Fx.Step(go, G.View);
        }

        void Cuts()
        {
            if (BladeGame.Autoplay)
            {
                // it plays itself: quick, and wrong now and then
                for (int i = 0; i < _people; i++)
                    if (Slice.Phase == SlicePhase.Shown && Slice.Clock > 0.95f + 0.4f * Mathf.PerlinNoise(Slice.Points[0] * 3.7f + i * 9f, Slice.Points[1] * 2.3f) && Slice.Caution[i] <= 0f)
                    {
                        bool wrong = Mathf.PerlinNoise(Slice.Points[0] * 5.1f, Slice.Points[1] * 7.7f + i) > 0.72f;
                        Slice.Cut(i, wrong ? new Vector2(Slice.Way.y, -Slice.Way.x) : Slice.Way);
                    }
                return;
            }
            for (int i = 0; i < _people; i++)
            {
                var p = G.Players[i];
                foreach (var c in p.Cuts) { _seen[i] = c; _seenAt[i] = 0f; _act[i].Whip(c.Cut.Way); BladeSounds.Swish(c.Cut.Speed, true); }
                if (p.Current.HasValue) _act[i].WhipOn(p.Current.Value.Cut.Way);
                if (_seen[i] is SeenCut s)
                {
                    // the arrow's way is a point at once; any other is only wrong when the swing is through (its way is surer then)
                    if (p.Current.HasValue) _seen[i] = s = p.Current.Value;
                    _seenAt[i] += Time.deltaTime;
                    if (!Slice.Fits(s.Cut.Way) && p.Current.HasValue && _seenAt[i] < 0.2f) continue;
                    _seen[i] = null;
                    float before = Slice.Clock;
                    bool point = Slice.Cut(i, s.Cut.Way, s.Cut.Speed >= BladeRules.MediumFrom);
                    if (!point && !p.Held.HasValue) { _d[i].Cut = s.Cut; if (_d[i].Stance != Stance.Recoil) _d[i].Enter(Stance.Cutting, BladeRules.LungeSeconds); }
                    if (p.Source == "camera")
                        Debug.Log($"[Blade] P{i + 1} slice way {s.Cut.Angle:0} speed {s.Cut.Speed:0.0} against {Mathf.Atan2(Slice.Way.y, Slice.Way.x) * Mathf.Rad2Deg:0} {(point ? $"POINT after {before:0.00} s" : Slice.Phase.ToString())}");
                }
            }
        }

        void Things(float dt)
        {
            float coming = Slice.Phase == SlicePhase.Coming ? Slice.Clock / BladeSlice.ComeSeconds : 1f;
            for (int i = 0; i < 2; i++)
            {
                var t = _thing[i];
                if (_part == Part.Intro) { t.Hide(); continue; }
                var turn = Quaternion.Euler(0f, 24f * Side(i), 0f);
                if (coming < 1f)
                {
                    // thrown by the judge, over in an arc
                    var from = JudgeAt + new Vector3(Side(i) * 0.28f, 1.05f, -0.15f);
                    var at = Vector3.Lerp(from, Foot(i), coming) + Vector3.up * (1.15f * 4f * coming * (1f - coming));
                    t.Place(at, turn * Quaternion.Euler(-360f * (1f - coming), 0f, 0f));
                }
                else
                {
                    float s = Slice.Phase == SlicePhase.Waiting ? Slice.Clock : 9f;
                    t.Place(Foot(i), turn, 0.26f * Mathf.Exp(-s * 9f) * Mathf.Cos(s * 24f));
                }
                t.Step(dt);
            }
        }

        void Pose(float dt, float real)
        {
            for (int i = 0; i < 2; i++)
            {
                var d = _d[i];
                d.Clock += dt;
                if (d.Stance == Stance.Cutting && d.Clock > 0.42f || d.Stance == Stance.Recoil && d.Clock > 0.7f) d.Enter(Stance.Ready);
                if (d.Stance == Stance.Windup && Slice.Phase != SlicePhase.Shown) d.Enter(Stance.Ready);
                float ahead = d.Stance == Stance.Cutting ? 0.22f * Mathf.Sin(Mathf.Clamp01(d.Clock / 0.42f) * Mathf.PI) : 0f;
                d.Position = new Vector2(Side(i) * Out, 0f) + d.Facing * ahead;
                bool person = i < _people && !BladeGame.Autoplay;
                SwordPose? held = person ? G.Players[i].Held : null;
                bool off = Slice.Caution[i] > 0f && _wrongAt[i] > 0.7f;
                bool won = _flag == i && _pointAt[i] > 0.45f;
                FolkPose pose;
                if (off) pose = _act[i].Sad(BladeActor.World(d.Position), -Side(i) * Inward, dt);
                else if (won && !held.HasValue) pose = _act[i].Cheer(BladeActor.World(d.Position), -Side(i) * Inward, dt, _pointAt[i]);
                else pose = _act[i].Duel(d, held, dt);
                _who[i].Set(pose, dt);
                _who[i].Feel(off || _wrongAt[i] < 0.7f ? FolkFace.Hurt : won ? FolkFace.Glad : FolkFace.Look);
                float show = _lit[i] > 0f ? 1f : held.HasValue ? 0.35f : 0f;
                G.Fx.Sword(i, _who[i].HiltAt, _who[i].TipAt, _who[i].Look.Team, show, dt);
            }
            Judge(dt);
        }

        /// <summary>The judge: throws, waits, points an arm up for whoever was first.</summary>
        void Judge(float dt)
        {
            var p = FolkPose.Standing(JudgeAt, 180f);
            // (they face you: their right hand is on your left)
            bool throws = _part == Part.Play && Slice.Phase == SlicePhase.Coming;
            float c = Slice.Clock / BladeSlice.ComeSeconds;
            p.HandR = new Vector3(0.20f, 0.56f, 0.04f);
            p.HandL = new Vector3(-0.20f, 0.56f, 0.04f);
            float quick = 9f;
            if (throws)
            {
                float up = Mathf.Sin(Mathf.Clamp01(c * 1.4f) * Mathf.PI);
                p.HandR = new Vector3(0.24f, 0.70f + 0.42f * up, 0.28f);
                p.HandL = new Vector3(-0.24f, 0.70f + 0.42f * up, 0.28f);
                p.Crouch = 0.07f * (1f - Mathf.Clamp01(c * 3f));
                quick = 22f;
            }
            else if (_part == Part.Play && _flag >= 0)
            {
                var up = new Vector3(0.36f, 1.20f, 0.06f);
                if (_flag == 0) p.HandR = up;
                else p.HandL = new Vector3(-up.x, up.y, up.z);
                p.Torso = new Vector3(-3f, _flag == 0 ? 12f : -12f, 0f);
                quick = 16f;
            }
            _judge.Set(_judging.To(p, dt, quick), dt);
            _judge.Feel(_flag >= 0 ? FolkFace.Glad : FolkFace.Look);
        }

        void View()
        {
            float near = 1f - Mathf.Exp(-Mathf.Min(_arrowAt, 5f) * 2f) * 1f;
            var eye = new Vector3(0f, 1.95f, -3.55f + 0.22f * (_arrowAt < 50f ? near : 0f));
            if (_part == Part.Intro) { float a = Mathf.Clamp01(_t / 1.6f); a = 1f - (1f - a) * (1f - a); eye = Vector3.Lerp(new Vector3(-2.6f, 3.4f, -6.0f), eye, a); }
            var shot = new BladeShot(eye, new Vector3(0f, 1.02f, 2.4f), 42f);
            if (_shake > 0f) shot.Eye += new Vector3(Mathf.Sin(Time.unscaledTime * 47f), Mathf.Cos(Time.unscaledTime * 61f), 0f) * (_shake * _shake * 0.05f);
            shot.Use(G.View);
        }

        // ---- the end

        void Over()
        {
            _part = Part.Over;
            _t = 0f;
            G.Hud.Fade(0.3f);
            G.Fx.Clear();
            G.Sounds.Drums(0f, 0f);
            int w = Slice.Winner;
            foreach (var t in _thing) t.Hide();
            for (int i = 0; i < 2; i++) { _who[i].Visible = i == w; _who[i].Plant(); _act[i].Reset(); }
            _judge.Visible = false;
            foreach (var b in _blocks) b.gameObject.SetActive(false);   // (they'd stand before the lens)
            if (Slice.Quickest > 0f && !BladeGame.Autoplay)
            {
                int q = Mathf.RoundToInt(Slice.Quickest * 100f);
                if (G.Progress.Quickest == 0 || q < G.Progress.Quickest) G.Progress.Quickest = q;
            }
            if (_people == 1 && w == 0 && G.Progress.WonCut(Opponent) && Opponent + 1 < BladeRoster.Opponents.Length) _newFoe = Opponent + 1;
            G.Save();
            bool good = _people == 2 || w == 0;
            BladeSounds.Play(good ? "win" : "lose", 0.8f);
            if (good) { G.Stage.Stir(1, 0.8f); G.Fx.Shower(BladeStage.Crown(1), 60); }
        }

        int NextFoe => _people == 1 && Slice.Winner == 0 && Opponent + 1 < BladeRoster.Opponents.Length ? Opponent + 1 : -1;

        void After(float dt)
        {
            int w = Slice.Winner;
            var at = BladeShots.WinnerAt;
            _who[w].Set(_act[w].Cheer(at, 180f, dt, _t), dt);
            _who[w].Feel(FolkFace.Glad);
            if (Random.value < dt * (_people == 2 || w == 0 ? 9f : 2f)) G.Fx.Shower(BladeStage.Crown(1), 1);
            BladeShots.Winner(at, Vector3.back, _t).Use(G.View);
            G.Fx.Step(dt, G.View);
            if (BladeGame.Autoplay && _t > 5f) { Begin(); return; }
            if (_t < 1.7f) return;
            _buttons = true;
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
            if (_chosen == 1) G.Open(BladeModeKind.Menu);
            else if (NextFoe >= 0) G.Open(BladeModeKind.Cut, NextFoe);
            else Begin();
        }

        // ---- the screen

        public override void Draw(BladeHud hud)
        {
            float w = hud.W;
            if (_part == Part.Over)
            {
                int win = Slice.Winner;
                hud.Over((_people == 2 ? BladeSheet.Wins : win == 0 ? BladeSheet.Won : BladeSheet.Lost).Now, _t - 0.35f, NextFoe >= 0 ? BladeSheet.Next.Now : BladeSheet.Again.Now, BladeSheet.Menu.Now, _chosen, _buttons ? Mathf.Clamp01((_t - 1.7f) * 3f) : 0f, _newFoe);
                return;
            }
            hud.Beads(BladeSheet.FaceYou, _people == 2 ? BladeSheet.FaceYou2 : BladeSheet.Faces[Opponent], Slice.Points[0], Slice.Points[1], BladeSlice.To, _pointAt[0], _pointAt[1], _names);
            hud.BigWord();
            if (_part == Part.Intro && _lesson && _t > 0.5f && !Waiting) hud.TeachArrow(_t - 0.5f);
            for (int i = 0; i < 2; i++)
            {
                var at = G.OnScreen(Foot(i) + Vector3.up * 0.85f);
                if (Slice.Phase == SlicePhase.Shown && Slice.Caution[i] <= 0f) hud.Arrow(at, Slice.Way, _arrowAt, 0.92f);
                hud.Caution(at, Slice.Caution[i], _wrongAt[i]);
                hud.Tick(G.OnScreen(Foot(i) + Vector3.up * 0.75f), _pointAt[i]);
            }
            if (Waiting)
                for (int i = 0; i < _people; i++)
                    if (G.Players[i].Source == "camera" && G.Players[i].Away) hud.StepIn(_people == 1 ? w * 0.5f : w * (0.25f + 0.5f * i), 1f);
        }
    }
}
