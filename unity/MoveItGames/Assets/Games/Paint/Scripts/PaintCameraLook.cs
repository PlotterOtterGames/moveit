using System;
using MoveIt.Games.Dress;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MoveIt.Games.Paint
{
    /// <summary>
    /// The camera's picture as Pikturo! paints on it: its grain taken out and the light on the player measured by Vishu!'s <see cref="MirrorLook"/>, then brightened
    /// and its colours put right (Hidden/Tundu/PaintCamera). Done once per camera frame at the camera's own size, not per screen pixel per frame.
    /// </summary>
    public sealed class PaintCameraLook : IDisposable
    {
        readonly MirrorLook _clean;
        readonly Material _grade;
        readonly Mesh _quad;
        readonly CommandBuffer _cmd = new CommandBuffer { name = "Paint camera picture" };
        RenderTexture _small, _shown;
        long _frame = long.MinValue;

        public PaintCameraLook(Material clean, Material grade)
        {
            _clean = new MirrorLook(clean);
            _grade = new Material(grade);
            _quad = new Mesh { name = "Paint camera quad" };
            _quad.SetVertices(new[] { new Vector3(0, 0), new Vector3(1, 0), new Vector3(1, 1), new Vector3(0, 1) });
            _quad.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            _quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
        }

        /// <summary>The picture to show. <paramref name="face"/>: where the player's face is in it, <paramref name="shown"/>: the part on the screen (both in
        /// the camera's own texture coordinates).</summary>
        public Texture Show(CameraFeed feed, Vector2 face, Rect shown)
        {
            if (feed.CaptureTime == _frame && _shown != null && _shown.IsCreated()) return _shown;
            _frame = feed.CaptureTime;
            if (_small == null)
            {
                _small = new RenderTexture(64, 48, 0, RenderTextureFormat.ARGB32)
                {
                    name = "Paint camera, small", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                };
                _small.Create();
            }
            Graphics.Blit(feed.Texture, _small);
            _clean.Meter(_small, face, 0.08f);
            _clean.NewFrame(feed.Texture, feed.CaptureTime, shown);
            var picture = _clean.Picture;
            if (picture == null) return feed.Texture;
            if (_shown == null || _shown.width != picture.width || _shown.height != picture.height)
            {
                if (_shown != null) _shown.Release();
                _shown = new RenderTexture(picture.width, picture.height, 0, RenderTextureFormat.ARGB32) { name = "Paint camera, shown", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                _shown.Create();
            }
            _grade.SetTexture("_MainTex", picture);
            _cmd.Clear();
            _cmd.SetRenderTarget(_shown);
            _cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(0f, 1f, 0f, 1f, -1f, 1f));
            _cmd.DrawMesh(_quad, Matrix4x4.identity, _grade, 0, 0);
            Graphics.ExecuteCommandBuffer(_cmd);
            return _shown;
        }

        public void Dispose()
        {
            _clean.Dispose();
            if (_small != null) _small.Release();
            if (_shown != null) _shown.Release();
            Object.Destroy(_grade);
            Object.Destroy(_quad);
            _cmd.Release();
        }
    }
}
