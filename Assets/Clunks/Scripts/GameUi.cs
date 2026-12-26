using UnityEngine;

namespace Clunks
{
    /// <summary>
    /// Benutzeroberfläche (IMGUI). Alle Maße sind in einem virtuellen Raster mit 720 px Höhe
    /// angegeben und werden auf die echte Auflösung skaliert – scharf auf Handy und PC.
    /// </summary>
    public partial class Game
    {
        GUIStyle sTinyCenter, sBtnSmall, sFieldBtn;
        Font uiFont;
        GUIStyle sTitle, sSub, sLabel, sSmall, sTiny, sButton, sField, sPanel, sBig, sCenter, sHudText, sSmallCenter;
        float styleScale = -1f;
        Texture2D texPanel, texWhite, texBtn, texBtnHi;
        Vector2 lobbyScroll, browseScroll;

        float S(float v) => v * sc;
        Rect R(float x, float y, float w, float h) => new Rect(x * sc, y * sc, w * sc, h * sc);
        Rect R(Rect r) => R(r.x, r.y, r.width, r.height);
        int Fs(float f) => Mathf.Max(8, Mathf.RoundToInt(f * sc));

        static Texture2D Tex(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        void EnsureStyles()
        {
            if (sTitle != null && Mathf.Approximately(styleScale, sc)) return;
            styleScale = sc;
            if (texPanel == null)
            {
                texPanel = Tex(new Color(0.08f, 0.06f, 0.1f, 0.88f));
                texWhite = Tex(Color.white);
                texBtn = Tex(new Color(0.24f, 0.17f, 0.2f, 0.95f));
                texBtnHi = Tex(new Color(0.85f, 0.45f, 0.15f, 0.97f));
            }
            // Eigene Schrift: die eingebaute kennt im Browser keine Zeichen wie – „ “ … ∞
            if (uiFont == null) uiFont = Resources.Load<Font>("ClunksFont");
            if (uiFont != null) GUI.skin.font = uiFont;
            var light = new Color(0.94f, 0.9f, 0.86f);

            sLabel = new GUIStyle(GUI.skin.label) { fontSize = Fs(20), wordWrap = true, richText = false };
            sLabel.normal.textColor = light;
            sSmall = new GUIStyle(sLabel) { fontSize = Fs(16) };
            sTiny = new GUIStyle(sLabel) { fontSize = Fs(13) };
            sTinyCenter = new GUIStyle(sTiny) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            sCenter = new GUIStyle(sLabel) { alignment = TextAnchor.MiddleCenter };
            sSmallCenter = new GUIStyle(sSmall) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            sTitle = new GUIStyle(sLabel) { fontSize = Fs(54), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            sTitle.normal.textColor = new Color(1f, 0.55f, 0.15f);
            sSub = new GUIStyle(sLabel) { fontSize = Fs(17), alignment = TextAnchor.MiddleCenter };
            sSub.normal.textColor = new Color(0.85f, 0.75f, 0.7f);
            sBig = new GUIStyle(sLabel) { fontSize = Fs(34), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            sHudText = new GUIStyle(sLabel) { fontSize = Fs(17), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };

            sButton = new GUIStyle(GUI.skin.button)
            {
                fontSize = Fs(20),
                fixedHeight = S(46),
                margin = new RectOffset(0, 0, Mathf.RoundToInt(S(4)), Mathf.RoundToInt(S(4))),
                wordWrap = false
            };
            sButton.normal.background = texBtn;
            sButton.hover.background = texBtnHi;
            sButton.active.background = texBtnHi;
            sButton.normal.textColor = light;
            sButton.hover.textColor = Color.white;
            sButton.active.textColor = Color.white;

            // Für Zeilen mit eigener Höhe: ohne feste Knopfhöhe, sonst ragen Knöpfe in die nächste Zeile
            sBtnSmall = new GUIStyle(sButton) { fontSize = Fs(16), fixedHeight = 0f, padding = new RectOffset(4, 4, 0, 0) };
            sBtnSmall.margin = new RectOffset(Mathf.RoundToInt(S(4)), 0, Mathf.RoundToInt(S(3)), Mathf.RoundToInt(S(3)));

            sField = new GUIStyle(GUI.skin.textField) { fontSize = Fs(20), fixedHeight = S(40) };
            sFieldBtn = new GUIStyle(sField) { alignment = TextAnchor.MiddleLeft };
            sPanel = new GUIStyle(GUI.skin.box);
            sPanel.normal.background = texPanel;
        }

        System.Action deferred;

        /// <summary>Änderungen, die das Layout umbauen, erst vor dem nächsten Layout-Durchlauf ausführen (sonst IMGUI-Fehler).</summary>
        void Defer(System.Action a) { deferred += a; }

        void OnGUI()
        {
            sc = Screen.height / VH;
            if (Event.current.type == EventType.Layout && deferred != null)
            {
                var d = deferred;
                deferred = null;
                d();
            }
            EnsureStyles();
            if (DrawRotateHint()) return;
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape) HandleEscape();
            switch (ui)
            {
                case UiState.Menu: if (inviteCode != null) DrawInvite(); else if (audioPanel) DrawAudio(); else DrawMenu(); break;
                case UiState.Browse: DrawBrowse(); break;
                case UiState.Connecting: DrawConnecting(); break;
                case UiState.Lobby: DrawLobby(); break;
                case UiState.Match: DrawMatch(); break;
                case UiState.Editor: DrawEditor(); break;
            }
        }

        // ---------------- Einladung per Link ----------------

        bool showCode;

        void DrawInvite()
        {
            BeginPanel(560, 330);
            GUILayout.Label("Einladung zu Clunks", sBig, GUILayout.Height(S(50)));
            GUILayout.Label("Du wurdest zu einer Online-Partie eingeladen. Wie willst du heißen?", sSmall);
            GUILayout.Space(S(8));
            GUILayout.Label("Dein Name", sSmall);
            playerName = Field("name", "Dein Name", playerName, 16);
            GUILayout.FlexibleSpace();
            Status();
            GUILayout.BeginHorizontal();
            bool enter = Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter);
            bool join = GUILayout.Button("Beitreten", sButton);
            bool look = GUILayout.Button("Zuschauen", sButton);
            if (join || look || enter)
            {
                if (string.IsNullOrWhiteSpace(playerName)) status = "Bitte einen Namen eingeben.";
                else
                {
                    string code = inviteCode;
                    bool watch = !join && !enter;
                    Defer(() => { inviteCode = null; watchOnly = watch; JoinOnline(code); });
                }
            }
            if (GUILayout.Button("Abbrechen", sButton)) Defer(() => { inviteCode = null; status = ""; });
            GUILayout.EndHorizontal();
            EndPanel();
        }

        // ---------------- Audio-Einstellungen ----------------

        bool audioPanel;

        void DrawAudio()
        {
            BeginPanel(600, 380);
            GUILayout.Label("Audio", sBig, GUILayout.Height(S(50)));
            AudioRow("Musik", ref Sfx.MusicOn, ref Sfx.MusicVol, false);
            GUILayout.Space(S(8));
            AudioRow("Effekte", ref Sfx.SfxOn, ref Sfx.SfxVol, true);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Zurück", sButton)) audioPanel = false;
            EndPanel();
        }

        void AudioRow(string label, ref bool on, ref float vol, bool preview)
        {
            GUILayout.Label(label, sLabel);
            GUILayout.BeginHorizontal();
            bool changed = false;
            if (GUILayout.Button(on ? "AN" : "AUS", sButton, GUILayout.Width(S(120)))) { on = !on; changed = true; }
            GUILayout.Space(S(16));
            if (GUILayout.Button("-", sButton, GUILayout.Width(S(56)))) { vol = Mathf.Max(0f, Mathf.Round(vol * 10f - 1f) / 10f); changed = true; }
            var bar = GUILayoutUtility.GetRect(S(200), S(40), GUILayout.Width(S(200)), GUILayout.Height(S(40)));
            var old = GUI.color;
            GUI.color = new Color(0.25f, 0.22f, 0.2f);
            GUI.DrawTexture(new Rect(bar.x, bar.y + bar.height * 0.3f, bar.width, bar.height * 0.4f), texWhite);
            GUI.color = on ? new Color(0.95f, 0.65f, 0.2f) : new Color(0.5f, 0.5f, 0.5f);
            GUI.DrawTexture(new Rect(bar.x, bar.y + bar.height * 0.3f, bar.width * vol, bar.height * 0.4f), texWhite);
            GUI.color = old;
            // Balken anklicken oder ziehen setzt die Lautstärke direkt
            var ev = Event.current;
            if ((ev.type == EventType.MouseDown || ev.type == EventType.MouseDrag) && bar.Contains(ev.mousePosition))
            {
                float nv = Mathf.Clamp01((ev.mousePosition.x - bar.x) / bar.width);
                nv = Mathf.Round(nv * 20f) / 20f;
                if (!Mathf.Approximately(nv, vol)) { vol = nv; changed = true; }
                if (!on && ev.type == EventType.MouseDown) { on = true; changed = true; }
                ev.Use();
            }
            GUILayout.Label(Mathf.RoundToInt(vol * 100f) + " %", sCenter, GUILayout.Width(S(90)));
            if (GUILayout.Button("+", sButton, GUILayout.Width(S(56)))) { vol = Mathf.Min(1f, Mathf.Round(vol * 10f + 1f) / 10f); changed = true; }
            GUILayout.EndHorizontal();
            if (changed)
            {
                Sfx.SaveSettings();
                if (preview) Sfx.Play(Snd.Hit, null, 0.8f);
            }
        }

        void BeginPanel(float w, float h, float y = -1f)
        {
            float x = (VW - w) / 2f;
            if (y < 0) y = (VH - h) / 2f;
            GUI.Box(R(x, y, w, h), GUIContent.none, sPanel);
            GUILayout.BeginArea(R(x + 24, y + 18, w - 48, h - 36));
        }

        void EndPanel() => GUILayout.EndArea();

        void Status()
        {
            if (string.IsNullOrEmpty(status)) return;
            var c = GUI.color;
            GUI.color = new Color(1f, 0.55f, 0.45f);
            GUILayout.Label(status, sSmall);
            GUI.color = c;
        }

        // ---------------- Hauptmenü ----------------

        void DrawMenu()
        {
            float w = 900, h = 600;
            float x = (VW - w) / 2f, y = (VH - h) / 2f;
            GUI.Box(R(x, y, w, h), GUIContent.none, sPanel);

            GUILayout.BeginArea(R(x + 24, y + 14, w - 48, 120));
            GUILayout.Label("CLUNKS", sTitle, GUILayout.Height(S(64)));
            GUILayout.Label("Schrottplatz-Roboter  •  Runden-Artillerie", sSub);
            GUILayout.EndArea();

            // Linke Spalte: Name, LAN, Hot-Seat
            GUILayout.BeginArea(R(x + 24, y + 130, w / 2 - 36, h - 150));
            GUILayout.Label("Dein Name", sSmall);
            playerName = Field("name", "Dein Name", playerName, 16);
            GUILayout.Space(S(12));
#if !UNITY_WEBGL || UNITY_EDITOR
            GUILayout.Label("LAN-Party", sLabel);
            if (GUILayout.Button("LAN-Spiel hosten", sButton)) HostGame(false);
            if (GUILayout.Button("LAN-Spiele suchen", sButton))
            {
                SaveName();
                status = "";
                disc.StartClient();
                ui = UiState.Browse;
            }
#else
            GUILayout.Label("Im Browser: Online per Code oder Hot-Seat.", sSmall);
#endif
            GUILayout.Space(S(12));
            GUILayout.Label("Ein Gerät", sLabel);
            if (GUILayout.Button("Lokal (Hot-Seat)", sButton)) HostGame(true);
            if (GUILayout.Button("Karten-Editor", sButton)) OpenEditor();
            GUILayout.EndArea();

            // Rechte Spalte: Online, IP, Optionen
            GUILayout.BeginArea(R(x + w / 2 + 12, y + 130, w / 2 - 36, h - 150));
            GUILayout.Label("Online (per Code, ohne eigenen Server)", sLabel);
            if (GUILayout.Button("Online-Spiel hosten", sButton)) HostOnline();
            GUILayout.BeginHorizontal();
            joinCode = Field("code", "Code des Hosts", joinCode, 12);
            if (GUILayout.Button("Beitreten", sButton, GUILayout.Width(S(140)))) { watchOnly = false; JoinOnline(joinCode); }
            if (GUILayout.Button("Zuschauen", sButton, GUILayout.Width(S(130)))) { watchOnly = true; JoinOnline(joinCode); }
            GUILayout.EndHorizontal();
#if !UNITY_WEBGL || UNITY_EDITOR
            GUILayout.Space(S(12));
            GUILayout.Label("Direkt per IP", sLabel);
            GUILayout.BeginHorizontal();
            joinIp = Field("ip", "IP-Adresse des Hosts", joinIp, 40);
            if (GUILayout.Button("Verbinden", sButton, GUILayout.Width(S(140)))) { watchOnly = false; Join(joinIp, Defs.GamePort); }
            GUILayout.EndHorizontal();
#endif
            GUILayout.Space(S(12));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Loc.T("Touch: ") + Loc.T(touchUi ? "AN" : "AUS"), sButton))
            {
                touchUi = !touchUi;
                PlayerPrefs.SetInt("sb_touch", touchUi ? 1 : 0);
            }
            if (GUILayout.Button("Audio", sButton)) audioPanel = true;
            if (GUILayout.Button(Loc.ButtonLabel(), sButton)) Loc.Cycle();
#if !UNITY_WEBGL || UNITY_EDITOR
            if (GUILayout.Button("Beenden", sButton)) Application.Quit();
#endif
            GUILayout.EndHorizontal();
            Status();
            GUILayout.EndArea();
        }

