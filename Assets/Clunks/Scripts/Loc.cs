using System.Collections.Generic;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Clunks
{
    /// <summary>
    /// Mehrsprachigkeit (Deutsch/Englisch). Der Quelltext ist deutsch; angezeigte Texte laufen über
    /// <see cref="T"/> und werden bei Englisch übersetzt – erst als ganzer Satz, sonst Stück für Stück
    /// (für zusammengesetzte Texte wie „Du bist dran, Anna!“).
    /// Sprache: automatisch (Browser- bzw. Systemsprache, sonst Englisch) oder manuell im Menü.
    /// </summary>
    public static class Loc
    {
        public enum Mode { Auto = 0, German = 1, English = 2 }

        static Mode mode = Mode.Auto;
        static bool en;
        static bool loaded;

        public static bool English { get { Load(); return en; } }
        public static Mode Current { get { Load(); return mode; } }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern string ClunksBrowserLang();
#endif

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            mode = (Mode)Mathf.Clamp(PlayerPrefs.GetInt("sb_lang", 0), 0, 2);
            Resolve();
        }

        static void Resolve()
        {
            if (mode == Mode.German) en = false;
            else if (mode == Mode.English) en = true;
            else en = !DetectGerman();
            cache.Clear();
        }

        static bool DetectGerman()
        {
            string lang = "";
#if UNITY_WEBGL && !UNITY_EDITOR
            try { lang = ClunksBrowserLang() ?? ""; } catch { lang = ""; }
#endif
            if (!string.IsNullOrEmpty(lang)) return lang.ToLowerInvariant().StartsWith("de");
            return Application.systemLanguage == SystemLanguage.German;
        }

        /// <summary>Wechselt Automatisch → Deutsch → Englisch → Automatisch.</summary>
        public static void Cycle()
        {
            Load();
            mode = (Mode)(((int)mode + 1) % 3);
            PlayerPrefs.SetInt("sb_lang", (int)mode);
            PlayerPrefs.Save();
            Resolve();
        }

        /// <summary>Beschriftung für den Sprach-Knopf.</summary>
        public static string ButtonLabel()
        {
            Load();
            string name = en ? "English" : "Deutsch";
            if (mode == Mode.Auto) return (en ? "Language: " : "Sprache: ") + name + " (auto)";
            return (en ? "Language: " : "Sprache: ") + name;
        }

        // ------------------------------------------------------------------

        static readonly Dictionary<string, string> cache = new Dictionary<string, string>();
        static List<KeyValuePair<string, string>> fragments;

        /// <summary>Übersetzt einen angezeigten Text (bei Deutsch unverändert).</summary>
        public static string T(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            Load();
            if (!en) return s;
            if (cache.TryGetValue(s, out var hit)) return hit;
            string r;
            if (!Dict.TryGetValue(s, out r))
            {
                if (fragments == null) BuildFragments();
                r = s;
                foreach (var kv in fragments)
                    if (r.IndexOf(kv.Key, System.StringComparison.Ordinal) >= 0)
                        r = ReplaceWords(r, kv.Key, kv.Value);
            }
            if (cache.Count > 3000) cache.Clear();
            cache[s] = r;
            return r;
        }

        /// <summary>Ersetzt nur ganze Wörter – „Schrot“ wird nicht in einem Namen wie „Schrotti“ ersetzt.</summary>
        static string ReplaceWords(string s, string key, string val)
        {
            var sb = new System.Text.StringBuilder();
            int pos = 0;
            while (true)
            {
                int i = s.IndexOf(key, pos, System.StringComparison.Ordinal);
                if (i < 0) break;
                int end = i + key.Length;
                bool leftOk = !char.IsLetter(key[0]) || i == 0 || !char.IsLetter(s[i - 1]);
                bool rightOk = !char.IsLetter(key[key.Length - 1]) || end >= s.Length || !char.IsLetter(s[end]);
                sb.Append(s, pos, i - pos);
                sb.Append(leftOk && rightOk ? val : key);
                pos = end;
            }
            sb.Append(s, pos, s.Length - pos);
            return sb.ToString();
        }

        static void BuildFragments()
        {
            fragments = new List<KeyValuePair<string, string>>();
            foreach (var kv in Dict)
            {
                // sehr kurze Wörter nur als ganzer Text übersetzen (sonst würden z. B. „AN“ oder „Ab“ in anderen Wörtern ersetzt)
                string k = kv.Key.Trim();
                bool lettersOnly = true;
                foreach (char ch in k) if (!char.IsLetter(ch)) { lettersOnly = false; break; }
                if (lettersOnly && k.Length < 4) continue;
                fragments.Add(kv);
            }
            fragments.Sort((a, b) => b.Key.Length.CompareTo(a.Key.Length));
        }

        // ------------------------------------------------------------------
        // Deutsch → Englisch
        // ------------------------------------------------------------------

        static readonly Dictionary<string, string> Dict = new Dictionary<string, string>
        {
            // ---- Menü ----
            { "Schrottplatz-Roboter  •  Runden-Artillerie", "Scrapyard robots  •  turn-based artillery" },
            { "LAN-Party", "LAN party" },
            { "LAN-Spiel hosten", "Host LAN game" },
            { "LAN-Spiele suchen", "Find LAN games" },
            { "Im Browser: Online per Code oder Hot-Seat.", "In the browser: online via code or hot-seat." },
            { "Ein Gerät", "One device" },
            { "Lokal (Hot-Seat)", "Local (hot-seat)" },
            { "Online (per Code, ohne eigenen Server)", "Online (via code, no server needed)" },
            { "Online-Spiel hosten", "Host online game" },
            { "Direkt per IP", "Direct via IP" },
            { "Verbinden", "Connect" },
            { "Touch: ", "Touch: " },
            { "Beenden", "Quit" },
            { "LAN-Spiele", "LAN games" },
            { "Suche im Netzwerk …", "Searching the network …" },
            { " Spieler", " players" },
            { "  •  läuft", "  •  running" },
            { "Nichts gefunden? Gleiches WLAN? Firewall muss UDP 7777 und 47777 erlauben – oder im Menü die IP direkt eingeben.",
              "Nothing found? Same Wi-Fi? The firewall must allow UDP 7777 and 47777 – or enter the IP directly in the menu." },
            { "Verbinde mit ", "Connecting to " },
            { "Dein Name", "Your name" },
            { "Name", "Name" },
            { "Zurück", "Back" },
            { "Audio", "Audio" },
            { "Musik", "Music" },
            { "Effekte", "Effects" },
            { "AN", "ON" },
            { "AUS", "OFF" },

            // ---- Einladung ----
            { "Einladung zu Clunks", "Invitation to Clunks" },
            { "Du wurdest zu einer Online-Partie eingeladen. Wie willst du heißen?", "You have been invited to an online match. What should we call you?" },
            { "Beitreten", "Join" },
            { "Bitte einen Namen eingeben.", "Please enter a name." },
            { "Abbrechen", "Cancel" },

            // ---- Status / Fehler ----
            { "Netzwerk fährt noch herunter – bitte gleich nochmal versuchen.", "Network is still shutting down – please try again in a moment." },
            { "Host-Start fehlgeschlagen (Port 7777 belegt?).", "Failed to start host (port 7777 in use?)." },
            { "Bitte kurz warten …", "Please wait …" },
            { "Online-Hosting fehlgeschlagen: ", "Online hosting failed: " },
            { "Bitte den Code des Hosts eingeben.", "Please enter the host's code." },
            { "Online-Partie", "online match" },
            { "Beitreten fehlgeschlagen: ", "Joining failed: " },
            { "Code ungültig oder die Partie gibt es nicht mehr.", "Invalid code or the match no longer exists." },
            { "Die Partie ist voll.", "The match is full." },
            { "Online-Dienst ist nicht eingerichtet (siehe README).", "Online service is not set up (see README)." },
            { "Zeitüberschreitung – bitte nochmal versuchen.", "Timed out – please try again." },
            { "Keine Verbindung zum Online-Dienst.", "No connection to the online service." },
            { "Anmeldung beim Online-Dienst fehlgeschlagen.", "Signing in to the online service failed." },
            { "unbekannter Fehler – bitte nochmal versuchen.", "unknown error – please try again." },
            { "Verbindung konnte nicht gestartet werden (IP prüfen).", "Could not start the connection (check the IP)." },
            { "Verbindung zum Host getrennt.", "Disconnected from host." },
            { "(im Browser nicht verfügbar)", "(not available in the browser)" },
            { "(unbekannt)", "(unknown)" },

            // ---- Lobby ----
            { "Teams", "Teams" },
            { "Regeln", "Rules" },
            { "Waffen", "Weapons" },
            { "Werkstatt", "Workshop" },
            { "Mod (JSON)", "Mod (JSON)" },
            { "Lobby (du bist Host)", "Lobby (you are host)" },
            { "Online-Code: ", "Online code: " },
            { "Verbergen", "Hide" },
            { "Zeigen", "Show" },
            { "Code kopieren", "Copy code" },
            { "Code kopiert.", "Code copied." },
            { "Link kopieren", "Copy link" },
            { "Einladungslink kopiert – Mitspieler öffnen ihn einfach im Browser.", "Invite link copied – other players just open it in their browser." },
            { "Code unter „Online“ eingeben oder den Link weitergeben.", "Enter the code under “Online” or share the link." },
            { "Mitspieler geben den Code unter „Online“ ein.", "Other players enter the code under “Online”." },
            { "Hot-Seat: alle Teams spielen abwechselnd an diesem Gerät.", "Hot-seat: all teams take turns on this device." },
            { "Mitspieler finden dich über „LAN-Spiele suchen“ oder per IP: ", "Other players find you via “Find LAN games” or by IP: " },
            { "Ein Match läuft gerade – du steigst gleich als Zuschauer ein …", "A match is in progress – you will join as a spectator …" },
            { "Weiterer Spieler an diesem Gerät: „Neues Team“ oder bei einem Team „+ Spieler“ (wechseln sich dann ab).",
              "Another player on this device: “New team”, or “+ Player” on a team (they then take turns)." },
            { "Weiterer Spieler an diesem Gerät – erst links seinen Namen eintippen:", "Another player on this device – type their name on the left first:" },
            { "Neues Team", "New team" },
            { "SPIEL STARTEN", "START GAME" },
            { "Mindestens 2 Teams nötig", "At least 2 teams needed" },
            { "Wähle deine Ausrüstung – der Host startet das Spiel.", "Choose your gear – the host starts the game." },
            { "Lobby verlassen", "Leave lobby" },
            { "  (dieses Gerät)", "  (this device)" },
            { "  (du)", "  (you)" },
            { "      Spieler: ", "      Players: " },
            { "  – wechseln sich ab", "  – taking turns" },
            { "+ Spieler", "+ Player" },
            { "Eigenes Team", "Own team" },
            { "      Ausrüstung: ", "      Gear: " },
            { "Regelwerk: ", "Rule set: " },
            { "  (stellt der Host ein)", "  (set by the host)" },
            { " (stellt der Host ein)", " (set by the host)" },
            { "Figuren pro Team", "Figures per team" },
            { "Zugzeit", "Turn time" },
            { "Sudden Death (Säure steigt)", "Sudden death (acid rises)" },
            { "aus", "off" },
            { "nach Runde ", "after round " },
            { "Säure-Anstieg pro Runde", "Acid rise per round" },
            { "Welt", "World" },
            { "Karte", "Map" },
            { "Kartengröße", "Map size" },
            { "Leben pro Figur", "Health per figure" },
            { "Wind", "Wind" },
            { "Schaden", "Damage" },
            { "Weitere Werte (Schwerkraft, Sprungkraft, Geländeform, jede einzelne Waffe …) im Tab „Mod (JSON)“.",
              "More values (gravity, jump power, terrain shape, every single weapon …) in the “Mod (JSON)” tab." },
            { "Waffen & Werkzeuge – Munition pro Team", "Weapons & tools – ammo per team" },
            { "Erlaubte Ausrüstung", "Allowed gear" },
            { "Standard", "Default" },

            // ---- Mod-JSON ----
            { "Jeder Abschnitt ist ein eigenes JSON. Links auswählen, rechts bearbeiten, „Übernehmen“ schickt ihn an alle.",
              "Each section is its own JSON. Select on the left, edit on the right, “Apply” sends it to everyone." },
            { "Die Abschnitte des Hosts. Du kannst sie kopieren und selbst als Host einfügen.", "The host's sections. You can copy them and paste them as a host yourself." },
            { "Auf", "Up" },
            { "Ab", "Down" },
            { "Neu laden", "Reload" },
            { "Kopieren", "Copy" },
            { "Abschnitt kopiert.", "Section copied." },
            { "Einfügen", "Paste" },
            { "Neue eigene Waffe hinzugefügt.", "New custom weapon added." },
            { "Übernommen: ", "Applied: " },
            { "Fehler im JSON: ", "Error in JSON: " },
            { "Waffe löschen", "Delete weapon" },
            { "Eigene Waffe gelöscht.", "Custom weapon deleted." },
            { "Als neue Waffe", "As new weapon" },
            { "Als neue eigene Waffe hinzugefügt.", "Added as a new custom weapon." },
            { "Fehler: ", "Error: " },
            { "Abschnitt zurücksetzen", "Reset section" },
            { "Auf Standard zurückgesetzt: ", "Reset to default: " },
            { "Ausrüstung", "Gear" },
            { "Waffe: ", "Weapon: " },
            { "Eigene: ", "Custom: " },
            { "+ Neue eigene Waffe", "+ New custom weapon" },
            { "JSON muss mit { beginnen und mit } enden.", "JSON must start with { and end with }." },
            { "Keine Waffe im JSON gefunden.", "No weapon found in the JSON." },
            { "Maximal 8 eigene Waffen.", "At most 8 custom weapons." },

            // ---- Werkstatt ----
            { "Eigene Waffen bauen: Verhalten wählen, Werte einstellen, Symbol malen. Max. 8 Stück.", "Build custom weapons: pick a behaviour, set values, paint an icon. Max. 8." },
            { "Eigene Waffen des Hosts:", "Host's custom weapons:" },
            { " Schaden", " damage" },
            { "Bearbeiten", "Edit" },
            { "Noch keine eigenen Waffen.", "No custom weapons yet." },
            { "+ Neue Waffe", "+ New weapon" },
            { "+ Vorlage Lenkrakete", "+ Guided missile template" },
            { "Kurz", "Short" },
            { "Verhalten", "Behaviour" },
            { "Munition", "Ammo" },
            { "Explosionsradius", "Blast radius" },
            { "Reichweite", "Range" },
            { "Geschwindigkeit", "Speed" },
            { "Schwerkraft", "Gravity" },
            { "Wind-Einfluss", "Wind influence" },
            { "Zünder", "Fuse" },
            { "Abprall", "Bounce" },
            { "Lenkbarkeit", "Steering" },
            { "Treibstoff (lenkbar)", "Fuel (steerable)" },
            { "Splitter", "Fragments" },
            { "Splitter-Schaden", "Fragment damage" },
            { "Beendet den Zug", "Ends the turn" },
            { "JA", "YES" },
            { "NEIN (Werkzeug)", "NO (tool)" },
            { "Design (12×12 Pixel) – Farbe wählen, dann ins Raster malen. „x“ = eigene Farbe:", "Design (12×12 pixels) – pick a colour, then paint into the grid. “x” = custom colour:" },
            { "leer", "empty" },
            { "Vorschau", "Preview" },
            { "Leeren", "Clear" },
            { "Speichern", "Save" },
            { " (weg)", " (gone)" },
            { "Neue Waffe", "New weapon" },
            { "Lenkrakete", "Guided missile" },
            { "Geschoss", "Projectile" },
            { "Granate", "Grenade" },
            { "Rakete", "Rocket" },
            { "Zielsuchend", "Homing" },
            { "Strahl", "Beam" },
            { "Springt und explodiert nach Zünder-Zeit.", "Bounces and explodes after the fuse time." },
            { "Steuerbar im Flug: A/D bzw. < > lenken.", "Steerable in flight: A/D or < > to steer." },
            { "Fliegt zum nächsten Gegner.", "Flies to the nearest enemy." },
            { "Bleibt liegen und zündet bei Annäherung.", "Stays put and detonates when someone comes near." },
            { "Sofortiger Strahl bis zum ersten Treffer.", "Instant beam up to the first hit." },
            { "Explodiert beim Aufprall.", "Explodes on impact." },
            { "  (eigene Waffe)", "  (custom weapon)" },
            { " Splitter", " fragments" },

            // ---- Auswahl-Werte ----
            { "Zufall", "Random" },
            { "Hügel", "Hills" },
            { "Inseln", "Islands" },
            { "Höhle", "Cave" },
            { "Canyon", "Canyon" },
            { "Winzig", "Tiny" },
            { "Klein", "Small" },
            { "Mittel", "Medium" },
            { "Groß", "Large" },
            { "Riesig", "Huge" },
            { "Schrottplatz", "Scrapyard" },
            { "Rostwüste", "Rust Desert" },
            { "Eisfabrik", "Ice Factory" },
            { "Dschungelruine", "Jungle Ruins" },
            { "Gießerei", "Foundry" },
            { "Neonstadt", "Neon City" },
            { "Säure", "Acid" },
            { "Die Säure", "The acid" },
            { "Kühlmittel", "Coolant" },
            { "Das Kühlmittel", "The coolant" },
            { "Giftschlamm", "Toxic sludge" },
            { "Der Giftschlamm", "The toxic sludge" },
            { "Lava", "Lava" },
            { "Die Lava", "The lava" },
            { "Giftbrühe", "Toxic broth" },
            { "Die Giftbrühe", "The toxic broth" },
            { "DIE SÄURE", "THE ACID" },
            { "DAS KÜHLMITTEL", "THE COOLANT" },
            { "DER GIFTSCHLAMM", "THE TOXIC SLUDGE" },
            { "DIE LAVA", "THE LAVA" },
            { "DIE GIFTBRÜHE", "THE TOXIC BROTH" },

            // ---- Spiel / HUD ----
            { "Du bist dran, ", "Your turn, " },
            { " ist dran", "'s turn" },
            { " (Team ", " (team " },
            { " steigt!", " is rising!" },
            { " STEIGT!", " IS RISING!" },
            { "ZUG", "TURN" },
            { "RÜCKZUG!", "RETREAT!" },
            { "BITTE WARTEN", "PLEASE WAIT" },
            { "ENDE", "OVER" },
            { "Wind >>", "Wind >>" },
            { "<< Wind", "<< Wind" },
            { "Windstill", "No wind" },
            { "Runde ", "Round " },
            { " steigt nach Runde ", " rises after round " },
            { "  •  SUDDEN DEATH: ", "  •  SUDDEN DEATH: " },
            { " steigt jede Runde", " rises every round" },
            { "Treibstoff", "Fuel" },
            { "Drehen\n+", "Rotate\n+" },
            { "Ziel\nhoch", "Target\nup" },
            { "Zielen\nhoch", "Aim\nup" },
            { "Drehen\n-", "Rotate\n-" },
            { "Ziel\nrunter", "Target\ndown" },
            { "Zielen\nrunter", "Aim\ndown" },
            { "Jetpack\naus", "Jetpack\noff" },
            { "Seil\nloslassen", "Release\nrope" },
            { "Richtung\nwechseln", "Switch\nside" },
            { "Springen\n(2x Salto)", "Jump\n(2x flip)" },
            { "SCHUB\n(halten)", "THRUST\n(hold)" },
            { "WAFFE\nWÄHLEN", "PICK\nWEAPON" },
            { "Keine Waffe", "No weapon" },
            { "Erst eine Waffe wählen: Rechtsklick, Tasten 1–9 oder Q/E.", "Pick a weapon first: right-click, keys 1–9 or Q/E." },
            { "Keine Waffe in der Hand – „Waffen“ antippen", "No weapon in hand – tap \"Weapons\"" },
            { "Keine Waffe in der Hand – Rechtsklick, 1–9 oder Q/E", "No weapon in hand – right-click, 1–9 or Q/E" },
            { "FEUER\n(halten)", "FIRE\n(hold)" },
            { "FEUER", "FIRE" },
            { "BAUEN", "BUILD" },
            { "ABWERFEN", "DROP" },
            { "BEAMEN", "BEAM" },
            { "Menü", "Menu" },
            { "Waffen\nzu", "Close\nweapons" },
            { "„Waffen“-Knopf: andere Waffe", "“Weapons” button: other weapon" },
            { "Rechtsklick: andere Waffe", "Right-click: other weapon" },
            { "Rakete lenken: A/D bzw. < >", "Steer rocket: A/D or < >" },
            { "A/D laufen  •  W/S/Maus zielen  •  Shift/Linksklick = feuern  •  Leertaste springen (2x = Salto)  •  Rechtsklick: Waffen (dann Mausrad)  •  1-0, Q/E  •  Mausrad: Zoom  •  Rechts ziehen: Kamera",
              "A/D walk  •  W/S/mouse aim  •  Shift/left-click = fire  •  Space jump (2x = flip)  •  Right-click: weapons (then mouse wheel)  •  1-0, Q/E  •  Wheel: zoom  •  Right-drag: camera" },
            { " ist am Zug …", " is playing …" },
            { " gewinnt!", " wins!" },
            { "Unentschieden!", "Draw!" },
            { "Zurück zur Lobby", "Back to lobby" },
            { "Warte auf den Host …", "Waiting for the host …" },
            { "Spiel verlassen", "Leave game" },
            { "Das Spiel läuft für alle anderen weiter.", "The game continues for everyone else." },
            { "Weiter", "Continue" },
            { "Touch-Steuerung: ", "Touch controls: " },
            { "Match abbrechen → Lobby", "Abort match → lobby" },

            // ---- Waffen ----
            { "Nietenkanone", "Rivet Gun" },
            { "Niete", "Rivet" },
            { "Schneller Bolzen, explodiert bei Kontakt. Wind lenkt ihn ab.", "Fast bolt, explodes on contact. Wind deflects it." },
            { "Schrottgranate", "Scrap Grenade" },
            { "Springt über den Schrott und explodiert nach 3 Sekunden.", "Bounces across the scrap and explodes after 3 seconds." },
            { "Magnetbombe", "Magnet Bomb" },
            { "Magnet", "Magnet" },
            { "Wird vom nächsten gegnerischen Bot angezogen.", "Is pulled towards the nearest enemy bot." },
            { "Magnetmine", "Magnet Mine" },
            { "Mine", "Mine" },
            { "Haftet am Boden, nach 1,5 s scharf, zündet bei Annäherung. Bleibt liegen!", "Sticks to the ground, armed after 1.5 s, detonates when approached. Stays put!" },
            { "Ölfass", "Oil Barrel" },
            { "Fass", "Barrel" },
            { "Fass werfen. Explodiert heftig, sobald es getroffen wird – eine Falle.", "Throw a barrel. Explodes violently once it is hit – a trap." },
            { "Funkenschrot", "Spark Shot" },
            { "Schrot", "Shot" },
            { "5 glühende Kugeln, sofort, kurze Reichweite.", "5 glowing pellets, instant, short range." },
            { "Tesla-Spule", "Tesla Coil" },
            { "Tesla", "Tesla" },
            { "Blitz springt auf bis zu 4 Bots über – auch auf eigene!", "Lightning jumps to up to 4 bots – including your own!" },
            { "Hydraulikhammer", "Hydraulic Hammer" },
            { "Hammer", "Hammer" },
            { "Nahkampf mit riesigem Rückstoß – ab in die Säure!", "Melee with huge knockback – into the acid!" },
            { "Luftschlag", "Air Strike" },
            { "+ Vorlage Splittergranate", "+ Cluster grenade template" },
            { "Splittergranate", "Cluster grenade" },
            { "Warte auf: ", "Waiting for: " },
            { "Noch nicht alle bereit (", "Not everyone is ready (" },
            { "Du bist bereit. Warte auf: ", "You are ready. Waiting for: " },
            { "Alle bereit – der Host startet gleich.", "Everyone is ready – the host will start soon." },
            { "Wähle Team und Ausrüstung und drück dann „Bereit“.", "Pick team and gear, then press \"Ready\"." },
            { "BEREIT", "READY" },
            { "Doch nicht bereit", "Not ready after all" },
            { "bereit", "ready" },
            { "nicht bereit", "not ready" },
            { "Host", "Host" },
            { "Ziel mit Maus oder WASD, Leertaste = Richtung (von links/rechts), Shift = abwerfen.", "Target with mouse or WASD, Space = side (from left/right), Shift = drop." },
            { "Stahlträger", "Steel Girder" },
            { "Träger", "Girder" },
            { "Träger setzen: Ziel per Maus/Tippen, W/S drehen, Shift baut. Zug geht weiter.", "Place a girder: target with mouse/tap, W/S rotate, Shift builds. Turn continues." },
            { "Raketenrucksack", "Rocket Pack" },
            { "Jetpack", "Jetpack" },
            { "Shift halten = Schub, A/D lenken, Leertaste = aus. Zug geht weiter.", "Hold Shift = thrust, A/D steer, Space = off. Turn continues." },
            { "Schneidbrenner", "Cutting Torch" },
            { "Brenner", "Torch" },
            { "Frisst sich 2,5 s in Zielrichtung durchs Gelände und verbrennt Figuren im Weg. Zug geht weiter.", "Burns through the terrain in the aim direction for 2.5 s and scorches figures in the way. Turn continues." },
            { "Reparaturkit", "Repair Kit" },
            { "Repair", "Repair" },
            { "Repariert 35 HP und beendet den Zug.", "Repairs 35 HP and ends the turn." },
            { "Seilwinde", "Grappling Winch" },
            { "Seil", "Rope" },
            { "Haken ins Gelände schießen – die Winde zieht dich hin. Zug geht weiter.", "Shoot a hook into the terrain – the winch pulls you there. Turn continues." },
            { "Bohrer", "Drill" },
            { "Bohrt sich senkrecht nach unten durch alles – auch durch Figuren. Zug geht weiter.", "Drills straight down through everything – figures included. Turn continues." },
            { "Teleporter", "Teleporter" },
            { "Teleport", "Teleport" },
            { "Ziel wählen und hinbeamen – solange dort Platz ist. Zug geht weiter.", "Pick a target and beam there – as long as there is room. Turn continues." },
            { "Druckluftgebläse", "Air Blower" },
            { "Gummiflummi", "Bouncy Ball" },
            { "Flummi", "Bouncy" },
            { "Hüpft wie verrückt herum und explodiert nach 6 Aufprallern – wo genau, weiß keiner.", "Bounces around like crazy and explodes after 6 bounces – nobody knows where." },
            { "Sogbombe", "Vortex Bomb" },
            { "Sog", "Vortex" },
            { "Saugt nach 3 s alle Figuren in der Nähe zu sich heran – und dann knallt's.", "After 3 s it sucks in all nearby figures – then it goes boom." },
            { "Tauschstrahl", "Swap Ray" },
            { "Tausch", "Swap" },
            { "Strahl tauscht deinen Platz mit der getroffenen Figur. Gegner auf deine Klippe, du in Sicherheit.", "The ray swaps your place with the figure it hits. Enemy onto your cliff, you to safety." },
            { "Schrottbeben", "Scrapquake" },
            { "Beben", "Quake" },
            { "Erschüttert die ganze Karte: alle Figuren hüpfen wild durcheinander, auch deine.", "Shakes the whole map: all figures bounce around wildly, yours too." },
            { "Lauf-Robo", "Walker Bot" },
            { "Kleiner Robo mit Sprengladung marschiert los, klettert und springt – explodiert beim ersten Kontakt.", "A small bot with a bomb marches off, climbs and jumps – explodes on first contact." },
            { " = Beben auslösen. Trifft alle Figuren auf der Karte.", " = trigger the quake. Hits every figure on the map." },
            { "In Laufrichtung schauen, ", "Face the walking direction, " },
            { " = Robo losschicken. Er läuft ca. 7 s.", " = send the bot off. It walks for about 7 s." },
            { " = Strahl. Trifft er eine Figur, tauscht ihr die Plätze.", " = ray. If it hits a figure, you swap places." },
            { "SCHROTTBEBEN!", "SCRAPQUAKE!" },
            { "Ziel-Stick", "Aim stick" },
            { "Tippen oder Ziel-Stick = Position, Drehen +/-", "Tap or aim stick = position, rotate +/-" },
            { "Tippen oder Ziel-Stick", "Tap or aim stick" },
            { "Zuschauen", "Watch" },
            { "Nur zuschauen", "Just watch" },
            { "Mitspielen", "Join in" },
            { "Zuschauer: ", "Spectators: " },
            { "keine", "none" },
            { "Du schaust zu. Mitspielen kannst du im Tab „Teams“.", "You are watching. You can join in on the \"Teams\" tab." },
            { "ZUSCHAUER – ziehen: Kamera, zwei Finger: Zoom", "SPECTATOR – drag: camera, two fingers: zoom" },
            { "ZUSCHAUER – rechts ziehen: Kamera, Mausrad: Zoom", "SPECTATOR – right-drag: camera, wheel: zoom" },
            { "Bitte das Handy quer halten.", "Please hold your phone sideways." },
            { "Antippen …", "Tap here …" },
            { "Code des Hosts", "Host's code" },
            { "IP-Adresse des Hosts", "Host's IP address" },
            { "Name des Spielers", "Player name" },
            { "Neuer Name", "New name" },
            { "Name der Waffe", "Weapon name" },
            { "Kurzname", "Short name" },
            { "Name der Karte", "Map name" },
            { "Karten-Code", "Map code" },
            { "ZIEL", "TARGET" },
            { "Karten-Editor", "Map editor" },
            { "Erde", "Earth" },
            { "Stahl", "Steel" },
            { "Gummi", "Rubber" },
            { "Radierer", "Eraser" },
            { "Startpunkt", "Spawn point" },
            { "Objekt weg", "Remove object" },
            { "Pinsel", "Brush" },
            { "Welt: Lobby", "World: lobby" },
            { "Rückgängig", "Undo" },
            { "Flacher Boden", "Flat ground" },
            { "Laden", "Load" },
            { "Liste zu", "Close list" },
            { "Code kopieren (teilen)", "Copy code (share)" },
            { "Code laden", "Load code" },
            { "Karten-Code kopiert.", "Map code copied." },
            { "Ungültiger Karten-Code.", "Invalid map code." },
            { "Gespeichert: ", "Saved: " },
            { " (Tipp: Startpunkte setzen)", " (tip: place spawn points)" },
            { "Geladen: ", "Loaded: " },
            { "Linke Maus: malen / setzen\nRechte Maus: radieren / Objekt weg\nStrg+Z: rückgängig", "Left mouse: paint / place\nRight mouse: erase / remove object\nCtrl+Z: undo" },
            { "Startpunkte: ", "Spawn points: " },
            { "Fässer: ", "Barrels: " },
            { "Minen: ", "Mines: " },
            { "Grün = Säure zu Beginn", "Green = starting acid" },
            { "Noch keine Karten gespeichert.", "No maps saved yet." },
            { "Gespeicherte Karten", "Saved maps" },
            { "Maximal 64 Stück pro Objektart.", "At most 64 per object type." },
            { "Eigene Karte", "Custom map" },
            { "keine (Zufallskarte)", "none (random map)" },
            { "Eigene Karte aktiv – Karte und Kartengröße oben werden ignoriert. Karten zeichnest du im Hauptmenü unter „Karten-Editor“.", "Custom map active – map and map size above are ignored. Draw maps in the main menu under \"Map editor\"." },
            { "Name ändern", "Change name" },
            { "Fertig", "Done" },
            { "Übernehmen", "Apply" },
            { "Bolzensalve", "Bolt Volley" },
            { "Salve", "Volley" },
            { "Drei schnelle Bolzen auf einmal – leicht gestreut.", "Three fast bolts at once – slightly spread." },
            { "Präzisionslaser", "Precision Laser" },
            { "Laser", "Laser" },
            { "Sofortiger, sehr weiter Laserstrahl. Wenig Radius, viel Schaden.", "Instant, very long laser beam. Small radius, lots of damage." },
            { "Nagelpistole", "Nail Gun" },
            { "Nägel", "Nails" },
            { "Fünf Nägel als Fächer – gut gegen nahe Gegner.", "Five nails in a fan – good against close enemies." },
            { "Plasmawerfer", "Plasma Thrower" },
            { "Plasma", "Plasma" },
            { "Fliegt schnurgerade, ohne Schwerkraft und Wind – und hinterlässt etwas Feuer.", "Flies dead straight, no gravity or wind – and leaves a bit of fire." },
            { "Schockwelle", "Shockwave" },
            { "Schock", "Shock" },
            { "Zerstört kein Gelände, schleudert aber alles weit weg.", "Doesn't destroy terrain but flings everything far away." },
            { "Kanonenkugel", "Cannonball" },
            { "Schwere Kugel: fällt stark, bohrt sich ein Stück durchs Gelände.", "Heavy ball: drops hard and drills a bit into the terrain." },
            { "Schneidlaser", "Cutting Laser" },
            { "Schneid", "Cutter" },
            { "Schneidet einen langen Tunnel durchs Gelände und knallt am Ende.", "Cuts a long tunnel through the terrain and blows up at the end." },
            { "Dreifach-Flummi", "Triple Bouncy" },
            { "3Flummi", "3Bouncy" },
            { "Drei kleine Flummis hüpfen los und platzen nach 4 Aufprallern.", "Three small bouncy balls hop off and pop after 4 bounces." },
            { "Napalmkanister", "Napalm Canister" },
            { "Napalm", "Napalm" },
            { "Platzt und verteilt Feuerschlangen, die über den Boden kriechen und ihn leicht wegbrennen.", "Bursts into fire snakes that crawl along the ground and slowly burn it away." },
            { "Streubombe", "Cluster Bomb" },
            { "Streu", "Cluster" },
            { "Zerplatzt kurz nach dem Abschuss in fünf Bomben.", "Splits into five bombs shortly after launch." },
            { "Klebebombe", "Sticky Bomb" },
            { "Kleber", "Sticky" },
            { "Bleibt sofort kleben, wo sie aufkommt – auch an Wänden.", "Sticks right where it lands – even on walls." },
            { "Altölbombe", "Oil Bomb" },
            { "Altöl", "Oil" },
            { "Großes Fass: knallt, verteilt drei Ölklumpen und setzt alles in Brand.", "Big barrel: blows up, scatters three oil lumps and sets everything on fire." },
            { "Quietsche-Ente", "Squeaky Duck" },
            { "Ente", "Duck" },
            { "Hüpft ewig weiter – bis zum 8. Aufprall. Quietsch!", "Keeps bouncing forever – until the 8th bounce. Squeak!" },
            { "Luftballon-Bombe", "Balloon Bomb" },
            { "Ballon", "Balloon" },
            { "Steigt langsam auf und treibt mit dem Wind. Knallt nach 5 s.", "Slowly rises and drifts with the wind. Pops after 5 s." },
            { "Mini-Atombombe", "Mini Nuke" },
            { "Atom", "Nuke" },
            { "Riesige Explosion mit Feuersturm. Nicht zu nah stehen!", "Huge explosion with a firestorm. Don't stand too close!" },
            { "Konfettibombe", "Confetti Bomb" },
            { "Konfetti", "Confetti" },
            { "Macht fast keinen Schaden, aber jede Menge Konfetti. Party!", "Does almost no damage, but lots of confetti. Party!" },
            { "Sogmine", "Vortex Mine" },
            { "Mine, die Figuren beim Auslösen zu sich heranzieht.", "Mine that pulls figures towards it when triggered." },
            { "Springmine", "Spring Mine" },
            { "Springm.", "SpringM." },
            { "Schleudert alle in der Nähe hoch in die Luft.", "Flings everyone nearby high into the air." },
            { "Maulwurfrakete", "Mole Rocket" },
            { "Maulwurf", "Mole" },
            { "Lenkbare Rakete, die sich durch Gelände bohrt.", "Steerable rocket that drills through terrain." },
            { "Bohrgeschoss", "Drill Shell" },
            { "Bohrt sich tief ins Gelände und explodiert dort.", "Drills deep into the terrain and explodes there." },
            { "Suchschraube", "Seeker Screw" },
            { "Suche", "Seeker" },
            { "Sucht sich nach kurzer Zeit den nächsten Gegner.", "Homes in on the nearest enemy after a moment." },
            { "Feuerwerk", "Fireworks" },
            { "Feuerw.", "Firew." },
            { "Lenkbar; zerplatzt nach 1,5 s in bunte Funken, Glut fällt brennend zu Boden.", "Steerable; bursts into colourful sparks after 1.5 s, embers fall burning to the ground." },
            { "Raketensalve", "Rocket Salvo" },
            { "Salve3", "Salvo3" },
            { "Drei ungelenkte Raketen auf einmal.", "Three unguided rockets at once." },
            { "Schlangenrakete", "Snake Rocket" },
            { "Schlange", "Snake" },
            { "Extrem wendige Lenkrakete mit langem Treibstoff.", "Extremely agile guided rocket with long fuel." },
            { "Bebengranate", "Quake Grenade" },
            { "BebenG", "QuakeG" },
            { "Explodiert und lässt alle Figuren im weiten Umkreis hüpfen.", "Explodes and makes all figures in a wide area bounce." },
            { "Katapultbombe", "Catapult Bomb" },
            { "Katapult", "Catapult" },
            { "Kaum Schaden, kein Krater – aber schleudert Figuren weit weg.", "Little damage, no crater – but flings figures far away." },
            { "Teleportgranate", "Teleport Grenade" },
            { "TeleG", "TeleG" },
            { "Beamt dich dorthin, wo die Granate liegen bleibt. Zug geht weiter.", "Beams you to where the grenade comes to rest. Turn continues." },
            { "Baugranate", "Build Grenade" },
            { "BauG", "BuildG" },
            { "Wo sie liegen bleibt, entsteht ein Stahlträger. Zug geht weiter.", "A steel girder appears where it comes to rest. Turn continues." },
            { "Heilgranate", "Heal Grenade" },
            { "HeilG", "HealG" },
            { "Heilt alle Figuren im Umkreis – auch Gegner!", "Heals all figures in the area – enemies too!" },
            { "Medi-Strahl", "Medi Ray" },
            { "Medi", "Medi" },
            { "Heilstrahl: heilt die getroffene Figur.", "Healing ray: heals the figure it hits." },
            { "Waffen-Preset", "Weapon preset" },
            { "Klassisch", "Classic" },
            { "Chaos", "Chaos" },
            { "Kistenjagd", "Crate Hunt" },
            { "Alle Grundwaffen und ein paar Arsenal-Waffen von Anfang an, der Rest steckt in Kisten.", "All basic weapons and a few arsenal weapons from the start, the rest is in crates." },
            { "Nur die klassischen Waffen zu Beginn – alles Neue gibt es nur aus Kisten.", "Only the classic weapons at the start – everything new only comes from crates." },
            { "Fast alles von Anfang an dabei, mehr Kisten. Wildes Durcheinander!", "Almost everything from the start, more crates. Wild chaos!" },
            { "Nur Niete, Jetpack und ein Träger – alles andere muss man aus Kisten holen (viele Kisten).", "Only rivet, jetpack and one girder – everything else has to come from crates (lots of crates)." },
            { "Eigene Einstellung.", "Custom setting." },
            { "Start-Munition pro Team. „–“ = nicht zu Beginn. Mit „Kiste: an“ kann die Waffe trotzdem in Versorgungskisten stecken.", "Starting ammo per team. \"–\" = not at the start. With \"Crate: on\" the weapon can still be found in supply crates." },
            { "Kiste: an", "Crate: on" },
            { "Kiste: aus", "Crate: off" },
            { "Heilung!", "Healed!" },
            { "Niemand geheilt", "Nobody healed" },
            { "Gebeamt!", "Beamed!" },
            { "Kein Platz zum Beamen!", "No room to beam!" },
            { "Schießen", "Shoot" },
            { "Werfen", "Throw" },
            { "Spezial", "Special" },
            { "Bewegen", "Move" },
            { "Bauen & Heilen", "Build & Heal" },
            { "Eigene Waffen", "Custom weapons" },
            { "Selbstzerstörung", "Self-Destruct" },
            { "Letzter Ausweg: Deine Figur sprengt sich mit riesiger Explosion in die Luft.", "Last resort: your figure blows itself up in a huge explosion." },
            { "Neben die Gegner laufen, ", "Walk next to the enemies, " },
            { " = Figur sprengt sich selbst. Kostet sie das Leben!", " = figure blows itself up. Costs its life!" },
            { "FÜR DEN SCHROTT!", "FOR THE SCRAP!" },
            { "Fass werfen. Explodiert heftig, sobald es getroffen wird – eine Falle. Zug geht weiter.", "Throw a barrel. Explodes violently when hit – a trap. Turn continues." },
            { "SCHLÜRF!", "SLURP!" },
            { "Getauscht!", "Swapped!" },
            { "Daneben!", "Missed!" },
            { "Gebläse", "Blower" },
            { "Bläst Figuren, Minen und Fässer kegelförmig weg – kaum Schaden, aber ab in die Säure!", "Blows figures, mines and barrels away in a cone – little damage, but into the acid!" },

            // ---- Ausrüstung ----
            { "Panzerplatten", "Armour Plates" },
            { "130 HP statt 100, aber 20 % langsamer.", "130 HP instead of 100, but 20 % slower." },
            { "Sprungfedern", "Jump Springs" },
            { "40 % höher springen, kein Fallschaden.", "Jump 40 % higher, no fall damage." },
            { "Magnetstiefel", "Magnet Boots" },
            { "Nur 40 % Rückstoß – kaum wegzuschießen.", "Only 40 % knockback – hard to blast away." },
            { "Schrottsammler", "Scavenger" },
            { "+1 Munition auf alle begrenzten Waffen.", "+1 ammo for all limited weapons." },
            { "Turbo-Ketten", "Turbo Tracks" },
            { "50 % schneller und 3 s mehr Rückzugszeit.", "50 % faster and 3 s more retreat time." },
            { "Reaktivpanzer", "Reactive Armour" },
            { "Explosionen machen 25 % weniger Schaden.", "Explosions deal 25 % less damage." },
            { "Schwimmbojen", "Floaters" },
            { "Jeder Bot überlebt einmal die Säure (rausgeschleudert, −25 HP).", "Each bot survives the acid once (thrown out, −25 HP)." },
            { "Ingenieur", "Engineer" },
            { "+2 Stahlträger und 50 % mehr Jetpack-Treibstoff.", "+2 steel girders and 50 % more jetpack fuel." },
            { "Fallschirm", "Parachute" },
            { "Öffnet sich bei schnellem Fall: sanft landen, kein Fallschaden.", "Opens when falling fast: soft landing, no fall damage." },
            { "Selbstreparatur", "Self-Repair" },
            { "Zu Beginn jedes eigenen Zugs +8 HP für alle Figuren des Teams.", "At the start of each own turn +8 HP for all of the team's figures." },
            { "Rachesprengsatz", "Revenge Charge" },
            { "Zerstörte Figuren explodieren doppelt so heftig.", "Destroyed figures explode twice as hard." },

            // ---- Bedienhilfe (Defs.HowTo, wird zusammengesetzt) ----
            { "Shift/Linksklick", "Shift/left-click" },
            { "Zielen hoch/runter", "Aim up/down" },
            { "W/S oder Maus", "W/S or mouse" },
            { "In die Welt tippen = Position, Drehen +/-", "Tap the world = position, rotate +/-" },
            { "Maus = Position, W/S = drehen", "Mouse = position, W/S = rotate" },
            { "Shift/Klick = bauen", "Shift/click = build" },
            { ". Rot = geht hier nicht.", ". Red = not possible here." },
            { " halten = Schub nach oben, ", " hold = thrust upwards, " },
            { " = lenken, ", " = steer, " },
            { "Springen", "Jump" },
            { "Leertaste", "Space" },
            { " = aus.", " = off." },
            { " = Richtung, ", " = direction, " },
            { " = losbrennen. Brennt sich ca. 2,5 s durch.", " = start burning. Burns through for about 2.5 s." },
            { "Tippen oder < > / hoch/runter", "Tap or < > / up/down" },
            { "Maus oder WASD", "Mouse or WASD" },
            { " = Ziel, ", " = target, " },
            { "Richtung-Knopf", "Side button" },
            { " = von links/rechts, ", " = from left/right, " },
            { "Shift/Klick", "Shift/click" },
            { "Direkt neben den Gegner stellen, in seine Richtung schauen, ", "Stand right next to the enemy, face them, " },
            { " = sofort reparieren.", " = repair instantly." },
            { " = Blitz auf den nächsten Gegner (max. Reichweite beachten).", " = lightning at the nearest enemy (mind the max. range)." },
            { " zielen, ", " aim, " },
            { " = sofort schießen.", " = shoot instantly." },
            { " = Haken schießen. Trifft er Gelände, zieht dich die Winde hin. ", " = shoot the hook. If it hits terrain, the winch pulls you there. " },
            { " = loslassen.", " = let go." },
            { " = bohren. Geht ca. 2 s senkrecht nach unten, Figuren darunter nehmen Schaden.", " = drill. Goes straight down for about 2 s, figures below take damage." },
            { "In die Welt tippen", "Tap the world" },
            { ". Rot = kein Platz.", ". Red = no room." },
            { " = Druckluftstoß (Reichweite ca. 10 Figuren).", " = air blast (range about 10 figures)." },
            { " halten = Kraft aufladen, loslassen = feuern.", " hold = charge power, release = fire." },
            { " = feuern.", " = fire." },
            { " Im Flug mit ", " Steer in flight with " },
            { " lenken.", "." },
            { " Beendet den Zug nicht.", " Does not end the turn." },

            // ---- Punkte & Titel ----
            { "Punkte", "Points" },
            { "Gesamtwertung dieser Lobby", "Lobby standings" },
            { "Noch keine Teams.", "No teams yet." },
            { " Pkt.", " pts" },
            { " Siege", " wins" },
            { "  – Führung", "  – leading" },
            { "  – Sieg", "  – win" },
            { "Letztes Match", "Last match" },
            { "Nach jedem Match steht hier, wer wofür wie viele Punkte bekommen hat.", "After each match you can see here who got how many points for what." },
            { "Summe ", "Total " },
            { "Abschüsse ", "Kills " },
            { "Sieg → +", "Win → +" },
            { "Überlebende ", "Survivors " },
            { "Kisten ", "Crates " },
            { "Eigenschaden ", "Self damage " },
            { "eigene Figuren erledigt ", "own figures destroyed " },
            { "Schaden ", "Damage " },
            { "keine Punkte", "no points" },
            { "Titel", "Titles" },
            { "Scharfschütze", "Sharpshooter" },
            { "Terminator", "Terminator" },
            { "Eigentor-König", "Own-Goal King" },
            { "Säure-Taucher", "Acid Diver" },
            { "Kistenjäger", "Crate Hunter" },
            { "Unkaputtbar", "Unbreakable" },
            { "Pazifist", "Pacifist" },
            { " Abschüsse", " kills" },
            { " Eigenschaden", " self damage" },
            { " ertrunken", " drowned" },
            { " Kisten", " crates" },
            { " überlebt", " survived" },

            // ---- Kisten ----
            { "Versorgung!", "Supply drop!" },
            { "Erste Hilfe +", "First aid +" },
            { "Leere Kiste!", "Empty crate!" },
            { "Kiste kaputt!", "Crate destroyed!" },

            // ---- Robo-Werkstatt ----
            { "Robo-Werkstatt", "Robo workshop" },
            { "Werkstatt zu", "Close workshop" },
            { "Kopf", "Head" },
            { "Augen", "Eyes" },
            { "Hut", "Hat" },
            { "Antenne", "Antenna" },
            { "Aufkleber", "Sticker" },
            { "Zufällig", "Random" },
            { "      Gilt für alle Figuren des Teams und wird für die nächste Lobby gemerkt.", "      Applies to all of the team's figures and is remembered for the next lobby." },
            { "Kasten", "Box" },
            { "Kuppel", "Dome" },
            { "Röhre", "Tube" },
            { "Eimer", "Bucket" },
            { "Schädel", "Skull" },
            { "Visier", "Visor" },
            { "Kulleraugen", "Googly eyes" },
            { "Zyklop", "Cyclops" },
            { "Böse", "Angry" },
            { "Brille", "Goggles" },
            { "Herzchen", "Hearts" },
            { "Kein Hut", "No hat" },
            { "Zylinder", "Top hat" },
            { "Bauhelm", "Hard hat" },
            { "Krone", "Crown" },
            { "Partyhut", "Party hat" },
            { "Cowboyhut", "Cowboy hat" },
            { "Pudelmütze", "Bobble hat" },
            { "Kochtopf", "Cooking pot" },
            { "Wikingerhelm", "Viking helmet" },
            { "Propellermütze", "Propeller cap" },
            { "Heiligenschein", "Halo" },
            { "Kugel", "Ball" },
            { "Keine", "None" },
            { "Doppelt", "Double" },
            { "Blinklicht", "Blinker" },
            { "Kein Aufkleber", "No sticker" },
            { "Streifen", "Stripes" },
            { "Stern", "Star" },
            { "Totenkopf", "Skull" },
            { "Flammen", "Flames" },
            { "Herz", "Heart" },
            { "Schachbrett", "Checkers" },

            // ---- Countdown & Teamreihenfolge ----
            { "dran: ", "playing: " },
            { "als Nächstes: ", "next: " },
            { "BEREIT MACHEN", "GET READY" },

            // ---- Zusätzliche Bausteine ----
            { "Mod", "Mod" },
            { "Waffe", "Weapon" },
            { "Spieler", "Player" },
            { " HP", " HP" },
            { " px", " px" },
        };
    }

    /// <summary>
    /// Übersetzende Hülle um <see cref="UnityEngine.GUILayout"/> für alle Dateien im Namespace Clunks:
    /// Label- und Button-Texte laufen automatisch über <see cref="Loc.T"/>. Eingabefelder bleiben unverändert.
    /// </summary>
    public static class GUILayout
    {
        public static void Label(string text, params GUILayoutOption[] o) => UnityEngine.GUILayout.Label(Loc.T(text), o);
        public static void Label(string text, GUIStyle s, params GUILayoutOption[] o) => UnityEngine.GUILayout.Label(Loc.T(text), s, o);
        public static bool Button(string text, params GUILayoutOption[] o) => UnityEngine.GUILayout.Button(Loc.T(text), o);
        public static bool Button(string text, GUIStyle s, params GUILayoutOption[] o) => UnityEngine.GUILayout.Button(Loc.T(text), s, o);

        public static string TextField(string t, int max, GUIStyle s, params GUILayoutOption[] o) => UnityEngine.GUILayout.TextField(t, max, s, o);
        public static string TextArea(string t, GUIStyle s, params GUILayoutOption[] o) => UnityEngine.GUILayout.TextArea(t, s, o);

        public static void BeginHorizontal(params GUILayoutOption[] o) => UnityEngine.GUILayout.BeginHorizontal(o);
        public static void EndHorizontal() => UnityEngine.GUILayout.EndHorizontal();
        public static void BeginVertical(params GUILayoutOption[] o) => UnityEngine.GUILayout.BeginVertical(o);
        public static void EndVertical() => UnityEngine.GUILayout.EndVertical();
        public static void BeginArea(Rect r) => UnityEngine.GUILayout.BeginArea(r);
        public static void EndArea() => UnityEngine.GUILayout.EndArea();
        public static Vector2 BeginScrollView(Vector2 p, params GUILayoutOption[] o) => UnityEngine.GUILayout.BeginScrollView(p, o);
        public static Vector2 BeginScrollView(Vector2 p, bool h, bool v, params GUILayoutOption[] o) => UnityEngine.GUILayout.BeginScrollView(p, h, v, o);
        public static void EndScrollView() => UnityEngine.GUILayout.EndScrollView();
        public static void Space(float px) => UnityEngine.GUILayout.Space(px);
        public static void FlexibleSpace() => UnityEngine.GUILayout.FlexibleSpace();
        public static GUILayoutOption Width(float w) => UnityEngine.GUILayout.Width(w);
        public static GUILayoutOption Height(float h) => UnityEngine.GUILayout.Height(h);
    }
}
