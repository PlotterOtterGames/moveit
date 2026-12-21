using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;

namespace MoveIt.Games.Ring
{
    /// <summary>The punches of the last bouts as the camera read them, and what came of them, as text beside the game's saves
    /// (<c>ring-punches.txt</c>, at most ~300 KB; each line starts with the bout's seconds; hands in torso lengths): the box's own log rolls over within minutes, and "my swing wasn't read" can only be
    /// looked into with what was read. No pictures, no skeleton; nothing leaves the box. Written by another thread, a few seconds'
    /// worth at a time: the box's storage takes tens of milliseconds now and then.</summary>
    static class RingLog
    {
        const long Most = 300_000;
        const float Every = 3f;
        static readonly StringBuilder Waiting = new StringBuilder();
        static readonly Queue<string> Written = new Queue<string>();
        static readonly object File_ = new object();
        static string _path;
        static float _since;

        public static void Start(string what)
        {
            if (Application.isEditor) return;
            _path = Path.Combine(Application.persistentDataPath, "ring-punches.txt");
            Add($"---- {DateTime.Now:yyyy-MM-dd HH:mm:ss} {what}");
        }

        public static void Add(string line)
        {
            if (_path == null) return;
            if (Waiting.Length == 0) _since = Time.unscaledTime;
            Waiting.Append(line).Append('\n');
        }

        /// <summary>Every frame; <paramref name="now"/>: write whatever waits (the game is being left).</summary>
        public static void Step(bool now = false)
        {
            if (_path == null || Waiting.Length == 0 || !now && Time.unscaledTime - _since < Every) return;
            string path = _path;
            lock (Written) Written.Enqueue(Waiting.ToString());
            Waiting.Clear();
            // (whichever thread comes first writes the oldest)
            ThreadPool.QueueUserWorkItem(_ =>
            {
                lock (File_)
                {
                    string text;
                    lock (Written) text = Written.Dequeue();
                    try
                    {
                        if (File.Exists(path) && new FileInfo(path).Length > Most) File.Delete(path);
                        File.AppendAllText(path, text);
                    }
                    catch (Exception) { }  // (no room, no access: the game goes on without)
                }
            });
        }
    }
}