        void DrawBrowse()
        {
            BeginPanel(640, 560);
            GUILayout.Label("LAN-Spiele", sBig, GUILayout.Height(S(48)));
            browseScroll = GUILayout.BeginScrollView(browseScroll, GUILayout.Height(S(300)));
            HandleWheel(ref browseScroll, S(300));
            if (disc.Hosts.Count == 0)
                GUILayout.Label("Suche im Netzwerk …", sCenter);
            for (int i = 0; i < disc.Hosts.Count; i++)
            {
                var h = disc.Hosts[i];
                string label = h.Name + "  •  " + h.Players + " Spieler" + (h.InMatch ? "  •  läuft" : "") + "   (" + h.Address + ")";
                GUILayout.BeginHorizontal();
                bool join = GUILayout.Button(label, sButton);
                bool watch = GUILayout.Button("Zuschauen", sButton, GUILayout.Width(S(130)));
                GUILayout.EndHorizontal();
                if (join || watch)
                {
                    watchOnly = watch;
                    Join(h.Address, h.Port);
                    break;
                }
            }
            GUILayout.EndScrollView();
            GUILayout.Label("Nichts gefunden? Gleiches WLAN? Firewall muss UDP 7777 und 47777 erlauben – oder im Menü die IP direkt eingeben.", sTiny);
            if (GUILayout.Button("Zurück", sButton))
            {
                disc.Stop();
                ui = UiState.Menu;
            }
            EndPanel();
        }

        void DrawConnecting()
        {
            BeginPanel(520, 220);
            GUILayout.Label("Verbinde mit " + connectTarget + " …", sCenter, GUILayout.Height(S(80)));
            if (GUILayout.Button("Abbrechen", sButton)) Leave();
            EndPanel();
        }

        // ---------------- Lobby ----------------

        void Swatch(Color c, float size)
        {
            var rect = GUILayoutUtility.GetRect(S(size), S(size), GUILayout.Width(S(size)), GUILayout.Height(S(size)));
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(rect, texWhite);
            GUI.color = old;
        }

        string copyNote = "";
        float copyNoteUntil;
        int lobbyTab;          // 0 Teams, 1 Regeln, 2 Waffen & Ausrüstung, 3 Mod-JSON
        string jsonText = "";
        string jsonStatus = "";
        Vector2 jsonScroll;
        static readonly string[] Tabs = { "Teams", "Regeln", "Waffen", "Werkstatt", "Mod (JSON)", "Punkte" };

        void DrawLobby()
        {
            if (Event.current.type == EventType.Layout) ApplySavedLookOnce();
            BeginPanel(820, 690, 15);
            GUILayout.Label(IsHost ? "Lobby (du bist Host)" : "Lobby", sBig, GUILayout.Height(S(44)));
            if (IsHost && !string.IsNullOrEmpty(hostCode))
            {
                GUILayout.BeginHorizontal();
                // Code standardmäßig verdeckt (Streamer) – per Klick einblendbar
                GUILayout.Label("Online-Code: " + (showCode ? hostCode : "******"), sLabel);
                if (GUILayout.Button(showCode ? "Verbergen" : "Zeigen", sButton, GUILayout.Width(S(130)))) showCode = !showCode;
                if (GUILayout.Button("Code kopieren", sButton, GUILayout.Width(S(170))))
                {
                    WebBridge.Copy(hostCode);
                    copyNote = "Code kopiert."; copyNoteUntil = Time.unscaledTime + 3f;
                }
                if (WebBridge.IsWeb && GUILayout.Button("Link kopieren", sButton, GUILayout.Width(S(170))))
                {
                    WebBridge.Copy(WebBridge.JoinLink(hostCode));
                    copyNote = "Einladungslink kopiert – Mitspieler öffnen ihn einfach im Browser.";
                    copyNoteUntil = Time.unscaledTime + 4f;
                }
                GUILayout.EndHorizontal();
                GUILayout.Label(Time.unscaledTime < copyNoteUntil ? copyNote
                    : (WebBridge.IsWeb ? "Code unter „Online“ eingeben oder den Link weitergeben." : "Mitspieler geben den Code unter „Online“ ein."), sTiny);
            }
            else if (IsHost && net.Offline)
                GUILayout.Label("Hot-Seat: alle Teams spielen abwechselnd an diesem Gerät.", sTiny);
            else if (IsHost)
                GUILayout.Label("Mitspieler finden dich über „LAN-Spiele suchen“ oder per IP: " + localIps, sTiny);
            if (!IsHost && LobbyInMatch && World == null)
                GUILayout.Label("Ein Match läuft gerade – du steigst gleich als Zuschauer ein …", sSmall);

            GUILayout.BeginHorizontal();
            for (int i = 0; i < Tabs.Length; i++)
            {
                var old = GUI.color;
                if (lobbyTab == i) GUI.color = new Color(1f, 0.7f, 0.4f);
                if (GUILayout.Button(Tabs[i], sButton))
                {
                    int ti = i;
                    Defer(() =>
                    {
                        lobbyTab = ti;
                        if (ti == 4) SelectJsonSection(jsonSec);
                    });
                }
                GUI.color = old;
            }
            GUILayout.EndHorizontal();

            var teams = LobbyTeams.ToArray();
            if (lobbyTab == 4)
            {
                DrawJson(); // hat eine eigene Scroll-Ansicht (nicht verschachteln)
            }
            else
            {
                float lobbyH = S(lobbyTab == 0 && IsHost ? 300 : 390);
                lobbyScroll = GUILayout.BeginScrollView(lobbyScroll, GUILayout.Height(lobbyH));
                HandleWheel(ref lobbyScroll, lobbyH);
                switch (lobbyTab)
                {
                    case 0: DrawTeams(teams); break;
                    case 1: DrawRules(); break;
                    case 2: DrawConfig(); break;
                    case 3: DrawWorkshop(); break;
                    case 5: DrawPoints(); break;
                }
                GUILayout.EndScrollView();
            }

            if (IsHost)
            {
                if (lobbyTab == 0)
                {
                    bool hasName = !string.IsNullOrWhiteSpace(localName2);
                    GUILayout.Label(hasName ? "Weiterer Spieler an diesem Gerät: „Neues Team“ oder bei einem Team „+ Spieler“ (wechseln sich dann ab)."
                                            : "Weiterer Spieler an diesem Gerät – erst links seinen Namen eintippen:", sTiny);
                    GUILayout.BeginHorizontal();
                    localName2 = Field("local2", "Name des Spielers", localName2, 16, GUILayout.Width(S(240)));
                    GUI.enabled = hasName;
                    if (GUILayout.Button("Neues Team", sButton))
                    {
                        string nm = MsgIO.Clean(localName2);
                        net.SendToServer(MsgIO.Build(MsgType.AddLocalTeam, w => w.Write(nm)));
                        Defer(() => localName2 = "");
                    }
                    GUI.enabled = true;
                    GUILayout.EndHorizontal();
                }
                var waiting = WaitingNames();
                bool allReady = waiting.Count == 0;
                if (!allReady)
                    GUILayout.Label("Warte auf: " + string.Join(", ", waiting), sCenter);
                GUI.enabled = teams.Length >= 2 && allReady;
                string startLbl = teams.Length < 2 ? "Mindestens 2 Teams nötig"
                                : !allReady ? "Noch nicht alle bereit (" + ReadyCount() + ")"
                                : "SPIEL STARTEN";
                if (GUILayout.Button(startLbl, sButton))
                    net.SendToServer(MsgIO.Build(MsgType.RequestStart, null));
                GUI.enabled = true;
            }
            else if (Spectating)
                GUILayout.Label("Du schaust zu. Mitspielen kannst du im Tab „Teams“.", sCenter);
            else
            {
                bool me = IsReady(net.LocalId);
                var waiting = WaitingNames();
                GUILayout.Label(me ? (waiting.Count > 0 ? "Du bist bereit. Warte auf: " + string.Join(", ", waiting) : "Alle bereit – der Host startet gleich.")
                                   : "Wähle Team und Ausrüstung und drück dann „Bereit“.", sCenter);
                if (GUILayout.Button(me ? "Doch nicht bereit" : "BEREIT", sButton))
                {
                    bool v = !me;
                    net.SendToServer(MsgIO.Build(MsgType.SetReady, w => w.Write(v)));
                }
            }

            if (GUILayout.Button("Lobby verlassen", sButton)) Leave();
            EndPanel();
        }

        void DrawTeams(TeamState[] teams)
        {
            foreach (var t in teams)
            {
                bool mine = t.HasMember(net.LocalId);
                GUILayout.BeginHorizontal();
                Swatch(t.Color, 28);
                GUILayout.Space(S(8));
                string who = mine ? (IsHost ? "  (dieses Gerät)" : "  (du)") : "";
                GUILayout.Label(t.Name + who, sLabel, GUILayout.Width(S(270)));
                var g = Defs.Gears[(int)t.Gear];
                if (mine)
                {
                    if (GUILayout.Button("<", sButton, GUILayout.Width(S(44))))
                        SendGear(t, NextAllowedGear((int)t.Gear, -1));
                    GUILayout.Label(g.Name, sCenter, GUILayout.Width(S(170)));
                    if (GUILayout.Button(">", sButton, GUILayout.Width(S(44))))
                        SendGear(t, NextAllowedGear((int)t.Gear, +1));
                }
                else
                {
                    GUILayout.Label(g.Name, sCenter, GUILayout.Width(S(258)));
                }
                bool canRemove = IsHost && !(t.Owner == net.LocalId && t == teams[0]);
                if (canRemove && GUILayout.Button("X", sButton, GUILayout.Width(S(44))))
                {
                    byte id = t.Id;
                    net.SendToServer(MsgIO.Build(MsgType.RemoveTeam, w => w.Write(id)));
                }
                GUILayout.EndHorizontal();

                // Mitspieler im Team (wechseln sich Zug für Zug ab)
                GUILayout.BeginHorizontal();
                GUILayout.Label("      Spieler: " + MemberStatus(t) +
                                (t.MemberNames.Count > 1 ? "  – wechseln sich ab" : ""), sTiny);
                GUILayout.FlexibleSpace();
                if (IsHost)
                {
                    bool canAdd = !string.IsNullOrWhiteSpace(localName2);
                    GUI.enabled = canAdd;
                    if (GUILayout.Button("+ Spieler", sBtnSmall, GUILayout.Width(S(150)), GUILayout.Height(S(32))))
                    {
                        byte id = t.Id;
                        string nm = MsgIO.Clean(localName2);
                        net.SendToServer(MsgIO.Build(MsgType.AddLocalMember, w => { w.Write(id); w.Write(nm); }));
                        Defer(() => localName2 = "");
                    }
                    GUI.enabled = true;
                }
                else if (!mine)
                {
                    if (GUILayout.Button("Beitreten", sBtnSmall, GUILayout.Width(S(150)), GUILayout.Height(S(32))))
                    {
                        byte id = t.Id;
                        net.SendToServer(MsgIO.Build(MsgType.JoinTeam, w => w.Write(id)));
                    }
                }
                else if (t.MemberIds.Count > 1)
                {
                    if (GUILayout.Button("Eigenes Team", sBtnSmall, GUILayout.Width(S(180)), GUILayout.Height(S(32))))
                        net.SendToServer(MsgIO.Build(MsgType.JoinTeam, w => w.Write((byte)255)));
                }
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                GUILayout.Label("      Ausrüstung: " + g.Desc, sTiny);
                GUILayout.FlexibleSpace();
                if (CanRenameIn(t) && GUILayout.Button(renameTeam == t.Id ? "Fertig" : "Name ändern", sBtnSmall, GUILayout.Width(S(170)), GUILayout.Height(S(32))))
                {
                    byte id = t.Id;
                    Defer(() => { renameTeam = renameTeam == id ? -1 : id; renameBuf.Clear(); });
                }
                if (mine && GUILayout.Button(lookEditTeam == t.Id ? "Werkstatt zu" : "Robo-Werkstatt", sBtnSmall, GUILayout.Width(S(200)), GUILayout.Height(S(32))))
                {
                    byte id = t.Id;
                    Defer(() => lookEditTeam = lookEditTeam == id ? -1 : id);
                }
                GUILayout.EndHorizontal();
                if (renameTeam == t.Id) DrawRename(t);
                if (mine && lookEditTeam == t.Id) DrawLookEditor(t);
                GUILayout.Space(S(10));
            }
            DrawSpectators();
        }

