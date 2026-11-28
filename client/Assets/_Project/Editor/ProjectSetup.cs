using System.IO;
using NeonShift.Client;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace NeonShift.EditorTools
{
    /// <summary>One-click project setup: materials, UI panel, main scene, icon, player settings, and Windows build.</summary>
    public static class ProjectSetup
    {
        const string Res = "Assets/_Project/Resources";
        const string ScenePath = "Assets/_Project/Scenes/Main.unity";

        [MenuItem("Neon Shift/Setup Project")]
        public static void Run()
        {
            Directory.CreateDirectory(Res + "/Materials");
            Directory.CreateDirectory("Assets/_Project/Scenes");
            Directory.CreateDirectory("Assets/_Project/UI");

            // --- materials (kept in Resources so their shaders ship in builds) ---
            var lit = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            lit.SetFloat("_Smoothness", .75f); lit.SetFloat("_Metallic", .2f);
            lit.EnableKeyword("_EMISSION"); lit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            Save(lit, "NeonLit");

            Save(new Material(Shader.Find("Universal Render Pipeline/Unlit")), "NeonUnlit");

            var ghost = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            ghost.SetFloat("_Surface", 1); ghost.SetFloat("_Blend", 0);
            ghost.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); ghost.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            ghost.SetFloat("_ZWrite", 0);
            ghost.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            ghost.SetOverrideTag("RenderType", "Transparent");
            ghost.renderQueue = (int)RenderQueue.Transparent;
            Save(ghost, "NeonGhost");

            // --- UI Toolkit panel + theme ---
            const string tss = "Assets/_Project/UI/NeonTheme.tss";
            if (!File.Exists(tss)) File.WriteAllText(tss, "@import url(\"unity-theme://default\");\n");
            AssetDatabase.ImportAsset(tss);
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(Res + "/NeonPanel.asset");
            if (panel == null) { panel = ScriptableObject.CreateInstance<PanelSettings>(); AssetDatabase.CreateAsset(panel, Res + "/NeonPanel.asset"); }
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(tss);
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = .5f;
            EditorUtility.SetDirty(panel);

            // --- scene: just one GameObject, everything else is built at runtime ---
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("GameRoot").AddComponent<GameRoot>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            // --- icon + player settings ---
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Res + "/icon.jpeg");
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            PlayerSettings.productName = "Neon Shift: Arena";
            PlayerSettings.companyName = "Neon Shift";
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;

            AssetDatabase.SaveAssets();
            Debug.Log("[NeonShift] Project setup complete.");
        }

        static void Save(Material m, string name)
        {
            string path = $"{Res}/Materials/{name}.mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
        }

        [MenuItem("Neon Shift/Build Android (APK)")]
        public static void BuildAndroid()
        {
            var t = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(t, "com.neonshift.arena");
            PlayerSettings.SetScriptingBackend(t, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.bundleVersion = "0.4.0";
            PlayerSettings.Android.bundleVersionCode = 4;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Res + "/icon.jpeg");
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            EditorUserBuildSettings.buildAppBundle = false;

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/Android/NeonShift.apk",
                target = BuildTarget.Android,
            });
            Debug.Log("[NeonShift] Android build result: " + report.summary.result + " size " + report.summary.totalSize / (1024 * 1024) + " MB");
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        public const string Version = "1.0.1";
        public const int BuildNumber = 6;

        /// <summary>Signed Android App Bundle for Google Play. Reads ../keys/keystore.txt (kept out of git).</summary>
        [MenuItem("Neon Shift/Build Android Release (AAB for Play Store)")]
        public static void BuildAndroidRelease()
        {
            var t = NamedBuildTarget.Android;
            string keysDir = System.IO.Path.GetFullPath("../keys");
            var kv = new System.Collections.Generic.Dictionary<string, string>();
            foreach (var line in File.ReadAllLines(System.IO.Path.Combine(keysDir, "keystore.txt")))
            {
                int i = line.IndexOf('=');
                if (i > 0) kv[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
            }
            PlayerSettings.SetApplicationIdentifier(t, "com.neonshift.arena");
            PlayerSettings.SetScriptingBackend(t, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(t, ManagedStrippingLevel.Low);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.Android.bundleVersionCode = BuildNumber;
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = System.IO.Path.Combine(keysDir, kv["KEYSTORE"]);
            PlayerSettings.Android.keystorePass = kv["PASSWORD"];
            PlayerSettings.Android.keyaliasName = kv["ALIAS"];
            PlayerSettings.Android.keyaliasPass = kv["PASSWORD"];
            Landscape();
            ConfigureAds(resolveAndroid: true);
            EditorUserBuildSettings.buildAppBundle = true;

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = $"Builds/Android/NeonShift-{Version}.aab",
                target = BuildTarget.Android,
            });
            EditorUserBuildSettings.buildAppBundle = false;
            Debug.Log("[NeonShift] Android release result: " + report.summary.result);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Exports the Xcode project. Final archive + App Store upload must be done on a Mac with Xcode.</summary>
        [MenuItem("Neon Shift/Export iOS (Xcode project)")]
        public static void BuildIOS()
        {
            var t = NamedBuildTarget.iOS;
            PlayerSettings.SetApplicationIdentifier(t, "com.neonshift.arena");
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.iOS.buildNumber = BuildNumber.ToString();
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            PlayerSettings.iOS.requiresFullScreen = true;
            PlayerSettings.iOS.statusBarStyle = iOSStatusBarStyle.LightContent;
            ConfigureAds(resolveAndroid: false);
            Landscape();
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Res + "/icon.jpeg");
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/iOS",
                target = BuildTarget.iOS,
            });
            Debug.Log("[NeonShift] iOS export result: " + report.summary.result);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Writes AdMob app ids into the plugin settings and resolves native ad SDK dependencies.</summary>
        public static void ConfigureAds(bool resolveAndroid)
        {
            var t = System.Type.GetType("GoogleMobileAds.Editor.GoogleMobileAdsSettings, GoogleMobileAds.Editor");
            var inst = t?.GetMethod("LoadInstance", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.Invoke(null, null) as ScriptableObject;
            if (inst != null)
            {
                var so = new SerializedObject(inst);
                so.FindProperty("adMobAndroidAppId").stringValue = AdConfig.AndroidAppId;
                so.FindProperty("adMobIOSAppId").stringValue = AdConfig.IosAppId;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(inst);
                AssetDatabase.SaveAssets();
                Debug.Log("[NeonShift] AdMob app ids set.");
            }
            else Debug.LogWarning("[NeonShift] GoogleMobileAdsSettings not found.");

            if (resolveAndroid)
            {
                var resolver = System.Type.GetType("GooglePlayServices.PlayServicesResolver, Google.JarResolver");
                var m = resolver?.GetMethod("ResolveSync", new[] { typeof(bool) });
                if (m != null) { m.Invoke(null, new object[] { true }); Debug.Log("[NeonShift] Android dependencies resolved."); }
                else Debug.LogWarning("[NeonShift] Android resolver not found.");
            }
        }

        static void Landscape()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        }

        [MenuItem("Neon Shift/Build Windows")]
        public static void BuildWindows()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/Windows/NeonShift.exe",
                target = BuildTarget.StandaloneWindows64,
            });
            Debug.Log("[NeonShift] Build result: " + report.summary.result);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
