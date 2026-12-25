using MoveIt.Games.Volley;
using MoveIt.Motion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// Volejboll!'s scene: a camera, the motion rig and <see cref="VolleyGame"/> with its kit: art/volley's models, tools/volley's pictures and
    /// one material for each kind of thing (Games/Volley/Shaders). No lights: the sun is painted into the models. Menu: MoveIt / Build
    /// Volley Scene (also part of Build All Scenes).
    /// </summary>
    public static class VolleySceneBuilder
    {
        public const string ScenePath = "Assets/Games/Volley/Volley.unity";
        const string Art = "Assets/Games/Volley/Art/", Materials = "Assets/Games/Volley/Materials";

        [MenuItem("MoveIt/Build Volley Scene")]
        public static void BuildVolleyScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.77f, 0.92f, 0.98f);
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.12f;
            cam.farClipPlane = 900f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0f, 2.95f, -11f);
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

            if (AssetDatabase.IsValidFolder(Materials)) AssetDatabase.DeleteAsset(Materials);   // (made anew: nothing of an older look left)
            EnsureFolder(Materials);
            Texture2D light = Texture("volley_light.png");

            var folk = New("VolleyFolk", "Tundu/VolleyFolk");
            folk.SetTexture("_Ball", light);
            folk.SetTexture("_Decal", Texture("volley_faces.png"));
            var ball = New("VolleyBall", "Tundu/VolleyFolk");
            ball.SetTexture("_Ball", light);
            ball.SetTexture("_Decal", Texture("volley_ball.png"));
            var shadow = New("VolleyShadow", "Tundu/VolleyShadow");
            var place = New("VolleyPlace", "Tundu/VolleyPlace");
            var far = New("VolleyFar", "Tundu/VolleyPlace");
            far.SetFloat("_Far", 1f);
            var watchers = New("VolleyWatchers", "Tundu/VolleyPlace");
            watchers.SetFloat("_Watch", 1f);
            watchers.EnableKeyword("_WATCH");
            var sand = New("VolleySand", "Tundu/VolleySand");
            sand.SetTexture("_Ground", Texture("volley_ground.png"));
            sand.SetTexture("_Grain", Texture("volley_sand.png"));
            var sea = New("VolleySea", "Tundu/VolleySea");
            sea.SetTexture("_Foam", Texture("volley_sea.png"));
            var sky = New("VolleySky", "Tundu/VolleySky");
            var net = New("VolleyNet", "Tundu/VolleyNet");
            var effects = New("VolleyFx", "Tundu/VolleyFx");

            var game = new GameObject("Volley").AddComponent<VolleyGame>();
            var g = new SerializedObject(game);
            void Give(string field, Object value)
            {
                var p = g.FindProperty("kit." + field);
                if (value == null) Debug.LogError($"[Volley] the scene's {field} is missing");
                p.objectReferenceValue = value;
            }
            Give("people", Model("VolleyPlayers")); Give("beach", Model("Beach")); Give("ui", Texture("volley_ui.png"));
            Give("folk", folk); Give("shadow", shadow); Give("ball", ball); Give("place", place); Give("far", far); Give("watchers", watchers); Give("sand", sand); Give("sea", sea); Give("sky", sky);
            Give("net", net); Give("effects", effects);
            g.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == ScenePath))
            {
                int debug = scenes.FindIndex(s => s.path.EndsWith("MotionDebug.unity"));
                scenes.Insert(debug >= 0 ? debug : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Volley] scene built");
        }

        static GameObject Model(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Art + name + ".fbx");
        static Texture2D Texture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Art + name);

        static Material New(string name, string shader)
        {
            var s = Shader.Find(shader);
            if (s == null) Debug.LogError($"[Volley] no shader {shader}");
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
