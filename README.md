# Clunks – Schrottplatz-Roboter-Artillerie

Rundenbasiertes 2D-Artilleriespiel im Stil von Worms. Optik: 2.5D mit Tiefenebenen.
Gespielt wird im LAN, online per Code (PC und Handy gemischt) oder per Hot-Seat an einem Gerät.

## Projekt öffnen

1. **Unity Hub → Add → Add project from disk** → diesen Ordner wählen.
   Gebaut für **Unity 6 (6000.0 LTS oder neuer)**. Fragt der Hub nach der Version,
   einfach dein installiertes Unity 6 wählen.
2. Beim ersten Öffnen installiert Unity die Pakete aus `Packages/manifest.json`
   (Netcode for GameObjects 2.11, Input System 1.20, Multiplayer Services 2.5). Fragt Unity, ob das neue Input System
   aktiviert werden soll: **Ja** oder **Nein** gehen beide, der Code unterstützt beide.
3. Das Editor-Script legt automatisch `Assets/Scenes/Main.unity` an, trägt die Szene
   in die Build-Liste ein und stellt Querformat und Android-Internetrecht ein.
   Falls nicht: Menü **Clunks → Projekt einrichten**.
4. **Play** drücken. Es gibt keine Prefabs und keine Szenen-Objekte: Alles wird von
   `Bootstrap.cs` zur Laufzeit erzeugt, auch die Grafiken.

## Spielmodi

| Modus | So geht's |
|---|---|
| **Online** | *Online-Spiel hosten* erzeugt einen Code (z. B. `K7Q2XP`). Die anderen geben ihn unter *Online → Beitreten* ein. Das läuft über Unity Relay, also ohne eigenen Server und ohne Portfreigabe (Einrichtung siehe unten). |
| **LAN-Party** | Ein Gerät wählt *LAN-Spiel hosten*. Die anderen wählen *LAN-Spiele suchen* (UDP-Broadcast) oder *IP direkt*. |
| **Hot-Seat** | *Lokal (Hot-Seat)*: komplett offline, ganz ohne Netzwerk, also auch im Browser. Bis zu 16 Teams teilen sich ein Gerät. |
| **Browser** | WebGL-Build: Online per Code und Hot-Seat funktionieren. LAN-Suche und direkte IP gehen im Browser technisch nicht. |
| **Gemischt** | Der Host kann zusätzlich lokale Teams anlegen, während andere per LAN mitspielen. |
| **Zuschauer** | *Zuschauen* neben *Beitreten* (Code, LAN-Liste, Einladungslink) oder in der Lobby *Nur zuschauen*. Zuschauer haben kein Team, auf sie wird beim Start nicht gewartet, und sie belegen keinen der 16 Team-Plätze (online bis zu 16 zusätzlich). Auch der Host kann zuschauen. Wer während eines Matches beitritt, sieht zu und spielt ab dem nächsten Match mit. |
| **Gemeinsames Team** | Mehrere Spieler können ein Team teilen und wechseln sich Zug für Zug ab. Online/LAN: in der Lobby bei einem Team auf *Beitreten* (zurück mit *Eigenes Team*). Am selben Gerät: Namen eintippen und beim Team auf *+ Spieler*. |

Ports: **UDP 7777** (Spiel) und **UDP 47777** (LAN-Suche). Beim ersten Hosten unter Windows
die Firewall-Abfrage bestätigen.

## Steuerung

| Aktion | PC | Handy (Touch) |
|---|---|---|
| Laufen | A / D oder Pfeiltasten | < > unten links |
| Zielen | W / S oder Maus bewegen | Ziel-Stick links über den Lauf-Knöpfen: Richtung ziehen. Je weiter weg der Finger, desto feiner |
| Feuern (halten = Kraft) | Shift oder linke Maustaste halten | FEUER halten |
| Springen / Rückwärtssalto | Leertaste (oder Enter), 2× schnell = Salto | Springen, 2× = Salto |
| Waffe | **Rechtsklick** öffnet die Waffenauswahl, dann Mausrad oder Klick. Alternativ 1–9, 0, Q/E | „Waffen“-Knopf, dann tippen |
| Stahlträger | Maus = Position, W/S drehen, Shift/Klick = bauen | tippen oder Ziel-Stick, Drehen +/-, BAUEN |
| Luftschlag | Maus oder WASD = Ziel, Leertaste = von links/rechts, Shift/Klick = abwerfen | tippen oder Ziel-Stick, Richtung, ABWERFEN |
| Jetpack | Shift halten = Schub, A/D lenken, Leertaste = aus | SCHUB halten, < > lenken |
| Kamera | Mausrad (bei geschlossener Waffenauswahl) oder Numpad +/- zoomen, rechte Maustaste ziehen | 1 Finger ziehen, 2 Finger zoomen |
| Menü | Esc | Menü oben rechts |

