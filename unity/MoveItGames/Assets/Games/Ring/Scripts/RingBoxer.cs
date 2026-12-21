using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Ring
{
    /// <summary>How a boxer stands when nobody boxes: before the bout, and after it.</summary>
    public enum RingPose { Ready, Won, Lost }

    /// <summary>
    /// One boxer as it's drawn, built as Wii Sports' are (2026-12-17; the pieces: art/ring/boxers.py): a big head with a painted
    /// face and hair, a cone of a body, flared shorts, thin legs that step after it, and two floating gloves: where the rules say
    /// they are (<see cref="RingStage"/>), and what the rules don't know: the gloves pointing along the forearm they'd be on,
    /// drawn out as they fly and flattened on what they hit, the head turning away from a punch, the face that shows it, the fall.
    /// The person's own is see-through (Wii's) and turns solid for a moment when it's hit; its gloves are always solid.
    /// </summary>
    public sealed class RingBoxer
    {
        sealed class GloveView
        {
            public Transform T;
            public int Side;
            public Quaternion Rot = Quaternion.identity;
            public bool Posed;
            public float Squash, SquashAge = 9f;
            public Vector3 Last;
            public float Fast, Low;
        }

        sealed class Leg
        {
            public Transform Thigh, Shin, Shoe;
            public int Side;
            public Vector3 Foot, From, To;
            public float Step = 1f;
        }

        readonly int _index;
        readonly RingArt _art;
        readonly Transform _root, _head, _hair, _torso, _hips;
        readonly MeshFilter _hairMesh;
        readonly GloveView[] _gloves = new GloveView[2];
        readonly Leg[] _legs = new Leg[2];
        readonly Material _skin, _face, _hairStuff, _shorts, _white, _glove;
        readonly Renderer[] _body;
        readonly Material[][] _asGhost, _asSolid;
        readonly Material[] _ghosts;
        bool _ghost;
        float _alpha = -1f;
        RingLook _look;
        RingFace _faceNow = (RingFace)(-1);

        // the fall
        bool _down;
        float _fallSide;
        Vector3 _fallWay;
        float _fallen;
        Quaternion _tilt = Quaternion.identity;

        // a hit on it
        Vector3 _turn, _turnTo;
        float _turnHold, _hurt, _solid, _headSquash, _blinkAt = 2f, _clock, _stride;

        /// <summary>The see-through boxer's share of itself (Wii's: the other shows clearly through its head).</summary>
        public const float GhostAlpha = 0.26f;
        /// <summary>Its head, drawn: half its width.</summary>
        public const float HeadRadius = 0.235f;

        /// <summary>Where its head is drawn (world), and how fast it moves (m/s, its own time).</summary>
        public Vector3 HeadAt => _head.position;
        public float HeadSpeed { get; private set; }
        Vector3 _headLast;
        /// <summary>It hit the mat this frame.</summary>
        public bool LandsNow { get; private set; }
        /// <summary>Its face shows a hit.</summary>
        public bool Hurting => _hurt > 0f;
        /// <summary>How far its head is turned from looking ahead (degrees; tests).</summary>
        public float HeadTurned => Quaternion.Angle(Quaternion.identity, Quaternion.Euler(_turn));
        public RingFace Face => _faceNow;

        public Vector3 GloveAt(int side) => _gloves[side < 0 ? 0 : 1].T.position;
        /// <summary>The middle of its body over the floor.</summary>
        public Vector3 HipsAt => _hips.position;

        public RingBoxer(int index, string name, RingArt art, RingLook look)
        {
            _index = index;
            _art = art;
            _root = new GameObject(name).transform;
            _skin = Stuff(art.shine, RingStuff.Skin);
            _face = Stuff(art.face, RingStuff.Skin);
            _hairStuff = Stuff(art.shine, RingStuff.Hair);
            _shorts = Stuff(art.shine, RingStuff.Cloth);
            _white = Stuff(art.shine, RingStuff.Cloth);
            _glove = Stuff(art.shine, RingStuff.Leather);
            _glove.SetColor(BaseColor, index == 0 ? RingLook.YourGlove : RingLook.TheirGlove);

            _torso = Part("Torso", _skin);
            _head = Part("Head", _face);
            _hair = Part("Hair_Short", _hairStuff);
            _hairMesh = _hair.GetComponent<MeshFilter>();
            _hair.SetParent(_head, false);
            _hips = Part("Hips", _shorts);
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                string of = side < 0 ? "_L" : "_R";
                _legs[i] = new Leg { Side = side, Thigh = Part("Thigh" + of, _shorts), Shin = Part("Shin", _white), Shoe = Part("Shoe", _white) };
                _gloves[i] = new GloveView { Side = side, T = Part("Glove" + of, _glove) };
                _legs[i].Foot = StanceOf(side);
            }
            _body = new[]
            {
                R(_torso), R(_head), R(_hair), R(_hips), R(_legs[0].Thigh), R(_legs[0].Shin), R(_legs[0].Shoe), R(_legs[1].Thigh), R(_legs[1].Shin), R(_legs[1].Shoe),
            };
            _asSolid = new Material[_body.Length][];
            for (int i = 0; i < _body.Length; i++) _asSolid[i] = new[] { _body[i].sharedMaterial };
            if (index == 0)
            {
                // the same stuffs, see-through: first only its depth, then its nearest side once
                _ghosts = new Material[5];
                var of = new[] { _skin, _face, _hairStuff, _shorts, _white };
                for (int i = 0; i < of.Length; i++)
                {
                    var from = of[i] == _face ? art.ghostFace : art.ghost;
                    _ghosts[i] = new Material(from) { hideFlags = HideFlags.DontSave };
                    _ghosts[i].SetVector(DarkId, of[i].GetVector(DarkId));
                    var shine = of[i].GetVector(ShineId);
                    shine.x *= 0.8f;
                    shine.z = 0.10f;  // its edge shows a little: the only thing the solid ones don't have
                    _ghosts[i].SetVector(ShineId, shine);
                }
                _asGhost = new Material[_body.Length][];
                for (int i = 0; i < _body.Length; i++)
                    _asGhost[i] = new[] { art.depth, _ghosts[System.Array.IndexOf(of, _body[i].sharedMaterial)] };
            }
            Look(look);
            SeeThrough(index == 0);
        }

        static Renderer R(Transform t) => t.GetComponent<Renderer>();

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), DarkId = Shader.PropertyToID("_Dark"), ShineId = Shader.PropertyToID("_Shine"), TileId = Shader.PropertyToID("_Tile");

        public static Material Stuff(Material template, in RingStuff stuff)
        {
            var m = new Material(template) { hideFlags = HideFlags.DontSave };
            m.SetVector(DarkId, stuff.Dark);
            m.SetVector(ShineId, stuff.Shine);
            return m;
        }

        Transform Part(string piece, Material material)
        {
            var go = new GameObject(piece);
            go.AddComponent<MeshFilter>().sharedMesh = RingArt.Piece(_art.boxers, piece);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            go.transform.SetParent(_root, false);
            return go.transform;
        }

        /// <summary>Somebody else from now on.</summary>
        public void Look(RingLook look)
        {
            _look = look;
            _hairMesh.sharedMesh = RingArt.Piece(_art.boxers, look.Hair);
            _skin.SetColor(BaseColor, look.Skin);
            _face.SetColor(BaseColor, look.Skin);
            _hairStuff.SetColor(BaseColor, look.HairColour);
            _shorts.SetColor(BaseColor, look.Shorts);
            _faceNow = (RingFace)(-1);
            Show(RingFace.Looking);
            _alpha = -1f;
        }

        void Show(RingFace face)
        {
            if (face == _faceNow) return;
            _faceNow = face;
            const float w = 1f / RingLook.FaceColumns, h = 1f / RingLook.FaceRows;
            var tile = new Vector4(w, h, (int)face * w, 1f - (_look.Row + 1) * h);
            _face.SetVector(TileId, tile);
            if (_ghosts != null) _ghosts[1].SetVector(TileId, tile);
        }

        /// <summary>The person's: see-through while they box, solid for the pictures before and after.</summary>
        public void SeeThrough(bool ghost)
        {
            if (_asGhost == null) ghost = false;
            _ghost = ghost;
            for (int i = 0; i < _body.Length; i++) _body[i].sharedMaterials = ghost ? _asGhost[i] : _asSolid[i];
            _alpha = -1f;
        }

        public void Destroy()
        {
            foreach (var m in new[] { _skin, _face, _hairStuff, _shorts, _white, _glove }) Object.Destroy(m);
            if (_ghosts != null) foreach (var m in _ghosts) Object.Destroy(m);
        }

        /// <summary>A new bout: standing, unhurt.</summary>
        public void Reset()
        {
            _down = false;
            _fallen = 0f;
            _tilt = Quaternion.identity;
            _turn = _turnTo = Vector3.zero;
            _turnHold = _hurt = _solid = _headSquash = 0f;
            foreach (var g in _gloves) { g.SquashAge = 9f; g.Posed = false; }
            foreach (var l in _legs) { l.Foot = StanceOf(l.Side); l.Step = 1f; }
        }

        // ---- what happens to it

        /// <summary>It's hit: <paramref name="e"/> is the other's punch landing.</summary>
        public void Hit(in FightEvent e)
        {
            _turnTo = RingFeel.HeadTurn(e.Punch, e.Side, e.Body, e.Damage);
            _turnHold = RingFeel.TurnHold;
            _hurt = Mathf.Max(_hurt, RingFeel.HurtSeconds(e.Class));
            _solid = RingFeel.SolidHold + RingFeel.SolidFades;
            if (!e.Body) _headSquash = RingFeel.Squash(e.Class) * 0.55f;
        }

        /// <summary>One of its gloves meets something: it flattens by this share of its length.</summary>
        public void Flatten(int side, float squash)
        {
            var g = _gloves[side < 0 ? 0 : 1];
            g.Squash = squash;
            g.SquashAge = 0f;
        }

        // ---- drawn

        /// <summary>A place of the rules in the world, and a direction of a fighter's frame.</summary>
        public static Vector3 World(int i, Vector3 p) => RingStage.World(i, p);
        public static Vector3 Way(int i, Vector3 d) => RingStage.Way(i, d);

        /// <summary><paramref name="bout"/>: the bout's seconds since the last frame (slowed with it); <paramref name="own"/>:
        /// this boxer's own (a person's hands never slow down).</summary>
        public void Draw(Fighter f, float bout, float own)
        {
            bool out_ = f.State != FighterState.Boxing;
            _clock += bout;
            Fall(f, bout);
            HeadSpeed = own > 1e-5f ? (f.Head - _headLast).magnitude / own : 0f;
            _headLast = f.Head;
            // light on its feet (the person's own only breathes)
            float bob = out_ ? 0f : _index == 0 ? 0.005f * Mathf.Sin(_clock * 3f) : 0.016f * Mathf.Abs(Mathf.Sin(_clock * 5.2f));
            var up = new Vector3(0f, bob, 0f);
            var head = RingStage.Own(f.Head) + up;
            var low = RingStage.Own(f.TorsoLow) + up;
            low.y = Mathf.Max(0.25f, Mathf.Min(low.y - 0.045f, head.y - RingStage.HeadLow - 0.32f));  // ducking, it goes down in its knees
            Turned(bout);
            Body(head, low, -f.Turn, bout);
            foreach (var g in _gloves) Glove(f, f.Glove(g.Side), g, own, up);
            Apart(f);
            Show(_hurt > 0f || out_ ? RingFace.Hurt : Blinks(bout) ? RingFace.Blinking : RingFace.Looking);
            if (_ghost) Solid(bout);
        }

        /// <summary>Standing somewhere, not boxing: <paramref name="t"/> seconds into it.</summary>
        public void Stand(RingPose pose, Vector3 at, float yaw, float t, float dt)
        {
            _clock += dt;
            _root.position = at;
            _root.rotation = Quaternion.Euler(0f, yaw, 0f);
            float breath = Mathf.Sin(_clock * 2.6f);
            var hips = new Vector3(0f, RingStage.Hips - 0.012f + 0.006f * breath, 0f);
            var head = new Vector3(0f, RingStage.Head + 0.010f * breath, 0.03f);
            Vector3 left = new Vector3(-0.27f, 0.84f + 0.012f * breath, 0.27f), right = new Vector3(0.25f, 0.98f + 0.016f * breath, 0.29f);
            _turn = Vector3.zero;
            switch (pose)
            {
                case RingPose.Won:
                {
                    // both gloves up by turns, hopping
                    float hop = Mathf.Abs(Mathf.Sin(t * 5f)), swing = Mathf.Sin(t * 5f);
                    var lift = Vector3.up * (0.07f * hop);
                    hips += lift;
                    head += lift + new Vector3(0.02f * swing, 0.01f, 0f);
                    left = new Vector3(-0.37f, 1.20f + 0.12f * Mathf.Max(0f, swing), 0.12f) + lift;
                    right = new Vector3(0.37f, 1.20f + 0.12f * Mathf.Max(0f, -swing), 0.12f) + lift;
                    _turn = new Vector3(-6f, 8f * swing, -5f * swing);
                    break;
                }
                case RingPose.Lost:
                    head += new Vector3(0f, -0.045f, 0.07f);
                    left = new Vector3(-0.25f, 0.58f + 0.01f * breath, 0.10f);
                    right = new Vector3(0.25f, 0.58f + 0.01f * breath, 0.10f);
                    _turn = new Vector3(24f, 6f * Mathf.Sin(t * 1.3f), 0f);
                    break;
            }
            _headSquash = 0f;
            Head(head);
            Body(head, hips, 0f, dt, pose == RingPose.Won ? 0.07f * Mathf.Abs(Mathf.Sin(t * 5f)) : 0f);
            foreach (var g in _gloves)
            {
                var p = g.Side < 0 ? left : right;
                var want = Fist(p, new Vector3(g.Side * 0.12f, 0.86f, 0f), g.Side, 0f, pose == RingPose.Lost ? -1f : 1f);
                g.Rot = g.Posed ? Quaternion.Slerp(g.Rot, want, 1f - Mathf.Exp(-12f * dt)) : want;
                g.Posed = true;
                g.T.localPosition = p;
                g.T.localRotation = g.Rot;
                g.T.localScale = Vector3.one;
            }
            Show(pose == RingPose.Won ? RingFace.Glad : pose == RingPose.Lost || Blinks(dt) ? RingFace.Blinking : RingFace.Looking);
        }

        bool Blinks(float dt)
        {
            _blinkAt -= dt;
            if (_blinkAt < -0.11f) _blinkAt = Random.Range(1.6f, 4.8f);
            return _blinkAt < 0f;
        }

        void Fall(Fighter f, float dt)
        {
            bool down = f.State != FighterState.Boxing;
            if (down && !_down)
            {
                // the way the punch that did it pushed, across the screen: falling straight back, away from the camera behind
                // the person, it read from there as still standing
                var way = f.FallWay;
                _fallSide = Mathf.Abs(way.x) > 0.3f ? Mathf.Sign(way.x) * (_index == 0 ? 1f : -1f) : _index == 0 ? -1f : 1f;
                _fallWay = new Vector3(_fallSide * 0.16f, 0f, _index == 0 ? -0.1f : 0.16f) * f.FallForce;
                _fallen = 0f;
            }
            _down = down;
            // the whole boxer falls onto its side, a little back (a pivot at its feet), thrown further the more rocked it was
            float was = _fallen, ease = 1f - Mathf.Exp(-dt * (down ? 6f : 5f));
            _fallen = Mathf.Lerp(_fallen, down ? 1f : 0f, ease);
            LandsNow = down && was < 0.86f && _fallen >= 0.86f;
            var target = down ? Quaternion.Euler(_index == 0 ? -15f : 15f, 0f, -_fallSide * 80f) : Quaternion.identity;
            _tilt = Quaternion.Slerp(_tilt, target, ease);
            // (its feet slide out from under it: it comes to lie about where it stood)
            _root.position = RingStage.Place(_index, Vector3.zero) + _fallWay * _fallen + new Vector3(-_fallSide * 0.5f, 0.12f, 0f) * _fallen;
            _root.rotation = _tilt * Quaternion.Euler(0f, _index == 0 ? 0f : 180f, 0f);
        }

        void Turned(float dt)
        {
            _turn = Vector3.Lerp(_turn, _turnTo, 1f - Mathf.Exp(-RingFeel.TurnRise * dt));
            _turnHold -= dt;
            if (_turnHold <= 0f) _turnTo *= Mathf.Exp(-dt / RingFeel.TurnFades);
            _hurt = Mathf.Max(0f, _hurt - dt);
            _headSquash *= Mathf.Exp(-dt / 0.07f);
        }

        void Head(Vector3 at)
        {
            // it turns about its neck, not its middle
            var turn = Quaternion.Euler(_turn);
            var neck = new Vector3(0f, -RingStage.HeadLow * 0.8f, 0f);
            _head.localPosition = at + neck - turn * neck;
            _head.localRotation = turn;
            _head.localScale = new Vector3(1f + _headSquash * 0.4f, 1f + _headSquash * 0.3f, 1f - _headSquash) * RingStage.HeadSize;
        }

        /// <summary>The body between its hips and its head, and the legs under it.</summary>
        void Body(Vector3 head, Vector3 hips, float turn, float dt, float air = 0f)
        {
            Head(head);
            var neck = head - new Vector3(0f, RingStage.HeadLow, 0f);
            var up = neck - hips;
            float length = Mathf.Max(0.05f, up.magnitude);
            var lean = Quaternion.FromToRotation(Vector3.up, up / length);
            _torso.localPosition = hips;
            _torso.localRotation = lean * Quaternion.Euler(0f, turn, 0f);
            _torso.localScale = new Vector3(1f, Mathf.Clamp(length / RingStage.TorsoLong, 0.7f, 1.6f), 1f);
            var half = Quaternion.Slerp(Quaternion.identity, lean, 0.45f) * Quaternion.Euler(0f, turn * 0.5f, 0f);
            _hips.localPosition = hips;
            _hips.localRotation = half;
            foreach (var l in _legs) LegOf(l, hips, half, dt, air);
        }

        static Vector3 StanceOf(int side) => new Vector3(side * 0.145f, 0f, side < 0 ? 0.105f : -0.125f);

        /// <summary>A foot stands where it is until the body has gone too far for it, then steps after it, one at a time.</summary>
        void LegOf(Leg l, Vector3 hips, Quaternion turn, float dt, float air)
        {
            var other = _legs[l.Side < 0 ? 1 : 0];
            var want = StanceOf(l.Side) + new Vector3(hips.x * 0.55f, 0f, hips.z * 0.4f);
            if (l.Step >= 1f && other.Step >= 1f && (want - l.Foot).magnitude > 0.085f)
            {
                l.From = l.Foot;
                l.To = want;
                l.Step = 0f;
            }
            float lift = 0f;
            if (l.Step < 1f)
            {
                l.Step = Mathf.Min(1f, l.Step + dt / 0.13f);
                l.Foot = Vector3.Lerp(l.From, l.To, l.Step * l.Step * (3f - 2f * l.Step));
                lift = 0.05f * Mathf.Sin(Mathf.PI * l.Step);
            }
            var foot = l.Foot + Vector3.up * (lift + air);
            var hip = hips + turn * new Vector3(l.Side * RingStage.HipOut, -RingStage.HipDown, 0f);
            var ankle = foot + new Vector3(0f, RingStage.Ankle, 0f);
            var leg = ankle - hip;
            const float a = RingStage.ThighLong, b = RingStage.ShinLong;
            float d = Mathf.Max(0.05f, leg.magnitude), far = Mathf.Min(d, a + b - 0.002f);
            var line = leg / d;
            float along = (a * a - b * b + far * far) / (2f * far), side = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            var ahead = Vector3.ProjectOnPlane(new Vector3(l.Side * 0.45f, 0f, 1f), line).normalized;
            var knee = hip + line * (along * d / far) + ahead * side;
            Limb(l.Thigh, hip, knee, a);
            Limb(l.Shin, knee, ankle, b);
            l.Shoe.localPosition = ankle - new Vector3(0f, 0.025f, 0f);
            l.Shoe.localRotation = Quaternion.Euler(-60f * lift, l.Side * (l.Side < 0 ? 8f : 24f), 0f);
        }

        /// <summary>A leg's piece hangs down from its joint: from there to the next, its front ahead.</summary>
        static void Limb(Transform t, Vector3 from, Vector3 to, float length)
        {
            var d = to - from;
            float m = Mathf.Max(1e-3f, d.magnitude);
            t.localPosition = from;
            t.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(Mathf.Abs(d.z) > 0.95f * m ? Vector3.up : Vector3.forward, d), -d / m);
            t.localScale = new Vector3(1f, m / length, 1f);
        }

        /// <summary>The way a fist at <paramref name="at"/> points: along the forearm, the elbow below and outside the line from
        /// the shoulder (round to the side for a hook). <paramref name="folded"/> under 0: the arm hangs.</summary>
        static Quaternion Fist(Vector3 at, Vector3 shoulder, int side, float round, float folded, Vector3 way = default, float much = 0f)
        {
            var pole = Vector3.Lerp(new Vector3(side * 0.55f, -1f, -0.25f), new Vector3(side, 0.15f, -0.1f), round);
            var reach = at - shoulder;
            float far = Mathf.Clamp(reach.magnitude, 0.12f, 0.56f);
            const float upper = 0.28f, fore = 0.29f;
            float along = (upper * upper - fore * fore + far * far) / (2f * far);
            var line = reach.sqrMagnitude > 1e-6f ? reach.normalized : Vector3.forward;
            var bend = Vector3.ProjectOnPlane(pole, line).normalized * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            var fist = folded < 0f ? new Vector3(side * 0.15f, -1f, 0.25f).normalized : (at - (shoulder + line * along + bend)).normalized;
            if (much > 0f) fist = Vector3.Slerp(fist, way.normalized, much);
            // the back of the hand up as it points ahead, toward its own boxer as it points up
            var back = new Vector3(0f, 0.5f, folded < 0f ? 1f : -1f);
            return Quaternion.LookRotation(fist, Vector3.ProjectOnPlane(back, fist).sqrMagnitude > 1e-4f ? back : Vector3.right);
        }

        void Glove(Fighter f, Glove g, GloveView v, float dt, Vector3 up)
        {
            var at = g.Position;
            float round = !g.Punching ? 0f : f.Free ? g.Bend : g.Kind == PunchKind.Hook ? 1f : 0f;
            float lift = !g.Punching ? 0f : f.Free ? g.Lift : g.Kind == PunchKind.Uppercut ? 1f : 0f;
            // a glove on its way points where it goes: a swing's across, an uppercut's up, and so it stays as it goes on past
            var way = g.State == PunchState.OnTarget ? g.Follow : g.Velocity;
            bool goes = g.Punching && way.sqrMagnitude > (g.State == PunchState.OnTarget ? 0.01f : 1f);
            var want = Fist(at, f.ShoulderOf(g.Side), g.Side, round, 1f, way, goes ? Mathf.Lerp(0.45f, 0.75f, Mathf.Max(round, lift)) : 0f);
            if (!g.Punching)
            {
                // held up, a glove stands up (Wii's): the further over the shoulder the more
                float stands = 0.55f * Mathf.InverseLerp(RingRules.ShoulderY - 0.12f, RingRules.ShoulderY + 0.1f, at.y);
                if (stands > 0f) want = Quaternion.Slerp(want, Quaternion.LookRotation(new Vector3(-g.Side * 0.10f, 1f, 0.16f), new Vector3(g.Side * 0.35f, 0.16f, -1f)), stands);
            }
            if (!v.Posed) { v.Rot = want; v.Last = at; v.Posed = true; }
            v.Rot = Quaternion.Slerp(v.Rot, want, 1f - Mathf.Exp(-22f * dt));

            float speed = dt > 1e-5f ? (at - v.Last).magnitude / dt : 0f;
            v.Last = at;
            v.Fast = Mathf.Lerp(v.Fast, g.Punching && speed < 30f ? speed : 0f, 1f - Mathf.Exp(-30f * dt));
            v.SquashAge += dt;
            float squash = v.Squash * Mathf.Exp(-v.SquashAge / RingFeel.SquashFades) * Mathf.Cos(v.SquashAge * RingFeel.SquashSwing);
            float longer = Mathf.Min(RingFeel.MostStretch, Mathf.Max(0f, v.Fast - RingFeel.TrailFrom) * RingFeel.Stretch) - squash;
            float wide = 1f - longer * 0.45f;
            v.T.localScale = new Vector3(wide, wide, 1f + longer);
            v.T.localRotation = v.Rot;
            v.T.localPosition = RingStage.Own(at) + up;
        }

        /// <summary>Two gloves held close are as thick as they're drawn, not as the rules have them: side by side they touch, not one
        /// inside the other; and the computer's are held a little lower than the rules say, so that its eyes look over them.</summary>
        void Apart(Fighter f)
        {
            Transform l = _gloves[0].T, r = _gloves[1].T;
            if (_index == 1)
                foreach (var g in _gloves)
                {
                    var of = f.Glove(g.Side);
                    g.Low = Mathf.MoveTowards(g.Low, of.Punching ? 0f : Mathf.InverseLerp(0.95f, 1.12f, g.T.localPosition.y), 0.12f);
                    g.T.localPosition += Vector3.down * (0.10f * g.Low);
                }
            if (f.Left.Punching || f.Right.Punching) return;
            var d = r.localPosition - l.localPosition;
            float close = Mathf.Clamp01(1.6f - Mathf.Abs(d.y) / 0.16f) * Mathf.Clamp01(1.6f - Mathf.Abs(d.z) / 0.16f);
            float push = Mathf.Max(0f, 0.30f - d.x) * 0.5f * close;
            l.localPosition += Vector3.left * push;
            r.localPosition += Vector3.right * push;
        }

        /// <summary>See-through, solid for a moment when it's hit.</summary>
        void Solid(float dt)
        {
            _solid = Mathf.Max(0f, _solid - dt);
            float a = Mathf.Lerp(GhostAlpha, RingFeel.SolidAlpha, Mathf.Clamp01(_solid / RingFeel.SolidFades));
            if (_down) a = 1f;  // lying there, it's nobody's window
            if (Mathf.Abs(a - _alpha) < 0.004f) return;
            _alpha = a;
            var colours = new[] { _look.Skin, _look.Skin, _look.HairColour, _look.Shorts, Color.white };
            for (int i = 0; i < _ghosts.Length; i++)
            {
                var c = colours[i];
                c.a = a;
                _ghosts[i].SetColor(BaseColor, c);
            }
        }
    }
}
