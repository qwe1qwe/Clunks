using UnityEngine;

namespace Clunks
{
    /// <summary>Leichtgewichtiges Partikelsystem mit Pool (Welteinheiten).</summary>
    public class Fx
    {
        class P
        {
            public Transform T;
            public SpriteRenderer Sr;
            public bool On;
            public Vector2 Pos, Vel, Stretch;
            public float Life, Max, S0, S1, Grav, Drag, Rot, RotV;
            public Color C0, C1;
        }

        readonly P[] pool;
        int cursor;
        readonly GameObject root;
        public CameraRig Rig;

        static readonly Color Rust = new Color(0.55f, 0.32f, 0.2f, 1f);

        public Fx()
        {
            root = new GameObject("Fx");
            Object.DontDestroyOnLoad(root);
            pool = new P[700];
            for (int i = 0; i < pool.Length; i++)
            {
                var go = new GameObject("p");
                go.transform.SetParent(root.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.enabled = false;
                pool[i] = new P { T = go.transform, Sr = sr };
            }
        }

        public void Spawn(Sprite s, Vector2 pos, Vector2 vel, float life, float s0, float s1, Color c0, Color c1,
            float grav = 0f, float drag = 0f, int order = 20, float rotV = 0f, float rot = 0f, Vector2? stretch = null)
        {
            P p = null;
            for (int k = 0; k < pool.Length; k++)
            {
                var c = pool[(cursor + k) % pool.Length];
                if (!c.On) { p = c; cursor = (cursor + k + 1) % pool.Length; break; }
            }
            if (p == null) { p = pool[cursor]; cursor = (cursor + 1) % pool.Length; }

            p.On = true;
            p.Sr.enabled = true;
            p.Sr.sprite = s;
            p.Sr.sortingOrder = order;
            p.Pos = pos; p.Vel = vel;
            p.Life = 0f; p.Max = Mathf.Max(0.01f, life);
            p.S0 = s0; p.S1 = s1;
            p.C0 = c0; p.C1 = c1;
            p.Grav = grav; p.Drag = drag;
            p.Rot = rot; p.RotV = rotV;
            p.Stretch = stretch ?? Vector2.one;
            Apply(p, 0f);
        }

        void Apply(P p, float t)
        {
            float size = Mathf.Lerp(p.S0, p.S1, t);
            p.T.position = new Vector3(p.Pos.x, p.Pos.y, 0f);
            p.T.localScale = new Vector3(size * p.Stretch.x, size * p.Stretch.y, 1f);
            p.T.rotation = Quaternion.Euler(0f, 0f, p.Rot);
            p.Sr.color = Color.Lerp(p.C0, p.C1, t);
        }

        public void Update(float dt)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                var p = pool[i];
                if (!p.On) continue;
                p.Life += dt;
                float t = p.Life / p.Max;
                if (t >= 1f)
                {
                    p.On = false;
                    p.Sr.enabled = false;
                    continue;
                }
                p.Vel.y -= p.Grav * dt;
                if (p.Drag > 0f) p.Vel *= 1f / (1f + p.Drag * dt);
                p.Pos += p.Vel * dt;
                p.Rot += p.RotV * dt;
                Apply(p, t);
            }
        }

        public void Clear()
        {
            foreach (var p in pool) { p.On = false; p.Sr.enabled = false; }
        }

        // ---------------- Effekte ----------------

