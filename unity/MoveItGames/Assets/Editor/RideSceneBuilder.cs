using System.Collections.Generic;
using MoveIt.Games.Arcade;
using MoveIt.Motion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// Lunapark!'s scene: a camera, the motion rig and <see cref="RideGame"/> with its kit: art/ride's fair and things, tools/ride's pictures, Volejboll!'s people, Vrapo!'s Dino, one material for
    /// each kind of thing (Games/Arcade/Shaders). No lights: the sun is worked out into the models. Menu: MoveIt / Build Arcade Scene (also part of Build All Scenes).
    /// </summary>
    public static class RideSceneBuilder
    {
        public const string ScenePath = "Assets/Games/Arcade/Arcade.unity";
        const string Art = "Assets/Games/Arcade/Art/", Materials = "Assets/Games/Arcade/Materials", Volley = "Assets/Games/Volley/Art/", Runner = "Assets/Games/Runner/Art/";

        [MenuItem("MoveIt/Build Arcade Scene")]
        public static void BuildRideScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.72f, 0.88f, 0.97f);
            cam.fieldOfView = 44f;
            cam.nearClipPlane = 0.12f;
            cam.farClipPlane = 1500f;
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

            if (AssetDatabase.IsValidFolder(Materials)) AssetDatabase.DeleteAsset(Materials);   // (made anew: nothing of an older look left)
            AssetDatabase.CreateFolder("Assets/Games/Arcade", "Materials");
            Texture2D light = Get<Texture2D>(Volley + "volley_light.png");
            var place = New("RidePlace", "Tundu/RidePlace");
            var ground = New("RideGround", "Tundu/RideGround");
            ground.SetTexture("_Ground", Get<Texture2D>(Art + "ride_ground.png"));
            ground.SetTexture("_Light", Get<Texture2D>(Art + "ride_ground_light.png"));
            var hills = New("RideHills", "Tundu/RideFar");
            var clouds = New("RideClouds", "Tundu/RideFar");
            clouds.SetFloat("_Air", 0.38f);
            clouds.SetFloat("_Soft", 1f);
            var sea = New("RideSea", "Tundu/RideSea");
            sea.SetTexture("_Foam", Get<Texture2D>(Volley + "volley_sea.png"));
            var sky = New("RideSky", "Tundu/RideSky");
            var toy = New("RideToy", "Tundu/RideToy");
            toy.SetTexture("_Ball", light);
            var folk = New("RideFolk", "Tundu/VolleyFolk");
            folk.SetTexture("_Ball", light);
            folk.SetTexture("_Decal", Get<Texture2D>(Volley + "volley_faces.png"));
            var shadow = New("RideShadow", "Tundu/VolleyShadow");
            var dino = New("RideDino", "Tundu/VrapoToy");
            dino.SetTexture("_Ball", Get<Texture2D>(Runner + "vrapo_light.png"));
            var effects = New("RideFx", "Tundu/RideFx");

            var game = new GameObject("Ride").AddComponent<RideGame>();
            var g = new SerializedObject(game);
            void Give(string field, Object value)
            {
                var p = g.FindProperty("kit." + field);
                if (value == null) Debug.LogError($"[Ride] the scene's {field} is missing");
                p.objectReferenceValue = value;
            }
            Give("world", Get<TextAsset>(Art + "ride_world.bytes")); Give("things", Get<TextAsset>(Art + "ride_things.bytes")); Give("ui", Get<Texture2D>(Art + "ride_ui.png"));
            Give("people", Get<GameObject>(Volley + "VolleyPlayers.fbx")); Give("dino", Get<GameObject>(Runner + "Dino.fbx")); Give("dinoMoves", Get<RuntimeAnimatorController>(Runner + "Dino.controller"));
            Give("place", place); Give("ground", ground); Give("hills", hills); Give("clouds", clouds); Give("sea", sea); Give("sky", sky); Give("toy", toy);
            Give("folk", folk); Give("shadow", shadow); Give("dinoSkin", dino); Give("effects", effects);
            g.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == ScenePath))
            {
                int debug = scenes.FindIndex(s => s.path.EndsWith("MotionDebug.unity"));
                scenes.Insert(debug >= 0 ? debug : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Ride] scene built");
        }

        static T Get<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);

        static Material New(string name, string shader)
        {
            var s = Shader.Find(shader);
            if (s == null) Debug.LogError($"[Ride] no shader {shader}");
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
    }

    /// <summary>How the ride's pictures come in (art/ride/ground.py, tools/ride/hud.py): the ground's light is numbers, not colours.</summary>
    public sealed class RideArtImport : AssetPostprocessor
    {
        const string Folder = "Assets/Games/Arcade/Art/";
        public override uint GetVersion() => 1;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;
            var t = (TextureImporter)assetImporter;
            bool sheet = assetPath.EndsWith("_ui.png"), light = assetPath.EndsWith("_light.png");
            t.textureType = TextureImporterType.Default;
            t.filterMode = FilterMode.Bilinear;
            t.alphaSource = sheet ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            t.alphaIsTransparency = false;      // (the colour under the clear is already painted there)
            t.npotScale = TextureImporterNPOTScale.None;
            t.sRGBTexture = !light;
            t.wrapMode = TextureWrapMode.Clamp;
            t.mipmapEnabled = true;
            t.anisoLevel = sheet ? 1 : 4;
            t.maxTextureSize = 4096;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 4096, format = sheet ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6 });
        }
    }
}