Jeder Zug startet ohne Waffe in der Hand.

**Handy:** Das Spiel läuft im Querformat. Textfelder öffnen einen eigenen Eingabedialog am oberen Rand, den die Tastatur nicht verdeckt. Listen lassen sich mit dem Finger verschieben.

## Eigener Flair und Taktik

**Angriff**
- **Nietenkanone** (∞): Bolzen, der bei Kontakt explodiert. Der Wind lenkt ihn ab.
- **Schrottgranate** (3×): springt herum und explodiert nach 3 Sekunden.
- **Magnetbombe** (2×): wird vom nächsten gegnerischen Bot angezogen.
- **Magnetmine** (2×): haftet am Boden und bleibt über mehrere Runden liegen. Sie wird nach 1,5 s scharf.
- **Ölfass** (1×): ein geworfenes Fass. Es explodiert heftig, sobald es getroffen wird oder eine Explosion in der Nähe ist. Der Zug geht danach weiter.
- **Funkenschrot** (2×): 5 Sofort-Kugeln mit kurzer Reichweite.
- **Tesla-Spule** (1×): Blitz, der auf bis zu 4 Bots überspringt, auch auf eigene.
- **Hydraulikhammer** (2×): Nahkampf mit kräftigem Rückstoß.
- **Luftschlag** (1×): Ziel direkt wählen. 5 Bomben fliegen schräg von links oder rechts ein, der Wind versetzt sie leicht.
- **Reparaturkit** (1×): repariert 35 HP.
- **Druckluftgebläse** (1×): bläst Figuren, Minen und Fässer kegelförmig weg. Kaum Schaden, aber ideal, um Gegner in die Säure zu pusten.
- **Gummiflummi** (2×): hüpft wie verrückt und explodiert nach 6 Aufprallern (oder 6 s). Wo genau, weiß keiner.
- **Sogbombe** (2×): zündet nach 3 s, saugt alle Figuren und losen Objekte in der Nähe heran und knallt dann.
- **Tauschstrahl** (1×): sofortiger Strahl; trifft er eine Figur, tauscht ihr die Plätze.
- **Schrottbeben** (1×): alle Figuren auf der Karte hüpfen wild durcheinander (auch deine), Gegner nehmen 10 Schaden.
- **Lauf-Robo** (1×): kleiner Robo mit Sprengladung läuft los, klettert Stufen hoch, springt über Wände (dreht nach ein paar Fehlversuchen um) und explodiert beim ersten Kontakt oder nach 7 s.
- **Selbstzerstörung** (1×): die eigene Figur sprengt sich mit großer Explosion (70 Schaden, großer Radius) in die Luft. Zählt nicht als Eigentor.

**Werkzeuge** (beenden den Zug nicht)
- **Stahlträger** (3×): ein Träger in 15°-Schritten. Er ist Brücke, Deckung und Treppe nach oben in einem.
- **Raketenrucksack** (2×): ca. 4 s Flugzeit.
- **Schneidbrenner** (2×): frisst sich 2,5 s in Zielrichtung durchs Gelände. Figuren im Weg nehmen Schaden und werden weggeschleudert.
- **Seilwinde** (3×): Haken ins Gelände schießen, die Winde zieht dich hin. Leertaste lässt los.
- **Bohrer** (2×): bohrt sich ca. 2 s senkrecht nach unten, auch durch Figuren darunter.
- **Teleporter** (1×): Ziel wie beim Luftschlag wählen und hinbeamen, solange dort Platz ist (grüner Ring).