        public void Explosion(Vector2 p, float r, byte style)
        {
            var soft = ProcTex.SoftCircle;
            if (style == 4)
            {
                // Schneidbrenner: nur Funken und etwas Glut
                Sparks(p, 5, 7f);
                Spawn(soft, p, Vector2.zero, 0.2f, 1.2f, 0.4f, new Color(1f, 0.85f, 0.4f, 0.8f), new Color(1f, 0.3f, 0.1f, 0f), 0f, 0f, 24);
                Smoke(p, 0.5f);
                return;
            }
            float k = Mathf.Max(0.4f, r);
            bool small = style == 1;

            Spawn(soft, p, Vector2.zero, 0.14f, k * 3.2f, k * 4.2f,
                new Color(1f, 0.97f, 0.8f, 0.95f), new Color(1f, 0.8f, 0.4f, 0f), 0f, 0f, 26);

            int fire = small ? 3 : 10;
            for (int i = 0; i < fire; i++)
            {
                Vector2 d = Random.insideUnitCircle;
                Spawn(soft, p + d * k * 0.5f, d * Random.Range(1.5f, 4f) * k, Random.Range(0.3f, 0.6f),
                    k * Random.Range(0.9f, 1.4f), k * 0.2f,
                    new Color(1f, 0.75f, 0.25f, 1f), new Color(0.6f, 0.1f, 0.05f, 0f), -2f, 2f, 24);
            }

            int smoke = small ? 2 : 8;
            for (int i = 0; i < smoke; i++)
            {
                Vector2 d = Random.insideUnitCircle;
                Spawn(soft, p + d * k * 0.6f, new Vector2(d.x * 0.8f, Random.Range(0.6f, 1.6f)), Random.Range(1.2f, 2.2f),
                    k * 0.6f, k * Random.Range(1.6f, 2.4f),
                    new Color(0.28f, 0.25f, 0.28f, 0.75f), new Color(0.2f, 0.18f, 0.2f, 0f), -0.3f, 0.5f, 18);
            }

            int debris = small ? 3 : 12;
            for (int i = 0; i < debris; i++)
            {
                var v = new Vector2(Random.Range(-1f, 1f), Random.Range(0.4f, 1.3f)) * Random.Range(5f, 12f) * Mathf.Sqrt(k);
                var c = Random.value < 0.3f ? new Color(0.5f, 0.52f, 0.56f) : Rust;
                Spawn(ProcTex.White, p, v, Random.Range(0.8f, 1.6f), Random.Range(0.12f, 0.3f), 0.08f,
                    c, new Color(c.r * 0.6f, c.g * 0.6f, c.b * 0.6f, 0f), 28f, 0.2f, 21, Random.Range(-720f, 720f));
            }

            Sparks(p, small ? 6 : 16, 14f * Mathf.Sqrt(k));
            if (Rig != null) Rig.Shake(small ? 0.06f : Mathf.Min(0.9f, k * 0.35f));
        }

        public void Sparks(Vector2 p, int n, float speed)
        {
            for (int i = 0; i < n; i++)
            {
                Vector2 d = Random.insideUnitCircle.normalized;
                Spawn(ProcTex.SoftCircle, p, d * speed * Random.Range(0.4f, 1f), Random.Range(0.25f, 0.5f), 0.22f, 0.02f,
                    new Color(1f, 0.95f, 0.5f, 1f), new Color(1f, 0.4f, 0.1f, 0f), 14f, 0.5f, 25);
            }
        }

        public void Smoke(Vector2 p, float size)
        {
            Spawn(ProcTex.SoftCircle, p, new Vector2(Random.Range(-0.2f, 0.2f), 0.3f), 0.6f, size * 0.6f, size * 1.6f,
                new Color(0.75f, 0.72f, 0.7f, 0.45f), new Color(0.5f, 0.48f, 0.5f, 0f), -0.2f, 1f, 17);
        }

        public void Splash(Vector2 p)
        {
            var th = Themes.Current;
            Color mid = th.LiqMid, deep = th.LiqDeep, surf = th.LiqSurf;
            for (int i = 0; i < 18; i++)
            {
                var v = new Vector2(Random.Range(-3f, 3f), Random.Range(4f, 11f));
                Spawn(ProcTex.SoftCircle, p, v, Random.Range(0.5f, 1f), Random.Range(0.25f, 0.5f), 0.1f,
                    new Color(mid.r, mid.g, mid.b, 0.95f), new Color(deep.r, deep.g, deep.b, 0f), 22f, 0.1f, 45);
            }
            Spawn(ProcTex.Ring, p, Vector2.zero, 0.5f, 0.5f, 3f, new Color(surf.r, surf.g, surf.b, 0.8f), new Color(surf.r, surf.g, surf.b, 0f), 0f, 0f, 45, 0f, 0f, new Vector2(1f, 0.35f));
            if (Rig != null) Rig.Shake(0.15f);
        }

        public void Tracer(Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Spawn(ProcTex.White, (a + b) * 0.5f, Vector2.zero, 0.15f, 1f, 1f,
                new Color(1f, 0.9f, 0.4f, 0.9f), new Color(1f, 0.5f, 0.1f, 0f), 0f, 0f, 25, 0f, ang, new Vector2(len, 0.07f));
            Sparks(b, 4, 6f);
        }

