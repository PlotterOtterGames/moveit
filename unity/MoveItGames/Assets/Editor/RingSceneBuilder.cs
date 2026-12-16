using MoveIt.Games.Ring;
using MoveIt.Motion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// Boks!'s scene (2026-12-14), bare bones: a camera, a light, the motion rig and <see cref="RingGame"/> with five plain
    /// URP materials (the person's boxer see-through, Wii's). The game builds its primitives itself. Menu: MoveIt / Build
    /// Ring Scene (also part of Build All Scenes).
    /// </summary>
    public static class RingSceneBuilder
    {
        public const string ScenePath = "Assets/Games/Ring/Ring.unity";
        const string Materials = "Assets/Games/Ring/Materials";

        [MenuItem("MoveIt/Build Ring Scene")]
        public static void BuildRingScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.1f, 0.11f, 0.16f);
            cam.fieldOfView = 35f;
            cam.nearClipPlane = 0.05f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0.16f, 2.35f, -1.9f);

            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.None;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.47f, 0.52f);

            var motion = new GameObject("Motion");
            motion.AddComponent<MotionSystem>();
            var gestures = motion.AddComponent<BodyGestures>();
            var input = motion.AddComponent<BodyInput>();
            Set(input, "gestures", gestures);
            motion.AddComponent<BodyHands>();
            var overlay = motion.AddComponent<MotionDebugOverlay>();
            Set(overlay, "gestures", gestures);
            var so = new SerializedObject(overlay);
            so.FindProperty("fullScreen").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            EnsureFolder(Materials);
            var game = new GameObject("Ring").AddComponent<RingGame>();
            Set(game, "playerBody", Lit("RingPlayer", new Color(0.35f, 0.65f, 1f, 0.13f), transparent: true));
            Set(game, "playerGlove", Lit("RingPlayerGlove", new Color(0.15f, 0.45f, 1f)));
            Set(game, "opponentBody", Lit("RingOpponent", new Color(0.85f, 0.72f, 0.6f)));
            Set(game, "opponentGlove", Lit("RingOpponentGlove", new Color(0.9f, 0.15f, 0.15f)));
            Set(game, "floor", Lit("RingFloor", new Color(0.32f, 0.38f, 0.5f), flat: true));

            EditorSceneManager.SaveScene(scene, ScenePath);
            // in the build's scene list (Build All Scenes writes the whole list; this keeps a lone rebuild playable)
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == ScenePath))
            {
                int debug = scenes.FindIndex(s => s.path.EndsWith("MotionDebug.unity"));
                scenes.Insert(debug >= 0 ? debug : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Simple materials: URP's full Lit took ~9 ms of a frame on the box for the floor alone (2026-12-16), and this
        /// game needs its 60 frames. <paramref name="flat"/>: no light at all (the floor).</summary>
        static Material Lit(string name, Color color, bool transparent = false, bool flat = false)
        {
            var shader = Shader.Find(flat ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Simple Lit");
            string path = $"{Materials}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.shader != shader) mat.shader = shader;
            mat.SetColor("_BaseColor", color);
            mat.DisableKeyword("_SPECGLOSSMAP");
            mat.DisableKeyword("_SPECULAR_COLOR");
            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }
    }
}