**Ausrüstung** (pro Team in der Lobby wählbar)
- **Panzerplatten**: 130 HP, aber langsamer.
- **Sprungfedern**: höhere Sprünge, kein Fallschaden.
- **Magnetstiefel**: nur 40 % Rückstoß.
- **Schrottsammler**: +1 Munition auf alle begrenzten Waffen.
- **Turbo-Ketten**: schneller, 3 s mehr Rückzugszeit.
- **Reaktivpanzer**: 25 % weniger Explosionsschaden.
- **Schwimmbojen**: Jeder Bot überlebt einmal die Säure, wird rausgeschleudert und verliert 25 HP.
- **Ingenieur**: +2 Stahlträger, 50 % mehr Jetpack-Treibstoff.
- **Fallschirm**: öffnet sich bei schnellem Fall. Sanft landen, kein Fallschaden.
- **Selbstreparatur**: zu Beginn jedes eigenen Zugs +8 HP für alle Figuren des Teams.
- **Rachesprengsatz**: zerstörte Figuren explodieren doppelt so heftig.

**Karten** (jede Partie neu generiert)
- **Hügel**: klassische Schrotthügel mit Höhlen, Autowracks und Trägern.
- **Inseln**: mehrere Schrottinseln, dazwischen Säure.
- **Höhle**: mit Decke und Tropfsteinen. Der Luftschlag kommt da kaum durch.
- **Canyon**: Terrassen, tiefe Schluchten und hohe Türme.
- Der Host wählt in der Lobby eine Karte oder *Zufall*.

**Welten** (Optik, unabhängig von der Kartenform)
- **Schrottplatz**: Schrottblöcke, Kräne, Abendhimmel, grüne Säure.
- **Rostwüste**: Sandsteinschichten, Dünen und Ruinen, gleißende Sonne.
- **Eisfabrik**: Eisschollen mit Rissen, Schnee, kalte Nacht, Kühlmittel statt Säure.
- **Dschungelruine**: Erde, Steine, Moos und Wurzeln, Bäume und Tempel, violetter Giftschlamm.
- **Gießerei**: Basalt mit glühenden Adern, Vulkane, roter Himmel, Lava.
- **Neonstadt**: Betonblöcke mit Fenstern und Leuchtstreifen, Skyline, Giftbrühe.
- Der Host wählt in der Lobby unter *Welt* eine davon oder *Zufall*.

**Host-Einstellungen** in der Lobby:
- Tab *Regeln*: Figuren pro Team (1–6), Leben pro Figur (1, 25, 50, 100, 150, 200), Zugzeit und Sudden Death (nach Runde X). Dazu der Säure-Anstieg, die Welt, die Karte, die Kartengröße (Winzig, Klein, Mittel, Groß, Riesig), Wind und Schaden.
- Tab *Waffen & Ausrüstung*: Munition jeder Waffe (aus, 1–9, ∞) und welche Ausrüstungen erlaubt sind.
- Tab *Mod (JSON)*: siehe unten.

**Gelände**
- **Stahl** (Autowracks, Träger) hält Explosionen besser aus als Schrotthaufen.
- **Säure** (Batteriesäure statt Wasser) ist tödlich. Im **Sudden Death** steigt sie nach jeder vollen Runde, also wenn jedes Team einmal dran war. Das passiert sichtbar für alle, erst danach ist der nächste Spieler dran.
- Links und rechts gibt es keine Wände. Wer über den Kartenrand geschubst wird, fällt in die Säure.
- Zerstörte Bots explodieren, Kettenreaktionen sind also möglich.
- Der Lebensbalken jedes Teams ist in Abschnitte pro Figur geteilt.

## Architektur

