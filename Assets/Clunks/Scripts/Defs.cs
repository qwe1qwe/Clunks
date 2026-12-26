using UnityEngine;

namespace Clunks
{
    public enum WeaponId : byte
    {
        Rivet = 0, Grenade = 1, MagnetBomb = 2, Mine = 3, Barrel = 4, Shotgun = 5, Tesla = 6,
        Hammer = 7, ScrapRain = 8, Girder = 9, Jetpack = 10, Torch = 11, Repair = 12,
        Grapple = 13, Drill = 14, Teleport = 15, Blower = 16,
        Bouncer = 17, Vortex = 18, Swapper = 19, Quake = 20, Walker = 21, SelfDestruct = 22
    }

    public enum GearId : byte { Armor = 0, Springs = 1, MagBoots = 2, Scavenger = 3, Turbo = 4, Reactive = 5, Floaters = 6, Engineer = 7, Parachute = 8, SelfRepair = 9, Vengeance = 10 }
    public enum Phase : byte { Turn = 0, Retreat = 1, Settle = 2, GameOver = 3 }

    public sealed class WeaponDef
    {
        public readonly WeaponId Id;
        public readonly string Name;
        public readonly string Short;
        public readonly string Desc;
        public readonly int Ammo;      // -1 = unbegrenzt
        public readonly bool Charged;  // Halten = Kraft aufladen
        public readonly bool Aimed;    // nutzt den Zielwinkel
        public readonly bool EndsTurn; // false = Werkzeug, danach darf man weiter agieren

        public WeaponDef(WeaponId id, string name, string shortName, string desc, int ammo, bool charged, bool aimed, bool endsTurn = true)
        {
            Id = id; Name = name; Short = shortName; Desc = desc; Ammo = ammo; Charged = charged; Aimed = aimed; EndsTurn = endsTurn;
        }

        public bool Limited => Ammo >= 0;
    }

    public sealed class GearDef
    {
        public readonly GearId Id;
        public readonly string Name;
        public readonly string Desc;
        public GearDef(GearId id, string name, string desc) { Id = id; Name = name; Desc = desc; }
    }

    /// <summary>Alle Spielkonstanten an einer Stelle – hier wird balanciert.</summary>
    public static class Defs
    {
        public const string GameName = "Clunks";
        public const ushort GamePort = 7777;
        public const int DiscoveryPort = 47777;

        public const float PPU = 16f;           // Terrain-Pixel pro Welteinheit
        // Diese Werte stammen aus dem aktiven Regelwerk (ModConfig) und werden bei Matchstart gesetzt
        public static int MapW = 2400, MapH = 1000;

        public const float BotRadius = 7f;
        public static float Gravity = 600f;      // px/s²
        public static float WalkSpeed = 62f;
        public static float JumpVX = 115f, JumpVY = 235f;
        public static float FlipVX = 70f, FlipVY = 345f; // Rückwärtssalto (Sprung doppelt drücken)
        public const float AimSpeed = 75f, AimMin = -85f, AimMax = 85f;
        public const float ChargeTime = 1.2f;
        public static float RetreatTime = 4f;
        public const float FallSafeSpeed = 390f;

        public static int AcidStart = 50;
        public static int AcidRisePerTurn = 22;
        public const int DefaultSuddenDeath = 10; // Zug, ab dem die Säure steigt (0 = aus)

        public static int GirderLen = 72;
        public const int GirderThick = 9;
        public const float GirderRange = 260f;
        public static float JetFuel = 4f;
        public static float TorchTime = 4f;
        public static float DrillTime = 2f;

        /// <summary>Aktives Regelwerk (Mod).</summary>
        static ModConfig cfg;
        public static ModConfig Cfg
        {
            get { return cfg ?? (cfg = ModConfig.Default()); } // lazy: Weapons/Gears müssen zuerst existieren
            set { cfg = value; }
        }