        // ---------------- Zuschauer ----------------

        void DrawSpectators()
        {
            if (net.Offline) return;   // Hot-Seat: alle sitzen am selben Gerät
            string names = SpectatorNames;
            GUILayout.BeginHorizontal();
            GUILayout.Label(Loc.T("Zuschauer: ") + (names.Length > 0 ? names : Loc.T("keine")), sSmall);
            GUILayout.FlexibleSpace();
            bool sp = Spectating;
            if (GUILayout.Button(sp ? "Mitspielen" : "Nur zuschauen", sBtnSmall, GUILayout.Width(S(180)), GUILayout.Height(S(34))))
            {
                bool v = !sp;
                watchOnly = v;
                net.SendToServer(MsgIO.Build(MsgType.Spectate, w => w.Write(v)));
            }
            GUILayout.EndHorizontal();
        }

        // ---------------- Ping (nur Mitspieler) ----------------

        float pingShown = -1f, pingNext;

        void DrawPing()
        {
            if (Time.unscaledTime >= pingNext) { pingShown = net.PingMs; pingNext = Time.unscaledTime + 0.5f; }
            if (pingShown < 0f) return;
            var old = GUI.color;
            GUI.color = pingShown < 120 ? new Color(0.6f, 1f, 0.6f) : pingShown < 250 ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 0.4f, 0.3f);
            float y = miniVisible ? miniRect.y - 22f : VH - 30f;
            GUI.Label(R(12f, y, 200f, 20f), "Ping " + Mathf.RoundToInt(pingShown) + " ms", sTiny);
            GUI.color = old;
        }

        // ---------------- Namen nachträglich ändern ----------------

        int renameTeam = -1;
        readonly System.Collections.Generic.Dictionary<int, string> renameBuf = new System.Collections.Generic.Dictionary<int, string>();

        /// <summary>Eigene Namen darf jeder ändern, der Host zusätzlich die Hot-Seat-Spieler auf seinem Gerät.</summary>
        bool CanRename(TeamState t, int i) => t.MemberIds[i] == net.LocalId;
        bool CanRenameIn(TeamState t)
        {
            for (int i = 0; i < t.MemberIds.Count; i++) if (CanRename(t, i)) return true;
            return false;
        }

        void DrawRename(TeamState t)
        {
            for (int i = 0; i < t.MemberIds.Count; i++)
            {
                if (!CanRename(t, i)) continue;
                string cur;
                if (!renameBuf.TryGetValue(i, out cur)) cur = t.MemberNames[i];
                GUILayout.BeginHorizontal();
                GUILayout.Space(S(40));
                GUILayout.Label(t.MemberNames[i], sSmall, GUILayout.Width(S(170)));
                string nv = Field("ren" + i, "Neuer Name", cur, 16, GUILayout.Width(S(260)));
                renameBuf[i] = nv;
                bool changed = !string.IsNullOrWhiteSpace(nv) && MsgIO.Clean(nv) != t.MemberNames[i];
                GUI.enabled = changed;
                bool enter = Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return && changed;
                if (GUILayout.Button("Übernehmen", sButton, GUILayout.Width(S(170))) || enter)
                {
                    byte tid = t.Id, mi = (byte)i;
                    string nm = MsgIO.Clean(nv);
                    net.SendToServer(MsgIO.Build(MsgType.RenameMember, w => { w.Write(tid); w.Write(mi); w.Write(nm); }));
                    // eigener Hauptname: auch fürs nächste Mal merken
                    if (t.MemberNames[i] == playerName) { playerName = nm; PlayerPrefs.SetString("sb_name", nm); }
                    renameBuf.Remove(i);
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
        }

        // ---------------- Bereit-Status ----------------

        string MemberStatus(TeamState t)
        {
            var parts = new System.Collections.Generic.List<string>();
            for (int i = 0; i < t.MemberNames.Count; i++)
            {
                ulong id = t.MemberIds[i];
                string st = id == HostId ? "Host" : IsReady(id) ? "bereit" : "nicht bereit";
                parts.Add(t.MemberNames[i] + " (" + Loc.T(st) + ")");
            }
            return string.Join(", ", parts);
        }

        /// <summary>Namen der Mitspieler, die noch nicht „Bereit“ gedrückt haben.</summary>
        System.Collections.Generic.List<string> WaitingNames()
        {
            var res = new System.Collections.Generic.List<string>();
            var seen = new System.Collections.Generic.HashSet<ulong>();
            foreach (var t in LobbyTeams)
                for (int i = 0; i < t.MemberIds.Count; i++)
                {
                    ulong id = t.MemberIds[i];
                    if (IsReady(id) || !seen.Add(id)) continue;
                    res.Add(t.MemberNames[i]);
                }
            return res;
        }

        string ReadyCount()
        {
            var all = new System.Collections.Generic.HashSet<ulong>();
            foreach (var t in LobbyTeams) foreach (var id in t.MemberIds) all.Add(id);
            int ready = 0;
            foreach (var id in all) if (IsReady(id)) ready++;
            return ready + "/" + all.Count;
        }

        // ---------------- Robo-Werkstatt ----------------

        // ---------------- Minikarte ----------------

        Texture2D miniTex;
        int miniVer = -1;
        float miniNext;
        ScrapTerrain miniTerrain;

        void DrawMinimap(WorldState w)
        {
            var t = Terrain;
            if (t == null) return;
            // Gelände-Bild nur neu berechnen, wenn sich etwas geändert hat (höchstens 3x pro Sekunde)
            if (miniTex == null || miniTerrain != t || (miniVer != t.Version && Time.unscaledTime >= miniNext))
            {
                const int tw = 210;
                int th = Mathf.Clamp(Mathf.RoundToInt(tw * (float)t.H / t.W), 40, 140);
                if (miniTex == null || miniTex.width != tw || miniTex.height != th)
                {
                    miniTex = new Texture2D(tw, th, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                }
                var th0 = Themes.Current;
                Color32 ground = th0.Mat[0], top = th0.Top, steel = th0.Steel;
                var px = new Color32[tw * th];
                for (int y = 0; y < th; y++)
                {
                    int sy = Mathf.Min(t.H - 1, (int)((y + 0.5f) * t.H / th));
                    int syUp = Mathf.Min(t.H - 1, (int)((y + 1.5f) * t.H / th));
                    for (int x = 0; x < tw; x++)
                    {
                        int sx = Mathf.Min(t.W - 1, (int)((x + 0.5f) * t.W / tw));
                        byte m = t.Mask[sy * t.W + sx];
                        if (m == 0) { px[y * tw + x] = new Color32(0, 0, 0, 0); continue; }
                        bool surface = y == th - 1 || t.Mask[syUp * t.W + sx] == 0;
                        px[y * tw + x] = surface ? top : m == 2 ? steel : ground;
                    }
                }
                miniTex.SetPixels32(px);
                miniTex.Apply(false);
                miniVer = t.Version;
                miniTerrain = t;
                miniNext = Time.unscaledTime + 0.33f;
            }

            Rect r = miniRect;
            var old = GUI.color;
            GUI.Box(R(r.x - 4, r.y - 4, r.width + 8, r.height + 8), GUIContent.none, sPanel);
            GUI.color = new Color(1f, 1f, 1f, 0.95f);
            GUI.DrawTexture(R(r), miniTex);

            float sx2 = r.width / Defs.MapW, sy2 = r.height / Defs.MapH;
            Vector2 ToMini(Vector2 p) => new Vector2(r.x + p.x * sx2, r.y + r.height - p.y * sy2);

            // Flüssigkeit
            float acidY = Mathf.Clamp(w.AcidLevel * sy2, 0f, r.height);
            Color liq = Themes.Current.LiqMid;
            GUI.color = new Color(liq.r, liq.g, liq.b, 0.75f);
            GUI.DrawTexture(R(r.x, r.y + r.height - acidY, r.width, acidY), texWhite);

            // Kisten
            foreach (var p in w.Projs)
            {
                if (!Defs.IsCrate(p.Kind)) continue;
                var mp = ToMini(p.Pos);
                GUI.color = p.Kind == Defs.CrateHealth ? new Color(1f, 0.3f, 0.3f) : new Color(1f, 0.85f, 0.3f);
                GUI.DrawTexture(R(mp.x - 2f, mp.y - 2f, 4f, 4f), texWhite);
            }

            // Figuren als farbige Pins (aktive Figur blinkt und ist größer)
            foreach (var b in w.Bots)
            {
                if (!b.Alive) continue;
                var team = w.Team(b.Team);
                Color tc = team != null ? (Color)team.Color : Color.white;
                var mp = ToMini(view != null ? view.BotRenderPos(b.Id) : b.Pos);
                bool active = b.Id == w.ActiveBot && w.Phase != Phase.GameOver;
                float s = active ? 7f : 5f;
                GUI.color = new Color(0f, 0f, 0f, 0.8f);
                GUI.DrawTexture(R(mp.x - s / 2f - 1f, mp.y - s - 2f, s + 2f, s + 2f), texWhite);
                GUI.color = active && Mathf.Repeat(Time.time * 3f, 1f) < 0.5f ? Color.white : tc;
                GUI.DrawTexture(R(mp.x - s / 2f, mp.y - s - 1f, s, s), texWhite);
                GUI.DrawTexture(R(mp.x - 0.5f, mp.y - 1f, 1f, 2f), texWhite);   // Nadel
            }

            // sichtbarer Bildausschnitt
            if (rig != null)
            {
                Vector2 c = rig.Pos * Defs.PPU;
                float hw = rig.HalfW * Defs.PPU, hh = rig.HalfH * Defs.PPU;
                var a = ToMini(new Vector2(c.x - hw, c.y + hh));
                var b2 = ToMini(new Vector2(c.x + hw, c.y - hh));
                float x0 = Mathf.Max(r.x, a.x), x1 = Mathf.Min(r.xMax, b2.x);
                float y0 = Mathf.Max(r.y, a.y), y1 = Mathf.Min(r.yMax, b2.y);
                if (x1 > x0 && y1 > y0)
                {
                    GUI.color = new Color(1f, 1f, 1f, 0.6f);
                    GUI.DrawTexture(R(x0, y0, x1 - x0, 1f), texWhite);
                    GUI.DrawTexture(R(x0, y1 - 1f, x1 - x0, 1f), texWhite);
                    GUI.DrawTexture(R(x0, y0, 1f, y1 - y0), texWhite);
                    GUI.DrawTexture(R(x1 - 1f, y0, 1f, y1 - y0), texWhite);
                }
            }
            GUI.color = old;

            // Klick/Tippen auf die Minikarte: Kamera dorthin
            var e = Event.current;
            if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && R(r).Contains(e.mousePosition) && rig != null)
            {
                Vector2 v = new Vector2((e.mousePosition.x / sc - r.x) / sx2, (r.y + r.height - e.mousePosition.y / sc) / sy2);
                rig.Pan(v / Defs.PPU - rig.Pos);
                e.Use();
            }
        }

        int lookEditTeam = -1;
        GUIStyle sCount;

        void DrawLookEditor(TeamState t)
        {
            GUILayout.BeginHorizontal();
            var prev = GUILayoutUtility.GetRect(S(150), S(150), GUILayout.Width(S(150)), GUILayout.Height(S(150)));
            DrawRoboPreview(prev, t.Color, t.Look);
            GUILayout.BeginVertical();
            for (int part = 0; part < 5; part++)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(Defs.LookParts[part], sSmall, GUILayout.Width(S(120)));
                int dir = 0;
                if (GUILayout.Button("<", sBtnSmall, GUILayout.Width(S(40)), GUILayout.Height(S(28)))) dir = -1;
                GUILayout.Label(Defs.LookName(part, t.Look[part]), sCenter, GUILayout.Width(S(190)));
                if (GUILayout.Button(">", sBtnSmall, GUILayout.Width(S(40)), GUILayout.Height(S(28)))) dir = 1;
                GUILayout.EndHorizontal();
                if (dir != 0)
                {
                    var look = (byte[])t.Look.Clone();
                    int n = Defs.LookCount(part);
                    look[part] = (byte)((look[part] + dir + n) % n);
                    ApplyLook(t, look);
                }
            }
            if (GUILayout.Button("Zufällig", sBtnSmall, GUILayout.Height(S(32))))
            {
                var look = new byte[5];
                for (int part = 0; part < 5; part++) look[part] = (byte)Random.Range(0, Defs.LookCount(part));
                ApplyLook(t, look);
            }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Label("      Gilt für alle Figuren des Teams und wird für die nächste Lobby gemerkt.", sTiny);
        }

        void ApplyLook(TeamState t, byte[] look)
        {
            System.Array.Copy(look, t.Look, 5);   // sofort anzeigen, der Host bestätigt per Lobby-Update
            SaveLook(look);
            SendLook(t, look);
        }

        /// <summary>Roboter-Vorschau aus denselben Teilen wie im Spiel.</summary>
        void DrawRoboPreview(Rect r, Color team, byte[] look)
        {
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(r, texWhite);
            GUI.color = old;
            // Ursprung = Körpermitte, Einheiten = Sprite-Pixel (wie im Spiel)
            float px = r.height / 42f;
            Vector2 c = new Vector2(r.center.x - px, r.y + r.height * 0.64f);
            void Part(Sprite s, float x, float y, Color col)
            {
                if (s == null) return;
                var tr = s.textureRect;
                var tex = s.texture;
                float w = tr.width * px, h = tr.height * px;
                Vector2 piv = s.pivot * px;
                var dst = new Rect(c.x + x * px - piv.x, c.y - y * px - (h - piv.y), w, h);
                var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
                var o = GUI.color;
                GUI.color = col;
                GUI.DrawTextureWithTexCoords(dst, tex, uv);
                GUI.color = o;
            }
            void Stick(float x)
            {
                var o = GUI.color;
                GUI.color = new Color(0.6f, 0.6f, 0.65f);
                GUI.DrawTexture(new Rect(c.x + (x - 0.5f) * px, c.y - 16f * px, px, 6.5f * px), texWhite);
                GUI.color = o;
            }
            if (look[3] != 1) { Stick(-3f); Part(ProcTex.SoftCircle, -3f, 16.5f, look[3] == 3 ? new Color(1f, 0.15f, 0.1f) : team); }
            if (look[3] == 2) { Stick(4f); Part(ProcTex.SoftCircle, 4f, 16.5f, team); }
            Part(ProcTex.BotTreads, 0f, -8f, Color.white);
            Part(ProcTex.BotBody, 0f, 0f, team);
            Part(ProcTex.RoboDecal(look[4]), 0f, 0f, Color.white);
            Part(ProcTex.RoboHead(look[0], team), 1f, 8.5f, Color.white);
            Part(ProcTex.RoboEyes(look[1]), 2.5f, 8f, Color.white);
            Part(ProcTex.RoboHat(look[2], team), 1f, ProcTex.HatBaseY(look[0], look[2]), Color.white);
            Part(ProcTex.BotArm, 2f, 0f, Color.white);
        }

        // ---------------- Punkte ----------------

        Vector2 pointsScroll, resultScroll;

        void DrawPoints()
        {
            var teams = LobbyTeams.ToArray();
            System.Array.Sort(teams, (a, b) => b.LobbyPoints.CompareTo(a.LobbyPoints));
            GUILayout.Label("Gesamtwertung dieser Lobby", sLabel);
            if (teams.Length == 0) GUILayout.Label("Noch keine Teams.", sSmall);
            for (int i = 0; i < teams.Length; i++)
            {
                var t = teams[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label((i + 1) + ".", sLabel, GUILayout.Width(S(44)));
                Swatch(t.Color, 22);
                GUILayout.Space(S(6));
                GUILayout.Label(t.Name + (i == 0 && t.LobbyPoints > 0 ? "  – Führung" : ""), sLabel, GUILayout.Width(S(300)));
                GUILayout.Label(t.LobbyPoints + " Pkt.", sLabel, GUILayout.Width(S(150)));
                GUILayout.Label(t.LobbyWins + " Siege", sSmall);
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(S(10));
            if (lastResult == null)
            {
                GUILayout.Label("Nach jedem Match steht hier, wer wofür wie viele Punkte bekommen hat.", sTiny);
                GUILayout.Label(PointRulesText(), sTiny);
                return;
            }
            GUILayout.Label("Letztes Match", sLabel);
            DrawResultTable(lastResult, false);
        }

        static string PointRulesText() => Loc.English
            ? "Points: damage +" + Defs.PtsPerDamage + "/HP • kill +" + Defs.PtsPerKill + " • win +" + Defs.PtsWin +
              " • surviving figure +" + Defs.PtsPerSurvivor + " • crate +" + Defs.PtsPerCrate +
              " • self damage " + Defs.PtsPerSelfDamage + "/HP • own figure destroyed " + Defs.PtsPerTeamKill
            : "Punkte: Schaden +" + Defs.PtsPerDamage + "/HP • Abschuss +" + Defs.PtsPerKill + " • Sieg +" + Defs.PtsWin +
              " • überlebende Figur +" + Defs.PtsPerSurvivor + " • Kiste +" + Defs.PtsPerCrate +
              " • Eigenschaden " + Defs.PtsPerSelfDamage + "/HP • eigene Figur erledigt " + Defs.PtsPerTeamKill;

        void DrawResultTable(MatchResult res, bool compact)
        {
            foreach (var row in res.Rows)
            {
                GUILayout.BeginHorizontal();
                Swatch(row.Color, 20);
                GUILayout.Space(S(6));
                GUILayout.Label(row.Name + (row.Win ? "  – Sieg" : ""), sLabel, GUILayout.Width(S(compact ? 220 : 280)));
                GUILayout.Label((row.Total >= 0 ? "+" : "") + row.Total + " Pkt.", sLabel, GUILayout.Width(S(150)));
                GUILayout.Label("Summe " + row.LobbyTotal, sSmall);
                GUILayout.EndHorizontal();
                if (!compact)
                {
                    var parts = new System.Collections.Generic.List<string>();
                    if (row.Damage != 0) parts.Add("Schaden " + row.Damage + " → +" + row.Damage * Defs.PtsPerDamage);
                    if (row.Kills != 0) parts.Add("Abschüsse " + row.Kills + " → +" + row.Kills * Defs.PtsPerKill);
                    if (row.Win) parts.Add("Sieg → +" + Defs.PtsWin);
                    if (row.Survivors != 0) parts.Add("Überlebende " + row.Survivors + " → +" + row.Survivors * Defs.PtsPerSurvivor);
                    if (row.Crates != 0) parts.Add("Kisten " + row.Crates + " → +" + row.Crates * Defs.PtsPerCrate);
                    if (row.SelfDamage != 0) parts.Add("Eigenschaden " + row.SelfDamage + " → " + row.SelfDamage * Defs.PtsPerSelfDamage);
                    if (row.TeamKills != 0) parts.Add("eigene Figuren erledigt " + row.TeamKills + " → " + row.TeamKills * Defs.PtsPerTeamKill);
                    GUILayout.Label("      " + (parts.Count > 0 ? string.Join("  •  ", parts) : "keine Punkte"), sTiny);
                }
            }
            if (res.Titles.Count > 0)
            {
                GUILayout.Space(S(6));
                GUILayout.Label("Titel", sLabel);
                foreach (var tt in res.Titles)
                {
                    GUILayout.BeginHorizontal();
                    Swatch(Defs.TeamColors[tt.ColorIdx % Defs.TeamColors.Length], 16);
                    GUILayout.Space(S(6));
                    GUILayout.Label(tt.Name, sSmall, GUILayout.Width(S(200)));
                    GUILayout.Label(tt.Team + "  (" + tt.Desc + ")", sSmall);
                    GUILayout.EndHorizontal();
                }
            }
        }

        /// <summary>Eine Zeile "Name  [-] Wert [+]" – nur der Host kann ändern.</summary>
        bool Stepper(string label, string value, out int dir)
        {
            dir = 0;
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, sLabel, GUILayout.Width(S(300)));
            if (IsHost)
            {
                if (GUILayout.Button("-", sButton, GUILayout.Width(S(50)))) dir = -1;
                GUILayout.Label(value, sCenter, GUILayout.Width(S(170)));
                if (GUILayout.Button("+", sButton, GUILayout.Width(S(50)))) dir = 1;
            }
            else GUILayout.Label(value, sCenter, GUILayout.Width(S(270)));
            GUILayout.EndHorizontal();
            return dir != 0;
        }

        void DrawRules()
        {
            var c = LobbyCfg;
            int d;
            GUILayout.Label("Regelwerk: " + c.modName + (IsHost ? "" : "  (stellt der Host ein)"), sSmall);
            if (Stepper("Figuren pro Team", c.figuresPerTeam.ToString(), out d))
                { int dd = d; EditCfg(x => x.figuresPerTeam = Mathf.Clamp(x.figuresPerTeam + dd, 1, 6)); }
            if (Stepper("Zugzeit", c.turnTime + " s", out d))
                { int dd = d; EditCfg(x => x.turnTime = Mathf.Clamp(x.turnTime + dd * 5, 10, 120)); }
            if (Stepper("Sudden Death (Säure steigt)", c.suddenDeathRound <= 0 ? "aus" : "nach Runde " + c.suddenDeathRound, out d))
                { int dd = d; EditCfg(x => x.suddenDeathRound = StepSd(x.suddenDeathRound, dd)); }
            if (Stepper("Säure-Anstieg pro Runde", c.map.acidRise + " px", out d))
                { int dd = d; EditCfg(x => x.map.acidRise = Mathf.Clamp(x.map.acidRise + dd * 10, 0, 200)); }
            if (Stepper("Welt", c.map.theme, out d))
                { int dd = d; EditCfg(x => x.map.theme = Themes.Names[(Themes.NameIndex(x.map.theme) + dd + Themes.Names.Length) % Themes.Names.Length]); }
            if (Stepper("Karte", c.map.style, out d))
                { int dd = d; EditCfg(x => x.map.style = Defs.MapStyles[(ModConfig.StyleIndex(x.map.style) + dd + Defs.MapStyles.Length) % Defs.MapStyles.Length]); }
            if (Stepper("Kartengröße", c.map.size, out d))
                { int dd = d; EditCfg(x => x.map.size = ModConfig.Sizes[Mathf.Clamp(ModConfig.SizeIndex(x.map.size) + dd, 0, ModConfig.Sizes.Length - 1)]); }
            {
                // Eigene Karte aus dem Karten-Editor (ersetzt Karte, Größe und Kartenobjekte)
                bool hasCustom = !string.IsNullOrEmpty(c.map.customData);
                string label = hasCustom ? c.map.customName : Loc.T("keine (Zufallskarte)");
                if (Stepper("Eigene Karte", label, out d) && IsHost)
                {
                    var names = MapStore.Names();
                    int cur = hasCustom ? names.IndexOf(c.map.customName) : -1;
                    int nx = cur + d;
                    if (nx < -1) nx = names.Count - 1;
                    if (nx >= names.Count) nx = -1;
                    string nm = nx >= 0 ? names[nx] : "";
                    string data = nx >= 0 ? MapStore.LoadRaw(nm) : "";
                    EditCfg(x => { x.map.customName = nm; x.map.customData = data; });
                }
                if (hasCustom) GUILayout.Label("Eigene Karte aktiv – Karte und Kartengröße oben werden ignoriert. Karten zeichnest du im Hauptmenü unter „Karten-Editor“.", sTiny);
            }
            if (Stepper("Leben pro Figur", c.startHp + " HP", out d))
                { int dd = d; EditCfg(x => x.startHp = StepHp(x.startHp, dd)); }
            if (Stepper("Wind", Mathf.RoundToInt(c.wind * 100) + " %", out d))
                { int dd = d; EditCfg(x => x.wind = Mathf.Clamp(x.wind + dd * 0.25f, 0f, 5f)); }
            if (Stepper("Schaden", Mathf.RoundToInt(c.damage * 100) + " %", out d))
                { int dd = d; EditCfg(x => x.damage = Mathf.Clamp(x.damage + dd * 0.25f, 0f, 10f)); }
            GUILayout.Label("Weitere Werte (Schwerkraft, Sprungkraft, Geländeform, jede einzelne Waffe …) im Tab „Mod (JSON)“.", sTiny);
        }

        void EditCfg(System.Action<ModConfig> change)
        {
            if (!IsHost) return;
            Defer(() =>
            {
                var c = LobbyCfg.Clone();
                change(c);
                c.Sanitize();
                SendConfig(c.ToJson(false));
            });
        }

        void SendConfig(string json)
        {
            net.SendToServer(MsgIO.Build(MsgType.SetConfig, w => w.Write(json)));
        }

        ModSections.Section jsonSec = new ModSections.Section { Kind = ModSections.Kind.Rules, Label = "Regeln" };
        Vector2 jsonListScroll;

        void SelectJsonSection(ModSections.Section sec)
        {
            jsonSec = sec;
            jsonText = ModSections.Get(LobbyCfg, sec);
            jsonScroll = Vector2.zero;
            jsonStatus = "";
        }

        /// <summary>Übernimmt ein neues Regelwerk und zeigt den Abschnitt danach neu an.</summary>
        void ApplyJsonResult(ModConfig c, string msg, ModSections.Section? select = null)
        {
            SendConfig(c.ToJson(false));
            var list = ModSections.List(c);
            var want = select ?? jsonSec;
            var found = list.Find(x => ModSections.Same(x, want));
            jsonSec = found.Label != null ? found : list[0];
            jsonText = ModSections.Get(c, jsonSec);
            jsonStatus = msg;
        }

        void DrawJson()
        {
            var cfg = LobbyCfg;
            var list = ModSections.List(cfg);
            if (!list.Exists(x => ModSections.Same(x, jsonSec)))
            {
                var first = list[0];
                Defer(() => SelectJsonSection(first));
            }

            GUILayout.Label(IsHost
                ? "Jeder Abschnitt ist ein eigenes JSON. Links auswählen, rechts bearbeiten, „Übernehmen“ schickt ihn an alle."
                : "Die Abschnitte des Hosts. Du kannst sie kopieren und selbst als Host einfügen.", sTiny);

            float viewH = S(IsHost ? 300 : 340);
            GUILayout.BeginHorizontal();

            // ---- Abschnittsliste ----
            jsonListScroll = GUILayout.BeginScrollView(jsonListScroll, false, true, GUILayout.Width(S(250)), GUILayout.Height(viewH));
            HandleWheel(ref jsonListScroll, viewH, S(250));
            var small = new GUIStyle(sButton) { fontSize = Fs(13), alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
            foreach (var sec in list)
            {
                var old = GUI.color;
                if (ModSections.Same(sec, jsonSec)) GUI.color = new Color(1f, 0.7f, 0.4f);
                if (GUILayout.Button(sec.Label, small, GUILayout.Height(S(34))))
                {
                    var sel = sec;
                    Defer(() => SelectJsonSection(sel));
                }
                GUI.color = old;
            }
            GUILayout.EndScrollView();

            // ---- Editor ----
            GUILayout.BeginVertical();
            GUILayout.Label(jsonSec.Label ?? "", sSmall);
            var ta = new GUIStyle(sField) { fixedHeight = 0, wordWrap = true, fontSize = Fs(14) };
            float edH = viewH - S(34);
            float innerW = S(820 - 48) - S(250) - S(78);
            float textH = Mathf.Max(edH, ta.CalcHeight(new GUIContent(jsonText ?? ""), innerW - S(20)) + S(20));
            GUILayout.BeginHorizontal();
            jsonScroll = GUILayout.BeginScrollView(jsonScroll, false, true, GUILayout.Height(edH), GUILayout.Width(innerW));
            HandleWheel(ref jsonScroll, edH, innerW);
            jsonText = GUILayout.TextArea(jsonText ?? "", ta, GUILayout.Height(textH));
            GUILayout.EndScrollView();
            GUILayout.BeginVertical(GUILayout.Width(S(60)));
            if (GUILayout.Button("Auf", sButton, GUILayout.Width(S(56)))) jsonScroll.y = Mathf.Max(0f, jsonScroll.y - edH * 0.8f);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Ab", sButton, GUILayout.Width(S(56)))) jsonScroll.y = Mathf.Min(textH - edH, jsonScroll.y + edH * 0.8f);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();

            // ---- Knöpfe ----
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Neu laden", sButton)) { jsonText = ModSections.Get(cfg, jsonSec); jsonStatus = ""; }
            if (GUILayout.Button("Kopieren", sButton)) { WebBridge.Copy(jsonText); jsonStatus = "Abschnitt kopiert."; }
            if (GUILayout.Button("Einfügen", sButton)) { jsonText = GUIUtility.systemCopyBuffer ?? ""; jsonStatus = ""; }
            GUILayout.EndHorizontal();
            if (IsHost)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Übernehmen", sButton))
                {
                    string txt = jsonText;
                    var sec = jsonSec;
                    Defer(() =>
                    {
                        try
                        {
                            var c = ModSections.Apply(LobbyCfg, sec, txt);
                            if (sec.Kind == ModSections.Kind.Custom && sec.Index < 0)
                                ApplyJsonResult(c, "Neue eigene Waffe hinzugefügt.",
                                    new ModSections.Section { Kind = ModSections.Kind.Custom, Index = c.custom.Length - 1 });
                            else ApplyJsonResult(c, "Übernommen: " + sec.Label);
                        }
                        catch (System.Exception e) { jsonStatus = "Fehler im JSON: " + e.Message; }
                    });
                }
                if (jsonSec.Kind == ModSections.Kind.Custom && jsonSec.Index >= 0)
                {
                    if (GUILayout.Button("Waffe löschen", sButton))
                    {
                        int idx = jsonSec.Index;
                        Defer(() => ApplyJsonResult(ModSections.RemoveCustom(LobbyCfg, idx), "Eigene Waffe gelöscht.",
                            new ModSections.Section { Kind = ModSections.Kind.Rules }));
                    }
                    if (GUILayout.Button("Als neue Waffe", sButton))
                    {
                        string txt = jsonText;
                        Defer(() =>
                        {
                            try
                            {
                                var c = ModSections.AddCustom(LobbyCfg, txt);
                                ApplyJsonResult(c, "Als neue eigene Waffe hinzugefügt.",
                                    new ModSections.Section { Kind = ModSections.Kind.Custom, Index = c.custom.Length - 1 });
                            }
                            catch (System.Exception e) { jsonStatus = "Fehler: " + e.Message; }
                        });
                    }
                }
                else if (jsonSec.Kind != ModSections.Kind.Custom && GUILayout.Button("Abschnitt zurücksetzen", sButton))
                {
                    var sec = jsonSec;
                    Defer(() => ApplyJsonResult(ModSections.Reset(LobbyCfg, sec), "Auf Standard zurückgesetzt: " + sec.Label));
                }
                GUILayout.EndHorizontal();
            }
            if (!string.IsNullOrEmpty(jsonStatus)) GUILayout.Label(jsonStatus, sSmall);
        }

        /// <summary>Mausrad in der zuletzt begonnenen Scroll-Ansicht – funktioniert auch, wenn ein Textfeld den Fokus hat.</summary>
        /// <summary>
        /// Mausrad für die gerade begonnene Scroll-Ansicht – nur wenn die Maus auch darüber ist.
        /// (Innerhalb von BeginScrollView ist mousePosition in Inhalts-Koordinaten, der sichtbare Bereich
        /// liegt also bei scroll … scroll + Größe.) Vorher hat die Liste links das Rad auch für den Editor geschluckt.
        /// </summary>
        void HandleWheel(ref Vector2 scroll, float viewH, float viewW = 100000f)
        {
            var e = Event.current;
            if (e.type == EventType.ScrollWheel && new Rect(scroll.x, scroll.y, viewW, viewH).Contains(e.mousePosition))
            {
                scroll.y = Mathf.Max(0f, scroll.y + e.delta.y * S(20));
                e.Use();
            }
            DragScroll(ref scroll, viewH, viewW);
        }

        void SendGear(TeamState t, int gear)
        {
            byte id = t.Id, g = (byte)gear;
            net.SendToServer(MsgIO.Build(MsgType.SetGear, w => { w.Write(id); w.Write(g); }));
        }

        static readonly int[] HpSteps = { 1, 25, 50, 100, 150, 200 };

        static int StepHp(int cur, int dir)
        {
            int idx = 0;
            for (int i = 0; i < HpSteps.Length; i++) if (HpSteps[i] <= cur) idx = i;
            return HpSteps[Mathf.Clamp(idx + dir, 0, HpSteps.Length - 1)];
        }

        static readonly int[] SdSteps = { 0, 2, 3, 4, 5, 6, 8, 10, 12, 15, 20 };

        int StepSd(int cur, int dir)
        {
            int idx = 0;
            for (int i = 0; i < SdSteps.Length; i++) if (SdSteps[i] <= cur) idx = i;
            return SdSteps[Mathf.Clamp(idx + dir, 0, SdSteps.Length - 1)];
        }

        int NextAllowedGear(int cur, int dir)
        {
            var c = LobbyCfg;
            int n = Defs.Gears.Length;
            for (int k = 1; k <= n; k++)
            {
                int g = ((cur + dir * k) % n + n) % n;
                if (c.GearAllowed(g)) return g;
            }
            return cur;
        }

        // Munitionsstufen: aus, 1..9, unbegrenzt
        static int StepAmmo(int cur, int dir)
        {
            int idx = cur < 0 ? 10 : Mathf.Clamp(cur, 0, 9);
            idx = Mathf.Clamp(idx + dir, 0, 10);
            return idx == 10 ? -1 : idx;
        }

        static string AmmoText(int v) => v < 0 ? "∞" : v == 0 ? "–" : v + "x";

        void DrawConfig()
        {
            var c = LobbyCfg;
            GUILayout.Label("Waffen-Preset" + (IsHost ? "" : " (stellt der Host ein)"), sLabel);
            GUILayout.BeginHorizontal();
            foreach (var pn in ModConfig.Presets)
            {
                bool cur = c.modName == pn;
                var oldc = GUI.color;
                if (cur) GUI.color = new Color(1f, 0.7f, 0.4f);
                GUI.enabled = IsHost;
                string pname = pn;
                if (GUILayout.Button(pn, sButton)) EditCfg(x => x.ApplyPreset(pname));
                GUI.enabled = true;
                GUI.color = oldc;
            }
            GUILayout.EndHorizontal();
            GUILayout.Label(PresetInfo(c.modName), sTiny);
            GUILayout.Space(S(6));
            GUILayout.Label("Start-Munition pro Team. „–“ = nicht zu Beginn. Mit „Kiste: an“ kann die Waffe trotzdem in Versorgungskisten stecken.", sTiny);

            int lastGroup = -1;
            foreach (int i in Defs.DisplayOrder())
            {
                if (i >= Defs.CustomBase) continue;   // eigene Waffen: siehe Werkstatt
                bool extra = Defs.IsExtra(i);
                int k = i - Defs.ExtraBase;
                var mod = extra ? (k < c.extras.Length ? c.extras[k] : null) : (i < c.weapons.Length ? c.weapons[i] : null);
                if (mod == null) continue;
                int g = Defs.GroupOf(i);
                if (g != lastGroup)
                {
                    lastGroup = g;
                    GUILayout.Space(S(6));
                    GUILayout.Label(g < Defs.GroupNames.Length ? Defs.GroupNames[g] : "Eigene Waffen", sLabel);
                }
                string nm = extra ? Defs.Extras[k].name : Defs.Weapons[i].Name;
                string desc = extra ? Defs.Extras[k].desc : Defs.Weapons[i].Desc;
                GUILayout.BeginHorizontal();
                var ir = GUILayoutUtility.GetRect(S(30), S(30), GUILayout.Width(S(30)), GUILayout.Height(S(30)));
                GUI.DrawTexture(ir, ProcTex.WeaponIcon(i).texture, ScaleMode.ScaleToFit);
                GUILayout.Label(nm, sLabel, GUILayout.Width(S(210)));
                int ammo = mod.ammo;
                if (IsHost)
                {
                    int wi = i, ki = k;
                    bool ex = extra;
                    if (GUILayout.Button("-", sButton, GUILayout.Width(S(44))))
                        EditCfg(x => { var m = ex ? x.extras[ki] : x.weapons[wi]; m.ammo = StepAmmo(m.ammo, -1); });
                    GUILayout.Label(AmmoText(ammo), sCenter, GUILayout.Width(S(60)));
                    if (GUILayout.Button("+", sButton, GUILayout.Width(S(44))))
                        EditCfg(x => { var m = ex ? x.extras[ki] : x.weapons[wi]; m.ammo = StepAmmo(m.ammo, +1); });
                    if (GUILayout.Button(mod.crates ? "Kiste: an" : "Kiste: aus", sButton, GUILayout.Width(S(130))))
                        EditCfg(x => { var m = ex ? x.extras[ki] : x.weapons[wi]; m.crates = !m.crates; });
                }
                else
                {
                    GUILayout.Label(AmmoText(ammo), sCenter, GUILayout.Width(S(148)));
                    GUILayout.Label(mod.crates ? "Kiste: an" : "Kiste: aus", sCenter, GUILayout.Width(S(130)));
                }
                GUILayout.Label(desc, sTiny);
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(S(10));
            GUILayout.Label("Erlaubte Ausrüstung", sLabel);
            for (int i = 0; i < Defs.Gears.Length; i++)
            {
                var g = Defs.Gears[i];
                bool on = c.GearAllowed(i);
                GUILayout.BeginHorizontal();
                GUILayout.Label(g.Name, sLabel, GUILayout.Width(S(240)));
                if (IsHost)
                {
                    int gi = i;
                    if (GUILayout.Button(on ? "AN" : "AUS", sButton, GUILayout.Width(S(158))))
                        EditCfg(x => x.gears[gi].allowed = !x.gears[gi].allowed);
                }
                else GUILayout.Label(on ? "AN" : "AUS", sCenter, GUILayout.Width(S(158)));
                GUILayout.Label(g.Desc, sTiny);
                GUILayout.EndHorizontal();
            }
        }

        static string PresetInfo(string p)
        {
            switch (p)
            {
                case "Standard": return "Alle Grundwaffen und ein paar Arsenal-Waffen von Anfang an, der Rest steckt in Kisten.";
                case "Klassisch": return "Nur die klassischen Waffen zu Beginn – alles Neue gibt es nur aus Kisten.";
                case "Chaos": return "Fast alles von Anfang an dabei, mehr Kisten. Wildes Durcheinander!";
                case "Kistenjagd": return "Nur Niete, Jetpack und ein Träger – alles andere muss man aus Kisten holen (viele Kisten).";
                default: return "Eigene Einstellung.";
            }
        }

        // ---------------- Mod-Werkstatt: eigene Waffen bauen ----------------

        CustomWeapon editW;
        int editIdx = -1;
        string edBehavior;
        bool edClusters;
        char paintCh = 'x';
        static readonly string[] ColorPresets = { "#E04030", "#F08C28", "#F5D23C", "#50B43E", "#3C6EE0", "#5AE8FF", "#AC5CE0", "#D8D8E0", "#7A4C28", "#303038" };

        void DrawWorkshop()
        {
            var cfg = LobbyCfg;
            if (editW == null)
            {
                GUILayout.Label(IsHost ? "Eigene Waffen bauen: Verhalten wählen, Werte einstellen, Symbol malen. Max. 8 Stück."
                                       : "Eigene Waffen des Hosts:", sSmall);
                for (int i = 0; i < cfg.custom.Length; i++)
                {
                    var c = cfg.custom[i];
                    GUILayout.BeginHorizontal();
                    var r = GUILayoutUtility.GetRect(S(40), S(40), GUILayout.Width(S(40)), GUILayout.Height(S(40)));
                    GUI.DrawTexture(r, ProcTex.IconSprite(c.icon, c.XColor(), new Vector2(0.5f, 0.5f)).texture, ScaleMode.ScaleToFit);
                    GUILayout.Label(c.name + "  –  " + c.behavior + "  •  " + AmmoText(c.ammo) + "  •  " + Mathf.RoundToInt(c.damage) + " Schaden", sLabel);
                    if (IsHost)
                    {
                        int ci = i;
                        if (GUILayout.Button("Bearbeiten", sButton, GUILayout.Width(S(140)))) { var cl = c.Clone(); Defer(() => { editW = cl; editIdx = ci; }); }
                        if (GUILayout.Button("X", sButton, GUILayout.Width(S(44))))
                            EditCfg(x =>
                            {
                                var list = new System.Collections.Generic.List<CustomWeapon>(x.custom);
                                if (ci < list.Count) list.RemoveAt(ci);
                                x.custom = list.ToArray();
                            });
                    }
                    GUILayout.EndHorizontal();
                }
                if (cfg.custom.Length == 0) GUILayout.Label("Noch keine eigenen Waffen.", sCenter);
                if (IsHost && cfg.custom.Length < 8)
                {
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("+ Neue Waffe", sButton)) Defer(() => { editW = CustomWeapon.Blank(); editW.Sanitize(); editIdx = -1; });
                    if (GUILayout.Button("+ Vorlage Lenkrakete", sButton)) Defer(() => { editW = CustomWeapon.GuidedMissile(); editW.Sanitize(); editIdx = -1; });
                    if (GUILayout.Button("+ Vorlage Splittergranate", sButton)) Defer(() => { editW = CustomWeapon.ClusterGrenade(); editW.Sanitize(); editIdx = -1; });
                    GUILayout.EndHorizontal();
                }
                return;
            }

            // ---- Editor ----
            var e = editW;
            int d;
            if (Event.current.type == EventType.Layout) { edBehavior = e.behavior; edClusters = e.clusters > 0; }
            GUILayout.BeginHorizontal();
            GUILayout.Label("Name", sLabel, GUILayout.Width(S(90)));
            e.name = Field("wname", "Name der Waffe", e.name, 24, GUILayout.Width(S(260)));
            GUILayout.Label("Kurz", sLabel, GUILayout.Width(S(60)));
            e.shortName = Field("wshort", "Kurzname", e.shortName, 8, GUILayout.Width(S(130)));
            GUILayout.EndHorizontal();

            if (Stepper("Verhalten", e.behavior, out d))
            {
                int bi = System.Array.IndexOf(CustomWeapon.Behaviors, e.behavior);
                int dd = d;
                Defer(() => e.behavior = CustomWeapon.Behaviors[((bi + dd) % CustomWeapon.Behaviors.Length + CustomWeapon.Behaviors.Length) % CustomWeapon.Behaviors.Length]);
            }
            string beh = edBehavior ?? e.behavior;
            GUILayout.Label("      " + Defs.BehaviorDesc(e.behavior), sTiny);
            if (Stepper("Munition", AmmoText(e.ammo), out d)) e.ammo = StepAmmo(e.ammo, d);
            if (Stepper("Schaden", Mathf.RoundToInt(e.damage).ToString(), out d)) e.damage = Mathf.Clamp(e.damage + d * 5f, 0f, 500f);
            if (Stepper("Explosionsradius", e.radius + " px", out d)) e.radius = Mathf.Clamp(e.radius + d * 2, 0, 200);
            if (Stepper(beh == "Strahl" ? "Reichweite" : "Geschwindigkeit", Mathf.RoundToInt(e.speed).ToString(), out d)) e.speed = Mathf.Clamp(e.speed + d * 50f, 50f, 3000f);
            if (beh != "Strahl")
            {
                if (Stepper("Schwerkraft", Mathf.RoundToInt(e.gravity * 100) + " %", out d)) e.gravity = Mathf.Clamp(e.gravity + d * 0.1f, -2f, 5f);
                if (Stepper("Wind-Einfluss", Mathf.RoundToInt(e.wind * 100) + " %", out d)) e.wind = Mathf.Clamp(e.wind + d * 0.1f, 0f, 5f);
            }
            if (beh == "Granate" || beh == "Mine")
                if (Stepper("Zünder", e.fuse.ToString("0.0") + " s", out d)) e.fuse = Mathf.Clamp(e.fuse + d * 0.5f, 0.1f, 30f);
            if (beh == "Granate")
                if (Stepper("Abprall", Mathf.RoundToInt(e.bounce * 100) + " %", out d)) e.bounce = Mathf.Clamp01(e.bounce + d * 0.05f);
            if (beh == "Rakete")
            {
                if (Stepper("Lenkbarkeit", Mathf.RoundToInt(e.turnRate) + " °/s", out d)) e.turnRate = Mathf.Clamp(e.turnRate + d * 20f, 10f, 720f);
                if (Stepper("Treibstoff (lenkbar)", e.fuel.ToString("0.0") + " s", out d)) e.fuel = Mathf.Clamp(e.fuel + d * 0.5f, 0.5f, 20f);
            }
            if (Stepper("Splitter", e.clusters.ToString(), out d)) e.clusters = Mathf.Clamp(e.clusters + d, 0, 12);
            if (edClusters && Stepper("Splitter-Schaden", Mathf.RoundToInt(e.clusterDamage).ToString(), out d)) e.clusterDamage = Mathf.Clamp(e.clusterDamage + d * 5f, 0f, 200f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Beendet den Zug", sLabel, GUILayout.Width(S(300)));
            if (GUILayout.Button(e.endsTurn ? "JA" : "NEIN (Werkzeug)", sButton, GUILayout.Width(S(270)))) e.endsTurn = !e.endsTurn;
            GUILayout.EndHorizontal();

            // ---- Design ----
            GUILayout.Space(S(8));
            GUILayout.Label("Design (12×12 Pixel) – Farbe wählen, dann ins Raster malen. „x“ = eigene Farbe:", sSmall);
            GUILayout.BeginHorizontal();
            foreach (var hex in ColorPresets)
            {
                Color pc;
                ColorUtility.TryParseHtmlString(hex, out pc);
                var r = GUILayoutUtility.GetRect(S(30), S(30), GUILayout.Width(S(30)), GUILayout.Height(S(30)));
                var old = GUI.color;
                GUI.color = pc;
                GUI.DrawTexture(r, texWhite);
                GUI.color = old;
                if (e.color == hex) { GUI.color = Color.white; GUI.DrawTexture(new Rect(r.x, r.yMax - S(4), r.width, S(4)), texWhite); GUI.color = old; }
                if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition)) { e.color = hex; paintCh = 'x'; Event.current.Use(); }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            // Palette
            GUILayout.BeginVertical(GUILayout.Width(S(120)));
            var xc = e.XColor();
            for (int i = 0; i < ProcTex.PaletteChars.Length; i += 2)
            {
                GUILayout.BeginHorizontal();
                for (int k = i; k < i + 2 && k < ProcTex.PaletteChars.Length; k++)
                {
                    char ch = ProcTex.PaletteChars[k];
                    var r = GUILayoutUtility.GetRect(S(50), S(30), GUILayout.Width(S(50)), GUILayout.Height(S(30)));
                    var old = GUI.color;
                    GUI.color = ch == '.' ? new Color(0.35f, 0.35f, 0.38f) : ProcTex.PaletteColor(ch, xc);
                    GUI.DrawTexture(r, texWhite);
                    GUI.color = old;
                    ShadowLabel(r, ch == '.' ? "leer" : ch == 'x' ? "x" : "", sTinyCenter, Color.white);
                    if (paintCh == ch) { GUI.color = Color.white; GUI.DrawTexture(new Rect(r.x, r.yMax - S(4), r.width, S(4)), texWhite); GUI.color = old; }
                    if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition)) { paintCh = ch; Event.current.Use(); }
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();

            // Raster
            float cell = S(22);
            var area = GUILayoutUtility.GetRect(cell * 12, cell * 12, GUILayout.Width(cell * 12), GUILayout.Height(cell * 12));
            var ev = Event.current;
            for (int y = 0; y < 12; y++)
                for (int x = 0; x < 12; x++)
                {
                    char ch = e.icon[y][x];
                    var r = new Rect(area.x + x * cell, area.y + y * cell, cell - 1, cell - 1);
                    var old = GUI.color;
                    GUI.color = ch == '.' ? (((x + y) & 1) == 0 ? new Color(0.25f, 0.25f, 0.28f) : new Color(0.3f, 0.3f, 0.33f)) : ProcTex.PaletteColor(ch, xc);
                    GUI.DrawTexture(r, texWhite);
                    GUI.color = old;
                }
            if ((ev.type == EventType.MouseDown || ev.type == EventType.MouseDrag) && area.Contains(ev.mousePosition))
            {
                int px = Mathf.Clamp((int)((ev.mousePosition.x - area.x) / cell), 0, 11);
                int py = Mathf.Clamp((int)((ev.mousePosition.y - area.y) / cell), 0, 11);
                var row = e.icon[py].ToCharArray();
                row[px] = paintCh;
                e.icon[py] = new string(row);
                ev.Use();
            }

            // Vorschau
            GUILayout.BeginVertical();
            GUILayout.Label("Vorschau", sSmall);
            var pr = GUILayoutUtility.GetRect(S(96), S(96), GUILayout.Width(S(96)), GUILayout.Height(S(96)));
            GUI.DrawTexture(pr, ProcTex.IconSprite(e.icon, xc, new Vector2(0.5f, 0.5f)).texture, ScaleMode.ScaleToFit);
            if (GUILayout.Button("Leeren", sButton, GUILayout.Width(S(140))))
                for (int y = 0; y < 12; y++) e.icon[y] = "............";
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();

            GUILayout.Space(S(8));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Speichern", sButton))
            {
                var saved = e.Clone();
                saved.Sanitize();
                int idx = editIdx;
                EditCfg(x =>
                {
                    var list = new System.Collections.Generic.List<CustomWeapon>(x.custom);
                    if (idx >= 0 && idx < list.Count) list[idx] = saved;
                    else if (list.Count < 8) list.Add(saved);
                    x.custom = list.ToArray();
                });
                Defer(() => editW = null);
            }
            if (GUILayout.Button("Abbrechen", sButton)) Defer(() => editW = null);
            GUILayout.EndHorizontal();
        }

        // ---------------- Match-HUD ----------------

        void ShadowLabel(Rect r, string text, GUIStyle st, Color c)
        {
            text = Loc.T(text);
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.75f * c.a);
            GUI.Label(new Rect(r.x + S(1.5f), r.y + S(1.5f), r.width, r.height), text, st);
            GUI.color = c;
            GUI.Label(r, text, st);
            GUI.color = old;
        }

        void DrawHudBtn(HudBtn b, string label, Color baseCol)
        {
            if (!b.Visible) return;
            var old = GUI.color;
            Color c = b.Held ? new Color(1f, 0.6f, 0.2f, 0.85f) : baseCol;
            GUI.color = c;
            GUI.DrawTexture(R(b.R), texWhite);
            GUI.color = new Color(1f, 1f, 1f, 0.25f);
            GUI.DrawTexture(R(b.R.x, b.R.y, b.R.width, 3), texWhite);
            GUI.color = old;
            ShadowLabel(R(b.R), label, sHudText, Color.white);
        }

        void DrawMatch()
        {
            var w = World;
            if (w == null || view == null) return;
            var cam = rig.Cam;

            // Namen + HP über den Bots
            for (int i = 0; i < w.Bots.Count; i++)
            {
                var b = w.Bots[i];
                if (!b.Alive) continue;
                var team = w.Team(b.Team);
                Vector3 sp = cam.WorldToScreenPoint(Defs.ToWorld(view.BotRenderPos(i)) + new Vector3(0f, 1.7f, 0f));
                if (sp.z < 0f) continue;
                float x = sp.x, y = Screen.height - sp.y;
                Color tc = team != null ? (Color)team.Color : Color.white;
                ShadowLabel(new Rect(x - S(70), y - S(34), S(140), S(20)), b.Name, sSmallCenter, tc);
                ShadowLabel(new Rect(x - S(70), y - S(16), S(140), S(20)), Mathf.CeilToInt(Mathf.Max(0f, b.Hp)).ToString(), sSmallCenter, Color.white);
            }

            // Schadenszahlen
            foreach (var f in floats)
            {
                Vector3 sp = cam.WorldToScreenPoint(new Vector3(f.Pos.x, f.Pos.y, 0f));
                float a = Mathf.Clamp01(1.6f - f.T);
                var c = f.Col; c.a = a;
                ShadowLabel(new Rect(sp.x - S(60), Screen.height - sp.y - S(14), S(120), S(28)), f.Text, sHudText, c);
            }

            if (miniVisible) DrawMinimap(w);
            DrawPing();

            // Team-Übersicht
            GUI.Box(R(teamPanel), GUIContent.none, sPanel);
            float maxHp = 1f;
            foreach (var t in w.Teams) maxHp = Mathf.Max(maxHp, w.TeamMaxHp(t.Id));
            float rowY = teamPanel.y + 8;
            for (int i = 0; i < w.Teams.Count; i++)
            {
                var t = w.Teams[i];
                float y0 = rowY;
                rowY += TeamRowHeight(t);
                bool compactRow = TeamRowH < 30f;
                // Mehrere Spieler im Team: alle Namen in Reihenfolge – wer jetzt bzw. als Nächstes dran ist
                if (t.MemberNames.Count > 1)
                {
                    int n = t.MemberNames.Count;
                    var at1 = w.ActiveTeam;
                    bool playing = at1 != null && at1.Id == t.Id && w.Phase != Phase.GameOver;
                    int start = (playing ? t.CurMember : t.NextMember) % n;
                    var order = new System.Text.StringBuilder(Loc.T(playing ? "dran: " : "als Nächstes: "));
                    for (int k = 0; k < n; k++)
                    {
                        if (k > 0) order.Append(" > ");
                        order.Append(t.MemberNames[(start + k) % n]);
                    }
                    ShadowLabel(R(teamPanel.x + 10, y0 + (compactRow ? 19 : 27), 236, 16), order.ToString(), sTiny,
                        playing ? Color.white : new Color(0.75f, 0.75f, 0.8f));
                }
                float hp = w.TeamHp(t.Id);
                string nm = t.Name + (t.Connected ? "" : " (weg)");
                ShadowLabel(R(teamPanel.x + 10, y0 - 2, 230, 20), nm + "  " + Mathf.CeilToInt(hp), sTiny, t.Color);
                // Ein Abschnitt pro Figur, getrennt durch Linien
                var old = GUI.color;
                float barX = teamPanel.x + 10, barW = 228f * Mathf.Clamp01(w.TeamMaxHp(t.Id) / maxHp), barY = y0 + (compactRow ? 13 : 18), barH = compactRow ? 6f : 9f;
                GUI.color = new Color(0f, 0f, 0f, 0.55f);
                GUI.DrawTexture(R(barX, barY, barW, barH), texWhite);
                float teamMax = Mathf.Max(1f, w.TeamMaxHp(t.Id));
                float x = barX;
                bool first = true;
                foreach (var b in w.Bots)
                {
                    if (b.Team != t.Id) continue;
                    float segW = barW * b.MaxHp / teamMax;
                    float fill = b.Alive ? Mathf.Clamp01(b.Hp / b.MaxHp) : 0f;
                    bool isActive = w.ActiveBot == b.Id && w.Phase != Phase.GameOver;
                    Color tc = t.Color;
                    GUI.color = isActive ? Color.Lerp(tc, Color.white, 0.35f) : tc;
                    if (fill > 0f) GUI.DrawTexture(R(x, barY, segW * fill, barH), texWhite);
                    if (!b.Alive)
                    {
                        GUI.color = new Color(0.6f, 0.1f, 0.1f, 0.45f);
                        GUI.DrawTexture(R(x, barY, segW, barH), texWhite);
                    }
                    if (!first)
                    {
                        GUI.color = new Color(0.05f, 0.03f, 0.06f, 1f);
                        GUI.DrawTexture(R(x - 1f, barY - 2f, 2f, barH + 4f), texWhite);
                    }
                    first = false;
                    x += segW;
                }
                GUI.color = old;
            }

            // Timer + Wind
            Rect tr = new Rect(VW / 2f - 80, 10, 160, 74);
            GUI.Box(R(tr), GUIContent.none, sPanel);
            string tt = "";
            string cap = "";
            switch (w.Phase)
            {
                case Phase.Turn: tt = Mathf.CeilToInt(Mathf.Max(0f, w.Timer)).ToString(); cap = w.Countdown > 0f ? "BEREIT MACHEN" : "ZUG"; break;
                case Phase.Retreat: tt = Mathf.CeilToInt(Mathf.Max(0f, w.Timer)).ToString(); cap = "RÜCKZUG!"; break;
                case Phase.Settle: tt = "…"; cap = "BITTE WARTEN"; break;
                case Phase.GameOver: tt = "-"; cap = "ENDE"; break;
            }
            Color tcol = w.Phase == Phase.Turn && w.Timer < 6f ? new Color(1f, 0.35f, 0.3f) : Color.white;
            ShadowLabel(R(tr.x, tr.y + 2, tr.width, 46), tt, sBig, tcol);
            ShadowLabel(R(tr.x, tr.y + 46, tr.width, 22), cap, sSmallCenter, new Color(0.9f, 0.8f, 0.7f));

            Rect wr = new Rect(VW / 2f - 110, 92, 220, 14);
            {
                var old = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, 0.55f);
                GUI.DrawTexture(R(wr), texWhite);
                GUI.color = new Color(0.5f, 0.9f, 1f, 0.95f);
                float half = wr.width / 2f;
                float len = Mathf.Abs(w.Wind) * half;
                float x0 = w.Wind >= 0 ? wr.x + half : wr.x + half - len;
                GUI.DrawTexture(R(x0, wr.y + 2, len, wr.height - 4), texWhite);
                GUI.color = Color.white;
                GUI.DrawTexture(R(wr.x + half - 1, wr.y - 2, 2, wr.height + 4), texWhite);
                GUI.color = old;
                string arrowTxt = w.Wind > 0.05f ? "Wind >>" : w.Wind < -0.05f ? "<< Wind" : "Windstill";
                ShadowLabel(R(wr.x, wr.y + 14, wr.width, 20), arrowTxt, sSmallCenter, new Color(0.8f, 0.95f, 1f));
            }

            // Sudden Death / Jetpack
            {
                string sdInfo = "";
                Color sdCol = new Color(0.75f, 1f, 0.5f);
                if (w.AcidRising) { sdInfo = Themes.Current.LiquidThe.ToUpperInvariant() + " STEIGT!"; sdCol = new Color(0.6f, 1f, 0.3f); }
                else if (w.SuddenDeathTurn > 0)
                {
                    if (w.Round < w.SuddenDeathTurn) sdInfo = "Runde " + Mathf.Max(1, w.Round) + "  •  " + Themes.Current.Liquid + " steigt nach Runde " + w.SuddenDeathTurn;
                    else { sdInfo = "Runde " + w.Round + "  •  SUDDEN DEATH: " + Themes.Current.Liquid + " steigt jede Runde"; sdCol = new Color(1f, 0.5f, 0.3f); }
                }
                else sdInfo = "Runde " + Mathf.Max(1, w.Round);
                if (sdInfo.Length > 0) ShadowLabel(R(VW / 2f - 330, wr.y + 34, 660, 22), sdInfo, sSmallCenter, sdCol);

                if (w.JetActive)
                {
                    Rect fr = new Rect(VW / 2f - 100, 152, 200, 12);
                    var old = GUI.color;
                    GUI.color = new Color(0f, 0f, 0f, 0.55f);
                    GUI.DrawTexture(R(fr), texWhite);
                    GUI.color = new Color(1f, 0.6f, 0.2f, 0.95f);
                    GUI.DrawTexture(R(fr.x, fr.y, fr.width * Mathf.Clamp01(w.JetFuel / (Defs.JetFuel * 1.5f)), fr.height), texWhite);
                    GUI.color = old;
                    ShadowLabel(R(fr.x, fr.y + 12, fr.width, 20), "Treibstoff", sSmallCenter, Color.white);
                }
            }

            // Banner
            if (Time.time < bannerUntil)
            {
                float a = Mathf.Clamp01((bannerUntil - Time.time) * 2f);
                var c = bannerCol; c.a = a;
                ShadowLabel(R(0, VH * 0.42f, VW, 50), banner, sBig, c);
            }

            // 3-2-1 vor dem Zug
            if (w.Phase == Phase.Turn && w.Countdown > 0f)
            {
                if (sCount == null) sCount = new GUIStyle(sBig) { fontSize = Fs(84) };
                int n = Mathf.CeilToInt(w.Countdown);
                float frac = w.Countdown - Mathf.Floor(w.Countdown);
                var at0 = w.ActiveTeam;
                Color cc = at0 != null ? (Color)at0.Color : Color.white;
                cc.a = Mathf.Clamp01(0.35f + frac);
                ShadowLabel(R(0, VH * 0.52f, VW, 100), n.ToString(), sCount, cc);
            }

            // Waffenleiste
            var at = w.ActiveTeam;
            bool anyWeap = false;
            for (int bi = 0; bi < barIdx.Count; bi++)
            {
                int i = barIdx[bi];
                var btn = bWeap[i];
                if (!btn.Visible || at == null) continue;
                anyWeap = true;
                var def = Defs.Def(i);
                int ammo = i < at.Ammo.Length ? at.Ammo[i] : 0;
                bool sel = (int)w.Weapon == i;
                bool empty = !Defs.HasAmmo(at, i);
                Color bc = sel ? new Color(1f, 0.55f, 0.15f, 0.95f) : empty ? new Color(0.2f, 0.2f, 0.2f, 0.7f) : new Color(0.16f, 0.12f, 0.16f, 0.9f);
                string key = bi < 9 ? (bi + 1).ToString() : bi == 9 ? "0" : "";
                DrawHudBtn(btn, "", bc);
                var ic = ProcTex.WeaponIcon(i).texture;
                var oldc = GUI.color;
                GUI.color = empty ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
                GUI.DrawTexture(R(btn.R.x + (btn.R.width - 30f) / 2f, btn.R.y + 3f, 30f, 30f), ic, ScaleMode.ScaleToFit);
                GUI.color = oldc;
                if (key.Length > 0) ShadowLabel(R(btn.R.x + 3, btn.R.y + 1, 20, 16), key, sTiny, new Color(1f, 1f, 1f, 0.7f));
                ShadowLabel(R(btn.R.x, btn.R.y + 32, btn.R.width, 24), def.Short + " " + (ammo < 0 ? "∞" : ammo + "x"), sTinyCenter, Color.white);
            }
            if (anyWeap)
            {
                // Gruppen-Beschriftung links neben jeder Zeile
                foreach (var br in barRows)
                {
                    if (!br.ShowLabel) continue;
                    string gn = br.Group < Defs.GroupNames.Length ? Defs.GroupNames[br.Group] : "Eigene Waffen";
                    GUI.Box(R(br.LabelRect), GUIContent.none, sPanel);
                    ShadowLabel(R(br.LabelRect), gn, sTinyCenter, new Color(1f, 0.8f, 0.45f));
                }
                var def = Defs.Def((int)w.Weapon);
                var r0 = bWeap[barIdx[0]].R;
                var rl = bWeap[barIdx[barIdx.Count - 1]].R;
                float ty = touchUi ? rl.y + rl.height + 6 : r0.y - 30;
                ShadowLabel(R(0, ty, VW, 26), def.Name + " – " + def.Desc, sSmallCenter, new Color(1f, 0.9f, 0.75f));
            }

            // Touch-Steuerung
            var bc2 = new Color(0.12f, 0.1f, 0.14f, 0.6f);
            DrawHudBtn(bLeft, "<", bc2);
            DrawHudBtn(bRight, ">", bc2);
            bool buildMode = w.Weapon == WeaponId.Girder;
            bool craneMode = w.Weapon == WeaponId.ScrapRain && w.Phase == Phase.Turn && !w.HasFired;
            bool tpMode = w.Weapon == WeaponId.Teleport && w.Phase == Phase.Turn && !w.HasFired;
            DrawStick(w);
            DrawHudBtn(bUp, buildMode ? "Drehen\n+" : (craneMode || tpMode) ? "Ziel\nhoch" : "Zielen\nhoch", bc2);
            DrawHudBtn(bDown, buildMode ? "Drehen\n-" : (craneMode || tpMode) ? "Ziel\nrunter" : "Zielen\nrunter", bc2);
            DrawHudBtn(bJump, w.JetActive ? "Jetpack\naus" : w.ReelActive ? "Seil\nloslassen" : craneMode ? "Richtung\nwechseln" : tpMode ? "–" : "Springen\n(2x Salto)", bc2);
            string fireLabel = w.JetActive ? "SCHUB\n(halten)" : buildMode ? "BAUEN" : craneMode ? "ABWERFEN" : tpMode ? "BEAMEN"
                             : !Defs.IsWeapon(w.Weapon) ? "WAFFE\nWÄHLEN" : Defs.Def((int)w.Weapon).Charged ? "FEUER\n(halten)" : "FEUER";
            DrawHudBtn(bFire, fireLabel, new Color(0.6f, 0.15f, 0.1f, 0.7f));
            DrawHudBtn(bMenu, paused ? "Zurück" : "Menü", new Color(0.12f, 0.1f, 0.14f, 0.75f));
            {
                var me = Event.current;
                if (bMenu.Visible && me.type == EventType.MouseDown && R(bMenu.R).Contains(me.mousePosition))
                {
                    paused = !paused;
                    audioPanel = false;
                    weaponMenu = false;
                    me.Use();
                }
            }
            DrawHudBtn(bWeapons, weaponMenu ? "Waffen\nzu" : "Waffen", bc2);

            // Waffen-Info: dauerhaft beim Zielen, auf der Seite, in die NICHT gezielt wird; beim Abfeuern weg
            var act = w.Active;
            if (IsMyTurn() && w.Phase == Phase.Turn && !w.HasFired && act != null && at != null && !Defs.IsWeapon(w.Weapon) && !w.JetActive && w.Countdown <= 0f)
            {
                // noch keine Waffe in der Hand: kleiner Hinweis statt Info-Tafel
                Rect hr = new Rect(VW / 2f - 230f, 154f, 460f, 34f);
                GUI.Box(R(hr), GUIContent.none, sPanel);
                ShadowLabel(R(hr), touchUi ? "Keine Waffe in der Hand – „Waffen“ antippen" : "Keine Waffe in der Hand – Rechtsklick, 1–9 oder Q/E",
                            sSmallCenter, new Color(1f, 0.85f, 0.5f));
            }
            else if (IsMyTurn() && w.Phase == Phase.Turn && !w.HasFired && act != null && at != null
                     && (!touchUi || (Time.time < weaponInfoUntil && !weaponMenu)))   // Handy: nur kurz nach dem Wechsel
            {
                int wi = (int)w.Weapon;
                var cd = Defs.Def(wi);
                int am = wi < at.Ammo.Length ? at.Ammo[wi] : 0;
                bool leftSide = act.Facing > 0 && !touchUi; // schaut nach rechts → Kasten links
                float ph = 172f;
                float py = leftSide ? Mathf.Max(170f, teamPanel.yMax + 10f) : (touchUi ? miniRect.yMax + 12f : 170f);
                Rect ir = new Rect(leftSide ? 12f : VW - 316f - safeR, py, 304f, ph);
                GUI.Box(R(ir), GUIContent.none, sPanel);
                GUI.DrawTexture(R(ir.x + 8, ir.y + 8, 36, 36), ProcTex.WeaponIcon(wi).texture, ScaleMode.ScaleToFit);
                ShadowLabel(R(ir.x + 52, ir.y + 12, 244, 28), cd.Name + "  " + (am < 0 ? "∞" : am + "x"), sSmall, new Color(1f, 0.75f, 0.35f));
                ShadowLabel(R(ir.x + 10, ir.y + 48, 286, 46), cd.Desc, sTiny, Color.white);
                ShadowLabel(R(ir.x + 10, ir.y + 94, 286, 52), Defs.HowTo(wi, touchUi), sTiny, new Color(0.75f, 0.95f, 1f));
                ShadowLabel(R(ir.x + 10, ir.y + ph - 24, 286, 20), touchUi ? "„Waffen“-Knopf: andere Waffe" : "Rechtsklick: andere Waffe", sTiny, new Color(1f, 1f, 1f, 0.6f));
            }

            // Lenkrakete in der Luft?
            if (IsMyTurn())
                foreach (var pr in w.Projs)
                    if (!pr.Frag && Defs.IsCustom((int)pr.Kind) && Defs.Custom((int)pr.Kind).behavior == "Rakete")
                    {
                        ShadowLabel(R(0, VH * 0.3f, VW, 30), "Rakete lenken: A/D bzw. < >", sSmallCenter, new Color(1f, 0.85f, 0.5f));
                        break;
                    }

            // Steuerungshilfe am PC
            if (!touchUi && IsMyTurn())
                ShadowLabel(R(14, VH - 28, VW - 28, 22),
                    "A/D laufen  •  W/S/Maus zielen  •  Shift/Linksklick = feuern  •  Leertaste springen (2x = Salto)  •  Rechtsklick: Waffen (dann Mausrad)  •  1-0, Q/E  •  Mausrad: Zoom  •  Rechts ziehen: Kamera",
                    sTiny, new Color(1f, 1f, 1f, 0.8f));
            else if (!IsMyTurn() && w.Phase != Phase.GameOver && at != null)
            {
                bool playing = false;
                foreach (var t in w.Teams) if (t.HasMember(net.LocalId)) { playing = true; break; }
                string line = Loc.T(at.Name + " ist am Zug …");
                if (!playing) line = Loc.T(touchUi ? "ZUSCHAUER – ziehen: Kamera, zwei Finger: Zoom" : "ZUSCHAUER – rechts ziehen: Kamera, Mausrad: Zoom") + "   •   " + line;
                ShadowLabel(R(0, VH - 34, VW, 24), line, sSmallCenter, new Color(1f, 1f, 1f, 0.8f));
            }

            // Spielende
            if (w.Phase == Phase.GameOver)
            {
                BeginPanel(700, lastResult != null ? 640 : 280);
                var wt = w.Winner >= 0 ? w.Team((byte)w.Winner) : null;
                string txt = wt != null ? wt.Name + " gewinnt!" : "Unentschieden!";
                var old = GUI.color;
                if (wt != null) GUI.color = wt.Color;
                GUILayout.Label(txt, sBig, GUILayout.Height(S(60)));
                GUI.color = old;
                if (lastResult != null)
                {
                    resultScroll = GUILayout.BeginScrollView(resultScroll, GUILayout.Height(S(400)));
                    HandleWheel(ref resultScroll, S(400));
                    DrawResultTable(lastResult, false);
                    GUILayout.EndScrollView();
                }
                if (IsHost)
                {
                    if (GUILayout.Button("Zurück zur Lobby", sButton))
                        net.SendToServer(MsgIO.Build(MsgType.RequestLobby, null));
                }
                else GUILayout.Label("Warte auf den Host …", sCenter);
                if (GUILayout.Button("Spiel verlassen", sButton)) Leave();
                EndPanel();
            }
            else if (paused && audioPanel) DrawAudio();
            else if (paused)
            {
                BeginPanel(620, IsHost ? 600 : 540);
                GUILayout.Label("Menü", sBig, GUILayout.Height(S(50)));
                GUILayout.Label("Das Spiel läuft für alle anderen weiter.", sSmall);
                if (GUILayout.Button("Weiter", sButton)) paused = false;
                GUILayout.Space(S(6));
                AudioRow("Musik", ref Sfx.MusicOn, ref Sfx.MusicVol, false);
                AudioRow("Effekte", ref Sfx.SfxOn, ref Sfx.SfxVol, true);
                GUILayout.Space(S(6));
                if (GUILayout.Button(Loc.T("Touch-Steuerung: ") + Loc.T(touchUi ? "AN" : "AUS"), sButton))
                {
                    touchUi = !touchUi;
                    PlayerPrefs.SetInt("sb_touch", touchUi ? 1 : 0);
                }
                if (IsHost && GUILayout.Button("Match abbrechen → Lobby", sButton))
                {
                    paused = false;
                    net.SendToServer(MsgIO.Build(MsgType.RequestLobby, null));
                }
                if (GUILayout.Button("Spiel verlassen", sButton)) Leave();
                EndPanel();
            }
        }
    }
}
