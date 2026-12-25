using MoveIt.Games.Blade;
using MoveIt.Motion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// Dueli!'s scene: a camera, the motion rig and <see cref="BladeGame"/> with its kit: art/blade's models, tools/blade's pictures and
    /// one material for each kind of thing (Games/Blade/Shaders). No lights: the sun is painted into the models. Menu: MoveIt / Build
    /// Blade Scene (also part of Build All Scenes).
    /// </summary>
    public static class BladeSceneBuilder
    {
        public const string ScenePath = "Assets/Games/Blade/Blade.unity";
        const string Art = "Assets/Games/Blade/Art/", Materials = "Assets/Games/Blade/Materials";

        [MenuItem("MoveIt/Build Blade Scene")]
        public static void BuildBladeScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.96f, 0.86f, 0.80f);
            cam.fieldOfView = 48f;
            cam.nearClipPlane = 0.10f;
            cam.farClipPlane = 900f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0f, 1.46f, -3.9f);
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
            Texture2D light = Texture("blade_light.png"), faces = Texture("blade_faces.png"), sky = Texture("blade_sky.png"), way = Texture("blade_ground.png");

            var body = New("BladeBody", "Tundu/BladeFolk");
            body.SetTexture("_Ball", light);
            body.SetTexture("_Decal", faces);
            var shadow = New("BladeShadow", "Tundu/BladeShadow");
            var ground = New("BladeGround", "Tundu/BladePlace");
            ground.EnableKeyword("_GROUND");
            ground.SetFloat("_Ground", 1f);
            ground.SetTexture("_Way", way);
            ground.SetVector("_Covers", new Vector4(1f / 10f, 1f / 18f, 0f, 0f));   // (art/blade/field.py NEAR_X, NEAR_Y)
            ground.SetFloat("_Stencil", 1f);
            var grass = New("BladeGrass", "Tundu/BladePlace");
            grass.EnableKeyword("_WIND");
            grass.SetFloat("_Wind", 1f);
            grass.SetFloat("_Cull", (float)CullMode.Off);
            var far = New("BladeFar", "Tundu/BladePlace");
            far.SetFloat("_Cull", (float)CullMode.Off);
            var dome = New("BladeSky", "Tundu/BladeSky");
            dome.SetTexture("_Clouds", sky);
            var thing = New("BladeThing", "Tundu/BladeFolk");
            thing.SetTexture("_Ball", light);
            thing.SetTexture("_Decal", faces);
            var effects = New("BladeFx", "Tundu/BladeFx");

            var game = new GameObject("Blade").AddComponent<BladeGame>();
            var g = new SerializedObject(game);
            void Give(string field, Object value)
            {
                var p = g.FindProperty("kit." + field);
                if (value == null) Debug.LogError($"[Blade] the scene's {field} is missing");
                p.objectReferenceValue = value;
            }
            Give("people", Model("BladePeople")); Give("field", Model("BladeField")); Give("things", Model("BladeThings"));
            Give("ui", Texture("blade_ui.png")); Give("cards", Texture("blade_cards.png"));
            Give("body", body); Give("shadow", shadow); Give("ground", ground); Give("grass", grass); Give("far", far); Give("sky", dome); Give("thing", thing); Give("effects", effects);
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
            Debug.Log("[Blade] scene built");
        }

        static GameObject Model(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Art + name + ".fbx");
        static Texture2D Texture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Art + name);

        static Material New(string name, string shader)
        {
            var s = Shader.Find(shader);
            if (s == null) Debug.LogError($"[Blade] no shader {shader}");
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
