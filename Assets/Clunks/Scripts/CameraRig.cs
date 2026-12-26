using UnityEngine;

namespace Clunks
{
    public class CameraRig
    {
        public readonly Camera Cam;
        public Vector2 Pos = new Vector2(75f, 28f);
        public float Size = 14f;
        public float TargetSize = 14f;
        /// <summary>Automatisches Mindest-Zoom (z. B. während Flug/Explosion), überschreibt den Spieler-Zoom nicht.</summary>
        public float AutoMin;
        public float MaxSize = 40f;
        /// <summary>Erzwungener Zoom (z. B. auf ertrinkende Figuren). 0 = aus.</summary>
        public float OverrideSize;

        Vector2 follow;
        bool hasFollow;
        float manualUntil;
        float shake;
        float userZoomAt = -10f;

        public CameraRig()
        {
            Camera existing = Camera.main;
            if (existing != null)
            {
                Cam = existing;
            }
            else
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                Cam = go.AddComponent<Camera>();
            }
            Object.DontDestroyOnLoad(Cam.gameObject);
            Cam.orthographic = true;
            Cam.orthographicSize = Size;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = new Color(0.12f, 0.08f, 0.16f);
            Cam.nearClipPlane = 0.1f;
            Cam.farClipPlane = 100f;
            Cam.transform.position = new Vector3(Pos.x, Pos.y, -10f);
            Cam.transform.rotation = Quaternion.identity;
        }

        public float HalfH => Cam.orthographicSize;
        public float HalfW => Cam.orthographicSize * Cam.aspect;
        public float WorldPerPixel => Size * 2f / Mathf.Max(1, Screen.height);

        public void Follow(Vector2 p) { follow = p; hasFollow = true; }
        public void SnapTo(Vector2 p) { Pos = p; follow = p; hasFollow = true; manualUntil = 0f; }
        public void Pan(Vector2 d) { Pos += d; manualUntil = Time.time + 3f; }
        public void ReleaseManual() { manualUntil = 0f; }
        /// <summary>Zoom durch den Spieler. Er gilt sofort, auch wenn die Kamera gerade automatisch gezoomt hat.</summary>
        public void Zoom(float factor)
        {
            // vom sichtbaren Ausschnitt aus zoomen, nicht von einem verdeckten Zielwert
            if (Time.time - userZoomAt > 0.4f) TargetSize = Size;
            userZoomAt = Time.time;
            TargetSize = Mathf.Clamp(TargetSize * factor, 6f, MaxSize);
        }
        public void ZoomTo(float size) { userZoomAt = Time.time; TargetSize = Mathf.Clamp(size, 6f, MaxSize); Size = TargetSize; }
        public void Shake(float a) { shake = Mathf.Max(shake, a); }

        public Vector2 ScreenToWorld(Vector2 s) => Cam.ScreenToWorldPoint(new Vector3(s.x, s.y, 10f));

        public void Update(float dt)
        {
            if (hasFollow && Time.time > manualUntil)
                Pos = Vector2.Lerp(Pos, follow, 1f - Mathf.Exp(-dt * 4f));
            // Hat der Spieler gerade selbst gezoomt, geht das 3 s lang vor
            bool user = Time.time - userZoomAt < 3f;
            float goal = user ? TargetSize : OverrideSize > 0f ? OverrideSize : Mathf.Max(TargetSize, AutoMin);
            Size = Mathf.Lerp(Size, goal, 1f - Mathf.Exp(-dt * (user ? 12f : 2.2f)));
            Cam.orthographicSize = Size;

            float maxX = Defs.MapW / Defs.PPU, maxY = Defs.MapH / Defs.PPU;
            Pos.x = Mathf.Clamp(Pos.x, 0f, maxX);
            Pos.y = Mathf.Clamp(Pos.y, Size * 0.5f - 2f, maxY + 6f);

            Vector2 off = Vector2.zero;
            if (shake > 0.001f)
            {
                off = Random.insideUnitCircle * shake;
                shake = Mathf.MoveTowards(shake, 0f, dt * (shake * 5f + 0.2f));
            }
            Cam.transform.position = new Vector3(Pos.x + off.x, Pos.y + off.y, -10f);
        }
    }
}
