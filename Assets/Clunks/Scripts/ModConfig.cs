using System;
using UnityEngine;

namespace Clunks
{
    /// <summary>Werte einer Waffe – alles, was man per Mod-JSON ändern kann.</summary>
    [Serializable]
    public class WeaponMod
    {
        public string id = "";        // interner Name (Rivet, Grenade, …) – bitte nicht ändern
        public string name = "";      // nur zur Info
        public int ammo;              // -1 = unbegrenzt, 0 = deaktiviert
        public float damage;          // Schaden (Repair: Heilung, Shotgun: pro Kugel)
        public int radius;            // Explosionsradius in px (Girder: Länge, Tesla: Reichweite, Hammer: Reichweite)
        public float speed;           // max. Abschuss-Geschwindigkeit (Shotgun: Reichweite, Hammer: Rückstoß)
        public float fuse;            // Zünder/Dauer in s (Granate, Jetpack-Treibstoff, Brenner)
    }

    [Serializable]
    public class GearMod
    {
        public string id = "";
        public string name = "";
        public bool allowed = true;
    }

    /// <summary>
    /// Eine selbst gebaute Waffe (Mod-Werkstatt). Verhalten + Werte + 12×12-Pixel-Design.
    /// Icon-Zeichen: . leer, k schwarz, d dunkelgrau, g grau, w weiß, r rot, o orange, y gelb,
    /// G grün, b blau, c cyan, p lila, n braun, x = eigene Farbe (color).
    /// </summary>
    [Serializable]
    public class CustomWeapon
    {
        public string name = "Neue Waffe";
        public string shortName = "Neu";
        public string behavior = "Geschoss";   // Geschoss, Granate, Rakete, Zielsuchend, Mine, Strahl
        public int ammo = 2;                   // -1 = unbegrenzt
        public float damage = 40f;
        public int radius = 28;                // Explosionsradius (px)
        public float speed = 700f;             // max. Abschussgeschwindigkeit (Strahl: Reichweite)
        public float fuse = 3f;                // Granate/Mine: Zünder in s
        public float gravity = 1f;             // Faktor auf die Schwerkraft
        public float wind = 1f;                // wie stark der Wind wirkt
        public float bounce = 0.45f;           // Granate: Abprall
        public int clusters;                   // Splitter beim Explodieren (0 = keine)
        public float clusterDamage = 15f;
        public float turnRate = 200f;          // Rakete: Lenkgeschwindigkeit (°/s)
        public float fuel = 4f;                // Rakete: wie lange lenkbar (s)
        public bool endsTurn = true;
        public string color = "#E04030";       // Farbe für das Zeichen x
        public string[] icon = new string[0];  // 12 Zeilen à 12 Zeichen

        public static readonly string[] Behaviors = { "Geschoss", "Granate", "Rakete", "Zielsuchend", "Mine", "Strahl" };

        public static CustomWeapon GuidedMissile()
        {
            return new CustomWeapon
            {
                name = "Lenkrakete",
                shortName = "Rakete",
                behavior = "Rakete",
                ammo = 2,
                damage = 48f,
                radius = 30,
                speed = 420f,
                gravity = 0.15f,
                wind = 0.2f,
                turnRate = 210f,
                fuel = 5f,
                color = "#D8D8E0",
                icon = new[]
                {
                    "............",
                    "............",
                    "..r.........",
                    ".rrxxxxxxk..",
                    "oyrxxxxxxxxk",
                    "oyrxxxxxxxxk",
                    ".rrxxxxxxk..",
                    "..r.........",
                    "............",
                    "............",
                    "............",
                    "............",
                }
            };
        }

        public static CustomWeapon Blank()
        {
            var c = new CustomWeapon();
            c.icon = new string[12];
            for (int i = 0; i < 12; i++) c.icon[i] = "............";
            c.icon[5] = "...xxxxxx...";
            c.icon[6] = "...xxxxxx...";
            return c;
        }

        public void Sanitize()
        {
            if (string.IsNullOrEmpty(name)) name = "Waffe";
            if (name.Length > 24) name = name.Substring(0, 24);
            if (string.IsNullOrEmpty(shortName)) shortName = name;
            if (shortName.Length > 8) shortName = shortName.Substring(0, 8);
            if (Array.IndexOf(Behaviors, behavior) < 0) behavior = "Geschoss";
            ammo = Mathf.Clamp(ammo, -1, 99);
            damage = Mathf.Clamp(damage, 0f, 500f);
            radius = Mathf.Clamp(radius, 0, 200);
            speed = Mathf.Clamp(speed, 50f, 3000f);
            fuse = Mathf.Clamp(fuse, 0.1f, 30f);
            gravity = Mathf.Clamp(gravity, -2f, 5f);
            wind = Mathf.Clamp(wind, 0f, 5f);
            bounce = Mathf.Clamp(bounce, 0f, 1f);
            clusters = Mathf.Clamp(clusters, 0, 12);
            clusterDamage = Mathf.Clamp(clusterDamage, 0f, 200f);
            turnRate = Mathf.Clamp(turnRate, 10f, 720f);
            fuel = Mathf.Clamp(fuel, 0.5f, 20f);
            Color col;
            if (!ColorUtility.TryParseHtmlString(color, out col)) color = "#E04030";
            var rows = new string[12];
            for (int i = 0; i < 12; i++)
            {
                string r = icon != null && i < icon.Length && icon[i] != null ? icon[i] : "";
                r = r.Length > 12 ? r.Substring(0, 12) : r.PadRight(12, '.');
                rows[i] = r;
            }
            icon = rows;
        }

