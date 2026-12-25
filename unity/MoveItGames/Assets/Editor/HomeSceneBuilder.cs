using System.Linq;
using MoveIt.Motion;
using MoveIt.Shell;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.EditorTools
{
    /// <summary>The home screen's scene: a flat camera, the motion rig and <see cref="MainMenu"/> with its kit (art/home's pictures, tools/home's sheet and letters, three materials). Menu: MoveIt / Build Home Scene.</summary>
    public static class HomeSceneBuilder
    {
        const string Art = "Assets/Shell/Art/", Materials = "Assets/Shell/Materials";

        [MenuItem("MoveIt/Build Home Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(0f, 540f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 540f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 30f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = HomePaint.Night;
            camGo.AddComponent<AudioListener>();
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.white;
            RenderSettings.skybox = null;
            RenderSettings.fog = false;

            var motion = new GameObject("Motion");
            motion.AddComponent<MotionSystem>();
            var gestures = motion.AddComponent<BodyGestures>();
            Set(motion.AddComponent<BodyInput>(), "gestures", gestures);
            motion.AddComponent<BodyHands>();
            var overlay = motion.AddComponent<MotionDebugOverlay>();
            Set(overlay, "gestures", gestures);
            var so = new SerializedObject(overlay);
            so.FindProperty("fullScreen").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (!AssetDatabase.IsValidFolder(Materials)) AssetDatabase.CreateFolder("Assets/Shell", "Materials");
            var menu = new GameObject("Menu").AddComponent<MainMenu>();
            var m = new SerializedObject(menu);
            m.FindProperty("cam").objectReferenceValue = cam;
            Texture2D Picture(string file) => AssetDatabase.LoadAssetAtPath<Texture2D>(Art + file + ".png");
            void Give(string field, Object value)
            {
                if (value == null) Debug.LogError($"[Home] the scene's {field} is missing");
                m.FindProperty("kit." + field).objectReferenceValue = value;
            }
            Give("sheet", Picture("home_ui"));
            Give("cards", Picture("home_cards"));
            Give("stills", Picture("home_stills"));
            Give("shelf", Picture("home_shelf"));
            Give("font", AssetDatabase.LoadAssetAtPath<Font>("Assets/Shell/Resources/Home/TunduRounded.ttf"));
            Give("world", Mat("HomeWorld", "Tundu/HomeWorld", null));
            Give("card", Mat("HomeCard", "Tundu/HomeCard", Picture("home_cards")));
            Give("figure", Mat("HomeFigure", "Tundu/HomeFigure", Picture("home_stills")));
            var worlds = m.FindProperty("kit.worlds");
            var all = HomePictures.All.Select(f => Picture("home_world_" + f.Game)).ToArray();
            worlds.arraySize = all.Length;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) Debug.LogError($"[Home] the world of {HomePictures.All[i].Game} is missing");
                worlds.GetArrayElementAtIndex(i).objectReferenceValue = all[i];
            }
            m.ApplyModifiedPropertiesWithoutUndo();
            // the same sheet and letters for what the box shows over a game (SystemScreen)
            const string systemPath = "Assets/Shell/Resources/Home/SystemKit.asset";
            var system = AssetDatabase.LoadAssetAtPath<SystemKit>(systemPath);
            if (system == null) AssetDatabase.CreateAsset(system = ScriptableObject.CreateInstance<SystemKit>(), systemPath);
            system.kit = new HomeKit { sheet = Picture("home_ui"), shelf = Picture("home_ui"), font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Shell/Resources/Home/TunduRounded.ttf") };
            EditorUtility.SetDirty(system);
            EditorSceneManager.SaveScene(scene, MoveItSceneBuilder.MenuScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Home] scene built");
        }

        static Material Mat(string name, string shader, Texture picture)
        {
            string path = $"{Materials}/{name}.mat";
            var s = Shader.Find(shader);
            if (s == null) Debug.LogError($"[Home] no shader {shader}");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(s);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = s;
            if (picture != null) m.SetTexture("_MainTex", picture);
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
