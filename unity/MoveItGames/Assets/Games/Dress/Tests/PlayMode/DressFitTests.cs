using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MoveIt.Games.Dress.Tests
{
    /// <summary>
    /// Every garment alone on a recorded person, at the very same moments: the recording runs up to a moment, the game holds still there and one look after
    /// another is photographed (as in the game; over the whole camera picture, so the real body shows beside the garment; alone on magenta, for measuring).
    /// Runs only with FIT_RUN (the folder), FIT_SENDER (the script) and FIT_MOMENTS set: unity/captures/dress-fit/work/fit.sh (pictures of a person at home:
    /// they stay in that folder, out of git).
    /// </summary>
    public class DressFitTests
    {
        const int MotionPort = 5015, VideoPort = 5018, ControlPort = 5019;
        Process _sender;
        DressGame _game;
        const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        T Get<T>(string name) => (T)typeof(DressGame).GetField(name, Any).GetValue(_game);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (Environment.GetEnvironmentVariable("FIT_RUN") == null) Assert.Ignore("no FIT_RUN");
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "TV");
            yield return null;
#endif
            foreach (var key in new[] { "dress.look", "dress.progress", "dress.rightHand" }) PlayerPrefs.DeleteKey(key);
            CameraFeed.VideoPort = VideoPort;
            CameraFeed.ControlPort = ControlPort;
            CameraFeed.RequestWidth = 1024;
            SceneManager.LoadScene("Dress");
            yield return null;
            yield return null;
            _game = Object.FindAnyObjectByType<DressGame>();
            var motion = MotionSystem.Instance;
            motion.enabled = false;
            typeof(MotionSystem).GetField("port", Any).SetValue(motion, MotionPort);
            motion.enabled = true;
            typeof(BodyHands).GetField("mouseFallback", Any).SetValue(BodyHands.Instance, false);
            typeof(DressGame).GetField("_introUntil", Any).SetValue(_game, 0f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_sender != null && !_sender.HasExited) _sender.Kill();
            _sender = null;
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            if (_game != null) Object.Destroy(_game.gameObject);
            yield return null;
            CameraFeed.VideoPort = 5006;
            CameraFeed.ControlPort = 5007;
            CameraFeed.RequestWidth = 640;
            foreach (var key in new[] { "dress.look", "dress.progress", "dress.rightHand" }) PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }

        /// <summary>"name=id+id": what is worn; "none" nothing.</summary>
        static List<(string name, int[] item, bool combo)> Looks()
        {
            var list = new List<(string, int[], bool)> { ("none", Empty(), false) };
            for (int s = 0; s < DressCatalog.SlotCount; s++)
                for (int k = 0; k < DressCatalog.Items[s].Length; k++)
                {
                    var one = Empty();
                    one[s] = k;
                    list.Add((DressCatalog.Items[s][k].Id, one, false));
                }
            foreach (var combo in (Environment.GetEnvironmentVariable("FIT_COMBOS") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var many = Empty();
                foreach (var id in combo.Split('+'))
                {
                    var item = DressCatalog.Find(id);
                    Assert.IsNotNull(item, id);
                    many[(int)item.Slot] = Array.IndexOf(DressCatalog.Items[(int)item.Slot], item);
                }
                list.Add((combo, many, true));
            }
            string only = Environment.GetEnvironmentVariable("FIT_ONLY");
            if (!string.IsNullOrEmpty(only)) list = list.Where(l => l.Item3 || l.Item1 == "none" || only.Split(',').Contains(l.Item1)).ToList();
            return list;
        }

        static int[] Empty() => Enumerable.Repeat(-1, DressCatalog.SlotCount).ToArray();

        [UnityTest, Timeout(600000)]
        public IEnumerator EveryGarment_OnTheRecordedPerson()
        {
            string run = Environment.GetEnvironmentVariable("FIT_RUN"), moments = Environment.GetEnvironmentVariable("FIT_MOMENTS");
            var plain = new HashSet<string>((Environment.GetEnvironmentVariable("FIT_NO_COMBOS") ?? "").Split(','));   // moments without the combinations
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
            string python = Path.Combine(repo, "motion-service-py/.venv/Scripts/python.exe");
            var specs = moments.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            _sender = Process.Start(new ProcessStartInfo(python, $"\"{Environment.GetEnvironmentVariable("FIT_SENDER")}\" \"{run}\" {MotionPort} {ControlPort} " +
                                                                 string.Join(" ", specs.Select(s => $"\"{s}\"")))
                { WorkingDirectory = Path.Combine(repo, "motion-service-py"), UseShellExecute = false, CreateNoWindow = true });
            var looks = Looks();
            var jobs = new List<Task>();
            var room = Get<Transform>("_pictureQuad").GetComponent<MeshRenderer>();
            var rawQuad = MakeRaw(room, out var rawMesh, out var rawMaterial);
            var magenta = new Texture2D(1, 1, TextureFormat.RGB24, false);
            magenta.SetPixel(0, 0, Color.magenta);
            magenta.Apply();
            var shot = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            Assert.AreEqual(1920, Screen.width);
            int left = 330, width = 1260;       // the middle of the screen
            for (int k = 0; k < specs.Length; k++)
            {
                string seg = Path.Combine(run, $"seg_{k}.txt");
                float deadline = Time.realtimeSinceStartup + 60f;
                while (!File.Exists(seg) && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.IsTrue(File.Exists(seg), "the sender started segment " + k);
                var lines = File.ReadAllLines(seg);
                var head = lines[0].Split(' ');
                string name = head[0];
                double wall0 = double.Parse(head[1], CultureInfo.InvariantCulture), t0 = double.Parse(head[2], CultureInfo.InvariantCulture), at = double.Parse(head[3], CultureInfo.InvariantCulture);
                var times = lines.Skip(1).Select(l => l.Split(' ')).Select(p => (i: int.Parse(p[0]), t: double.Parse(p[1], CultureInfo.InvariantCulture))).ToArray();
                double clip = 0;
                deadline = Time.realtimeSinceStartup + 20f;
                while (Time.realtimeSinceStartup < deadline)
                {
                    clip = (_game.Feed.CaptureTime - wall0) / 1000.0 + t0;
                    if (clip >= at - 0.018 && !_game.ShowingDoll) break;
                    yield return null;
                }
                int frame = times.OrderBy(p => Math.Abs(p.t - clip)).First().i;
                UnityEngine.Debug.Log($"[Test] {name}: clip {clip:0.000} s, frame {frame}, doll {_game.ShowingDoll}, crop {_game.Crop}, T {_game.Pose.T:0}");
                Assert.IsFalse(_game.ShowingDoll, name);
                _game.enabled = false;
                _game.Feed.enabled = false;
                foreach (var ps in Object.FindObjectsByType<ParticleSystemRenderer>(FindObjectsSortMode.None)) ps.enabled = false;
                var toWorld = (Matrix4x4)typeof(DressGame).GetMethod("ToWorld", Any).Invoke(_game, null);
                var motion = Get<OutfitMotion>("_motion");
                var person = _game.Outfit.Person;
                float imageAspect = Get<float>("_imageAspect");
                Texture gamePicture = person.GetTexture("_BaseMap");
                var raw = new Texture2D(2, 2);
                raw.LoadImage(File.ReadAllBytes(Path.Combine(run, $"raw_{name}_{frame}.jpg")));
                raw.wrapMode = TextureWrapMode.Clamp;
                var crop = _game.Crop;
                float u0 = 1f - crop.xMin / imageAspect, u1 = u0 - crop.width / imageAspect;
                rawMesh.uv = new[] { new Vector2(u0, crop.yMin), new Vector2(u1, crop.yMin), new Vector2(u0, crop.yMax), new Vector2(u1, crop.yMax) };
                WriteMoment(Path.Combine(run, $"moment_{name}.json"), clip, frame, toWorld, imageAspect);
                var look = new DressLook();
                float[] flash = new float[DressCatalog.SlotCount], pop = Enumerable.Repeat(1f, DressCatalog.SlotCount).ToArray();
                float ambient = Shader.GetGlobalFloat("_TunduAmbientOn");
                var keep = new[] { "_Black", "_Shoulder", "_Saturation", "_Sharp" }.Select(p => (p, v: person.GetFloat(p))).ToArray();
                Vector4 warm = person.GetVector("_Warm");
                foreach (var (lookName, item, combo) in looks)
                {
                    if (combo && plain.Contains(name)) continue;
                    look.Clear();
                    for (int s = 0; s < item.Length; s++) look.Item[s] = item[s];
                    for (int kind = 0; kind < 3; kind++)
                    {
                        if (kind == 2 && lookName == "none") continue;
                        bool real = kind == 1;
                        rawQuad.enabled = kind > 0;
                        room.enabled = kind == 0;
                        rawMaterial.SetTexture("_BaseMap", real ? raw : magenta);
                        person.SetTexture("_BaseMap", real ? raw : gamePicture);
                        foreach (var (p, v) in keep) person.SetFloat(p, !real ? v : p == "_Saturation" ? 1f : 0f);
                        person.SetVector("_Warm", real ? new Vector4(1f, 1f, 1f, 0f) : warm);
                        Shader.SetGlobalFloat("_TunduAmbientOn", real ? 0f : ambient);
                        _game.Outfit.Build(look, _game.Pose, motion, flash, pop, false, kind == 2 ? 0f : 1f, toWorld);
                        yield return new WaitForEndOfFrame();
                        shot.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0, false);
                        var bytes = Crop(shot.GetRawTextureData<byte>(), Screen.width, Screen.height, left, width, kind == 2 ? 2 : 1, out int w, out int h);
                        string file = Path.Combine(run, $"{name}__{lookName}__{(kind == 0 ? "game" : real ? "real" : "mask")}" + (kind == 2 ? ".png" : ".jpg"));
                        int kk = kind;
                        jobs.Add(Task.Run(() => File.WriteAllBytes(file, kk == 2
                            ? ImageConversion.EncodeArrayToPNG(bytes, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8_SRGB, (uint)w, (uint)h)
                            : ImageConversion.EncodeArrayToJPG(bytes, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8_SRGB, (uint)w, (uint)h, 0, 93))));
                        if (jobs.Count > 40)
                        {
                            Task.WaitAll(jobs.ToArray());
                            jobs.Clear();
                        }
                    }
                }
                person.SetTexture("_BaseMap", gamePicture);
                foreach (var (p, v) in keep) person.SetFloat(p, v);
                person.SetVector("_Warm", warm);
                Shader.SetGlobalFloat("_TunduAmbientOn", ambient);
                rawQuad.enabled = false;
                room.enabled = true;
                Object.Destroy(raw);
                _game.enabled = true;
                _game.Feed.enabled = true;
                File.WriteAllText(Path.Combine(run, $"done_{k}.txt"), "ok");
            }
            Task.WaitAll(jobs.ToArray());
        }

        MeshRenderer MakeRaw(MeshRenderer room, out Mesh mesh, out Material material)
        {
            var go = new GameObject("The whole camera picture");
            go.transform.position = room.transform.position;
            go.transform.localScale = room.transform.localScale;
            mesh = new Mesh { vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) } };
            mesh.uv = new Vector2[4];
            mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material = new Material(room.sharedMaterial);
            material.SetColor("_VignetteColor", Color.clear);
            r.enabled = false;
            return r;
        }

        static byte[] Crop(Unity.Collections.NativeArray<byte> from, int w, int h, int left, int width, int step, out int ow, out int oh)
        {
            ow = width / step;
            oh = h / step;
            var to = new byte[ow * oh * 3];
            for (int y = 0; y < oh; y++)
            {
                if (step == 1)
                {
                    Unity.Collections.NativeArray<byte>.Copy(from, (y * w + left) * 3, to, y * ow * 3, ow * 3);
                    continue;
                }
                for (int x = 0; x < ow; x++)
                    for (int c = 0; c < 3; c++) to[(y * ow + x) * 3 + c] = from[(y * step * w + left + x * step) * 3 + c];
            }
            return to;
        }

        /// <summary>The pose at the moment, in the pictures' own pixels (1260 x 1080, y down).</summary>
        void WriteMoment(string file, double clip, int frame, Matrix4x4 toWorld, float imageAspect)
        {
            var p = _game.Pose;
            string F(float v) => v.ToString("0.0000", CultureInfo.InvariantCulture);
            string P(Vector2 v)
            {
                Vector3 q = toWorld.MultiplyPoint3x4(v);
                return $"[{F(q.x - 330f)},{F(1080f - q.y)}]";
            }
            float k = toWorld.m00;
            var b = new StringBuilder("{");
            b.Append($"\"clip\":{clip.ToString("0.000", CultureInfo.InvariantCulture)},\"frame\":{frame},\"T\":{F(p.T * k)},\"yaw\":{F(p.Yaw * Mathf.Rad2Deg)},\"headYaw\":{F(p.HeadYaw * Mathf.Rad2Deg)},");
            b.Append($"\"headRoll\":{F(p.HeadRoll * Mathf.Rad2Deg)},\"headScale\":{F(p.HeadScale * k)},\"frontShoulderHalf\":{F(p.FrontShoulderHalf * k)},\"frontHipHalf\":{F(p.FrontHipHalf * k)},");
            b.Append($"\"skull\":{P(p.SkullCenter)},\"headCenter\":{P(p.HeadCenter)},\"crop\":[{F(_game.Crop.xMin)},{F(_game.Crop.yMin)},{F(_game.Crop.width)},{F(_game.Crop.height)}],\"imageAspect\":{F(imageAspect)},");
            b.Append("\"J\":[" + string.Join(",", p.J.Select(P)) + "],\"seen\":[" + string.Join(",", p.Seen.Select(F)) + "]}");
            File.WriteAllText(file, b.ToString());
        }
    }
}
