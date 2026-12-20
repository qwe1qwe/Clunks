#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Clunks.EditorTools
{
    /// <summary>
    /// Richtet das Projekt beim ersten Öffnen automatisch ein:
    /// leere Szene anlegen + in die Build-Liste, Querformat, Internet-Berechtigung für Android.
    /// Manuell erneut ausführbar über das Menü "Clunks > Projekt einrichten".
    /// </summary>
    [InitializeOnLoad]
    public static class ClunksSetup
    {
        const string ScenePath = "Assets/Scenes/Main.unity";

        static ClunksSetup()
        {
            EditorApplication.delayCall += AutoSetup;
        }

        static void AutoSetup()
        {
            if (SessionState.GetBool("ClunksSetupDone", false)) return;
            SessionState.SetBool("ClunksSetupDone", true);
            if (!System.IO.File.Exists(ScenePath)) Setup();
        }

        [MenuItem("Clunks/Projekt einrichten")]
        public static void Setup()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
            if (!System.IO.File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.companyName = "JulianStadler.IT";
            PlayerSettings.productName = "Clunks";
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "it.julianstadler.clunks");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "it.julianstadler.clunks");

            // Browser-Build: funktioniert auch auf einfachen Webservern ohne spezielle Header
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.template = "PROJECT:Clunks";   // Vollbild, dunkelgrauer Hintergrund

            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(ScenePath);
            Debug.Log("Clunks: Projekt eingerichtet – einfach auf Play drücken.");
        }
    }
}
#endif
