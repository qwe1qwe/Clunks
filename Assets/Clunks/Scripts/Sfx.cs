using System.Collections;
using UnityEngine;

namespace Clunks
{
    public enum Snd { ExplSmall, ExplBig, Crackle, Launch, Shot, Clang, Build, Zap, Hit, Heal, Splash, Chime, Tick, Win, Jump, Gust, Count }

    /// <summary>
    /// Ton für Clunks – komplett prozedural erzeugt (keine Audiodateien).
    /// Effekte werden nach Bildschirmposition gepannt und mit Abstand leiser;
    /// die Musik ist ein ruhiger, in sich geschlossener Loop.
    /// Einstellungen liegen in PlayerPrefs.
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        public static Sfx I;

        const int SR = 22050;

        // ---------- Einstellungen ----------
        public static bool MusicOn = true, SfxOn = true;
        public static float MusicVol = 0.5f, SfxVol = 0.8f;

        public static void LoadSettings()
        {
            MusicOn = PlayerPrefs.GetInt("sb_music_on", 1) == 1;
            SfxOn = PlayerPrefs.GetInt("sb_sfx_on", 1) == 1;
            MusicVol = Mathf.Clamp01(PlayerPrefs.GetInt("sb_music_vol", 50) / 100f);
            SfxVol = Mathf.Clamp01(PlayerPrefs.GetInt("sb_sfx_vol", 80) / 100f);
        }

        public static void SaveSettings()
        {
            PlayerPrefs.SetInt("sb_music_on", MusicOn ? 1 : 0);
            PlayerPrefs.SetInt("sb_sfx_on", SfxOn ? 1 : 0);
            PlayerPrefs.SetInt("sb_music_vol", Mathf.RoundToInt(MusicVol * 100f));
            PlayerPrefs.SetInt("sb_sfx_vol", Mathf.RoundToInt(SfxVol * 100f));
            PlayerPrefs.Save();
            if (I != null) I.ApplyVolumes();
        }

        // ---------- Laufzeit ----------
        AudioClip[] clips;
        AudioSource[] pool;
        int poolNext;
        AudioSource music, loopJet, loopTorch, loopAcid;
        Camera cam;
        bool musicReady;
        readonly System.Random rng = new System.Random(1234);

        public static Sfx Create(GameObject host, Camera camera)
        {
            LoadSettings();
            var s = host.AddComponent<Sfx>();
            s.cam = camera;
            I = s;
            return s;
        }

        void Start()
        {
            if (FindAnyObjectByType<AudioListener>() == null)
                (cam != null ? cam.gameObject : gameObject).AddComponent<AudioListener>();

            pool = new AudioSource[12];
            for (int i = 0; i < pool.Length; i++) pool[i] = NewSource(false);
            music = NewSource(true);
            loopJet = NewSource(true);
            loopTorch = NewSource(true);
            loopAcid = NewSource(true);

            clips = new AudioClip[(int)Snd.Count];
            clips[(int)Snd.ExplSmall] = Make("expl_s", ExplosionData(0.75f, 1.6f, 0.7f));
            clips[(int)Snd.ExplBig] = Make("expl_b", ExplosionData(1.6f, 1f, 1f));
            clips[(int)Snd.Crackle] = Make("crackle", CrackleData(0.45f, 60f));
            clips[(int)Snd.Launch] = Make("launch", LaunchData());
            clips[(int)Snd.Shot] = Make("shot", ShotData());
            clips[(int)Snd.Clang] = Make("clang", ClangData(new[] { 420f, 1063f, 1710f, 2385f }, 0.9f));
            clips[(int)Snd.Build] = Make("build", ClangData(new[] { 180f, 455f, 890f, 1420f }, 0.8f));
            clips[(int)Snd.Zap] = Make("zap", ZapData());
            clips[(int)Snd.Hit] = Make("hit", HitData());
            clips[(int)Snd.Heal] = Make("heal", BellsData(new[] { 784f, 1046f }, 0.09f, 0.7f, false));
            clips[(int)Snd.Splash] = Make("splash", BubblesData(0.8f, 140f, 0.5f, true));
            clips[(int)Snd.Chime] = Make("chime", BellsData(new[] { 659f, 880f }, 0.12f, 1f, false));
            clips[(int)Snd.Tick] = Make("tick", TickData());
            clips[(int)Snd.Win] = Make("win", BellsData(new[] { 523f, 659f, 784f, 1046f }, 0.15f, 1.7f, true));
            clips[(int)Snd.Jump] = Make("jump", JumpData());
            clips[(int)Snd.Gust] = Make("gust", GustData());

            loopJet.clip = Make("jet", JetData());
            loopTorch.clip = Make("torch", CrackleData(1.5f, 90f, true));
            loopAcid.clip = Make("acid", AcidData());

            ApplyVolumes();
            StartCoroutine(BuildMusic());
        }