        /// <summary>Überträgt ein Regelwerk auf die globalen Spielwerte. Host und Clients rufen das bei Matchstart auf.</summary>
        public static void Apply(ModConfig c)
        {
            Cfg = c;
            customDefs = null;
            effExtras = null;
            MapW = c.MapW;
            MapH = c.MapH;
            Gravity = c.gravity;
            WalkSpeed = c.walkSpeed;
            float j = Mathf.Sqrt(c.gravity / 600f) * c.jump;
            JumpVX = 115f * c.jump; JumpVY = 235f * j;
            FlipVX = 70f * c.jump; FlipVY = 345f * j;
            RetreatTime = c.retreatTime;
            AcidStart = c.map.acidStart;
            AcidRisePerTurn = c.map.acidRise;
            GirderLen = c.W(WeaponId.Girder).radius;
            JetFuel = c.W(WeaponId.Jetpack).fuse;
            TorchTime = c.W(WeaponId.Torch).fuse;
            DrillTime = c.W(WeaponId.Drill).fuse;
        }

        public const int MaxTeams = 16;
        public const int SpectatorSlots = 16;   // zusätzliche Online-Plätze zum Zuschauen
        public const float TurnCountdown = 3f;    // Sekunden „3-2-1“ vor jedem Zug

        // Kisten (keine Waffen, nutzen aber die Geschoss-Liste)
        public const WeaponId CrateWeapon = (WeaponId)250;
        public const WeaponId CrateHealth = (WeaponId)251;
        public static bool IsCrate(WeaponId k) => k == CrateWeapon || k == CrateHealth;

        // Lobby-Punkte
        public const int PtsPerDamage = 1;        // pro HP Schaden an Gegnern
        public const int PtsPerKill = 30;         // pro zerstörter gegnerischer Figur
        public const int PtsWin = 100;            // Sieg
        public const int PtsPerSelfDamage = -1;   // pro HP Schaden am eigenen Team
        public const int PtsPerTeamKill = -30;    // pro eigener Figur, die man selbst erledigt
        public const int PtsPerSurvivor = 10;     // pro überlebender Figur
        public const int PtsPerCrate = 5;         // pro eingesammelter Kiste
        public const float SimHz = 60f;
        public const float SnapHz = 30f;

        /// <summary>Zu Zugbeginn ist keine Waffe in der Hand – verhindert versehentliches Schießen.</summary>
        public const WeaponId NoWeapon = (WeaponId)249;
        /// <summary>Kriechende Flamme („Feuerschlange“) – kein Waffen-Slot, nur ein Projektil-Typ.</summary>
        public const WeaponId Flame = (WeaponId)248;
        public static bool IsWeapon(WeaponId w) => (int)w < WeaponCount;
        static readonly WeaponDef NoneDef = new WeaponDef(NoWeapon, "Keine Waffe", "–",
            "Erst eine Waffe wählen: Rechtsklick, Tasten 1–9 oder Q/E.", -1, false, false, false);