```
Assets/Clunks/Scripts
  Bootstrap.cs     Start ohne Szenen-Setup
  Game.cs          Ablauf, Verbindung, Eingaben, Kamera-Steuerung
  GameTouch.cs     Handy: Ziel-Stick, Knopf-Anordnung, Texteingabe, Wischen in Listen
  NetSync.cs       Mitspieler: Empfangspuffer und Vorhersage der eigenen Figur
  BotPhysics.cs    Bewegung der Figuren (Host und Vorhersage nutzen dieselbe)
  GameUi.cs        Menüs, Lobby, HUD, Touch-Buttons (IMGUI, auflösungsunabhängig)
  Server.cs        Host-autoritative Simulation: Physik, Waffen, Runden, Lobby
  WorldState.cs    Spielzustand + Snapshot-Serialisierung
  ScrapTerrain.cs  pixelgenaues zerstörbares Terrain, deterministisch aus Seed
  Net.cs           Netcode for GameObjects (nur Named Messages, keine Prefabs)
  LanDiscovery.cs  UDP-Broadcast-Suche
  WorldView.cs     Darstellung von Bots, Projektilen, Zielhilfen
  Backdrop.cs      Himmel, Parallax-Ebenen, Säure, Staub (Tiefenwirkung)
  Fx.cs            gepooltes Partikelsystem
  ProcTex.cs       prozedural erzeugte Sprites
  InputBridge.cs   Input System (neu) und Input Manager (alt)
  Defs.cs          alle Balancing-Werte
```

- Der **Host** simuliert alles mit 60 Hz und schickt 20 Snapshots pro Sekunde.
  Clients senden nur ihre Eingaben.
- Das **Terrain** entsteht auf jedem Gerät aus demselben Seed. Danach werden nur
  ganzzahlige Explosionen übertragen, deshalb bleiben alle Geräte bitgenau synchron.
- **Balancing** steht komplett in `Defs.cs` (Schaden, Munition, Schwerkraft, Zugzeit …).

## Mod-Werkstatt: eigene Waffen bauen

In der Lobby im Tab **Werkstatt** (nur der Host kann bearbeiten):
1. **+ Neue Waffe** oder **+ Vorlage Lenkrakete** wählen.
2. **Verhalten** festlegen:

   | Verhalten | Wirkung |
   |---|---|
   | Geschoss | explodiert beim Aufprall |
   | Granate | springt, Zünder |
   | Rakete | im Flug mit A/D bzw. < > lenkbar, solange Treibstoff da ist |
   | Zielsuchend | fliegt zum nächsten Gegner |
   | Mine | bleibt liegen, zündet bei Annäherung |
   | Strahl | sofortiger Laser bis zum ersten Treffer |

3. **Werte** einstellen: Munition, Schaden, Radius, Geschwindigkeit, Schwerkraft, Wind, Zünder, Abprall, Lenkbarkeit, Treibstoff, Splitter (Cluster) und ob die Waffe den Zug beendet.
4. **Design** im 12×12-Pixel-Raster malen. Das Symbol erscheint in der Waffenleiste, in der Hand der Figur und als Geschoss.
5. **Speichern**. Die Waffe landet im Regelwerk und wird an alle Mitspieler übertragen. Sie steckt auch im Mod-JSON und lässt sich darüber mit anderen teilen.

Alle eingebauten Waffen haben eigene Symbole. Die aktive Figur hält immer die gewählte Waffe in der Hand.

## Mods per JSON (ohne Dateien)

Mods bestehen aus **einzelnen JSON-Abschnitten**, nicht aus einem großen JSON. In der Lobby im Tab **Mod (JSON)** steht links die Liste der Abschnitte, rechts bearbeitest du den ausgewählten:
- **Regeln**: Name der Mod, Schwerkraft, Laufgeschwindigkeit, Sprungkraft, Fallschaden, Schaden, Rückstoß, Wind, Rückzugszeit, Leben, Zugzeit, Figuren und Sudden Death.
- **Karte**: Größe, Stil, Welt (`theme`), Hügeligkeit, Grundhöhe sowie die Anzahl der Höhlen, Wracks, Träger und Türme. Dazu Säure-Start und -Anstieg.
- **Ausrüstung**: welche Ausrüstungen erlaubt sind.
- **Waffe: …**: ein Abschnitt je eingebauter Waffe mit `ammo`, `damage`, `radius`, `speed` und `fuse`. Was die Werte je Waffe bedeuten, steht in `ModConfig.cs`.
- **Eigene: …**: ein Abschnitt je eigener Waffe, also das, was die Werkstatt erzeugt, inklusive Pixel-Icon.
- **+ Neue eigene Waffe**: eine Vorlage. Bearbeiten oder eine fremde Waffe einfügen und „Übernehmen“ fügt sie hinzu (maximal 8).