        public Color XColor()
        {
            Color col;
            return ColorUtility.TryParseHtmlString(color, out col) ? col : Color.red;
        }

        public CustomWeapon Clone() => JsonUtility.FromJson<CustomWeapon>(JsonUtility.ToJson(this));
    }

    /// <summary>Einstellungen für den Kartengenerator.</summary>
    [Serializable]
    public class MapMod
    {
        public string size = "Mittel";    // Klein, Mittel, Groß, Riesig
        public string style = "Zufall";   // Zufall, Hügel, Inseln, Höhle, Canyon
        public float hills = 1f;          // Hügeligkeit
        public float height = 1f;         // Grundhöhe des Geländes
        public float caves = 1f;          // Anzahl Höhlen
        public float wrecks = 1f;         // Anzahl Autowracks
        public float girders = 1f;        // Anzahl Stahlträger-Brücken
        public float towers = 1f;         // Anzahl Türme (Canyon) / Tropfsteine (Höhle)
        public int acidStart = 50;        // Säurepegel zu Beginn (px)
        public int acidRise = 30;         // Anstieg pro Runde im Sudden Death (px)
    }

    /// <summary>
    /// Komplettes Regelwerk („Mod“). Wird als JSON in der Lobby bearbeitet/eingefügt und an alle
    /// Mitspieler übertragen – keine Dateien nötig.
    /// </summary>
    [Serializable]
    public class ModConfig
    {
        public string modName = "Standard";
        public int figuresPerTeam = 2;
        public int turnTime = 30;
        public int suddenDeathRound = 6;   // nach dieser Runde steigt die Säure (0 = aus)
        public float retreatTime = 4f;
        public float gravity = 600f;
        public float wind = 1f;            // Windstärke-Faktor
        public float walkSpeed = 62f;
        public float jump = 1f;            // Sprungkraft-Faktor
        public float fallDamage = 1f;
        public float damage = 1f;          // globaler Schadensfaktor
        public float knockback = 1f;       // globaler Rückstoß-Faktor
        public int startHp = 100;
        public MapMod map = new MapMod();
        public WeaponMod[] weapons = new WeaponMod[0];
        public GearMod[] gears = new GearMod[0];
        public CustomWeapon[] custom = new CustomWeapon[0];   // eigene Waffen (max. 8)

        public static readonly string[] Sizes = { "Klein", "Mittel", "Groß", "Riesig" };

        public static ModConfig Default()
        {
            var c = new ModConfig();
            c.weapons = DefaultWeapons();
            c.gears = new GearMod[Defs.Gears.Length];
            for (int i = 0; i < c.gears.Length; i++)
                c.gears[i] = new GearMod { id = Defs.Gears[i].Id.ToString(), name = Defs.Gears[i].Name, allowed = true };
            c.custom = new[] { CustomWeapon.GuidedMissile() };
            c.custom[0].Sanitize();
            return c;
        }

        static WeaponMod[] DefaultWeapons()
        {
            var a = new WeaponMod[Defs.Weapons.Length];
            for (int i = 0; i < a.Length; i++)
            {
                var d = Defs.Weapons[i];
                var m = new WeaponMod { id = d.Id.ToString(), name = d.Name, ammo = d.Ammo };
                switch (d.Id)
                {
                    case WeaponId.Rivet: m.damage = 45; m.radius = 26; m.speed = 950; break;
                    case WeaponId.Grenade: m.damage = 50; m.radius = 36; m.speed = 650; m.fuse = 3; break;
                    case WeaponId.MagnetBomb: m.damage = 42; m.radius = 28; m.speed = 650; break;
                    case WeaponId.Mine: m.damage = 40; m.radius = 30; m.speed = 420; m.fuse = 1; break;
                    case WeaponId.Barrel: m.damage = 55; m.radius = 46; m.speed = 380; break;
                    case WeaponId.Shotgun: m.damage = 9; m.radius = 7; m.speed = 420; break;
                    case WeaponId.Tesla: m.damage = 22; m.radius = 300; break;
                    case WeaponId.Hammer: m.damage = 22; m.radius = 28; m.speed = 430; break;
                    case WeaponId.ScrapRain: m.damage = 28; m.radius = 24; m.speed = 220; break;
                    case WeaponId.Girder: m.radius = 72; break;
                    case WeaponId.Jetpack: m.fuse = 4; break;
                    case WeaponId.Torch: m.damage = 12; m.radius = 11; m.speed = 48; m.fuse = 2.5f; break;
                    case WeaponId.Repair: m.damage = 35; break;
                }
                a[i] = m;
            }
            return a;
        }

