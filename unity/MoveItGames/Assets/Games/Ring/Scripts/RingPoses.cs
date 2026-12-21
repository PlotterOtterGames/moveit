using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Ring
{
    /// <summary>The numbers the camera AI gave for a bout, kept so that it can be played through the reader again: where the nose,
    /// shoulders, elbows, wrists and hips were, how sure the model was of them, and when. No picture is ever saved. <b>Off unless a
    /// file named <c>ring-poses.on</c> lies beside the game's saves</b>: put there by hand on a box whose people said yes (2026-12-17:
    /// the developer's own). Only while a bout runs, one file a bout (<c>ring-poses/</c>, the protocol's own format:
    /// docs/protocol.md), the newest <see cref="Bouts"/> of them, each at most <see cref="MostBytes"/>; nothing leaves the box by
    /// itself. The main thread only copies numbers: another one makes the text and writes it, a few seconds' worth at a time.</summary>
    public static class RingPoses
    {
        public const string Switch = "ring-poses.on", FolderName = "ring-poses";
        public const int Bouts = 12;
        public const long MostBytes = 5_000_000;

        static readonly Joint[] Kept =
        {
            Joint.Nose, Joint.LeftShoulder, Joint.RightShoulder, Joint.LeftElbow, Joint.RightElbow, Joint.LeftWrist, Joint.RightWrist,
            Joint.LeftHip, Joint.RightHip,
        };
        const int Each = 6, Samples = 90;  // 3 s of a 30 Hz camera

        sealed class Block
        {
            public readonly double[] Times = new double[Samples];
            public readonly float[] Fight = new float[Samples];
            public readonly float[] Numbers = new float[Samples * 9 * Each];
            public int Count;
        }

        static readonly object File_ = new object();
        static readonly Stack<Block> Free = new Stack<Block>();
        static readonly Queue<(Block, string, float)> Waiting = new Queue<(Block, string, float)>();
        static Block _now;
        static string _path;

        public static bool On => _path != null;

        /// <summary>A new bout: a new file, if they're kept at all. <paramref name="saves"/>: the folder of the game's saves.</summary>
        public static void Start(string opponent, string saves = null)
        {
            Stop();
            try
            {
                saves ??= Application.isEditor ? null : Application.persistentDataPath;
                if (saves == null || !File.Exists(Path.Combine(saves, Switch))) return;
                string folder = Path.Combine(saves, FolderName);
                Directory.CreateDirectory(folder);
                _path = Path.Combine(folder, $"{DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture)}_{opponent}.jsonl");
                ThreadPool.QueueUserWorkItem(_ => { lock (File_) OnlyTheNewest(folder); });
            }
            catch (Exception) { _path = null; }  // (no room, no access: the game goes on without)
        }

        static void OnlyTheNewest(string folder)
        {
            try
            {
                var files = Directory.GetFiles(folder, "*.jsonl");
                Array.Sort(files, StringComparer.Ordinal);
                for (int i = 0; i < files.Length - (Bouts - 1); i++) File.Delete(files[i]);
            }
            catch (Exception) { }
        }

        /// <summary>One camera sample, while the bout runs (<paramref name="fight"/>: its own time, the punch list's).</summary>
        public static void Add(Body body, float fight)
        {
            if (_path == null || body == null) return;
            if (_now == null)
                lock (Free) _now = Free.Count > 0 ? Free.Pop() : new Block();
            int n = _now.Count++;
            _now.Times[n] = body.SampleTime;
            _now.Fight[n] = fight;
            for (int i = 0, o = n * Kept.Length * Each; i < Kept.Length; i++, o += Each)
            {
                int j = (int)Kept[i];
                var p = body.Raw[j];
                var w = body.HasWorld ? body.RawWorld[j] : Vector3.zero;
                var to = _now.Numbers;
                to[o] = p.x;
                to[o + 1] = p.y;
                to[o + 2] = body.Visibility[j];
                to[o + 3] = w.x;
                to[o + 4] = w.y;
                to[o + 5] = w.z;
            }
            if (_now.Count == Samples) Write(body.Aspect);
            else _aspect = body.Aspect;
        }

        static float _aspect = 4f / 3f;

        /// <summary>The bout is over, or left.</summary>
        public static void Stop()
        {
            if (_now != null && _now.Count > 0) Write(_aspect);
            _path = null;
        }

        static void Write(float aspect)
        {
            lock (Waiting) Waiting.Enqueue((_now, _path, aspect));
            _now = null;
            // (whichever thread comes first writes the oldest: they mustn't overtake each other)
            ThreadPool.QueueUserWorkItem(_ =>
            {
                lock (File_)
                {
                    Block block;
                    string path;
                    float aspect_;
                    lock (Waiting) (block, path, aspect_) = Waiting.Dequeue();
                    try
                    {
                        if (!File.Exists(path) || new FileInfo(path).Length < MostBytes) File.AppendAllText(path, Text(block, aspect_));
                    }
                    catch (Exception) { }
                    block.Count = 0;
                    lock (Free) Free.Push(block);
                }
            });
        }

        /// <summary>Tests: everything handed over is in the files.</summary>
        public static void WaitUntilWritten()
        {
            for (int i = 0; i < 200; i++)
            {
                Thread.Sleep(10);
                ThreadPool.GetAvailableThreads(out int free, out int _);
                ThreadPool.GetMaxThreads(out int most, out int _);
                if (free == most) return;
            }
        }

        /// <summary>The protocol's packets (the picture's x from its left, y from its top; world joints), so that the PC's tools read
        /// them like any recording.</summary>
        static string Text(Block b, float aspect)
        {
            var c = CultureInfo.InvariantCulture;
            var s = new StringBuilder(b.Count * 700);
            var k = new float[Skeleton.JointCount * 4];
            var wk = new float[Skeleton.JointCount * 3];
            for (int n = 0; n < b.Count; n++)
            {
                for (int i = 0, o = n * Kept.Length * Each; i < Kept.Length; i++, o += Each)
                {
                    int j = (int)Kept[i];
                    k[j * 4] = 1f - b.Numbers[o] / aspect;
                    k[j * 4 + 1] = 1f - b.Numbers[o + 1];
                    k[j * 4 + 3] = b.Numbers[o + 2];
                    wk[j * 3] = -b.Numbers[o + 3];
                    wk[j * 3 + 1] = -b.Numbers[o + 4];
                    wk[j * 3 + 2] = b.Numbers[o + 5];
                }
                s.Append("{\"t\":").Append((b.Times[n] * 1000.0).ToString("0.0", c)).Append(",\"f\":").Append(b.Fight[n].ToString("0.00", c))
                    .Append(",\"a\":").Append(aspect.ToString("0.0000", c)).Append(",\"k\":[");
                for (int i = 0; i < k.Length; i++) { if (i > 0) s.Append(','); s.Append(k[i] == 0f ? "0" : k[i].ToString("0.0000", c)); }
                s.Append("],\"wk\":[");
                for (int i = 0; i < wk.Length; i++) { if (i > 0) s.Append(','); s.Append(wk[i] == 0f ? "0" : wk[i].ToString("0.000", c)); }
                s.Append("]}\n");
            }
            return s.ToString();
        }
    }
}
