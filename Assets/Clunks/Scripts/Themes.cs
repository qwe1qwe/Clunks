using UnityEngine;

namespace Clunks
{
    /// <summary>
    /// Optik einer Welt: Gelände-Texturen, Himmel, Hintergrund-Silhouetten und Farbe der „Säure“.
    /// Rein optisch – die Spielregeln sind in jeder Welt gleich.
    /// </summary>
    public sealed class Theme
    {
        public string Name;
        public string Liquid = "Säure";         // wie die steigende Flüssigkeit im Spiel heißt
        public string LiquidThe = "Die Säure";  // mit Artikel, für Meldungen
        public int Pattern;                      // Muster des Hauptmaterials (siehe ScrapTerrain.ComputeColor)
        public int Skyline;                      // Art der Hintergrund-Silhouetten (siehe ProcTex.Silhouette)

        public Color32[] Mat;                    // Farben des Hauptmaterials
        public Color32 Top, TopFade;             // Oberkante (Gras, Schnee, Sand …) und Übergang
        public int TopDepth = 2;                 // wie dick die Oberkante ist
        public Color32 Accent;                   // Sonderfarbe (Glut, Neon, Moos …)
        public Color32 Steel, SteelTop, Rubber, RubberTop;

        public Color Depth1 = new Color(0.52f, 0.44f, 0.46f), Depth2 = new Color(0.30f, 0.25f, 0.30f);

        public Color SkyTop, SkyMid, SkyBot;
        public Color Sun = new Color(1f, 0.86f, 0.6f, 0.95f), SunGlow = new Color(1f, 0.7f, 0.45f, 0.35f);
        public float SunSize = 26f;
        public Color L1, L2, L3;                 // Hintergrund-Ebenen (fern → nah)
        public Color MoteA = new Color(1f, 0.6f, 0.25f, 0.5f), MoteB = new Color(1f, 0.9f, 0.8f, 0.18f);
        public Color Background = new Color(0.12f, 0.08f, 0.16f);

        public Color32 LiqSurf, LiqMid, LiqDeep;  // Flüssigkeit: Schaumkante, Welle, Becken
    }

    public static class Themes
    {
        public static readonly string[] Names = { "Zufall", "Schrottplatz", "Rostwüste", "Eisfabrik", "Dschungelruine", "Gießerei", "Neonstadt" };

