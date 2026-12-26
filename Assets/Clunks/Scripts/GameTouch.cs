using UnityEngine;

namespace Clunks
{
    /// <summary>Alles fürs Handy: Ziel-Stick, Knopf-Anordnung, Querformat, Texteingabe und Wischen in Listen.</summary>
    public partial class Game
    {
        // ---------------- Ziel-Stick und Knöpfe ----------------

        const float StickR = 82f;
        Vector2 stickPos;            // Mitte in virtuellen Koordinaten
        bool stickVisible, stickActive;
        int stickPtr = int.MinValue;
        Vector2 stickVec;            // -1..1, y nach oben
        sbyte stickFacing = 1;
        float safeL, safeR;          // Rand für Kamera-Aussparung und runde Ecken

        void SetupMobile()
        {
            if (!Application.isMobilePlatform || WebBridge.IsWeb) return;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
        }

        void LayoutTouch(WorldState w, float W, bool show, bool turn)
        {
            var sa = Screen.safeArea;
            safeL = touchUi ? Mathf.Clamp(sa.x / sc, 0f, 90f) : 0f;
            safeR = touchUi ? Mathf.Clamp((Screen.width - sa.x - sa.width) / sc, 0f, 90f) : 0f;
            float l = 18f + safeL, r = W - 18f - safeR;

            // Linker Daumen: Laufen, darüber zielen. Rechter Daumen: Feuer, Springen, Waffen.
            bLeft.R = new Rect(l, VH - 156, 128, 136);
            bRight.R = new Rect(l + 140, VH - 156, 128, 136);
            stickPos = new Vector2(l + 104, VH - 262);
            bFire.R = new Rect(r - 172, VH - 192, 172, 172);
            bJump.R = new Rect(r - 324, VH - 146, 138, 126);
            bWeapons.R = new Rect(r - 324, VH - 258, 138, 98);
            bUp.R = new Rect(r - 172, VH - 296, 82, 90);
            bDown.R = new Rect(r - 82, VH - 296, 82, 90);
            bMenu.R = new Rect(W - 86 - safeR, 12, 74, 52);

            bool busy = w.Charging || w.JetActive || w.TorchTime > 0f || w.ReelActive;
            bool armed = Defs.IsWeapon(w.Weapon);
            bool target = w.Weapon == WeaponId.Girder || w.Weapon == WeaponId.ScrapRain || w.Weapon == WeaponId.Teleport;
            bLeft.Visible = bRight.Visible = bJump.Visible = show;
            bFire.Visible = show && turn;
            bUp.Visible = bDown.Visible = show && turn && w.Weapon == WeaponId.Girder;   // nur zum Drehen
            stickVisible = show && turn && armed && !w.JetActive && w.TorchTime <= 0f && !w.ReelActive
                           && !weaponMenu && (target || Defs.Def((int)w.Weapon).Aimed);
            bMenu.Visible = true;
            bWeapons.Visible = show && turn && !busy;
            if (weaponMenu && touchUi && show && turn && !busy)
            {
                // Waffenauswahl offen: sie braucht den Platz, nur der Schließen-Knopf bleibt (oben rechts)
                bLeft.Visible = bRight.Visible = bJump.Visible = bFire.Visible = bUp.Visible = bDown.Visible = false;
                bWeapons.R = new Rect(W - safeR - 152f, 74f, 140f, 72f);
            }
        }

        void UpdateStick()
        {
            stickActive = false;
            if (!stickVisible) { stickPtr = int.MinValue; stickVec = Vector2.zero; return; }
            bool found = false;
            foreach (var p in ptrs)
            {
                Vector2 v = ToV(p.Screen);
                if (stickPtr == int.MinValue)
                {
                    Vector2 st;
                    if (!ptrStart.TryGetValue(p.Id, out st) || (ToV(st) - stickPos).sqrMagnitude > 1.35f * 1.35f * StickR * StickR) continue;
                    if (Hit(bLeft).Contains(ToV(st)) || Hit(bRight).Contains(ToV(st))) continue;
                    stickPtr = p.Id;
                }
                if (p.Id != stickPtr) continue;
                found = true;
                Vector2 d = (v - stickPos) / StickR;
                d.y = -d.y;
                // Der Finger darf weit über den Rand hinaus: je weiter weg, desto feiner lässt sich zielen
                stickVec = d.sqrMagnitude > 1f ? d.normalized : d;
                stickActive = true;
            }
            if (!found) { stickPtr = int.MinValue; stickVec = Vector2.zero; }
        }

