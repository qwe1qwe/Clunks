using System.Collections.Generic;
using UnityEngine;

namespace Clunks
{
    /// <summary>Stellt Bots, Projektile, Fadenkreuz usw. aus dem WorldState dar (geglättet).</summary>
    public class WorldView
    {
        readonly WorldState w;
        readonly ScrapTerrain terrain;
        readonly Fx fx;
        readonly GameObject root;

        class BotVis
        {
            public GameObject Root;
            public Transform Flip, Body, Arm;
            public SpriteRenderer BodySr, TipSr, ArmSr, Chute, Tip2;
            public bool Blink;
            public int ArmIcon = -2;
            public Vector2 Pos, LastPos;
            public bool Init;
            public float Bob;
        }

        class ProjVis
        {
            public GameObject Go;
            public SpriteRenderer Sr, Light;
            public Vector2 Pos;
            public bool Seen;
            public float Trail;
        }

        readonly List<BotVis> bots = new List<BotVis>();
        readonly Dictionary<int, ProjVis> projs = new Dictionary<int, ProjVis>();
        readonly List<int> removeIds = new List<int>();

        readonly Transform cross, arrow, marker;
        readonly SpriteRenderer crossSr, arrowSr, markerSr;
        readonly SpriteRenderer[] dots = new SpriteRenderer[10];
        readonly SpriteRenderer ghost, tpGhost, rope, hook;
        float flameT, torchT;

        public Vector2? ProjFollow { get; private set; }

        public WorldView(WorldState w, ScrapTerrain terrain, Fx fx)
        {
            this.w = w;
            this.terrain = terrain;
            this.fx = fx;
            root = new GameObject("WorldView");

            foreach (var b in w.Bots) bots.Add(MakeBot(b));

            crossSr = Spr(root.transform, "Cross", ProcTex.Ring, Vector3.zero, 30, Color.white, Vector3.one * 0.7f);
            cross = crossSr.transform;
            arrowSr = Spr(root.transform, "Arrow", ProcTex.Triangle, Vector3.zero, 30, Color.white, new Vector3(0.6f, 0.5f, 1f));
            arrow = arrowSr.transform;
            markerSr = Spr(root.transform, "Marker", ProcTex.Triangle, Vector3.zero, 30, new Color(1f, 0.3f, 0.2f, 0.9f), new Vector3(0.9f, 0.9f, 1f));
            marker = markerSr.transform;
            tpGhost = Spr(root.transform, "TeleportGhost", ProcTex.Ring, Vector3.zero, 29, Color.white, Vector3.one * 1.1f);
            tpGhost.enabled = false;
            rope = Spr(root.transform, "Rope", ProcTex.White, Vector3.zero, 9, new Color(0.75f, 0.7f, 0.6f, 1f), Vector3.one);
            rope.enabled = false;
            hook = Spr(root.transform, "Hook", ProcTex.WeaponIcon((int)WeaponId.Grapple), Vector3.zero, 14, Color.white, Vector3.one * 0.7f);
            hook.enabled = false;
            for (int i = 0; i < dots.Length; i++)
                dots[i] = Spr(root.transform, "Dot", ProcTex.SoftCircle, Vector3.zero, 29, Color.white, Vector3.one * 0.3f);
            ghost = Spr(root.transform, "GirderGhost", ProcTex.White, Vector3.zero, 28, new Color(0.5f, 1f, 0.5f, 0.5f),
                new Vector3(Defs.GirderLen / Defs.PPU, Defs.GirderThick / Defs.PPU, 1f));
            ghost.enabled = false;
        }

        /// <summary>Kran-Ziel: Pfeil zeigt die Einflugrichtung, Punkte die Flugbahn.</summary>
        bool craneVis;
        Vector2 cranePos;
        int craneDir = 1;

        public void SetCraneMarker(bool visible, Vector2 posPx, int dir)
        {
            craneVis = visible;
            cranePos = posPx;
            craneDir = dir >= 0 ? 1 : -1;
        }

        void ApplyCraneMarker(float time)
        {
            marker.gameObject.SetActive(craneVis);
            if (!craneVis) return;
            int dir = craneDir;
            marker.position = Defs.ToWorld(cranePos + new Vector2(-dir * 10f, 22f + Mathf.Sin(time * 6f) * 4f));
            marker.rotation = Quaternion.Euler(0f, 0f, dir * 25f);
            for (int k = 0; k < dots.Length; k++)
            {
                dots[k].enabled = true;
                dots[k].transform.position = Defs.ToWorld(cranePos + new Vector2(-dir * (40f + k * 26f), 60f + k * 40f));
                dots[k].transform.localScale = Vector3.one * 0.28f;
                dots[k].color = new Color(1f, 0.35f, 0.2f, 0.8f - k * 0.06f);
            }
        }