Knöpfe:
- **Kopieren** und **Einfügen** tauschen einen Abschnitt über die Zwischenablage aus, etwa per Chat oder Discord.
- **Übernehmen** (Host) prüft den Abschnitt und schickt ihn an alle Mitspieler.
- **Abschnitt zurücksetzen** stellt Standardwerte her. Bei eigenen Waffen gibt es stattdessen **Waffe löschen** und **Als neue Waffe** (Kopie anlegen).

Beispiel für den Abschnitt **Regeln** („Mondschrott“):
```json
{ "modName": "Mondschrott", "gravity": 250, "jump": 1.4 }
```
Werte, die in einem Abschnitt fehlen, bleiben unverändert. Zu große Werte werden automatisch begrenzt.

## Browser-Version (WebGL)

1. In Unity unter **File → Build Profiles** die Plattform **Web** wählen und **Switch Platform** klicken.
2. **Build** ausführen. Heraus kommt ein Ordner mit `index.html`.
3. Den Ordner auf einen beliebigen Webserver legen, etwa einen Nginx-Container. Das Setup-Script stellt Gzip mit Fallback ein, deshalb sind keine besonderen Server-Header nötig.

Im Browser gibt es **Online per Code** (Relay über WebSockets) und **Hot-Seat**. Browser-Spieler und PC-Spieler können gemeinsam in einer Online-Partie spielen.

Als Host im Browser gibt es in der Lobby **„Link kopieren“**: Der Link öffnet die Spielseite mit `?join=CODE`, Mitspieler treten damit direkt bei. Wer zum ersten Mal kommt, bekommt einen kleinen Dialog mit Namensfeld, „Beitreten“ und „Abbrechen“.

**Streamer-freundlich:** Der Online-Code ist in der Lobby verdeckt und lässt sich per Klick auf „Zeigen“ einblenden. Kopieren geht auch verdeckt. Wer per Link beitritt, bei dem verschwindet `?join=…` sofort aus der Adresszeile, und auch beim Verbinden wird der Code nirgends angezeigt. Die Seite nutzt die eigene Vorlage `Assets/WebGLTemplates/Clunks` (Vollbild, dunkelgrauer Hintergrund, Vollbild-Knopf).

## Punkte, Titel und Kisten

- **Bis zu 16 Teams** pro Lobby, online, im LAN oder im Hot-Seat.
- **Lobby-Punkte:** Nach jedem Match rechnet der Host ab:
  - Schaden an Gegnern +1 pro HP, Abschuss +30, Sieg +100, jede überlebende Figur +10, eingesammelte Kiste +5.
  - Eigenschaden −1 pro HP, eigene Figur selbst erledigt −30.
  - Die Aufschlüsselung erscheint am Spielende und im Lobby-Tab **Punkte**, zusammen mit der Gesamtwertung aller Matches dieser Lobby.
- **Titel:** Scharfschütze (meister Schaden), Terminator (meiste Abschüsse), Eigentor-König, Säure-Taucher, Kistenjäger, Unkaputtbar und Pazifist.
- **Explosionsfässer** liegen schon zu Beginn auf der Karte. Die Menge steht im Mod-Abschnitt *Karte* (`barrels`, 0 = keine).
- **Versorgungs- und Erste-Hilfe-Kisten** fallen zu Beginn mancher Züge am Fallschirm herab:
  - Sie landen nie über der Säure, auch nicht in Höhlen unter der Decke.
  - Einsammeln geht durch Hinlaufen. Versorgung gibt +1 oder +2 Munition für eine zufällige Waffe, Erste Hilfe +30 HP.
  - Explosionen zerstören Kisten.
  - Chance und Heilung stehen im Abschnitt *Regeln* (`crateChance`, `crateHeal`).

## Ablauf und Übersicht