        public static readonly WeaponDef[] Weapons =
        {
            new WeaponDef(WeaponId.Rivet, "Nietenkanone", "Niete",
                "Schneller Bolzen, explodiert bei Kontakt. Wind lenkt ihn ab.", -1, true, true),
            new WeaponDef(WeaponId.Grenade, "Schrottgranate", "Granate",
                "Springt über den Schrott und explodiert nach 3 Sekunden.", 3, true, true),
            new WeaponDef(WeaponId.MagnetBomb, "Magnetbombe", "Magnet",
                "Wird vom nächsten gegnerischen Bot angezogen.", 2, true, true),
            new WeaponDef(WeaponId.Mine, "Magnetmine", "Mine",
                "Haftet am Boden, nach 1,5 s scharf, zündet bei Annäherung. Bleibt liegen!", 2, true, true),
            new WeaponDef(WeaponId.Barrel, "Ölfass", "Fass",
                "Fass werfen. Explodiert heftig, sobald es getroffen wird – eine Falle. Zug geht weiter.", 1, true, true, false),
            new WeaponDef(WeaponId.Shotgun, "Funkenschrot", "Schrot",
                "5 glühende Kugeln, sofort, kurze Reichweite.", 2, false, true),
            new WeaponDef(WeaponId.Tesla, "Tesla-Spule", "Tesla",
                "Blitz springt auf bis zu 4 Bots über – auch auf eigene!", 1, false, false),
            new WeaponDef(WeaponId.Hammer, "Hydraulikhammer", "Hammer",
                "Nahkampf mit riesigem Rückstoß – ab in die Säure!", 2, false, false),
            new WeaponDef(WeaponId.ScrapRain, "Luftschlag", "Luftschlag",
                "Ziel mit Maus oder WASD, Leertaste = Richtung (von links/rechts), Shift = abwerfen.", 1, false, false),
            new WeaponDef(WeaponId.Girder, "Stahlträger", "Träger",
                "Träger setzen: Ziel per Maus/Tippen, W/S drehen, Shift baut. Zug geht weiter.", 3, false, false, false),
            new WeaponDef(WeaponId.Jetpack, "Raketenrucksack", "Jetpack",
                "Shift halten = Schub, A/D lenken, Leertaste = aus. Zug geht weiter.", 2, false, false, false),
            new WeaponDef(WeaponId.Torch, "Schneidbrenner", "Brenner",
                "Frisst sich 2,5 s in Zielrichtung durchs Gelände und verbrennt Figuren im Weg. Zug geht weiter.", 2, false, true, false),
            new WeaponDef(WeaponId.Repair, "Reparaturkit", "Repair",
                "Repariert 35 HP und beendet den Zug.", 1, false, false),
            new WeaponDef(WeaponId.Grapple, "Seilwinde", "Seil",
                "Haken ins Gelände schießen – die Winde zieht dich hin. Zug geht weiter.", 3, false, true, false),
            new WeaponDef(WeaponId.Drill, "Bohrer", "Bohrer",
                "Bohrt sich senkrecht nach unten durch alles – auch durch Figuren. Zug geht weiter.", 2, false, false, false),
            new WeaponDef(WeaponId.Teleport, "Teleporter", "Teleport",
                "Ziel wählen und hinbeamen – solange dort Platz ist. Zug geht weiter.", 1, false, false, false),
            new WeaponDef(WeaponId.Blower, "Druckluftgebläse", "Gebläse",
                "Bläst Figuren, Minen und Fässer kegelförmig weg – kaum Schaden, aber ab in die Säure!", 1, false, true),
            new WeaponDef(WeaponId.Bouncer, "Gummiflummi", "Flummi",
                "Hüpft wie verrückt herum und explodiert nach 6 Aufprallern – wo genau, weiß keiner.", 2, true, true),
            new WeaponDef(WeaponId.Vortex, "Sogbombe", "Sog",
                "Saugt nach 3 s alle Figuren in der Nähe zu sich heran – und dann knallt's.", 2, true, true),
            new WeaponDef(WeaponId.Swapper, "Tauschstrahl", "Tausch",
                "Strahl tauscht deinen Platz mit der getroffenen Figur. Gegner auf deine Klippe, du in Sicherheit.", 1, false, true),
            new WeaponDef(WeaponId.Quake, "Schrottbeben", "Beben",
                "Erschüttert die ganze Karte: alle Figuren hüpfen wild durcheinander, auch deine.", 1, false, false),
            new WeaponDef(WeaponId.Walker, "Lauf-Robo", "Robo",
                "Kleiner Robo mit Sprengladung marschiert los, klettert und springt – explodiert beim ersten Kontakt.", 1, false, false),
            new WeaponDef(WeaponId.SelfDestruct, "Selbstzerstörung", "Boom",
                "Letzter Ausweg: Deine Figur sprengt sich mit riesiger Explosion in die Luft.", 1, false, false, false),
        };

        /// <summary>Feste Gruppen und Reihenfolge der Waffenleiste (eigene Mod-Waffen kommen als letzte Gruppe dazu).</summary>
        public static readonly string[] GroupNames = { "Schießen", "Werfen", "Spezial", "Bewegen", "Bauen & Heilen" };
        public static readonly WeaponId[][] Groups =
        {
            new[] { WeaponId.Rivet, WeaponId.Shotgun, WeaponId.Tesla, WeaponId.Swapper },
            new[] { WeaponId.Grenade, WeaponId.Bouncer, WeaponId.MagnetBomb, WeaponId.Vortex, WeaponId.Barrel, WeaponId.Mine },
            new[] { WeaponId.ScrapRain, WeaponId.Walker, WeaponId.Hammer, WeaponId.Blower, WeaponId.Quake, WeaponId.SelfDestruct },
            new[] { WeaponId.Jetpack, WeaponId.Grapple, WeaponId.Teleport, WeaponId.Torch, WeaponId.Drill },
            new[] { WeaponId.Girder, WeaponId.Repair },
        };

