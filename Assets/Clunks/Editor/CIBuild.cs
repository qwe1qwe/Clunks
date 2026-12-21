#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Clunks.EditorTools
{
    /// <summary>
    /// Build-Einstieg für GitHub Actions (GameCI: buildMethod = Clunks.EditorTools.CIBuild.Build).
    /// Liest die Parameter von GameCI (Kommandozeile bzw. Umgebungsvariablen), setzt Version und
    /// Android-Signatur und baut alle Szenen aus den Build Settings.
    /// Lokal nutzbar über das Menü "Clunks → Build für aktuelle Plattform".
    /// </summary>
    public static class CIBuild
    {
        static string Arg(string name, string env = null)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-" + name) return args[i + 1];
            return env != null ? Environment.GetEnvironmentVariable(env) : null;
        }

        public static void Build()
        {
            try
            {
                var target = EditorUserBuildSettings.activeBuildTarget;
                string t = Arg("customBuildTarget", "BUILD_TARGET");
                if (!string.IsNullOrEmpty(t) && Enum.TryParse(t, out BuildTarget parsed)) target = parsed;

                string path = Arg("customBuildPath", "BUILD_PATH_FULL") ?? DefaultPath(target);
                string version = Arg("buildVersion", "VERSION");
                string code = Arg("androidVersionCode", "ANDROID_VERSION_CODE");

                if (!string.IsNullOrEmpty(version) && version != "none") PlayerSettings.bundleVersion = version;
                if (int.TryParse(code, out int vc)) PlayerSettings.Android.bundleVersionCode = Math.Max(1, vc);

                var group = BuildPipeline.GetBuildTargetGroup(target);
                if (!BuildPipeline.IsBuildTargetSupported(group, target))
                    throw new Exception($"Build-Ziel {target} wird von diesem Editor nicht unterstützt – Build-Support-Modul fehlt.");

                // Mac und Linux lassen sich von Windows aus nur mit Mono bauen (IL2CPP bräuchte den jeweiligen Host).
                if (target == BuildTarget.StandaloneOSX || target == BuildTarget.StandaloneLinux64)
                    PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);

                if (target == BuildTarget.Android) ConfigureAndroid();
                if (target == BuildTarget.WebGL)
                {
                    PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                    PlayerSettings.WebGL.decompressionFallback = true;
                    PlayerSettings.WebGL.template = "PROJECT:Clunks";   // Vollbild, dunkelgrauer Hintergrund
                    // Fehler als echte Exceptions statt "memory access out of bounds" (z. B. bei Relay-Problemen)
                    PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithoutStacktrace;
                    // Seite darf auch per http laufen (Unity-Services-Konfiguration kommt sonst nicht durch)
                    PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
                }
                PlayerSettings.SplashScreen.showUnityLogo = false;

                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                if (scenes.Length == 0) scenes = new[] { "Assets/Scenes/Main.unity" };

                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");
                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = path,
                    target = target,
                    targetGroup = group,
                    options = BuildOptions.None
                };
                Debug.Log($"[CIBuild] {target} → {path}  (Version {PlayerSettings.bundleVersion})");
                var report = BuildPipeline.BuildPlayer(options);
                var sum = report.summary;
                Debug.Log($"[CIBuild] Ergebnis: {sum.result}, {sum.totalErrors} Fehler, {sum.totalSize / (1024 * 1024)} MB, {sum.totalTime}");
                foreach (var step in report.steps)
                    foreach (var m in step.messages)
                        if (m.type == LogType.Error || m.type == LogType.Exception)
                            Debug.Log($"[CIBuild] FEHLER ({step.name}): {m.content}");
                if (Application.isBatchMode) EditorApplication.Exit(sum.result == BuildResult.Succeeded ? 0 : 1);
            }
            catch (Exception e)
            {
                Debug.LogError("[CIBuild] " + e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        static void ConfigureAndroid()
        {
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            string ks = Arg("androidKeystoreName", "ANDROID_KEYSTORE_NAME");
            string ksPass = Arg("androidKeystorePass", "ANDROID_KEYSTORE_PASS");
            string alias = Arg("androidKeyaliasName", "ANDROID_KEYALIAS_NAME");
            string aliasPass = Arg("androidKeyaliasPass", "ANDROID_KEYALIAS_PASS");
            if (!string.IsNullOrEmpty(ks) && File.Exists(ks) && !string.IsNullOrEmpty(ksPass))
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = Path.GetFullPath(ks);
                PlayerSettings.Android.keystorePass = ksPass;
                PlayerSettings.Android.keyaliasName = string.IsNullOrEmpty(alias) ? "clunks" : alias;
                PlayerSettings.Android.keyaliasPass = string.IsNullOrEmpty(aliasPass) ? ksPass : aliasPass;
                Debug.Log("[CIBuild] Android wird mit festem Keystore signiert.");
            }
            else
            {
                PlayerSettings.Android.useCustomKeystore = false;
                Debug.LogWarning("[CIBuild] Kein Keystore – APK wird mit Debug-Schlüssel signiert (Updates später nicht kompatibel!).");
            }
        }

        static string DefaultPath(BuildTarget t)
        {
            switch (t)
            {
                case BuildTarget.StandaloneWindows64: return "Builds/Windows/Clunks.exe";
                case BuildTarget.StandaloneOSX: return "Builds/macOS/Clunks.app";
                case BuildTarget.StandaloneLinux64: return "Builds/Linux/Clunks.x86_64";
                case BuildTarget.Android: return "Builds/Android/Clunks.apk";
                case BuildTarget.WebGL: return "Builds/Web";
                default: return "Builds/" + t + "/Clunks";
            }
        }

        [MenuItem("Clunks/Build für aktuelle Plattform")]
        static void BuildLocal() => Build();
    }
}
#endif