- **Karten-Editor** (Hauptmenü): Gelände malen (Erde, Stahl, Gummi, Radierer, Pinselgröße), Startpunkte, Fässer und Minen setzen, Größe und Welt wählen, Rückgängig (Strg+Z), Zufallskarte als Vorlage, flacher Boden, Speichern/Laden (auch im Browser) und Teilen per Karten-Code. In der Lobby wählt der Host unter „Eigene Karte“ eine gespeicherte Karte – sie wird mit dem Regelwerk an alle verteilt. Startpunkte werden zufällig verteilt, fehlen welche, wird frei gesucht.
- **Feuer:** Napalmkanister, Altölbombe, Feuerwerk, Plasmawerfer, Mini-Atombombe, Schneidlaser und das Ölfass hinterlassen Flammen. Die kriechen als „Feuerschlangen“ über den Boden statt zu explodieren, brennen das Gelände ganz leicht weg, versengen Figuren (kleiner Schaden) und zünden Fässer und Minen. Für eigene Waffen: Feld `fire` (Anzahl Flammen).
- **Arsenal: 30 Extra-Waffen** (Bolzensalve, Präzisionslaser, Nagelpistole, Plasmawerfer, Schockwelle, Kanonenkugel, Schneidlaser, Dreifach-Flummi, Napalmkanister, Streubombe, Klebebombe, Altölbombe, Quietsche-Ente, Luftballon-Bombe, Mini-Atombombe, Konfettibombe, Sogmine, Springmine, Maulwurfrakete, Bohrgeschoss, Suchschraube, Feuerwerk, Raketensalve, Schlangenrakete, Bebengranate, Katapultbombe, Teleportgranate, Baugranate, Heilgranate, Medi-Strahl). Sie laufen über den Waffen-Baukasten und sind in ihre Gruppen einsortiert.
- **Waffen-Presets** in der Lobby (Tab „Waffen“): Standard, Klassisch, Chaos, Kistenjagd. Pro Waffe lassen sich Start-Munition und „Kiste: an/aus“ einstellen. Start-Munition „–“ heißt: nicht zu Beginn, aber (wenn „Kiste: an“) in Versorgungskisten.
- **Waffenleiste zeigt nur, was man gerade hat** (Munition > 0 oder unbegrenzt) – Waffen aus Kisten tauchen dann automatisch auf.
- **Neue Baukasten-Felder** für eigene Waffen (per Mod-JSON): group, desc, crates, count, spread, bounces, splitTime, knock (negativ = heranziehen), carve, heal, drill, teleport, girder, quake.
- **Waffenleiste in festen Gruppen:** Schießen, Werfen, Spezial, Bewegen, Bauen & Heilen, dann eigene Mod-Waffen – jede Gruppe in einer eigenen Zeile mit Beschriftung, immer in derselben Reihenfolge. Q/E und das Mausrad blättern in dieser Reihenfolge.
- **Keine Waffe zu Zugbeginn:** Jeder Zug startet ohne Waffe in der Hand, ebenso nach Jetpack, Brenner, Bohrer und Seilwinde. Ein Klick (z. B. ins Browserfenster) schießt also nicht versehentlich, sondern öffnet die Waffenauswahl.
- **Netzwerk:** Der Host schickt 30x pro Sekunde kompakte Zustandspakete (höchstens 960 Byte, passt in ein Netzwerkpaket). Staut es sich bei einem Mitspieler, bekommt nur er vorübergehend weniger Pakete statt einer wachsenden Warteschlange. Mitspieler berechnen ihre eigene Figur sofort selbst voraus (`NetSync.cs`, `BotPhysics.cs`), Zielen und Aufladen passieren lokal, und beim Schuss werden Winkel und Stärke exakt übertragen. Schwankungen gleicht ein kleiner Puffer aus (höchstens 120 ms). Mitspieler sehen ihren Ping zum Host.
- **Bereit vor dem Start:** Jeder Mitspieler drückt in der Lobby „Bereit“. Bei jedem Namen steht „bereit“ oder „nicht bereit“. Der Host kann erst starten, wenn alle bereit sind; nach jedem Spiel wird das zurückgesetzt. Spieler am Host-Gerät zählen automatisch als bereit.
- **Splittergranate** ist standardmäßig dabei (als eigene Waffe in den Mods, abschaltbar): springt, explodiert nach 3 s und verstreut 6 Splitter.
- **3-2-1 vor jedem Zug:** Die Kamera zoomt schon auf die Figur, die gleich dran ist. Erst nach dem Countdown läuft die Zugzeit und man kann steuern. Fällt gerade eine Kiste, wird sie vorher kurz gezeigt.
- **Gemeinsame Teams im HUD:** Unter dem Team stehen alle Spieler in Zugreihenfolge, „dran: Anna > Ben“ bzw. „als Nächstes: Ben > Anna“.
- **Minikarte** unten links: Gelände, Flüssigkeit, Kisten, alle Figuren als farbige Pins (die aktive blinkt) und der aktuelle Bildausschnitt. Klicken oder Tippen schwenkt die Kamera dorthin. Solange die Waffenleiste offen ist, wird sie ausgeblendet.

