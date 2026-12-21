using MoveIt.Games.Blade;
using MoveIt.Motion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// Dueli!'s scene (2026-12-16), bare bones: a camera, a light, the motion rig and <see cref="BladeGame"/> with plain
    /// materials (the person's duellist see-through, Wii's); the game builds its primitives itself. Menu: MoveIt / Build Blade
    /// Scene (also part of Build All Scenes).
    /// </summary>
    public static class BladeSceneBuilder
    {
        public const string ScenePath = "Assets/Games/Blade/Blade.unity";
        const string Materials = "Assets/Games/Blade/Materials";

        [MenuItem("MoveIt/Build Blade Scene")]
        public static void BuildBladeScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.75f, 0.95f);
            cam.fieldOfView = 48f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 200f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0.3f, 2.9f, -4.9f);
            camGo.transform.LookAt(new Vector3(0f, 0.95f, 2.3f));

            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.None;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.5f, 0.52f, 0.56f);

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
            var game = new GameObject("Blade").AddComponent<BladeGame>();
            Set(game, "playerBody", Lit("BladePlayer", new Color(0.35f, 0.62f, 1f, 0.3f), transparent: true));
            Set(game, "opponentBody", Lit("BladeOpponent", new Color(0.9f, 0.4f, 0.35f)));
            Set(game, "sword", Lit("BladeSword", new Color(0.85f, 0.88f, 0.95f)));
            Set(game, "platform", Lit("BladePlatform", new Color(0.92f, 0.92f, 0.9f)));
            Set(game, "edge", Lit("BladeEdge", new Color(0.82f, 0.36f, 0.3f)));
            Set(game, "water", Lit("BladeWater", new Color(0.16f, 0.5f, 0.8f), flat: true));

            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == ScenePath))
            {
                int debug = scenes.FindIndex(s => s.path.EndsWith("MotionDebug.unity"));
                scenes.Insert(debug >= 0 ? debug : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Simple materials (URP's Simple Lit, or Unlit for the water): the box's GPU pays for every layer.</summary>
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
                mat.SetFloat("_SrcBlend", (float)BlendMode.One);
                mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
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
