using System;
using System.Collections.Generic;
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
        public bool crates = true;    // kann in Versorgungskisten auftauchen (auch wenn Start-Munition 0 ist)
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
        // --- Zusatz-Effekte (optional, auch per Mod-JSON nutzbar) ---
        public string group = "";              // Gruppe in der Waffenleiste: Schießen, Werfen, Spezial, Bewegen, Bauen & Heilen (leer = Eigene Waffen)
        public string desc = "";               // Beschreibung (leer = automatisch)
        public bool crates = true;             // kann in Versorgungskisten auftauchen
        public int count = 1;                  // so viele Geschosse pro Schuss (gefächert)
        public float spread = 6f;              // Fächer-Winkel zwischen den Geschossen (°)
        public int bounces;                    // Granate: explodiert spätestens nach so vielen Aufprallern (0 = nur Zünder)
        public float splitTime;                // zerplatzt nach x s im Flug in die Splitter (0 = aus)
        public float knock = 1f;               // Wegschleuder-Faktor der Explosion (negativ = heranziehen)
        public bool carve = true;              // Explosion zerstört Gelände
        public bool heal;                      // heilt statt Schaden (damage = Heilung)
        public float drill;                    // bohrt sich so viele px durchs Gelände, bevor es explodiert
        public bool teleport;                  // Schütze wird an den Einschlagort gebeamt
        public bool girder;                    // baut am Einschlagort einen Stahlträger
        public bool quake;                     // Einschlag lässt Figuren im weiten Umkreis hüpfen
        public int fire;                       // so viele Flammen kriechen nach dem Einschlag über den Boden und brennen ihn leicht weg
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

        public static CustomWeapon ClusterGrenade()
        {
            return new CustomWeapon
            {
                name = "Splittergranate",
                shortName = "Splitter",
                behavior = "Granate",
                ammo = 2,
                damage = 30f,
                radius = 24,
                speed = 650f,
                fuse = 3f,
                bounce = 0.4f,
                clusters = 6,
                clusterDamage = 16f,
                color = "#4A7A3A",
                icon = new[]
                {
                    "............",
                    ".....gg.....",
                    "....g..gy...",
                    "....dddd.y..",
                    "...xxxxxx...",
                    "..xkxxkxxx..",
                    "..xxxxxxxx..",
                    "..xxkxxkxx..",
                    "..xxxxxxxx..",
                    "...xxkxxx...",
                    "....xxxx....",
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
            if (group == null) group = "";
            if (desc == null) desc = "";
            if (desc.Length > 160) desc = desc.Substring(0, 160);
            count = Mathf.Clamp(count, 1, 8);
            spread = Mathf.Clamp(spread, 0f, 45f);
            bounces = Mathf.Clamp(bounces, 0, 30);
            splitTime = Mathf.Clamp(splitTime, 0f, 10f);
            knock = Mathf.Clamp(knock, -5f, 5f);
            drill = Mathf.Clamp(drill, 0f, 2000f);
            fire = Mathf.Clamp(fire, 0, 24);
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
        public string size = "Mittel";    // Winzig, Klein, Mittel, Groß, Riesig
        public string style = "Zufall";   // Zufall, Hügel, Inseln, Höhle, Canyon
        public string theme = "Zufall";   // Welt/Optik: Zufall, Schrottplatz, Rostwüste, Eisfabrik, Dschungelruine, Gießerei, Neonstadt
        public float hills = 1f;          // Hügeligkeit
        public float height = 1f;         // Grundhöhe des Geländes
        public float caves = 1f;          // Anzahl Höhlen
        public float wrecks = 1f;         // Anzahl Autowracks
        public float girders = 1f;        // Anzahl Stahlträger-Brücken
        public float towers = 1f;         // Anzahl Türme (Canyon) / Tropfsteine (Höhle)
        public float barrels = 1f;        // Explosionsfässer, die schon auf der Karte liegen (0 = keine)
        public int acidStart = 50;        // Säurepegel zu Beginn (px)
        public int acidRise = 30;         // Anstieg pro Runde im Sudden Death (px)
        public string customName = "";    // eigene Karte aus dem Karten-Editor (leer = Zufallskarte)
        public string customData = "";    // kodierte Karte („CLM1;…“) – wird mit dem Regelwerk an alle verteilt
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
        public float crateChance = 0.45f;  // Chance pro Zug, dass eine Versorgungs-/Erste-Hilfe-Kiste fällt
        public int crateHeal = 30;         // HP aus einer Erste-Hilfe-Kiste
        public MapMod map = new MapMod();
        public WeaponMod[] weapons = new WeaponMod[0];
        public GearMod[] gears = new GearMod[0];
        public CustomWeapon[] custom = new CustomWeapon[0];   // eigene Waffen (max. 8)
        public WeaponMod[] extras = new WeaponMod[0];         // Arsenal-Waffen: Munition, Kisten und Werte (id = Name)

        public static readonly string[] Sizes = { "Winzig", "Klein", "Mittel", "Groß", "Riesig" };

        public static ModConfig Default()
        {
            var c = new ModConfig();
            c.weapons = DefaultWeapons();
            c.gears = new GearMod[Defs.Gears.Length];
            for (int i = 0; i < c.gears.Length; i++)
                c.gears[i] = new GearMod { id = Defs.Gears[i].Id.ToString(), name = Defs.Gears[i].Name, allowed = true };
            c.custom = new[] { CustomWeapon.GuidedMissile(), CustomWeapon.ClusterGrenade() };
            foreach (var cw in c.custom) cw.Sanitize();
            c.extras = DefaultExtras();
            return c;
        }

        static WeaponMod[] DefaultExtras()
        {
            var ex = Defs.Extras;
            var a = new WeaponMod[ex.Length];
            for (int i = 0; i < ex.Length; i++)
            {
                var e = ex[i];
                a[i] = new WeaponMod
                {
                    id = e.name, name = e.name,
                    ammo = Array.IndexOf(ExtraWeapons.StartOn, e.name) >= 0 ? 1 : 0,
                    damage = e.damage, radius = e.radius, speed = e.speed, fuse = e.fuse, crates = true
                };
            }
            return a;
        }

        public static readonly string[] Presets = { "Standard", "Klassisch", "Chaos", "Kistenjagd" };

        /// <summary>Waffen-Preset anwenden: welche Waffen zu Beginn Munition haben. In Kisten bleiben alle.</summary>
        public void ApplyPreset(string preset)
        {
            var dw = DefaultWeapons();
            var de = DefaultExtras();
            for (int i = 0; i < weapons.Length && i < dw.Length; i++)
            {
                int std = dw[i].ammo;
                int a = std;
                switch (preset)
                {
                    case "Klassisch": a = i <= (int)WeaponId.Blower ? std : 0; break;
                    case "Chaos": a = std < 0 ? -1 : Mathf.Max(2, std); break;
                    case "Kistenjagd":
                        a = (WeaponId)i == WeaponId.Rivet ? -1 : (WeaponId)i == WeaponId.Jetpack || (WeaponId)i == WeaponId.Girder ? 1 : 0;
                        break;
                }
                weapons[i].ammo = a;
                weapons[i].crates = true;
            }
            for (int i = 0; i < extras.Length && i < de.Length; i++)
            {
                int a = de[i].ammo;
                if (preset == "Klassisch" || preset == "Kistenjagd") a = 0;
                else if (preset == "Chaos") a = Mathf.Max(1, Defs.Extras[i].ammo);
                extras[i].ammo = a;
                extras[i].crates = true;
            }
            crateChance = preset == "Kistenjagd" ? 0.9f : preset == "Chaos" ? 0.6f : 0.45f;
            modName = preset;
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
                    case WeaponId.Shotgun: m.damage = 13; m.radius = 7; m.speed = 420; break;
                    case WeaponId.Tesla: m.damage = 22; m.radius = 300; break;
                    case WeaponId.Hammer: m.damage = 22; m.radius = 28; m.speed = 340; break;
                    case WeaponId.ScrapRain: m.damage = 28; m.radius = 24; m.speed = 220; break;
                    case WeaponId.Girder: m.radius = 72; break;
                    case WeaponId.Jetpack: m.fuse = 4; break;
                    case WeaponId.Torch: m.damage = 20; m.radius = 11; m.speed = 48; m.fuse = 4f; break;
                    case WeaponId.Repair: m.damage = 35; break;
                    case WeaponId.Grapple: m.radius = 340; m.speed = 420; break;            // Reichweite, Zuggeschwindigkeit
                    case WeaponId.Drill: m.damage = 25; m.radius = 10; m.speed = 70; m.fuse = 2f; break;
                    case WeaponId.Teleport: m.radius = 0; break;
                    case WeaponId.Blower: m.damage = 4; m.radius = 150; m.speed = 400; break;  // Reichweite, Stoßkraft
                    case WeaponId.Bouncer: m.damage = 40; m.radius = 30; m.speed = 700; m.fuse = 6f; break;
                    case WeaponId.Vortex: m.damage = 35; m.radius = 26; m.speed = 600; m.fuse = 3f; break;
                    case WeaponId.Swapper: m.speed = 700; break;                               // Reichweite
                    case WeaponId.Quake: m.damage = 10; m.speed = 280; break;                  // Schaden, Hüpfkraft
                    case WeaponId.SelfDestruct: m.damage = 70; m.radius = 58; break;
                    case WeaponId.Walker: m.damage = 55; m.radius = 38; m.speed = 75; m.fuse = 7f; break;  // Laufgeschwindigkeit, Laufzeit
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
            if (Themes.NameIndex(map.theme) < 0) map.theme = "Zufall";
            map.hills = Mathf.Clamp(map.hills, 0f, 3f);
            map.height = Mathf.Clamp(map.height, 0.3f, 1.8f);
            map.caves = Mathf.Clamp(map.caves, 0f, 5f);
            map.wrecks = Mathf.Clamp(map.wrecks, 0f, 5f);
            map.girders = Mathf.Clamp(map.girders, 0f, 5f);
            map.towers = Mathf.Clamp(map.towers, 0f, 5f);
            map.barrels = Mathf.Clamp(map.barrels, 0f, 5f);
            crateChance = Mathf.Clamp01(crateChance);
            crateHeal = Mathf.Clamp(crateHeal, 1, 200);
            map.acidStart = Mathf.Clamp(map.acidStart, 10, 400);
            if (map.customName == null) map.customName = "";
            if (map.customData == null || map.customData.Length > 400000 || (map.customData.Length > 0 && !map.customData.StartsWith("CLM1;")))
                { map.customData = ""; map.customName = ""; }
            if (map.customData.Length == 0) map.customName = "";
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

            // Arsenal-Waffen nach Name zuordnen, fehlende mit Standardwerten ergänzen
            var defE = DefaultExtras();
            var fixedE = new WeaponMod[defE.Length];
            for (int i = 0; i < defE.Length; i++)
            {
                WeaponMod found = null;
                if (extras != null) foreach (var e in extras) if (e != null && e.id == defE[i].id) { found = e; break; }
                var m = found ?? defE[i];
                m.id = defE[i].id;
                m.name = defE[i].name;
                m.ammo = Mathf.Clamp(m.ammo, -1, 99);
                m.damage = Mathf.Clamp(m.damage, 0f, 500f);
                m.radius = Mathf.Clamp(m.radius, 0, 200);
                m.speed = Mathf.Clamp(m.speed, 50f, 3000f);
                m.fuse = Mathf.Clamp(m.fuse, 0.1f, 30f);
                fixedE[i] = m;
            }
            extras = fixedE;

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

        public int MapW { get { int w, h; return CustomMap.PeekSize(map.customData, out w, out h) ? w / CustomMap.Cell * CustomMap.Cell : new[] { 1100, 1600, 2400, 3200, 4400 }[Mathf.Max(0, SizeIndex(map.size))]; } }
        public int MapH { get { int w, h; return CustomMap.PeekSize(map.customData, out w, out h) ? h / CustomMap.Cell * CustomMap.Cell : new[] { 640, 760, 1000, 1200, 1400 }[Mathf.Max(0, SizeIndex(map.size))]; } }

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

    /// <summary>Allgemeine Regeln – eigener JSON-Abschnitt.</summary>
    [Serializable]
    public class RulesMod
    {
        public string modName = "Standard";
        public int figuresPerTeam = 2;
        public int turnTime = 30;
        public int suddenDeathRound = 6;
        public float retreatTime = 4f;
        public float gravity = 600f;
        public float wind = 1f;
        public float walkSpeed = 62f;
        public float jump = 1f;
        public float fallDamage = 1f;
        public float damage = 1f;
        public float knockback = 1f;
        public int startHp = 100;
        public float crateChance = 0.45f;  // Chance pro Zug, dass eine Versorgungs-/Erste-Hilfe-Kiste fällt
        public int crateHeal = 30;         // HP aus einer Erste-Hilfe-Kiste
    }

    [Serializable]
    public class GearList
    {
        public GearMod[] gears = new GearMod[0];
    }

    /// <summary>
    /// Mods in einzelnen JSON-Abschnitten: Regeln, Karte, je eine eingebaute Waffe,
    /// Ausrüstung und je eine eigene Waffe. Jeder Abschnitt wird für sich bearbeitet und übernommen.
    /// </summary>
    public static class ModSections
    {
        public enum Kind { Rules, Map, Weapon, Gear, Custom, Extra }

        public struct Section
        {
            public Kind Kind;
            public int Index;
            public string Label;
        }

        public static List<Section> List(ModConfig c)
        {
            var l = new List<Section>
            {
                new Section { Kind = Kind.Rules, Label = "Regeln" },
                new Section { Kind = Kind.Map, Label = "Karte" },
                new Section { Kind = Kind.Gear, Label = "Ausrüstung" },
            };
            for (int i = 0; i < c.weapons.Length; i++)
                l.Add(new Section { Kind = Kind.Weapon, Index = i, Label = "Waffe: " + c.weapons[i].name });
            for (int i = 0; i < c.extras.Length; i++)
                l.Add(new Section { Kind = Kind.Extra, Index = i, Label = "Arsenal: " + c.extras[i].name });
            for (int i = 0; i < c.custom.Length; i++)
                l.Add(new Section { Kind = Kind.Custom, Index = i, Label = "Eigene: " + c.custom[i].name });
            if (c.custom.Length < 8)
                l.Add(new Section { Kind = Kind.Custom, Index = -1, Label = "+ Neue eigene Waffe" });
            return l;
        }

        public static bool Same(Section a, Section b) => a.Kind == b.Kind && a.Index == b.Index;

        public static string Get(ModConfig c, Section s)
        {
            switch (s.Kind)
            {
                case Kind.Rules:
                    var r = new RulesMod();
                    JsonUtility.FromJsonOverwrite(c.ToJson(false), r);
                    return JsonUtility.ToJson(r, true);
                case Kind.Map:
                {
                    // die (lange) Karten-Kodierung nicht im JSON-Editor zeigen
                    var mc = JsonUtility.FromJson<MapMod>(JsonUtility.ToJson(c.map));
                    mc.customData = string.IsNullOrEmpty(c.map.customData) ? "" : "(eigene Karte – im Karten-Editor bearbeiten)";
                    return JsonUtility.ToJson(mc, true);
                }
                case Kind.Gear: return JsonUtility.ToJson(new GearList { gears = c.gears }, true);
                case Kind.Weapon:
                    return s.Index >= 0 && s.Index < c.weapons.Length ? JsonUtility.ToJson(c.weapons[s.Index], true) : "";
                case Kind.Extra:
                    return s.Index >= 0 && s.Index < c.extras.Length ? JsonUtility.ToJson(c.extras[s.Index], true) : "";
                case Kind.Custom:
                    if (s.Index < 0) { var b = CustomWeapon.Blank(); b.Sanitize(); return JsonUtility.ToJson(b, true); }
                    return s.Index < c.custom.Length ? JsonUtility.ToJson(c.custom[s.Index], true) : "";
            }
            return "";
        }

        static void Check(string json)
        {
            string t = (json ?? "").Trim();
            if (!t.StartsWith("{") || !t.EndsWith("}")) throw new Exception("JSON muss mit { beginnen und mit } enden.");
        }

        /// <summary>Wendet einen Abschnitt an und gibt das neue, geprüfte Regelwerk zurück.</summary>
        public static ModConfig Apply(ModConfig cur, Section s, string json)
        {
            Check(json);
            if (s.Kind == Kind.Custom && s.Index < 0) return AddCustom(cur, json);
            var c = cur.Clone();
            switch (s.Kind)
            {
                case Kind.Rules:
                {
                    var r = new RulesMod();
                    JsonUtility.FromJsonOverwrite(c.ToJson(false), r);
                    JsonUtility.FromJsonOverwrite(json, r);
                    JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(r), c);
                    break;
                }
                case Kind.Map:
                {
                    var m = JsonUtility.FromJson<MapMod>(JsonUtility.ToJson(c.map));
                    string keep = c.map.customData;
                    JsonUtility.FromJsonOverwrite(json, m);
                    if (m.customData == null || !m.customData.StartsWith("CLM1;")) m.customData = string.IsNullOrEmpty(m.customName) ? "" : keep;
                    c.map = m;
                    break;
                }
                case Kind.Gear:
                {
                    var g = new GearList { gears = c.gears };
                    JsonUtility.FromJsonOverwrite(json, g);
                    c.gears = g.gears;
                    break;
                }
                case Kind.Weapon:
                {
                    var old = c.weapons[s.Index];
                    var w = JsonUtility.FromJson<WeaponMod>(JsonUtility.ToJson(old));
                    JsonUtility.FromJsonOverwrite(json, w);
                    w.id = old.id;   // eingebaute Waffe bleibt dieselbe
                    c.weapons[s.Index] = w;
                    break;
                }
                case Kind.Extra:
                {
                    var old = c.extras[s.Index];
                    var w = JsonUtility.FromJson<WeaponMod>(JsonUtility.ToJson(old));
                    JsonUtility.FromJsonOverwrite(json, w);
                    w.id = old.id;
                    c.extras[s.Index] = w;
                    break;
                }
                case Kind.Custom:
                {
                    var w = JsonUtility.FromJson<CustomWeapon>(json);
                    if (w == null) throw new Exception("Keine Waffe im JSON gefunden.");
                    c.custom[s.Index] = w;
                    break;
                }
            }
            c.Sanitize();
            return c;
        }

        /// <summary>Setzt einen Abschnitt auf den Standard zurück.</summary>
        public static ModConfig Reset(ModConfig cur, Section s)
        {
            var d = ModConfig.Default();
            var c = cur.Clone();
            switch (s.Kind)
            {
                case Kind.Rules: JsonUtility.FromJsonOverwrite(Get(d, s), c); break;
                case Kind.Map: c.map = d.map; break;
                case Kind.Gear: c.gears = d.gears; break;
                case Kind.Weapon: c.weapons[s.Index] = d.weapons[s.Index]; break;
                case Kind.Extra: if (s.Index < d.extras.Length) c.extras[s.Index] = d.extras[s.Index]; break;
                case Kind.Custom: break;
            }
            c.Sanitize();
            return c;
        }

        /// <summary>Fügt eine eigene Waffe aus JSON hinzu (max. 8).</summary>
        public static ModConfig AddCustom(ModConfig cur, string json)
        {
            Check(json);
            var w = JsonUtility.FromJson<CustomWeapon>(json);
            if (w == null) throw new Exception("Keine Waffe im JSON gefunden.");
            if (cur.custom.Length >= 8) throw new Exception("Maximal 8 eigene Waffen.");
            var c = cur.Clone();
            var l = new List<CustomWeapon>(c.custom) { w };
            c.custom = l.ToArray();
            c.Sanitize();
            return c;
        }

        public static ModConfig RemoveCustom(ModConfig cur, int idx)
        {
            var c = cur.Clone();
            var l = new List<CustomWeapon>(c.custom);
            if (idx >= 0 && idx < l.Count) l.RemoveAt(idx);
            c.custom = l.ToArray();
            c.Sanitize();
            return c;
        }
    }
}