## Robo-Werkstatt

Im Lobby-Tab *Teams* öffnet **Robo-Werkstatt** beim eigenen Team einen Baukasten mit Vorschau. Aus fertigen Teilen setzt du das Aussehen aller deiner Figuren zusammen:
- **Kopf:** Kasten, Kuppel, Röhre, Eimer, Schädel
- **Augen:** Visier, Kulleraugen, Zyklop, Böse, Brille, Herzchen
- **Hut:** Zylinder, Bauhelm, Krone, Partyhut, Cowboyhut, Pudelmütze, Kochtopf, Wikingerhelm, Propellermütze, Heiligenschein
- **Antenne:** Kugel, keine, doppelt, Blinklicht
- **Aufkleber:** Streifen, Stern, Totenkopf, Flammen, Herz, Schachbrett

„Zufällig“ würfelt ein Aussehen aus. Das Spiel merkt sich das Design und setzt es in der nächsten Lobby automatisch wieder ein.

## Sprache

Clunks gibt es auf **Deutsch und Englisch**. Standardmäßig richtet sich die Sprache nach dem Browser bzw. dem System: Deutsch bei deutscher Einstellung, sonst Englisch. Im Hauptmenü schaltet der Knopf **„Sprache“** zwischen *automatisch*, *Deutsch* und *English* um. Die Wahl bleibt gespeichert. Die Übersetzungen stehen in `Assets/Clunks/Scripts/Loc.cs`.

## Ton

Musik und Effekte werden beim Start prozedural erzeugt, es gibt keine Audiodateien. Unter **Audio** im Hauptmenü und im Pausenmenü (Esc) lassen sich Musik und Effekte getrennt an- und ausschalten und in 10-%-Schritten regeln. Die Einstellungen bleiben gespeichert.

## Online-Spiel einrichten (einmalig, kostenlos)

Online läuft über **Unity Relay**. Der Host baut eine Verbindung zu Unitys Relay-Server auf, die Mitspieler treten per Code bei. Du brauchst keinen eigenen Server und keine Portfreigabe.

1. In Unity oben rechts mit deinem Unity-Konto anmelden.
2. **Edit → Project Settings → Services**: Projekt mit einem Unity-Cloud-Projekt verknüpfen (neu anlegen oder vorhandenes wählen).
3. Auf **cloud.unity.com** in diesem Projekt **Multiplayer → Relay** aktivieren. Kleine Spielerzahlen sind im kostenlosen Kontingent enthalten.
4. Fertig. *Online-Spiel hosten* zeigt dann den Code in der Lobby, mit Knopf zum Kopieren.

Ohne diese Einrichtung meldet das Spiel beim Online-Hosten einen Fehler. LAN, IP und Hot-Seat funktionieren trotzdem.

Alternative ohne Unity-Konto: Alle Spieler installieren **Tailscale**, **ZeroTier** oder **Radmin VPN**, und man verbindet sich per *Direkt per IP* über die VPN-IP des Hosts. Ein Cloudflare-Tunnel funktioniert nicht, weil das Spiel UDP nutzt.

## Auf GitHub hochladen und automatisch bauen

Im Ordner `.github/workflows/build.yml` steht ein Workflow, der komplett auf GitHub-Servern baut. Unity wird dort mit den **Buildalon**-Actions installiert und mit deinem Unity-Konto (Personal reicht) aktiviert, eine Lizenzdatei ist nicht nötig. Er erzeugt:

