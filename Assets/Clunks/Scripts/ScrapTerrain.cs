using System;
using UnityEngine;

namespace Clunks
{
    /// <summary>
    /// Pixelgenaues, zerstörbares Terrain (Worms-Prinzip).
    /// Mask: 0 = Luft, 1 = Schrotthaufen, 2 = Stahl (hält Explosionen besser aus), 3 = Gummi/Reifen.
    /// Die Maske wird auf allen Geräten identisch aus dem Seed erzeugt und nur über ganzzahlige
    /// Explosionsereignisse verändert – dadurch bleiben Host und Clients synchron.
    /// Optik: Kacheln à 256 px, dazu zwei abgedunkelte, versetzte Kopien als "Tiefe" (2.5D).
    /// </summary>
    public class ScrapTerrain
    {
        public readonly int W, H;
        public readonly byte[] Mask;
        public int Version;   // zählt jede Geländeänderung (z. B. für die Minikarte)

        const int Tile = 256;
        bool visual;
        Color32[] colors;
        byte[] scorch;
        int tilesX, tilesY;
        Texture2D[] tex;
        bool[] dirty;
        Color32[] tileBuf;
        GameObject root;

        static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        static readonly Vector2[] Ring16 = BuildRing(16);
        static readonly Vector2[] Ring8 = BuildRing(8);

        public ScrapTerrain(int w, int h)
        {
            W = w; H = h;
            Mask = new byte[w * h];
        }

        static Vector2[] BuildRing(int n)
        {
            var a = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float ang = i * Mathf.PI * 2f / n;
                a[i] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            }
            return a;
        }

        // ---------------- Abfragen ----------------

        public bool Solid(int x, int y)
        {
            if ((uint)x >= (uint)W || (uint)y >= (uint)H) return false;
            return Mask[y * W + x] != 0;
        }

