using MoveIt.Games.Ring;
using MoveIt.Motion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// Boks!'s scene (2026-12-14; its look 2026-12-25): a camera, the motion rig and <see cref="RingGame"/> with its art
    /// (Games/Ring/Art, made by art/boks and tools/boks) and its materials. No lights: the places have theirs painted on
    /// (Tundu/RingPlace), the boxers read how it falls on a ball (Tundu/RingBody). The game sets everything up itself. Menu: MoveIt /
    /// Build Ring Scene (also part of Build All Scenes).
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
            cam.farClipPlane = 900f;  // (the sky)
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
            Set(game, "art.boxers", AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Boxers.fbx"));
            Set(game, "art.people", AssetDatabase.LoadAssetAtPath<TextAsset>(Art + "boks_people.txt"));
            Set(game, "art.sheet", Texture("boks_ui"));
            Set(game, "art.body", Body("RingBody", face: true, ghost: false));
            Set(game, "art.gloves", Body("RingGloves", face: false, ghost: false));
            Set(game, "art.ghost", Body("RingGhost", face: true, ghost: true));
            Set(game, "art.depth", Asset("RingDepth", Shader.Find("Tundu/RingDepth"), Ghosts - 50));
            Set(game, "art.shade", Asset("RingShade", Shader.Find("Tundu/RingShade"), (int)RenderQueue.Geometry + 40));
            Set(game, "art.crowd", Place("RingCrowd", "boks_faces", people: true));
            var so2 = new SerializedObject(game);
            var places = so2.FindProperty("art.places");
            string[] names = { "Club", "Sea", "Night" };  // (as RingRoster goes through them)
            places.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                var p = places.GetArrayElementAtIndex(i);
                string low = names[i].ToLowerInvariant();
                p.FindPropertyRelative("model").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Boks" + names[i] + ".fbx");
                p.FindPropertyRelative("stage").objectReferenceValue = Place("Ring" + names[i], "boks_" + low, people: false);
                p.FindPropertyRelative("light").objectReferenceValue = Texture("boks_" + low + "_light");
            }
            so2.ApplyModifiedPropertiesWithoutUndo();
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

        /// <summary>A boxer's: with the painted face; see-through.</summary>
        static Material Body(string name, bool face, bool ghost)
        {
            var mat = Asset(name, Shader.Find("Tundu/RingBody"), ghost ? Ghosts : -1);
            mat.SetTexture("_Faces", face ? Texture("boks_faces") : null);
            Switch(mat, "_HasFace", "_FACE", face);
            Switch(mat, "_IsGhost", "_GHOST", ghost);
            mat.SetFloat("_Src", (float)BlendMode.One);
            mat.SetFloat("_Dst", (float)(ghost ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            mat.SetFloat("_ZWrite", ghost ? 0f : 1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>A place, or the people in it.</summary>
        static Material Place(string name, string picture, bool people)
        {
            // (drawn after the boxers: what they hide isn't worked out)
            var mat = Asset(name, Shader.Find("Tundu/RingPlace"), (int)RenderQueue.Geometry + (people ? 10 : 20));
            mat.SetTexture("_Picture", Texture(picture));
            Switch(mat, "_People", "_PEOPLE", people);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void Switch(Material mat, string property, string keyword, bool on)
        {
            mat.SetFloat(property, on ? 1f : 0f);
            if (on) mat.EnableKeyword(keyword); else mat.DisableKeyword(keyword);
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
