using System.Collections.Generic;
using UnityEngine;

namespace Clunks
{
    /// <summary>
    /// Hintergrund mit Tiefenwirkung: Abendhimmel, Sonne, drei Parallax-Ebenen mit
    /// Schrottbergen und Kränen (atmosphärisch eingefärbt), Säurebecken vorne und hinten,
    /// schwebender Staub und dunkle Vordergrund-Silhouetten.
    /// </summary>
    public class Backdrop
    {
        class Layer
        {
            public Transform T;
            public float F;      // 1 = klebt an der Kamera (unendlich weit weg), 0 = Spielebene
            public float BaseY;
        }

        readonly GameObject root;
        readonly SpriteRenderer sky;
        readonly Transform sun;
        readonly List<Layer> layers = new List<Layer>();

        readonly Transform acidBack, acidFront;
        readonly Transform acidBackBody, acidFrontBody;
        const float WaveTile = 4f; // 64 px / 16

        readonly Transform[] motes;
        readonly Vector3[] moteSeed;
        readonly bool[] moteEmber;
        readonly SpriteRenderer sunGlow, sunDisc;
        readonly Camera cam;

        public Backdrop(Camera cam)
        {
            this.cam = cam;
            root = new GameObject("Backdrop");
            Object.DontDestroyOnLoad(root);

            // Himmel klebt an der Kamera
            var skyGo = new GameObject("Sky");
            skyGo.transform.SetParent(cam.transform, false);
            skyGo.transform.localPosition = new Vector3(0f, 0f, 10f);
            sky = skyGo.AddComponent<SpriteRenderer>();
            sky.sprite = ProcTex.SkyGradient;
            sky.sortingOrder = -1000;

            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(root.transform, false);
            sun = sunGo.transform;
            var glow = sunGo.AddComponent<SpriteRenderer>();
            sunGlow = glow;
            glow.sprite = ProcTex.SoftCircle;
            glow.color = new Color(1f, 0.7f, 0.45f, 0.35f);
            glow.sortingOrder = -995;
            sun.localScale = Vector3.one * 26f;
            var disc = new GameObject("Disc");
            disc.transform.SetParent(sun, false);
            disc.transform.localScale = Vector3.one * 0.32f;
            var dsr = disc.AddComponent<SpriteRenderer>();
            sunDisc = dsr;
            dsr.sprite = ProcTex.Circle;
            dsr.color = new Color(1f, 0.86f, 0.6f, 0.95f);
            dsr.sortingOrder = -994;

            AddLayer(11, 0.86f, -8.5f, 1.25f, new Color(0.46f, 0.30f, 0.44f), -900);
            AddLayer(23, 0.70f, -7.5f, 1.0f, new Color(0.30f, 0.19f, 0.32f), -800);
            AddLayer(37, 0.50f, -5.0f, 0.85f, new Color(0.18f, 0.12f, 0.21f), -700);

            // Säure hinten (hinter dem Terrain, leicht versetzt = Tiefe)
            acidBack = MakeAcid("AcidBack", new Color(0.55f, 0.75f, 0.45f, 1f), -600, out acidBackBody);
            acidFront = MakeAcid("AcidFront", new Color(1f, 1f, 1f, 0.88f), 40, out acidFrontBody);

            // Staub/Glühwürmchen in der Tiefe
            motes = new Transform[40];
            moteSeed = new Vector3[motes.Length];
            moteEmber = new bool[motes.Length];
            for (int i = 0; i < motes.Length; i++)
            {
                var m = new GameObject("Mote");
                m.transform.SetParent(root.transform, false);
                var sr = m.AddComponent<SpriteRenderer>();
                sr.sprite = ProcTex.SoftCircle;
                bool ember = Random.value < 0.35f;
                moteEmber[i] = ember;
                sr.color = ember ? new Color(1f, 0.6f, 0.25f, 0.5f) : new Color(1f, 0.9f, 0.8f, 0.18f);
                sr.sortingOrder = -650;
                m.transform.localScale = Vector3.one * Random.Range(0.12f, 0.3f);
                motes[i] = m.transform;
                moteSeed[i] = new Vector3(Random.Range(-40f, 40f), Random.Range(-22f, 22f), Random.Range(0f, 100f));
            }
        }

        /// <summary>Hintergrund auf eine Welt umstellen (Himmel, Sonne, Silhouetten, Flüssigkeit, Staub).</summary>
        public void ApplyTheme(Theme t)
        {
            sky.sprite = ProcTex.SkyFor(t);
            sunGlow.color = t.SunGlow;
            sunDisc.color = t.Sun;
            sun.localScale = Vector3.one * t.SunSize;
            if (cam != null) cam.backgroundColor = t.Background;

            foreach (var l in layers) Object.Destroy(l.T.gameObject);
            layers.Clear();
            AddLayer(11, 0.86f, -8.5f, 1.25f, t.L1, -900, t.Skyline);
            AddLayer(23, 0.70f, -7.5f, 1.0f, t.L2, -800, t.Skyline);
            AddLayer(37, 0.50f, -5.0f, 0.85f, t.L3, -700, t.Skyline);

            Color deep = (Color)t.LiqDeep;
            TintAcid(acidBack, acidBackBody, t, new Color(0.62f, 0.62f, 0.62f, 1f), deep);
            TintAcid(acidFront, acidFrontBody, t, new Color(1f, 1f, 1f, 0.88f), deep);

            for (int i = 0; i < motes.Length; i++)
                motes[i].GetComponent<SpriteRenderer>().color = moteEmber[i] ? t.MoteA : t.MoteB;
        }