        /// <summary>Gruppe einer Waffe (Index in GroupNames, eigene Waffen = GroupNames.Length).</summary>
        public static int GroupOf(int weapon)
        {
            if (IsCustom(weapon) && weapon < WeaponCount)
            {
                int gi = System.Array.IndexOf(GroupNames, Custom(weapon).group);
                return gi >= 0 ? gi : GroupNames.Length;
            }
            for (int g = 0; g < Groups.Length; g++)
                foreach (var id in Groups[g]) if ((int)id == weapon) return g;
            return GroupNames.Length;
        }

        /// <summary>Alle Waffen in Anzeigereihenfolge: Gruppen nacheinander, dann eigene Waffen, dann evtl. vergessene.</summary>
        public static System.Collections.Generic.List<int> DisplayOrder()
        {
            var l = new System.Collections.Generic.List<int>();
            for (int g = 0; g < Groups.Length; g++)
            {
                foreach (var id in Groups[g]) if ((int)id < WeaponCount && !l.Contains((int)id)) l.Add((int)id);
                for (int i = Weapons.Length; i < WeaponCount; i++) if (GroupOf(i) == g && !l.Contains(i)) l.Add(i);
            }
            for (int i = 0; i < WeaponCount; i++) if (!l.Contains(i)) l.Add(i);
            return l;
        }

        public static readonly GearDef[] Gears =
        {
            new GearDef(GearId.Armor, "Panzerplatten", "130 HP statt 100, aber 20 % langsamer."),
            new GearDef(GearId.Springs, "Sprungfedern", "40 % höher springen, kein Fallschaden."),
            new GearDef(GearId.MagBoots, "Magnetstiefel", "Nur 40 % Rückstoß – kaum wegzuschießen."),
            new GearDef(GearId.Scavenger, "Schrottsammler", "+1 Munition auf alle begrenzten Waffen."),
            new GearDef(GearId.Turbo, "Turbo-Ketten", "50 % schneller und 3 s mehr Rückzugszeit."),
            new GearDef(GearId.Reactive, "Reaktivpanzer", "Explosionen machen 25 % weniger Schaden."),
            new GearDef(GearId.Floaters, "Schwimmbojen", "Jeder Bot überlebt einmal die Säure (rausgeschleudert, −25 HP)."),
            new GearDef(GearId.Engineer, "Ingenieur", "+2 Stahlträger und 50 % mehr Jetpack-Treibstoff."),
            new GearDef(GearId.Parachute, "Fallschirm", "Öffnet sich bei schnellem Fall: sanft landen, kein Fallschaden."),
            new GearDef(GearId.SelfRepair, "Selbstreparatur", "Zu Beginn jedes eigenen Zugs +8 HP für alle Figuren des Teams."),
            new GearDef(GearId.Vengeance, "Rachesprengsatz", "Zerstörte Figuren explodieren doppelt so heftig."),
        };

        public static readonly Color32[] TeamColors =
        {
            new Color32(255, 140, 40, 255),
            new Color32(60, 200, 255, 255),
            new Color32(140, 230, 60, 255),
            new Color32(240, 80, 200, 255),
            new Color32(255, 220, 60, 255),
            new Color32(170, 120, 255, 255),
            new Color32(255, 80, 70, 255),
            new Color32(60, 230, 180, 255),
            new Color32(240, 240, 240, 255),
            new Color32(110, 130, 255, 255),
            new Color32(255, 170, 200, 255),
            new Color32(190, 150, 90, 255),
            new Color32(200, 255, 120, 255),
            new Color32(255, 200, 120, 255),
            new Color32(120, 200, 255, 255),
            new Color32(150, 150, 165, 255),
        };

