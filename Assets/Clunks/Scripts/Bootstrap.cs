using UnityEngine;

namespace Clunks
{
    /// <summary>
    /// Startet das Spiel automatisch in jeder Szene – es muss nichts in der Szene platziert werden.
    /// </summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (Object.FindFirstObjectByType<Game>() != null) return;
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            var go = new GameObject("Clunks");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Game>();
        }
    }
}
