using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Volley
{
    /// <summary>How somebody stands just now. Places in their own frame (x their right, y up from under their feet, z ahead: at the net), metres, for the one size
    /// everybody has; <see cref="At"/> in the world.</summary>
    public struct PlayerPose
    {
        /// <summary>Under their feet (y: how far off the sand they are).</summary>
        public Vector3 At;
        public float Yaw;
        /// <summary>The whole body tipped about its hips (a dive), before the yaw.</summary>
        public Quaternion Tip;
        /// <summary>The hips lower by this (m).</summary>
        public float Crouch;
        /// <summary>The torso forward (x), turned to its right (y), over to its right (z), degrees; the head the same, over the torso's.</summary>
        public Vector3 Torso, Head;
        /// <summary>The wrists; which way the palms face and the fingers point; which way the elbows go.</summary>
        public Vector3 HandL, HandR, PalmL, PalmR, FingerL, FingerR, ElbowL, ElbowR;
        /// <summary>One foot before the other (the left one, m), the feet further apart.</summary>
        public float Stride, Apart;
        /// <summary>Off the ground: the feet hang where they're told (own frame, from the hips' joints).</summary>
        public bool Air;
        public Vector3 FootL, FootR;
        /// <summary>How fast it runs (own frame, m/s).</summary>
        public Vector3 Run;

        public static PlayerPose Standing(Vector3 at, float yaw) => new PlayerPose
        {
            At = at, Yaw = yaw, Tip = Quaternion.identity,
            HandL = new Vector3(-0.21f, 0.545f, 0.03f), HandR = new Vector3(0.21f, 0.545f, 0.03f), PalmL = Vector3.right, PalmR = Vector3.left,
            FingerL = new Vector3(0f, -1f, 0.15f), FingerR = new Vector3(0f, -1f, 0.15f), ElbowL = new Vector3(-0.4f, 0f, -1f), ElbowR = new Vector3(0.4f, 0f, -1f),
        };

        public static PlayerPose Lerp(in PlayerPose a, in PlayerPose b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            var p = b;
            p.At = Vector3.Lerp(a.At, b.At, t);
            p.Yaw = Mathf.LerpAngle(a.Yaw, b.Yaw, t);
            p.Tip = Quaternion.Slerp(a.Tip, b.Tip, t);
            p.Crouch = Mathf.Lerp(a.Crouch, b.Crouch, t);
            p.Torso = Vector3.Lerp(a.Torso, b.Torso, t);
            p.Head = Vector3.Lerp(a.Head, b.Head, t);
            p.HandL = Around(a.HandL, b.HandL, -1, t);
            p.HandR = Around(a.HandR, b.HandR, 1, t);
            p.PalmL = Vector3.Slerp(a.PalmL, b.PalmL, t);
            p.PalmR = Vector3.Slerp(a.PalmR, b.PalmR, t);
            p.FingerL = Vector3.Slerp(a.FingerL, b.FingerL, t);
            p.FingerR = Vector3.Slerp(a.FingerR, b.FingerR, t);
            p.ElbowL = Vector3.Slerp(a.ElbowL, b.ElbowL, t);
            p.ElbowR = Vector3.Slerp(a.ElbowR, b.ElbowR, t);
            p.Stride = Mathf.Lerp(a.Stride, b.Stride, t);
            p.Apart = Mathf.Lerp(a.Apart, b.Apart, t);
            p.Air = t > 0.5f ? b.Air : a.Air;
            p.FootL = Vector3.Lerp(a.FootL, b.FootL, t);
            p.FootR = Vector3.Lerp(a.FootR, b.FootR, t);
            return p;
        }

        /// <summary>A hand goes round its shoulder, not through the body.</summary>
        static Vector3 Around(Vector3 a, Vector3 b, int side, float t)
        {
            var s = new Vector3(side * VolleyFigure.ShoulderOut, VolleyFigure.ShoulderUp, 0f);
            return s + Vector3.Slerp(a - s, b - s, t);
        }
    }

    public enum Look { Look, Blink, Strain, Glad, Sorry }

    /// <summary>
    /// One of Volejboll!'s people as drawn: their model from art/volley/players.blend in their team's colour as one skinned mesh, their plainer twin where they are
    /// far away and for everybody's shadow. <see cref="Set"/> poses it: the hands where they're told (the elbows find their place), the feet by themselves: standing they
    /// step after the body, running they run.
    /// </summary>
    public sealed class VolleyFigure
    {
        public enum Bone { Hips, Chest, Head, Tail, UpperL, ForeL, HandL, UpperR, ForeR, HandR, ThighL, ShinL, FootL, ThighR, ShinR, FootR }
        public const int Bones = 16;
        // art/volley/players.py: the skeleton
        public const float HipsUp = 0.66f, ShoulderUp = 0.955f, ShoulderOut = 0.136f, Upper = 0.215f, Fore = 0.205f, HeadMiddle = 1.275f, Neck = 1.015f, Waist = 0.76f,
            LegOut = 0.078f, LegTop = 0.57f, Thigh = 0.255f, Shin = 0.25f, Ankle = 0.065f, Palm = 0.085f;

        public readonly PlayerLook Who;
        public readonly Transform Root;
        readonly Transform[] _bones = new Transform[Bones];
        readonly SkinnedMeshRenderer _near, _shade, _far;
        readonly Material _skin;
        bool _low;
        Look _look = (Look)(-1);
        float _blinkAt, _flash;

        readonly Vector3[] _foot = new Vector3[2], _from = new Vector3[2], _to = new Vector3[2];
        readonly float[] _step = { 1f, 1f }, _footYaw = new float[2], _yawFrom = new float[2], _yawTo = new float[2];
        bool _planted;
        float _runs, _stride;
        Vector3 _tail, _tailGo;
        bool _tailHangs;

        public VolleyFigure(VolleyKit kit, PlayerLook who, Transform parent)
        {
            Who = who;
            Root = new GameObject(who.Name).transform;
            Root.SetParent(parent, false);
            for (int i = 0; i < Bones; i++)
            {
                _bones[i] = new GameObject(((Bone)i).ToString()).transform;
                _bones[i].SetParent(Root, false);
            }
            _skin = new Material(kit.folk);
            Mesh near = MeshFor(kit, who, false), far = MeshFor(kit, who, true);
            _near = Renderer("Near", near, _skin);
            _shade = Renderer("Shade", far, kit.shadow);
            _far = Renderer("Far", far, _skin, kit.shadow);
            _far.enabled = false;
            Show(Look.Look);
            _blinkAt = Time.time + Random.Range(1f, 4f);
        }

        public void Destroy()
        {
            Object.Destroy(_skin);
            if (Root != null) Object.Destroy(Root.gameObject);
        }

        SkinnedMeshRenderer Renderer(string name, Mesh mesh, params Material[] materials)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root, false);
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = mesh;
            r.bones = _bones;
            r.rootBone = _bones[0];
            r.localBounds = new Bounds(new Vector3(0f, 0.1f, 0f), new Vector3(3.6f, 3.6f, 3.6f));
            r.quality = SkinQuality.Bone2;
            r.skinnedMotionVectors = false;
            r.sharedMaterials = materials;
            VolleyKit.Plain(r);
            return r;
        }

        public bool Visible { get => Root.gameObject.activeSelf; set { if (Root.gameObject.activeSelf != value) Root.gameObject.SetActive(value); } }

        /// <summary>The plainer twin (a third of the triangles): somebody small on the screen.</summary>
        public bool Low
        {
            get => _low;
            set
            {
                if (_low == value) return;
                _low = value;
                _near.enabled = _shade.enabled = !value;
                _far.enabled = value;
            }
        }

        static readonly int LookId = Shader.PropertyToID("_Look"), FlashId = Shader.PropertyToID("_Flash");

        void Show(Look look)
        {
            if (look == _look) return;
            _look = look;
            _skin.SetFloat(LookId, (float)look);
        }
        public Look Shown => _look;

        /// <summary>Their face; plain, they blink now and then.</summary>
        public void Feel(Look look)
        {
            if (look != Look.Look) { Show(look); return; }
            float t = Time.time - _blinkAt;
            Show(t > 0f && t < 0.12f ? Look.Blink : Look.Look);
            if (t > 0.12f) _blinkAt = Time.time + Random.Range(1.5f, 5f);
        }

        public void Flash(float much) => _flash = Mathf.Max(_flash, much);

        public Transform Of(Bone b) => _bones[(int)b];
        public Vector3 HeadAt => Of(Bone.Head).TransformPoint(new Vector3(0f, HeadMiddle - Neck, 0f));
        /// <summary>The middle of a palm.</summary>
        public Vector3 PalmAt(int side) => Of(side < 0 ? Bone.HandL : Bone.HandR).TransformPoint(new Vector3(side * Palm, 0f, 0f));

        /// <summary>The feet stand under the body again, wherever it is (a cut).</summary>
        public void Plant() { _planted = false; _tailHangs = false; _runs = 0f; }

        // ---- posed

        void Put(Bone b, Vector3 at, Quaternion turn)
        {
            _bones[(int)b].SetPositionAndRotation(at, turn);
        }
        void Stretch(Bone b, float much)
        {
            // (a limb's own way is x for the arms, y for the legs)
            _bones[(int)b].localScale = b is Bone.UpperL or Bone.ForeL or Bone.UpperR or Bone.ForeR ? new Vector3(much, 1f, 1f) : new Vector3(1f, much, 1f);
        }

        /// <summary>The turn that takes <paramref name="a0"/> to <paramref name="a"/> and <paramref name="b0"/> as near as may be to <paramref name="b"/>.</summary>
        static Quaternion Turn(Vector3 a0, Vector3 b0, Vector3 a, Vector3 b)
        {
            if (Vector3.Cross(a, b).sqrMagnitude < 1e-6f) b = Mathf.Abs(a.y) < 0.9f ? Vector3.up : Vector3.forward;
            return Quaternion.LookRotation(a, b) * Quaternion.Inverse(Quaternion.LookRotation(a0, b0));
        }

        public void Set(in PlayerPose p, float dt)
        {
            if (_flash > 0f)
            {
                _flash = Mathf.MoveTowards(_flash, 0f, dt * 5f);
                _skin.SetFloat(FlashId, _flash);
            }
            float speed = new Vector2(p.Run.x, p.Run.z).magnitude;
            _runs = Mathf.MoveTowards(_runs, p.Air ? 0f : Mathf.InverseLerp(0.7f, 1.9f, speed), dt * 6f);
            float length = Mathf.Lerp(0.30f, 0.62f, Mathf.InverseLerp(1f, 6f, speed));
            _stride += dt * Mathf.PI * speed / length;
            // (up on each foot, down between)
            float bob = _runs * (0.030f * Mathf.Cos(2f * _stride + 0.6f) - 0.030f);

            var yaw = Quaternion.Euler(0f, p.Yaw, 0f);
            var turn = yaw * p.Tip;
            var hips = p.At + Vector3.up * (HipsUp - p.Crouch + bob);
            var sway = Quaternion.Euler(0f, _runs * 9f * Mathf.Cos(_stride), 0f);
            Put(Bone.Hips, hips, turn * Quaternion.Euler(p.Torso.x * 0.30f, p.Torso.y * 0.35f, -p.Torso.z * 0.30f) * sway);
            var torso = Quaternion.Euler(0f, p.Torso.y, 0f) * Quaternion.Euler(p.Torso.x, 0f, -p.Torso.z) * Quaternion.Inverse(sway);
            var waist = hips + _bones[0].rotation * new Vector3(0f, Waist - HipsUp, 0f);
            var chest = turn * torso;
            Put(Bone.Chest, waist, chest);
            var neck = waist + chest * new Vector3(0f, Neck - Waist, 0f);
            var head = turn * (Quaternion.Slerp(Quaternion.identity, torso, 0.35f) * Quaternion.Euler(0f, p.Head.y, 0f) * Quaternion.Euler(p.Head.x, 0f, -p.Head.z));
            Put(Bone.Head, neck, head);
            Tail(neck, head, dt);

            // (the places the hands are given in: from under the feet, tipped with the body)
            var under = new Vector3(0f, HipsUp - p.Crouch, 0f);
            Vector3 World(Vector3 own) => hips + turn * (own - under);
            // running, the arms go against the legs
            float pump = _runs * 0.13f * Mathf.Sin(_stride);
            Arm(-1, waist, chest, turn, World(p.HandL + new Vector3(0f, Mathf.Abs(pump) * 0.4f, -pump)), p.PalmL, p.FingerL, p.ElbowL);
            Arm(1, waist, chest, turn, World(p.HandR + new Vector3(0f, Mathf.Abs(pump) * 0.4f, pump)), p.PalmR, p.FingerR, p.ElbowR);
            Legs(p, turn, hips, dt, length);
        }

        void Arm(int side, Vector3 waist, Quaternion chest, Quaternion turn, Vector3 hand, Vector3 palm, Vector3 finger, Vector3 elbowWay)
        {
            var own = new Vector3(side * ShoulderOut, ShoulderUp - Waist, 0f);
            var shoulder = waist + chest * own;
            // a shoulder goes along with its arm: up with a hand high up, ahead with one far ahead
            var reach = Quaternion.Inverse(chest) * (hand - shoulder);
            float far = reach.magnitude, whole = Upper + Fore - 0.004f;
            var give = far > 1e-4f ? reach / far * (0.050f * Mathf.InverseLerp(whole * 0.8f, whole * 1.12f, far)) : Vector3.zero;
            give.y = Mathf.Max(give.y, 0f) + 0.022f * Mathf.InverseLerp(0.1f, 0.4f, reach.y);
            shoulder += chest * give;
            var line = hand - shoulder;
            far = Mathf.Clamp(line.magnitude, 0.10f, whole * 1.16f);
            line = line.sqrMagnitude > 1e-6f ? line.normalized : turn * Vector3.forward;
            hand = shoulder + line * far;
            float stretch = Mathf.Max(1f, far / whole), a = Upper * stretch, f = Fore * stretch;
            float along = (a * a - f * f + far * far) / (2f * far);
            var pole = turn * elbowWay;
            pole -= line * Vector3.Dot(pole, line);
            if (pole.sqrMagnitude < 1e-4f) { pole = turn * new Vector3(side, -0.6f, -0.4f); pole -= line * Vector3.Dot(pole, line); }
            pole.Normalize();
            var elbow = shoulder + line * along + pole * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            var out0 = new Vector3(side, 0f, 0f);
            Put(side < 0 ? Bone.UpperL : Bone.UpperR, shoulder, Turn(out0, Vector3.back, elbow - shoulder, pole));
            Stretch(side < 0 ? Bone.UpperL : Bone.UpperR, stretch);
            Put(side < 0 ? Bone.ForeL : Bone.ForeR, elbow, Turn(out0, Vector3.back, hand - elbow, pole));
            Stretch(side < 0 ? Bone.ForeL : Bone.ForeR, stretch);
            // the hand bends at the wrist, not further than a hand does
            var fore = (hand - elbow).normalized;
            var fingers = Vector3.RotateTowards(fore, (turn * finger).normalized, 1.15f, 0f);
            Put(side < 0 ? Bone.HandL : Bone.HandR, hand, Turn(out0, Vector3.down, fingers, turn * palm));
        }

        void Legs(in PlayerPose p, Quaternion turn, Vector3 hips, float dt, float length)
        {
            var yaw = Quaternion.Euler(0f, p.Yaw, 0f);
            var way = new Vector3(p.Run.x, 0f, p.Run.z);
            way = way.sqrMagnitude > 0.01f ? way.normalized : Vector3.forward;
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                var joint = hips + turn * new Vector3(side * LegOut, LegTop - HipsUp, 0f);
                if (p.Air)
                {
                    var hang = i == 0 ? p.FootL : p.FootR;
                    var at = joint + turn * hang;
                    // (toes trail behind)
                    float back = Mathf.Clamp(-hang.z * 260f, -10f, 70f);
                    Leg(i, joint, at, turn, turn * Quaternion.Euler(back + 22f, side * 6f, 0f));
                    _planted = false;
                    continue;
                }
                var home = p.At + yaw * new Vector3(side * (LegOut + 0.030f + p.Apart), 0f, -side * (0.02f + p.Stride * 0.5f));
                if (!_planted) { _foot[i] = _from[i] = _to[i] = home; _footYaw[i] = _yawFrom[i] = _yawTo[i] = p.Yaw; _step[i] = 1f; if (i == 1) _planted = true; }
                // standing: a foot steps when the body has left it
                float off = Vector3.Distance(_foot[i], home), twist = Mathf.Abs(Mathf.DeltaAngle(_footYaw[i], p.Yaw));
                if (_step[i] >= 1f && (_step[1 - i] >= 1f || _step[1 - i] > 0.6f) && (off > 0.09f || twist > 24f) || off > 0.5f && _step[i] >= 1f)
                {
                    _from[i] = _foot[i];
                    _yawFrom[i] = _footYaw[i];
                    _step[i] = 0f;
                }
                float lift = 0f, heel = 0f;
                if (_step[i] < 1f)
                {
                    _to[i] = home + Vector3.ClampMagnitude(home - _from[i], 0.12f) * 0.3f;
                    _yawTo[i] = p.Yaw;
                    _step[i] = Mathf.Min(1f, _step[i] + dt * Mathf.Lerp(6.5f, 13f, Mathf.InverseLerp(0.1f, 0.6f, off)));
                    float s = _step[i], e = s * s * (3f - 2f * s);
                    _foot[i] = Vector3.Lerp(_from[i], _to[i], e);
                    _footYaw[i] = Mathf.LerpAngle(_yawFrom[i], _yawTo[i], e);
                    lift = Mathf.Sin(s * Mathf.PI) * 0.055f;
                    heel = 22f * (1f - s) * Mathf.Sin(s * Mathf.PI);
                }
                var foot = _foot[i];
                float footYaw = _footYaw[i];
                if (_runs > 0f)
                {
                    // running: on the sand it goes back under the body, off it it swings ahead
                    float a = _stride + i * Mathf.PI, swing = Mathf.Max(0f, -Mathf.Sin(a));
                    var run = p.At + yaw * (new Vector3(side * 0.062f, 0f, 0f) + way * (0.02f + 0.5f * length * Mathf.Cos(a)));
                    foot = Vector3.Lerp(foot, run, _runs);
                    footYaw = Mathf.LerpAngle(footYaw, p.Yaw, _runs);
                    lift = Mathf.Lerp(lift, swing * (0.07f + 0.20f * length), _runs);
                    heel = Mathf.Lerp(heel, 62f * swing * Mathf.Clamp01(0.7f - Mathf.Cos(a)) - 16f * Mathf.Max(0f, Mathf.Cos(a)) * (1f - swing), _runs);
                    if (_runs > 0.95f) { _foot[i] = run; _step[i] = 1f; _footYaw[i] = p.Yaw; }
                }
                foot.y = p.At.y + Ankle + lift;
                Leg(i, joint, foot, turn, Quaternion.Euler(heel, footYaw + side * 9f * (1f - 0.6f * _runs), 0f));
            }
        }

        void Leg(int i, Vector3 joint, Vector3 ankle, Quaternion turn, Quaternion foot)
        {
            var line = ankle - joint;
            const float whole = Thigh + Shin - 0.002f;
            float far = Mathf.Max(0.12f, line.magnitude), stretch = Mathf.Clamp(far / whole, 1f, 1.12f);
            line = line.normalized;
            if (far > whole * 1.12f) { far = whole * 1.12f; ankle = joint + line * far; }
            float a = Thigh * stretch, b = Shin * stretch, along = (a * a - b * b + far * far) / (2f * far);
            var front = turn * new Vector3(i == 0 ? -0.22f : 0.22f, 0f, 1f);
            var pole = front - line * Vector3.Dot(front, line);
            pole = pole.sqrMagnitude > 1e-4f ? pole.normalized : turn * Vector3.up;
            var knee = joint + line * along + pole * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            Bone t = i == 0 ? Bone.ThighL : Bone.ThighR, s = i == 0 ? Bone.ShinL : Bone.ShinR;
            Put(t, joint, Turn(Vector3.down, Vector3.forward, knee - joint, pole));
            Stretch(t, stretch);
            Put(s, knee, Turn(Vector3.down, Vector3.forward, ankle - knee, pole));
            Stretch(s, stretch);
            Put(i == 0 ? Bone.FootL : Bone.FootR, ankle, foot);
        }

        /// <summary>A pony tail swings behind (whoever has none has nothing on this bone).</summary>
        void Tail(Vector3 neck, Quaternion head, float dt)
        {
            var root = neck + head * new Vector3(0f, HeadMiddle + 0.16f - Neck, -0.20f);
            var rest = root + head * new Vector3(0f, -0.24f, -0.10f);
            if (!_tailHangs || (rest - _tail).sqrMagnitude > 1f) { _tail = rest; _tailGo = Vector3.zero; _tailHangs = true; }
            float left = Mathf.Min(dt, 0.05f);
            while (left > 0f)
            {
                float h = Mathf.Min(left, 0.012f);
                left -= h;
                _tailGo += ((rest - _tail) * 130f + Vector3.down * 2f - _tailGo * 9f) * h;
                _tail += _tailGo * h;
            }
            var d = _tail - root;
            var d0 = rest - root;
            var swing = Quaternion.FromToRotation(d0, Vector3.RotateTowards(d0, d, 1.1f, 0f));
            Put(Bone.Tail, root, swing * head);
        }

        // ---- put together

        static readonly Dictionary<string, Mesh> Made = new Dictionary<string, Mesh>();

        /// <summary>Where every bone is while players.blend's people stand in it, their arms out, palms down.</summary>
        static Vector3 Rest(Bone b)
        {
            Vector3 Side(int s, float x, float y) => new Vector3(s * x, y, 0f);
            return b switch
            {
                Bone.Hips => new Vector3(0f, HipsUp, 0f),
                Bone.Chest => new Vector3(0f, Waist, 0f),
                Bone.Head => new Vector3(0f, Neck, 0f),
                Bone.Tail => new Vector3(0f, HeadMiddle + 0.16f, -0.20f),
                Bone.UpperL => Side(-1, ShoulderOut, ShoulderUp),
                Bone.ForeL => Side(-1, ShoulderOut + Upper, ShoulderUp),
                Bone.HandL => Side(-1, ShoulderOut + Upper + Fore, ShoulderUp),
                Bone.UpperR => Side(1, ShoulderOut, ShoulderUp),
                Bone.ForeR => Side(1, ShoulderOut + Upper, ShoulderUp),
                Bone.HandR => Side(1, ShoulderOut + Upper + Fore, ShoulderUp),
                Bone.ThighL => Side(-1, LegOut, LegTop),
                Bone.ShinL => Side(-1, LegOut, LegTop - Thigh),
                Bone.FootL => Side(-1, LegOut, Ankle),
                Bone.ThighR => Side(1, LegOut, LegTop),
                Bone.ShinR => Side(1, LegOut, LegTop - Thigh),
                _ => Side(1, LegOut, Ankle),
            };
        }

        static Mesh MeshFor(VolleyKit kit, PlayerLook who, bool far)
        {
            string key = who.Key + (far ? "/far" : "");
            if (Made.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            var from = kit.MeshOf(kit.people, who.Name + (far ? " Far" : ""));
            mesh = new Mesh { name = key };
            if (from != null)
            {
                mesh.SetVertices(from.vertices);
                mesh.SetNormals(from.normals);
                var c = from.colors32;
                Color32 team = who.Team;
                for (int i = 0; i < c.Length; i++)
                {
                    if (c[i].a == VolleyRig.Team) c[i] = new Color32(team.r, team.g, team.b, VolleyRig.Cloth);
                    else if (c[i].a == VolleyRig.TeamDark) c[i] = new Color32((byte)(team.r * 0.82f), (byte)(team.g * 0.80f), (byte)(team.b * 0.82f), VolleyRig.Cloth);
                }
                mesh.SetColors(c);
                mesh.SetUVs(0, from.uv);
                mesh.SetTriangles(from.triangles, 0);
                mesh.boneWeights = from.boneWeights;
            }
            var poses = new Matrix4x4[Bones];
            for (int i = 0; i < Bones; i++) poses[i] = Matrix4x4.Translate(-Rest((Bone)i));
            mesh.bindposes = poses;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            Made[key] = mesh;
            return mesh;
        }
    }

    /// <summary>How a person made in Blender (art/volley/players.blend, exported as VolleyPlayers.fbx) becomes one of ours: which of their bones and materials is what.
    /// The import (Editor/VolleyArtImport.cs) bakes each into one mesh in this shape: a corner's colour is its material's, the colour's alpha says what stuff it is of
    /// (Tundu/VolleyFolk), the picture's place only the face and the number have.</summary>
    public static class VolleyRig
    {
        /// <summary>The names the skeleton's bones have in Blender, in <see cref="VolleyFigure.Bone"/>'s order.</summary>
        public static readonly string[] Bones = { "Hips", "Chest", "Head", "Tail", "UpperArm.L", "LowerArm.L", "Hand.L", "UpperArm.R", "LowerArm.R", "Hand.R", "UpperLeg.L", "LowerLeg.L", "Foot.L", "UpperLeg.R", "LowerLeg.R", "Foot.R" };
        public const byte Skin = 0, Hair = 16, Cloth = 32, Gloss = 48, Team = 80, TeamDark = 96;
        /// <summary>Where the picture of the faces is clear.</summary>
        public static readonly Vector2 Clear = new Vector2(0.998f, 0.002f);

        /// <summary>Which bone is meant (Unity writes "Hand.L" as "Hand_L" here and there); -1 = none of ours.</summary>
        public static int BoneOf(string name)
        {
            string n = name.Replace('_', '.');
            for (int i = 0; i < Bones.Length; i++) if (n.EndsWith(Bones[i], System.StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        static bool Has(string material, string word) => material.IndexOf(word, System.StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>What a material is of, by a word in its name; "Team" takes the team's colour.</summary>
        public static byte StuffOf(string material) =>
            Has(material, "Team") ? Has(material, "Dark") ? TeamDark : Team : Has(material, "Skin") || Has(material, "Face") ? Skin : Has(material, "Hair") ? Hair : Has(material, "Lens") ? Gloss : Cloth;

        /// <summary>It shows a part of the faces' picture.</summary>
        public static bool HasPicture(string material) => Has(material, "Face") || Has(material, "Number");
        public static bool IsFace(string material) => Has(material, "Face");
    }
}