        void DrawStick(WorldState w)
        {
            if (!stickVisible) return;
            var old = GUI.color;
            var ring = ProcTex.SoftCircle.texture;
            GUI.color = new Color(0.1f, 0.08f, 0.13f, 0.75f);
            GUI.DrawTexture(R(stickPos.x - StickR * 1.2f, stickPos.y - StickR * 1.2f, StickR * 2.4f, StickR * 2.4f), ring);
            Vector2 k = stickVec;
            var a = w.Active;
            bool target = w.Weapon == WeaponId.Girder || w.Weapon == WeaponId.ScrapRain || w.Weapon == WeaponId.Teleport;
            if (!stickActive && !target && a != null)
            {
                Vector2 dir = Defs.AimDir(a.Facing, a.Aim);   // in Ruhe zeigt der Knopf die aktuelle Richtung
                k = dir * 0.8f;
            }
            GUI.color = stickActive ? new Color(1f, 0.6f, 0.2f, 0.95f) : new Color(1f, 0.8f, 0.55f, 0.75f);
            GUI.DrawTexture(R(stickPos.x + k.x * StickR * 0.72f - 27f, stickPos.y - k.y * StickR * 0.72f - 27f, 54f, 54f), ring);
            GUI.color = old;
            string cap = target ? "ZIEL" : a != null ? Mathf.RoundToInt(a.Aim) + "°" : "";
            ShadowLabel(R(stickPos.x - 40f, stickPos.y - 11f, 80f, 22f), cap, sSmallCenter, new Color(1f, 1f, 1f, 0.85f));
        }

        /// <summary>Hochformat: Das Spiel braucht die Breite.</summary>
        bool DrawRotateHint()
        {
            if (!Application.isMobilePlatform || Screen.width >= Screen.height) return false;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), texPanel);
            var st = new GUIStyle(sBig) { fontSize = Mathf.RoundToInt(Screen.width * 0.06f), wordWrap = true };
            GUI.Label(new Rect(Screen.width * 0.08f, 0, Screen.width * 0.84f, Screen.height), Loc.T("Bitte das Handy quer halten."), st);
            return true;
        }

        // ---------------- Texteingabe: eigener Dialog statt Tastatur über dem Spiel ----------------

        string textId, textResult, textResultId;
        TouchScreenKeyboard nativeKb;

        static bool UseTextDialog => Application.isMobilePlatform;

        /// <summary>Textfeld am PC; auf dem Handy ein Knopf, der einen Eingabedialog am oberen Rand öffnet.</summary>
        string Field(string id, string title, string value, int max, params GUILayoutOption[] o)
        {
            value = value ?? "";
            if (!UseTextDialog)
                return max > 0 ? GUILayout.TextField(value, max, sField, o) : UnityEngine.GUILayout.TextField(value, sField, o);
            if (textResultId == id && Event.current.type == EventType.Layout)
            {
                value = textResult ?? "";
                if (max > 0 && value.Length > max) value = value.Substring(0, max);
                textResultId = null;
            }
            if (UnityEngine.GUILayout.Button(value.Length > 0 ? value : Loc.T("Antippen …"), sFieldBtn, o)) OpenText(id, title, value, max);
            return value;
        }

        void OpenText(string id, string title, string value, int max)
        {
            if (textId != null) return;
            textId = id;
            int limit = max > 0 ? max : 0;
            if (WebBridge.IsWeb) WebBridge.OpenTextPrompt(gameObject.name, Loc.T(title), value, limit, Loc.T("Übernehmen"), Loc.T("Abbrechen"));
            else nativeKb = TouchScreenKeyboard.Open(value, TouchScreenKeyboardType.Default, false, false, false, false, Loc.T(title), limit);
        }

        void PollTextInput()
        {
            if (nativeKb == null) return;
            var s = nativeKb.status;
            if (s == TouchScreenKeyboard.Status.Visible) return;
            if (s == TouchScreenKeyboard.Status.Done || s == TouchScreenKeyboard.Status.LostFocus) FinishText(nativeKb.text);
            else FinishText(null);
            nativeKb = null;
        }

        void FinishText(string t)
        {
            if (t != null && textId != null) { textResultId = textId; textResult = t.Replace("\n", "").Replace("\r", ""); }
            textId = null;
        }

        // vom Browser-Dialog aufgerufen (SendMessage)
        public void OnWebText(string t) { WebBridge.TextPromptClosed(); FinishText(t ?? ""); }
        public void OnWebTextCancel(string _) { WebBridge.TextPromptClosed(); FinishText(null); }

        // ---------------- Listen mit dem Finger verschieben ----------------

        int dragScrollId;
        Vector2 dragScrollStart;
        bool dragScrolling;

        void DragScroll(ref Vector2 scroll, float viewH, float viewW)
        {
            int id = GUIUtility.GetControlID(FocusType.Passive);
            if (!touchUi && !Application.isMobilePlatform) return;
            var e = Event.current;
            Vector2 local = e.mousePosition - scroll;   // ohne Scroll-Versatz
            if (e.type == EventType.MouseDown)
            {
                if (new Rect(0f, 0f, viewW, viewH).Contains(local)) { dragScrollId = id; dragScrollStart = local; dragScrolling = false; }
            }
            else if (dragScrollId == id && e.type == EventType.MouseDrag)
            {
                if (!dragScrolling && Mathf.Abs(local.y - dragScrollStart.y) > S(12)) dragScrolling = true;
                if (dragScrolling)
                {
                    scroll.y = Mathf.Max(0f, scroll.y - e.delta.y);
                    GUIUtility.hotControl = 0;   // der Knopf unter dem Finger soll nicht auslösen
                    e.Use();
                }
            }
            else if (dragScrollId == id && e.rawType == EventType.MouseUp)
            {
                dragScrollId = 0;
                if (dragScrolling) { dragScrolling = false; GUIUtility.hotControl = 0; }
            }
        }
    }
}
