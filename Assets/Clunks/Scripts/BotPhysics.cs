using UnityEngine;

namespace Clunks
{
    /// <summary>
    /// Bewegung einer Figur (Laufen, Fallen, Springen, Jetpack) ohne Spielregeln.
    /// Der Host rechnet damit das Match, Mitspieler rechnen damit ihre eigene Figur voraus,
    /// damit sie auch bei schlechtem WLAN sofort reagiert (siehe NetSync).
    /// </summary>
    public static class BotPhysics
    {
        const float R = Defs.BotRadius;
        const float ParachuteOpen = 260f, ParachuteSink = 120f;

        /// <summary>Ein Zeitschritt. Rückgabe: Aufprallgeschwindigkeit (0 = kein Aufprall).</summary>
        public static float Step(ScrapTerrain t, BotState b, GearId gear, float dt, int move)
        {
            float hit = 0f;
            bool supported = t.CircleHits(b.Pos + new Vector2(0f, -1.5f), R);
            if (b.Grounded && !supported) { b.Grounded = false; b.Vel = Vector2.zero; }

            if (b.Grounded)
            {
                b.Vel = Vector2.zero;
                if (move != 0)
                {
                    b.Facing = (sbyte)move;
                    Walk(t, b, move, Defs.WalkSpeed * Defs.WalkMul(gear) * dt);
                }
            }
            else
            {
                b.Vel.y -= Defs.Gravity * dt;
                // Fallschirm: öffnet sich bei schnellem Fall und bremst sanft ab
                if (gear == GearId.Parachute && b.Vel.y < -ParachuteOpen) b.ChuteOpen = true;
                if (b.ChuteOpen && b.Vel.y < 0f)
                {
                    b.Vel.y = Mathf.MoveTowards(b.Vel.y, -ParachuteSink, 900f * dt);
                    b.Vel.x *= 1f - dt * 0.8f;
                }
                if (b.Vel.sqrMagnitude > 1400f * 1400f) b.Vel = b.Vel.normalized * 1400f;
                float dist = b.Vel.magnitude * dt;
                int steps = Mathf.Clamp(Mathf.CeilToInt(dist), 1, 60);
                Vector2 delta = b.Vel * dt / steps;
                for (int s = 0; s < steps; s++)
                {
                    Vector2 np = b.Pos + delta;
                    if (!t.CircleHits(np, R)) { b.Pos = np; continue; }

                    bool hitY = t.CircleHits(b.Pos + new Vector2(0f, delta.y), R);
                    bool hitX = t.CircleHits(b.Pos + new Vector2(delta.x, 0f), R);
                    if (hitY && delta.y < 0f)
                    {
                        hit = -b.Vel.y;
                        if (!hitX && Mathf.Abs(b.Vel.x) > 60f)
                        {
                            b.Pos.x += delta.x;
                            b.Vel.y = 0f;
                            b.Vel.x *= 0.85f;
                            break;
                        }
                        b.Vel = Vector2.zero;
                        b.Grounded = true;
                        break;
                    }
                    if (hitY) b.Vel.y = -b.Vel.y * 0.2f;
                    if (hitX) b.Vel.x = -b.Vel.x * 0.3f;
                    if (!hitX) b.Pos.x += delta.x;
                    else if (!hitY) b.Pos.y += delta.y;
                    break;
                }
            }

            // Keine seitlichen Wände: wer über den Rand fliegt, landet in der Säure
            if (b.Pos.y > Defs.MapH + 300f) { b.Pos.y = Defs.MapH + 300f; if (b.Vel.y > 0f) b.Vel.y = 0f; }
            return hit;
        }

        static readonly Vector2[] UnstickDirs =
        {
            new Vector2(0f, 1f), new Vector2(-1f, 0f), new Vector2(1f, 0f),
            new Vector2(-0.7f, 0.7f), new Vector2(0.7f, 0.7f), new Vector2(0f, -1f),
            new Vector2(-0.7f, -0.7f), new Vector2(0.7f, -0.7f),
        };

        /// <summary>
        /// Steckt eine Figur im Gelände (z. B. nach einem Träger, Explosionsschub oder an einer Decke),
        /// wird sie zur nächsten freien Stelle geschoben – bevorzugt ein kleines Stück nach oben, sonst
        /// zur Seite oder nach unten. false = komplett eingeschlossen (der Host schneidet dann frei).
        /// </summary>
        public static bool Unstick(ScrapTerrain t, BotState b)
        {
            if (!t.CircleHits(b.Pos, R)) return true;
            for (int d = 1; d <= 14; d++)
            {
                // nach oben nur kleine Schritte (Stufen/Schrägen), größere Distanzen eher seitlich/unten
                for (int k = 0; k < UnstickDirs.Length; k++)
                {
                    if (k == 0 && d > 8) continue;
                    Vector2 np = b.Pos + UnstickDirs[k] * d;
                    if (!t.CircleHits(np, R)) { b.Pos = np; return true; }
                }
            }
            return false;
        }

        static void Walk(ScrapTerrain t, BotState b, int dir, float dist)
        {
            float remaining = dist;
            while (remaining > 0.001f)
            {
                float stepX = Mathf.Min(1f, remaining) * dir;
                remaining -= Mathf.Abs(stepX);
                Vector2 basePos = b.Pos + new Vector2(stepX, 0f);
                bool ok = false;
                Vector2 np = basePos;
                for (int up = 0; up <= 4; up++)   // max. 4 px Stufe pro Pixel – steile Wände sind nicht begehbar
                {
                    np = basePos + new Vector2(0f, up);
                    if (!t.CircleHits(np, R)) { ok = true; break; }
                }
                if (!ok) return;

                int down = 0;
                while (down < 6 && !t.CircleHits(np + new Vector2(0f, -1f), R)) { np.y -= 1f; down++; }
                b.Pos = np;

                if (!t.CircleHits(np + new Vector2(0f, -1.5f), R))
                {
                    b.Grounded = false;
                    b.Vel = new Vector2(dir * 40f, 0f);
                    return;
                }
            }
        }

        /// <summary>Sprung; kurz danach noch einmal = Rückwärtssalto (deutlich höher, leicht nach hinten).</summary>
        public static void Jump(BotState a, GearId gear, float now, ref bool canFlip, ref float lastJumpAt)
        {
            float jm = Defs.JumpMul(gear);
            if (a.Grounded)
            {
                a.Vel = new Vector2(a.Facing * Defs.JumpVX, Defs.JumpVY * jm);
                a.Pos.y += 1f;
                a.Grounded = false;
                lastJumpAt = now;
                canFlip = true;
            }
            else if (canFlip && now - lastJumpAt < 0.4f)
            {
                a.Vel = new Vector2(-a.Facing * Defs.FlipVX, Defs.FlipVY * jm);
                canFlip = false;
            }
        }

        /// <summary>Jetpack-Schub (die normale Physik läuft danach zusätzlich).</summary>
        public static void Jet(BotState a, float dt, bool thrust, int move)
        {
            if (thrust && a.Grounded)
            {
                a.Grounded = false;
                a.Pos.y += 1f;
            }
            if (a.Grounded) return;
            if (thrust) a.Vel.y += 1150f * dt;
            a.Vel.x += move * 520f * dt;
            a.Vel.x = Mathf.Clamp(a.Vel.x * (move == 0 ? 1f - dt * 1.5f : 1f), -220f, 220f);
            a.Vel.y = Mathf.Clamp(a.Vel.y, -420f, 240f);
            if (move != 0) a.Facing = (sbyte)move;
        }
    }
}
