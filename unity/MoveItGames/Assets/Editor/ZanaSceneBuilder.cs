using System.IO;
using MoveIt.Games.Fairy;
using MoveIt.Motion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// Zana!'s scene: a camera, the motion rig and <see cref="ZanaGame"/> with its kit: art/zana's models and pictures of the garden, tools/zana's light and
    /// sheet, her wings' picture, four materials (Games/Fairy/Shaders). No lights: the hours' light is in the pictures. Menu: MoveIt / Build Fairy Scene (also part of Build All Scenes).
    /// </summary>
    public static class ZanaSceneBuilder
    {
        public const string ScenePath = "Assets/Games/Fairy/Fairy.unity";
        const string Art = "Assets/Games/Fairy/Art/", Materials = "Assets/Games/Fairy/Materials";

        [MenuItem("MoveIt/Build Fairy Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.10f, 0.14f);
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
            AssetDatabase.CreateFolder("Assets/Games/Fairy", "Materials");

            var game = new GameObject("Zana").AddComponent<ZanaGame>();
            var g = new SerializedObject(game);
            g.FindProperty("cam").objectReferenceValue = cam;
            void Give(string field, Object value)
            {
                if (value == null) Debug.LogError($"[Zana] the scene's {field} is missing");
                g.FindProperty("kit." + field).objectReferenceValue = value;
            }
            var hours = new[] { "dusk", "night", "dawn" };
            foreach (var (list, file) in new[] { ("back", "zana_garden_"), ("front", "zana_front_") })
            {
                g.FindProperty("kit." + list).arraySize = hours.Length;
                for (int i = 0; i < hours.Length; i++) Give($"{list}.Array.data[{i}]", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + file + hours[i] + ".png"));
            }
            Give("zana", AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Zana.fbx"));
            Give("folk", AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Folk.fbx"));
            Give("light", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "zana_light.png"));
            var sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "zana_ui.png");
            Give("sheet", sheet);
            Give("plate", New("ZanaPlate", "Tundu/ZanaPlate"));
            Give("toy", New("ZanaToy", "Tundu/ZanaToy"));
            var ink = New("ZanaInk", "Tundu/ZanaInk");
            ink.SetTexture("_MainTex", sheet);
            Give("ink", ink);
            var wings = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "zana_wings.png");
            Give("wings", wings);
            var wing = New("ZanaWing", "Tundu/ZanaWing");
            wing.SetTexture("_MainTex", wings);
            Give("wing", wing);
            var cells = Cells(hours);
            var p = g.FindProperty("kit.frontCells");
            p.arraySize = cells.Length;
            for (int i = 0; i < cells.Length; i++) p.GetArrayElementAtIndex(i).boolValue = cells[i];
            g.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Zana] scene built");
        }

        /// <summary>Which cells of the garden's grid have anything before everybody, in any hour: only they are drawn over the picture (the rest would be blended for nothing).</summary>
        static bool[] Cells(string[] hours)
        {
            var cells = new bool[ZanaStage.Across * ZanaStage.Down];
            int on = 0;
            foreach (string h in hours)
            {
                var t = new Texture2D(2, 2);
                if (!t.LoadImage(File.ReadAllBytes(Art + "zana_front_" + h + ".png"))) continue;
                var c = t.GetPixels32();
                for (int y = 0; y < t.height; y++)
                    for (int x = 0; x < t.width; x++)
                    {
                        if (c[y * t.width + x].a < 3) continue;
                        // (and the cells beside it: the wind moves the picture a few pixels)
                        for (int k = -1; k <= 1; k++)
                            for (int q = -1; q <= 1; q++)
                                cells[Mathf.Clamp((y + q * 5) * ZanaStage.Down / t.height, 0, ZanaStage.Down - 1) * ZanaStage.Across + Mathf.Clamp((x + k * 5) * ZanaStage.Across / t.width, 0, ZanaStage.Across - 1)] = true;
                    }
                Object.DestroyImmediate(t);
            }
            foreach (bool b in cells) if (b) on++;
            Debug.Log($"[Zana] the front's picture fills {on} of {cells.Length} cells");
            return cells;
        }

        static Material New(string name, string shader)
        {
            var s = Shader.Find(shader);
            if (s == null) Debug.LogError($"[Zana] no shader {shader}");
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
}
