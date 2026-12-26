using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Clunks
{
    /// <summary>
    /// Selbst gezeichnete Karte: Gelände in 4-px-Zellen (0 leer, 1 Erde, 2 Stahl, 3 Gummi) plus Objekte.
    /// Als Text kodiert („CLM1;…“), damit sie in PlayerPrefs, im Regelwerk und als Teil-Code passt.
    /// </summary>
    public sealed class CustomMap
    {
        public const int Cell = 4;
        public string Name = "Meine Karte";
        public int W = 2400, H = 1000;     // in Pixeln
        public int Theme = -1;             // -1 = Welt aus der Lobby / Zufall
        public byte[] Cells;               // GW * GH, Zeile 0 = unten
        public readonly List<Vector2Int> Spawns = new List<Vector2Int>();   // Pixel
        public readonly List<Vector2Int> Barrels = new List<Vector2Int>();
        public readonly List<Vector2Int> Mines = new List<Vector2Int>();

        public int GW => W / Cell;
        public int GH => H / Cell;

        public CustomMap(int w, int h)
        {
            W = w; H = h;
            Cells = new byte[GW * GH];
        }

        public byte Get(int cx, int cy) => cx < 0 || cy < 0 || cx >= GW || cy >= GH ? (byte)0 : Cells[cy * GW + cx];

        public void Set(int cx, int cy, byte v)
        {
            if (cx < 0 || cy < 0 || cx >= GW || cy >= GH) return;
            Cells[cy * GW + cx] = v;
        }

        /// <summary>Auf eine andere Kartengröße umrechnen (Gelände und Objekte werden skaliert).</summary>
        public CustomMap Resized(int w, int h)
        {
            var m = new CustomMap(w, h) { Name = Name, Theme = Theme };
            for (int y = 0; y < m.GH; y++)
                for (int x = 0; x < m.GW; x++)
                    m.Cells[y * m.GW + x] = Get(x * GW / m.GW, y * GH / m.GH);
            Vector2Int Sc(Vector2Int p) => new Vector2Int(p.x * w / W, p.y * h / H);
            foreach (var p in Spawns) m.Spawns.Add(Sc(p));
            foreach (var p in Barrels) m.Barrels.Add(Sc(p));
            foreach (var p in Mines) m.Mines.Add(Sc(p));
            return m;
        }

        // ---------------- Kodierung ----------------

        public string Encode()
        {
            // Lauflängen: Wert-Byte + Länge als Varint
            var bytes = new List<byte>(Cells.Length / 8);
            int i = 0;
            while (i < Cells.Length)
            {
                byte v = Cells[i];
                int run = 1;
                while (i + run < Cells.Length && Cells[i + run] == v) run++;
                bytes.Add(v);
                uint r = (uint)run;
                while (r >= 0x80) { bytes.Add((byte)(r | 0x80)); r >>= 7; }
                bytes.Add((byte)r);
                i += run;
            }
            var sb = new StringBuilder();
            sb.Append("CLM1;").Append(Clean(Name)).Append(';').Append(W).Append(';').Append(H).Append(';').Append(Theme).Append(';');
            sb.Append(Convert.ToBase64String(bytes.ToArray())).Append(';');
            AppendList(sb, 's', Spawns);
            AppendList(sb, 'b', Barrels);
            AppendList(sb, 'm', Mines);
            return sb.ToString();
        }

        static void AppendList(StringBuilder sb, char k, List<Vector2Int> l)
        {
            foreach (var p in l) sb.Append(k).Append(p.x).Append(',').Append(p.y).Append('|');
        }

        static string Clean(string s)
        {
            s = (s ?? "").Replace(";", "").Replace("|", "").Replace("\n", "").Replace("\r", "").Trim();
            if (s.Length > 24) s = s.Substring(0, 24);
            return s.Length == 0 ? "Karte" : s;
        }

        /// <summary>Nur Größe lesen (für das Regelwerk, ohne die ganze Karte zu entpacken).</summary>
        public static bool PeekSize(string data, out int w, out int h)
        {
            w = h = 0;
            if (string.IsNullOrEmpty(data) || !data.StartsWith("CLM1;")) return false;
            var p = data.Split(new[] { ';' }, 6);
            return p.Length >= 5 && int.TryParse(p[2], out w) && int.TryParse(p[3], out h) && w >= 400 && h >= 300;
        }

        public static CustomMap Decode(string data)
        {
            try
            {
                if (string.IsNullOrEmpty(data)) return null;
                data = data.Trim();
                var p = data.Split(';');
                if (p.Length < 6 || p[0] != "CLM1") return null;
                int w = Mathf.Clamp(int.Parse(p[2]), 400, 6000) / Cell * Cell;
                int h = Mathf.Clamp(int.Parse(p[3]), 300, 2000) / Cell * Cell;
                var m = new CustomMap(w, h) { Name = Clean(p[1]), Theme = Mathf.Clamp(int.Parse(p[4]), -1, 50) };
                var bytes = Convert.FromBase64String(p[5]);
                int bi = 0, ci = 0;
                while (bi < bytes.Length && ci < m.Cells.Length)
                {
                    byte v = bytes[bi++];
                    uint run = 0; int shift = 0;
                    while (bi < bytes.Length)
                    {
                        byte b = bytes[bi++];
                        run |= (uint)(b & 0x7f) << shift;
                        if ((b & 0x80) == 0) break;
                        shift += 7;
                        if (shift > 28) break;
                    }
                    if (v > 3) v = 1;
                    int n = (int)Math.Min(run, (uint)(m.Cells.Length - ci));
                    for (int k = 0; k < n; k++) m.Cells[ci++] = v;
                }
                if (p.Length > 6)
                    foreach (var e in p[6].Split('|'))
                    {
                        if (e.Length < 4) continue;
                        var xy = e.Substring(1).Split(',');
                        int x, y;
                        if (xy.Length != 2 || !int.TryParse(xy[0], out x) || !int.TryParse(xy[1], out y)) continue;
                        var v2 = new Vector2Int(Mathf.Clamp(x, 0, w - 1), Mathf.Clamp(y, 0, h - 1));
                        var list = e[0] == 's' ? m.Spawns : e[0] == 'b' ? m.Barrels : e[0] == 'm' ? m.Mines : null;
                        if (list != null && list.Count < 64) list.Add(v2);
                    }
                return m;
            }
            catch { return null; }
        }
    }

    /// <summary>Gespeicherte Karten (PlayerPrefs – funktioniert auch im Browser).</summary>
    public static class MapStore
    {
        const string ListKey = "sb_maps";
        static string Key(string name) => "sb_map_" + name;

        public static List<string> Names()
        {
            var l = new List<string>();
            foreach (var n in PlayerPrefs.GetString(ListKey, "").Split('|'))
                if (n.Length > 0 && !l.Contains(n)) l.Add(n);
            return l;
        }

        public static void Save(CustomMap m)
        {
            string data = m.Encode();
            var cm = CustomMap.Decode(data);   // Name so, wie er gespeichert wird
            string name = cm != null ? cm.Name : m.Name;
            PlayerPrefs.SetString(Key(name), data);
            var l = Names();
            if (!l.Contains(name)) l.Add(name);
            PlayerPrefs.SetString(ListKey, string.Join("|", l));
            PlayerPrefs.Save();
        }

        public static string LoadRaw(string name) => PlayerPrefs.GetString(Key(name), "");

        public static void Delete(string name)
        {
            PlayerPrefs.DeleteKey(Key(name));
            var l = Names();
            l.Remove(name);
            PlayerPrefs.SetString(ListKey, string.Join("|", l));
            PlayerPrefs.Save();
        }
    }

    public partial class Game
    {
        // ---------------- Karten-Editor ----------------

        static readonly string[] EdTools = { "Erde", "Stahl", "Gummi", "Radierer", "Startpunkt", "Fass", "Mine", "Objekt weg" };
        CustomMap edMap;
        Texture2D edTex;
        bool edDirty = true;
        int edTool, edBrush = 4;
        string edImport = "", edMsg = "";
        float edMsgUntil;
        readonly List<byte[]> edUndo = new List<byte[]>();
        bool edShowLoad;
        Vector2 edLoadScroll;
        Rect edView;          // Kartenbereich in virtuellen Koordinaten
        float edScale = 1f;   // virtuelle Pixel pro Zelle

        void OpenEditor()
        {
            if (edMap == null) { edMap = new CustomMap(Defs.MapW > 0 ? Defs.MapW : 2400, Defs.MapH > 0 ? Defs.MapH : 1000); EdFlatGround(); }
            edDirty = true;
            ui = UiState.Editor;
        }

        void EdMessage(string s) { edMsg = s; edMsgUntil = Time.unscaledTime + 3f; }

        void EdPushUndo()
        {
            edUndo.Add((byte[])edMap.Cells.Clone());
            if (edUndo.Count > 20) edUndo.RemoveAt(0);
        }

        void EdFlatGround()
        {
            Array.Clear(edMap.Cells, 0, edMap.Cells.Length);
            int top = edMap.GH * 3 / 10;
            for (int y = 0; y < top; y++)
                for (int x = 0; x < edMap.GW; x++) edMap.Set(x, y, 1);
            edMap.Spawns.Clear(); edMap.Barrels.Clear(); edMap.Mines.Clear();
            edDirty = true;
        }

        void EdRandom()
        {
            var t = new ScrapTerrain(edMap.W, edMap.H);
            var rnd = new System.Random(Environment.TickCount);
            t.Generate(rnd.Next(), rnd.Next(1, Defs.MapStyles.Length), new MapMod());
            for (int y = 0; y < edMap.GH; y++)
                for (int x = 0; x < edMap.GW; x++)
                    edMap.Cells[y * edMap.GW + x] = t.Mask[(y * CustomMap.Cell + 2) * t.W + x * CustomMap.Cell + 2];
            edMap.Spawns.Clear(); edMap.Barrels.Clear(); edMap.Mines.Clear();
            edDirty = true;
        }

        void EdRebuildTex()
        {
            int gw = edMap.GW, gh = edMap.GH;
            if (edTex == null || edTex.width != gw || edTex.height != gh)
            {
                edTex = new Texture2D(gw, gh, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            }
            var th = edMap.Theme >= 0 && edMap.Theme < Themes.All.Length ? Themes.All[edMap.Theme] : Themes.All[0];
            var px = new Color32[gw * gh];
            Color32 sky = new Color32(40, 44, 58, 255), skyHi = new Color32(58, 62, 80, 255);
            for (int y = 0; y < gh; y++)
                for (int x = 0; x < gw; x++)
                {
                    byte v = edMap.Cells[y * gw + x];
                    Color32 c;
                    if (v == 0) c = (((x >> 3) + (y >> 3)) & 1) == 0 ? sky : skyHi;
                    else if (v == 2) c = th.Steel;
                    else if (v == 3) c = th.Rubber;
                    else c = (y + 1 < gh && edMap.Cells[(y + 1) * gw + x] == 0) ? th.Top : th.Mat[0];
                    px[y * gw + x] = c;
                }
            edTex.SetPixels32(px);
            edTex.Apply(false);
            edDirty = false;
        }

        void EdPaint(Vector2 cell, bool erase)
        {
            byte v = erase || edTool == 3 ? (byte)0 : (byte)(edTool + 1);
            int r = edBrush;
            int cx = Mathf.FloorToInt(cell.x), cy = Mathf.FloorToInt(cell.y);
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) edMap.Set(x, y, v);
            edDirty = true;
        }

        void EdObject(Vector2 cell, bool remove)
        {
            var px = new Vector2Int(Mathf.RoundToInt(cell.x * CustomMap.Cell), Mathf.RoundToInt(cell.y * CustomMap.Cell));
            if (remove || edTool == 7)
            {
                float best = 40f * 40f;
                List<Vector2Int> bl = null; int bi = -1;
                foreach (var l in new[] { edMap.Spawns, edMap.Barrels, edMap.Mines })
                    for (int i = 0; i < l.Count; i++)
                    {
                        float d = (l[i] - px).sqrMagnitude;
                        if (d < best) { best = d; bl = l; bi = i; }
                    }
                if (bl != null) bl.RemoveAt(bi);
                return;
            }
            var list = edTool == 4 ? edMap.Spawns : edTool == 5 ? edMap.Barrels : edMap.Mines;
            if (list.Count >= 64) { EdMessage("Maximal 64 Stück pro Objektart."); return; }
            list.Add(px);
        }

        void DrawEditor()
        {
            if (edMap == null) OpenEditor();
            if (edDirty) EdRebuildTex();

            // ---- Werkzeugleiste ----
            float tw = 300f;
            GUI.Box(R(8, 8, tw, VH - 16), GUIContent.none, sPanel);
            GUILayout.BeginArea(R(20, 16, tw - 24, VH - 32));
            GUILayout.Label("Karten-Editor", sLabel);
            for (int i = 0; i < EdTools.Length; i += 2)
            {
                GUILayout.BeginHorizontal();
                for (int k = i; k < i + 2 && k < EdTools.Length; k++)
                {
                    var old = GUI.color;
                    if (edTool == k) GUI.color = new Color(1f, 0.7f, 0.35f);
                    int kk = k;
                    if (GUILayout.Button(EdTools[k], sBtnSmall, GUILayout.Height(S(34)))) edTool = kk;
                    GUI.color = old;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label("Pinsel", sSmall, GUILayout.Width(S(70)));
            if (GUILayout.Button("-", sBtnSmall, GUILayout.Width(S(40)), GUILayout.Height(S(30)))) edBrush = Mathf.Max(0, edBrush - 1);
            GUILayout.Label((edBrush * 2 + 1).ToString(), sCenter, GUILayout.Width(S(50)));
            if (GUILayout.Button("+", sBtnSmall, GUILayout.Width(S(40)), GUILayout.Height(S(30)))) edBrush = Mathf.Min(30, edBrush + 1);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            int si = SizeIndexFor(edMap.W);
            if (GUILayout.Button("<", sBtnSmall, GUILayout.Width(S(40)), GUILayout.Height(S(30)))) EdResize(si - 1);
            GUILayout.Label(ModConfig.Sizes[si], sCenter);
            if (GUILayout.Button(">", sBtnSmall, GUILayout.Width(S(40)), GUILayout.Height(S(30)))) EdResize(si + 1);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("<", sBtnSmall, GUILayout.Width(S(40)), GUILayout.Height(S(30)))) { edMap.Theme = (edMap.Theme + Themes.All.Length + 1) % (Themes.All.Length + 1) - 1; edDirty = true; }
            GUILayout.Label(edMap.Theme < 0 ? "Welt: Lobby" : Themes.All[edMap.Theme].Name, sCenter);
            if (GUILayout.Button(">", sBtnSmall, GUILayout.Width(S(40)), GUILayout.Height(S(30)))) { edMap.Theme = (edMap.Theme + 2) % (Themes.All.Length + 1) - 1; edDirty = true; }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUI.enabled = edUndo.Count > 0;
            if (GUILayout.Button("Rückgängig", sBtnSmall, GUILayout.Height(S(32)))) EdUndo();
            GUI.enabled = true;
            if (GUILayout.Button("Zufällig", sBtnSmall, GUILayout.Height(S(32)))) { EdPushUndo(); EdRandom(); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Flacher Boden", sBtnSmall, GUILayout.Height(S(32)))) { EdPushUndo(); EdFlatGround(); }
            if (GUILayout.Button("Leeren", sBtnSmall, GUILayout.Height(S(32)))) { EdPushUndo(); Array.Clear(edMap.Cells, 0, edMap.Cells.Length); edDirty = true; }
            GUILayout.EndHorizontal();

            GUILayout.Space(S(6));
            GUILayout.Label("Name", sTiny);
            edMap.Name = Field("map", "Name der Karte", edMap.Name, 24);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Speichern", sBtnSmall, GUILayout.Height(S(34))))
            {
                MapStore.Save(edMap);
                EdMessage(Loc.T("Gespeichert: ") + edMap.Name + (edMap.Spawns.Count < 2 ? Loc.T(" (Tipp: Startpunkte setzen)") : ""));
            }
            if (GUILayout.Button(edShowLoad ? "Liste zu" : "Laden", sBtnSmall, GUILayout.Height(S(34)))) edShowLoad = !edShowLoad;
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Code kopieren (teilen)", sBtnSmall, GUILayout.Height(S(32))))
            {
                WebBridge.Copy(edMap.Encode());
                EdMessage("Karten-Code kopiert.");
            }
            GUILayout.BeginHorizontal();
            edImport = Field("mapcode", "Karten-Code", edImport, 0, GUILayout.Width(S(150)));
            if (GUILayout.Button("Code laden", sBtnSmall, GUILayout.Height(S(32))))
            {
                var m = CustomMap.Decode(edImport);
                if (m == null) EdMessage("Ungültiger Karten-Code.");
                else { EdPushUndo(); edMap = m; edUndo.Clear(); edDirty = true; edImport = ""; EdMessage(Loc.T("Geladen: ") + m.Name); }
            }
            GUILayout.EndHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.Label("Linke Maus: malen / setzen\nRechte Maus: radieren / Objekt weg\nStrg+Z: rückgängig", sTiny);
            if (GUILayout.Button("Zurück", sBtnSmall, GUILayout.Height(S(36)))) { ui = UiState.Menu; edShowLoad = false; }
            GUILayout.EndArea();

            // ---- Kartenansicht ----
            float ax = tw + 20f, ay = 12f, aw = VW - ax - 12f, ah = VH - 24f - 26f;
            edScale = Mathf.Min(aw / edMap.GW, ah / edMap.GH);
            float vw = edMap.GW * edScale, vh = edMap.GH * edScale;
            edView = new Rect(ax + (aw - vw) / 2f, ay + (ah - vh) / 2f, vw, vh);
            GUI.Box(R(edView.x - 4, edView.y - 4, vw + 8, vh + 8), GUIContent.none, sPanel);
            GUI.DrawTexture(R(edView), edTex);

            // Säure-Startlinie
            var oc = GUI.color;
            float acidPx = Mathf.Clamp(LobbyCfgOrDefault().map.acidStart, 0, edMap.H);
            float ayLine = edView.yMax - acidPx / CustomMap.Cell * edScale;
            GUI.color = new Color(0.5f, 1f, 0.3f, 0.7f);
            GUI.DrawTexture(R(edView.x, ayLine, vw, 2f), texWhite);

            // Objekte
            void Marker(Vector2Int p, Color c, float s)
            {
                float mx = edView.x + p.x / (float)CustomMap.Cell * edScale, my = edView.yMax - p.y / (float)CustomMap.Cell * edScale;
                GUI.color = Color.black;
                GUI.DrawTexture(R(mx - s / 2f - 1f, my - s - 1f, s + 2f, s + 2f), texWhite);
                GUI.color = c;
                GUI.DrawTexture(R(mx - s / 2f, my - s, s, s), texWhite);
            }
            for (int i = 0; i < edMap.Spawns.Count; i++)
            {
                Marker(edMap.Spawns[i], Defs.TeamColors[i % Defs.TeamColors.Length], 12f);
            }
            foreach (var p in edMap.Barrels) Marker(p, new Color(0.85f, 0.25f, 0.15f), 9f);
            foreach (var p in edMap.Mines) Marker(p, new Color(0.25f, 0.25f, 0.28f), 7f);
            GUI.color = oc;
            ShadowLabel(R(ax, VH - 34, aw, 24),
                Loc.T("Startpunkte: ") + edMap.Spawns.Count + "   " + Loc.T("Fässer: ") + edMap.Barrels.Count + "   " + Loc.T("Minen: ") + edMap.Mines.Count
                + "   " + Loc.T("Grün = Säure zu Beginn"), sTinyCenter, new Color(1f, 1f, 1f, 0.75f));
            if (Time.unscaledTime < edMsgUntil) ShadowLabel(R(ax, 16, aw, 30), edMsg, sSmallCenter, new Color(1f, 0.85f, 0.5f));

            // Liste gespeicherter Karten
            if (edShowLoad)
            {
                var names = MapStore.Names();
                Rect lr = new Rect(tw + 30f, 60f, 420f, Mathf.Min(460f, 70f + names.Count * 44f));
                GUI.Box(R(lr), GUIContent.none, sPanel);
                GUILayout.BeginArea(R(lr.x + 12, lr.y + 10, lr.width - 24, lr.height - 20));
                GUILayout.Label(names.Count == 0 ? "Noch keine Karten gespeichert." : "Gespeicherte Karten", sSmall);
                edLoadScroll = GUILayout.BeginScrollView(edLoadScroll);
                HandleWheel(ref edLoadScroll, S(lr.height - 60f));
                foreach (var n in names)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(n, sSmall);
                    string nn = n;
                    if (GUILayout.Button("Laden", sBtnSmall, GUILayout.Width(S(100)), GUILayout.Height(S(34))))
                    {
                        var m = CustomMap.Decode(MapStore.LoadRaw(nn));
                        if (m != null) { edMap = m; edUndo.Clear(); edDirty = true; edShowLoad = false; EdMessage(Loc.T("Geladen: ") + m.Name); }
                    }
                    if (GUILayout.Button("X", sBtnSmall, GUILayout.Width(S(44)), GUILayout.Height(S(34)))) MapStore.Delete(nn);
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndScrollView();
                GUILayout.EndArea();
                return;   // Liste offen: nicht in die Karte malen
            }

            // ---- Eingabe ----
            var e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Z && (e.control || e.command)) { EdUndo(); e.Use(); }
            Rect vr = R(edView);
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && vr.Contains(e.mousePosition))
            {
                Vector2 cell = new Vector2((e.mousePosition.x - vr.x) / (edScale * sc), (vr.yMax - e.mousePosition.y) / (edScale * sc));
                bool right = e.button == 1;
                bool objTool = edTool >= 4;
                if (objTool)
                {
                    if (e.type == EventType.MouseDown) EdObject(cell, right);
                }
                else
                {
                    if (e.type == EventType.MouseDown) EdPushUndo();
                    EdPaint(cell, right);
                }
                e.Use();
            }
            // Pinsel-Vorschau
            if (edTool < 4 && vr.Contains(e.mousePosition))
            {
                float rr = (edBrush + 0.5f) * edScale * sc;
                var c0 = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.35f);
                GUI.DrawTexture(new Rect(e.mousePosition.x - rr, e.mousePosition.y - rr, rr * 2f, rr * 2f), texWhite);
                GUI.color = c0;
            }
        }

        ModConfig LobbyCfgOrDefault() => server != null ? server.Cfg : (cCfg ?? Defs.Cfg);

        static int SizeIndexFor(int w)
        {
            int[] ws = { 1100, 1600, 2400, 3200, 4400 };
            int best = 0;
            for (int i = 1; i < ws.Length; i++) if (Mathf.Abs(ws[i] - w) < Mathf.Abs(ws[best] - w)) best = i;
            return best;
        }

        void EdResize(int idx)
        {
            idx = Mathf.Clamp(idx, 0, ModConfig.Sizes.Length - 1);
            int[] ws = { 1100, 1600, 2400, 3200, 4400 }, hs = { 640, 760, 1000, 1200, 1400 };
            if (ws[idx] == edMap.W) return;
            edMap = edMap.Resized(ws[idx], hs[idx]);
            edUndo.Clear();
            edDirty = true;
        }

        void EdUndo()
        {
            if (edUndo.Count == 0) return;
            var c = edUndo[edUndo.Count - 1];
            edUndo.RemoveAt(edUndo.Count - 1);
            if (c.Length == edMap.Cells.Length) { edMap.Cells = c; edDirty = true; }
        }
    }
}