        AudioSource NewSource(bool loop)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = loop;
            a.spatialBlend = 0f;
            return a;
        }

        AudioClip Make(string name, float[] data)
        {
            var c = AudioClip.Create(name, data.Length, 1, SR, false);
            c.SetData(data, 0);
            return c;
        }

        public void ApplyVolumes()
        {
            if (music != null)
            {
                // Musik läuft immer weiter, "aus" = stumm (so geht beim Wiedereinschalten nichts verloren)
                music.volume = MusicOn ? MusicVol * 0.55f : 0f;
                if (musicReady && !music.isPlaying) music.Play();
            }
        }

        // ---------- Abspielen ----------

        /// <summary>Effekt abspielen; pos = Weltposition (null = ohne Panning).</summary>
        public static void Play(Snd s, Vector2? pos = null, float vol = 1f, float pitch = 1f)
        {
            if (I == null || I.clips == null || !SfxOn || SfxVol <= 0f) return;
            I.PlayInternal(s, pos, vol, pitch);
        }

        void PlayInternal(Snd s, Vector2? pos, float vol, float pitch)
        {
            var clip = clips[(int)s];
            if (clip == null) return;
            float pan = 0f, att = 1f;
            if (pos.HasValue) Spatial(pos.Value, out pan, out att);
            if (att < 0.03f) return;
            var src = pool[poolNext];
            poolNext = (poolNext + 1) % pool.Length;
            src.clip = clip;
            src.volume = Mathf.Clamp01(vol * att * SfxVol);
            src.panStereo = pan;
            src.pitch = pitch * (0.95f + (float)rng.NextDouble() * 0.1f);
            src.Play();
        }

        void Spatial(Vector2 p, out float pan, out float att)
        {
            pan = 0f; att = 1f;
            if (cam == null) return;
            float halfH = Mathf.Max(1f, cam.orthographicSize);
            float halfW = halfH * Mathf.Max(0.5f, cam.aspect);
            Vector3 c = cam.transform.position;
            float dx = (p.x - c.x) / halfW, dy = (p.y - c.y) / halfH;
            pan = Mathf.Clamp(dx * 0.7f, -0.9f, 0.9f);
            float outside = Mathf.Max(0f, Mathf.Abs(dx) - 1f) + Mathf.Max(0f, Mathf.Abs(dy) - 1f);
            att = 1f / (1f + outside * 2f);
            // weit herausgezoomt: etwas leiser
            att *= Mathf.Lerp(1f, 0.7f, Mathf.InverseLerp(16f, 60f, halfH));
        }

        /// <summary>Dauergeräusche (Jetpack, Schweißbrenner, steigende Säure) an/aus.</summary>
        public static void SetLoops(bool jet, bool torch, bool acid, Vector2? at)
        {
            if (I == null || I.loopJet == null) return;
            float pan = 0f, att = 1f;
            if (at.HasValue) I.Spatial(at.Value, out pan, out att);
            I.Loop(I.loopJet, jet, 0.35f * att, pan);
            I.Loop(I.loopTorch, torch, 0.3f * att, pan);
            I.Loop(I.loopAcid, acid, 0.45f, 0f);
        }

        void Loop(AudioSource a, bool on, float vol, float pan)
        {
            on &= SfxOn && SfxVol > 0f;
            // weich ein- und ausblenden statt hart an/aus
            float goal = on ? vol * SfxVol : 0f;
            float step = Time.unscaledDeltaTime * (on ? 1.5f : 2.5f);
            if (on && !a.isPlaying) { a.volume = 0f; a.Play(); }
            a.volume = Mathf.MoveTowards(a.volume, goal, step);
            a.panStereo = pan;
            if (!on && a.isPlaying && a.volume <= 0.001f) a.Stop();
        }

        public static void StopLoops()
        {
            if (I == null || I.loopJet == null) return;
            I.loopJet.Stop(); I.loopTorch.Stop(); I.loopAcid.Stop();
        }

        // =====================================================================
        // Synthese
        // =====================================================================

        float Noise() => (float)(rng.NextDouble() * 2.0 - 1.0);

        static float[] Finish(float[] d, float peak = 0.9f)
        {
            float m = 0.0001f;
            for (int i = 0; i < d.Length; i++) m = Mathf.Max(m, Mathf.Abs(d[i]));
            float g = peak / m;
            for (int i = 0; i < d.Length; i++) d[i] *= g;
            // kurzes Ausblenden gegen Knacksen
            int f = Mathf.Min(d.Length / 4, SR / 200);
            for (int i = 0; i < f; i++) d[d.Length - 1 - i] *= i / (float)f;
            return d;
        }

        float[] ExplosionData(float len, float speed, float boom)
        {
            int n = (int)(SR * len);
            var d = new float[n];
            float lp = 0f, lp2 = 0f, ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float env = Mathf.Exp(-t * 3.2f * speed) * Mathf.Min(1f, t * 400f);
                float a = 0.06f + 0.5f * Mathf.Exp(-t * 7f * speed);
                lp += a * (Noise() - lp);
                lp2 += 0.3f * (lp - lp2);
                float f = 38f + 90f * Mathf.Exp(-t * 11f * speed);
                ph += f / SR;
                float thump = Mathf.Sin(2f * Mathf.PI * ph) * Mathf.Exp(-t * 4.5f * speed) * boom;
                float v = lp2 * 2.2f * env + thump * 0.9f;
                d[i] = (float)System.Math.Tanh(v * 1.4f);
            }
            return Finish(d);
        }

        float[] CrackleData(float len, float density, bool loop = false)
        {
            int n = (int)(SR * len);
            var d = new float[n];
            float hp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float x = Noise();
                hp = 0.85f * (hp + x - prev);
                prev = x;
                float env = loop ? 1f : Mathf.Exp(-t * 6f);
                d[i] = hp * 0.12f * env;
            }
            int pops = (int)(density * len);
            for (int k = 0; k < pops; k++)
            {
                int at = rng.Next(n);
                float amp = 0.3f + (float)rng.NextDouble() * 0.7f;
                float t0 = at / (float)SR;
                if (!loop) amp *= Mathf.Exp(-t0 * 5f);
                int l = SR / 250;
                for (int j = 0; j < l && at + j < n; j++)
                    d[at + j] += Noise() * amp * (1f - j / (float)l);
            }
            return loop ? FinishLoop(d, 0.6f) : Finish(d, 0.7f);
        }

        static float[] FinishLoop(float[] d, float peak)
        {
            float m = 0.0001f;
            for (int i = 0; i < d.Length; i++) m = Mathf.Max(m, Mathf.Abs(d[i]));
            float g = peak / m;
            for (int i = 0; i < d.Length; i++) d[i] *= g;
            // Anfang und Ende überblenden, damit der Loop nahtlos ist
            int x = SR / 20;
            for (int i = 0; i < x; i++)
            {
                float k = i / (float)x;
                d[i] = d[i] * k + d[d.Length - x + i] * (1f - k);
            }
            var o = new float[d.Length - x];
            System.Array.Copy(d, 0, o, 0, o.Length);
            return o;
        }

        float[] LaunchData()
        {
            int n = (int)(SR * 0.38f);
            var d = new float[n];
            float ph = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float f = 55f + 110f * Mathf.Exp(-t * 18f);
                ph += f / SR;
                lp += 0.18f * (Noise() - lp);
                d[i] = Mathf.Sin(2f * Mathf.PI * ph) * Mathf.Exp(-t * 11f) * 0.9f
                     + lp * Mathf.Exp(-t * 14f) * 1.2f;
            }
            return Finish(d, 0.8f);
        }

        float[] ShotData()
        {
            int n = (int)(SR * 0.22f);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float x = Noise();
                lp += 0.25f * (x - lp);
                float hp = x - lp;
                d[i] = hp * Mathf.Exp(-t * 32f) + Mathf.Sin(2f * Mathf.PI * 1800f * t) * Mathf.Exp(-t * 90f) * 0.4f
                     + lp * Mathf.Exp(-t * 20f) * 0.6f;
            }
            return Finish(d, 0.75f);
        }

        float[] ClangData(float[] partials, float len)
        {
            int n = (int)(SR * len);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float v = 0f;
                for (int k = 0; k < partials.Length; k++)
                    v += Mathf.Sin(2f * Mathf.PI * partials[k] * t) * Mathf.Exp(-t * (4f + k * 3.5f)) / (1f + k * 0.6f);
                if (t < 0.02f) v += Noise() * (1f - t / 0.02f) * 0.8f;
                d[i] = v;
            }
            return Finish(d, 0.7f);
        }

        float[] ZapData()
        {
            int n = (int)(SR * 0.6f);
            var d = new float[n];
            float ph = 0f, f = 90f, flick = 1f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                if (i % 200 == 0)
                {
                    f = 70f + (float)rng.NextDouble() * 160f;
                    flick = rng.NextDouble() < 0.25 ? 0.2f : 1f;
                }
                ph += f / SR;
                float saw = (ph % 1f) * 2f - 1f;
                float env = Mathf.Exp(-t * 3.5f) * flick * Mathf.Min(1f, t * 300f);
                d[i] = (saw * 0.6f + Noise() * 0.35f) * env;
            }
            return Finish(d, 0.6f);
        }

        float[] HitData()
        {
            int n = (int)(SR * 0.28f);
            var d = new float[n];
            float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float f = 140f + 240f * Mathf.Exp(-t * 25f);
                ph += f / SR;
                d[i] = Mathf.Sin(2f * Mathf.PI * ph) * Mathf.Exp(-t * 14f)
                     + Mathf.Sin(2f * Mathf.PI * 930f * t) * Mathf.Exp(-t * 22f) * 0.35f;
            }
            return Finish(d, 0.7f);
        }

        float[] BellsData(float[] notes, float gap, float len, bool tri)
        {
            int n = (int)(SR * len);
            var d = new float[n];
            for (int k = 0; k < notes.Length; k++)
            {
                int start = (int)(k * gap * SR);
                float f = notes[k];
                for (int i = start; i < n; i++)
                {
                    float t = (i - start) / (float)SR;
                    float env = Mathf.Exp(-t * (tri ? 3f : 4.5f)) * Mathf.Min(1f, t * 200f);
                    float v;
                    if (tri)
                    {
                        float p = (f * t) % 1f;
                        v = (p < 0.5f ? p * 4f - 1f : 3f - p * 4f) * 0.7f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.15f;
                    }
                    else v = Mathf.Sin(2f * Mathf.PI * f * t) + Mathf.Sin(2f * Mathf.PI * f * 2.76f * t) * 0.25f * Mathf.Exp(-t * 6f);
                    d[i] += v * env;
                }
            }
            return Finish(d, 0.55f);
        }

        float[] TickData()
        {
            int n = (int)(SR * 0.07f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                d[i] = Mathf.Sin(2f * Mathf.PI * 1500f * t) * Mathf.Exp(-t * 70f);
            }
            return Finish(d, 0.5f);
        }

        float[] JumpData()
        {
            int n = (int)(SR * 0.22f);
            var d = new float[n];
            float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float f = 220f + 520f * (t / 0.22f) + Mathf.Sin(t * 120f) * 30f;
                ph += f / SR;
                d[i] = Mathf.Sin(2f * Mathf.PI * ph) * Mathf.Exp(-t * 12f) * Mathf.Min(1f, t * 400f);
            }
            return Finish(d, 0.45f);
        }

        float[] BubblesData(float len, float perSec, float hissAmt, bool decay)
        {
            int n = (int)(SR * len);
            var d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float x = Noise();
                lp += 0.3f * (x - lp);
                d[i] = (x - lp) * hissAmt * 0.25f * (decay ? Mathf.Exp(-t * 4f) : 1f);
            }
            int count = (int)(perSec * len);
            for (int k = 0; k < count; k++)
            {
                int at = rng.Next(n);
                float t0 = at / (float)SR;
                float amp = (0.3f + (float)rng.NextDouble() * 0.7f) * (decay ? Mathf.Exp(-t0 * 3.5f) : 1f);
                float f0 = 300f + (float)rng.NextDouble() * 700f;
                int l = (int)(SR * (0.02f + (float)rng.NextDouble() * 0.03f));
                float ph = 0f;
                for (int j = 0; j < l && at + j < n; j++)
                {
                    float tj = j / (float)SR;
                    ph += f0 * (1f + tj * 25f) / SR;
                    d[at + j] += Mathf.Sin(2f * Mathf.PI * ph) * amp * Mathf.Sin(Mathf.PI * j / l) * 0.5f;
                }
            }
            return decay ? Finish(d, 0.6f) : FinishLoop(d, 0.5f);
        }

        /// <summary>Druckluftstoß: anschwellendes, gefiltertes Rauschen.</summary>
        float[] GustData()
        {
            int n = (int)(SR * 0.7f);
            var d = new float[n];
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float env = Mathf.Min(1f, t / 0.05f) * Mathf.Exp(-t * 4.5f);
                float cut = 0.05f + 0.25f * Mathf.Exp(-t * 6f);
                lp += cut * (Noise() - lp);
                lp2 += 0.5f * (lp - lp2);
                d[i] = (lp * 1.4f - lp2 * 0.6f) * env;
            }
            return Finish(d, 0.7f);
        }

        /// <summary>Steigende Säure: tiefes, zähes Brodeln mit dumpfen Blubbern und leisem Zischen.</summary>
        float[] AcidData()
        {
            int n = (int)(SR * 4f);
            var d = new float[n];
            // tiefes Grollen: zweifach gefiltertes Rauschen, langsam pulsierend
            float lp = 0f, lp2 = 0f, hp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float x = Noise();
                lp += 0.02f * (x - lp);
                lp2 += 0.04f * (lp - lp2);
                float swell = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * t * 0.5f);   // 2 s Periode → nahtlos
                hp = 0.97f * (hp + x - prev); prev = x;
                d[i] = lp2 * 9f * swell + hp * 0.012f;
            }
            // dumpfe „Blubb“-Blasen: tiefer Ton, der beim Platzen leicht nach oben geht
            int count = 22;
            for (int k = 0; k < count; k++)
            {
                int at = rng.Next(n);
                float f0 = 90f + (float)rng.NextDouble() * 110f;
                int l = (int)(SR * (0.09f + (float)rng.NextDouble() * 0.08f));
                float amp = 0.25f + (float)rng.NextDouble() * 0.35f;
                float ph = 0f;
                for (int j = 0; j < l; j++)
                {
                    float tj = j / (float)l;
                    ph += f0 * (1f + tj * tj * 0.8f) / SR;
                    float env = Mathf.Sin(Mathf.PI * tj) * (1f - tj * 0.5f);
                    d[(at + j) % n] += Mathf.Sin(2f * Mathf.PI * ph) * env * amp;
                }
            }
            return FinishLoop(d, 0.55f);
        }

        float[] JetData()
        {
            int n = (int)(SR * 1.2f);
            var d = new float[n];
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                lp += 0.12f * (Noise() - lp);
                lp2 += 0.05f * (lp - lp2);
                d[i] = lp * 0.8f + lp2 * 1.5f + Mathf.Sin(2f * Mathf.PI * 48f * t) * 0.15f;
            }
            return FinishLoop(d, 0.6f);
        }

        // =====================================================================
        // Musik: ruhiger Schrottplatz-Loop (84 BPM, 16 Takte), Stück für Stück erzeugt
        // =====================================================================

        static float Mtof(int m) => 440f * Mathf.Pow(2f, (m - 69) / 12f);

        IEnumerator BuildMusic()
        {
            yield return null;
            const float bpm = 84f;
            float beat = 60f / bpm, bar = beat * 4f;
            const int bars = 16;
            int n = Mathf.RoundToInt(bar * bars * SR);
            var pad = new float[n];
            var mix = new float[n];
            var r = new System.Random(84);

            int[][] chords =
            {
                new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 55, 60, 64 }, new[] { 55, 59, 62 },
                new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 57, 62, 65 }, new[] { 56, 59, 64 },
            };
            int[] roots = { 45, 41, 48, 43, 45, 41, 38, 40 };
            int[] penta = { 69, 72, 74, 76, 79, 81 };

            for (int b = 0; b < bars; b++)
            {
                var ch = chords[b % 8];
                int bs = Mathf.RoundToInt(b * bar * SR);

                // Pad: weiche, leicht verstimmte Flächen (laufen in den nächsten Takt aus)
                int padLen = Mathf.RoundToInt((bar + 1.2f) * SR);
                foreach (int note in ch)
                {
                    float f = Mtof(note);
                    for (int v = 0; v < 2; v++)
                    {
                        float fd = f * (v == 0 ? 0.997f : 1.003f);
                        for (int i = 0; i < padLen; i++)
                        {
                            float t = i / (float)SR;
                            float env = Mathf.Min(1f, t / 0.7f) * (t > bar ? Mathf.Max(0f, 1f - (t - bar) / 1.2f) : 1f);
                            float ph = fd * t;
                            float s = Mathf.Sin(2f * Mathf.PI * ph) + Mathf.Sin(4f * Mathf.PI * ph) * 0.3f + Mathf.Sin(6f * Mathf.PI * ph) * 0.12f;
                            pad[(bs + i) % n] += s * env * 0.045f;
                        }
                    }
                }

                // Bass: Zupfer auf 1 und 3 (ab Takt 3)
                if (b >= 2)
                {
                    float fb = Mtof(roots[b % 8]);
                    for (int hit = 0; hit < 2; hit++)
                    {
                        int st = bs + Mathf.RoundToInt(hit * 2f * beat * SR);
                        int l = Mathf.RoundToInt(beat * 1.8f * SR);
                        for (int i = 0; i < l; i++)
                        {
                            float t = i / (float)SR;
                            float env = Mathf.Exp(-t * 2.8f) * Mathf.Min(1f, t * 300f);
                            float s = Mathf.Sin(2f * Mathf.PI * fb * t) + Mathf.Sin(4f * Mathf.PI * fb * t) * 0.25f;
                            mix[(st + i) % n] += s * env * 0.16f;
                        }
                    }
                }

                // leise Percussion: weicher Kick auf 1, Hi-Hat auf den Offbeats (ab Takt 5)
                if (b >= 4)
                {
                    int kl = SR / 4;
                    float kp = 0f;
                    for (int i = 0; i < kl; i++)
                    {
                        float t = i / (float)SR;
                        kp += (45f + 60f * Mathf.Exp(-t * 30f)) / SR;
                        mix[(bs + i) % n] += Mathf.Sin(2f * Mathf.PI * kp) * Mathf.Exp(-t * 14f) * 0.16f;
                    }
                    for (int e = 0; e < 4; e++)
                    {
                        int st = bs + Mathf.RoundToInt((e + 0.5f) * beat * SR);
                        int hl = SR / 40;
                        float prev = 0f;
                        for (int i = 0; i < hl; i++)
                        {
                            float x = (float)(r.NextDouble() * 2.0 - 1.0);
                            float hp = x - prev;
                            prev = x;
                            mix[(st + i) % n] += hp * (1f - i / (float)hl) * 0.022f;
                        }
                    }
                }

                // metallisches Klimpern (Pentatonik), sparsam
                if (b >= 4)
                {
                    for (int e = 0; e < 8; e++)
                    {
                        if (r.NextDouble() > 0.22) continue;
                        float f = Mtof(penta[r.Next(penta.Length)]);
                        int st = bs + Mathf.RoundToInt(e * beat * 0.5f * SR);
                        int l = Mathf.RoundToInt(1.4f * SR);
                        for (int i = 0; i < l; i++)
                        {
                            float t = i / (float)SR;
                            float env = Mathf.Exp(-t * 3f) * Mathf.Min(1f, t * 500f);
                            float s = Mathf.Sin(2f * Mathf.PI * f * t) + Mathf.Sin(2f * Mathf.PI * f * 2.76f * t) * 0.2f * Mathf.Exp(-t * 5f);
                            mix[(st + i) % n] += s * env * 0.05f;
                        }
                    }
                }
                yield return null;   // Arbeit auf mehrere Frames verteilen
            }

            // Pad weich filtern (zweimal durchlaufen, damit der Filter am Loop-Punkt eingeschwungen ist)
            float lp = 0f;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    lp += 0.18f * (pad[i] - lp);
                    if (pass == 1) mix[i] += lp;
                }
            yield return null;

            float m = 0.0001f;
            for (int i = 0; i < n; i++)
            {
                mix[i] = (float)System.Math.Tanh(mix[i] * 1.2f);
                m = Mathf.Max(m, Mathf.Abs(mix[i]));
            }
            float g = 0.75f / m;
            for (int i = 0; i < n; i++) mix[i] *= g;

            music.clip = Make("music", mix);
            musicReady = true;
            ApplyVolumes();
        }
    }
}
