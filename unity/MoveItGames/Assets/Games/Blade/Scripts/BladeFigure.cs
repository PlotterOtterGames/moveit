using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Blade
{
    /// <summary>How somebody stands just now. Places in their own frame (x their right, y up from the floor, z ahead; metres), for a
    /// body of size 1; <see cref="At"/> and <see cref="Yaw"/> in the world.</summary>
    public struct FolkPose
    {
        public Vector3 At;
        public float Yaw;
        /// <summary>The body turned as a whole about its hips (a fall), before the yaw.</summary>
        public Quaternion Tumble;
        /// <summary>Its feet off the ground: they hang and kick.</summary>
        public bool Air;
        /// <summary>Hips down (m); the torso forward, turned (to the right), aside (degrees); the head the same.</summary>
        public float Crouch;
        public Vector3 Torso, Head;
        public Vector3 HandR, HandL;
        /// <summary>The blade's way and its edge's.</summary>
        public Vector3 Blade, Edge;
        /// <summary>Feet further apart: one before the other (a lunge).</summary>
        public float Stride;
        /// <summary>The sword is in the left hand.</summary>
        public bool Left;
        /// <summary>Sat down on the ground (0..1): the legs before it.</summary>
        public float Sit;
        /// <summary>The sword is out of its hand: here, turned like this (the world's own places).</summary>
        public bool Loose;
        public Vector3 SwordAt;
        public Quaternion SwordTurn;

        public static FolkPose Standing(Vector3 at, float yaw) => new FolkPose
        {
            At = at, Yaw = yaw, Tumble = Quaternion.identity, HandR = new Vector3(0.21f, 0.62f, 0.14f), HandL = new Vector3(-0.22f, 0.60f, 0.10f),
            Blade = new Vector3(0.1f, -0.35f, 0.9f), Edge = Vector3.down,
        };
    }

    public enum FolkFace { Look, Blink, Hurt, Glad }

    /// <summary>Every bone's place at one moment (the replay's film).</summary>
    public sealed class FolkFrame
    {
        public readonly Vector3[] At = new Vector3[BladeFigure.Bones];
        public readonly Quaternion[] Turn = new Quaternion[BladeFigure.Bones];
        public readonly float[] Stretch = new float[BladeFigure.Bones];
        public FolkFace Face;
        public void Lerp(FolkFrame a, FolkFrame b, float t)
        {
            for (int i = 0; i < At.Length; i++)
            {
                At[i] = Vector3.LerpUnclamped(a.At[i], b.At[i], t);
                Turn[i] = Quaternion.Slerp(a.Turn[i], b.Turn[i], t);
                Stretch[i] = Mathf.Lerp(a.Stretch[i], b.Stretch[i], t);
            }
            Face = a.Face;
        }
    }

    /// <summary>
    /// One of Dueli!'s people as drawn: their model from art/blade/people.blend and their sword in one skinned mesh: one draw, one more
    /// for the shadow on the ground. <see cref="Set"/> poses it: hands where they're
    /// told, the elbows find their place, the feet step after the body by themselves.
    /// </summary>
    public sealed class BladeFigure
    {
        /// <summary>How much longer than it is a leg may be drawn.</summary>
        const float LegGives = 1.06f;
        public enum Bone { Hips, Torso, Head, UpperL, ForeL, HandL, UpperR, ForeR, HandR, ThighL, ShinL, FootL, ThighR, ShinR, FootR, Sword }
        public const int Bones = 16;
        // art/blade/people.py: the skeleton
        const float HipsUp = 0.58f, ShoulderUp = 0.305f, ShoulderOut = 0.118f, Upper = 0.19f, Fore = 0.19f, HeadUp = 0.60f, LegOut = 0.076f, LegDown = 0.10f, Thigh = 0.20f, Shin = 0.20f, Ankle = 0.075f, FootOut = 0.108f;
        const float Size = 1f;
        /// <summary>The blade's own length from the hand (m).</summary>
        public const float BladeLength = 1f;

        public readonly FolkLook Look;
        public readonly Transform Root;
        readonly Transform[] _bones = new Transform[Bones];
        readonly SkinnedMeshRenderer _body;
        readonly Material _skin;
        FolkFace _face = (FolkFace)(-1);
        float _blinkAt, _flash;

        // the feet: where they stand in the world, where they're going
        readonly Vector3[] _foot = new Vector3[2], _from = new Vector3[2], _to = new Vector3[2];
        readonly float[] _step = { 1f, 1f }, _footYaw = new float[2], _yawFrom = new float[2], _yawTo = new float[2];
        bool _planted;
        /// <summary>A foot came down this frame, hard enough to hear (0..1), and where.</summary>
        public float Tread { get; private set; }
        public Vector3 TreadAt { get; private set; }

        public BladeFigure(BladeKit kit, FolkLook look, Transform parent)
        {
            Look = look;
            Root = new GameObject(look.Name).transform;
            Root.SetParent(parent, false);
            for (int i = 0; i < Bones; i++)
            {
                _bones[i] = new GameObject(((Bone)i).ToString()).transform;
                _bones[i].SetParent(Root, false);
            }
            _skin = new Material(kit.body);
            _body = Renderer("Body", MeshFor(kit, look));
            _body.sharedMaterials = new[] { _skin, kit.shadow };
            Face(FolkFace.Look);
            _blinkAt = Time.time + Random.Range(1f, 4f);
        }

        public void Destroy()
        {
            Object.Destroy(_skin);
            if (Root != null) Object.Destroy(Root.gameObject);
        }

        SkinnedMeshRenderer Renderer(string name, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root, false);
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = mesh;
            r.bones = _bones;
            r.rootBone = _bones[0];
            r.localBounds = new Bounds(new Vector3(0f, 0.2f, 0f), new Vector3(3.4f, 3.6f, 3.4f));
            r.quality = SkinQuality.Bone2;
            r.skinnedMotionVectors = false;
            BladeKit.Plain(r);
            return r;
        }

        public bool Visible { get => Root.gameObject.activeSelf; set { if (Root.gameObject.activeSelf != value) Root.gameObject.SetActive(value); } }

        static readonly int TileId = Shader.PropertyToID("_Tile"), FlashId = Shader.PropertyToID("_Flash");

        public void Face(FolkFace face)
        {
            if (face == _face) return;
            _face = face;
            var tile = new Vector4(1f, 1f, (int)face * 0.25f, 0f);   // (blade_faces.png: a column each)
            _skin.SetVector(TileId, tile);
        }

        public FolkFace Shown => _face;

        /// <summary>Its own face: it blinks now and then unless something shows on it.</summary>
        public void Feel(FolkFace face)
        {
            if (face != FolkFace.Look) { Face(face); return; }
            float t = Time.time - _blinkAt;
            Face(t > 0f && t < 0.12f ? FolkFace.Blink : FolkFace.Look);
            if (t > 0.12f) _blinkAt = Time.time + Random.Range(1.5f, 5f);
        }

        public void Flash(float strength) => _flash = Mathf.Max(_flash, strength);

        // ---- where things are

        public Transform Of(Bone b) => _bones[(int)b];
        public Vector3 HeadAt => Of(Bone.Head).position;
        public Vector3 ChestAt => Of(Bone.Torso).TransformPoint(new Vector3(0f, 0.20f, 0.10f));
        public Vector3 HiltAt => Of(Bone.Sword).position;
        public Vector3 TipAt => Of(Bone.Sword).TransformPoint(new Vector3(0f, 0f, BladeLength));

        // ---- posed

        /// <summary>Its feet stand under it again, wherever it is (a new round, a cut).</summary>
        public void Plant() => _planted = false;

        public void Set(in FolkPose p, float dt)
        {
            if (_flash > 0f || dt <= 0f)
            {
                _flash = Mathf.MoveTowards(_flash, 0f, dt * 5f);
                _skin.SetFloat(FlashId, _flash);
            }
            const float size = Size;
            var yaw = Quaternion.Euler(0f, p.Yaw, 0f);
            var turn = yaw * p.Tumble;
            var hips = p.At + Vector3.up * ((HipsUp - p.Crouch) * size);
            float crouch = p.Crouch;
            // (the frame everything of the body hangs in: its own places from the floor, turned about the hips)
            Vector3 World(Vector3 own) => hips + turn * ((own - Vector3.up * (HipsUp - crouch)) * size);
            Put(Bone.Hips, hips, turn * Quaternion.Euler(p.Torso.x * 0.25f, p.Torso.y * 0.35f, -p.Torso.z * 0.25f));
            var torso = Quaternion.Euler(0f, p.Torso.y, 0f) * Quaternion.Euler(p.Torso.x, 0f, -p.Torso.z);
            Put(Bone.Torso, hips, turn * torso);
            var neck = hips + turn * (torso * new Vector3(0f, 0.375f, 0f)) * size;
            var head = Quaternion.Slerp(Quaternion.identity, torso, 0.35f) * Quaternion.Euler(0f, p.Head.y, 0f) * Quaternion.Euler(p.Head.x, 0f, -p.Head.z);
            Put(Bone.Head, neck + turn * (head * new Vector3(0f, HeadUp - 0.375f, 0f)) * size, turn * head);

            Arm(-1, World, turn, torso, hips, p.HandL, p.Left ? p.Blade : (Vector3?)null, p.Edge, size);
            Arm(1, World, turn, torso, hips, p.HandR, p.Left ? (Vector3?)null : p.Blade, p.Edge, size);
            if (p.Loose) Put(Bone.Sword, p.SwordAt, p.SwordTurn);
            Legs(p, turn, hips, size, dt);
        }

        void Put(Bone b, Vector3 at, Quaternion turn, float stretch = 1f)
        {
            var t = _bones[(int)b];
            t.SetPositionAndRotation(at, turn);
            t.localScale = new Vector3(Size, Size * stretch, Size);
        }

        /// <summary>The turn that takes a limb's -y along <paramref name="d"/>.</summary>
        static Quaternion Hanging(Vector3 d, Vector3 front)
        {
            var y = -d.normalized;
            var z = front - y * Vector3.Dot(front, y);
            if (z.sqrMagnitude < 1e-5f) z = Vector3.Cross(y, Vector3.right);
            return Quaternion.LookRotation(z.normalized, y);
        }

        /// <summary>Which way an elbow points for an arm along <paramref name="line"/> (the body's own frame): down, out, a little back.</summary>
        static Vector3 Pole(int side, Vector3 line)
        {
            var p = new Vector3(side * 0.75f, -1f, -0.35f);
            return (p - line * Vector3.Dot(p, line)).normalized;
        }

        void Arm(int side, System.Func<Vector3, Vector3> world, Quaternion turn, Quaternion torso, Vector3 hips, Vector3 hand, Vector3? blade, Vector3 edge, float size)
        {
            var shoulder = hips + turn * (torso * new Vector3(side * ShoulderOut, ShoulderUp, 0f)) * size;
            var to = world(hand);
            var line = to - shoulder;
            float far = Mathf.Clamp(line.magnitude, 0.09f * size, 0.62f * size);
            line = line.sqrMagnitude > 1e-6f ? line.normalized : turn * Vector3.forward;
            to = shoulder + line * far;
            float whole = (Upper + Fore - 0.008f) * size, stretch = Mathf.Max(1f, far / whole);
            float a = Upper * size * stretch, f = Fore * size * stretch;
            float along = (a * a - f * f + far * far) / (2f * far);
            var pole = turn * Pole(side, Quaternion.Inverse(turn) * line);
            var elbow = shoulder + line * along + pole * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            var front = turn * Vector3.forward;
            // (both turned the way the elbow points: the sleeve doesn't wring at the elbow)
            Put(side < 0 ? Bone.UpperL : Bone.UpperR, shoulder, Hanging(elbow - shoulder, pole), stretch);
            Put(side < 0 ? Bone.ForeL : Bone.ForeR, elbow, Hanging(to - elbow, pole), stretch);
            var up = (elbow - to).normalized;
            Vector3 z;
            if (blade.HasValue)
            {
                z = (turn * blade.Value).normalized;
                var e = turn * edge;
                e -= z * Vector3.Dot(e, z);
                if (e.sqrMagnitude < 1e-4f) e = Mathf.Abs(z.y) < 0.95f ? Vector3.up - z * z.y : front - z * Vector3.Dot(front, z);
                Put(Bone.Sword, to, Quaternion.LookRotation(z, e.normalized));
            }
            else
            {
                z = turn * new Vector3(-side * 0.2f, 0.1f, 1f);
                z = (z - up * Vector3.Dot(z, up) * 0.6f).normalized;
            }
            // the glove's cuff always round the forearm; the fist turned about it as the grip lies
            z -= up * Vector3.Dot(z, up);
            if (z.sqrMagnitude < 1e-4f) z = Vector3.Cross(up, turn * Vector3.right);
            Put(side < 0 ? Bone.HandL : Bone.HandR, to, Quaternion.LookRotation(z.normalized, up));
        }

        void Legs(in FolkPose p, Quaternion turn, Vector3 hips, float size, float dt)
        {
            Tread = 0f;
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                var joint = hips + turn * new Vector3(side * LegOut, -LegDown, 0f) * size;
                Vector3 foot;
                float footYaw;
                if (p.Air)
                {
                    // hanging, kicking a little
                    float k = Time.time * 13f + i * Mathf.PI;
                    foot = joint + turn * new Vector3(side * 0.05f, -0.34f, 0.10f * Mathf.Sin(k)) * size;
                    footYaw = p.Yaw;
                    _planted = false;
                    Leg(i, joint, foot, turn, turn * Quaternion.Euler(24f + 18f * Mathf.Sin(k), side * 10f, 0f), size);
                    continue;
                }
                var yaw = Quaternion.Euler(0f, p.Yaw, 0f);
                var home = p.At + yaw * new Vector3(side * (FootOut + 0.02f + 0.07f * p.Sit), 0f, -side * (0.035f + p.Stride * 0.5f) * (1f - p.Sit) + 0.36f * p.Sit) * size;
                if (!_planted) { _foot[i] = _from[i] = _to[i] = home; _footYaw[i] = _yawFrom[i] = _yawTo[i] = p.Yaw; _step[i] = 1f; if (i == 1) _planted = true; }
                float off = Vector3.Distance(_foot[i], home) / size, twist = Mathf.Abs(Mathf.DeltaAngle(_footYaw[i], p.Yaw));
                if (_step[i] >= 1f)
                {
                    bool other = _step[1 - i] >= 1f || _step[1 - i] > 0.55f;
                    if (other && (off > 0.10f || twist > 24f) || off > 0.42f)
                    {
                        _from[i] = _foot[i];
                        _yawFrom[i] = _footYaw[i];
                        _step[i] = 0f;
                    }
                }
                float lift = 0f;
                if (_step[i] < 1f)
                {
                    // (it goes where it'll be needed: past its home, the way the body is going)
                    _to[i] = home + Vector3.ClampMagnitude(home - _from[i], 0.14f * size) * 0.35f;
                    _yawTo[i] = p.Yaw;
                    float quick = Mathf.Lerp(6.2f, 13f, Mathf.InverseLerp(0.1f, 0.7f, off));
                    _step[i] = Mathf.Min(1f, _step[i] + dt * quick);
                    float s = _step[i], e = s * s * (3f - 2f * s);
                    _foot[i] = Vector3.Lerp(_from[i], _to[i], e);
                    _footYaw[i] = Mathf.LerpAngle(_yawFrom[i], _yawTo[i], e);
                    lift = Mathf.Sin(s * Mathf.PI) * Mathf.Min(0.10f, 0.03f + Vector3.Distance(_from[i], _to[i]) * 0.25f) * size;
                    if (s >= 1f) { Tread = Mathf.Clamp01(Vector3.Distance(_from[i], _foot[i]) / 0.5f); TreadAt = _foot[i]; }
                }
                // a lunge goes further in five pictures than a step does: the foot behind is taken along, no leg grows longer
                var flat = _foot[i] - joint;
                flat.y = 0f;
                float drop = joint.y - (p.At.y + Ankle * size + lift), whole = (Thigh + Shin) * LegGives * size;
                float reach = Mathf.Sqrt(Mathf.Max(0.0144f * size * size, whole * whole - drop * drop)), far = flat.magnitude;
                if (far > reach)
                {
                    var pull = flat * (reach / far - 1f);
                    _foot[i] += pull;
                    _from[i] += pull;
                    lift = Mathf.Max(lift, Mathf.Min(0.05f * size, pull.magnitude * 0.4f));
                }
                foot = _foot[i] + Vector3.up * (p.At.y - _foot[i].y + Ankle * size + lift);
                footYaw = _footYaw[i] + side * 12f;
                Leg(i, joint, foot, turn, Quaternion.Euler(lift > 0f ? 26f * lift / 0.1f * (1f - _step[i]) : 0f, footYaw, 0f), size);
            }
        }

        void Leg(int i, Vector3 joint, Vector3 ankle, Quaternion turn, Quaternion foot, float size)
        {
            var line = ankle - joint;
            float far = Mathf.Max(0.05f, line.magnitude), whole = (Thigh + Shin - 0.004f) * size, stretch = Mathf.Max(1f, far / whole);
            line /= far;
            float a = Thigh * size * stretch, b = Shin * size * stretch;
            float along = (a * a - b * b + far * far) / (2f * far);
            var front = turn * new Vector3(i == 0 ? -0.15f : 0.15f, 0f, 1f);
            var pole = (front - line * Vector3.Dot(front, line)).normalized;
            var knee = joint + line * along + pole * Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            Put(i == 0 ? Bone.ThighL : Bone.ThighR, joint, Hanging(knee - joint, front), stretch);
            Put(i == 0 ? Bone.ShinL : Bone.ShinR, knee, Hanging(ankle - knee, front), stretch);
            // (the shoe's own origin is 0.05 over its sole)
            Put(i == 0 ? Bone.FootL : Bone.FootR, ankle - foot * Vector3.up * ((Ankle - 0.05f) * size), foot);
        }

        // ---- the film

        public void Keep(FolkFrame f)
        {
            for (int i = 0; i < Bones; i++)
            {
                _bones[i].GetPositionAndRotation(out f.At[i], out f.Turn[i]);
                f.Stretch[i] = _bones[i].localScale.y;
            }
            f.Face = _face;
        }

        public void Show(FolkFrame f)
        {
            for (int i = 0; i < Bones; i++)
            {
                _bones[i].SetPositionAndRotation(f.At[i], f.Turn[i]);
                _bones[i].localScale = new Vector3(Size, f.Stretch[i], Size);
            }
            Face(f.Face);
        }

        // ---- put together

        static readonly Dictionary<string, Mesh> Made = new Dictionary<string, Mesh>();
        static Matrix4x4[] _rest;

        /// <summary>Where every bone is while people.blend's people stand in it, their arms out (<see cref="BladeRig"/>).</summary>
        static Matrix4x4[] Rest()
        {
            if (_rest != null) return _rest;
            var at = new Vector3[Bones];
            var turn = new Quaternion[Bones];
            for (int i = 0; i < Bones; i++) turn[i] = Quaternion.identity;
            at[(int)Bone.Hips] = at[(int)Bone.Torso] = new Vector3(0f, HipsUp, 0f);
            at[(int)Bone.Head] = new Vector3(0f, HipsUp + HeadUp, 0f);
            for (int s = -1; s <= 1; s += 2)
            {
                int o = s < 0 ? 0 : (int)Bone.UpperR - (int)Bone.UpperL, l = s < 0 ? 0 : (int)Bone.ThighR - (int)Bone.ThighL;
                var shoulder = new Vector3(s * ShoulderOut, HipsUp + ShoulderUp, 0f);
                var along = Vector3.right * s;
                var pole = Pole(s, along);
                at[(int)Bone.UpperL + o] = shoulder;
                at[(int)Bone.ForeL + o] = shoulder + along * Upper;
                at[(int)Bone.HandL + o] = shoulder + along * (Upper + Fore);
                turn[(int)Bone.UpperL + o] = turn[(int)Bone.ForeL + o] = Hanging(along, pole);
                turn[(int)Bone.HandL + o] = Quaternion.LookRotation(Vector3.forward, -along);
                var hip = new Vector3(s * LegOut, HipsUp - LegDown, 0f);
                at[(int)Bone.ThighL + l] = hip;
                at[(int)Bone.ShinL + l] = hip + Vector3.down * Thigh;
                at[(int)Bone.FootL + l] = new Vector3(s * LegOut, 0.05f, 0f);
            }
            at[(int)Bone.Sword] = at[(int)Bone.HandR];
            _rest = new Matrix4x4[Bones];
            for (int i = 0; i < Bones; i++) _rest[i] = Matrix4x4.TRS(at[i], turn[i], Vector3.one);
            return _rest;
        }

        static Mesh MeshFor(BladeKit kit, FolkLook look)
        {
            string key = look.Key;
            if (Made.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            var at = new List<Vector3>();
            var normal = new List<Vector3>();
            var colour = new List<Color32>();
            var uv = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var corners = new List<int>();
            var person = kit.MeshOf(kit.people, look.Name);
            if (person != null)
            {
                at.AddRange(person.vertices); normal.AddRange(person.normals); colour.AddRange(person.colors32); uv.AddRange(person.uv); weights.AddRange(person.boneWeights);
                corners.AddRange(person.triangles);
            }
            var sword = string.IsNullOrEmpty(look.Sword) ? null : kit.MeshOf(kit.people, look.Sword);
            if (sword != null)
            {
                int from = at.Count;
                var rest = Rest()[(int)Bone.Sword];
                var v = sword.vertices; var n = sword.normals; var c = sword.colors32;
                Color32 team = look.Team;
                for (int i = 0; i < v.Length; i++)
                {
                    at.Add(rest.MultiplyPoint3x4(v[i]));
                    normal.Add(rest.MultiplyVector(n[i]));
                    colour.Add(c[i].a == BladeRig.Team ? new Color32(team.r, team.g, team.b, BladeRig.StuffOf("Blade")) : c[i]);
                    uv.Add(BladeRig.NoFace);
                    weights.Add(new BoneWeight { boneIndex0 = (int)Bone.Sword, weight0 = 1f });
                }
                foreach (int t in sword.triangles) corners.Add(from + t);
            }
            mesh = new Mesh { name = key };
            mesh.SetVertices(at);
            mesh.SetNormals(normal);
            mesh.SetColors(colour);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(corners, 0);
            mesh.boneWeights = weights.ToArray();
            var poses = new Matrix4x4[Bones];
            for (int i = 0; i < Bones; i++) poses[i] = Rest()[i].inverse;
            mesh.bindposes = poses;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            Made[key] = mesh;
            return mesh;
        }
    }

    /// <summary>
    /// How a person made in Blender (art/blade/people.blend, exported as BladePeople.fbx) becomes one of ours: which of their bones and
    /// materials is what. The import (Editor/BladeArtImport.cs) bakes each into one mesh in this shape: a corner's colour is its
    /// material's, the colour's alpha says what stuff it is of (Tundu/BladeFolk), the picture's place only the face has.
    /// </summary>
    public static class BladeRig
    {
        /// <summary>The names the skeleton's bones have in Blender, in <see cref="BladeFigure.Bone"/>'s order.</summary>
        public static readonly string[] Bones = { "Hips", "Chest", "Head", "UpperArm.L", "LowerArm.L", "Hand.L", "UpperArm.R", "LowerArm.R", "Hand.R", "UpperLeg.L", "LowerLeg.L", "Foot.L", "UpperLeg.R", "LowerLeg.R", "Foot.R" };
        /// <summary>A sword's part that takes its owner's colour.</summary>
        public const byte Team = 80;
        /// <summary>Where the faces' picture is clear.</summary>
        public static readonly Vector2 NoFace = new Vector2(0.002f, 0.998f);

        /// <summary>Which bone is meant (Unity writes "Hand.L" as "Hand_L" here and there); -1 = none of ours.</summary>
        public static int BoneOf(string name)
        {
            string n = name.Replace('_', '.');
            for (int i = 0; i < Bones.Length; i++) if (n.EndsWith(Bones[i], System.StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        /// <summary>What a material is of, by a word in its name: skin, face, hair, shoes or a blade shine a little each their way; anything else is cloth.</summary>
        public static byte StuffOf(string material)
        {
            bool Has(string s) => material.IndexOf(s, System.StringComparison.OrdinalIgnoreCase) >= 0;
            return Has("Team") ? Team : Has("Skin") || Has("Face") ? (byte)0 : Has("Hair") ? (byte)16 : Has("Blade") || Has("Metal") || Has("Shoe") ? (byte)48 : (byte)32;
        }
        public static bool IsFace(string material) => material.IndexOf("Face", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