        // ---------------- Robo-Werkstatt (Aussehen der Figuren) ----------------
        public static readonly string[] LookHeads = { "Kasten", "Kuppel", "Röhre", "Eimer", "Schädel" };
        public static readonly string[] LookEyes = { "Visier", "Kulleraugen", "Zyklop", "Böse", "Brille", "Herzchen" };
        public static readonly string[] LookHats = { "Kein Hut", "Zylinder", "Bauhelm", "Krone", "Partyhut", "Cowboyhut", "Pudelmütze", "Kochtopf", "Wikingerhelm", "Propellermütze", "Heiligenschein" };
        public static readonly string[] LookAntennas = { "Kugel", "Keine", "Doppelt", "Blinklicht" };
        public static readonly string[] LookDecals = { "Kein Aufkleber", "Streifen", "Stern", "Totenkopf", "Flammen", "Herz", "Schachbrett" };
        public static int LookCount(int part)
        {
            switch (part)
            {
                case 0: return LookHeads.Length;
                case 1: return LookEyes.Length;
                case 2: return LookHats.Length;
                case 3: return LookAntennas.Length;
                default: return LookDecals.Length;
            }
        }
        public static string LookName(int part, int v)
        {
            var a = part == 0 ? LookHeads : part == 1 ? LookEyes : part == 2 ? LookHats : part == 3 ? LookAntennas : LookDecals;
            return a[Mathf.Clamp(v, 0, a.Length - 1)];
        }
        public static readonly string[] LookParts = { "Kopf", "Augen", "Hut", "Antenne", "Aufkleber" };

        public static readonly string[] BotNames =
        {
            "Bolzen", "Rusty", "Kolben", "Zange", "Spule", "Kurbel", "Dübel", "Mutter",
            "Sprocket", "Gizmo", "Klonk", "Ratsche", "Flansch", "Lötzinn", "Nockerl", "Schraubi",
            "Ventil", "Zahnrad", "Kabelsalat", "Blechle", "Gummi", "Rostfrei", "Funke", "Akku"
        };

        // 15°-Schritte als Ganzzahlen (×1024) – deterministisch auf allen Geräten
        public static readonly int[] Cos1024 = { 1024, 989, 887, 724, 512, 265, 0, -265, -512, -724, -887, -989 };
        public static readonly int[] Sin1024 = { 0, 265, 512, 724, 887, 989, 1024, 989, 887, 724, 512, 265 };

        public static readonly string[] MapStyles = { "Zufall", "Hügel", "Inseln", "Höhle", "Canyon" };

        /// <summary>Standard-Munition (vom Host in der Lobby änderbar). -1 = unbegrenzt, 0 = deaktiviert.</summary>
        public static int[] DefaultAmmo()
        {
            var a = new int[Weapons.Length];
            for (int i = 0; i < a.Length; i++) a[i] = Weapons[i].Ammo;
            return a;
        }

        // ---------------- eingebaute + eigene Waffen ----------------

        // Index-Schema: [eingebaute Waffen][Arsenal (30 Extra-Waffen)][eigene Mod-Waffen]
        public static readonly CustomWeapon[] Extras = ExtraWeapons.Create();
        public static int BuiltinCount => Weapons.Length;
        public static int ExtraBase => Weapons.Length;
        public static int CustomBase => Weapons.Length + Extras.Length;
        public static int WeaponCount => CustomBase + Cfg.custom.Length;
        public static int WeaponCountFor(ModConfig c) => CustomBase + c.custom.Length;
        /// <summary>Läuft über den Baukasten (Arsenal oder eigene Waffe).</summary>
        public static bool IsCustom(int i) => i >= Weapons.Length && i < WeaponCount;   // Kisten (250/251) und „keine Waffe“ (249) sind keine Baukasten-Waffen
        public static bool IsExtra(int i) => i >= ExtraBase && i < CustomBase;

        static CustomWeapon[] effExtras;
        /// <summary>Baukasten-Definition – bei Arsenal-Waffen mit den Lobby-Werten (Munition, Schaden, …).</summary>
        public static CustomWeapon Custom(int i)
        {
            if (IsExtra(i))
            {
                if (effExtras == null)
                {
                    effExtras = new CustomWeapon[Extras.Length];
                    for (int k = 0; k < Extras.Length; k++)
                    {
                        var c = Extras[k].Clone();
                        var m = Cfg.extras != null && k < Cfg.extras.Length ? Cfg.extras[k] : null;
                        if (m != null) { c.ammo = m.ammo; c.damage = m.damage; c.radius = m.radius; c.speed = m.speed; c.fuse = m.fuse; c.crates = m.crates; }
                        effExtras[k] = c;
                    }
                }
                return effExtras[i - ExtraBase];
            }
            return Cfg.custom[i - CustomBase];
        }

