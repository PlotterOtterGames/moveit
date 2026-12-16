using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MoveIt.Games.Sword
{
    /// <summary>Shpata!'s camera shots, the split screen of two players against each other, and the glows drawn each frame
    /// (the swords' trails, a power cut's tell, the magic ball, the dragon's fire, dizzy stars).</summary>
    public sealed partial class SwordGame
    {
        /// <summary>The camera's shots. The duel is <see cref="Shot.Duel"/> (behind the see-through hero); the rest are designed
        /// shots for the moments around it.</summary>
        enum Shot { Map, IntroPlace, IntroFoe, IntoDuel, Duel, Fall, Rest, Super, Winner, Split }

        Shot _shot = Shot.Map;
        Vector3 _camPos;
        Quaternion _camRot;
        bool _camStarted;
        Vector2 _follow;
        float _heroZ = -0.9f;
        Camera _cam2;
        bool _split;
        Vector3 _cam2Pos;
        Quaternion _cam2Rot;

        /// <summary>The duel's camera (Superboks!'s, over a platform): above and behind the hero, well to its right (a
        /// three-quarter view from behind), looking past it at the opponent: the see-through hero stands low on the left and
        /// the opponent's whole body, its shield and its wind-up stay clear of it, beside it rather than behind it; the
        /// place's backdrop keeps the top third (m from the hero's feet). Placed by numbers (the head's place and size on
        /// the screen) before looking: straight behind at (0.55, 2.1, -2.5), the hero's big head covered the opponent's
        /// chest and sword arm, where its tells are (2026-11-25).</summary>
        public static readonly Vector3 DuelCamera = new Vector3(1.3f, 2.15f, -2.45f);
        public static readonly Vector3 DuelLook = new Vector3(-0.1f, 1.1f, 2.5f);
        public const float DuelFov = 43f;
        /// <summary>A fall stays in the duel's view this long (s, real time), then cuts to the side.</summary>
        const float FallCut = 0.35f;

        static float Ease(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }

        // the winner too: gliding there from behind the hero swung the camera through its head (seen on the box, 2026-11-26)
        static bool Cuts(Shot s) => s is Shot.IntroFoe or Shot.Fall or Shot.Super or Shot.Winner;

        bool SplitNow => Current is Phase.Intro or Phase.Duel && _mode == 1 && _phaseTime > (Current == Phase.Intro ? 2.9f : 0f)
                         || Current is Phase.Duel or Phase.Slice && _mode == 1;

        /// <summary>Two players against each other: the screen split down the middle (player 1's half on the left, where
        /// they stand), each half over its own knight's shoulder; the second half's camera made here, a copy of the scene's
        /// (the box's graphics settings included), at the split screen's lower resolution (on the box).</summary>
        void ApplyViewports()
        {
            bool split = SplitNow;
            if (split == _split && (_cam2 != null || !split)) return;
            _split = split;
            BoxGraphics.SetSplit(split);
            if (cam != null) cam.rect = split ? new Rect(0f, 0f, 0.5f, 1f) : new Rect(0f, 0f, 1f, 1f);
            if (split && _cam2 == null && cam != null)
            {
                _cam2 = new GameObject("Camera (player 2)").AddComponent<Camera>();
                _cam2.CopyFrom(cam);
                var from = cam.GetUniversalAdditionalCameraData();
                var to = _cam2.GetUniversalAdditionalCameraData();
                to.renderPostProcessing = from.renderPostProcessing;
                to.renderShadows = from.renderShadows;
                to.antialiasing = from.antialiasing;
                _cam2.SetVolumeFrameworkUpdateMode(cam.GetVolumeFrameworkUpdateMode());
                var listener = _cam2.GetComponent<AudioListener>();
                if (listener != null) Destroy(listener);
            }
            if (_cam2 != null)
            {
                _cam2.enabled = split;
                _cam2.rect = new Rect(0.5f, 0f, 0.5f, 1f);
            }
            _camStarted = false;
        }

        /// <summary>The second half's camera while the screen is split (tests, the HUD).</summary>
        public Camera SplitCamera => _cam2 != null && _cam2.enabled ? _cam2 : null;

        void UpdateCamera(float dt)
        {
            if (cam == null) return;
            if (Current == Phase.Showdown)
            {
                ShowdownCamera(dt);
                return;
            }
            if (Current == Phase.Slice)
            {
                SliceCamera(dt);
                return;
            }
            if (SplitNow != _split) ApplyViewports();
            var py = Vector3.up * SwordWorld.PlatformY;
            Shot shot;
            Vector3 pos, look;
            float fov;
            var foe = _views[1];
            float foeSize = foe != null ? foe.Size : 1f;
            var foeHead = (foe != null ? foe.HeadPosition : py + new Vector3(0f, 1.1f, 0.9f)) - py;
            float heroZ = _duel != null ? _duel.PositionOf(0) : -0.9f;
            _heroZ = Mathf.Lerp(_heroZ, heroZ, 1f - Mathf.Exp(-6f * dt));
            if (_split)
            {
                SplitShots(dt, py);
                return;
            }
            switch (Current)
            {
                case Phase.Waiting:
                    // the face-off between the map's panels: over the hero's right shoulder, the opponent turned to us big
                    // and whole in the gap between them on a 16:9 TV (x 0.35..0.72 of the screen), the hero's head and
                    // shoulder beside it; the camera swaying gently. (From the side, on 16:9 the hero stood behind the
                    // left panel and the opponent under the climb's: the editor's wider window hid it, 2026-11-25.)
                    shot = Shot.Map;
                    pos = new Vector3(1.2f + 0.08f * Mathf.Sin(Time.time * 0.15f), 1.3f, -3.3f);
                    look = new Vector3(-0.3f, 0.8f, 0.9f);
                    fov = 30f;
                    break;
                case Phase.Intro:
                {
                    float t = _phaseTime;
                    // the opponent from its front-left: its head in the upper middle under the stage's title, its body down
                    // to the knees (closer, its helmet ran into the title)
                    var face = foeHead + new Vector3(0f, -0.2f * foeSize, 0f);
                    var close = foeHead + new Vector3(-2.1f, 0f, -2.75f) * foeSize;
                    if (t < 1.5f)
                    {
                        // the place: from high behind the hero's end, along the platform at the place's backdrop (the
                        // castle on its hill, the ship, the gate, the dragon's arch), round to the platform's side
                        float u = Ease(t / 1.5f);
                        shot = Shot.IntroPlace;
                        pos = Vector3.Lerp(new Vector3(3.4f, 3.0f, -9.0f), new Vector3(-4.6f, 2.0f, -1.6f), u);
                        look = Vector3.Lerp(new Vector3(0f, 1.5f, 5.0f), new Vector3(0f, 0.7f, 0.2f), u);
                        fov = Mathf.Lerp(50f, 46f, u);
                    }
                    else if (t < 2.9f)
                    {
                        // the opponent close up
                        float u = Ease((t - 1.5f) / 1.4f);
                        shot = Shot.IntroFoe;
                        pos = Vector3.Lerp(close + new Vector3(-0.2f, 0.06f, -0.25f), close, u);
                        look = face;
                        fov = 34f;
                    }
                    else
                    {
                        float u = Ease((t - 2.9f) / Mathf.Max(0.1f, introSeconds - 2.9f));
                        shot = Shot.IntoDuel;
                        var duelPos = DuelCamera + Vector3.forward * -0.9f;
                        var duelLook = DuelLook + Vector3.forward * -0.9f;
                        pos = Vector3.Lerp(close, duelPos, u);
                        look = Vector3.Lerp(face, duelLook, u);
                        fov = Mathf.Lerp(34f, DuelFov, u);
                    }
                    break;
                }
                case Phase.Result:
                    shot = Shot.Winner;
                    WinnerShot(out pos, out look, out fov);
                    break;
                default:
                {
                    shot = Shot.Duel;
                    var pose = CurrentPose(0);
                    // the camera follows the hero's lean a little (a dodge shows) and along the platform; a cut kicks it in
                    float k = 1f - Mathf.Exp(-10f * dt);
                    _follow = Vector2.Lerp(_follow, new Vector2(pose.Lean * 0.28f, pose.Duck ? 0.2f : 0f), k);
                    _kick = Mathf.MoveTowards(_kick, 0f, dt * 5f);
                    pos = DuelCamera + new Vector3(_follow.x, -_follow.y, _heroZ + 0.06f * _kick);
                    look = DuelLook + new Vector3(_follow.x * 0.35f, -_follow.y * 0.4f, _heroZ);
                    fov = DuelFov - 1.5f * _kick - (Time.unscaledTime < _slowUntil ? 3f : 0f);
                    if (_duel == null) break;
                    float sinceFall = Time.unscaledTime - _ringOutAt;
                    if (_duel.Phase == DuelPhase.Falling && sinceFall >= FallCut)
                    {
                        // the tumble into the water from the side, low: the platform's end, the splash
                        int f = Mathf.Max(0, _duel.Faller);
                        float away = f == 0 ? -1f : 1f;
                        float edge = f == 0 ? _duel.EdgeHero : _duel.EdgeFoe;
                        shot = Shot.Fall;
                        pos = new Vector3(-4.3f, 1.25f, edge - away * 1.6f);
                        look = new Vector3(0f, world.Place == 3 ? -0.9f : -0.05f, edge + away * 0.7f);
                        fov = 50f;
                    }
                    if (_duel.Hero.Act == Act.Super)
                    {
                        shot = Shot.Super;
                        pos = new Vector3(-3.3f, 1.55f, _heroZ + 0.5f);
                        look = new Vector3(0f, 1.15f, _heroZ + 0.9f);
                        fov = 50f;
                    }
                    if (_duel.Phase == DuelPhase.Rest)
                    {
                        // between rounds: wide from the side, both at their marks
                        shot = Shot.Rest;
                        pos = new Vector3(-5.2f, 2.2f, -0.3f);
                        look = new Vector3(0f, 0.6f, 0f);
                        fov = 46f;
                    }
                    if (_duel.Phase == DuelPhase.Over && _overAt > 0f && Time.time - _overAt > 1.6f)
                    {
                        shot = Shot.Winner;
                        WinnerShot(out pos, out look, out fov);
                    }
                    break;
                }
            }
            pos += py;
            look += py;
            // the hero see-through from behind: the duel, and from the opponent's close-up on (over its shoulder)
            Ghost(_mode != 1 && shot is Shot.Duel or Shot.IntroFoe or Shot.IntoDuel);
            Aim(cam, ref _camPos, ref _camRot, pos, look, fov, shot, dt, true);
            _camStarted = true;
        }

        /// <summary>Points <paramref name="c"/> along its shot: a cut jumps, the rest glide (at the shot's own pace).</summary>
        void Aim(Camera c, ref Vector3 camPos, ref Quaternion camRot, Vector3 pos, Vector3 look, float fov, Shot shot, float dt, bool main)
        {
            var rot = Quaternion.LookRotation(look - pos);
            bool cut = main && shot != _shot && Cuts(shot);
            if (main && shot != _shot)
            {
                _shot = shot;
                // the comic bursts and the popups belong to the shot they popped in
                if (cut)
                {
                    _fx.ClearBursts();
                    _popups.Clear();
                }
            }
            if (!_camStarted || cut)
            {
                camPos = pos;
                camRot = rot;
                c.fieldOfView = fov;
            }
            float rate = shot switch
            {
                Shot.Duel or Shot.Split => 16f,
                Shot.IntroPlace or Shot.IntroFoe or Shot.IntoDuel => 14f,
                Shot.Fall or Shot.Super => 10f,
                Shot.Map => 5f,
                _ => 3f,
            };
            float k2 = 1f - Mathf.Exp(-rate * Time.unscaledDeltaTime);
            camPos = Vector3.Lerp(camPos, pos, k2);
            camRot = Quaternion.Slerp(camRot, rot, k2);
            if (main) _shake = Mathf.MoveTowards(_shake, 0f, dt * 2.2f);
            var shake = _shake > 0f ? new Vector3(Mathf.Sin(Time.time * 61f), Mathf.Sin(Time.time * 53f + 1f), 0f) * 0.05f * _shake : Vector3.zero;
            c.transform.SetPositionAndRotation(camPos + camRot * shake, camRot);
            c.fieldOfView = Mathf.Lerp(c.fieldOfView, fov, k2);
        }

        /// <summary>Two players against each other: each half over its own knight's right shoulder, at the other's chest (no
        /// see-through knight in a split screen: the other half looks at it from the front).</summary>
        void SplitShots(float dt, Vector3 py)
        {
            float z0 = _views[0] != null ? _views[0].transform.localPosition.z : -0.9f;
            float z1 = _views[1] != null ? _views[1].transform.localPosition.z : 0.9f;
            if (_duel != null && _duel.Phase == DuelPhase.Falling) { z0 = Mathf.Max(z0, _duel.EdgeHero); z1 = Mathf.Min(z1, _duel.EdgeFoe); }
            var p1 = py + new Vector3(0.95f, 1.95f, z0 - 2.4f);
            var l1 = py + new Vector3(0f, 0.95f, z1 + 0.4f);
            var p2 = py + new Vector3(-0.95f, 1.95f, z1 + 2.4f);
            var l2 = py + new Vector3(0f, 0.95f, z0 - 0.4f);
            Ghost(false);
            Aim(cam, ref _camPos, ref _camRot, p1, l1, 52f, Shot.Split, dt, true);
            if (_cam2 != null) Aim(_cam2, ref _cam2Pos, ref _cam2Rot, p2, l2, 52f, Shot.Split, dt, false);
            _camStarted = true;
        }

        /// <summary>The duel's end and the results: the winner from the front, high on its right, on the left of the screen
        /// (the results card on the right).</summary>
        void WinnerShot(out Vector3 pos, out Vector3 look, out float fov)
        {
            int w = _duel != null && _duel.Winner >= 0 ? _duel.Winner : 0;
            float z = _views[w] != null ? _views[w].transform.localPosition.z : -0.9f;
            float facing = w == 0 ? 1f : -1f;
            var at = new Vector3(0f, 0.65f, z);
            pos = at + new Vector3(1.4f * facing, 1.4f, 2.55f * facing);
            var right = Vector3.Cross(Vector3.up, (at - pos).normalized).normalized;
            look = at + right * 0.42f;
            fov = 40f;
        }

        // ------------------------------------------------------------------ the glows

        void DrawGlows()
        {
            if (_fx == null) return;
            _fx.BeginFrame();
            float dt = Time.unscaledDeltaTime;
            // Showdown draws its own trails (ShowdownGlows: the hero's, the enemy in front's)
            for (int i = 0; i < 2 && Current != Phase.Showdown; i++)
            {
                var v = _views[i];
                if (v == null) continue;
                bool human = i == 0 || _mode == 1;
                var colour = _duel != null && _duel.Fighters[i].Act == Act.Super ? new Color(1f, 0.85f, 0.3f, 0.9f)
                           : SwordCampaign.IsPower(v.CurrentCut) && !human ? new Color(1f, 0.45f, 0.25f, 0.85f)
                           : human ? new Color(0.75f, 0.92f, 1f, 0.75f) : new Color(1f, 0.92f, 0.8f, 0.7f);
                _fx.SwordTrail(i, v.SwordTip, v.SwordMiddle, v.Cutting, colour, dt);
            }
            if (_duel != null && Current == Phase.Duel)
            {
                // a power cut's tell: the blade glowing and trembling while it's drawn back
                for (int i = 0; i < 2; i++)
                {
                    var f = _duel.Fighters[i];
                    var v = _views[i];
                    if (v == null) continue;
                    // every wind-up's tell ends in a glint on the blade (the console polish: the moment to answer, as
                    // Zelda's enemies flash before they strike), brighter and longer on Easy
                    if (f.Act == Act.WindUp && !f.Attack.Power && !f.Human)
                    {
                        float k = Mathf.Clamp01(f.ActTime / Mathf.Max(0.05f, f.ActLength));
                        float peak = _duel.Level.Difficulty == SwordDifficulty.Easy ? 0.5f : 0.68f;
                        float g = Mathf.Clamp01(1f - Mathf.Abs(k - (peak + 0.16f)) / 0.2f);
                        if (k > peak && g > 0f)
                        {
                            _fx.Glow(v.SwordTip, 0.22f + 0.38f * g, new Color(1f, 1f, 0.92f, 0.95f * g));
                            _fx.Glow(v.SwordTip, 0.9f * g, new Color(1f, 0.95f, 0.7f, 0.35f * g));
                        }
                    }
                    if (f.Act == Act.WindUp && f.Attack.Power)
                    {
                        float k = Mathf.Clamp01(f.ActTime / Mathf.Max(0.05f, f.ActLength));
                        var c = f.Attack.Cut switch
                        {
                            Cut.Fire => new Color(1f, 0.55f, 0.15f, 0.85f),
                            Cut.Spin => new Color(0.75f, 0.5f, 1f, 0.8f),
                            Cut.Lunge => new Color(1f, 0.95f, 0.6f, 0.8f),
                            _ => new Color(1f, 0.35f, 0.3f, 0.8f),
                        };
                        _fx.Glow(v.SwordMiddle, 0.4f + 0.55f * k + 0.05f * Mathf.Sin(Time.time * 30f), c);
                        _fx.Glow(v.SwordTip, 0.25f + 0.3f * k, c);
                    }
                    if ((f.Act is Act.Strike or Act.Impact) && f.Attack.Cut == Cut.Fire)
                    {
                        // the dragon's fire: a wave of flames sweeping across from the side it was swung from
                        float u = Mathf.Clamp01(f.ActTime / Mathf.Max(0.05f, f.ActLength));
                        var target = _views[1 - i];
                        if (target != null)
                            for (int n = 0; n < 7; n++)
                            {
                                float s = Mathf.Lerp(-1.2f, 1.2f, n / 6f) * -f.Attack.Side;
                                var p = Vector3.Lerp(v.ChestPosition, target.ChestPosition, Mathf.Clamp01(u * 1.3f - n * 0.04f)) + Vector3.right * s * 0.4f;
                                _fx.Glow(p, 0.55f + 0.1f * Mathf.Sin(Time.time * 40f + n), new Color(1f, 0.5f + 0.05f * n, 0.15f, 0.8f));
                            }
                    }
                    if (f.Act is Act.Dizzy) _fx.DizzyStars(v.HeadPosition, Time.time);
                    if (f.Human && f.Power >= 1f)
                        _fx.Glow(v.SwordMiddle, 0.5f + 0.08f * Mathf.Sin(Time.time * 9f + i), new Color(1f, 0.85f, 0.3f, 0.55f));
                    if (f.Act == Act.Super)
                    {
                        _fx.Glow(v.SwordTip, 1.0f, new Color(1f, 0.85f, 0.35f, 0.9f));
                        _fx.Glow(v.ChestPosition, 1.6f, new Color(1f, 0.7f, 0.3f, 0.35f));
                    }
                }
                // the wizard's magic ball, from the staff's tip to where it aimed
                if (_duel.BoltFlying && _views[0] != null && _views[1] != null)
                {
                    float u = Mathf.Clamp01((float)((_duel.Time - _duel.BoltThrown) / Math.Max(0.05, _duel.BoltArrives - _duel.BoltThrown)));
                    var from = _views[1].SwordTip;
                    var to = _views[0].HeadPosition + (Vector3)_duel.BoltAim + Vector3.forward * 0.2f;
                    var p = Vector3.Lerp(from, to, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.3f;
                    _fx.Glow(p, 0.55f + 0.06f * Mathf.Sin(Time.time * 40f), new Color(0.45f, 0.85f, 1f, 0.95f));
                    _fx.Glow(p, 0.3f, new Color(0.9f, 1f, 1f, 1f));
                    for (int i = 1; i <= 4; i++)
                        _fx.Glow(Vector3.Lerp(from, to, Mathf.Max(0f, u - i * 0.05f)), 0.4f - i * 0.07f, new Color(0.4f, 0.7f, 1f, 0.5f - i * 0.1f));
                    if (UnityEngine.Random.value < 0.3f) _fx.Bolt(p, p + UnityEngine.Random.insideUnitSphere * 0.5f, 0.02f, new Color(0.7f, 0.95f, 1f, 0.9f), 4, 0.1f);
                }
            }
            if (Current == Phase.Showdown) ShowdownGlows();
            else if (Current == Phase.Slice) SliceGlows();
            _fx.EndFrame(Time.unscaledDeltaTime);
        }
    }
}
