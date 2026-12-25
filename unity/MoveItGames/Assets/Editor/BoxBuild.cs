using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MoveIt.Games;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MoveIt.EditorTools
{
    /// <summary>
    /// Android TV-box build: branding from <c>Assets/Resources/brand.json</c>, player settings for running as the box's
    /// home screen, and the APK build (to <c>builds/android/</c> next to the repo, on the D: drive).
    /// </summary>
    public static class BoxBuild
    {
        const string BrandPath = "Assets/Resources/brand.json";
        const string IconPath = "Assets/Branding/icon.png";
        const string BannerPath = "Assets/Branding/tv_banner.png";

        /// <summary>IL2CPP's extra arguments for the box (<see cref="ConfigureAndroid"/>).</summary>
        const string Il2CppSpeedArgs = "--compiler-flags=-O2";

        static Brand LoadBrand() =>
            File.Exists(BrandPath) ? JsonUtility.FromJson<Brand>(File.ReadAllText(BrandPath)) ?? new Brand() : new Brand();

        public static string ApkPath =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "../../../builds/android", $"{LoadBrand().name}.apk"));

        /// <summary>Product name, company, package id, icon, and no Unity splash (the box shows our boot animation).</summary>
        public static void ApplyBranding()
        {
            var brand = LoadBrand();
            PlayerSettings.productName = brand.name;
            PlayerSettings.companyName = brand.company;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, brand.androidPackage);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, brand.androidPackage);
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.backgroundColor = brand.BackgroundColor;
            ImportUncompressed(IconPath);
            ImportUncompressed(BannerPath);
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            SetTvBanner(AssetDatabase.LoadAssetAtPath<Texture2D>(BannerPath));
            ImportUncompressed(StartPicturePath);
            SetStartPicture(AssetDatabase.LoadAssetAtPath<Texture2D>(StartPicturePath));
        }

        const string StartPicturePath = "Assets/Branding/boot_rest.png";

        /// <summary>
        /// What Unity's own view shows while the engine loads (4 seconds and more): the boot animation's ball at rest, where HomeIntro takes it up; else it covers the app's window with plain blue.
        /// No public API for the picture either.
        /// </summary>
        static void SetStartPicture(Texture2D picture)
        {
            if (picture == null) return;
            PlayerSettings.Android.splashScreenScale = AndroidSplashScreenScale.ScaleToFill;
            var so = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
            var splash = so.FindProperty("androidSplashScreen");
            if (splash == null || splash.objectReferenceValue == picture) return;
            splash.objectReferenceValue = picture;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        const string ModelsSource = "../../motion-service-py/models";
        const string ModelsTarget = "Assets/Plugins/Android/MoveItMotion.androidlib/src/main/assets";

        /// <summary>
        /// The pose models live once, in motion-service-py/models (used by the PC service). Copy them into the
        /// Android motion library's assets so they ship inside the APK: MediaPipe's, and the same models converted
        /// for Rockchip NPUs (*.rknn, tools/npu/convert.py; the box uses those when its chip has a build).
        /// </summary>
        static void CopyPoseModels()
        {
            string source = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ModelsSource));
            Directory.CreateDirectory(ModelsTarget);
            var names = new List<string> { "pose_landmarker_full.task", "pose_landmarker_lite.task" };
            names.AddRange(Directory.GetFiles(source, "*.rknn").Select(Path.GetFileName));
            foreach (string name in names)
            {
                string from = Path.Combine(source, name), to = Path.Combine(ModelsTarget, name);
                if (!File.Exists(from)) throw new FileNotFoundException($"Pose model missing: {from}");
                if (!File.Exists(to) || new FileInfo(to).Length != new FileInfo(from).Length ||
                    File.GetLastWriteTimeUtc(from) > File.GetLastWriteTimeUtc(to))
                    File.Copy(from, to, true);
            }
            foreach (string stale in Directory.GetFiles(ModelsTarget, "*.rknn"))
                if (!names.Contains(Path.GetFileName(stale))) File.Delete(stale);
        }

        /// <summary>
        /// This laptop has 16 GB RAM and a nearly full C: drive. Keep Gradle's download cache on D: (also set as the
        /// user's GRADLE_USER_HOME; setting it here makes it work even before Unity is restarted) and cap Gradle's
        /// memory at 2 GB so it can't push Windows into swapping.
        /// </summary>
        static void PrepareBuildMachine()
        {
            const string gradleHome = @"D:\.gradle";
            if (Directory.Exists(@"D:\")) Environment.SetEnvironmentVariable("GRADLE_USER_HOME", gradleHome);
            if (EditorPrefs.GetInt("JVMMaxHeapSize", 4096) > 2048) EditorPrefs.SetInt("JVMMaxHeapSize", 2048);
        }

        /// <summary>Icons look blurry when compressed: import them as uncompressed, no mipmaps.</summary>
        static void ImportUncompressed(string path)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer) return;
            if (importer.textureCompression == TextureImporterCompression.Uncompressed && !importer.mipmapEnabled &&
                importer.npotScale == TextureImporterNPOTScale.None) return;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            // keep the file's own size: rounded to a power of two, the 320x180 TV banner became 256x128 (build warning)
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
        }

        /// <summary>
        /// The 320x180 banner Android TV launchers show. Unity has no public API for it, so set the serialized
        /// player setting directly (what the Inspector does). Without it the box shows Unity's default banner.
        /// </summary>
        static void SetTvBanner(Texture2D banner)
        {
            if (banner == null) return;
            var settings = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
            var so = new SerializedObject(settings);
            var banners = so.FindProperty("m_AndroidBanners");
            if (banners == null || banners.arraySize == 0) return;
            so.FindProperty("androidEnableBanner").boolValue = true;
            banners.GetArrayElementAtIndex(0).FindPropertyRelative("banner").objectReferenceValue = banner;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("MoveIt/Box/Configure Android Settings")]
        public static void ConfigureAndroid()
        {
            ApplyBranding();
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            // "Faster runtime": generic code over value types (List<Vector3>.Add, Dictionary lookups, HashCode) is generated
            // for each type. "Faster (smaller) builds" ran it all through IL2CPP's slow fully shared path: 17 % of the home
            // screen's main thread and 9 % of Vishu!'s on the X98K Pro's Cortex-A55 (simpleperf, 2026-10-31). Builds take a
            // little longer and the APK grows a little.
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSpeed);
            // The generated C++ compiled for speed (-O2) instead of IL2CPP's Release default for Android, size (-Os; seen in
            // the build graph, 2026-11-26): the games' C# and URP's, which records and runs the render loop every frame,
            // are ~two thirds of a game's main thread on the box (simpleperf: URP ~40 %, the games' Update and OnGUI ~25 %).
            // The flag comes after Unity's own on the compiler's command line, so it wins. "Master" would add link-time
            // optimisation over ~650 MB of C++: too much memory and time for this laptop.
            PlayerSettings.SetAdditionalIl2CppArgs(Il2CppSpeedArgs);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel28;  // Android 9: USB cameras supported
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;     // matches Plugins/Android/AndroidManifest.xml
            PlayerSettings.Android.androidTVCompatibility = true;
            PlayerSettings.Android.forceInternetPermission = true;  // the motion service talks to the game over localhost UDP
            PlayerSettings.Android.startInFullscreen = true;        // no Android status/navigation bars
            PlayerSettings.Android.renderOutsideSafeArea = true;
            PlayerSettings.enableFrameTimingStats = true;           // CPU and GPU time per frame in the [Perf] log (PerfLog)
            // A plain Debug.Log without the script stack trace IL2CPP walks and writes out for every line (the games log an
            // event at a time: a swing, a stroke, a punch); warnings, errors and exceptions keep theirs
            PlayerSettings.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            // OpenGL ES first: on the X98K Pro (RK3566, Mali-G52) every scene ran as fast as or faster than with Vulkan
            // (home screen 58 fps against 49, 3D games +1-3 fps; docs/hardware.md). Vulkan stays as the fallback.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,
                new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3, UnityEngine.Rendering.GraphicsDeviceType.Vulkan });
            // Unity's frame pacing off since 2026-12-21: it gives every frame its place two swaps ahead, so in a 30 fps game a
            // frame drawn and handed over took 50 ms to the HDMI, without it 24-27 (Tenis! on the box; docs/hardware.md "The
            // delay from a hand to the TV"). With it every frame of Tenis! stayed for exactly two refreshes, without it
            // about one in fifteen to twenty for one or three. TUNDU_PACING=1 builds with it, to compare.
            PlayerSettings.Android.optimizedFramePacing = Environment.GetEnvironmentVariable("TUNDU_PACING") == "1";
            // Draw straight into the screen's buffer when the device allows it. "Always" (the project's default until
            // 2026-11-06) rendered every frame into an extra offscreen buffer and copied it to the screen: one more
            // full-screen 1080p copy a frame (on top of URP's own for a render scale under 1) on a GPU whose limit is
            // memory traffic (docs/hardware.md "Tenis!'s frame on the box").
            PlayerSettings.Android.blitType = AndroidBlitType.Auto;
            // Skinning on the GPU (compute, batched): skinning on the CPU was tried on the X98K Pro (Tenis!, 2026-11-06)
            // and the four chibis cost the GPU just as much (7.6 against 8.1 ms a frame at the hot box's 200-250 MHz),
            // while it would have taken CPU time from the pose AI (docs/hardware.md "Tenis!'s frame on the box").
            PlayerSettings.meshDeformation = MeshDeformation.GPUBatched;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            if (PlayerSettings.bundleVersion is "0.1" or "1.0") PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.Android.bundleVersionCode = VersionCode(PlayerSettings.bundleVersion);
            ApplySigning();
            AssetDatabase.SaveAssets();
            Debug.Log("[BoxBuild] Android settings configured for the TV box.");
        }

        /// <summary>
        /// versionCode from the version name: "1.2.3" -> 10203. Boxes only install a higher versionCode (Android
        /// refuses downgrades), so every published build needs a new version name (Project Settings > Player).
        /// </summary>
        public static int VersionCode(string version)
        {
            var parts = version.Split('.');
            if (parts.Length != 3 || !int.TryParse(parts[0], out int major) || !int.TryParse(parts[1], out int minor) ||
                !int.TryParse(parts[2], out int patch) || major < 0 || major > 20000 || minor is < 0 or > 99 || patch is < 0 or > 99)
                throw new BuildFailedException($"[BoxBuild] Version \"{version}\" must be MAJOR.MINOR.PATCH with MINOR and PATCH 0-99");
            return major * 10000 + minor * 100 + patch;
        }

        /// <summary>
        /// Release signing from environment variables, so the keystore and its passwords never enter the repo:
        /// TUNDU_KEYSTORE (path), TUNDU_KEYSTORE_PASS, TUNDU_KEY_ALIAS, TUNDU_KEY_PASS. Every update must be signed
        /// with the same key, or boxes refuse it. Without them the APK is debug-signed: fine for MuMu, never publish it
        /// (the release CLI refuses it).
        /// </summary>
        static bool ApplySigning()
        {
            string keystore = Environment.GetEnvironmentVariable("TUNDU_KEYSTORE");
            if (string.IsNullOrEmpty(keystore) || !File.Exists(keystore))
            {
                PlayerSettings.Android.useCustomKeystore = false;
                return false;
            }
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystore;
            PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("TUNDU_KEYSTORE_PASS") ?? "";
            PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("TUNDU_KEY_ALIAS") ?? "tundu";
            PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("TUNDU_KEY_PASS") ?? PlayerSettings.Android.keystorePass;
            return true;
        }

        /// <summary>The build to publish: refuses to run without the release keystore.</summary>
        [MenuItem("MoveIt/Box/Build Release APK (signed)")]
        public static void BuildReleaseApk()
        {
            if (!ApplySigning())
            {
                Debug.LogError("[BoxBuild] Release build needs TUNDU_KEYSTORE (+ TUNDU_KEYSTORE_PASS, TUNDU_KEY_ALIAS, TUNDU_KEY_PASS) set before Unity starts. See docs/cloud.md.");
                return;
            }
            WriteBuildKind("family");
            try
            {
                Build();
            }
            finally
            {
                WriteBuildKind("admin");
            }
        }

        /// <summary>Whose build it is (MoveIt.Shell.HomeAdmin): "admin" shows the developer's shelf on the home screen, "family" doesn't have it.</summary>
        static void WriteBuildKind(string kind)
        {
            const string path = "Assets/Shell/Resources/Home/build.txt";
            if (File.Exists(path) && File.ReadAllText(path).Trim() == kind) return;
            File.WriteAllText(path, kind + "\n");
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        [MenuItem("MoveIt/Box/Build Android APK")]
        public static void BuildApk()
        {
            WriteBuildKind("admin");
            Build();
        }

        static void Build()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                // Switching platform reimports assets and recompiles; build in a second step once that has finished.
                if (EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                    Debug.Log("[BoxBuild] Switched the project to Android. Run MoveIt > Box > Build Android APK again.");
                else
                    Debug.LogError("[BoxBuild] Could not switch to Android. Is the Android module installed in Unity Hub?");
                return;
            }

            ConfigureAndroid();
            PrepareBuildMachine();
            CopyPoseModels();
            string apk = ApkPath;
            Directory.CreateDirectory(Path.GetDirectoryName(apk));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = apk,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });
            var summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                // the file's size (summary.totalSize is the uncompressed content, ~8x larger)
                Debug.Log($"[BoxBuild] APK built: {apk} ({new FileInfo(apk).Length / 1048576f:0.0} MB in {summary.totalTime.TotalMinutes:0.0} min), " +
                          $"version {PlayerSettings.bundleVersion} ({PlayerSettings.Android.bundleVersionCode}), " +
                          (PlayerSettings.Android.useCustomKeystore ? "release-signed" : "DEBUG-signed (not for publishing)"));
            }
            else
                Debug.LogError($"[BoxBuild] Android build {summary.result} with {summary.totalErrors} error(s). See the Console above.");
        }
    }
}