        public bool SolidAt(Vector2 p) => Solid(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));

        public bool CircleHits(Vector2 c, float r)
        {
            if (SolidAt(c)) return true;
            for (int i = 0; i < Ring16.Length; i++) if (SolidAt(c + Ring16[i] * r)) return true;
            float r2 = r * 0.55f;
            for (int i = 0; i < Ring8.Length; i++) if (SolidAt(c + Ring8[i] * r2)) return true;
            return false;
        }

        public int SurfaceY(int x)
        {
            x = Mathf.Clamp(x, 0, W - 1);
            for (int y = H - 1; y >= 0; y--) if (Mask[y * W + x] != 0) return y + 1;
            return 0;
        }

        /// <summary>Alle Stellen in Spalte x, auf denen ein Bot stehen kann (für Höhlen/Brücken).</summary>
        public void FloorsAt(int x, System.Collections.Generic.List<int> result, int clearance)
        {
            result.Clear();
            if (x < 0 || x >= W) return;
            for (int y = 1; y < H - clearance; y++)
            {
                if (Mask[(y - 1) * W + x] == 0 || Mask[y * W + x] != 0) continue;
                bool free = true;
                for (int k = 0; k < clearance; k++) if (Mask[(y + k) * W + x] != 0) { free = false; break; }
                if (free) result.Add(y);
            }
        }

        public Vector2 NormalAt(Vector2 p, float rad = 4f)
        {
            Vector2 n = Vector2.zero;
            for (int i = 0; i < Ring16.Length; i++)
                if (SolidAt(p + Ring16[i] * rad)) n -= Ring16[i];
            return n.sqrMagnitude < 0.0001f ? Vector2.up : n.normalized;
        }

        // ---------------- Generierung (deterministisch) ----------------

        /// <summary>
        /// Erzeugt eine Karte. style: 1 = Hügel, 2 = Inseln, 3 = Höhle, 4 = Canyon.
        /// Alle Zufallswerte kommen aus dem Seed – jede Partie sieht anders aus, ist aber auf allen Geräten gleich.
        /// </summary>
        /// <summary>Gelände aus einer selbst gezeichneten Karte übernehmen (4-px-Zellen → Pixel).</summary>
        public void LoadCustom(CustomMap m)
        {
            Version++;
            for (int y = 0; y < H; y++)
            {
                int cy = y / CustomMap.Cell;
                for (int x = 0; x < W; x++) Mask[y * W + x] = m.Get(x / CustomMap.Cell, cy);
            }
        }

        public void Generate(int seed, int style = 1, MapMod mm = null)
        {
            if (mm == null) mm = new MapMod();
            Array.Clear(Mask, 0, Mask.Length);
            var rng = new System.Random(seed);
            var hgt = new double[W];
            double rough = (0.7 + rng.NextDouble() * 0.7) * mm.hills;
            Octave(rng, hgt, 700, 170 * rough);
            Octave(rng, hgt, 260, 90 * rough);
            Octave(rng, hgt, 90, 30 * rough);
            Octave(rng, hgt, 28, 8);
            Octave(rng, hgt, 9, 2.0);

            int baseH = (int)(H * (0.32 + rng.NextDouble() * 0.12) * mm.height);
            if (style == 3) baseH = (int)(H * 0.26 * mm.height);
            double sizeF = W / 2400.0; // größere Karten bekommen entsprechend mehr Objekte
            var heights = new int[W];
            const int margin = 240;

            // Inseln: Maske aus mehreren Hügeln, dazwischen Säure
            double[] islandMask = null;
            if (style == 2)
            {
                islandMask = new double[W];
                int islands = 4 + rng.Next(3);
                double span = (W - 2.0 * margin) / islands;
                for (int k = 0; k < islands; k++)
                {
                    double c = margin + span * (k + 0.5) + (rng.NextDouble() - 0.5) * span * 0.3;
                    double wdt = span * (0.32 + rng.NextDouble() * 0.15);
                    for (int x = 0; x < W; x++)
                    {
                        double d = Math.Abs(x - c) / wdt;
                        if (d >= 1) continue;
                        double v = 1 - d * d;
                        if (v > islandMask[x]) islandMask[x] = v;
                    }
                }
            }

            for (int x = 0; x < W; x++)
            {
                double e = 1;
                if (x < margin) e = x / (double)margin;
                else if (x > W - 1 - margin) e = (W - 1 - x) / (double)margin;
                e = e * e * (3 - 2 * e);
                double hv = baseH + hgt[x];
                if (style == 4)
                {
                    // Canyon: Terrassen und tiefe Schluchten
                    double n = hgt[x] / 120.0;
                    hv = baseH + Math.Sign(n) * Math.Pow(Math.Abs(n), 0.6) * 200.0;
                    hv = Math.Floor(hv / 46.0) * 46.0;
                }
                if (islandMask != null) hv = islandMask[x] < 0.08 ? 0 : hv * (0.35 + 0.65 * islandMask[x]);
                int h = (int)(hv * (0.15 + 0.85 * e));
                if (h < 0) h = 0;
                if (h > H - 160) h = H - 160;
                heights[x] = h;
                for (int y = 0; y < h; y++) Mask[y * W + x] = 1;
            }

            if (style == 3)
            {
                // Höhle: Decke mit Tropfsteinen, nur in der Mitte offen genug zum Spielen
                var ceil = new double[W];
                Octave(rng, ceil, 300, 90);
                Octave(rng, ceil, 70, 30);
                Octave(rng, ceil, 18, 10);
                int ceilBase = (int)(H * 0.30);
                for (int x = 0; x < W; x++)
                {
                    int ch = (int)(ceilBase + ceil[x]);
                    if (x < margin || x > W - 1 - margin) ch = (int)(ch * 0.6);
                    ch = Math.Max(30, Math.Min(ch, H - heights[x] - 110));
                    for (int y = H - ch; y < H; y++) Mask[y * W + x] = 1;
                }
                int stal = (int)((12 + rng.Next(10)) * mm.towers * sizeF);
                for (int k = 0; k < stal; k++)
                {
                    int sx = rng.Next(200, W - 200);
                    int top = H - 1;
                    while (top > 0 && Mask[top * W + sx] != 0) top--;
                    int len = rng.Next(30, 110), wdt = rng.Next(8, 18);
                    for (int i = 0; i < len; i++)
                    {
                        int hw = wdt * (len - i) / len;
                        int y = top - i;
                        if (y <= heights[sx] + 60) break;
                        for (int x = sx - hw; x <= sx + hw; x++)
                            if (x >= 0 && x < W && y >= 0) Mask[y * W + x] = 1;
                    }
                }
            }

            // Höhlen
            int caves = (int)((5 + rng.Next(4)) * mm.caves * sizeF);
            for (int c = 0; c < caves; c++)
            {
                int cx = rng.Next(250, W - 250);
                int cy = rng.Next(80, Math.Max(81, heights[cx] - 50));
                int rx = rng.Next(40, 110);
                int ry = rng.Next(20, 48);
                Ellipse(cx, cy, rx, ry, 0);
            }

            // Eingegrabene Autowracks
            int cars = (int)((10 + rng.Next(6)) * mm.wrecks * sizeF);
            for (int c = 0; c < cars; c++)
            {
                int cx = rng.Next(200, W - 200);
                int top = heights[cx];
                if (top < 80) continue;
                int cy = rng.Next(50, top + 6);
                int len = rng.Next(56, 86);
                int ht = rng.Next(16, 22);
                bool cabin = rng.Next(2) == 0;
                FillRect(cx - len / 2, cy, len, ht, 2);
                if (cabin) FillRect(cx - len / 4, cy + ht, len / 2, ht * 2 / 3, 2);
                FillDisc(cx - len / 3, cy, 8, 3);
                FillDisc(cx + len / 3, cy, 8, 3);
                FillDisc(cx - len / 3, cy, 3, 2);
                FillDisc(cx + len / 3, cy, 3, 2);
            }

            // Schwebende Stahlträger (Brücken)
            int girders = (int)((4 + rng.Next(3)) * mm.girders * sizeF);
            for (int g = 0; g < girders; g++)
            {
                int len = rng.Next(120, 260);
                int gx = rng.Next(150, W - 150 - len);
                int top = 0;
                for (int x = gx; x < gx + len; x++) top = Math.Max(top, heights[x]);
                int gy = top + rng.Next(60, 170);
                if (gy > H - 90) continue;
                FillRect(gx, gy, len, 12, 2);
                for (int k = 6; k < len - 8; k += 18) FillRect(gx + k, gy + 3, 8, 6, 0);
                if (rng.Next(2) == 0)
                {
                    int px = gx + rng.Next(10, len - 10);
                    FillRect(px, heights[px] - 4, 8, gy - heights[px] + 4, 2);
                }
            }

            // Canyon: einzelne hohe Schrott-Türme
            if (style == 4)
            {
                int towers = (int)((3 + rng.Next(3)) * mm.towers * sizeF);
                for (int k = 0; k < towers; k++)
                {
                    int tx = rng.Next(250, W - 250);
                    int tw = rng.Next(26, 50);
                    int th = rng.Next(120, 260);
                    int bottom = heights[tx] - 10;
                    FillRect(tx - tw / 2, bottom, tw, th, 1);
                    FillRect(tx - tw / 2 - 10, bottom + th, tw + 20, 10, 2);
                }
            }

            // Reifenstapel
            int stacks = (int)((5 + rng.Next(5)) * mm.wrecks * sizeF);
            for (int s = 0; s < stacks; s++)
            {
                int tx = rng.Next(200, W - 200);
                int ty = heights[tx];
                if (ty < 60) continue;
                int n = 1 + rng.Next(3);
                for (int k = 0; k < n; k++)
                {
                    FillDisc(tx, ty + 9 + k * 17, 11, 3);
                    FillDisc(tx, ty + 9 + k * 17, 4, 2);
                }
            }
        }

        static void Octave(System.Random rng, double[] h, int period, double amp)
        {
            int n = h.Length / period + 3;
            var pts = new double[n];
            for (int i = 0; i < n; i++) pts[i] = rng.NextDouble() * 2 - 1;
            for (int x = 0; x < h.Length; x++)
            {
                double f = (double)x / period;
                int i0 = (int)f;
                double t = f - i0;
                t = t * t * (3 - 2 * t);
                h[x] += (pts[i0] * (1 - t) + pts[i0 + 1] * t) * amp;
            }
        }

        void FillRect(int x0, int y0, int w, int h, byte m)
        {
            for (int y = Math.Max(0, y0); y < Math.Min(H, y0 + h); y++)
                for (int x = Math.Max(0, x0); x < Math.Min(W, x0 + w); x++)
                    Mask[y * W + x] = m;
        }

        void FillDisc(int cx, int cy, int r, byte m)
        {
            int r2 = r * r;
            for (int y = Math.Max(0, cy - r); y <= Math.Min(H - 1, cy + r); y++)
                for (int x = Math.Max(0, cx - r); x <= Math.Min(W - 1, cx + r); x++)
                {
                    int dx = x - cx, dy = y - cy;
                    if (dx * dx + dy * dy <= r2) Mask[y * W + x] = m;
                }
        }

        void Ellipse(int cx, int cy, int rx, int ry, byte m)
        {
            long rx2 = (long)rx * rx, ry2 = (long)ry * ry, lim = rx2 * ry2;
            for (int y = Math.Max(0, cy - ry); y <= Math.Min(H - 1, cy + ry); y++)
                for (int x = Math.Max(0, cx - rx); x <= Math.Min(W - 1, cx + rx); x++)
                {
                    long dx = x - cx, dy = y - cy;
                    if (dx * dx * ry2 + dy * dy * rx2 <= lim) Mask[y * W + x] = m;
                }
        }

        // ---------------- Zerstörung ----------------

        /// <summary>Rein ganzzahlig, damit alle Geräte exakt dasselbe Loch bekommen.</summary>
        /// <summary>Kodierung im Carve-Protokoll: Radius ab diesem Wert = Brenner/Bohrer, der auch Stahl schneidet.</summary>
        public const int CutSteelFlag = 1000;

        /// <summary>Eintrag aus dem Carve-Protokoll anwenden (z = Radius, ab CutSteelFlag mit Stahlschnitt).</summary>
        public void CarveEntry(int cx, int cy, int z)
        {
            if (z >= CutSteelFlag) Carve(cx, cy, z - CutSteelFlag, true);
            else Carve(cx, cy, z);
        }

        public void Carve(int cx, int cy, int r, bool cutSteel = false)
        {
            if (r <= 0) return;
            Version++;
            int r2 = r * r;
            int rm = r * 6 / 10, rm2 = rm * rm;     // Stahl wird nur im inneren Bereich zerstört
            int rs = r + 5, rs2 = rs * rs;          // Brandspuren-Ring
            int x0 = Math.Max(0, cx - rs), x1 = Math.Min(W - 1, cx + rs);
            int y0 = Math.Max(0, cy - rs), y1 = Math.Min(H - 1, cy + rs);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int dx = x - cx, dy = y - cy, d2 = dx * dx + dy * dy;
                    if (d2 > rs2) continue;
                    int i = y * W + x;
                    byte m = Mask[i];
                    if (m == 0) continue;
                    bool remove = d2 <= r2 && (m != 2 || cutSteel || d2 <= rm2);
                    if (remove) Mask[i] = 0;
                    else if (visual)
                    {
                        float d = Mathf.Sqrt(d2);
                        float inner = r * 0.6f;
                        float s = Mathf.Clamp01(1f - (d - inner) / Mathf.Max(1f, rs - inner));
                        byte v = (byte)(s * 200f);
                        if (v > scorch[i]) scorch[i] = v;
                    }
                }
            }
            if (visual) Recolor(cx - rs - 2, cy - rs - 10, cx + rs + 2, cy + rs + 2);
        }

        /// <summary>Stahlträger einsetzen – rein ganzzahlig über die Winkeltabelle, daher überall identisch.</summary>
        public void Build(int cx, int cy, int angIdx)
        {
            Version++;
            int i0 = ((angIdx % 12) + 12) % 12;
            int c = Defs.Cos1024[i0], s = Defs.Sin1024[i0];
            int halfL = Defs.GirderLen / 2, halfT = Defs.GirderThick / 2;
            long limL = (long)halfL * 1024, limT = (long)halfT * 1024 + 512;
            int ext = halfL + halfT + 1;
            int x0 = Math.Max(0, cx - ext), x1 = Math.Min(W - 1, cx + ext);
            int y0 = Math.Max(0, cy - ext), y1 = Math.Min(H - 1, cy + ext);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    long dx = x - cx, dy = y - cy;
                    long u = dx * c + dy * s;
                    long v = -dx * s + dy * c;
                    if (u < -limL || u > limL || v < -limT || v > limT) continue;
                    int i = y * W + x;
                    Mask[i] = 2;
                    if (visual) scorch[i] = 0;
                }
            }
            if (visual) Recolor(x0 - 2, y0 - 10, x1 + 2, y1 + 2);
        }

        // ---------------- Darstellung ----------------

        public void BuildVisual()
        {
            if (visual) return;
            visual = true;
            colors = new Color32[W * H];
            scorch = new byte[W * H];

            for (int x = 0; x < W; x++)
            {
                int run = 0;
                for (int y = H - 1; y >= 0; y--)
                {
                    int i = y * W + x;
                    if (Mask[i] == 0) { run = 0; colors[i] = Clear; continue; }
                    colors[i] = ComputeColor(x, y, run > 8 ? 8 : run);
                    run++;
                }
            }

            tilesX = (W + Tile - 1) / Tile;
            tilesY = (H + Tile - 1) / Tile;
            tex = new Texture2D[tilesX * tilesY];
            dirty = new bool[tex.Length];
            tileBuf = new Color32[Tile * Tile];
            root = new GameObject("Terrain");

            for (int ty = 0; ty < tilesY; ty++)
            {
                for (int tx = 0; tx < tilesX; tx++)
                {
                    int idx = ty * tilesX + tx;
                    var t = new Texture2D(Tile, Tile, TextureFormat.RGBA32, false)
                    {
                        filterMode = FilterMode.Point,
                        wrapMode = TextureWrapMode.Clamp
                    };
                    tex[idx] = t;
                    UploadTile(tx, ty);
                    var sprite = Sprite.Create(t, new Rect(0, 0, Tile, Tile), Vector2.zero, Defs.PPU, 0, SpriteMeshType.FullRect);
                    var basePos = new Vector3(tx * Tile / Defs.PPU, ty * Tile / Defs.PPU, 0f);

                    // Front
                    MakeTileRenderer("T" + idx, sprite, basePos, -500, Color.white);
                    // Seitenfläche (Tiefe) – zwei versetzte, dunklere Kopien = 2.5D-Effekt
                    MakeTileRenderer("D1_" + idx, sprite, basePos + new Vector3(0.17f, 0.14f, 0f), -510, Themes.Current.Depth1);
                    MakeTileRenderer("D2_" + idx, sprite, basePos + new Vector3(0.36f, 0.30f, 0f), -515, Themes.Current.Depth2);
                }
            }
        }

        void MakeTileRenderer(string name, Sprite s, Vector3 pos, int order, Color c)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            sr.color = c;
        }

        public void DestroyVisual()
        {
            if (!visual) return;
            visual = false;
            if (root != null) UnityEngine.Object.Destroy(root);
            if (tex != null) foreach (var t in tex) if (t != null) UnityEngine.Object.Destroy(t);
            tex = null;
            colors = null;
            scorch = null;
        }

        static uint Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        static byte C(float v) => (byte)Mathf.Clamp(v, 0f, 255f);

        Color32 ComputeColor(int x, int y, int top)
        {
            int i = y * W + x;
            byte m = Mask[i];
            if (m == 0) return Clear;
            var th = Themes.Current;
            bool airBelow = y > 0 && Mask[i - W] == 0;
            bool airSide = (x > 0 && Mask[i - 1] == 0) || (x < W - 1 && Mask[i + 1] == 0);
            uint h = Hash(x, y);
            float r, g, b;
            float glow = 0f;   // leuchtende Pixel (Glut, Neon) werden nicht abgedunkelt

            if (m == 1)
            {
                Color32 c = MainColor(th, x, y, h, ref glow);
                r = c.r; g = c.g; b = c.b;
                if (top < th.TopDepth) { r = th.Top.r; g = th.Top.g; b = th.Top.b; glow = 0f; }
                else if (top < th.TopDepth + 3)
                {
                    float t = (top - th.TopDepth) / 3f;
                    r = Mathf.Lerp(th.TopFade.r, r, t); g = Mathf.Lerp(th.TopFade.g, g, t); b = Mathf.Lerp(th.TopFade.b, b, t);
                }
                // Dschungel: herabhängendes Moos/Gras an der Oberkante
                if (th.Pattern == 3 && top >= th.TopDepth && top < th.TopDepth + 4 && (h % 5) == 0)
                { r = th.Accent.r; g = th.Accent.g; b = th.Accent.b; }
            }
            else if (m == 2)
            {
                r = th.Steel.r; g = th.Steel.g; b = th.Steel.b;
                bool seam = (x % 48) == 0 || (y % 20) == 0;
                bool rivet = ((x % 48) == 4 || (x % 48) == 44) && (y % 20) == 10;
                if (seam) { r *= 0.7f; g *= 0.7f; b *= 0.72f; }
                if (rivet) { r = Mathf.Min(255, r * 1.45f); g = Mathf.Min(255, g * 1.45f); b = Mathf.Min(255, b * 1.4f); }
                if (top < 1) { r = th.SteelTop.r; g = th.SteelTop.g; b = th.SteelTop.b; if (th.Pattern >= 4) glow = 1f; }
                if (th.Pattern == 3 && (Hash(x / 3, y / 3) % 7) == 0) { r = th.Accent.r; g = th.Accent.g; b = th.Accent.b; } // bewachsen
                if (th.Pattern == 2 && (h % 9) == 0) { r = 236; g = 244; b = 252; }                                          // Reif
            }
            else
            {
                r = th.Rubber.r; g = th.Rubber.g; b = th.Rubber.b;
                if (((x + y) % 6) == 0) { r *= 0.72f; g *= 0.72f; b *= 0.72f; }
                if (top < 1) { r = th.RubberTop.r; g = th.RubberTop.g; b = th.RubberTop.b; }
            }

            float shade = 1f - Mathf.Min(top, 8) * 0.012f;
            if (airBelow) shade *= 0.62f;
            else if (airSide) shade *= 0.82f;
            shade *= 1f + (((h & 255) / 255f) - 0.5f) * 0.14f;
            shade = Mathf.Lerp(shade, 1f, glow);
            shade *= 1f - scorch[i] / 255f * 0.7f;
            return new Color32(C(r * shade), C(g * shade), C(b * shade), 255);
        }

        /// <summary>Muster des Hauptmaterials je Welt.</summary>
        Color32 MainColor(Theme th, int x, int y, uint h, ref float glow)
        {
            var mat = th.Mat;
            switch (th.Pattern)
            {
                case 1: // Rostwüste: wellige Sandsteinschichten mit Körnung
                {
                    int band = (y + (int)(Mathf.Sin(x * 0.021f) * 9f + Mathf.Sin(x * 0.057f + 1.3f) * 4f)) / 7;
                    var c = mat[(int)(Hash(band, 77) % (uint)mat.Length)];
                    if ((h % 23) == 0) c = th.Accent;              // dunkle Steinchen
                    return c;
                }
                case 2: // Eisfabrik: große Eisschollen mit hellen Rissen
                {
                    int cx = (x + y / 2) / 22, cy = (y - x / 3) / 16;
                    var c = mat[(int)(Hash(cx + 4001, cy + 17) % (uint)mat.Length)];
                    int lx = (x + y / 2) % 22, ly = ((y - x / 3) % 16 + 16) % 16;
                    uint ch = Hash(cx + 7, cy + 99);
                    if ((lx == 0 && (ch % 3) == 0) || (ly == 0 && (ch % 4) == 1)) c = th.Accent;   // einzelne Risse
                    else if (((x - y * 2) % 37 + 37) % 37 == 0 && (ch % 2) == 0) c = th.Accent;      // Schrägrisse
                    else if (((x * 3 + y) % 29) == 0) c = new Color32(230, 246, 255, 255); // Glitzern
                    return c;
                }
                case 3: // Dschungelruine: Erde mit eingelagerten Steinen und Wurzeln
                {
                    uint stone = Hash(x / 9 + 911, y / 7 + 33);
                    if ((stone % 5) == 0)
                    {
                        int lx = x % 9, ly = y % 7;
                        if (lx > 0 && ly > 0 && lx < 8) return mat[2 + (int)(stone % 2)];
                    }
                    if (((x + (y / 3)) % 31) == 0 && (h % 3) != 0) return mat[4];   // Wurzeln
                    return mat[(int)(Hash(x / 4, y / 4) % 2)];
                }
                case 4: // Gießerei: Basaltblöcke mit glühenden Adern
                {
                    var c = mat[(int)(Hash(x / 7 + 55, y / 6 + 9) % (uint)mat.Length)];
                    float vein = Mathf.Sin(x * 0.045f + Mathf.Sin(y * 0.06f) * 2.2f) + Mathf.Sin(y * 0.08f + x * 0.013f);
                    if (Mathf.Abs(vein) < 0.06f && (h % 4) != 0) { glow = 1f; return th.Accent; }
                    if (Mathf.Abs(vein) < 0.12f) return new Color32(150, 60, 30, 255);
                    return c;
                }
                case 5: // Neonstadt: Betonblöcke mit Fenstern und Leuchtstreifen
                {
                    int bx = x / 40, by = y / 32;
                    uint bh = Hash(bx + 123, by + 456);
                    var c = mat[(int)(bh % (uint)mat.Length)];
                    int lx = x % 40, ly = y % 32;
                    if (lx < 2 || ly < 2) return new Color32((byte)(c.r * 0.7f), (byte)(c.g * 0.7f), (byte)(c.b * 0.75f), 255);
                    if (ly == 16 && (bh % 4) == 0) { glow = 1f; return (bh % 8) == 0 ? th.Accent : new Color32(80, 240, 255, 255); }
                    bool win = (lx % 10) >= 3 && (lx % 10) <= 7 && (ly % 10) >= 4 && (ly % 10) <= 8;
                    if (win)
                    {
                        bool lit = (Hash(x / 10, y / 10) % 3) == 0;
                        if (lit) { glow = 0.7f; return new Color32(255, 226, 130, 255); }
                        return new Color32(34, 36, 50, 255);
                    }
                    return c;
                }
                default: // Schrottplatz: zusammengepresste Schrottblöcke
                {
                    uint cell = Hash(x / 6 + 9173, (y + (x / 6 % 2) * 3) / 5 + 311);
                    int k = (int)(cell % 20);
                    if (k < 9) return mat[0];
                    if (k < 13) return mat[1];
                    if (k < 16) return mat[2];
                    if (k < 18) return mat[3];
                    if (k < 19) return mat[4];
                    return mat[5];
                }
            }
        }

        void Recolor(int xa, int ya, int xb, int yb)
        {
            xa = Math.Max(0, xa); ya = Math.Max(0, ya);
            xb = Math.Min(W - 1, xb); yb = Math.Min(H - 1, yb);
            if (xa > xb || ya > yb) return;
            for (int y = ya; y <= yb; y++)
            {
                for (int x = xa; x <= xb; x++)
                {
                    int i = y * W + x;
                    if (Mask[i] == 0) { colors[i] = Clear; continue; }
                    int top = 0;
                    while (top < 8 && Solid(x, y + top + 1)) top++;
                    colors[i] = ComputeColor(x, y, top);
                }
            }
            int tx0 = xa / Tile, tx1 = xb / Tile, ty0 = ya / Tile, ty1 = yb / Tile;
            for (int ty = ty0; ty <= ty1; ty++)
                for (int tx = tx0; tx <= tx1; tx++)
                    dirty[ty * tilesX + tx] = true;
        }

        /// <summary>Einmal pro Frame aufrufen – lädt nur veränderte Kacheln hoch.</summary>
        public void Flush()
        {
            if (!visual || dirty == null) return;
            for (int ty = 0; ty < tilesY; ty++)
                for (int tx = 0; tx < tilesX; tx++)
                {
                    int idx = ty * tilesX + tx;
                    if (!dirty[idx]) continue;
                    dirty[idx] = false;
                    UploadTile(tx, ty);
                }
        }

        void UploadTile(int tx, int ty)
        {
            int ox = tx * Tile, oy = ty * Tile;
            int n = Math.Min(Tile, W - ox);
            for (int y = 0; y < Tile; y++)
            {
                int gy = oy + y;
                int row = y * Tile;
                if (gy >= H)
                {
                    for (int x = 0; x < Tile; x++) tileBuf[row + x] = Clear;
                    continue;
                }
                Array.Copy(colors, gy * W + ox, tileBuf, row, n);
                for (int x = n; x < Tile; x++) tileBuf[row + x] = Clear;
            }
            var t = tex[ty * tilesX + tx];
            t.SetPixels32(tileBuf);
            t.Apply(false);
        }
    }
}