        /// <summary>Vorschau für den Teleporter: Ring an der Zielstelle, grün = Platz, rot = belegt.</summary>
        public void SetTeleportGhost(bool visible, Vector2 posPx, bool ok)
        {
            tpGhost.enabled = visible;
            if (!visible) return;
            tpGhost.transform.position = Defs.ToWorld(posPx);
            tpGhost.transform.rotation = Quaternion.Euler(0f, 0f, Time.time * 120f);
            tpGhost.color = ok ? new Color(0.45f, 1f, 0.95f, 0.85f) : new Color(1f, 0.35f, 0.3f, 0.85f);
        }

        /// <summary>Vorschau für den Stahlträger.</summary>
        public void SetGhost(bool visible, Vector2 posPx, int angIdx, bool ok)
        {
            ghost.enabled = visible;
            if (!visible) return;
            ghost.transform.position = Defs.ToWorld(posPx);
            ghost.transform.rotation = Quaternion.Euler(0f, 0f, (((angIdx % 12) + 12) % 12) * 15f);
            ghost.color = ok ? new Color(0.55f, 1f, 0.55f, 0.55f) : new Color(1f, 0.35f, 0.3f, 0.55f);
        }

        static SpriteRenderer Spr(Transform parent, string name, Sprite s, Vector3 lp, int order, Color c, Vector3? scale = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            if (scale.HasValue) go.transform.localScale = scale.Value;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = order;
            sr.color = c;
            return sr;
        }

        BotVis MakeBot(BotState b)
        {
            var team = w.Team(b.Team);
            Color tc = team != null ? (Color)team.Color : Color.white;
            const float u = 1f / 16f;

            var v = new BotVis();
            v.Root = new GameObject("Bot_" + b.Name);
            v.Root.transform.SetParent(root.transform, false);

            // "Tiefenschatten" auf der Rückwand – gleiche Richtung wie die Terrain-Tiefe
            Spr(v.Root.transform, "DepthShadow", ProcTex.SoftCircle, new Vector3(0.3f, 0.25f, 0f), 3, new Color(0f, 0f, 0f, 0.35f), new Vector3(1.6f, 1.6f, 1f));
            Spr(v.Root.transform, "GroundShadow", ProcTex.SoftCircle, new Vector3(0f, -7f * u, 0f), 4, new Color(0f, 0f, 0f, 0.4f), new Vector3(1.6f, 0.4f, 1f));

            v.Flip = new GameObject("Flip").transform;
            v.Flip.SetParent(v.Root.transform, false);

            Spr(v.Flip, "Treads", ProcTex.BotTreads, new Vector3(0f, -3f * u, 0f), 10, Color.white);

            v.BodySr = Spr(v.Flip, "Body", ProcTex.BotBody, new Vector3(0f, 5f * u, 0f), 11, tc);
            v.Body = v.BodySr.transform;
            // Robo-Werkstatt: Aufkleber, Kopf, Augen, Hut, Antenne
            var look = team != null ? team.Look : new byte[5];
            var decal = ProcTex.RoboDecal(look[4]);
            if (decal != null) Spr(v.Body, "Decal", decal, Vector3.zero, 12, Color.white);
            Spr(v.Body, "Head", ProcTex.RoboHead(look[0], tc), new Vector3(1f * u, 8.5f * u, 0f), 13, Color.white);
            Spr(v.Body, "Eyes", ProcTex.RoboEyes(look[1]), new Vector3(2.5f * u, 8f * u, 0f), 14, Color.white);
            var hat = ProcTex.RoboHat(look[2], tc);
            if (hat != null) Spr(v.Body, "Hat", hat, new Vector3(1f * u, ProcTex.HatBaseY(look[0], look[2]) * u, 0f), 15, Color.white);
            if (look[3] != 1)
            {
                Spr(v.Body, "Antenna", ProcTex.White, new Vector3(-3f * u, 13f * u, 0f), 9, new Color(0.6f, 0.6f, 0.65f), new Vector3(0.07f, 0.4f, 1f));
                v.TipSr = Spr(v.Body, "Tip", ProcTex.SoftCircle, new Vector3(-3f * u, 16.5f * u, 0f), 13, tc, Vector3.one * 0.35f);
                if (look[3] == 2)
                {
                    Spr(v.Body, "Antenna2", ProcTex.White, new Vector3(4f * u, 13f * u, 0f), 9, new Color(0.6f, 0.6f, 0.65f), new Vector3(0.07f, 0.4f, 1f));
                    v.Tip2 = Spr(v.Body, "Tip2", ProcTex.SoftCircle, new Vector3(4f * u, 16.5f * u, 0f), 13, tc, Vector3.one * 0.35f);
                }
                v.Blink = look[3] == 3;
            }
            var arm = Spr(v.Body, "Arm", ProcTex.BotArm, new Vector3(2f * u, 0f, 0f), 16, Color.white);
            v.Arm = arm.transform;
            v.ArmSr = arm;
            // Fallschirm (nur sichtbar, wenn er offen ist)
            if (team != null && team.Gear == GearId.Parachute)
            {
                v.Chute = Spr(v.Root.transform, "Chute", ProcTex.Canopy, new Vector3(0f, 1.6f, 0f), 8, Color.Lerp(tc, Color.white, 0.35f));
                v.Chute.enabled = false;
            }
            return v;
        }