        /// <summary>Werte begrenzen und fehlende Einträge ergänzen – schützt vor kaputtem JSON.</summary>
        public void Sanitize()
        {
            figuresPerTeam = Mathf.Clamp(figuresPerTeam, 1, 6);
            turnTime = Mathf.Clamp(turnTime, 10, 120);
            suddenDeathRound = Mathf.Clamp(suddenDeathRound, 0, 99);
            retreatTime = Mathf.Clamp(retreatTime, 0f, 15f);
            gravity = Mathf.Clamp(gravity, 100f, 2000f);
            wind = Mathf.Clamp(wind, 0f, 5f);
            walkSpeed = Mathf.Clamp(walkSpeed, 10f, 300f);
            jump = Mathf.Clamp(jump, 0.3f, 3f);
            fallDamage = Mathf.Clamp(fallDamage, 0f, 5f);
            damage = Mathf.Clamp(damage, 0f, 10f);
            knockback = Mathf.Clamp(knockback, 0f, 5f);
            startHp = Mathf.Clamp(startHp, 1, 1000);
            if (string.IsNullOrEmpty(modName)) modName = "Mod";
            if (modName.Length > 40) modName = modName.Substring(0, 40);

            if (map == null) map = new MapMod();
            if (SizeIndex(map.size) < 0) map.size = "Mittel";
            if (StyleIndex(map.style) < 0) map.style = "Zufall";
            map.hills = Mathf.Clamp(map.hills, 0f, 3f);
            map.height = Mathf.Clamp(map.height, 0.3f, 1.8f);
            map.caves = Mathf.Clamp(map.caves, 0f, 5f);
            map.wrecks = Mathf.Clamp(map.wrecks, 0f, 5f);
            map.girders = Mathf.Clamp(map.girders, 0f, 5f);
            map.towers = Mathf.Clamp(map.towers, 0f, 5f);
            map.acidStart = Mathf.Clamp(map.acidStart, 10, 400);
            map.acidRise = Mathf.Clamp(map.acidRise, 0, 200);

            // Waffen nach id sortieren, fehlende mit Standardwerten ergänzen
            var def = DefaultWeapons();
            var fixedW = new WeaponMod[def.Length];
            for (int i = 0; i < def.Length; i++)
            {
                WeaponMod found = null;
                if (weapons != null) foreach (var w in weapons) if (w != null && w.id == def[i].id) { found = w; break; }
                var m = found ?? def[i];
                m.id = def[i].id;
                m.name = def[i].name;
                m.ammo = Mathf.Clamp(m.ammo, -1, 99);
                m.damage = Mathf.Clamp(m.damage, 0f, 500f);
                m.radius = Mathf.Clamp(m.radius, 0, 400);
                m.speed = Mathf.Clamp(m.speed, 0f, 3000f);
                m.fuse = Mathf.Clamp(m.fuse, 0f, 30f);
                if (i == (int)WeaponId.Girder) m.radius = Mathf.Clamp(m.radius, 16, 200);
                fixedW[i] = m;
            }
            weapons = fixedW;

            var fixedG = new GearMod[Defs.Gears.Length];
            bool any = false;
            for (int i = 0; i < fixedG.Length; i++)
            {
                string id = Defs.Gears[i].Id.ToString();
                GearMod found = null;
                if (gears != null) foreach (var g in gears) if (g != null && g.id == id) { found = g; break; }
                fixedG[i] = found ?? new GearMod { id = id, allowed = true };
                fixedG[i].name = Defs.Gears[i].Name;
                any |= fixedG[i].allowed;
            }
            if (!any) fixedG[0].allowed = true;
            gears = fixedG;

            if (custom == null) custom = new CustomWeapon[0];
            if (custom.Length > 8) Array.Resize(ref custom, 8);
            int nonNull = 0;
            foreach (var cw in custom) if (cw != null) nonNull++;
            var fixedC = new CustomWeapon[nonNull];
            int ci = 0;
            foreach (var cw in custom) if (cw != null) { cw.Sanitize(); fixedC[ci++] = cw; }
            custom = fixedC;
        }

        public WeaponMod W(WeaponId id) => weapons[(int)id];
        public bool GearAllowed(int g) => g >= 0 && g < gears.Length && gears[g].allowed;

        public static int SizeIndex(string s) => Array.IndexOf(Sizes, s);
        public static int StyleIndex(string s) => Array.IndexOf(Defs.MapStyles, s);

        public int MapW => new[] { 1600, 2400, 3200, 4400 }[Mathf.Max(0, SizeIndex(map.size))];
        public int MapH => new[] { 760, 1000, 1200, 1400 }[Mathf.Max(0, SizeIndex(map.size))];

        public string ToJson(bool pretty) => JsonUtility.ToJson(this, pretty);

        public static ModConfig FromJson(string json)
        {
            var c = Default();
            JsonUtility.FromJsonOverwrite(json, c);
            c.Sanitize();
            return c;
        }

        public ModConfig Clone() => FromJson(ToJson(false));
    }
}
