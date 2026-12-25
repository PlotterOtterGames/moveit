using MoveIt.Games.Space;
using MoveIt.Motion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// Yjet!'s scene (2026-12-24): a camera, the motion rig and <see cref="VoyageGame"/> with its art (art/space, tools/space) and one material for each kind of
    /// thing (Games/Space/Shaders). No lights: the shaders know where the sun is. Menu: MoveIt / Build Space Scene (also part of Build All Scenes).
    /// </summary>
    public static class SpaceSceneBuilder
    {
        public const string ScenePath = "Assets/Games/Space/Space.unity";
        const string Art = "Assets/Games/Space/Art/", Materials = "Assets/Games/Space/Materials", Runner = "Assets/Games/Runner/Art/";

        [MenuItem("MoveIt/Build Space Scene")]
        public static void BuildSpaceScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.035f, 0.12f);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 2400f;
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
            var overlay = motion.AddComponent<MotionDebugOverlay>();
            Set(overlay, "gestures", gestures);
            var so = new SerializedObject(overlay);
            so.FindProperty("fullScreen").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (AssetDatabase.IsValidFolder(Materials)) AssetDatabase.DeleteAsset(Materials);   // (made anew: nothing of an older look left)
            EnsureFolder(Materials);
            var faces = AssetDatabase.LoadAssetAtPath<Texture2DArray>(Art + "planet_faces.png");
            var ball = AssetDatabase.LoadAssetAtPath<Texture2D>(Runner + "vrapo_light.png");

            var world = New("YjetWorld", "Tundu/YjetWorld");
            world.SetTexture("_Faces", faces);
            world.SetTexture("_Dabs", Texture("yjet_dabs.png"));
            var thing = New("YjetThing", "Tundu/YjetThing");
            thing.enableInstancing = true;
            var toy = New("YjetToy", "Tundu/YjetToy");
            toy.SetTexture("_Ball", ball);
            var sky = New("YjetSky", "Tundu/YjetSky");
            var stars = New("YjetStars", "Tundu/YjetSky");
            stars.EnableKeyword("_STARS");
            stars.renderQueue = (int)RenderQueue.Geometry + 101;
            var air = New("YjetAir", "Tundu/YjetAir");
            var ring = New("YjetRing", "Tundu/YjetAir");
            ring.EnableKeyword("_RING");
            ring.SetTexture("_Bands", Texture("rings.png"));
            var glow = New("YjetGlow", "Tundu/YjetGlow");
            glow.SetTexture("_MainTex", Texture("yjet_fx.png"));
            var glass = New("YjetGlass", "Tundu/Glass");
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.None;

            var game = new GameObject("Yjet").AddComponent<VoyageGame>();
            var g = new SerializedObject(game);
            void Give(string field, Object value)
            {
                if (value == null) Debug.LogError($"[Space] the scene's {field} is missing");
                g.FindProperty("art." + field).objectReferenceValue = value;
            }
            Give("kit", AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Yjet.fbx"));
            Give("heights", AssetDatabase.LoadAssetAtPath<TextAsset>(Art + "planet_heights.bytes"));
            Give("faces", faces);
            Give("sheet", Texture("yjet_ui.png"));
            Give("thing", thing); Give("toy", toy); Give("sky", sky); Give("stars", stars);
            Give("air", air); Give("ring", ring); Give("glow", glow);
            g.FindProperty("glass").objectReferenceValue = glass;
            g.FindProperty("world").objectReferenceValue = world;
            g.FindProperty("sun").objectReferenceValue = sun;
            g.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Space] scene built");
        }

        static Texture2D Texture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Art + name);

        static Material New(string name, string shader)
        {
            var s = Shader.Find(shader);
            if (s == null) Debug.LogError($"[Space] no shader {shader}");
            var m = new Material(s);
            AssetDatabase.CreateAsset(m, $"{Materials}/{name}.mat");
            return m;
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