        ProjVis MakeProj(ProjState p)
        {
            var v = new ProjVis();
            v.Go = new GameObject("Proj" + p.Id);
            v.Go.transform.SetParent(root.transform, false);
            switch (p.Kind)
            {
                case WeaponId.Rivet:
                    v.Sr = Spr(v.Go.transform, "s", ProcTex.White, Vector3.zero, 15, new Color(0.85f, 0.88f, 0.95f), new Vector3(0.55f, 0.18f, 1f));
                    break;
                case WeaponId.Grenade:
                    v.Sr = Spr(v.Go.transform, "s", ProcTex.Circle, Vector3.zero, 15, new Color(0.35f, 0.42f, 0.3f), Vector3.one * 0.5f);
                    v.Light = Spr(v.Go.transform, "l", ProcTex.SoftCircle, new Vector3(0f, 0.2f, 0f), 16, new Color(1f, 0.2f, 0.1f, 1f), Vector3.one * 0.35f);
                    break;
                case WeaponId.Mine:
                    v.Sr = Spr(v.Go.transform, "s", ProcTex.Circle, Vector3.zero, 15, new Color(0.25f, 0.25f, 0.28f), new Vector3(0.75f, 0.4f, 1f));
                    v.Light = Spr(v.Go.transform, "l", ProcTex.SoftCircle, new Vector3(0f, 0.15f, 0f), 16, new Color(1f, 0.1f, 0.1f, 1f), Vector3.one * 0.4f);
                    break;
                case WeaponId.MagnetBomb:
                    v.Sr = Spr(v.Go.transform, "s", ProcTex.MagnetBomb, Vector3.zero, 15, Color.white);
                    break;
                case WeaponId.Barrel:
                    v.Sr = Spr(v.Go.transform, "s", ProcTex.Barrel, Vector3.zero, 15, Color.white);
                    break;
                case WeaponId.Bouncer:
                    v.Sr = Spr(v.Go.transform, "s", ProcTex.Circle, Vector3.zero, 15, new Color(0.95f, 0.25f, 0.35f), Vector3.one * 0.5f);
                    v.Light = Spr(v.Go.transform, "l", ProcTex.SoftCircle, new Vector3(-0.08f, 0.1f, 0f), 16, new Color(1f, 1f, 1f, 0.8f), Vector3.one * 0.22f);
                    break;
                case WeaponId.Vortex:
                    v.Sr = Spr(v.Go.transform, "s", ProcTex.Circle, Vector3.zero, 15, new Color(0.35f, 0.15f, 0.5f), Vector3.one * 0.55f);
                    v.Light = Spr(v.Go.transform, "l", ProcTex.SoftCircle, Vector3.zero, 14, new Color(0.7f, 0.4f, 1f, 0.6f), Vector3.one * 0.9f);
                    break;
                case WeaponId.Walker:
                    v.Sr = Spr(v.Go.transform, "s", ProcTex.WeaponIcon((int)WeaponId.Walker), new Vector3(0f, 0.15f, 0f), 15, Color.white, Vector3.one * 0.8f);
                    break;
                case Defs.Flame:
                    v.Light = Spr(v.Go.transform, "l", ProcTex.SoftCircle, Vector3.zero, 14, new Color(1f, 0.55f, 0.1f, 0.55f), Vector3.one * 0.9f);
                    v.Sr = Spr(v.Go.transform, "s", ProcTex.SoftCircle, new Vector3(0f, 0.08f, 0f), 15, new Color(1f, 0.85f, 0.3f, 0.95f), Vector3.one * 0.38f);
                    break;
                case Defs.CrateWeapon:
                case Defs.CrateHealth:
                    v.Sr = Spr(v.Go.transform, "s", p.Kind == Defs.CrateHealth ? ProcTex.CrateHealth : ProcTex.CrateWeapon, Vector3.zero, 15, Color.white);
                    v.Light = Spr(v.Go.transform, "chute", ProcTex.Canopy, new Vector3(0f, 0.45f, 0f), 14, new Color(1f, 0.95f, 0.85f), Vector3.one * 0.8f);
                    break;
                default:
                    if (Defs.IsCustom((int)p.Kind))
                    {
                        v.Sr = Spr(v.Go.transform, "s", ProcTex.WeaponIcon((int)p.Kind), Vector3.zero, 15, Color.white,
                            Vector3.one * (p.Frag ? 0.5f : 0.9f));
                        break;
                    }
                    v.Sr = Spr(v.Go.transform, "s", ProcTex.White, Vector3.zero, 15, new Color(0.6f, 0.36f, 0.22f), new Vector3(0.4f, 0.55f, 1f));
                    break;
            }
            return v;
        }