        public static readonly Theme[] All =
        {
            // 0 – Schrottplatz (das Original)
            new Theme
            {
                Name = "Schrottplatz", Pattern = 0, Skyline = 0,
                Mat = new Color32[] { new Color32(118, 70, 44, 255), new Color32(86, 52, 38, 255), new Color32(98, 96, 102, 255),
                                      new Color32(60, 82, 110, 255), new Color32(150, 124, 52, 255), new Color32(70, 96, 60, 255) },
                Top = new Color32(214, 122, 60, 255), TopFade = new Color32(178, 98, 52, 255), TopDepth = 2,
                Accent = new Color32(150, 124, 52, 255),
                Steel = new Color32(126, 134, 146, 255), SteelTop = new Color32(196, 206, 218, 255),
                Rubber = new Color32(42, 42, 48, 255), RubberTop = new Color32(74, 74, 82, 255),
                SkyTop = new Color(0.10f, 0.08f, 0.22f), SkyMid = new Color(0.55f, 0.24f, 0.38f), SkyBot = new Color(0.98f, 0.58f, 0.32f),
                L1 = new Color(0.46f, 0.30f, 0.44f), L2 = new Color(0.30f, 0.19f, 0.32f), L3 = new Color(0.18f, 0.12f, 0.21f),
                LiqSurf = new Color32(200, 255, 120, 255), LiqMid = new Color32(120, 235, 70, 240), LiqDeep = new Color32(70, 190, 40, 230),
            },
            // 1 – Rostwüste: Sandsteinschichten, Dünen, gleißende Sonne
            new Theme
            {
                Name = "Rostwüste", Pattern = 1, Skyline = 1,
                Mat = new Color32[] { new Color32(214, 168, 108, 255), new Color32(198, 146, 88, 255), new Color32(178, 122, 74, 255),
                                      new Color32(156, 100, 62, 255), new Color32(222, 186, 128, 255), new Color32(138, 86, 56, 255) },
                Top = new Color32(244, 214, 150, 255), TopFade = new Color32(228, 190, 128, 255), TopDepth = 4,
                Accent = new Color32(120, 70, 44, 255),
                Steel = new Color32(150, 94, 62, 255), SteelTop = new Color32(206, 140, 92, 255),
                Rubber = new Color32(70, 56, 48, 255), RubberTop = new Color32(104, 86, 72, 255),
                Depth1 = new Color(0.62f, 0.48f, 0.40f), Depth2 = new Color(0.40f, 0.30f, 0.26f),
                SkyTop = new Color(0.22f, 0.36f, 0.62f), SkyMid = new Color(0.62f, 0.62f, 0.66f), SkyBot = new Color(1f, 0.84f, 0.58f),
                Sun = new Color(1f, 0.98f, 0.88f, 1f), SunGlow = new Color(1f, 0.95f, 0.75f, 0.45f), SunSize = 32f,
                L1 = new Color(0.82f, 0.64f, 0.52f), L2 = new Color(0.66f, 0.48f, 0.38f), L3 = new Color(0.48f, 0.33f, 0.26f),
                MoteA = new Color(0.95f, 0.85f, 0.6f, 0.35f), MoteB = new Color(1f, 0.95f, 0.85f, 0.2f),
                Background = new Color(0.5f, 0.45f, 0.5f),
                LiqSurf = new Color32(240, 255, 120, 255), LiqMid = new Color32(206, 226, 60, 240), LiqDeep = new Color32(150, 170, 30, 230),
            },
            // 2 – Eisfabrik: Eis mit Rissen, Schnee obendrauf, kalte Nacht
            new Theme
            {
                Name = "Eisfabrik", Liquid = "Kühlmittel", LiquidThe = "Das Kühlmittel", Pattern = 2, Skyline = 2,
                Mat = new Color32[] { new Color32(150, 196, 228, 255), new Color32(124, 172, 214, 255), new Color32(176, 214, 238, 255),
                                      new Color32(100, 146, 196, 255), new Color32(196, 228, 246, 255), new Color32(86, 124, 176, 255) },
                Top = new Color32(244, 250, 255, 255), TopFade = new Color32(214, 232, 248, 255), TopDepth = 5,
                Accent = new Color32(230, 246, 255, 255),
                Steel = new Color32(140, 156, 178, 255), SteelTop = new Color32(232, 242, 252, 255),
                Rubber = new Color32(38, 56, 86, 255), RubberTop = new Color32(70, 96, 136, 255),
                Depth1 = new Color(0.46f, 0.56f, 0.70f), Depth2 = new Color(0.26f, 0.32f, 0.46f),
                SkyTop = new Color(0.02f, 0.04f, 0.13f), SkyMid = new Color(0.10f, 0.20f, 0.40f), SkyBot = new Color(0.40f, 0.62f, 0.80f),
                Sun = new Color(0.92f, 0.96f, 1f, 0.95f), SunGlow = new Color(0.6f, 0.8f, 1f, 0.3f), SunSize = 20f,
                L1 = new Color(0.36f, 0.48f, 0.66f), L2 = new Color(0.24f, 0.33f, 0.50f), L3 = new Color(0.13f, 0.19f, 0.32f),
                MoteA = new Color(1f, 1f, 1f, 0.7f), MoteB = new Color(0.85f, 0.95f, 1f, 0.35f),
                Background = new Color(0.04f, 0.07f, 0.16f),
                LiqSurf = new Color32(210, 250, 255, 255), LiqMid = new Color32(110, 220, 250, 240), LiqDeep = new Color32(40, 150, 210, 230),
            },
            // 3 – Dschungelruine: Erde, Steine, Moos und Gras, grüner Dunst
            new Theme
            {
                Name = "Dschungelruine", Liquid = "Giftschlamm", LiquidThe = "Der Giftschlamm", Pattern = 3, Skyline = 3,
                Mat = new Color32[] { new Color32(92, 70, 50, 255), new Color32(74, 58, 44, 255), new Color32(104, 110, 94, 255),
                                      new Color32(84, 90, 78, 255), new Color32(112, 84, 58, 255), new Color32(66, 82, 52, 255) },
                Top = new Color32(104, 182, 64, 255), TopFade = new Color32(70, 132, 48, 255), TopDepth = 4,
                Accent = new Color32(84, 140, 56, 255),
                Steel = new Color32(112, 122, 106, 255), SteelTop = new Color32(110, 170, 80, 255),
                Rubber = new Color32(78, 54, 34, 255), RubberTop = new Color32(110, 80, 52, 255),
                Depth1 = new Color(0.40f, 0.50f, 0.40f), Depth2 = new Color(0.22f, 0.30f, 0.24f),
                SkyTop = new Color(0.06f, 0.16f, 0.16f), SkyMid = new Color(0.22f, 0.44f, 0.36f), SkyBot = new Color(0.78f, 0.86f, 0.58f),
                Sun = new Color(1f, 0.98f, 0.8f, 0.9f), SunGlow = new Color(0.9f, 1f, 0.7f, 0.3f),
                L1 = new Color(0.30f, 0.48f, 0.38f), L2 = new Color(0.18f, 0.33f, 0.25f), L3 = new Color(0.09f, 0.20f, 0.14f),
                MoteA = new Color(0.85f, 1f, 0.4f, 0.6f), MoteB = new Color(1f, 1f, 0.8f, 0.2f),
                Background = new Color(0.05f, 0.12f, 0.1f),
                LiqSurf = new Color32(230, 150, 255, 255), LiqMid = new Color32(180, 90, 230, 240), LiqDeep = new Color32(110, 40, 160, 230),
            },
            // 4 – Gießerei: Basalt mit glühenden Rissen, Lava, roter Himmel
            new Theme
            {
                Name = "Gießerei", Liquid = "Lava", LiquidThe = "Die Lava", Pattern = 4, Skyline = 4,
                Mat = new Color32[] { new Color32(56, 50, 52, 255), new Color32(68, 60, 60, 255), new Color32(44, 40, 44, 255),
                                      new Color32(80, 70, 66, 255), new Color32(36, 32, 36, 255), new Color32(60, 54, 58, 255) },
                Top = new Color32(124, 78, 60, 255), TopFade = new Color32(88, 64, 58, 255), TopDepth = 2,
                Accent = new Color32(255, 128, 32, 255),
                Steel = new Color32(92, 88, 94, 255), SteelTop = new Color32(255, 150, 70, 255),
                Rubber = new Color32(22, 18, 24, 255), RubberTop = new Color32(60, 40, 44, 255),
                Depth1 = new Color(0.50f, 0.34f, 0.30f), Depth2 = new Color(0.28f, 0.16f, 0.15f),
                SkyTop = new Color(0.05f, 0.02f, 0.04f), SkyMid = new Color(0.34f, 0.07f, 0.05f), SkyBot = new Color(0.88f, 0.32f, 0.10f),
                Sun = new Color(1f, 0.45f, 0.2f, 0.9f), SunGlow = new Color(1f, 0.3f, 0.1f, 0.4f), SunSize = 36f,
                L1 = new Color(0.36f, 0.14f, 0.12f), L2 = new Color(0.22f, 0.08f, 0.08f), L3 = new Color(0.11f, 0.04f, 0.05f),
                MoteA = new Color(1f, 0.55f, 0.15f, 0.8f), MoteB = new Color(1f, 0.8f, 0.4f, 0.3f),
                Background = new Color(0.08f, 0.02f, 0.02f),
                LiqSurf = new Color32(255, 236, 140, 255), LiqMid = new Color32(255, 150, 40, 245), LiqDeep = new Color32(214, 60, 20, 235),
            },
            // 5 – Neonstadt: Beton, Fenster, Leuchtreklame, violette Nacht
            new Theme
            {
                Name = "Neonstadt", Liquid = "Giftbrühe", LiquidThe = "Die Giftbrühe", Pattern = 5, Skyline = 5,
                Mat = new Color32[] { new Color32(96, 98, 110, 255), new Color32(82, 84, 96, 255), new Color32(110, 108, 118, 255),
                                      new Color32(72, 74, 86, 255), new Color32(120, 118, 126, 255), new Color32(64, 66, 80, 255) },
                Top = new Color32(52, 54, 62, 255), TopFade = new Color32(70, 72, 82, 255), TopDepth = 3,
                Accent = new Color32(255, 70, 200, 255),
                Steel = new Color32(120, 128, 150, 255), SteelTop = new Color32(90, 240, 255, 255),
                Rubber = new Color32(28, 28, 36, 255), RubberTop = new Color32(255, 220, 60, 255),
                Depth1 = new Color(0.42f, 0.34f, 0.56f), Depth2 = new Color(0.22f, 0.18f, 0.34f),
                SkyTop = new Color(0.03f, 0.01f, 0.10f), SkyMid = new Color(0.24f, 0.07f, 0.34f), SkyBot = new Color(0.72f, 0.24f, 0.56f),
                Sun = new Color(1f, 0.6f, 0.9f, 0.85f), SunGlow = new Color(1f, 0.3f, 0.8f, 0.3f), SunSize = 22f,
                L1 = new Color(0.34f, 0.18f, 0.44f), L2 = new Color(0.20f, 0.10f, 0.30f), L3 = new Color(0.10f, 0.05f, 0.18f),
                MoteA = new Color(0.4f, 1f, 1f, 0.6f), MoteB = new Color(1f, 0.4f, 0.9f, 0.4f),
                Background = new Color(0.04f, 0.02f, 0.1f),
                LiqSurf = new Color32(200, 255, 220, 255), LiqMid = new Color32(60, 255, 170, 240), LiqDeep = new Color32(20, 170, 120, 230),
            },
        };

        static Theme current;
        public static Theme Current => current ?? (current = All[0]);
        public static void Set(int idx) => current = All[Mathf.Clamp(idx, 0, All.Length - 1)];

        /// <summary>Index in <see cref="Names"/> (0 = Zufall).</summary>
        public static int NameIndex(string s) => System.Array.IndexOf(Names, s);
    }
}
