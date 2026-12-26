using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Clunks
{
    /// <summary>Zwischenablage und Seiten-URL – im Browser über JavaScript, sonst über Unity.</summary>
    public static class WebBridge
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void ClunksCopyText(string text);
        [DllImport("__Internal")] static extern void ClunksClearQuery();
        [DllImport("__Internal")] static extern void ClunksTextPrompt(string go, string title, string value, int max, string ok, string cancel);
#endif

        public static void Copy(string text)
        {
            GUIUtility.systemCopyBuffer = text ?? "";
#if UNITY_WEBGL && !UNITY_EDITOR
            try { ClunksCopyText(text ?? ""); } catch { }
#endif
        }

        /// <summary>Entfernt Parameter wie ?join=CODE aus der Adresszeile, ohne die Seite neu zu laden.</summary>
        public static void ClearQuery()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { ClunksClearQuery(); } catch { }
#endif
        }

        /// <summary>Eingabedialog der Webseite (Handy): Antwort kommt über OnWebText / OnWebTextCancel am GameObject.</summary>
        public static void OpenTextPrompt(string go, string title, string value, int max, string ok, string cancel)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput = false;   // Tasten gehören solange dem Dialog
            ClunksTextPrompt(go, title, value, max, ok, cancel);
#endif
        }

        public static void TextPromptClosed()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebGLInput.captureAllKeyboardInput = true;
#endif
        }

        /// <summary>Läuft das Spiel in einer Webseite?</summary>
        public static bool IsWeb =>
#if UNITY_WEBGL && !UNITY_EDITOR
            true;
#else
            false;
#endif

        /// <summary>Adresse der Spielseite ohne Parameter (nur im Browser).</summary>
        public static string PageUrl
        {
            get
            {
                string u = Application.absoluteURL ?? "";
                int i = u.IndexOfAny(new[] { '?', '#' });
                return i >= 0 ? u.Substring(0, i) : u;
            }
        }

        /// <summary>Einladungslink: Seite + ?join=CODE.</summary>
        public static string JoinLink(string code) => PageUrl + "?join=" + System.Uri.EscapeDataString(code ?? "");

        /// <summary>Liest einen Parameter aus der Seiten-URL, z. B. ?join=ABC123.</summary>
        public static string QueryParam(string name)
        {
            string u = Application.absoluteURL ?? "";
            int q = u.IndexOf('?');
            if (q < 0) return null;
            string query = u.Substring(q + 1);
            int h = query.IndexOf('#');
            if (h >= 0) query = query.Substring(0, h);
            foreach (var part in query.Split('&'))
            {
                int e = part.IndexOf('=');
                string k = e >= 0 ? part.Substring(0, e) : part;
                if (string.Equals(System.Uri.UnescapeDataString(k), name, System.StringComparison.OrdinalIgnoreCase))
                    return e >= 0 ? System.Uri.UnescapeDataString(part.Substring(e + 1).Replace('+', ' ')) : "";
            }
            return null;
        }
    }
}