        /// <summary>Darf die Waffe in Versorgungskisten auftauchen?</summary>
        public static bool InCrates(int i) => IsCustom(i) ? Custom(i).crates : Cfg.weapons[i].crates;
        /// <summary>Start-Munition laut Lobby (0 = nur aus Kisten).</summary>
        public static int StartAmmo(int i) => IsCustom(i) ? Custom(i).ammo : Cfg.weapons[i].ammo;

        static WeaponDef[] customDefs;

        /// <summary>Definition einer Waffe – eingebaut oder aus der Mod-Werkstatt.</summary>
        public static WeaponDef Def(int i)
        {
            if (i < 0 || i >= WeaponCount) return NoneDef;
            if (i < Weapons.Length) return Weapons[Mathf.Max(0, i)];
            int nc = WeaponCount - Weapons.Length;
            if (customDefs == null || customDefs.Length != nc)
            {
                customDefs = new WeaponDef[nc];
                for (int k = 0; k < customDefs.Length; k++)
                {
                    var c = Custom(Weapons.Length + k);
                    bool beam = c.behavior == "Strahl";
                    string desc = !string.IsNullOrEmpty(c.desc) ? c.desc
                        : BehaviorDesc(c.behavior) + (c.clusters > 0 ? " + " + c.clusters + " Splitter" : "") + "  (eigene Waffe)";
                    customDefs[k] = new WeaponDef((WeaponId)(Weapons.Length + k), c.name, c.shortName, desc, c.ammo, !beam, true, c.endsTurn);
                }
            }
            int idx = i - Weapons.Length;
            return idx < customDefs.Length ? customDefs[idx] : Weapons[0];
        }

        /// <summary>Kurzanleitung zur Bedienung einer Waffe (PC oder Touch).</summary>
        public static string HowTo(int i, bool touch)
        {
            string fire = touch ? "FEUER" : "Shift/Linksklick";
            string aim = touch ? "Ziel-Stick" : "W/S oder Maus";
            var d = Def(i);
            if (!IsCustom(i))
            {
                switch ((WeaponId)i)
                {
                    case WeaponId.Girder:
                        return (touch ? "Tippen oder Ziel-Stick = Position, Drehen +/-" : "Maus = Position, W/S = drehen") + ", " + (touch ? "BAUEN" : "Shift/Klick = bauen") + ". Rot = geht hier nicht.";
                    case WeaponId.Jetpack:
                        return fire + " halten = Schub nach oben, " + (touch ? "< >" : "A/D") + " = lenken, " + (touch ? "Springen" : "Leertaste") + " = aus.";
                    case WeaponId.Torch:
                        return aim + " = Richtung, " + fire + " = losbrennen. Brennt sich ca. 2,5 s durch.";
                    case WeaponId.ScrapRain:
                        return (touch ? "Tippen oder Ziel-Stick" : "Maus oder WASD") + " = Ziel, " + (touch ? "Richtung-Knopf" : "Leertaste") + " = von links/rechts, " + (touch ? "ABWERFEN" : "Shift/Klick") + ".";
                    case WeaponId.Hammer:
                        return "Direkt neben den Gegner stellen, in seine Richtung schauen, " + fire + ".";
                    case WeaponId.Repair:
                        return fire + " = sofort reparieren.";
                    case WeaponId.Tesla:
                        return fire + " = Blitz auf den nächsten Gegner (max. Reichweite beachten).";
                    case WeaponId.Shotgun:
                        return aim + " zielen, " + fire + " = sofort schießen.";
                    case WeaponId.Grapple:
                        return aim + " = Richtung, " + fire + " = Haken schießen. Trifft er Gelände, zieht dich die Winde hin. " + (touch ? "Springen" : "Leertaste") + " = loslassen.";
                    case WeaponId.Drill:
                        return fire + " = bohren. Geht ca. 2 s senkrecht nach unten, Figuren darunter nehmen Schaden.";
                    case WeaponId.Teleport:
                        return (touch ? "Tippen oder Ziel-Stick" : "Maus oder WASD") + " = Ziel, " + (touch ? "BEAMEN" : "Shift/Klick") + ". Rot = kein Platz.";
                    case WeaponId.Blower:
                        return aim + " zielen, " + fire + " = Druckluftstoß (Reichweite ca. 10 Figuren).";
                    case WeaponId.SelfDestruct:
                        return "Neben die Gegner laufen, " + fire + " = Figur sprengt sich selbst. Kostet sie das Leben!";
                    case WeaponId.Quake:
                        return fire + " = Beben auslösen. Trifft alle Figuren auf der Karte.";
                    case WeaponId.Walker:
                        return "In Laufrichtung schauen, " + fire + " = Robo losschicken. Er läuft ca. 7 s.";
                    case WeaponId.Swapper:
                        return aim + " zielen, " + fire + " = Strahl. Trifft er eine Figur, tauscht ihr die Plätze.";
                }
            }
            string s = d.Charged
                ? aim + " zielen, " + fire + " halten = Kraft aufladen, loslassen = feuern."
                : aim + " zielen, " + fire + " = feuern.";
            if (IsCustom(i) && Custom(i).behavior == "Rakete") s += " Im Flug mit " + (touch ? "< >" : "A/D") + " lenken.";
            if (!d.EndsTurn) s += " Beendet den Zug nicht.";
            return s;
        }