        public void Zap(System.Collections.Generic.List<Vector2> pts)
        {
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                Vector2 a = pts[i], b = pts[i + 1];
                for (int strand = 0; strand < 2; strand++)
                {
                    Vector2 prev = a;
                    const int segs = 7;
                    for (int k = 1; k <= segs; k++)
                    {
                        Vector2 next = Vector2.Lerp(a, b, k / (float)segs);
                        if (k < segs)
                        {
                            Vector2 n = new Vector2(-(b - a).y, (b - a).x).normalized;
                            next += n * Random.Range(-0.45f, 0.45f);
                        }
                        Line(prev, next, strand == 0 ? 0.12f : 0.06f,
                            strand == 0 ? new Color(0.6f, 0.95f, 1f, 1f) : new Color(1f, 1f, 1f, 0.9f), 0.35f);
                        prev = next;
                    }
                }
                Spawn(ProcTex.SoftCircle, b, Vector2.zero, 0.4f, 2.5f, 0.5f, new Color(0.5f, 0.9f, 1f, 0.8f), new Color(0.3f, 0.6f, 1f, 0f), 0f, 0f, 26);
                Sparks(b, 8, 9f);
            }
            if (Rig != null) Rig.Shake(0.3f);
        }

        void Line(Vector2 a, Vector2 b, float width, Color c, float life)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.001f) return;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Spawn(ProcTex.White, (a + b) * 0.5f, Vector2.zero, life, 1f, 1f, c, new Color(c.r, c.g, c.b, 0f), 0f, 0f, 27, 0f, ang, new Vector2(len, width));
        }

        public void Flame(Vector2 p, bool strong)
        {
            Vector2 v = new Vector2(Random.Range(-0.6f, 0.6f), -Random.Range(3f, 6f) * (strong ? 1.4f : 0.7f));
            Spawn(ProcTex.SoftCircle, p, v, Random.Range(0.15f, 0.3f), strong ? 0.55f : 0.35f, 0.1f,
                new Color(1f, 0.85f, 0.35f, 1f), new Color(1f, 0.25f, 0.05f, 0f), 0f, 1f, 9);
        }

        public void Bubble(Vector2 p)
        {
            Color c = Themes.Current.LiqSurf;
            Spawn(ProcTex.Ring, p, new Vector2(Random.Range(-0.1f, 0.1f), 0.35f), Random.Range(0.5f, 0.9f), 0.15f, 0.4f,
                new Color(c.r, c.g, c.b, 0.85f), new Color(c.r, c.g, c.b, 0f), 0f, 0f, 41);
        }

        /// <summary>Druckluftstoß: Luftschlieren und Staub im Kegel.</summary>
        public void Gust(Vector2 origin, Vector2 dir, float range)
        {
            if (dir.sqrMagnitude < 0.01f) dir = Vector2.right;
            dir.Normalize();
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            for (int i = 0; i < 22; i++)
            {
                float spread = Random.Range(-28f, 28f) * Mathf.Deg2Rad;
                Vector2 d = new Vector2(dir.x * Mathf.Cos(spread) - dir.y * Mathf.Sin(spread), dir.x * Mathf.Sin(spread) + dir.y * Mathf.Cos(spread));
                float sp = range * Random.Range(1.4f, 2.4f);
                Spawn(ProcTex.White, origin + d * Random.Range(0f, 0.6f), d * sp, Random.Range(0.25f, 0.45f), 1f, 0.6f,
                    new Color(1f, 1f, 1f, 0.55f), new Color(1f, 1f, 1f, 0f), 0f, 2.5f, 26, 0f, ang + spread * Mathf.Rad2Deg, new Vector2(0.9f, 0.06f));
            }
            for (int i = 0; i < 8; i++)
            {
                Vector2 d = (dir + Random.insideUnitCircle * 0.35f).normalized;
                Spawn(ProcTex.SoftCircle, origin + d * Random.Range(0.3f, 1.5f), d * range * Random.Range(0.8f, 1.4f), Random.Range(0.4f, 0.8f), 0.5f, 2.2f,
                    new Color(0.85f, 0.82f, 0.78f, 0.35f), new Color(0.8f, 0.78f, 0.75f, 0f), 0f, 2f, 18);
            }
        }

        public void Whack(Vector2 p, int facing)
        {
            Spawn(ProcTex.Ring, p, Vector2.zero, 0.25f, 0.4f, 2.2f, new Color(1f, 1f, 0.8f, 0.9f), new Color(1f, 0.7f, 0.3f, 0f), 0f, 0f, 26);
            for (int i = 0; i < 10; i++)
            {
                var v = new Vector2(facing * Random.Range(4f, 12f), Random.Range(-3f, 6f));
                Spawn(ProcTex.SoftCircle, p, v, Random.Range(0.2f, 0.4f), 0.2f, 0.02f,
                    new Color(1f, 0.95f, 0.6f, 1f), new Color(1f, 0.5f, 0.1f, 0f), 10f, 0.5f, 25);
            }
            if (Rig != null) Rig.Shake(0.25f);
        }
    }
}
