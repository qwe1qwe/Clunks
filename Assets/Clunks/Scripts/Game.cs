using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Clunks
{
    /// <summary>
    /// Zentrale Steuerung: Menüs, Verbindung, Match-Darstellung und Eingaben.
    /// Wird automatisch von <see cref="Bootstrap"/> erzeugt – keine Szene nötig.
    /// </summary>
    public partial class Game : MonoBehaviour
    {
        enum UiState { Menu, Browse, Connecting, Lobby, Match, Editor }
        UiState ui = UiState.Menu;

        Net net;
        readonly LanDiscovery disc = new LanDiscovery();
        Server server;

        // Lobby-Spiegel auf Clients
        readonly List<TeamState> cTeams = new List<TeamState>();
        ModConfig cCfg = ModConfig.Default();
        readonly List<int> barIdx = new List<int>();
        bool cInMatch;

        public WorldState World { get; private set; }
        public ScrapTerrain Terrain { get; private set; }
        WorldView view;
        Backdrop backdrop;
        Fx fx;
        CameraRig rig;

        string playerName = "Schrotti";
        string joinIp = "192.168.";
        string status = "";
        string localName2 = "";
        string connectTarget = "";
        string localIps = "";
        string joinCode = "";        // Online: Code zum Beitreten
        string hostCode = "";        // Online: eigener Code als Host
        string inviteCode;           // Einladungslink geöffnet, Name fehlt noch (Dialog)
        bool netBusy;
        bool touchUi;
        bool paused;

        // Match-UI
        int lastActive = -2, lastTurn = -1;

        // Ton
        readonly HashSet<int> seenProj = new HashSet<int>();
        readonly List<int> projTmp = new List<int>();
        bool audioPrevGrounded = true;
        int audioPrevBot = -1, lastTickSec = -1, lastCountSec = -1;
        Phase audioPrevPhase = Phase.Turn;
        string banner = "";
        Color bannerCol = Color.white;
        float bannerUntil;

        struct FloatText
        {
            public Vector2 Pos;
            public string Text;
            public Color Col;
            public float T;
        }
        readonly List<FloatText> floats = new List<FloatText>();

        // Eingabe
        readonly List<TouchPt> ptrs = new List<TouchPt>();
        readonly List<TouchPt> freePtrs = new List<TouchPt>();
        readonly Dictionary<int, Vector2> ptrPrev = new Dictionary<int, Vector2>();
        readonly Dictionary<int, bool> ptrUi = new Dictionary<int, bool>();
        readonly List<int> tmpIds = new List<int>();
        float pinchPrev;
        bool wheelUsed;
        float wheelAcc;
        bool lastAcidRising;
        int lastWeaponShown = -1;
        float weaponInfoUntil;
        float deathCamUntil;
        Vector3 deathCamPos;
        Vector2 lastMouse, lastPanMouse;
        bool mouseFiring;
        sbyte sMove, sAim;
        bool sFire;
        float lastSend;

        class HudBtn
        {
            public Rect R;
            public bool Held, Pressed, Visible;
        }
        HudBtn bLeft, bRight, bUp, bDown, bFire, bJump, bMenu, bWeapons;
        bool weaponMenu;                 // Waffenauswahl offen (Rechtsklick / Waffen-Knopf)
        Vector2 rmbStart;
        bool rmbDrag, rmbWasHeld;
        HudBtn[] bWeap;
        Rect teamPanel;
        Rect miniRect;
        bool miniVisible;
        float TeamRowH => World != null && World.Teams.Count > 8 ? 22f : 34f;   // bei vielen Teams kompakter
        float TeamRowHeight(TeamState t) => TeamRowH + (t.MemberNames.Count > 1 ? 15f : 0f);

        float sc = 1f;
        const float VH = 720f;
        float VW => Screen.width / sc;

        public bool IsHost => server != null;
        List<TeamState> LobbyTeams => server != null ? server.LobbyTeams : cTeams;
        readonly HashSet<ulong> cReady = new HashSet<ulong>();
        ulong cHostId;
        HashSet<ulong> ReadySet => server != null ? server.Ready : cReady;
        ulong HostId => server != null ? net.LocalId : cHostId;
        bool IsReady(ulong id) => id == HostId || ReadySet.Contains(id);
        ModConfig LobbyCfg => server != null ? server.Cfg : cCfg;
        bool LobbyInMatch => server != null ? server.InMatch : cInMatch;


        // Stahlträger-Ziel, Kamera-Fokus, Tippen
        Vector2 localTarget;
        bool localHasTarget;
        Vector2 focusPos;
        float focusUntil;

        // Punkte-Abrechnung des letzten Matches (für Spielende-Anzeige und Lobby-Tab „Punkte“)
        MatchResult lastResult;
        bool resultUnseen;
        bool lookSent;   // gespeichertes Roboter-Aussehen schon an den Host geschickt?
        float bubbleT;
        readonly Dictionary<int, Vector2> ptrStart = new Dictionary<int, Vector2>();
        readonly Dictionary<int, bool> ptrMoved = new Dictionary<int, bool>();
        readonly List<Vector2> taps = new List<Vector2>();

        // =====================================================================
        // Lebenszyklus
        // =====================================================================

        void Start()
        {
            InputBridge.Init();
            playerName = PlayerPrefs.GetString("sb_name", "Schrotti" + Random.Range(10, 99));
            joinIp = PlayerPrefs.GetString("sb_ip", "192.168.");
            touchUi = PlayerPrefs.GetInt("sb_touch", Application.isMobilePlatform ? 1 : 0) == 1;

            net = gameObject.AddComponent<Net>();
            net.ServerReceived = (id, d) => { if (server != null) server.Handle(id, d); };
            net.ServerClientConnected = id => { if (server != null) server.OnClientConnected(id); };
            net.ServerClientDisconnected = id => { if (server != null) server.OnClientDisconnected(id); };
            net.ClientReceived = HandleFromServer;
            net.ClientConnected = () =>
            {
                ui = UiState.Lobby;
                bool watch = watchOnly;
                net.SendToServer(MsgIO.Build(MsgType.Hello, w => { w.Write(playerName); w.Write(watch); }));
            };
            net.ClientDisconnected = reason =>
            {
                if (server == null && ui != UiState.Menu)
                {
                    Leave();
                    status = reason;
                }
            };

            sync = new NetSync((d, fast) => net.SendToServer(d, fast));
            rig = new CameraRig();
            SetupMobile();
            fx = new Fx { Rig = rig };
            backdrop = new Backdrop(rig.Cam);
            Sfx.Create(gameObject, rig.Cam);

            disc.ServerInfo = () =>
                MsgIO.Clean(playerName) + "|" + Defs.GamePort + "|" + (server != null ? server.Players.Count : 1) + "|" + (server != null && server.InMatch ? "1" : "0");

            bLeft = new HudBtn(); bRight = new HudBtn(); bUp = new HudBtn(); bDown = new HudBtn();
            bFire = new HudBtn(); bJump = new HudBtn(); bMenu = new HudBtn(); bWeapons = new HudBtn();
            bWeap = new HudBtn[Defs.Weapons.Length];
            for (int i = 0; i < bWeap.Length; i++) bWeap[i] = new HudBtn();

            // Einladungslink im Browser: …/?join=CODE
            if (WebBridge.IsWeb)
            {
                string j = WebBridge.QueryParam("join");
                if (!string.IsNullOrWhiteSpace(j))
                {
                    // Code sofort aus der Adresszeile nehmen (Streamer!) und nirgends anzeigen
                    WebBridge.ClearQuery();
                    string code = j.Trim().ToUpperInvariant();
                    if (PlayerPrefs.HasKey("sb_name")) JoinOnline(code);
                    else inviteCode = code;   // erst Namen abfragen (Einladungs-Dialog)
                }
            }
        }

        void OnApplicationQuit()
        {
            disc.Stop();
            if (net != null) net.Shutdown();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            sc = Screen.height / VH;

            disc.Update();
            if (server != null) server.Update(dt);

            if (server == null && World != null) sync.Pump(Time.unscaledTime, ApplyFromServer);
            PollTextInput();

            GatherPointers();

            bool inMatch = ui == UiState.Match && World != null && view != null;
            if (inMatch) UpdateMatch(dt);
            else rig.Follow(new Vector2(75f + Mathf.Sin(Time.time * 0.05f) * 45f, 30f));

            if (view != null) view.Update(dt, Time.time);
            if (inMatch) CameraFollow();

            rig.Update(dt);
            backdrop.Update(rig, World != null ? World.AcidLevel : Defs.AcidStart, Time.time);
            fx.Update(dt);

            for (int i = floats.Count - 1; i >= 0; i--)
            {
                var f = floats[i];
                f.T += dt;
                f.Pos += new Vector2(0f, dt * 0.9f);
                if (f.T > 1.6f) floats.RemoveAt(i);
                else floats[i] = f;
            }

            if (InputBridge.Down(K.Escape)) HandleEscape();
        }

        int lastEscFrame = -1;

        /// <summary>Esc: offene Waffenauswahl/Audio schließen, sonst Menü auf/zu. Einmal pro Frame (Input-System und IMGUI melden beide).</summary>
        void HandleEscape()
        {
            if (Time.frameCount == lastEscFrame) return;
            lastEscFrame = Time.frameCount;
            if (ui == UiState.Match)
            {
                if (weaponMenu) weaponMenu = false;
                else if (audioPanel) audioPanel = false;
                else paused = !paused;
            }
            else if (ui == UiState.Menu && audioPanel) audioPanel = false;
            else if (ui == UiState.Editor) { if (edShowLoad) edShowLoad = false; else ui = UiState.Menu; }
        }

        void LateUpdate()
        {
            if (Terrain != null) Terrain.Flush();
        }

        // =====================================================================
        // Verbindung
        // =====================================================================

        void SaveName()
        {
            playerName = MsgIO.Clean(playerName);
            PlayerPrefs.SetString("sb_name", playerName);
        }

        void HostGame(bool hotseat)
        {
            lookSent = false;
            lastResult = null;
            SaveName();
            status = "";
            if (net.Busy) { status = "Netzwerk fährt noch herunter – bitte gleich nochmal versuchen."; return; }
            hostCode = "";
            if (hotseat)
            {
                // Hot-Seat braucht kein Netzwerk – läuft so auch im Browser
                net.StartOffline();
                server = new Server(this, net, playerName);
                localName2 = "";   // weitere Spieler trägt man in der Lobby mit Namen ein
                ui = UiState.Lobby;
                return;
            }
            if (!net.StartHost(Defs.GamePort)) { status = "Host-Start fehlgeschlagen (Port 7777 belegt?)."; return; }
            server = new Server(this, net, playerName);
            disc.StartServer();
            localIps = LanDiscovery.LocalIPv4List();
            ui = UiState.Lobby;
        }

        async void HostOnline()
        {
            lookSent = false;
            lastResult = null;
            SaveName();
            status = "";
            if (net.Busy || netBusy) { status = "Bitte kurz warten …"; return; }
            netBusy = true;
            connectTarget = "Unity Relay";
            ui = UiState.Connecting;
            try
            {
                string code = await net.StartRelayHost(Defs.MaxTeams - 1 + Defs.SpectatorSlots);
                if (string.IsNullOrEmpty(code)) throw new System.Exception("Host konnte nicht gestartet werden.");
                hostCode = code;
                server = new Server(this, net, playerName);
                localIps = "";
                ui = UiState.Lobby;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Relay-Host: " + e);
                net.Shutdown();
                ui = UiState.Menu;
                status = "Online-Hosting fehlgeschlagen: " + ShortError(e, false);
            }
            netBusy = false;
        }

        async void JoinOnline(string code)
        {
            lookSent = false;
            lastResult = null;
            SaveName();
            status = "";
            if (string.IsNullOrWhiteSpace(code)) { status = "Bitte den Code des Hosts eingeben."; return; }
            if (net.Busy || netBusy) { status = "Bitte kurz warten …"; return; }
            netBusy = true;
            disc.Stop();
            connectTarget = "Online-Partie";   // Code nicht anzeigen (Streamer)
            ui = UiState.Connecting;
            try
            {
                if (!await net.StartRelayClient(code)) throw new System.Exception("Client konnte nicht gestartet werden.");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Relay-Join: " + e);
                net.Shutdown();
                ui = UiState.Menu;
                status = "Beitreten fehlgeschlagen: " + ShortError(e, true);
            }
            netBusy = false;
        }

        /// <summary>Kurze, verständliche Fehlerbeschreibung statt der kompletten Exception (Details stehen im Log).</summary>
        static string ShortError(System.Exception e, bool joining)
        {
            // nur Typnamen und Meldungen (ohne Stacktrace) auswerten
            var sb = new System.Text.StringBuilder();
            for (var x = e; x != null; x = x.InnerException) sb.Append(x.GetType().Name).Append(' ').Append(x.Message).Append(' ');
            string m = sb.ToString().ToLowerInvariant();
            if (joining && (m.Contains("join code") || m.Contains("joincode") || m.Contains("not found") || m.Contains("404")
                            || m.Contains("bad request")))
                return "Code ungültig oder die Partie gibt es nicht mehr.";
            if (joining && (m.Contains("full") || m.Contains("capacity")))
                return "Die Partie ist voll.";
            if (m.Contains("notlinked") || m.Contains("not linked") || m.Contains("projectid") || m.Contains("cloud project"))
                return "Online-Dienst ist nicht eingerichtet (siehe README).";
            if (m.Contains("timeout") || m.Contains("timed out"))
                return "Zeitüberschreitung – bitte nochmal versuchen.";
            if (m.Contains("network") || m.Contains("connect") || m.Contains("dns") || m.Contains("socket") || m.Contains("offline"))
                return "Keine Verbindung zum Online-Dienst.";
            if (m.Contains("auth") || m.Contains("sign in") || m.Contains("signin") || m.Contains("401") || m.Contains("403"))
                return "Anmeldung beim Online-Dienst fehlgeschlagen.";
            return "unbekannter Fehler – bitte nochmal versuchen.";
        }

        void Join(string ip, ushort port)
        {
            lookSent = false;
            lastResult = null;
            SaveName();
            status = "";
            if (string.IsNullOrWhiteSpace(ip)) return;
            ip = ip.Trim();
            PlayerPrefs.SetString("sb_ip", ip);
            if (net.Busy) { status = "Netzwerk fährt noch herunter – bitte gleich nochmal versuchen."; return; }
            disc.Stop();
            if (!net.StartClient(ip, port))
            {
                status = "Verbindung konnte nicht gestartet werden (IP prüfen).";
                ui = UiState.Menu;
                return;
            }
            connectTarget = ip;
            ui = UiState.Connecting;
        }

        void Leave()
        {
            lookSent = false;
            lastResult = null;
            net.Shutdown();
            server = null;
            EndMatchLocal();
            disc.Stop();
            cTeams.Clear();
            cSpectators.Clear();
            sync.Clear();
            cInMatch = false;
            paused = false;
            hostCode = "";
            ui = UiState.Menu;
        }

        // =====================================================================
        // Nachrichten vom Server
        // =====================================================================

        NetSync sync;                 // glättet und sagt voraus (nur als Mitspieler)
        bool watchOnly;               // beim Beitreten nur zuschauen
        readonly List<KeyValuePair<ulong, string>> cSpectators = new List<KeyValuePair<ulong, string>>();

        /// <summary>Schaut dieses Gerät nur zu (kein eigenes Team in der Lobby)?</summary>
        bool Spectating => server != null ? server.Spectators.Contains(net.LocalId) : cSpectators.Exists(k => k.Key == net.LocalId);
        string SpectatorNames
        {
            get
            {
                if (server != null) return server.SpectatorNames();
                var l = new List<string>();
                foreach (var k in cSpectators) l.Add(k.Value);
                return string.Join(", ", l);
            }
        }

        void HandleFromServer(byte[] data)
        {
            if (data.Length == 0) return;
            var type = (MsgType)data[0];
            if (type == MsgType.Lobby || type == MsgType.MatchStart)
            {
                // Lobby und Matchstart gelten sofort – vorher alles abarbeiten, was noch im Puffer liegt
                if (World != null) sync.Pump(Time.unscaledTime, ApplyFromServer, true);
                ApplyFromServer(data);
            }
            else if (World != null) sync.Enqueue(data, Time.unscaledTime);
        }

        void ApplyFromServer(byte[] data)
        {
            try
            {
                using (var ms = new MemoryStream(data))
                using (var r = new BinaryReader(ms))
                {
                    var t = (MsgType)r.ReadByte();
                    switch (t)
                    {
                        case MsgType.Lobby:
                            ReadLobby(r);
                            if (!cInMatch && World != null) EndMatchLocal();
                            if (World == null && ui != UiState.Menu) ui = UiState.Lobby;
                            break;
                        case MsgType.MatchStart:
                            BeginMatchLocal(WorldState.ReadStart(r), null);
                            break;
                        case MsgType.Snapshot:
                            if (World != null)
                            {
                                r.ReadUInt16();
                                r.ReadSingle();
                                bool hasAck = r.ReadBoolean();
                                ushort ack = r.ReadUInt16();
                                float age = r.ReadUInt16() / 1000f;
                                World.ReadSnapshot(r);
                                sync.OnSnapshot(World, Terrain, IsMyTurn(), hasAck, ack, age);
                            }
                            break;
                        case MsgType.TeamInfo:
                            if (World != null) World.ReadTeams(r);
                            break;
                        default:
                            HandleEvent(t, r);
                            break;
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("HandleFromServer: " + e);
            }
        }

        void ReadLobby(BinaryReader r)
        {
            cInMatch = r.ReadBoolean();
            if (r.ReadBoolean())   // Regelwerk kommt nur mit, wenn es sich geändert hat
            {
                string json = r.ReadString();
                try { cCfg = ModConfig.FromJson(json); } catch { }
            }
            int n = r.ReadByte();
            cTeams.Clear();
            for (int i = 0; i < n; i++)
            {
                var t = new TeamState();
                t.Id = r.ReadByte();
                t.Owner = r.ReadUInt64();
                t.Name = r.ReadString();
                t.ColorIdx = r.ReadByte();
                t.Gear = (GearId)r.ReadByte();
                t.ReadMembers(r);
                t.ReadLook(r);
                t.LobbyPoints = r.ReadInt32();
                t.LobbyWins = r.ReadInt16();
                cTeams.Add(t);
            }
            cReady.Clear();
            cHostId = r.ReadUInt64();
            int nr = r.ReadByte();
            for (int i = 0; i < nr; i++) cReady.Add(r.ReadUInt64());
            cSpectators.Clear();
            int ns = r.ReadByte();
            for (int i = 0; i < ns; i++) { ulong sid = r.ReadUInt64(); cSpectators.Add(new KeyValuePair<ulong, string>(sid, r.ReadString())); }
        }

        /// <summary>Vom Server (Host) für lokale Effekte aufgerufen.</summary>
        public void HandleServerEvent(byte[] data)
        {
            using (var ms = new MemoryStream(data))
            using (var r = new BinaryReader(ms))
            {
                var t = (MsgType)r.ReadByte();
                HandleEvent(t, r);
            }
        }

        /// <summary>Geräusche, die sich aus dem Zustand ergeben (Abschüsse, Sprünge, Dauergeräusche, Countdown).</summary>
        void UpdateAudio(WorldState w)
        {
            // neue Geschosse = Abschuss (Splitter nicht, sonst wird es zu laut)
            projTmp.Clear();
            foreach (var p in w.Projs)
            {
                projTmp.Add(p.Id);
                if (!seenProj.Contains(p.Id) && !p.Frag)
                {
                    bool mine = p.Kind == WeaponId.Mine;
                    Sfx.Play(mine ? Snd.Build : Snd.Launch, Defs.ToWorld(p.Pos), mine ? 0.35f : 0.7f, mine ? 1.8f : 1f);
                }
            }
            seenProj.Clear();
            foreach (int id in projTmp) seenProj.Add(id);

            // Sprung der aktiven Figur
            var a = w.Active;
            if (a != null && a.Alive)
            {
                if (a.Id == audioPrevBot && audioPrevGrounded && !a.Grounded && a.Vel.y > Defs.JumpVY * 0.5f)
                    Sfx.Play(Snd.Jump, Defs.ToWorld(a.Pos), 0.5f);
                audioPrevGrounded = a.Grounded;
                audioPrevBot = a.Id;
            }

            // Dauergeräusche
            Vector2? at = a != null ? (Vector2?)Defs.ToWorld(a.Pos) : null;
            Sfx.SetLoops(w.JetActive || w.ReelActive, w.TorchTime > 0f && w.Phase == Phase.Turn, w.AcidRising, at);

            // 3-2-1 vor dem Zug
            if (w.Phase == Phase.Turn && w.Countdown > 0f)
            {
                int cs = Mathf.CeilToInt(w.Countdown);
                if (cs != lastCountSec) { lastCountSec = cs; Sfx.Play(Snd.Tick, null, 0.7f, 0.8f); }
            }
            else if (lastCountSec != -1)
            {
                if (w.Phase == Phase.Turn) Sfx.Play(Snd.Chime, null, 0.5f, 1.3f);   // los!
                lastCountSec = -1;
            }

            // Countdown in den letzten 5 Sekunden des eigenen Zugs
            if (w.Phase == Phase.Turn && IsMyTurn() && !w.HasFired && w.Timer <= 5f && w.Timer > 0f)
            {
                int sec = Mathf.CeilToInt(w.Timer);
                if (sec != lastTickSec) { lastTickSec = sec; Sfx.Play(Snd.Tick, null, 0.5f); }
            }
            else lastTickSec = -1;

            if (w.Phase == Phase.GameOver && audioPrevPhase != Phase.GameOver)
            {
                Sfx.StopLoops();
                Sfx.Play(Snd.Win, null, 0.8f);
            }
            audioPrevPhase = w.Phase;
        }

        void HandleEvent(MsgType t, BinaryReader r)
        {
            switch (t)
            {
                case MsgType.EvExplosion:
                {
                    int cx = r.ReadInt32();
                    int cy = r.ReadInt32();
                    int rad = r.ReadInt16();
                    byte style = r.ReadByte();
                    if (server == null && Terrain != null && style != 6 && style != 7)
                    {
                        bool cut = style == 4;
                        Terrain.Carve(cx, cy, rad, cut);
                        if (World != null) World.Carves.Add(new Vector3Int(cx, cy, cut ? rad + ScrapTerrain.CutSteelFlag : rad));
                    }
                    if (style == 5) break;   // stilles Freischneiden (Figur steckte fest) – keine Effekte
                    Vector2 ep = new Vector2(cx, cy) / Defs.PPU;
                    if (style == 7) { Sfx.Play(Snd.Chime, ep, 0.7f); fx.Explosion(ep, rad / Defs.PPU * 0.5f, 1); break; }   // Heilung
                    if (style == 6) style = 0;   // ohne Krater, sonst wie eine normale Explosion
                    fx.Explosion(ep, rad / Defs.PPU, style);
                    if (style == 4) Sfx.Play(Snd.Crackle, ep, 0.45f);
                    else if (style == 1) Sfx.Play(Snd.ExplSmall, ep, 0.85f);
                    else if (style == 3) Sfx.Play(Snd.ExplBig, ep, 1f);
                    else Sfx.Play(Snd.ExplBig, ep, 0.85f, 1.12f);
                    if (style != 4 && style != 1) { focusPos = ep; focusUntil = Time.time + 2.2f; }
                    else if (style == 1 && Time.time > focusUntil) { focusPos = ep; focusUntil = Time.time + 1.2f; }
                    break;
                }
                case MsgType.EvBuild:
                {
                    int cx = r.ReadInt32();
                    int cy = r.ReadInt32();
                    int ang = r.ReadByte();
                    if (server == null && Terrain != null)
                    {
                        Terrain.Build(cx, cy, ang);
                        if (World != null) World.Carves.Add(new Vector3Int(cx, cy, -(ang + 1)));
                    }
                    Vector2 bp = new Vector2(cx, cy) / Defs.PPU;
                    Vector2 bd = Defs.GirderDir(ang) * (Defs.GirderLen / Defs.PPU * 0.5f);
                    fx.Sparks(bp - bd, 6, 5f);
                    fx.Sparks(bp + bd, 6, 5f);
                    fx.Smoke(bp, 1.2f);
                    Sfx.Play(Snd.Build, bp, 0.8f);
                    if (rig != null) rig.Shake(0.12f);
                    break;
                }
                case MsgType.EvZap:
                {
                    int n = r.ReadByte();
                    var pts = new List<Vector2>();
                    for (int i = 0; i < n; i++) pts.Add(r.ReadV2() / Defs.PPU);
                    fx.Zap(pts);
                    if (pts.Count > 0) Sfx.Play(Snd.Zap, pts[pts.Count - 1], 0.8f);
                    if (pts.Count > 1) { focusPos = pts[pts.Count - 1]; focusUntil = Time.time + 1.6f; }
                    break;
                }
                case MsgType.EvDamage:
                {
                    int id = r.ReadByte();
                    int amt = r.ReadInt16();
                    if (World == null) break;
                    Vector2 pos = view != null ? view.BotRenderPos(id) : (World.Bot(id) != null ? World.Bot(id).Pos : Vector2.zero);
                    floats.Add(new FloatText
                    {
                        Pos = (Vector2)Defs.ToWorld(pos) + new Vector2(0f, 2.2f),
                        Text = amt > 0 ? "-" + amt : "+" + (-amt),
                        Col = amt > 0 ? new Color(1f, 0.35f, 0.3f) : new Color(0.4f, 1f, 0.45f),
                        T = 0f
                    });
                    Sfx.Play(amt > 0 ? Snd.Hit : Snd.Heal, Defs.ToWorld(pos), amt > 0 ? 0.7f : 0.5f);
                    break;
                }
                case MsgType.EvPickup:
                {
                    var pp = r.ReadV2();
                    string txt = r.ReadString();
                    floats.Add(new FloatText
                    {
                        Pos = (Vector2)Defs.ToWorld(pp) + new Vector2(0f, 1.5f),
                        Text = txt,
                        Col = new Color(1f, 0.9f, 0.35f),
                        T = 0f
                    });
                    Sfx.Play(Snd.Heal, pp / Defs.PPU, 0.7f, 1.3f);
                    break;
                }
                case MsgType.EvCrate:
                {
                    var cp = r.ReadV2();
                    focusPos = cp / Defs.PPU;
                    focusUntil = Time.time + 1.4f;
                    banner = "Versorgung!";
                    bannerCol = new Color(1f, 0.85f, 0.3f);
                    bannerUntil = Time.time + 1.4f;
                    break;
                }
                case MsgType.EvMatchResult:
                    lastResult = MatchResult.Read(r);
                    resultUnseen = true;
                    break;
                case MsgType.EvQuake:
                    if (rig != null) rig.Shake(1.1f);
                    Sfx.Play(Snd.ExplBig, null, 0.9f);
                    banner = "SCHROTTBEBEN!";
                    bannerCol = new Color(1f, 0.6f, 0.2f);
                    bannerUntil = Time.time + 1.6f;
                    break;
                case MsgType.EvGust:
                {
                    var o = r.ReadV2();
                    sbyte gx = r.ReadSByte(), gy = r.ReadSByte();
                    short rg = r.ReadInt16();
                    Vector2 gd = new Vector2(gx, gy) / 100f;
                    fx.Gust(o / Defs.PPU, gd, rg / Defs.PPU);
                    Sfx.Play(Snd.Gust, o / Defs.PPU, 0.8f);
                    break;
                }
                case MsgType.EvSplash:
                {
                    var p = r.ReadV2();
                    fx.Splash(p / Defs.PPU);
                    Sfx.Play(Snd.Splash, p / Defs.PPU, 0.7f);
                    break;
                }
                case MsgType.EvTracer:
                {
                    var a = r.ReadV2();
                    var b = r.ReadV2();
                    fx.Tracer(a / Defs.PPU, b / Defs.PPU);
                    Sfx.Play(Snd.Shot, a / Defs.PPU, 0.55f);
                    break;
                }
                case MsgType.EvWhack:
                {
                    var p = r.ReadV2();
                    sbyte f = r.ReadSByte();
                    fx.Whack(p / Defs.PPU, f);
                    Sfx.Play(Snd.Clang, p / Defs.PPU, 0.8f);
                    break;
                }
            }
        }

        // =====================================================================
        // Match lokal starten / beenden
        // =====================================================================

        public void BeginMatchLocal(WorldState ws, ScrapTerrain t)
        {
            EndMatchLocal();
            sync.Clear();
            World = ws;
            Defs.Apply(ws.Cfg);
            if (t == null)
            {
                t = new ScrapTerrain(Defs.MapW, Defs.MapH);
                var cmap = CustomMap.Decode(ws.Cfg.map.customData);
                if (cmap != null) t.LoadCustom(cmap);
                else t.Generate(ws.Seed, ws.MapStyle, ws.Cfg.map);
                foreach (var c in ws.Carves)
                {
                    if (c.z > 0) t.CarveEntry(c.x, c.y, c.z);
                    else t.Build(c.x, c.y, -c.z - 1);
                }
            }
            Themes.Set(ws.MapTheme);
            backdrop.ApplyTheme(Themes.Current);
            Terrain = t;
            Terrain.BuildVisual();
            view = new WorldView(ws, t, fx);
            lastActive = -2;
            lastTurn = -1;
            paused = false;
            focusUntil = 0f;
            localHasTarget = false;
            bWeap = new HudBtn[Defs.WeaponCount];
            for (int i = 0; i < bWeap.Length; i++) bWeap[i] = new HudBtn();
            barIdx.Clear();
            displayOrder = Defs.DisplayOrder();
            floats.Clear();
            rig.SnapTo(new Vector2(Defs.MapW / 2f / Defs.PPU, 32f));
            rig.TargetSize = 16f;
            rig.MaxSize = Mathf.Max(40f, Defs.MapH / Defs.PPU * 0.75f);
            ui = UiState.Match;
        }

        public void EndMatchLocal()
        {
            if (view != null) { view.Destroy(); view = null; }
            if (rig != null) { rig.AutoMin = 0f; rig.OverrideSize = 0f; }
            if (Terrain != null) { Terrain.DestroyVisual(); Terrain = null; }
            World = null;
            floats.Clear();
            Sfx.StopLoops();
            seenProj.Clear();
            fx.Clear();
            if (ui == UiState.Match) ui = UiState.Lobby;
            if (lastResult != null) lobbyTab = 5;   // nach dem Match: Punkte zeigen
        }

        // ---------------- Robo-Werkstatt: Aussehen merken ----------------

        static byte[] SavedLook()
        {
            string s = PlayerPrefs.GetString("sb_look", "");
            var parts = s.Split(',');
            if (parts.Length != 5) return null;
            var b = new byte[5];
            for (int i = 0; i < 5; i++) { if (!byte.TryParse(parts[i], out b[i])) return null; }
            return b;
        }

        static void SaveLook(byte[] look)
        {
            PlayerPrefs.SetString("sb_look", string.Join(",", look));
            PlayerPrefs.Save();
        }

        void SendLook(TeamState t, byte[] look)
        {
            byte id = t.Id;
            var copy = (byte[])look.Clone();
            net.SendToServer(MsgIO.Build(MsgType.SetLook, w => { w.Write(id); w.Write(copy, 0, 5); }));
        }

        /// <summary>Beim Betreten der Lobby das zuletzt gebaute Roboter-Aussehen fürs eigene Team übernehmen.</summary>
        void ApplySavedLookOnce()
        {
            if (lookSent || World != null) return;
            TeamState mine = null;
            foreach (var t in LobbyTeams) if (t.HasMember(net.LocalId)) { mine = t; break; }
            if (mine == null) return;
            lookSent = true;
            var saved = SavedLook();
            if (saved == null) return;
            bool same = true;
            for (int i = 0; i < 5; i++) if (mine.Look[i] != saved[i]) same = false;
            if (!same) SendLook(mine, saved);
        }

        // =====================================================================
        // Match-Eingabe
        // =====================================================================

        bool IsMine(TeamState t) => t != null && t.HasMember(net.LocalId);

        bool IsMyTurn()
        {
            var w = World;
            if (w == null) return false;
            var a = w.Active;
            if (a == null || !a.Alive) return false;
            if (w.Phase != Phase.Turn && w.Phase != Phase.Retreat) return false;
            var t = w.ActiveTeam;
            return t != null && t.CurrentId == net.LocalId;
        }

        Vector2 ToV(Vector2 screen) => new Vector2(screen.x / sc, (Screen.height - screen.y) / sc);

        void GatherPointers()
        {
            ptrs.Clear();
            InputBridge.Touches(ptrs);
            if (ptrs.Count == 0 && InputBridge.HasMouse && InputBridge.MouseHeld(0))
                ptrs.Add(new TouchPt { Id = -1, Screen = InputBridge.MousePos, Began = InputBridge.MouseDown(0) });

            taps.Clear();
            foreach (var p in ptrs)
            {
                if (p.Began || !ptrUi.ContainsKey(p.Id))
                {
                    ptrUi[p.Id] = OverHud(ToV(p.Screen));
                    ptrStart[p.Id] = p.Screen;
                    ptrMoved[p.Id] = false;
                }
                Vector2 st;
                if (ptrStart.TryGetValue(p.Id, out st) && (p.Screen - st).sqrMagnitude > 18f * 18f * sc * sc)
                    ptrMoved[p.Id] = true;
            }

            tmpIds.Clear();
            foreach (var kv in ptrUi)
            {
                bool present = false;
                foreach (var p in ptrs) if (p.Id == kv.Key) { present = true; break; }
                if (!present) tmpIds.Add(kv.Key);
            }
            foreach (var id in tmpIds)
            {
                // Losgelassen ohne Ziehen und nicht auf der UI = Tippen in die Welt
                bool moved, onUi;
                Vector2 last;
                if (ptrUi.TryGetValue(id, out onUi) && !onUi && ptrMoved.TryGetValue(id, out moved) && !moved
                    && ptrPrev.TryGetValue(id, out last))
                    taps.Add(last);
                ptrUi.Remove(id);
                ptrStart.Remove(id);
                ptrMoved.Remove(id);
            }
        }

        bool OverHud(Vector2 v)
        {
            if (ui != UiState.Match) return true;
            if (paused) return true;
            if (World != null && World.Phase == Phase.GameOver) return true;
            if (teamPanel.Contains(v)) return true;
            if (miniVisible && miniRect.Contains(v)) return true;
            if (bMenu.Visible && bMenu.R.Contains(v)) return true;
            HudBtn[] all = { bLeft, bRight, bUp, bDown, bFire, bJump, bWeapons };
            foreach (var b in all) if (b.Visible && Hit(b).Contains(v)) return true;
            if (stickVisible && (v - stickPos).sqrMagnitude < 1.35f * 1.35f * StickR * StickR) return true;
            foreach (var b in bWeap) if (b.Visible && b.R.Contains(v)) return true;
            if (!miniVisible) foreach (var br in barRows) if (br.ShowLabel && br.LabelRect.Contains(v)) return true;
            return false;
        }

        void LayoutHud()
        {
            var w = World;
            float W = VW;
            bool my = IsMyTurn() && !paused;
            bool turn = w.Phase == Phase.Turn && !w.HasFired;
            bool showTouch = touchUi && my;

            LayoutTouch(w, W, showTouch, turn);

            // Waffenleiste zeigt nur, was das aktive Team gerade wirklich hat (Munition > 0 oder unbegrenzt)
            barIdx.Clear();
            var barTeam = w.ActiveTeam;
            if (displayOrder != null)
                foreach (int i in displayOrder)
                    if (i < bWeap.Length && (barTeam != null ? Defs.HasAmmo(barTeam, i) : i < w.WeaponEnabled.Length && w.WeaponEnabled[i]))
                        barIdx.Add(i);

            // Waffenleiste: je Gruppe eine eigene Zeile (immer gleiche Reihenfolge), am PC unten, mit Touch oben
            float bw = 74f, bh = 58f, gap = 5f, labW = 96f;
            float areaX = 20f, areaW = W - 40f;
            if (touchUi) { bw = 66f; bh = 54f; areaX = 250f + safeL; areaW = W - 250f - 90f - safeL - safeR; }
            float rowX = areaX + labW;
            int perRow = Mathf.Max(1, Mathf.FloorToInt((areaW - labW + gap) / (bw + gap)));
            // Zeilen aufbauen
            barRows.Clear();
            int curGroup = -1, inRowCount = 0;
            for (int i = 0; i < barIdx.Count; i++)
            {
                int g = Defs.GroupOf(barIdx[i]);
                if (g != curGroup || inRowCount >= perRow)
                {
                    barRows.Add(new BarRow { Group = g, ShowLabel = g != curGroup, First = i });
                    curGroup = g; inRowCount = 0;
                }
                inRowCount++;
                barRows[barRows.Count - 1].Count = inRowCount;
            }
            int rows = Mathf.Max(1, barRows.Count);
            if (touchUi) bh = Mathf.Min(bh, (VH - 172f - 40f) / rows - gap);   // viele Waffen: Zeilen etwas flacher
            float y0 = touchUi ? 172f : VH - 34f - rows * (bh + gap) + gap;
            if (!(my && turn)) weaponMenu = false;
            bool weapVis = weaponMenu && my && turn && !w.Charging && !w.JetActive && w.TorchTime <= 0f;
            foreach (var b in bWeap) b.Visible = false;
            for (int r = 0; r < barRows.Count; r++)
            {
                var br = barRows[r];
                float y = y0 + r * (bh + gap);
                br.LabelRect = new Rect(areaX, y, labW - 8f, bh);
                for (int k = 0; k < br.Count; k++)
                {
                    var b = bWeap[barIdx[br.First + k]];
                    b.R = new Rect(rowX + k * (bw + gap), y, bw, bh);
                    b.Visible = weapVis;
                }
            }

            // Minikarte unten links; mit Touch oben rechts, weil unten links Laufen und Zielen liegen
            float mw = touchUi ? 170f : 210f, mh = Mathf.Clamp(mw * Defs.MapH / Mathf.Max(1f, Defs.MapW), 50f, 120f);
            miniRect = touchUi ? new Rect(W - safeR - mw - 12f, 74f, mw, mh) : new Rect(12f, VH - mh - 40f, mw, mh);
            miniVisible = !weapVis;

            int teams = w.Teams.Count;
            float ph = 14f;
            foreach (var t in w.Teams) ph += TeamRowHeight(t);
            teamPanel = new Rect(10 + safeL, 10, 250, ph);
        }

        void UpdateButtons()
        {
            HudBtn[] all = { bLeft, bRight, bUp, bDown, bFire, bJump, bMenu, bWeapons };
            foreach (var b in all) UpdateBtn(b);
            foreach (var b in bWeap) UpdateBtn(b);
        }

        void UpdateBtn(HudBtn b)
        {
            bool held = false;
            if (b.Visible)
            {
                foreach (var p in ptrs)
                {
                    bool onUi;
                    if (!ptrUi.TryGetValue(p.Id, out onUi) || !onUi || p.Id == stickPtr) continue;
                    // Feuer/Springen: der Finger darf abrutschen, solange er dort begonnen hat (sonst löst der Schuss zu früh aus)
                    Vector2 st;
                    bool sticky = ptrStart.TryGetValue(p.Id, out st) && (b == bFire || b == bJump);
                    Vector2 v = ToV(sticky ? st : p.Screen);
                    if (Hit(b).Contains(v)) { held = true; break; }
                }
            }
            b.Pressed = held && !b.Held;
            b.Held = held;
        }

        /// <summary>Berührungsfläche: mit Touch etwas größer als der sichtbare Knopf.</summary>
        Rect Hit(HudBtn b)
        {
            if (!touchUi || b == bMenu || System.Array.IndexOf(bWeap, b) >= 0) return b.R;
            return new Rect(b.R.x - 8f, b.R.y - 8f, b.R.width + 16f, b.R.height + 16f);
        }

        void UpdateMatch(float dt)
        {
            var w = World;
            UpdateAudio(w);

            if (w.ActiveBot != lastActive || w.TurnNumber != lastTurn)
            {
                lastActive = w.ActiveBot;
                lastTurn = w.TurnNumber;
                localHasTarget = false;
                var a0 = w.Active;
                var t0 = w.ActiveTeam;
                if (a0 != null && t0 != null && w.Phase == Phase.Turn)
                {
                    // Hot-Seat: immer mit Spielername, damit klar ist, wer ans Gerät muss
                    bool hotseatOrMine = t0.CurrentId == net.LocalId;
                    string who = t0.CurrentName;
                    if (t0.MemberIds.Count > 1 && who != t0.Name) who += " (Team " + t0.Name + ")";
                    banner = hotseatOrMine ? "Du bist dran, " + who + "!" : who + " ist dran";
                    Sfx.Play(Snd.Chime, null, hotseatOrMine ? 0.6f : 0.35f);
                    bannerCol = t0.Color;
                    bannerUntil = Time.time + 2.4f;
                }
            }

            // Waffe gewechselt (eigener Zug): kurz Infotafel zeigen
            if (IsMyTurn() && w.Phase == Phase.Turn && !w.HasFired)
            {
                if ((int)w.Weapon != lastWeaponShown)
                {
                    if (lastWeaponShown >= 0) weaponInfoUntil = Time.time + 3f;
                    lastWeaponShown = (int)w.Weapon;
                }
            }
            else lastWeaponShown = -1;

            if (w.AcidRising && !lastAcidRising)
            {
                banner = Themes.Current.LiquidThe + " steigt!";
                bannerCol = new Color(0.6f, 1f, 0.3f);
                bannerUntil = Time.time + 2.5f;
                if (rig != null) rig.Shake(0.2f);
            }
            lastAcidRising = w.AcidRising;

            LayoutHud();
            UpdateStick();
            UpdateButtons();
            // Menü-Knopf wird im OnGUI per Klick ausgewertet (zuverlässiger als die Zeiger-Abfrage)
            if (bWeapons.Pressed) weaponMenu = !weaponMenu;

            // Rechtsklick ohne Ziehen = Waffenauswahl auf/zu (Ziehen mit Rechts = Kamera schwenken)
            if (InputBridge.HasMouse)
            {
                bool rmb = InputBridge.MouseHeld(1);
                Vector2 mp = InputBridge.MousePos;
                if (rmb && !rmbWasHeld) { rmbStart = mp; rmbDrag = false; }
                if (rmb && (mp - rmbStart).sqrMagnitude > 64f) rmbDrag = true;
                if (!rmb && rmbWasHeld && !rmbDrag && IsMyTurn() && w.Phase == Phase.Turn && !w.HasFired && !paused)
                    weaponMenu = !weaponMenu;
                rmbWasHeld = rmb;
            }

            bool my = IsMyTurn();
            bool act = my && !paused && w.Countdown <= 0f;
            var a = w.Active;
            int move = 0, aim = 0, weap = -1, rotate = 0;
            wheelUsed = false;
            bool targetChanged = false;
            bool fire = false, jump = false, hasAbs = false;
            float absAim = 0f;
            sbyte absF = 1;

            if (act)
            {
                bool targetMode = (w.Weapon == WeaponId.ScrapRain || w.Weapon == WeaponId.Teleport) && w.Phase == Phase.Turn && !w.HasFired;
                if (!targetMode && (InputBridge.Held(K.Left) || bLeft.Held)) move -= 1;
                if (!targetMode && (InputBridge.Held(K.Right) || bRight.Held)) move += 1;
                bool building = w.Weapon == WeaponId.Girder && w.Phase == Phase.Turn && !w.HasFired;
                bool craning = (w.Weapon == WeaponId.ScrapRain || w.Weapon == WeaponId.Teleport) && w.Phase == Phase.Turn && !w.HasFired;
                if (craning)
                {
                    // Kran: WASD/Pfeile/Touch-Tasten verschieben das Ziel, Leertaste wechselt die Richtung
                    if (!localHasTarget && a != null)
                    {
                        localTarget = view.BotRenderPos(w.ActiveBot) + new Vector2(a.Facing * (w.Weapon == WeaponId.Teleport ? 120f : 200f), w.Weapon == WeaponId.Teleport ? 40f : 0f);
                        localHasTarget = true;
                    }
                    Vector2 d = Vector2.zero;
                    if (InputBridge.Held(K.Left) || bLeft.Held) d.x -= 1f;
                    if (InputBridge.Held(K.Right) || bRight.Held) d.x += 1f;
                    if (InputBridge.Held(K.Up) || bUp.Held) d.y += 1f;
                    if (InputBridge.Held(K.Down) || bDown.Held) d.y -= 1f;
                    if (stickActive) d += stickVec;
                    if (d != Vector2.zero)
                    {
                        localTarget += d * 420f * dt;
                        rig.Follow(Defs.ToWorld(localTarget));
                        rig.ReleaseManual();
                    }
                    localTarget = new Vector2(Mathf.Clamp(localTarget.x, 20f, Defs.MapW - 20f), Mathf.Clamp(localTarget.y, 0f, Defs.MapH));
                    targetChanged = true;
                    foreach (var tp in taps) localTarget = rig.ScreenToWorld(tp) * Defs.PPU;
                    if (w.Weapon == WeaponId.ScrapRain && (InputBridge.Down(K.Jump) || bJump.Pressed)) rotate = 1;
                }
                else if (building)
                {
                    // Bei Stahlträgern drehen hoch/runter den Träger statt zu zielen
                    if (InputBridge.Down(K.Up) || bUp.Pressed) rotate = 1;
                    if (stickActive && localHasTarget)
                    {
                        localTarget += stickVec * 260f * dt;
                        targetChanged = true;
                    }
                    if (InputBridge.Down(K.Down) || bDown.Pressed) rotate = -1;
                    if (!localHasTarget && a != null)
                    {
                        localTarget = view.BotRenderPos(w.ActiveBot) + new Vector2(a.Facing * 60f, 24f);
                        localHasTarget = true;
                        targetChanged = true;
                    }
                    foreach (var tp in taps)
                    {
                        localTarget = rig.ScreenToWorld(tp) * Defs.PPU;
                        targetChanged = true;
                    }
                }
                else
                {
                    if (InputBridge.Held(K.Up) || bUp.Held) aim += 1;
                    if (InputBridge.Held(K.Down) || bDown.Held) aim -= 1;
                    // Ziel-Stick: Richtung ziehen = genau dorthin zielen
                    if (stickActive && w.Phase == Phase.Turn && stickVec.sqrMagnitude > 0.04f)
                    {
                        if (Mathf.Abs(stickVec.x) > 0.06f) stickFacing = (sbyte)(stickVec.x >= 0f ? 1 : -1);
                        absF = stickFacing;
                        absAim = Mathf.Clamp(Mathf.Atan2(stickVec.y, Mathf.Abs(stickVec.x)) * Mathf.Rad2Deg, Defs.AimMin, Defs.AimMax);
                        hasAbs = true;
                    }
                    else if (a != null) stickFacing = a.Facing;
                }
                fire = InputBridge.Held(K.Fire) || bFire.Held;
                jump = !craning && (InputBridge.Down(K.Jump) || bJump.Pressed);
                for (int i = 0; i < barIdx.Count; i++)
                {
                    bool key = i < 10 && InputBridge.Down((K)((int)K.W1 + i));
                    if (key || bWeap[barIdx[i]].Pressed) { weap = barIdx[i]; if (bWeap[barIdx[i]].Pressed) weaponMenu = false; }
                }
                if (InputBridge.Down(K.Next)) weap = CycleWeapon(w, +1);
                if (InputBridge.Down(K.Prev)) weap = CycleWeapon(w, -1);
                // Mausrad: bei offener Waffenauswahl Waffe wechseln, sonst zoomen
                if (weaponMenu && InputBridge.HasMouse && w.Phase == Phase.Turn && !w.HasFired && !w.Charging
                    && !w.JetActive && w.TorchTime <= 0f)
                {
                    float sw = InputBridge.Scroll;
                    wheelAcc += sw;   // Touchpads liefern viele kleine Werte: erst ab einer ganzen Raste wechseln
                    if (wheelAcc >= 0.9f) { weap = CycleWeapon(w, -1); wheelAcc = 0f; }
                    else if (wheelAcc <= -0.9f) { weap = CycleWeapon(w, +1); wheelAcc = 0f; }
                    wheelUsed = Mathf.Abs(sw) > 0.001f;
                }

                if (InputBridge.HasMouse)
                {
                    Vector2 m = InputBridge.MousePos;
                    bool overUi = OverHud(ToV(m));
                    if (InputBridge.MouseDown(0) && !overUi) mouseFiring = true;
                    if (!InputBridge.MouseHeld(0)) mouseFiring = false;
                    if (mouseFiring) fire = true;
                    if ((building || craning) && !overUi && (m - lastMouse).sqrMagnitude > 4f)
                    {
                        localTarget = rig.ScreenToWorld(m) * Defs.PPU;
                        localHasTarget = true;
                        targetChanged = true;
                    }
                    else if ((m - lastMouse).sqrMagnitude > 4f && !overUi && a != null && w.Phase == Phase.Turn)
                    {
                        Vector2 wp = rig.ScreenToWorld(m) * Defs.PPU;
                        Vector2 d = wp - view.BotRenderPos(w.ActiveBot);
                        if (d.sqrMagnitude > 64f)
                        {
                            absF = (sbyte)(d.x >= 0f ? 1 : -1);
                            absAim = Mathf.Clamp(Mathf.Atan2(d.y, Mathf.Abs(d.x)) * Mathf.Rad2Deg, Defs.AimMin, Defs.AimMax);
                            hasAbs = true;
                        }
                    }
                }
                // Feuern ohne gewählte Waffe: Waffenauswahl öffnen statt zu schießen
                if (fire && !prevFireHeld && !Defs.IsWeapon(w.Weapon) && w.Phase == Phase.Turn && !w.HasFired && !w.JetActive)
                    weaponMenu = true;
                prevFireHeld = fire;
                if (move != 0 || fire) rig.ReleaseManual();
            }
            else mouseFiring = false;
            lastMouse = InputBridge.MousePos;

            if (server != null) SendIntent(my, move, aim, fire, jump, weap, hasAbs, absAim, absF, targetChanged);
            else
            {
                if (my && weap >= 0)
                {
                    byte wb = (byte)weap;
                    sync.SelectWeapon(w, weap, Time.unscaledTime);
                    net.SendToServer(MsgIO.Build(MsgType.CmdWeapon, wr => wr.Write(wb)));
                }
                sync.Frame(w, Terrain, Time.unscaledTime, dt, my, act, new PlayerInput
                {
                    Move = move, AimDir = aim, Fire = fire, Jump = jump,
                    HasAbs = hasAbs, AbsAim = absAim, AbsFacing = absF,
                    HasTarget = localHasTarget, Target = localTarget
                });
                w.SnapAge = Mathf.Max(0f, Time.unscaledTime - sync.LastSnapAt);
            }
            if (my && rotate != 0)
            {
                sbyte rd = (sbyte)rotate;
                net.SendToServer(MsgIO.Build(MsgType.CmdRotate, wr => wr.Write(rd)));
            }
            CameraControls();
            UpdateGhost();

            // Säureblasen
            bubbleT -= dt;
            if (bubbleT <= 0f)
            {
                bubbleT = 0.12f;
                float ax = rig.Pos.x + Random.Range(-rig.HalfW, rig.HalfW);
                fx.Bubble(new Vector2(ax, w.AcidLevel / Defs.PPU + Random.Range(-0.3f, 0.15f)));
            }
        }

        int CycleWeapon(WorldState w, int dir)
        {
            var t = w.ActiveTeam;
            // in Anzeigereihenfolge der Waffenleiste blättern
            int m = barIdx.Count;
            if (m == 0) return (int)w.Weapon;
            int pos = barIdx.IndexOf((int)w.Weapon);
            if (pos < 0) pos = dir > 0 ? -1 : m;
            for (int k = 1; k <= m; k++)
            {
                int i = barIdx[((pos + dir * k) % m + m) % m];
                if (t == null || Defs.HasAmmo(t, i)) return i;
            }
            return (int)w.Weapon;
        }

        void UpdateGhost()
        {
            var w = World;
            var a = w.Active;
            bool craneShow = a != null && a.Alive && w.Phase == Phase.Turn && !w.HasFired && w.Weapon == WeaponId.ScrapRain;
            if (craneShow)
            {
                Vector2 cp = IsMyTurn() ? localTarget : w.Target;
                view.SetCraneMarker(IsMyTurn() ? localHasTarget : w.HasTarget, cp, w.RainDir);
            }
            else view.SetCraneMarker(false, Vector2.zero, 1);
            bool tpShow = a != null && a.Alive && w.Phase == Phase.Turn && !w.HasFired && w.Weapon == WeaponId.Teleport;
            if (tpShow && (IsMyTurn() ? localHasTarget : w.HasTarget))
            {
                Vector2 tp = IsMyTurn() ? localTarget : w.Target;
                tp = new Vector2(Mathf.Round(tp.x), Mathf.Round(tp.y));
                view.SetTeleportGhost(true, tp, Defs.TeleportFits(Terrain, w.AcidLevel, tp));
            }
            else view.SetTeleportGhost(false, Vector2.zero, false);
            bool show = a != null && a.Alive && w.Phase == Phase.Turn && !w.HasFired && w.Weapon == WeaponId.Girder;
            if (!show) { view.SetGhost(false, Vector2.zero, 0, false); if (!IsMyTurn()) localHasTarget = false; return; }
            Vector2 pos;
            if (IsMyTurn()) { if (!localHasTarget) { view.SetGhost(false, Vector2.zero, 0, false); return; } pos = localTarget; }
            else { if (!w.HasTarget) { view.SetGhost(false, Vector2.zero, 0, false); return; } pos = w.Target; }
            pos = new Vector2(Mathf.Round(pos.x), Mathf.Round(pos.y));
            view.SetGhost(true, pos, w.BuildAngle, w.GirderFits(pos, w.BuildAngle, a.Pos));
        }

        bool pHasAbs;
        List<int> displayOrder;

        class BarRow { public int Group, First, Count; public bool ShowLabel; public Rect LabelRect; }
        readonly List<BarRow> barRows = new List<BarRow>();
        bool prevFireHeld;
        float pAbs;
        sbyte pAbsF;

        void SendIntent(bool my, int move, int aim, bool fire, bool jump, int weap, bool hasAbs, float absAim, sbyte absF, bool targetChanged)
        {
            if (!my)
            {
                sMove = 0; sAim = 0; sFire = false;
                return;
            }
            // Maus-Zielen höchstens 30x pro Sekunde senden (immer den neuesten Wert), Tasten sofort
            if (hasAbs) { pHasAbs = true; pAbs = absAim; pAbsF = absF; }
            bool urgent = move != sMove || aim != sAim || fire != sFire || targetChanged;
            bool due = Time.time - lastSend > (pHasAbs ? 1f / 30f : 0.1f);
            if (urgent || due)
            {
                sbyte mv = (sbyte)move, am = (sbyte)aim;
                bool fi = fire, ha = pHasAbs;
                float ab = pAbs;
                sbyte af = pAbsF;
                pHasAbs = false;
                bool ht = localHasTarget;
                Vector2 tg = localTarget;
                net.SendToServer(MsgIO.Build(MsgType.Input, wr =>
                {
                    wr.Write(mv);
                    wr.Write(am);
                    wr.Write(fi);
                    wr.Write(ha);
                    wr.Write(ab);
                    wr.Write(af);
                    wr.Write(ht);
                    wr.WriteV2(tg);
                }), true);
                sMove = mv; sAim = am; sFire = fire;
                lastSend = Time.time;
            }
            if (jump) net.SendToServer(MsgIO.Build(MsgType.CmdJump, null));
            if (weap >= 0)
            {
                byte wb = (byte)weap;
                net.SendToServer(MsgIO.Build(MsgType.CmdWeapon, wr => wr.Write(wb)));
            }
        }

        void CameraControls()
        {
            // Touch: 1 Finger ziehen = schwenken, 2 Finger = zoomen
            freePtrs.Clear();
            foreach (var p in ptrs)
            {
                bool onUi;
                if (p.Id != -1 && (!ptrUi.TryGetValue(p.Id, out onUi) || !onUi)) freePtrs.Add(p);
            }

            if (freePtrs.Count == 1)
            {
                Vector2 prev;
                var p = freePtrs[0];
                if (!p.Began && ptrPrev.TryGetValue(p.Id, out prev))
                    rig.Pan(-(p.Screen - prev) * rig.WorldPerPixel);
                pinchPrev = 0f;
            }
            else if (freePtrs.Count >= 2)
            {
                var p0 = freePtrs[0];
                var p1 = freePtrs[1];
                float d = Vector2.Distance(p0.Screen, p1.Screen);
                if (pinchPrev > 1f) rig.ZoomTo(rig.Size * pinchPrev / Mathf.Max(d, 1f));
                pinchPrev = d;
                Vector2 a0, a1;
                if (ptrPrev.TryGetValue(p0.Id, out a0) && ptrPrev.TryGetValue(p1.Id, out a1))
                {
                    Vector2 mid = (p0.Screen + p1.Screen) * 0.5f, midPrev = (a0 + a1) * 0.5f;
                    rig.Pan(-(mid - midPrev) * rig.WorldPerPixel);
                }
            }
            else pinchPrev = 0f;

            ptrPrev.Clear();
            foreach (var p in ptrs) ptrPrev[p.Id] = p.Screen;

            // Maus: Rad = Zoom, rechte/mittlere Taste ziehen = schwenken
            if (InputBridge.HasMouse)
            {
                float s = InputBridge.Scroll;
                if (Mathf.Abs(s) > 0.001f && !wheelUsed && !paused) rig.Zoom(Mathf.Pow(0.86f, s));
                if (InputBridge.Held(K.ZoomIn)) rig.Zoom(1f - Time.deltaTime * 1.5f);
                if (InputBridge.Held(K.ZoomOut)) rig.Zoom(1f + Time.deltaTime * 1.5f);
                Vector2 m = InputBridge.MousePos;
                if (InputBridge.MouseHeld(1) || InputBridge.MouseHeld(2))
                    rig.Pan(-(m - lastPanMouse) * rig.WorldPerPixel);
                lastPanMouse = m;
            }
        }

        void CameraFollow()
        {
            var w = World;
            rig.OverrideSize = 0f;
            if (w.DeathFocus >= 0 && w.DeathFocus < w.Bots.Count)
            {
                // Figur, die gleich explodiert: heranzoomen (eine nach der anderen)
                rig.ReleaseManual();
                if (w.Bots[w.DeathFocus].Alive)
                {
                    deathCamPos = Defs.ToWorld(view.BotRenderPos(w.DeathFocus));
                    rig.Follow(deathCamPos + new Vector3(0f, 1f, 0f));
                    rig.OverrideSize = 7.5f;
                }
                else
                {
                    rig.Follow(deathCamPos);   // gerade explodiert: Explosion ansehen
                    rig.OverrideSize = 9f;
                }
                deathCamUntil = Time.time + 1.0f;
                return;
            }
            if (Time.time < deathCamUntil)
            {
                // nach der Explosion kurz dranbleiben
                rig.Follow(deathCamPos);
                rig.OverrideSize = 9f;
                return;
            }
            if (w.AcidRising)
            {
                // Säure steigt: ganze Karte zeigen
                rig.ReleaseManual();
                float mw = Defs.MapW / Defs.PPU, mh = Defs.MapH / Defs.PPU;
                float aspect = Mathf.Max(0.5f, rig.Cam.aspect);
                rig.Follow(new Vector2(mw * 0.5f, mh * 0.5f + 2f));
                rig.OverrideSize = Mathf.Max(mh * 0.5f + 5f, mw * 0.5f / aspect + 2f);
                return;
            }
            if (w.Phase == Phase.Turn && w.Countdown > 0f && w.ActiveBot >= 0)
            {
                // 3-2-1: kurz die neue Kiste zeigen (falls eine fällt), sonst auf die Figur zoomen
                rig.ReleaseManual();
                if (Time.time < focusUntil) rig.Follow(focusPos);
                else
                {
                    rig.Follow(Defs.ToWorld(view.BotRenderPos(w.ActiveBot)) + new Vector3(0f, 1f, 0f));
                    rig.OverrideSize = 8.5f;
                }
                return;
            }
            Vector2? f = view.ProjFollow;
            if (f.HasValue)
            {
                // Projektil im Flug: folgen und etwas rauszoomen
                rig.Follow(Defs.ToWorld(f.Value));
                rig.AutoMin = 19f;
                return;
            }
            if (Time.time < focusUntil)
            {
                // Nach einer Explosion länger draufbleiben
                rig.Follow(focusPos);
                rig.AutoMin = 18f;
                return;
            }
            if (IsMyTurn() && localHasTarget && w.Phase == Phase.Turn && !w.HasFired && (w.Weapon == WeaponId.ScrapRain || w.Weapon == WeaponId.Teleport))
            {
                rig.Follow(Defs.ToWorld(localTarget));
                rig.AutoMin = 16f;
                return;
            }
            rig.AutoMin = 0f;
            if (w.Phase == Phase.Settle) return; // Kamera bleibt, wo die Action war
            if (w.Active != null && w.Active.Alive && w.Phase != Phase.GameOver)
                rig.Follow(Defs.ToWorld(view.BotRenderPos(w.ActiveBot)));
        }
    }

    /// <summary>Punkte-Abrechnung eines Matches (vom Host geschickt).</summary>
    public class MatchResult
    {
        public class Row
        {
            public byte ColorIdx;
            public string Name;
            public int Damage, Kills, SelfDamage, TeamKills, Survivors, Crates, Total, LobbyTotal, LobbyWins;
            public bool Win;
            public Color Color => Defs.TeamColors[ColorIdx % Defs.TeamColors.Length];
        }
        public class Title
        {
            public string Name, Desc, Team;
            public byte ColorIdx;
        }

        public readonly System.Collections.Generic.List<Row> Rows = new System.Collections.Generic.List<Row>();
        public readonly System.Collections.Generic.List<Title> Titles = new System.Collections.Generic.List<Title>();

        public static MatchResult Read(BinaryReader r)
        {
            var m = new MatchResult();
            int n = r.ReadByte();
            for (int i = 0; i < n; i++)
            {
                var row = new Row
                {
                    ColorIdx = r.ReadByte(),
                    Name = r.ReadString(),
                    Damage = r.ReadInt16(),
                    Kills = r.ReadInt16(),
                    SelfDamage = r.ReadInt16(),
                    TeamKills = r.ReadInt16(),
                    Survivors = r.ReadInt16(),
                    Crates = r.ReadInt16(),
                    Win = r.ReadBoolean(),
                    Total = r.ReadInt32(),
                    LobbyTotal = r.ReadInt32(),
                    LobbyWins = r.ReadInt16(),
                };
                m.Rows.Add(row);
            }
            int tn = r.ReadByte();
            for (int i = 0; i < tn; i++)
                m.Titles.Add(new Title { Name = r.ReadString(), Desc = r.ReadString(), Team = r.ReadString(), ColorIdx = r.ReadByte() });
            m.Rows.Sort((a, b) => b.Total.CompareTo(a.Total));
            return m;
        }
    }
}