        static void TintAcid(Transform waves, Transform body, Theme t, Color tint, Color deep)
        {
            var wave = ProcTex.LiquidWave(t);
            foreach (Transform c in waves)
            {
                if (c == body) continue;
                var sr = c.GetComponent<SpriteRenderer>();
                if (sr == null) continue;
                sr.sprite = wave;
                sr.color = tint;
            }
            var bsr = body.GetComponent<SpriteRenderer>();
            bsr.color = new Color(deep.r * tint.r, deep.g * tint.g, deep.b * tint.b, 0.92f * tint.a);
        }

        void AddLayer(int seed, float f, float baseY, float scale, Color tint, int order, int kind = 0)
        {
            var go = new GameObject("Layer" + seed);
            go.transform.SetParent(root.transform, false);
            var sprite = ProcTex.Silhouette(seed, kind);
            float tileW = sprite.bounds.size.x * scale;
            for (int k = -3; k <= 6; k++)
            {
                var c = new GameObject("tile");
                c.transform.SetParent(go.transform, false);
                c.transform.localPosition = new Vector3(k * tileW, 0f, 0f);
                c.transform.localScale = new Vector3(scale, scale, 1f);
                var sr = c.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = tint;
                sr.sortingOrder = order;
            }
            // Füllung unterhalb
            var fill = new GameObject("fill");
            fill.transform.SetParent(go.transform, false);
            fill.transform.localPosition = new Vector3(-3 * tileW, -150f, 0f);
            fill.transform.localScale = new Vector3(10 * tileW, 150.5f, 1f);
            var fsr = fill.AddComponent<SpriteRenderer>();
            fsr.sprite = ProcTex.WhiteBL;
            fsr.color = tint;
            fsr.sortingOrder = order;

            layers.Add(new Layer { T = go.transform, F = f, BaseY = baseY });
        }

        Transform MakeAcid(string name, Color tint, int order, out Transform body)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var wave = ProcTex.AcidWave;
            int count = Mathf.CeilToInt((4400f / Defs.PPU + 80f) / WaveTile) + 2; // reicht für die größte Karte
            for (int i = 0; i < count; i++)
            {
                var c = new GameObject("w");
                c.transform.SetParent(go.transform, false);
                c.transform.localPosition = new Vector3(-40f + i * WaveTile, 0f, 0f);
                var sr = c.AddComponent<SpriteRenderer>();
                sr.sprite = wave;
                sr.color = tint;
                sr.sortingOrder = order;
            }
            var b = new GameObject("body");
            b.transform.SetParent(go.transform, false);
            b.transform.localPosition = new Vector3(-40f, -1.45f - 80f, 0f);
            b.transform.localScale = new Vector3(count * WaveTile, 80f, 1f);
            var bsr = b.AddComponent<SpriteRenderer>();
            bsr.sprite = ProcTex.WhiteBL;
            bsr.color = new Color(70f / 255f * tint.r, 190f / 255f * tint.g, 40f / 255f * tint.b, 230f / 255f * tint.a);
            bsr.sortingOrder = order;
            body = b.transform;
            return go.transform;
        }

        public void Update(CameraRig rig, int acidLevelPx, float time)
        {
            // Himmel auf Bildschirmgröße skalieren
            var sz = sky.sprite.bounds.size;
            sky.transform.localScale = new Vector3((rig.HalfW * 2f + 2f) / sz.x, (rig.HalfH * 2f + 2f) / sz.y, 1f);

            sun.position = new Vector3(rig.Pos.x * 0.96f + 4f, rig.Pos.y * 0.96f + 3f, 0f);

            foreach (var l in layers)
                l.T.position = new Vector3(rig.Pos.x * l.F, rig.Pos.y * l.F + l.BaseY, 0f);

            float acidY = acidLevelPx / Defs.PPU;
            float sf = (time * 0.6f) % WaveTile;
            float sb = (time * 0.35f) % WaveTile;
            acidFront.position = new Vector3(sf, acidY + 0.25f, 0f);
            acidBack.position = new Vector3(-sb, acidY + 0.6f, 0f);

            for (int i = 0; i < motes.Length; i++)
            {
                var s = moteSeed[i];
                float t = time * 0.15f + s.z;
                float x = rig.Pos.x * 0.6f + s.x + Mathf.Sin(t * 0.7f) * 3f;
                float y = rig.Pos.y * 0.6f + s.y + Mathf.Sin(t * 1.3f) * 1.5f + 6f;
                // in den sichtbaren Bereich zurückfalten
                float w = rig.HalfW * 2f + 10f;
                x = rig.Pos.x + Mathf.Repeat(x - rig.Pos.x + w * 0.5f, w) - w * 0.5f;
                motes[i].position = new Vector3(x, y, 0f);
            }
        }
    }
}
