using System;
using System.Collections.Generic;
using UnityEngine;

namespace Clunks
{
    /// <summary>
    /// Alle Grafiken werden zur Laufzeit prozedural erzeugt – das Projekt braucht keine Assets.
    /// Eigene Pixel-Art kann später einfach die Sprites hier ersetzen.
    /// </summary>
    public static class ProcTex
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Texture2D NewTex(int w, int h, bool point = false)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = point ? FilterMode.Point : FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            return t;
        }

        public static Sprite MakeSprite(Texture2D t, float ppu, Vector2 pivot)
        {
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), pivot, ppu, 0, SpriteMeshType.FullRect);
        }

        static Sprite Cached(string key, Func<Sprite> make)
        {
            Sprite s;
            if (!cache.TryGetValue(key, out s) || s == null)
            {
                s = make();
                cache[key] = s;
            }
            return s;
        }

        static Texture2D FromPixels(Color32[] p, int w, int h, bool point)
        {
            var t = NewTex(w, h, point);
            t.SetPixels32(p);
            t.Apply(false);
            return t;
        }

        static Color32[] Blank(int w, int h) => new Color32[w * h];

        static void Px(Color32[] p, int w, int h, int x, int y, Color32 c)
        {
            if ((uint)x < (uint)w && (uint)y < (uint)h) p[y * w + x] = c;
        }

        static void FillRect(Color32[] p, int w, int h, int x0, int y0, int rw, int rh, Color32 c)
        {
            for (int y = y0; y < y0 + rh; y++)
                for (int x = x0; x < x0 + rw; x++)
                    Px(p, w, h, x, y, c);
        }

        static void FillDisc(Color32[] p, int w, int h, float cx, float cy, float r, Color32 c)
        {
            for (int y = (int)(cy - r - 1); y <= (int)(cy + r + 1); y++)
                for (int x = (int)(cx - r - 1); x <= (int)(cx + r + 1); x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    if (dx * dx + dy * dy <= r * r) Px(p, w, h, x, y, c);
                }
        }

        static Color32 G(byte v, byte a = 255) => new Color32(v, v, v, a);

        // ---------------- Grundformen ----------------

        public static Sprite White => Cached("white", () =>
        {
            var p = Blank(4, 4);
            for (int i = 0; i < p.Length; i++) p[i] = new Color32(255, 255, 255, 255);
            return MakeSprite(FromPixels(p, 4, 4, true), 4, new Vector2(0.5f, 0.5f));
        });

        public static Sprite WhiteBL => Cached("whiteBL", () =>
        {
            var p = Blank(4, 4);
            for (int i = 0; i < p.Length; i++) p[i] = new Color32(255, 255, 255, 255);
            return MakeSprite(FromPixels(p, 4, 4, true), 4, Vector2.zero);
        });

        /// <summary>Weicher Kreis, 1 Einheit Durchmesser.</summary>
        public static Sprite SoftCircle => Cached("soft", () =>
        {
            const int n = 64;
            var p = Blank(n, n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    p[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            return MakeSprite(FromPixels(p, n, n, false), n, new Vector2(0.5f, 0.5f));
        });

        /// <summary>Harter Kreis mit Kantenglättung, 1 Einheit Durchmesser.</summary>
        public static Sprite Circle => Cached("circle", () =>
        {
            const int n = 64;
            var p = Blank(n, n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - n / 2f, dy = y + 0.5f - n / 2f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(n / 2f - d);
                    p[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            return MakeSprite(FromPixels(p, n, n, false), n, new Vector2(0.5f, 0.5f));
        });

        public static Sprite Ring => Cached("ring", () =>
        {
            const int n = 64;
            var p = Blank(n, n);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x + 0.5f - n / 2f, dy = y + 0.5f - n / 2f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - 26f) / 4f);
                    p[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            return MakeSprite(FromPixels(p, n, n, false), n, new Vector2(0.5f, 0.5f));
        });

        /// <summary>Nach unten zeigendes Dreieck.</summary>
        public static Sprite Triangle => Cached("tri", () =>
        {
            const int n = 32;
            var p = Blank(n, n);
            for (int y = 0; y < n; y++)
            {
                float half = (y + 0.5f) / n * (n / 2f);
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - n / 2f);
                    float a = Mathf.Clamp01(half - dx + 0.5f);
                    p[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            return MakeSprite(FromPixels(p, n, n, false), n, new Vector2(0.5f, 0.5f));
        });

        public static Sprite SkyGradient => Cached("sky", () =>
        {
            const int h = 256;
            var p = Blank(2, h);
            Color top = new Color(0.10f, 0.08f, 0.22f), mid = new Color(0.55f, 0.24f, 0.38f), bot = new Color(0.98f, 0.58f, 0.32f);
            for (int y = 0; y < h; y++)
            {
                float t = y / (h - 1f);
                Color c = t < 0.45f ? Color.Lerp(bot, mid, t / 0.45f) : Color.Lerp(mid, top, (t - 0.45f) / 0.55f);
                p[y * 2] = c;
                p[y * 2 + 1] = c;
            }
            return MakeSprite(FromPixels(p, 2, h, false), h, new Vector2(0.5f, 0.5f));
        });

        // ---------------- Roboter (16 px pro Einheit) ----------------

        public static Sprite BotTreads => Cached("treads", () =>
        {
            const int w = 22, h = 8;
            var p = Blank(w, h);
            FillRect(p, w, h, 1, 0, w - 2, h, G(52));
            FillRect(p, w, h, 0, 1, w, h - 2, G(52));
            FillRect(p, w, h, 1, h - 1, w - 2, 1, G(96));
            for (int i = 0; i < 3; i++)
            {
                float cx = 4.5f + i * 6.5f;
                FillDisc(p, w, h, cx, 3.5f, 2.8f, G(110));
                FillDisc(p, w, h, cx, 3.5f, 1.2f, G(34));
            }
            for (int x = 1; x < w - 1; x += 3) Px(p, w, h, x, 0, G(30));
            return MakeSprite(FromPixels(p, w, h, true), Defs.PPU, new Vector2(0.5f, 0.5f));
        });

        /// <summary>Weiß/grau – wird mit der Teamfarbe eingefärbt.</summary>
        public static Sprite BotBody => Cached("body", () =>
        {
            const int w = 16, h = 12;
            var p = Blank(w, h);
            FillRect(p, w, h, 1, 0, w - 2, h, G(235));
            FillRect(p, w, h, 0, 1, w, h - 2, G(235));
            FillRect(p, w, h, 1, 0, w - 2, 3, G(170));
            FillRect(p, w, h, 2, h - 2, w - 4, 1, G(255));
            FillRect(p, w, h, 3, 5, w - 6, 1, G(150));
            Px(p, w, h, 3, 8, G(120)); Px(p, w, h, w - 4, 8, G(120));
            Px(p, w, h, 3, 3, G(120)); Px(p, w, h, w - 4, 3, G(120));
            for (int y = 0; y < h; y++) { Px(p, w, h, 0, y, G(140)); Px(p, w, h, w - 1, y, G(140)); }
            return MakeSprite(FromPixels(p, w, h, true), Defs.PPU, new Vector2(0.5f, 0.5f));
        });

        public static Sprite BotHead => Cached("head", () =>
        {
            const int w = 12, h = 8;
            var p = Blank(w, h);
            FillRect(p, w, h, 1, 0, w - 2, h, new Color32(70, 74, 86, 255));
            FillRect(p, w, h, 0, 1, w, h - 2, new Color32(70, 74, 86, 255));
            FillRect(p, w, h, 1, h - 1, w - 2, 1, new Color32(120, 126, 140, 255));
            FillRect(p, w, h, 4, 2, 7, 3, new Color32(20, 30, 36, 255));
            FillRect(p, w, h, 5, 3, 5, 1, new Color32(90, 245, 255, 255));
            Px(p, w, h, 9, 3, new Color32(220, 255, 255, 255));
            return MakeSprite(FromPixels(p, w, h, true), Defs.PPU, new Vector2(0.5f, 0.5f));
        });

        public static Sprite BotArm => Cached("arm", () =>
        {
            const int w = 12, h = 4;
            var p = Blank(w, h);
            FillRect(p, w, h, 0, 0, w, h, new Color32(150, 152, 162, 255));
            FillRect(p, w, h, 0, 3, w, 1, new Color32(196, 198, 206, 255));
            FillRect(p, w, h, w - 3, 0, 3, h, new Color32(60, 60, 66, 255));
            return MakeSprite(FromPixels(p, w, h, true), Defs.PPU, new Vector2(0.1f, 0.5f));
        });

        // ---------------- Robo-Werkstatt: Köpfe, Augen, Hüte, Aufkleber ----------------
        // Pixel-Raster wie bei den Waffen-Symbolen (oberste Zeile zuerst), 'x' = Teamfarbe.

        static Sprite Pix(string key, string[] rows, Color x, Vector2 pivot)
        {
            return Cached(key + "_" + ColorUtility.ToHtmlStringRGBA(x), () =>
            {
                int h = rows.Length, w = 1;
                foreach (var r in rows) w = Mathf.Max(w, r.Length);
                var p = Blank(w, h);
                for (int row = 0; row < h; row++)
                    for (int col = 0; col < rows[row].Length; col++)
                        p[(h - 1 - row) * w + col] = PaletteColor(rows[row][col], x);
                return MakeSprite(FromPixels(p, w, h, true), Defs.PPU, pivot);
            });
        }

        static readonly string[][] Heads =
        {
            null, // 0 Kasten = klassischer Kopf (BotHead)
            new[] { "...cccccc...", "..cwwccccc..", ".cwccccccccc", ".cccccccccc.", "dddddddddddd", "dggggggggggd", "dddddddddddd", ".dddddddddd." },   // Kuppel
            new[] { ".gggggggggg.", "gddddddddddg", "gdkkkkkkkkdg", "gdkkkkkkkkdg", "gdkkkkkkkkdg", "gdkkkkkkkkdg", "gddddddddddg", ".gg......gg." },   // Röhre
            new[] { "..xxxxxxxx..", ".xxxxxxxxxx.", ".xxxxxxxxxx.", "xxxxxxxxxxxx", "xxxxxxxxxxxx", "xxxxxxxxxxxx", "xddddddddddx", "xxxxxxxxxxxx" },   // Eimer
            new[] { "..wwwwwwww..", ".wwwwwwwwww.", "wwwwwwwwwwww", "wwwwwwwwwwww", "wwwwwwwwwwww", ".wwwwwwwwww.", "..wkwkwkww..", "...wwwwww..." },   // Schädel
        };

        public static Sprite RoboHead(int idx, Color team)
        {
            idx = Mathf.Clamp(idx, 0, Heads.Length - 1);
            if (Heads[idx] == null) return BotHeadPlain;
            return Pix("head" + idx, Heads[idx], team, new Vector2(0.5f, 0.5f));
        }

        /// <summary>Klassischer Kopf ohne Augen (die kommen als eigene Ebene).</summary>
        public static Sprite BotHeadPlain => Cached("headplain", () =>
        {
            const int w = 12, h = 8;
            var p = Blank(w, h);
            FillRect(p, w, h, 1, 0, w - 2, h, new Color32(70, 74, 86, 255));
            FillRect(p, w, h, 0, 1, w, h - 2, new Color32(70, 74, 86, 255));
            FillRect(p, w, h, 1, h - 1, w - 2, 1, new Color32(120, 126, 140, 255));
            return MakeSprite(FromPixels(p, w, h, true), Defs.PPU, new Vector2(0.5f, 0.5f));
        });

        static readonly string[][] Eyes =
        {
            new[] { "kkkkkkk", "kcccccw", "kkkkkkk" },      // Visier
            new[] { ".ww..ww", "wkw.wkw", ".ww..ww" },      // Kulleraugen
            new[] { "..rrr..", ".rryrr.", "..rrr.." },      // Zyklop
            new[] { "rr...rr", ".rr.rr.", ".......".Replace('.', '.') }, // Böse
            new[] { ".gg.gg.", "gccgccg", ".gg.gg." },      // Brille
            new[] { "rr..rr.", "rrr.rrr", ".r...r." },      // Herzchen
        };

        public static Sprite RoboEyes(int idx)
        {
            idx = Mathf.Clamp(idx, 0, Eyes.Length - 1);
            return Pix("eyes" + idx, Eyes[idx], Color.white, new Vector2(0.5f, 0.5f));
        }

        static readonly string[][] Hats =
        {
            null,
            new[] { "..kkkkkk..", "..kkkkkk..", "..kkkkkk..", "..kkkkkk..", "..rrrrrr..", "kkkkkkkkkk" },                                   // Zylinder
            new[] { "....yyyyyy....", "...yyywyyyy...", "..yyyyyyyyyy..", ".yyyyyyyyyyyy.", "oyyyyyyyyyyyyo" },                          // Bauhelm
            new[] { "y...y...y", "yy.yyy.yy", "yyyyyyyyy", "yryycyyry", "yyyyyyyyy" },                                                  // Krone
            new[] { "....w....", "...www...", "...xyx...", "..xyxyx..", "..yxyxy..", ".xyxyxyx.", ".yxyxyxy.", "xyxyxyxyx" },               // Partyhut
            new[] { "...nnnnnn...", "..nnnnnnnn..", "..nnnnnnnn..", "..kkkkkkkk..", "nnnnnnnnnnnn", ".nnnnnnnnnn." },                    // Cowboyhut
            new[] { "....ww....", "...wwww...", "..xxxxxx..", ".xxxxxxxx.", ".xxxxxxxx.", "wwwwwwwwww" },                                // Pudelmütze
            new[] { ".....kk.....", "..gggggggg..", "kggggggggggk", "kggggggggggk", "..gggggggg..", "..dddddddd.." },                    // Kochtopf
            new[] { "w..........w", "ww..gggg..ww", ".wwggggggww.", "..gggggggg..", "..gggggggg..", ".dddddddddd." },                    // Wikingerhelm
            new[] { "rrrrr.bbbbb", ".....k.....", "....xxx....", "...xbxrx...", "..xxxxxxx..", ".kkkkkkkkk." },                          // Propellermütze
            new[] { "..yyyyyy..", ".y......y.", "..yyyyyy.." },                                                                         // Heiligenschein
        };

        public static Sprite RoboHat(int idx, Color team)
        {
            idx = Mathf.Clamp(idx, 0, Hats.Length - 1);
            if (Hats[idx] == null) return null;
            return Pix("hat" + idx, Hats[idx], team, new Vector2(0.5f, 0f));
        }

        /// <summary>Höhe (px über Körpermitte), auf der der Hut sitzt.</summary>
        public static float HatBaseY(int head, int hat)
        {
            float top = 12.5f;          // Oberkante aller Köpfe
            if (hat == 10) top += 3f;   // Heiligenschein schwebt
            if (hat == 2 || hat == 5 || hat == 8) top -= 1f;   // Helme sitzen etwas tiefer
            return top;
        }

        static readonly string[][] Decals =
        {
            null,
            new[] { "", "", "", "", "kkkkkkkkkkkkkkkk", "", "kkkkkkkkkkkkkkkk", "" },                                               // Streifen
            new[] { "", "", ".......y", "......yyy", "...yyyyyyyyy", "....yyyyyyy", ".....yyyyy", "....yy...yy" },                     // Stern
            new[] { "", "", "......www", ".....wwwww", ".....wkwkw", ".....wwwww", "......w.w" },                                    // Totenkopf
            new[] { "", "", "", "", "", "..o..o...o..o", ".ooo.ooo.oooo", "oyoooyoooyooo", "oyyyoyyyoyyyo" },                       // Flammen
            new[] { "", "", "", "....rr.rr", "...rrrrrrr", "....rrrrr", ".....rrr", "......r" },                                       // Herz
            new[] { "", "", "", "..kk..kk..kk", "..kk..kk..kk", "....kk..kk..kk", "....kk..kk..kk", "" },                              // Schachbrett
        };

        public static Sprite RoboDecal(int idx)
        {
            idx = Mathf.Clamp(idx, 0, Decals.Length - 1);
            if (Decals[idx] == null) return null;
            // auf 16x12 auffüllen, damit es genau über dem Körper liegt
            var rows = new string[12];
            for (int i = 0; i < 12; i++) rows[i] = (i < Decals[idx].Length ? Decals[idx][i] : "").PadRight(16, '.');
            return Pix("decal" + idx, rows, Color.white, new Vector2(0.5f, 0.5f));
        }

        // ---------------- Kisten ----------------

        public static Sprite CrateWeapon => Pix("crateW", new[]
        {
            "nnnnnnnnnnnn", "nyyyyyyyyyyn", "nynnnnnnnnyn", "nyn.kkkk.nyn", "nyn.kggk.nyn", "nynnkggknnyn",
            "nyn.kggk.nyn", "nyn.kkkk.nyn", "nynnnnnnnnyn", "nyyyyyyyyyyn", "nnnnnnnnnnnn",
        }, Color.white, new Vector2(0.5f, 0.5f));

        public static Sprite CrateHealth => Pix("crateH", new[]
        {
            "wwwwwwwwwwww", "wggggggggggw", "wgwwwrrwwwgw", "wgwwwrrwwwgw", "wgwrrrrrrwgw", "wgwrrrrrrwgw",
            "wgwwwrrwwwgw", "wgwwwrrwwwgw", "wggggggggggw", "wwwwwwwwwwww",
        }, Color.white, new Vector2(0.5f, 0.5f));

        public static Sprite Barrel => Cached("barrel", () =>
        {
            const int w = 11, h = 14;
            var p = Blank(w, h);
            FillRect(p, w, h, 1, 0, w - 2, h, new Color32(170, 50, 36, 255));
            FillRect(p, w, h, 0, 1, w, h - 2, new Color32(170, 50, 36, 255));
            FillRect(p, w, h, 0, 3, w, 1, new Color32(90, 30, 24, 255));
            FillRect(p, w, h, 0, 10, w, 1, new Color32(90, 30, 24, 255));
            FillRect(p, w, h, 2, 1, 2, h - 2, new Color32(220, 96, 70, 255));
            FillRect(p, w, h, 3, 5, 5, 4, new Color32(240, 210, 60, 255));
            Px(p, w, h, 5, 6, new Color32(30, 30, 30, 255));
            Px(p, w, h, 5, 7, new Color32(30, 30, 30, 255));
            return MakeSprite(FromPixels(p, w, h, true), Defs.PPU, new Vector2(0.5f, 0.5f));
        });

        public static Sprite MagnetBomb => Cached("magnet", () =>
        {
            const int w = 12, h = 12;
            var p = Blank(w, h);
            FillDisc(p, w, h, 6f, 5.5f, 5.5f, new Color32(60, 62, 70, 255));
            FillRect(p, w, h, 2, 7, 3, 5, new Color32(220, 40, 40, 255));
            FillRect(p, w, h, 7, 7, 3, 5, new Color32(220, 40, 40, 255));
            FillRect(p, w, h, 2, 10, 3, 2, new Color32(230, 230, 236, 255));
            FillRect(p, w, h, 7, 10, 3, 2, new Color32(230, 230, 236, 255));
            return MakeSprite(FromPixels(p, w, h, true), Defs.PPU, new Vector2(0.5f, 0.5f));
        });


        // ---------------- Waffen-Symbole (12×12 Pixel-Art) ----------------

        /// <summary>Palette der Pixel-Editoren: . k d g w r o y G b c p n x (x = eigene Farbe).</summary>
        public const string PaletteChars = ".kdgwroyGbcpnx";

        public static Color PaletteColor(char ch, Color x)
        {
            switch (ch)
            {
                case 'k': return new Color32(20, 20, 24, 255);
                case 'd': return new Color32(70, 72, 82, 255);
                case 'g': return new Color32(145, 148, 158, 255);
                case 'w': return new Color32(235, 235, 240, 255);
                case 'r': return new Color32(214, 52, 40, 255);
                case 'o': return new Color32(245, 140, 40, 255);
                case 'y': return new Color32(250, 222, 60, 255);
                case 'G': return new Color32(80, 182, 62, 255);
                case 'b': return new Color32(60, 110, 224, 255);
                case 'c': return new Color32(90, 232, 255, 255);
                case 'p': return new Color32(172, 92, 224, 255);
                case 'n': return new Color32(122, 76, 40, 255);
                case 'x': return x;
                default: return new Color(0, 0, 0, 0);
            }
        }

        public static Sprite IconSprite(string[] rows, Color x, Vector2 pivot)
        {
            string key = "icon" + string.Join("|", rows) + ColorUtility.ToHtmlStringRGBA(x) + pivot.x + "," + pivot.y;
            return Cached(key, () =>
            {
                const int n = 12;
                var p = Blank(n, n);
                for (int row = 0; row < n; row++)
                {
                    string r = rows != null && row < rows.Length && rows[row] != null ? rows[row] : "";
                    for (int col = 0; col < n; col++)
                    {
                        char ch = col < r.Length ? r[col] : '.';
                        p[(n - 1 - row) * n + col] = PaletteColor(ch, x);
                    }
                }
                return MakeSprite(FromPixels(p, n, n, true), Defs.PPU, pivot);
            });
        }

        /// <summary>Symbol einer Waffe (eingebaut oder aus der Mod-Werkstatt), Pivot links-mittig zum Halten.</summary>
        public static Sprite WeaponIcon(int idx, bool held = false)
        {
            var pivot = held ? new Vector2(0.15f, 0.5f) : new Vector2(0.5f, 0.5f);
            if (Defs.IsCustom(idx))
            {
                int k = idx - Defs.BuiltinCount;
                if (k < Defs.Cfg.custom.Length)
                {
                    var c = Defs.Cfg.custom[k];
                    return IconSprite(c.icon, c.XColor(), pivot);
                }
                idx = 0;
            }
            return IconSprite(BuiltinIcons[Mathf.Clamp(idx, 0, BuiltinIcons.Length - 1)], Color.white, pivot);
        }

        static readonly string[][] BuiltinIcons =
        {
            new[] { "", "", "", "", "ddddddddddk.", "dgggggggggwy", "dgggggggggwy", "ddddddddddk.", ".nnd", ".nnd", "", "" },             // Nietenkanone
            new[] { "", "....dd", "...d..d", "....dd", "...GGGG", "..GGkGGG", "..GGGGGG", "..GGkGGG", "..GGGGGG", "...GGGG", "", "" }, // Granate
            new[] { "", ".ww....ww", ".rr....rr", ".rr....rr", ".rr....rr", ".rrr..rrr", "..rrrrrr", "...rrrr", "", "", "", "" },     // Magnetbombe
            new[] { "", "", "", "", ".....rr", "....dddd", "..dddddddd", ".dggggggggd", ".dddddddddd", "", "", "" },               // Mine
            new[] { "", "...rrrrr", "..rrrrrrr", "..kkkkkkk", "..rryyyrr", "..rrykyrr", "..rryyyrr", "..kkkkkkk", "..rrrrrrr", "...rrrrr", "", "" }, // Ölfass
            new[] { "", "", "", "ddddddddddd", "gggggggggggy", "ddddddddddd", "nnnd", "nnn", "nn", "", "", "" },                      // Funkenschrot
            new[] { "", "....cc", "...cppc", "....pp.c", "...pppp", "....pp", "...pppp", "....pp", "...dddd", "...dddd", "", "" },     // Tesla
            new[] { "", "........ddd", "........ggg", ".nnnnnnnggg", ".nnnnnnnggg", "........ggg", "........ddd", "", "", "", "", "" }, // Hammer
            new[] { "", "yyyyyyyyyy", "........k", "........k", "........k", "......dddd", "......g..g", ".........g", "......g..g", ".......gg", "", "" }, // Kran
            new[] { "", "", "", "gggggggggggg", "gd.dgd.dgd.d", "g.d.g.d.g.d.", "gggggggggggg", "", "", "", "", "" },               // Stahlträger
            new[] { "", "..dd..dd", ".dggddggd", ".dggddggd", ".dggddggd", ".dggddggd", ".dkkddkkd", "..oo..oo", "..yo..yo", "...o...o", "", "" }, // Jetpack
            new[] { "", "", "", "ddddddg", "dggggggbcc", "dggggggbccc", "ddddddg", "nn", "nn", "", "", "" },                         // Schneidbrenner
            new[] { "", "....gg", "...g..g", "...gg.g", "....ggg", ".....gg", "......gg", ".......gg", "........gg", ".........gr", "", "" }, // Reparatur
            new[] { "", ".........gg", "........g.g", ".......g..g", "......nn.", ".....n", "....n", "..ddd", ".dgggd", ".dgggd", "..ddd", "" },  // Seilwinde
            new[] { "", "...dddddd", "...dggggd", "...dggggd", "...dddddd", ".....gg", ".....gg", "....gwwg", ".....gg", "......g", "", "" },   // Bohrer
            new[] { "", "...cccccc", "..c......c", "..c.pppp.c", "..c.pccp.c", "..c.pccp.c", "..c.pppp.c", "..c......c", "...cccccc", "....dddd", "", "" }, // Teleporter
            new[] { "", "", "..dddd", ".dggggd..w..w", ".dgbbgddddddd", ".dgbbgggggggw", ".dgbbgddddddd", ".dggggd..w..w", "..dddd", "..nn", "..nn", "" }, // Gebläse
            new[] { "", "....rrrr", "...rrwwrr", "..rrwwrrrr", "..rrrrrrrr", "..rrrrrrrr", "..rrrrrrrr", "...rrrrrr", "....rrrr", "", "..o....o", ".o......o" }, // Gummiflummi
            new[] { "", "....kkkk", "...kppppk", "..kpccccpk", "..kpckkcpk", "..kpckkcpk", "..kpccccpk", "...kppppk", "....kkkk", "...p....p", "..p......p", "" }, // Sogbombe
            new[] { "", "..y", ".yy", "yyyyyyyyy", ".yy", "..y", ".........c", ".........cc", "..ccccccccc", ".........cc", ".........c", "" }, // Tauschstrahl
            new[] { "", "...o..o..o", "..o..o..o", "...o..o..o", "", "gggggggggggg", "ggggdgggdggg", "gggdggggdggg", "ddddgddddggd", "dddgddddgddd", "", "" }, // Schrottbeben
            new[] { "......y", ".....r", "....dd", "...gggg", "..gwkgwk", "..gggggg", "..grrrrg", "..gggggg", "...d..d", "..dd..dd", "", "" }, // Lauf-Robo
            new[] { "", "....kkkk", "...kwwwwk", "..kwwwwwwk", "..kwkwwkwk", "..kwwwwwwk", "...kwkkwk", "....wwww", "...o.oo.o", "..o.o..o.o", ".o..o..o..o", "" }, // Selbstzerstörung
        };

        /// <summary>Fallschirm-Kappe (weiß, wird mit der Teamfarbe eingefärbt).</summary>
        public static Sprite Canopy => Cached("canopy", () =>
        {
            const int w = 40, h = 30;
            var p = Blank(w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f - w / 2f) / (w / 2f), dy = (y + 0.5f - 12f) / 14f;
                    if (dy >= 0f && dx * dx + dy * dy <= 1f)
                    {
                        bool stripe = ((int)((dx + 1f) * 3f)) % 2 == 0;
                        p[y * w + x] = stripe ? new Color32(255, 255, 255, 255) : new Color32(200, 200, 205, 255);
                    }
                }
            // Leinen
            for (int k = 0; k < 4; k++)
            {
                float x0 = 3f + k * 11.3f;
                for (int y = 0; y < 12; y++)
                {
                    float t = y / 12f;
                    Px(p, w, h, Mathf.RoundToInt(Mathf.Lerp(w / 2f, x0, t)), y, new Color32(60, 60, 64, 255));
                }
            }
            return MakeSprite(FromPixels(p, w, h, true), Defs.PPU, new Vector2(0.5f, 0f));
        });

        /// <summary>Himmelsverlauf einer Welt.</summary>
        public static Sprite SkyFor(Theme t) => Cached("sky_" + t.Name, () =>
        {
            const int h = 256;
            var p = Blank(2, h);
            for (int y = 0; y < h; y++)
            {
                float k = y / (h - 1f);
                Color c = k < 0.45f ? Color.Lerp(t.SkyBot, t.SkyMid, k / 0.45f) : Color.Lerp(t.SkyMid, t.SkyTop, (k - 0.45f) / 0.55f);
                p[y * 2] = c;
                p[y * 2 + 1] = c;
            }
            return MakeSprite(FromPixels(p, 2, h, false), h, new Vector2(0.5f, 0.5f));
        });

        /// <summary>Wellige Oberkante der Flüssigkeit in den Farben einer Welt.</summary>
        public static Sprite LiquidWave(Theme t) => Cached("liq_" + t.Name, () =>
        {
            const int w = 64, h = 24;
            var p = Blank(w, h);
            for (int x = 0; x < w; x++)
            {
                float top = h - 5 + Mathf.Sin(x / (float)w * Mathf.PI * 4f) * 2.5f;
                for (int y = 0; y < h; y++)
                {
                    if (y > top) continue;
                    float d = top - y;
                    p[y * w + x] = d < 1.5f ? t.LiqSurf : d < 3f ? t.LiqMid : t.LiqDeep;
                }
            }
            return MakeSprite(FromPixels(p, w, h, false), Defs.PPU, new Vector2(0f, 1f));
        });

        /// <summary>Kachelbare Hintergrund-Silhouette je Welt-Art (512x160 px, 8 px/Einheit).</summary>
        public static Sprite Silhouette(int seed, int kind)
        {
            if (kind == 0) return Silhouette(seed);
            return Cached("sil" + kind + "_" + seed, () =>
            {
                const int w = 512, h = 160;
                var p = Blank(w, h);
                var white = new Color32(255, 255, 255, 255);
                var rng = new System.Random(seed * 31 + kind);
                Action<int, int, int, int> rect = (x, y, rw, rh) =>
                {
                    for (int o = -w; o <= w; o += w) FillRect(p, w, h, x + o, y, rw, rh, white);
                };
                Action<float, float, float> disc = (cx, cy, r) =>
                {
                    for (int o = -w; o <= w; o += w) FillDisc(p, w, h, cx + o, cy, r, white);
                };
                // Dreieck/Kegel mit Spitze bei (cx, top), Breite unten bw
                Action<float, float, float> cone = (cx, top, bw) =>
                {
                    for (int y = 0; y < (int)top; y++)
                    {
                        float half = bw * 0.5f * (1f - y / top);
                        rect(Mathf.RoundToInt(cx - half), y, Mathf.Max(1, Mathf.RoundToInt(half * 2f)), 1);
                    }
                };

                rect(0, 0, w, 14);
                switch (kind)
                {
                    case 1: // Dünen + Ruinen
                    {
                        float ph = (float)rng.NextDouble() * 6f;
                        for (int x = 0; x < w; x++)
                        {
                            float hh = 26f + Mathf.Sin(x / (float)w * Mathf.PI * 2f * 2f + ph) * 16f + Mathf.Sin(x / (float)w * Mathf.PI * 2f * 5f) * 7f;
                            FillRect(p, w, h, x, 0, 1, Mathf.RoundToInt(hh), white);
                        }
                        for (int i = 0; i < 3; i++)
                        {
                            int x = rng.Next(w), bh = rng.Next(30, 70);
                            rect(x, 20, 26, bh); rect(x + 4, 20 + bh, 18, 6);
                            rect(x + 5, 30, 5, 10); // Fensterloch bleibt durch Überlappung angedeutet
                        }
                        break;
                    }
                    case 2: // Eisgipfel + Fabrikschlote
                        for (int i = 0; i < 6; i++) cone(rng.Next(w), rng.Next(60, 130), rng.Next(90, 170));
                        for (int i = 0; i < 2; i++)
                        {
                            int x = rng.Next(w);
                            rect(x, 0, 70, 46); rect(x + 10, 46, 8, 50); rect(x + 40, 46, 10, 66);
                        }
                        break;
                    case 3: // Dschungel: Baumkronen auf Stämmen
                        for (int i = 0; i < 9; i++)
                        {
                            int x = rng.Next(w), th = rng.Next(40, 100);
                            rect(x, 0, 5, th);
                            float r = rng.Next(18, 34);
                            disc(x + 2, th, r); disc(x - r * 0.6f, th - 6, r * 0.7f); disc(x + r * 0.7f, th - 4, r * 0.75f);
                        }
                        for (int i = 0; i < 2; i++) { int x = rng.Next(w); rect(x, 0, 40, 34); cone(x + 20, 60, 50); } // Tempel
                        break;
                    case 4: // Vulkane + Schornsteine
                        for (int i = 0; i < 3; i++)
                        {
                            float cx = rng.Next(w), top = rng.Next(80, 140);
                            cone(cx, top, rng.Next(200, 300));
                        }
                        for (int i = 0; i < 4; i++) { int x = rng.Next(w); rect(x, 0, 12, rng.Next(50, 110)); }
                        break;
                    case 5: // Skyline mit Antennen
                    {
                        int x = 0;
                        while (x < w)
                        {
                            int bw = rng.Next(20, 50), bh = rng.Next(30, 140);
                            rect(x, 0, bw, bh);
                            if (rng.Next(3) == 0) rect(x + bw / 2, bh, 2, rng.Next(10, 26));
                            x += bw + rng.Next(0, 8);
                        }
                        break;
                    }
                }
                return MakeSprite(FromPixels(p, w, h, false), 8f, Vector2.zero);
            });
        }

        // ---------------- Hintergrund ----------------

        /// <summary>Kachelbare Silhouette eines Schrottplatzes (512x160 px, 8 px/Einheit).</summary>
        public static Sprite Silhouette(int seed)
        {
            return Cached("sil" + seed, () =>
            {
                const int w = 512, h = 160;
                var p = Blank(w, h);
                var white = new Color32(255, 255, 255, 255);
                var rng = new System.Random(seed);

                Action<int, int, int, int> rect = (x, y, rw, rh) =>
                {
                    for (int o = -w; o <= w; o += w) FillRect(p, w, h, x + o, y, rw, rh, white);
                };
                Action<float, float, float> disc = (cx, cy, r) =>
                {
                    for (int o = -w; o <= w; o += w) FillDisc(p, w, h, cx + o, cy, r, white);
                };

                rect(0, 0, w, 16);
                for (int i = 0; i < 16; i++)
                {
                    float r = rng.Next(24, 70);
                    disc(rng.Next(w), rng.Next(0, 26) - r * 0.25f, r);
                }
                for (int i = 0; i < 5; i++)
                {
                    int x = rng.Next(w);
                    int n = rng.Next(1, 4);
                    for (int k = 0; k < n; k++) rect(x + rng.Next(-6, 7), 22 + k * 15, rng.Next(36, 56), 13);
                }
                int cranes = rng.Next(1, 3);
                for (int c = 0; c < cranes; c++)
                {
                    int x = rng.Next(40, w - 160);
                    int th = rng.Next(90, 140);
                    rect(x, 0, 6, th);
                    for (int y = 8; y < th - 6; y += 12) { rect(x - 2, y, 10, 1); }
                    rect(x - 34, th, 160, 5);
                    rect(x - 34, th - 9, 20, 9);
                    rect(x + 4, th + 5, 3, 10);
                    int hx = x + rng.Next(50, 115);
                    int cable = rng.Next(25, 60);
                    rect(hx, th - cable, 1, cable);
                    rect(hx - 6, th - cable - 6, 13, 6);
                }
                for (int i = 0; i < 4; i++)
                {
                    int x = rng.Next(w);
                    int ph = rng.Next(40, 80);
                    rect(x, 0, 2, ph);
                    rect(x - 6, ph - 2, 14, 2);
                }
                return MakeSprite(FromPixels(p, w, h, false), 8f, Vector2.zero);
            });
        }

        /// <summary>Wellige Säure-Oberkante, 64x24 px, Pivot oben links.</summary>
        public static Sprite AcidWave => Cached("acid", () =>
        {
            const int w = 64, h = 24;
            var p = Blank(w, h);
            for (int x = 0; x < w; x++)
            {
                float top = h - 5 + Mathf.Sin(x / (float)w * Mathf.PI * 4f) * 2.5f;
                for (int y = 0; y < h; y++)
                {
                    if (y > top) continue;
                    float d = top - y;
                    Color32 c = d < 1.5f ? new Color32(200, 255, 120, 255)
                        : d < 3f ? new Color32(120, 235, 70, 240)
                        : new Color32(70, 190, 40, 230);
                    p[y * w + x] = c;
                }
            }
            return MakeSprite(FromPixels(p, w, h, false), Defs.PPU, new Vector2(0f, 1f));
        });
    }
}
