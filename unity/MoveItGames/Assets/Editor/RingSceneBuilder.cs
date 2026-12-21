using MoveIt.Games.Ring;
using MoveIt.Motion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// Boks!'s scene (2026-12-14; its look 2026-12-17): a camera, the motion rig and <see cref="RingGame"/> with its art
    /// (Games/Ring/Art, made by art/ring and tools/ring) and the materials it makes its own from. No lights: everything is lit
    /// by a picture (Tundu/RingShine) or painted light (Tundu/RingHall). The game builds the ring itself. Menu: MoveIt / Build
    /// Ring Scene (also part of Build All Scenes).
    /// </summary>
    public static class RingSceneBuilder
    {
        public const string ScenePath = "Assets/Games/Ring/Ring.unity";
        const string Materials = "Assets/Games/Ring/Materials", Art = "Assets/Games/Ring/Art/";

        [MenuItem("MoveIt/Build Ring Scene")]
        public static void BuildRingScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 60f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = new Vector3(0.04f, 1.3f, -3.34f);
            RenderSettings.skybox = null;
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
            Set(game, "art.boxers", AssetDatabase.LoadAssetAtPath<GameObject>(Art + "RingBoxers.fbx"));
            Set(game, "art.arena", AssetDatabase.LoadAssetAtPath<GameObject>(Art + "RingArena.fbx"));
            Set(game, "art.sheet", Texture("ring_ui"));
            Set(game, "art.shine", Shine("RingShine", face: false, ghost: false));
            Set(game, "art.face", Shine("RingFace", face: true, ghost: false));
            Set(game, "art.ghost", Shine("RingGhost", face: false, ghost: true));
            Set(game, "art.ghostFace", Shine("RingGhostFace", face: true, ghost: true));
            Set(game, "art.depth", Asset("RingDepth", Shader.Find("Tundu/RingDepth"), Ghosts - 50));
            Set(game, "art.hall", Hall("RingHall", people: false, lamps: false));
            Set(game, "art.people", Hall("RingPeople", people: true, lamps: false));
            Set(game, "art.lamps", Hall("RingLamps", people: false, lamps: true));
            // the effects in the world go before the see-through boxer: they show through it, and its depth doesn't hide them
            Set(game, "art.effects", Fx("RingFx", CompareFunction.LessEqual, Ghosts - 100));
            Set(game, "art.screenEffects", Fx("RingFxScreen", CompareFunction.Always, Ghosts + 100));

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

        /// <summary>Where the person's see-through boxer is drawn.</summary>
        const int Ghosts = (int)RenderQueue.Transparent;

        static Texture2D Texture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Art + name + ".png");

        /// <summary>Lit by the light ball; with a painted face; see-through (thinner by its colour's alpha, its shine not).</summary>
        static Material Shine(string name, bool face, bool ghost)
        {
            var mat = Asset(name, Shader.Find("Tundu/RingShine"), ghost ? Ghosts : -1);
            mat.SetTexture("_Ball", Texture("ring_light"));
            mat.SetTexture("_Decal", face ? Texture("ring_faces") : null);
            mat.SetFloat("_UseDecal", face ? 1f : 0f);
            if (face) mat.EnableKeyword("_DECAL"); else mat.DisableKeyword("_DECAL");
            mat.SetFloat("_Src", (float)BlendMode.One);
            mat.SetFloat("_Dst", (float)(ghost ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            mat.SetFloat("_ZWrite", ghost ? 0f : 1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>The canvas and the hall, the people in it, the lamps that glow (added).</summary>
        static Material Hall(string name, bool people, bool lamps)
        {
            var mat = Asset(name, Shader.Find("Tundu/RingHall"), lamps ? Ghosts - 200 : -1);
            mat.SetTexture("_Decal", people ? Texture("ring_crowd") : null);
            mat.SetFloat("_People", people ? 1f : 0f);
            if (people) mat.EnableKeyword("_PEOPLE"); else mat.DisableKeyword("_PEOPLE");
            mat.SetFloat("_Src", (float)BlendMode.One);
            mat.SetFloat("_Dst", (float)(lamps ? BlendMode.One : BlendMode.Zero));
            mat.SetFloat("_ZWrite", lamps ? 0f : 1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>The effects' (Tundu/RingFx): in the world behind what's nearer, or over everything.</summary>
        static Material Fx(string name, CompareFunction depth, int queue)
        {
            var mat = Asset(name, Shader.Find("Tundu/RingFx"), queue);
            mat.SetFloat("_ZTest", (float)depth);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Asset(string name, Shader shader, int queue)
        {
            string path = $"{Materials}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.shader != shader) mat.shader = shader;
            mat.renderQueue = queue;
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
