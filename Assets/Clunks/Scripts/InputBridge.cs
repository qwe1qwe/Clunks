using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Clunks
{
    public enum K { Left, Right, Up, Down, Fire, Jump, Escape, W1, W2, W3, W4, W5, W6, W7, W8, W9, W0, Prev, Next, ZoomIn, ZoomOut }

    public struct TouchPt
    {
        public int Id;
        public Vector2 Screen;
        public bool Began;
    }

    /// <summary>
    /// Funktioniert sowohl mit dem neuen Input System als auch mit dem alten Input Manager –
    /// je nachdem, was in den Player Settings aktiv ist.
    /// </summary>
    public static class InputBridge
    {
        public static bool IsMobile => Application.isMobilePlatform;

        /// <summary>
        /// Mausrad in Rasten. Je nach Unity-/Input-System-Version und Browser meldet eine Raste 1, 3, 100 oder 120 –
        /// früher wurde immer durch 120 geteilt, dadurch gingen einzelne Rasten verloren.
        /// </summary>
        public static float Notches(float raw)
        {
            float v = Mathf.Abs(raw) >= 20f ? raw / 120f : raw;
            return Mathf.Clamp(v, -3f, 3f);
        }

        public static void Init()
        {
#if !ENABLE_INPUT_SYSTEM
            Input.simulateMouseWithTouches = false;
#endif
        }

#if ENABLE_INPUT_SYSTEM
        static bool KB(Key k) { var kb = Keyboard.current; return kb != null && kb[k].isPressed; }
        static bool KBD(Key k) { var kb = Keyboard.current; return kb != null && kb[k].wasPressedThisFrame; }

        public static bool Held(K k)
        {
            switch (k)
            {
                case K.Left: return KB(Key.A) || KB(Key.LeftArrow);
                case K.Right: return KB(Key.D) || KB(Key.RightArrow);
                case K.Up: return KB(Key.W) || KB(Key.UpArrow);
                case K.Down: return KB(Key.S) || KB(Key.DownArrow);
                case K.Fire: return KB(Key.LeftShift) || KB(Key.RightShift);
                case K.Jump: return KB(Key.Space) || KB(Key.Enter) || KB(Key.NumpadEnter);
                case K.Escape: return KB(Key.Escape);
                default: return KB(DigitKey(k));
            }
        }

        public static bool Down(K k)
        {
            switch (k)
            {
                case K.Left: return KBD(Key.A) || KBD(Key.LeftArrow);
                case K.Right: return KBD(Key.D) || KBD(Key.RightArrow);
                case K.Up: return KBD(Key.W) || KBD(Key.UpArrow);
                case K.Down: return KBD(Key.S) || KBD(Key.DownArrow);
                case K.Fire: return KBD(Key.LeftShift) || KBD(Key.RightShift);
                case K.Jump: return KBD(Key.Space) || KBD(Key.Enter) || KBD(Key.NumpadEnter);
                case K.Escape: return KBD(Key.Escape);
                default: return KBD(DigitKey(k));
            }
        }

        static Key DigitKey(K k)
        {
            switch (k)
            {
                case K.W1: return Key.Digit1;
                case K.W2: return Key.Digit2;
                case K.W3: return Key.Digit3;
                case K.W4: return Key.Digit4;
                case K.W5: return Key.Digit5;
                case K.W6: return Key.Digit6;
                case K.W7: return Key.Digit7;
                case K.W8: return Key.Digit8;
                case K.W9: return Key.Digit9;
                case K.W0: return Key.Digit0;
                case K.Prev: return Key.Q;
                case K.ZoomIn: return Key.NumpadPlus;
                case K.ZoomOut: return Key.NumpadMinus;
                default: return Key.E;
            }
        }

        public static bool HasMouse => Mouse.current != null && !IsMobile;
        public static bool CtrlHeld => KB(Key.LeftCtrl) || KB(Key.RightCtrl);
        public static Vector2 MousePos => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;

        public static bool MouseHeld(int b)
        {
            var m = Mouse.current;
            if (m == null) return false;
            return b == 0 ? m.leftButton.isPressed : b == 1 ? m.rightButton.isPressed : m.middleButton.isPressed;
        }

        public static bool MouseDown(int b)
        {
            var m = Mouse.current;
            if (m == null) return false;
            return b == 0 ? m.leftButton.wasPressedThisFrame : b == 1 ? m.rightButton.wasPressedThisFrame : m.middleButton.wasPressedThisFrame;
        }

        public static float Scroll
        {
            get { var m = Mouse.current; return m == null ? 0f : Notches(m.scroll.ReadValue().y); }
        }

        public static void Touches(List<TouchPt> list)
        {
            var ts = Touchscreen.current;
            if (ts == null) return;
            foreach (var t in ts.touches)
            {
                if (!t.press.isPressed) continue;
                list.Add(new TouchPt
                {
                    Id = t.touchId.ReadValue(),
                    Screen = t.position.ReadValue(),
                    Began = t.press.wasPressedThisFrame
                });
            }
        }
#else
        public static bool Held(K k)
        {
            switch (k)
            {
                case K.Left: return Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
                case K.Right: return Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
                case K.Up: return Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
                case K.Down: return Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
                case K.Fire: return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                case K.Jump: return Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter);
                case K.Escape: return Input.GetKey(KeyCode.Escape);
                default: return Input.GetKey(DigitKey(k));
            }
        }

        public static bool Down(K k)
        {
            switch (k)
            {
                case K.Left: return Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow);
                case K.Right: return Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow);
                case K.Up: return Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow);
                case K.Down: return Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow);
                case K.Fire: return Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
                case K.Jump: return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
                case K.Escape: return Input.GetKeyDown(KeyCode.Escape);
                default: return Input.GetKeyDown(DigitKey(k));
            }
        }

        static KeyCode DigitKey(K k)
        {
            switch (k)
            {
                case K.W1: return KeyCode.Alpha1;
                case K.W2: return KeyCode.Alpha2;
                case K.W3: return KeyCode.Alpha3;
                case K.W4: return KeyCode.Alpha4;
                case K.W5: return KeyCode.Alpha5;
                case K.W6: return KeyCode.Alpha6;
                case K.W7: return KeyCode.Alpha7;
                case K.W8: return KeyCode.Alpha8;
                case K.W9: return KeyCode.Alpha9;
                case K.W0: return KeyCode.Alpha0;
                case K.Prev: return KeyCode.Q;
                case K.ZoomIn: return KeyCode.KeypadPlus;
                case K.ZoomOut: return KeyCode.KeypadMinus;
                default: return KeyCode.E;
            }
        }

        public static bool HasMouse => Input.mousePresent && !IsMobile;
        public static bool CtrlHeld => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        public static Vector2 MousePos => Input.mousePosition;
        public static bool MouseHeld(int b) => Input.GetMouseButton(b);
        public static bool MouseDown(int b) => Input.GetMouseButtonDown(b);
        public static float Scroll => Notches(Input.mouseScrollDelta.y);

        public static void Touches(List<TouchPt> list)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) continue;
                list.Add(new TouchPt { Id = t.fingerId, Screen = t.position, Began = t.phase == TouchPhase.Began });
            }
        }
#endif
    }
}