        public Vector2 BotRenderPos(int i)
        {
            if (i < 0 || i >= bots.Count) return Vector2.zero;
            return bots[i].Init ? bots[i].Pos : w.Bots[i].Pos;
        }

        public void Update(float dt, float time)
        {
            var active = w.Active;
            var activeTeam = w.ActiveTeam;
            Color tcol = activeTeam != null ? (Color)activeTeam.Color : Color.white;

            // ---------- Bots ----------
            for (int i = 0; i < bots.Count && i < w.Bots.Count; i++)
            {
                var b = w.Bots[i];
                var v = bots[i];
                if (v.Root.activeSelf != b.Alive) v.Root.SetActive(b.Alive);
                if (!b.Alive) { v.Init = false; continue; }

                // Lücken zwischen Netzwerkpaketen: fliegende Figuren in Flugrichtung weiterbewegen
                Vector2 goal = b.Pos;
                if (!b.Grounded && !b.Sunk && b.Id != w.PredictedBot) goal += b.Vel * Mathf.Min(w.SnapAge, 0.1f);
                if (!v.Init || (v.Pos - goal).sqrMagnitude > 80f * 80f)
                {
                    v.Pos = goal;
                    v.LastPos = goal;
                    v.Init = true;
                }
                else v.Pos = Vector2.Lerp(v.Pos, goal, 1f - Mathf.Exp(-dt * (b.Id == w.PredictedBot ? 60f : 30f)));

                float moved = Mathf.Abs(v.Pos.x - v.LastPos.x);
                v.LastPos = v.Pos;
                if (b.Grounded && moved > 0.05f) v.Bob += dt * 18f;

                v.Root.transform.position = Defs.ToWorld(v.Pos);
                v.Flip.localScale = new Vector3(b.Facing >= 0 ? 1f : -1f, 1f, 1f);
                v.Body.localPosition = new Vector3(0f, 5f / 16f + Mathf.Abs(Mathf.Sin(v.Bob)) * 0.06f, 0f);
                v.Arm.localRotation = Quaternion.Euler(0f, 0f, b.Aim);

                // Aktive Figur hält die gewählte Waffe in der Hand
                int want = (active != null && b.Id == active.Id && w.Phase == Phase.Turn && !w.HasFired && Defs.IsWeapon(w.Weapon)) ? (int)w.Weapon : -1;
                if (want != v.ArmIcon)
                {
                    v.ArmIcon = want;
                    v.ArmSr.sprite = want < 0 ? ProcTex.BotArm : ProcTex.WeaponIcon(want, true);
                }

                var team = w.Team(b.Team);
                Color tc = team != null ? (Color)team.Color : Color.white;
                bool isActive = active != null && b.Id == active.Id;
                float pulse = isActive ? 0.6f + 0.4f * Mathf.Sin(time * 8f) : 0.55f;
                if (v.TipSr != null)
                {
                    if (v.Blink) v.TipSr.color = Mathf.Repeat(time * 2.5f + i * 0.37f, 1f) < 0.5f ? new Color(1f, 0.15f, 0.1f, 1f) : new Color(0.4f, 0.05f, 0.05f, 0.6f);
                    else v.TipSr.color = new Color(tc.r, tc.g, tc.b, pulse);
                }
                if (v.Tip2 != null) v.Tip2.color = new Color(tc.r, tc.g, tc.b, pulse);
                v.Root.transform.rotation = Quaternion.Euler(0f, 0f, b.Grounded ? 0f : Mathf.Clamp(-b.Vel.x * 0.05f, -25f, 25f));
                if (v.Chute != null) v.Chute.enabled = !b.Grounded && !b.Sunk && b.Vel.y < -100f;
            }

            // ---------- Zielhilfen ----------
            bool turn = active != null && active.Alive && w.Phase == Phase.Turn;
            var def = Defs.Def((int)w.Weapon);
            bool aimVis = turn && !w.HasFired && def.Aimed;
            Vector2 ap = active != null ? BotRenderPos(active.Id) : Vector2.zero;
            Vector2 dir = active != null ? Defs.AimDir(active.Facing, active.Aim) : Vector2.right;

            cross.gameObject.SetActive(aimVis);
            if (aimVis)
            {
                cross.position = Defs.ToWorld(ap + dir * 46f);
                crossSr.color = tcol;
                cross.rotation = Quaternion.Euler(0f, 0f, time * 90f);
            }

            for (int k = 0; k < dots.Length; k++)
            {
                bool on = aimVis && w.Charging && k < Mathf.CeilToInt(w.Charge * dots.Length);
                dots[k].enabled = on;
                if (!on) continue;
                float t = k / (dots.Length - 1f);
                dots[k].transform.position = Defs.ToWorld(ap + dir * (14f + k * 5f));
                dots[k].transform.localScale = Vector3.one * (0.22f + t * 0.35f);
                dots[k].color = Color.Lerp(new Color(1f, 0.9f, 0.2f), new Color(1f, 0.2f, 0.1f), t);
            }

            ApplyCraneMarker(time);

            arrow.gameObject.SetActive(turn);
            if (turn)
            {
                arrow.position = Defs.ToWorld(ap + new Vector2(0f, 34f + Mathf.Sin(time * 5f) * 4f));
                arrowSr.color = tcol;
            }

            // ---------- Jetpack-Flamme / Brenner-Funken ----------
            if (active != null && active.Alive && w.JetActive)
            {
                flameT -= dt;
                if (flameT <= 0f)
                {
                    flameT = 0.02f;
                    fx.Flame(Defs.ToWorld(ap + new Vector2(-active.Facing * 5f, -5f)), active.Vel.y > 0f);
                }
            }
            if (active != null && active.Alive && w.TorchTime > 0f)
            {
                torchT -= dt;
                if (torchT <= 0f)
                {
                    torchT = 0.05f;
                    Vector2 td = w.Drilling ? new Vector2(0f, -1f) : Defs.AimDir(active.Facing, Mathf.Clamp(active.Aim, -60f, 60f));
                    fx.Sparks(Defs.ToWorld(ap + td * 12f), 2, 6f);
                }
            }

            // ---------- Seilwinde ----------
            bool reel = active != null && active.Alive && w.ReelActive;
            rope.enabled = reel;
            hook.enabled = reel;
            if (reel)
            {
                Vector2 from = ap + new Vector2(active.Facing * 4f, 4f);
                Vector2 d = w.ReelAnchor - from;
                rope.transform.position = Defs.ToWorld((from + w.ReelAnchor) * 0.5f);
                rope.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                rope.transform.localScale = new Vector3(d.magnitude / Defs.PPU, 0.09f, 1f);
                hook.transform.position = Defs.ToWorld(w.ReelAnchor);
                hook.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }

            // ---------- Projektile ----------
            foreach (var kv in projs) kv.Value.Seen = false;
            ProjFollow = null;
            foreach (var p in w.Projs)
            {
                ProjVis pv;
                if (!projs.TryGetValue(p.Id, out pv))
                {
                    pv = MakeProj(p);
                    pv.Pos = p.Pos;
                    projs[p.Id] = pv;
                }
                pv.Seen = true;
                Vector2 pgoal = p.Resting ? p.Pos : p.Pos + p.Vel * Mathf.Min(w.SnapAge, 0.2f);
                if ((pv.Pos - pgoal).sqrMagnitude > 200f * 200f) pv.Pos = pgoal;
                else pv.Pos = Vector2.Lerp(pv.Pos, pgoal, 1f - Mathf.Exp(-dt * 25f));
                pv.Go.transform.position = Defs.ToWorld(pv.Pos);

                bool flying = !p.Resting && p.Vel.sqrMagnitude > 1f;
                switch (p.Kind)
                {
                    case WeaponId.Rivet:
                    case WeaponId.ScrapRain:
                        if (p.Vel.sqrMagnitude > 1f)
                            pv.Go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(p.Vel.y, p.Vel.x) * Mathf.Rad2Deg);
                        break;
                    case WeaponId.Barrel:
                        if (flying) pv.Go.transform.Rotate(0f, 0f, -p.Vel.x * dt * 2f);
                        pv.Sr.color = p.Triggered && Mathf.Repeat(time * 14f, 1f) < 0.5f ? new Color(1f, 0.7f, 0.5f) : Color.white;
                        break;
                    case WeaponId.Bouncer:
                        if (flying) pv.Go.transform.Rotate(0f, 0f, -p.Vel.x * dt * 6f);
                        break;
                    case WeaponId.Vortex:
                    {
                        float sp = p.Triggered ? 18f : 3f;
                        pv.Go.transform.Rotate(0f, 0f, -dt * sp * 60f);
                        float s2 = p.Triggered ? 1.6f + 0.5f * Mathf.Sin(time * 30f) : 0.9f;
                        pv.Light.transform.localScale = Vector3.one * s2;
                        break;
                    }
                    case WeaponId.Walker:
                        pv.Sr.flipX = p.Vel.x < -1f;
                        pv.Sr.transform.localPosition = new Vector3(0f, 0.15f + Mathf.Abs(Mathf.Sin(time * 14f)) * 0.06f, 0f);
                        break;
                    case WeaponId.Grenade:
                        if (flying) pv.Go.transform.Rotate(0f, 0f, -p.Vel.x * dt * 4f);
                        pv.Light.enabled = Mathf.Repeat(time * (p.Fuse < 1f ? 10f : 4f), 1f) < 0.5f;
                        break;
                    default:
                        if (Defs.IsCustom((int)p.Kind) && p.Vel.sqrMagnitude > 1f && !p.Resting)
                        {
                            pv.Go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(p.Vel.y, p.Vel.x) * Mathf.Rad2Deg);
                            if (!p.Frag && Defs.Custom((int)p.Kind).behavior == "Rakete")
                                fx.Flame(Defs.ToWorld(pv.Pos - p.Vel.normalized * 7f), true);
                        }
                        break;
                    case WeaponId.Mine:
                        float rate = p.Triggered ? 12f : p.Armed ? 1.5f : 0f;
                        pv.Light.enabled = rate > 0f && Mathf.Repeat(time * rate, 1f) < 0.5f;
                        break;
                    case Defs.CrateWeapon:
                    case Defs.CrateHealth:
                        pv.Light.enabled = !p.Resting;   // Fallschirm nur im Fall
                        break;
                    case Defs.Flame:
                    {
                        float fl = 0.8f + 0.3f * Mathf.Sin(time * 23f + p.Id * 1.7f) + 0.15f * Mathf.Sin(time * 41f + p.Id);
                        pv.Sr.transform.localScale = new Vector3(0.34f, 0.42f * fl, 1f);
                        pv.Light.transform.localScale = Vector3.one * (0.8f + 0.25f * fl);
                        break;
                    }
                }
                if (Defs.IsCrate(p.Kind) || p.Kind == Defs.Flame) continue;   // keine Rauchspur, Kamera folgt nicht

                if (flying && p.Kind != WeaponId.Mine && p.Kind != WeaponId.Barrel && p.Kind != WeaponId.Walker)
                {
                    pv.Trail -= dt;
                    if (pv.Trail <= 0f)
                    {
                        pv.Trail = 0.035f;
                        fx.Smoke(Defs.ToWorld(pv.Pos), p.Kind == WeaponId.Rivet ? 0.3f : 0.4f);
                    }
                }
                if (flying) ProjFollow = pv.Pos;
            }

            removeIds.Clear();
            foreach (var kv in projs) if (!kv.Value.Seen) removeIds.Add(kv.Key);
            foreach (var id in removeIds)
            {
                Object.Destroy(projs[id].Go);
                projs.Remove(id);
            }
        }

        public void Destroy()
        {
            if (root != null) Object.Destroy(root);
        }
    }
}
