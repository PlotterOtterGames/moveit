using MoveIt.Games.Iks;
using MoveIt.Motion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// Iks!'s scene: a camera, the motion rig and <see cref="IksGame"/> with its kit: art/iks's photo booth, tools/iks's paint and sheet, four materials
    /// (Games/Iks/Shaders), Pikturo!'s living paintbrush and what makes the camera's picture fit to look at. No lights. Menu: MoveIt / Build Iks Scene (also part of
    /// Build All Scenes).
    /// </summary>
    public static class IksSceneBuilder
    {
        public const string ScenePath = "Assets/Games/Iks/Iks.unity";
        const string Art = "Assets/Games/Iks/Art/", Materials = "Assets/Games/Iks/Materials", Paint = "Assets/Games/Paint/";

        [MenuItem("MoveIt/Build Iks Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 30f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.82f, 0.74f);
            camGo.AddComponent<AudioListener>();
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.white;
            RenderSettings.skybox = null;
            RenderSettings.fog = false;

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

            if (!AssetDatabase.IsValidFolder(Materials)) AssetDatabase.CreateFolder("Assets/Games/Iks", "Materials");
            var game = new GameObject("Iks").AddComponent<IksGame>();
            var g = new SerializedObject(game);
            g.FindProperty("cam").objectReferenceValue = cam;
            void Give(string field, Object value)
            {
                if (value == null) Debug.LogError($"[Iks] the scene's {field} is missing");
                g.FindProperty("kit." + field).objectReferenceValue = value;
            }
            Texture2D Picture(string file) => AssetDatabase.LoadAssetAtPath<Texture2D>(Art + file + ".png");
            Give("booth", Picture("iks_booth"));
            Give("lamps", Picture("iks_lamps"));
            Give("ink", Picture("iks_ink"));
            Give("sheet", Picture("iks_ui"));
            Give("picture", Mat("IksPicture", "Tundu/IksPicture"));
            var paint = Mat("IksInk", "Tundu/IksInk");
            paint.SetTexture("_MainTex", Picture("iks_ink"));
            Give("paint", paint);
            Give("sprite", Mat("IksSprite", "Tundu/IksSprite"));
            Give("print", Mat("IksPrint", "Tundu/IksPrint"));
            // Pikturo!'s character and its picture of the camera, as its own scene has them
            Give("pal", AssetDatabase.LoadAssetAtPath<GameObject>(Paint + "Art/PaintPal.fbx"));
            Give("palMaterial", AssetDatabase.LoadAssetAtPath<Material>(Paint + "Materials/PaintPal.mat"));
            Give("cameraClean", AssetDatabase.LoadAssetAtPath<Material>("Assets/Games/Dress/Materials/MirrorPrep.mat"));
            Give("cameraGrade", AssetDatabase.LoadAssetAtPath<Material>(Paint + "Materials/PaintCamera.mat"));
            g.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Iks] scene built");
        }

        /// <summary>Puts the scene among those of the build, without building the others anew.</summary>
        public static void BuildAndRegister()
        {
            Build();
            var all = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!all.Exists(s => s.path == ScenePath)) all.Insert(Mathf.Max(0, all.Count - 1), new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = all.ToArray();
            AssetDatabase.SaveAssets();
        }

        static Material Mat(string name, string shader)
        {
            string path = $"{Materials}/{name}.mat";
            var s = Shader.Find(shader);
            if (s == null) Debug.LogError($"[Iks] no shader {shader}");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(s);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = s;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