| Plattform | Datei | Signatur |
|---|---|---|
| Windows | `Clunks-<ver>-windows-x64.zip` | festes Code-Signing-Zertifikat (osslsigncode) |
| Android | `Clunks-<ver>-android.apk` | fester Keystore |
| macOS | `Clunks-<ver>-macos.zip` | ad-hoc, oder Developer ID und Notarisierung, falls Apple-Secrets gesetzt sind |
| Linux | `Clunks-<ver>-linux-x64.tar.gz` | `SHA256SUMS.txt`, optional GPG-signiert |
| Browser | `Clunks-<ver>-web.zip` | – |
| Docker | `ghcr.io/<du>/clunks:<ver>` (amd64 + arm64) | – |

### 1. Repo anlegen (einmalig, im Projektordner)
```powershell
cd A:\_Repos\Clunks
git init -b main
git add .
git commit -m "Clunks: erste Version"
gh repo create Clunks --private --source . --push
```

### 2. Unity-Konto und Zertifikate als Secrets hinterlegen (einmalig)
Am Unity-Konto muss die **Zwei-Faktor-Anmeldung aus** sein, sonst hängt die automatische Aktivierung.

1. Dieses Script ausführen:
   ```powershell
   powershell -ExecutionPolicy Bypass -File tools\setup-secrets.ps1
   ```
   Es hinterlegt deine Unity-Zugangsdaten (`UNITY_EMAIL`, `UNITY_PASSWORD`). Außerdem erzeugt es einen **festen Android-Keystore** (27 Jahre gültig) und ein **festes Windows-Code-Signing-Zertifikat** (10 Jahre) und speichert beides direkt per `gh` als GitHub-Secrets. Die Dateien liegen danach in `.secrets\`, der Ordner ist in `.gitignore`. **Sichere ihn**, zum Beispiel im Passwortmanager. Ohne den Keystore kannst du keine Android-Updates mehr ausliefern.
2. Optional:
   - **GPG** für signierte Prüfsummen:
     ```powershell
     gpg --quick-gen-key "Clunks Release <contact@julianstadler.it>"
     gpg --armor --export-secret-keys "Clunks Release" | gh secret set GPG_PRIVATE_KEY
     gh secret set GPG_PASSPHRASE
     ```
   - **Apple** (benötigt ein Apple-Developer-Konto): `MACOS_CERT_P12_BASE64`, `MACOS_CERT_PASSWORD`, `MACOS_SIGN_IDENTITY` (z. B. `Developer ID Application: Name (TEAMID)`), dazu für die Notarisierung `APPLE_ID`, `APPLE_TEAM_ID` und `APPLE_APP_PASSWORD`.

### 3. Release bauen
```powershell
git tag v1.0.0
git push origin v1.0.0
```
GitHub baut dann alle Plattformen, signiert sie, schiebt das Docker-Image in die GitHub Container Registry und legt ein **Release** mit allen Dateien an. Einen Test-Build ohne Release startest du unter *Actions → Build & Release → Run workflow*.

**Hinweise**
- Ein selbst erstelltes Windows-Zertifikat schützt die Dateien zuverlässig vor Manipulation. Die Windows-SmartScreen-Warnung verschwindet aber erst mit einem gekauften Zertifikat (OV/EV) oder durch Reputation. Wer dir vertraut, kann `clunks-codesign.cer` installieren.
- Ohne Apple-Developer-Konto (99 $/Jahr) ist die Mac-Version nur ad-hoc signiert. Nutzer öffnen sie beim ersten Start mit *Rechtsklick → Öffnen*.
- Bei **privaten** Repos zählen Actions-Minuten gegen dein Kontingent, Windows-Minuten (Unity-Builds) mit Faktor 2, macOS-Minuten mit Faktor 10. Ein kompletter Durchlauf dauert grob 1–2 Stunden Runner-Zeit. Öffentliche Repos sind kostenlos.
- Das Docker-Image selbst hosten: siehe `docker/compose.yml` und `docker/.env.example`.

## Android-Build

File → Build Profiles → Android → Switch Platform → Build.
Das Setup-Script stellt Querformat und Internet-Berechtigung bereits ein.
Für die LAN-Suche müssen Handy und PC im selben WLAN sein. Findet die Suche nichts
(manche Router blocken Broadcasts), die IP des Hosts direkt eingeben.
Der Host zeigt seine IP in der Lobby an.