        public static string BehaviorDesc(string b)
        {
            switch (b)
            {
                case "Granate": return "Springt und explodiert nach Zünder-Zeit.";
                case "Rakete": return "Steuerbar im Flug: A/D bzw. < > lenken.";
                case "Zielsuchend": return "Fliegt zum nächsten Gegner.";
                case "Mine": return "Bleibt liegen und zündet bei Annäherung.";
                case "Strahl": return "Sofortiger Strahl bis zum ersten Treffer.";
                default: return "Explodiert beim Aufprall.";
            }
        }

        public static float MaxHp(GearId g) => Cfg.startHp + (g == GearId.Armor ? 30f : 0f);
        public static float WalkMul(GearId g) => g == GearId.Armor ? 0.8f : g == GearId.Turbo ? 1.5f : 1f;
        public static float JumpMul(GearId g) => g == GearId.Springs ? 1.18f : 1f; // ~40 % mehr Sprunghöhe
        public static float KnockMul(GearId g) => (g == GearId.MagBoots ? 0.4f : 1f) * Cfg.knockback;
        public static float BlastMul(GearId g) => g == GearId.Reactive ? 0.75f : 1f;
        public static bool NoFallDamage(GearId g) => g == GearId.Springs || g == GearId.Parachute;
        public static float Retreat(GearId g) => RetreatTime + (g == GearId.Turbo ? 3f : 0f);
        public static float JetFuelFor(GearId g) => JetFuel * (g == GearId.Engineer ? 1.5f : 1f);

        public static int StartAmmo(WeaponId w, GearId g, int[] cfg)
        {
            int baseAmmo = IsCustom((int)w) ? Custom((int)w).ammo : cfg != null ? cfg[(int)w] : Cfg.W(w).ammo;
            if (baseAmmo < 0) return -1;
            if (baseAmmo == 0) return 0;
            int a = baseAmmo + (g == GearId.Scavenger ? 1 : 0);
            if (w == WeaponId.Girder && g == GearId.Engineer) a += 2;
            return a;
        }

        public static bool HasAmmo(TeamState t, int w) => t != null && w >= 0 && w < t.Ammo.Length && (t.Ammo[w] < 0 || t.Ammo[w] > 0);

        public static Vector2 AimDir(sbyte facing, float aimDeg)
        {
            float a = aimDeg * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(a) * facing, Mathf.Sin(a));
        }

        public static Vector2 GirderDir(int angIdx)
        {
            int i = ((angIdx % 12) + 12) % 12;
            return new Vector2(Cos1024[i] / 1024f, Sin1024[i] / 1024f);
        }

        public static Vector3 ToWorld(Vector2 px) => new Vector3(px.x / PPU, px.y / PPU, 0f);

        /// <summary>Passt eine Figur an diese Stelle (Teleporter)? Host und Clients nutzen dieselbe Prüfung.</summary>
        public static bool TeleportFits(ScrapTerrain t, int acidLevel, Vector2 p)
        {
            if (t == null) return false;
            if (p.x < 12f || p.x > MapW - 12f || p.y > MapH + 150f) return false;
            if (p.y < acidLevel + BotRadius + 6f) return false;
            return !t.CircleHits(p, BotRadius + 1.5f);
        }
    }
}
