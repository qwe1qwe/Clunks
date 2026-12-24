namespace Clunks
{
    /// <summary>
    /// 30 zusätzliche Waffen („Arsenal“). Sie nutzen den Baukasten der eigenen Waffen (CustomWeapon) –
    /// Werte und Munition stellt der Host in der Lobby ein. Die meisten sind zu Spielbeginn aus,
    /// tauchen aber in Versorgungskisten auf.
    /// </summary>
    public static class ExtraWeapons
    {
        /// <summary>Diese Arsenal-Waffen sind im Preset „Standard“ von Anfang an dabei (1 Schuss).</summary>
        public static readonly string[] StartOn = { "Streubombe", "Quietsche-Ente", "Maulwurfrakete", "Heilgranate", "Teleportgranate" };

        static CustomWeapon W(string name, string shortName, string group, string behavior, string desc, string color, string[] icon)
        {
            return new CustomWeapon { name = name, shortName = shortName, group = group, behavior = behavior, desc = desc, color = color, icon = icon, ammo = 1 };
        }

        public static CustomWeapon[] Create()
        {
            var l = new System.Collections.Generic.List<CustomWeapon>();
            CustomWeapon c;

            // ---------------- Schießen ----------------
            c = W("Bolzensalve", "Salve", "Schießen", "Geschoss", "Drei schnelle Bolzen auf einmal – leicht gestreut.", "#C8C8D0",
                new[] { "", "", "xxxxx...", "", ".xxxxxxxk", "", "xxxxx...", "", "", "", "", "" });
            c.damage = 26; c.radius = 18; c.speed = 1000; c.gravity = 0.6f; c.wind = 0.3f; c.count = 3; c.spread = 4; c.ammo = 2; l.Add(c);

            c = W("Präzisionslaser", "Laser", "Schießen", "Strahl", "Sofortiger, sehr weiter Laserstrahl. Wenig Radius, viel Schaden.", "#FF3030",
                new[] { "", "", "", "..ddd", ".dgggd", "rxxxxxxxxxxx", ".dgggd", "..ddd", "", "", "", "" });
            c.damage = 55; c.radius = 6; c.speed = 1400; l.Add(c);

            c = W("Nagelpistole", "Nägel", "Schießen", "Strahl", "Fünf Nägel als Fächer – gut gegen nahe Gegner.", "#A0A0A8",
                new[] { "", "", ".......x", "...x", "ddddd..x...x", "dgggdxxxxxxx", "ddddd..x...x", ".dd.x", ".dd....x", "", "", "" });
            c.damage = 8; c.radius = 5; c.speed = 380; c.count = 5; c.spread = 7; c.ammo = 2; l.Add(c);

            c = W("Plasmawerfer", "Plasma", "Schießen", "Geschoss", "Fliegt schnurgerade, ohne Schwerkraft und Wind – und hinterlässt etwas Feuer.", "#40E0FF",
                new[] { "", "", "....cccc", "...cxxxxc", "..cxwwxxxc", "..cxwxxxxc", "..cxxxxxxc", "...cxxxxc", "....cccc", "", "", "" });
            c.damage = 34; c.radius = 22; c.speed = 750; c.gravity = 0f; c.wind = 0f; c.fire = 3; l.Add(c);

            c = W("Schockwelle", "Schock", "Schießen", "Geschoss", "Zerstört kein Gelände, schleudert aber alles weit weg.", "#B080FF",
                new[] { "", "..x.....x", ".x..x.x..x", "x..x...x..x", "x.x..p..x.x", "x.x.ppp.x.x", "x.x..p..x.x", "x..x...x..x", ".x..x.x..x", "..x.....x", "", "" });
            c.damage = 8; c.radius = 52; c.speed = 800; c.gravity = 0.4f; c.wind = 0.2f; c.carve = false; c.knock = 2.6f; l.Add(c);

            c = W("Kanonenkugel", "Kugel", "Schießen", "Geschoss", "Schwere Kugel: fällt stark, bohrt sich ein Stück durchs Gelände.", "#404048",
                new[] { "", "", "....kkkk", "...kxxxxk", "..kxwxxxxk", "..kxxxxxxk", "..kxxxxxxk", "..kxxxxxxk", "...kxxxxk", "....kkkk", "", "" });
            c.damage = 58; c.radius = 30; c.speed = 900; c.gravity = 1.7f; c.wind = 0.1f; c.drill = 50; l.Add(c);

            c = W("Schneidlaser", "Schneid", "Schießen", "Strahl", "Schneidet einen langen Tunnel durchs Gelände und knallt am Ende.", "#FFA020",
                new[] { "", "", "", "..ddd", ".dgggd", "oxxxxxxxxxxx", ".dgggd.o.o.o", "..ddd", "", "", "", "" });
            c.damage = 30; c.radius = 16; c.speed = 900; c.drill = 260; c.fire = 2; l.Add(c);

            // ---------------- Werfen ----------------
            c = W("Dreifach-Flummi", "3Flummi", "Werfen", "Granate", "Drei kleine Flummis hüpfen los und platzen nach 4 Aufprallern.", "#FF5070",
                new[] { "", "..xx....xx", ".xwxx..xwxx", ".xxxx..xxxx", "..xx....xx", "", ".....xx", "....xwxx", "....xxxx", ".....xx", "", "" });
            c.damage = 24; c.radius = 20; c.speed = 650; c.fuse = 6; c.bounce = 0.8f; c.bounces = 4; c.count = 3; c.spread = 10; l.Add(c);

            c = W("Napalmkanister", "Napalm", "Werfen", "Granate", "Platzt und verteilt Feuerschlangen, die über den Boden kriechen und ihn leicht wegbrennen.", "#FF6010",
                new[] { "", "....dd", "...dxxd", "..dxxxxd", "..dxyyxd", "..dxyyxd", "..dxxxxd", "..dxxxxd", "...dddd", "..o..o..o", ".o.oo.oo.o", "" });
            c.damage = 15; c.radius = 18; c.speed = 600; c.fuse = 2f; c.bounce = 0.2f; c.fire = 16; l.Add(c);

            c = W("Streubombe", "Streu", "Werfen", "Geschoss", "Zerplatzt kurz nach dem Abschuss in fünf Bomben.", "#7A8A50",
                new[] { "", "...xx", "..xxxx", ".xxxxxxkk", "..xxxx", "...xx", "", "..x..x..x", "", ".x..x..x", "", "" });
            c.damage = 20; c.radius = 18; c.speed = 650; c.splitTime = 0.7f; c.clusters = 5; c.clusterDamage = 24; l.Add(c);

            c = W("Klebebombe", "Kleber", "Werfen", "Granate", "Bleibt sofort kleben, wo sie aufkommt – auch an Wänden.", "#60C040",
                new[] { "", "", "....GGG", "...GxxxG", "..GxxxxxG", "..GxkxkxG", "..GxxxxxG", "...GxxxG", "....GGG", "....G.G", "....G", "" });
            c.damage = 55; c.radius = 34; c.speed = 600; c.fuse = 3f; c.bounce = 0f; l.Add(c);

            c = W("Altölbombe", "Altöl", "Werfen", "Granate", "Großes Fass: knallt, verteilt drei Ölklumpen und setzt alles in Brand.", "#303038",
                new[] { "", "...dddd", "..dxxxxd", "..dooood", "..dxxxxd", "..dxxxxd", "..dooood", "..dxxxxd", "...dddd", "", "", "" });
            c.damage = 40; c.radius = 32; c.speed = 550; c.fuse = 3f; c.clusters = 3; c.clusterDamage = 24; c.fire = 8; l.Add(c);

            c = W("Quietsche-Ente", "Ente", "Werfen", "Granate", "Hüpft ewig weiter – bis zum 8. Aufprall. Quietsch!", "#FFD820",
                new[] { "", "....xxx", "...xxkxoo", "...xxxx", ".x.xxxx", ".xxxxxxx", ".xxxxxxx", "..xxxxx", "", "", "", "" });
            c.damage = 32; c.radius = 26; c.speed = 650; c.fuse = 9; c.bounce = 0.93f; c.bounces = 8; l.Add(c);

            c = W("Luftballon-Bombe", "Ballon", "Werfen", "Granate", "Steigt langsam auf und treibt mit dem Wind. Knallt nach 5 s.", "#FF4080",
                new[] { "...xxxx", "..xxwxxx", "..xwxxxx", "..xxxxxx", "...xxxx", "....xx", ".....w", "....w", "....dd", "...dood", "....dd", "" });
            c.damage = 44; c.radius = 32; c.speed = 260; c.fuse = 5f; c.gravity = -0.12f; c.wind = 2.5f; c.bounce = 0.3f; l.Add(c);

            c = W("Mini-Atombombe", "Atom", "Werfen", "Granate", "Riesige Explosion mit Feuersturm. Nicht zu nah stehen!", "#FFE040",
                new[] { "", "....kk", "...kxxk", "..kxkkxk", "..kkxxkk", "..kxkkxk", "..kxxxxk", "...kkkk", "...k..k", "..kk..kk", "", "" });
            c.damage = 80; c.radius = 85; c.speed = 500; c.fuse = 4f; c.bounce = 0.25f; c.fire = 10; l.Add(c);

            c = W("Konfettibombe", "Konfetti", "Werfen", "Granate", "Macht fast keinen Schaden, aber jede Menge Konfetti. Party!", "#E060E0",
                new[] { "", ".r..y..b", "...G..p", ".y..r..c", "...xxxx", "..xxxxxx", "..xwxxxx", "..xxxxxx", "...xxxx", "", "", "" });
            c.damage = 3; c.radius = 10; c.speed = 600; c.fuse = 2.5f; c.clusters = 12; c.clusterDamage = 2; c.carve = false; c.knock = 0.4f; l.Add(c);

            // ---------------- Spezial ----------------
            c = W("Sogmine", "Sogmine", "Spezial", "Mine", "Mine, die Figuren beim Auslösen zu sich heranzieht.", "#8040C0",
                new[] { "", "", "", "....kkkk", "...kxxxxk", "..kxpppxk", "..kxpkpxk", "..kxpppxk", "kkkkkkkkkkkk", "", "", "" });
            c.damage = 30; c.radius = 26; c.speed = 380; c.fuse = 0.6f; c.knock = -1.6f; l.Add(c);

            c = W("Springmine", "Springm.", "Spezial", "Mine", "Schleudert alle in der Nähe hoch in die Luft.", "#C0C030",
                new[] { "", "", "....w..w", "....w..w", "...kkkkk", "..kxxxxxk", "..kxwwwxk", "..kxxxxxk", "kkkkkkkkkkkk", "", "", "" });
            c.damage = 18; c.radius = 24; c.speed = 380; c.fuse = 0.4f; c.knock = 2.8f; c.carve = false; l.Add(c);

            c = W("Maulwurfrakete", "Maulwurf", "Spezial", "Rakete", "Lenkbare Rakete, die sich durch Gelände bohrt.", "#8A6038",
                new[] { "", "", "........kk", ".nnnnnnnxxk", "nnnnnnnnxxxk", "ywnnnnnnxxxk", "nnnnnnnnxxxk", ".nnnnnnnxxk", "........kk", "", "", "" });
            c.damage = 42; c.radius = 28; c.speed = 360; c.gravity = 0.1f; c.wind = 0.1f; c.turnRate = 160; c.fuel = 4f; c.drill = 320; l.Add(c);

            c = W("Bohrgeschoss", "Bohrer", "Spezial", "Geschoss", "Bohrt sich tief ins Gelände und explodiert dort.", "#909098",
                new[] { "", "", "", "....dddd", "...dggggx", "dddggggxxx", "...dggggx", "....dddd", "", "", "", "" });
            c.damage = 46; c.radius = 28; c.speed = 850; c.drill = 140; l.Add(c);

            c = W("Suchschraube", "Suche", "Spezial", "Zielsuchend", "Sucht sich nach kurzer Zeit den nächsten Gegner.", "#C0C0C8",
                new[] { "", "", ".....x", "....xxx", "...xxxxx", "..xkxkxkx", "...xxxxx", "..xkxkxkx", "...xxxxx", "....xxx", ".....x", "" });
            c.damage = 38; c.radius = 26; c.speed = 520; l.Add(c);

            c = W("Feuerwerk", "Feuerw.", "Spezial", "Rakete", "Lenkbar; zerplatzt nach 1,5 s in bunte Funken, Glut fällt brennend zu Boden.", "#E04060",
                new[] { "..y..r..y", "...y.r.y", ".r..yyy..r", "....yxy", ".....x", ".....x", "....xxx", "....xxx", "....xxx", "....nnn", "...n...n", "" });
            c.damage = 10; c.radius = 14; c.speed = 380; c.gravity = 0.15f; c.turnRate = 200; c.fuel = 1.5f; c.splitTime = 1.5f; c.clusters = 10; c.clusterDamage = 9; c.fire = 4; l.Add(c);

            c = W("Raketensalve", "Salve3", "Spezial", "Rakete", "Drei ungelenkte Raketen auf einmal.", "#D8D8E0",
                new[] { "", "........kk", ".xxxxxxxxk", "", "........kk", ".xxxxxxxxk", "", "........kk", ".xxxxxxxxk", "", "", "" });
            c.damage = 30; c.radius = 24; c.speed = 520; c.gravity = 0.35f; c.wind = 0.3f; c.turnRate = 10; c.fuel = 0.5f; c.count = 3; c.spread = 6; l.Add(c);

            c = W("Schlangenrakete", "Schlange", "Spezial", "Rakete", "Extrem wendige Lenkrakete mit langem Treibstoff.", "#40B060",
                new[] { "", "", "..xx....xx", ".x..x..x..x", "x....xx....x", "...........k", "", "", "", "", "", "" });
            c.damage = 40; c.radius = 26; c.speed = 330; c.gravity = 0.05f; c.wind = 0.1f; c.turnRate = 420; c.fuel = 8f; l.Add(c);

            c = W("Bebengranate", "BebenG", "Spezial", "Granate", "Explodiert und lässt alle Figuren im weiten Umkreis hüpfen.", "#C08040",
                new[] { "", "...xxxx", "..xxxxxx", "..xxkkxx", "..xxxxxx", "...xxxx", "", "o.o.o.o.o.o", "gggggggggggg", "dgdddgdddgdd", "", "" });
            c.damage = 30; c.radius = 26; c.speed = 600; c.fuse = 3f; c.quake = true; l.Add(c);

            c = W("Katapultbombe", "Katapult", "Spezial", "Granate", "Kaum Schaden, kein Krater – aber schleudert Figuren weit weg.", "#40A0FF",
                new[] { "", "....ww", "...wxxw", "..wxxxxw", "....xx", "....xx", "....xx", "..xxxxxx", ".xxxxxxxx", "", "", "" });
            c.damage = 6; c.radius = 40; c.speed = 600; c.fuse = 2.5f; c.knock = 3.2f; c.carve = false; l.Add(c);

            // ---------------- Bewegen ----------------
            c = W("Teleportgranate", "TeleG", "Bewegen", "Granate", "Beamt dich dorthin, wo die Granate liegen bleibt. Zug geht weiter.", "#5AE8FF",
                new[] { "", "..c....c", "...c..c", "....xx", "...xxxx", "..xxwwxx", "..xxwwxx", "...xxxx", "....xx", "...c..c", "..c....c", "" });
            c.damage = 0; c.radius = 0; c.speed = 600; c.fuse = 2f; c.bounce = 0.35f; c.teleport = true; c.carve = false; c.endsTurn = false; l.Add(c);

            // ---------------- Bauen & Heilen ----------------
            c = W("Baugranate", "BauG", "Bauen & Heilen", "Granate", "Wo sie liegen bleibt, entsteht ein Stahlträger. Zug geht weiter.", "#8C8C94",
                new[] { "", "", "", "....xx", "...xxxx", "...xkkx", "...xxxx", "", "dgdgdgdgdgdg", "gdgdgdgdgdgd", "", "" });
            c.damage = 0; c.radius = 0; c.speed = 600; c.fuse = 1.5f; c.bounce = 0.2f; c.girder = true; c.carve = false; c.endsTurn = false; l.Add(c);

            c = W("Heilgranate", "HeilG", "Bauen & Heilen", "Granate", "Heilt alle Figuren im Umkreis – auch Gegner!", "#50D050",
                new[] { "", "...xxxxx", "..xxxxxxx", "..xxxwxxx", "..xxwwwxx", "..xxxwxxx", "..xxxxxxx", "...xxxxx", "", "", "", "" });
            c.damage = 35; c.radius = 44; c.speed = 600; c.fuse = 2f; c.bounce = 0.3f; c.heal = true; c.carve = false; l.Add(c);

            c = W("Medi-Strahl", "Medi", "Bauen & Heilen", "Strahl", "Heilstrahl: heilt die getroffene Figur.", "#80FF80",
                new[] { "", "", "....w", "...www", "....w", "..ddd", ".dgggd", "Gxxxxxxxxxxx", ".dgggd", "..ddd", "", "" });
            c.damage = 30; c.radius = 10; c.speed = 700; c.heal = true; c.carve = false; c.endsTurn = true; l.Add(c);

            foreach (var w in l) w.Sanitize();
            return l.ToArray();
        }
    }
}
