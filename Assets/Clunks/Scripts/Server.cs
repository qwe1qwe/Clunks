using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Clunks
{
    /// <summary>
    /// Läuft nur auf dem Host: Lobby-Verwaltung und die autoritative Simulation
    /// (Bot-Physik, Projektile, Explosionen, Werkzeuge, Rundenablauf).
    /// </summary>
    public class Server
    {
        readonly Game game;
        readonly Net net;

        public readonly List<TeamState> LobbyTeams = new List<TeamState>();
        public readonly Dictionary<ulong, string> Players = new Dictionary<ulong, string>();
        public readonly HashSet<ulong> Ready = new HashSet<ulong>();   // Netzwerk-Spieler, die „Bereit“ gedrückt haben (Host zählt immer als bereit)

        public readonly HashSet<ulong> Spectators = new HashSet<ulong>();   // schauen nur zu, haben kein Team

        public string SpectatorNames()
        {
            var l = new List<string>();
            foreach (var id in Spectators) if (Players.TryGetValue(id, out var n)) l.Add(n);
            return string.Join(", ", l);
        }

        /// <summary>Alle verbundenen Mitspieler (außer Host und Zuschauern) sind bereit.</summary>
        public bool AllReady
        {
            get
            {
                foreach (var id in Players.Keys) if (id != net.LocalId && !Ready.Contains(id) && !Spectators.Contains(id)) return false;
                return true;
            }
        }
        /// <summary>Aktuelles Regelwerk der Lobby (per JSON bearbeitbar).</summary>
        public ModConfig Cfg = ModConfig.Default();

        int FirstAllowedGear(int from)
        {
            int n = Defs.Gears.Length;
            for (int k = 0; k < n; k++)
            {
                int g = (from + k) % n;
                if (Cfg.GearAllowed(g)) return g;
            }
            return 0;
        }

        public WorldState World { get; private set; }
        public ScrapTerrain Terrain { get; private set; }
        public bool InMatch => World != null;

        System.Random rng = new System.Random();
        float simAcc, snapAcc, settleT, settleWait, simTime;
        int nextProj = 1;
        int lastTeamIdx = -1;
        int roundTurnsLeft;
        bool roseThisRound;
        float acidF, acidTarget, acidRate;

        // Eingaben des aktiven Spielers
        int inMove, inAim;
        bool inFire, fireDown, fireUp, absPending;
        float absAim;
        sbyte absFacing = 1;

        // Bewegung / Werkzeuge
        float lastJumpAt = -10f;
        bool canFlip;
        float jetT;
        Vector2 torchDir;
        float torchAcc, torchStuck;
        float reelT, reelStuck;
        readonly List<BotState> torchHit = new List<BotState>();

        const float R = Defs.BotRadius;

        public Server(Game game, Net net, string hostName)
        {
            this.game = game;
            this.net = net;
            Players[net.LocalId] = hostName;
            AddTeam(net.LocalId, hostName);
        }

        // =====================================================================
        // Lobby
        // =====================================================================

        public bool AddTeam(ulong owner, string name)
        {
            if (LobbyTeams.Count >= Defs.MaxTeams) return false;
            byte id = 0;
            while (LobbyTeams.Exists(t => t.Id == id)) id++;
            byte color = 0;
            while (LobbyTeams.Exists(t => t.ColorIdx == color)) color++;
            var nt = new TeamState
            {
                Id = id,
                Owner = owner,
                Name = MsgIO.Clean(name),
                ColorIdx = color,
                Gear = (GearId)FirstAllowedGear(LobbyTeams.Count % Defs.Gears.Length)
            };
            nt.AddMember(owner, MsgIO.Clean(name));
            LobbyTeams.Add(nt);
            return true;
        }

        /// <summary>Entfernt einen Netzwerk-Spieler aus allen Lobby-Teams; leere Teams verschwinden.</summary>
        void LeaveLobbyTeams(ulong id)
        {
            foreach (var t in LobbyTeams)
            {
                for (int i = t.MemberIds.Count - 1; i >= 0; i--)
                    if (t.MemberIds[i] == id) { t.MemberIds.RemoveAt(i); t.MemberNames.RemoveAt(i); }
                if (t.Owner == id && t.MemberIds.Count > 0) t.Owner = t.MemberIds[0];
            }
            LobbyTeams.RemoveAll(t => t.MemberIds.Count == 0);
        }

        // Regelwerk (mit eigener Karte schnell mehrere 100 KB) nur schicken, wenn es sich geändert hat
        int cfgRev = 1;
        readonly Dictionary<ulong, int> cfgSent = new Dictionary<ulong, int>();

        public void BroadcastLobby()
        {
            byte[] with = null, without = null;
            foreach (var id in Players.Keys)
            {
                if (id == net.LocalId) continue;
                bool known = cfgSent.TryGetValue(id, out int rev) && rev == cfgRev;
                if (known) net.SendToClient(id, without ?? (without = BuildLobby(false)));
                else { cfgSent[id] = cfgRev; net.SendToClient(id, with ?? (with = BuildLobby(true))); }
            }
        }

        byte[] BuildLobby(bool withCfg)
        {
            return MsgIO.Build(MsgType.Lobby, w =>
            {
                w.Write(InMatch);
                w.Write(withCfg);
                if (withCfg) w.Write(Cfg.ToJson(false));
                w.Write((byte)LobbyTeams.Count);
                foreach (var t in LobbyTeams)
                {
                    w.Write(t.Id);
                    w.Write(t.Owner);
                    w.Write(t.Name);
                    w.Write(t.ColorIdx);
                    w.Write((byte)t.Gear);
                    t.WriteMembers(w);
                    t.WriteLook(w);
                    w.Write(t.LobbyPoints);
                    w.Write((short)t.LobbyWins);
                }
                w.Write(net.LocalId);
                w.Write((byte)Ready.Count);
                foreach (var id in Ready) w.Write(id);
                w.Write((byte)Mathf.Min(255, Spectators.Count));
                int sn = 0;
                foreach (var id in Spectators)
                {
                    if (sn++ >= 255) break;
                    w.Write(id);
                    w.Write(Players.TryGetValue(id, out var n) ? n : "?");
                }
            });
        }

        public void OnClientConnected(ulong id)
        {
            // Warten auf "Hello" mit dem Namen
        }

        public void OnClientDisconnected(ulong id)
        {
            Players.Remove(id);
            Ready.Remove(id);
            Spectators.Remove(id);
            links.Remove(id);
            cfgSent.Remove(id);
            jumpSeen.Remove(id);
            LeaveLobbyTeams(id);
            if (World != null)
            {
                foreach (var t in World.Teams)
                {
                    if (!t.HasMember(id)) continue;
                    // Team spielt weiter, solange noch ein Mitspieler verbunden ist
                    bool anyLeft = false;
                    foreach (var m in t.MemberIds) if (m != id && net.IsConnected(m)) { anyLeft = true; break; }
                    if (anyLeft)
                    {
                        var act = World.ActiveTeam;
                        if (act != null && act.Id == t.Id && t.CurrentId == id && World.Phase != Phase.GameOver) EnterSettle();
                        continue;
                    }
                    t.Connected = false;
                    foreach (var b in World.Bots)
                        if (b.Team == t.Id && b.Alive) { b.Alive = false; b.Hp = 0; }
                    var at = World.ActiveTeam;
                    if (at != null && at.Id == t.Id && World.Phase != Phase.GameOver) EnterSettle();
                }
            }
            BroadcastLobby();
        }

        public void Handle(ulong sender, byte[] data)
        {
            try
            {
                using (var ms = new MemoryStream(data))
                using (var r = new BinaryReader(ms))
                {
                    var type = (MsgType)r.ReadByte();
                    bool fromHost = sender == net.LocalId;
                    switch (type)
                    {
                        case MsgType.Hello:
                        {
                            string name = MsgIO.Clean(r.ReadString());
                            bool watch = r.BaseStream.Position < r.BaseStream.Length && r.ReadBoolean();
                            Players[sender] = name;
                            cfgSent.Remove(sender);
                            if (watch) Spectators.Add(sender);
                            else if (!LobbyTeams.Exists(t => t.HasMember(sender)) && !AddTeam(sender, name)) Spectators.Add(sender);   // Lobby voll
                            BroadcastLobby();
                            if (InMatch) net.SendToClient(sender, MsgIO.Build(MsgType.MatchStart, World.WriteStart));
                            break;
                        }
                        case MsgType.SetGear:
                        {
                            byte id = r.ReadByte();
                            byte gear = r.ReadByte();
                            var t = LobbyTeams.Find(x => x.Id == id);
                            if (t != null && t.HasMember(sender) && gear < Defs.Gears.Length && Cfg.GearAllowed(gear))
                            {
                                t.Gear = (GearId)gear;
                                BroadcastLobby();
                            }
                            break;
                        }
                        case MsgType.AddLocalTeam:
                        {
                            string name = r.ReadString();
                            if (fromHost && !InMatch && AddTeam(sender, name)) { Spectators.Remove(sender); BroadcastLobby(); }
                            break;
                        }
                        case MsgType.JoinTeam:
                        {
                            byte id = r.ReadByte();
                            if (InMatch || fromHost) break;      // Host-Gerät nutzt AddLocalMember
                            string name = Players.TryGetValue(sender, out var pn) ? pn : "Spieler";
                            var target = LobbyTeams.Find(x => x.Id == id);
                            if (id != 255 && (target == null || target.HasMember(sender))) break;
                            LeaveLobbyTeams(sender);
                            Spectators.Remove(sender);
                            if (id == 255 || !LobbyTeams.Contains(target)) AddTeam(sender, name);
                            else target.AddMember(sender, name);
                            BroadcastLobby();
                            break;
                        }
                        case MsgType.SetLook:
                        {
                            byte id = r.ReadByte();
                            var look = r.ReadBytes(5);
                            var t = LobbyTeams.Find(x => x.Id == id);
                            if (t != null && !InMatch && (fromHost || t.HasMember(sender)) && look.Length == 5)
                            {
                                for (int i = 0; i < 5; i++) t.Look[i] = (byte)Mathf.Clamp(look[i], 0, Defs.LookCount(i) - 1);
                                BroadcastLobby();
                            }
                            break;
                        }
                        case MsgType.AddLocalMember:
                        {
                            byte id = r.ReadByte();
                            string name = MsgIO.Clean(r.ReadString());
                            var t = LobbyTeams.Find(x => x.Id == id);
                            if (fromHost && !InMatch && t != null && name.Length > 0 && t.MemberIds.Count < 16)
                            {
                                t.AddMember(sender, name);
                                Spectators.Remove(sender);
                                BroadcastLobby();
                            }
                            break;
                        }
                        case MsgType.RemoveTeam:
                        {
                            byte id = r.ReadByte();
                            var t = LobbyTeams.Find(x => x.Id == id);
                            if (t != null && !InMatch && (fromHost || t.Owner == sender))
                            {
                                LobbyTeams.Remove(t);
                                // wer jetzt kein Team mehr hat, schaut zu (sonst würde „Bereit“ ewig auf ihn warten)
                                foreach (var m in t.MemberIds)
                                    if (Players.ContainsKey(m) && !LobbyTeams.Exists(x => x.HasMember(m))) { Spectators.Add(m); Ready.Remove(m); }
                                BroadcastLobby();
                            }
                            break;
                        }
                        case MsgType.SetConfig:
                        {
                            string json = r.ReadString();
                            if (fromHost && !InMatch)
                            {
                                try { Cfg = ModConfig.FromJson(json); cfgRev++; }
                                catch (Exception e) { Debug.LogWarning("Mod-JSON ungültig: " + e.Message); break; }
                                foreach (var t in LobbyTeams)
                                    if (!Cfg.GearAllowed((int)t.Gear)) t.Gear = (GearId)FirstAllowedGear((int)t.Gear);
                                BroadcastLobby();
                            }
                            break;
                        }
                        case MsgType.RequestStart:
                            if (fromHost && !InMatch && AllReady) StartMatch();
                            break;
                        case MsgType.RenameMember:
                        {
                            byte tid = r.ReadByte();
                            int mi = r.ReadByte();
                            string nn = MsgIO.Clean(r.ReadString());
                            if (InMatch) break;
                            var rt = LobbyTeams.Find(x => x.Id == tid);
                            if (rt == null || mi >= rt.MemberIds.Count) break;
                            ulong mid = rt.MemberIds[mi];
                            if (mid != sender && !fromHost) break;   // nur eigene Namen (Host: auch seine lokalen Spieler)
                            string old = rt.MemberNames[mi];
                            if (old == nn) break;
                            rt.MemberNames[mi] = nn;
                            if (rt.Name == old) rt.Name = nn;          // Team hieß wie der Spieler → mit umbenennen
                            if (mid == sender && Players.ContainsKey(sender) && Players[sender] == old) Players[sender] = nn;
                            BroadcastLobby();
                            break;
                        }
                        case MsgType.Spectate:
                        {
                            bool watch = r.ReadBoolean();
                            if (InMatch) break;
                            if (watch)
                            {
                                LeaveLobbyTeams(sender);
                                Ready.Remove(sender);
                                Spectators.Add(sender);
                            }
                            else if (Spectators.Contains(sender)
                                     && AddTeam(sender, Players.TryGetValue(sender, out var sn) ? sn : "Spieler"))
                                Spectators.Remove(sender);
                            BroadcastLobby();
                            break;
                        }
                        case MsgType.SnapAck:
                            OnAck(sender, r.ReadUInt16());
                            break;
                        case MsgType.Control:
                        {
                            var c = ControlMsg.Read(r);
                            if (IsActiveOwner(sender)) ApplyControl(sender, c);
                            break;
                        }
                        case MsgType.CmdFire:
                        {
                            var c = ControlMsg.Read(r);
                            byte wpn = r.ReadByte();
                            float power = r.ReadSingle();
                            if (IsActiveOwner(sender)) RemoteFire(sender, c, wpn, power);
                            break;
                        }
                        case MsgType.SetReady:
                        {
                            bool rd = r.ReadBoolean();
                            if (!InMatch && !fromHost)
                            {
                                if (rd) Ready.Add(sender); else Ready.Remove(sender);
                                BroadcastLobby();
                            }
                            break;
                        }
                        case MsgType.RequestLobby:
                            if (fromHost && InMatch) EndMatch();
                            break;
                        case MsgType.Input:
                        {
                            sbyte mv = r.ReadSByte();
                            sbyte aim = r.ReadSByte();
                            bool fire = r.ReadBoolean();
                            bool hasAbs = r.ReadBoolean();
                            float abs = r.ReadSingle();
                            sbyte fac = r.ReadSByte();
                            bool hasTarget = r.ReadBoolean();
                            Vector2 target = r.ReadV2();
                            if (IsActiveOwner(sender))
                            {
                                ApplyInput(mv, aim, fire, hasAbs, abs, fac);
                                if (hasTarget) { World.HasTarget = true; World.Target = target; }
                            }
                            break;
                        }
                        case MsgType.CmdJump:
                            if (IsActiveOwner(sender)) Jump();
                            break;
                        case MsgType.CmdWeapon:
                        {
                            byte wpn = r.ReadByte();
                            if (IsActiveOwner(sender)) SelectWeapon(wpn);
                            break;
                        }
                        case MsgType.CmdRotate:
                        {
                            sbyte dir = r.ReadSByte();
                            if (IsActiveOwner(sender))
                            {
                                if (World.Weapon == WeaponId.ScrapRain) World.RainDir = (sbyte)-World.RainDir;
                                else World.BuildAngle = (byte)(((World.BuildAngle + (dir >= 0 ? 1 : -1)) % 12 + 12) % 12);
                            }
                            break;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Server.Handle: " + e.Message);
            }
        }

        bool IsActiveOwner(ulong sender)
        {
            if (World == null) return false;
            var t = World.ActiveTeam;
            return t != null && t.CurrentId == sender;
        }

        void ApplyInput(sbyte mv, sbyte aim, bool fire, bool hasAbs, float abs, sbyte fac)
        {
            inMove = Mathf.Clamp(mv, -1, 1);
            inAim = Mathf.Clamp(aim, -1, 1);
            if (fire && !inFire) fireDown = true;
            if (!fire && inFire) fireUp = true;
            inFire = fire;
            if (hasAbs)
            {
                absPending = true;
                absAim = Mathf.Clamp(abs, Defs.AimMin, Defs.AimMax);
                absFacing = fac >= 0 ? (sbyte)1 : (sbyte)-1;
            }
        }

        // ---------------- Steuerung durch Mitspieler (Zielen und Aufladen rechnet ihr Gerät) ----------------

        readonly Dictionary<ulong, byte> jumpSeen = new Dictionary<ulong, byte>();
        ulong ctlOwner = ulong.MaxValue;
        ushort ctlSeq;
        float ctlAt;

        /// <summary>Der aktive Spieler sitzt an einem anderen Gerät.</summary>
        bool RemoteTurn
        {
            get { var t = World != null ? World.ActiveTeam : null; return t != null && t.CurrentId != net.LocalId; }
        }

        void ApplyControl(ulong sender, ControlMsg c)
        {
            var w = World;
            if (sender == ctlOwner && (short)(c.Seq - ctlSeq) <= 0) return;   // veraltet
            ctlOwner = sender;
            ctlSeq = c.Seq;
            ctlAt = Time.unscaledTime;
            ApplyInput(c.Move, 0, c.Fire, c.HasAim, c.Aim, c.Facing);
            if (c.HasTarget) { w.HasTarget = true; w.Target = c.Target; }
            bool charging = c.Charge > 0f && w.Phase == Phase.Turn && !w.HasFired && w.Countdown <= 0f && !w.JetActive && w.TorchTime <= 0f && !w.ReelActive;
            w.Charging = charging;
            w.Charge = charging ? c.Charge : 0f;
            // Sprünge kommen als laufende Nummer – so geht keiner verloren und keiner zählt doppelt
            bool known = jumpSeen.TryGetValue(sender, out byte seen);
            jumpSeen[sender] = c.Jumps;
            int diff = known ? (byte)(c.Jumps - seen) : 0;
            for (int i = 0; i < Mathf.Min(diff, 2); i++) { ApplyFacing(); Jump(); }
        }

        void ApplyFacing()
        {
            var a = World.Active;
            if (a != null && absPending && World.Phase == Phase.Turn && !World.HasFired) a.Facing = absFacing;
        }

        /// <summary>Schuss eines Mitspielers: Winkel und Stärke genau so, wie er sie auf seinem Bildschirm hatte.</summary>
        void RemoteFire(ulong sender, ControlMsg c, byte wpn, float power)
        {
            var w = World;
            ApplyControl(sender, c);
            var a = w.Active;
            fireDown = fireUp = false;
            if (a == null || !a.Alive || a.Sunk || w.Phase != Phase.Turn || w.HasFired || w.Countdown > 0f
                || w.JetActive || w.TorchTime > 0f || w.ReelActive || GuidedActive()) return;
            var team = w.Team(a.Team);
            if ((int)w.Weapon != wpn) SelectWeapon(wpn);
            if ((int)w.Weapon != wpn || !Defs.IsWeapon(w.Weapon) || !Defs.HasAmmo(team, wpn)) return;
            if (c.HasAim) { a.Aim = Mathf.Clamp(c.Aim, Defs.AimMin, Defs.AimMax); a.Facing = c.Facing; absPending = false; }
            var def = Defs.Def(wpn);
            Fire(a, team, def, def.Charged && !float.IsNaN(power) ? Mathf.Clamp(power, 0.08f, 1f) : 1f);
        }

        // ---------------- Zustandspakete: pro Mitspieler gedrosselt, wenn seine Leitung nicht nachkommt ----------------

        class Link
        {
            public readonly Queue<KeyValuePair<ushort, float>> Pending = new Queue<KeyValuePair<ushort, float>>();
            public float RttMin = 0.5f, LastSent = -10f;
        }
        readonly Dictionary<ulong, Link> links = new Dictionary<ulong, Link>();
        ushort snapSeq;
        int snapRr;
        byte[] lastTeams;
        const int SnapBudget = 960;   // passt samt Kopfdaten sicher in ein Netzwerkpaket

        void OnAck(ulong sender, ushort seq)
        {
            if (!links.TryGetValue(sender, out var l)) return;
            while (l.Pending.Count > 0 && (short)(seq - l.Pending.Peek().Key) >= 0)
            {
                var p = l.Pending.Dequeue();
                if (p.Key != seq) continue;
                float rtt = Time.unscaledTime - p.Value;
                l.RttMin = Mathf.Min(rtt, l.RttMin + 0.002f);   // darf langsam wieder steigen
            }
        }

        void SendSnapshots()
        {
            var w = World;
            float now = Time.unscaledTime;
            var teams = MsgIO.Build(MsgType.TeamInfo, w.WriteTeams);
            if (!Same(teams, lastTeams)) { lastTeams = teams; net.BroadcastToRemote(teams); }

            byte[] data = null;
            foreach (var id in Players.Keys)
            {
                if (id == net.LocalId) continue;
                if (!links.TryGetValue(id, out var l)) links[id] = l = new Link();
                // Alte Pakete noch unbestätigt = Stau. Dann nur noch 5x pro Sekunde senden, bis die Leitung frei ist.
                bool jam = l.Pending.Count > 0 && now - l.Pending.Peek().Value > l.RttMin + 0.2f;
                if (jam && now - l.LastSent < 0.2f) continue;
                if (data == null) data = BuildSnapshot(now);
                l.LastSent = now;
                l.Pending.Enqueue(new KeyValuePair<ushort, float>(snapSeq, now));
                if (l.Pending.Count > 90) l.Pending.Dequeue();
                net.SendToClient(id, data, true);
            }
        }

        static bool Same(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        byte[] BuildSnapshot(float now)
        {
            var w = World;
            w.CanFlip = canFlip;
            w.SinceJump = simTime - lastJumpAt;
            snapSeq++;
            var t = w.ActiveTeam;
            bool ack = t != null && t.CurrentId == ctlOwner;
            return MsgIO.Build(MsgType.Snapshot, wr =>
            {
                wr.Write(snapSeq);
                wr.Write(now);
                wr.Write(ack);
                wr.Write(ctlSeq);
                wr.Write((ushort)Mathf.Clamp(Mathf.RoundToInt((now - ctlAt) * 1000f), 0, 65535));
                w.WriteSnapshot(wr, now, ref snapRr, SnapBudget);
            });
        }

        void ResetInput()
        {
            inMove = 0; inAim = 0;
            inFire = fireDown = fireUp = absPending = false;
            canFlip = false;
        }

        // =====================================================================
        // Match-Start / Ende
        // =====================================================================

        void StartMatch()
        {
            if (LobbyTeams.Count < 2) return;
            Ready.Clear();   // nach dem Spiel muss jeder wieder „Bereit“ drücken
            int seed = Environment.TickCount & 0x7fffffff;
            rng = new System.Random(seed ^ 0x5bd1e995);

            var cfg = Cfg.Clone();
            Defs.Apply(cfg);
            int styleIdx = ModConfig.StyleIndex(cfg.map.style);
            int style = styleIdx <= 0 ? rng.Next(1, Defs.MapStyles.Length) : styleIdx;
            int themeIdx = Themes.NameIndex(cfg.map.theme);
            int theme = themeIdx <= 0 ? rng.Next(0, Themes.All.Length) : themeIdx - 1;
            var cmap = CustomMap.Decode(cfg.map.customData);
            if (cmap != null && cmap.Theme >= 0 && themeIdx <= 0) theme = Mathf.Clamp(cmap.Theme, 0, Themes.All.Length - 1);
            var w = new WorldState { Seed = seed, TurnTime = cfg.turnTime, SuddenDeathTurn = cfg.suddenDeathRound, MapStyle = (byte)style, MapTheme = (byte)theme, Cfg = cfg };
            w.AcidLevel = Defs.AcidStart;
            w.WeaponEnabled = new bool[Defs.WeaponCount];
            for (int i = 0; i < w.WeaponEnabled.Length; i++)
                w.WeaponEnabled[i] = Defs.StartAmmo(i) != 0 || Defs.InCrates(i);   // gibt es in diesem Match (Start oder Kiste)
            foreach (var lt in LobbyTeams)
            {
                var t = new TeamState
                {
                    Id = lt.Id,
                    Owner = lt.Owner,
                    Name = lt.Name,
                    ColorIdx = lt.ColorIdx,
                    Gear = Cfg.GearAllowed((int)lt.Gear) ? lt.Gear : (GearId)FirstAllowedGear((int)lt.Gear),
                    Connected = net.IsConnected(lt.Owner),
                    Ammo = new int[Defs.WeaponCount]
                };
                System.Array.Copy(lt.Look, t.Look, 5);
                t.MemberIds.AddRange(lt.MemberIds);
                t.MemberNames.AddRange(lt.MemberNames);
                foreach (var m in t.MemberIds) if (net.IsConnected(m)) { t.Connected = true; break; }
                for (int i = 0; i < t.Ammo.Length; i++) t.Ammo[i] = Defs.StartAmmo((WeaponId)i, t.Gear, null);
                w.Teams.Add(t);
            }

            var terrain = new ScrapTerrain(Defs.MapW, Defs.MapH);
            if (cmap != null) terrain.LoadCustom(cmap);
            else terrain.Generate(seed, style, cfg.map);

            var used = new List<Vector2>();
            // Startpunkte der eigenen Karte (gemischt); reichen sie nicht, wird zufällig gesucht
            var spawnPts = new List<Vector2>();
            if (cmap != null)
            {
                foreach (var sp in cmap.Spawns) spawnPts.Add(LiftFree(terrain, new Vector2(sp.x, sp.y + R)));
                for (int k = spawnPts.Count - 1; k > 0; k--) { int j = rng.Next(k + 1); var tmp = spawnPts[k]; spawnPts[k] = spawnPts[j]; spawnPts[j] = tmp; }
            }
            int nameOffset = rng.Next(Defs.BotNames.Length);
            byte botId = 0;
            for (int round = 0; round < cfg.figuresPerTeam; round++)
            {
                foreach (var t in w.Teams)
                {
                    Vector2 pos;
                    if (spawnPts.Count > 0) { pos = spawnPts[0]; spawnPts.RemoveAt(0); used.Add(pos); }
                    else pos = FindSpawn(terrain, used);
                    w.Bots.Add(new BotState
                    {
                        Id = botId,
                        Team = t.Id,
                        Name = Defs.BotNames[(nameOffset + botId) % Defs.BotNames.Length],
                        MaxHp = Defs.MaxHp(t.Gear),
                        Hp = Defs.MaxHp(t.Gear),
                        Pos = pos,
                        Facing = (sbyte)(pos.x < Defs.MapW / 2f ? 1 : -1),
                        Aim = 20f
                    });
                    botId++;
                }
            }

            World = w;
            Terrain = terrain;
            lastTeamIdx = rng.Next(w.Teams.Count) - 1;
            nextProj = 1;
            stats.Clear();
            foreach (var t in w.Teams) stats[t.Id] = new TeamStats();
            scored = false;
            if (cmap != null)
            {
                foreach (var bp in cmap.Barrels) NewLooseProj(WeaponId.Barrel, LiftFree(terrain, new Vector2(bp.x, bp.y + 7)));
                foreach (var mp in cmap.Mines) NewLooseProj(WeaponId.Mine, LiftFree(terrain, new Vector2(mp.x, mp.y + 3)));
            }
            else SpawnMapBarrels(terrain, used);
            roundTurnsLeft = 0;
            roseThisRound = false;
            ResetInput();
            w.Phase = Phase.Settle;
            settleT = 0f;
            settleWait = 1.0f;

            BroadcastLobby();
            links.Clear();
            lastTeams = null;
            snapRr = 0;
            ctlOwner = ulong.MaxValue;
            net.BroadcastToRemote(MsgIO.Build(MsgType.MatchStart, w.WriteStart));
            game.BeginMatchLocal(w, terrain);
        }

        readonly List<int> floors = new List<int>();

        /// <summary>Punkt so weit anheben, bis dort kein Gelände mehr ist (für Objekte der eigenen Karte).</summary>
        static Vector2 LiftFree(ScrapTerrain t, Vector2 p)
        {
            for (int k = 0; k < 120 && t.CircleHits(p, 4f); k++) p.y += 2f;
            return p;
        }

        Vector2 FindSpawn(ScrapTerrain t, List<Vector2> used)
        {
            for (int tries = 0; tries < 500; tries++)
            {
                int x = rng.Next(140, Defs.MapW - 140);
                t.FloorsAt(x, floors, 26);
                if (floors.Count == 0) continue;
                int y = floors[rng.Next(floors.Count)] + (int)R + 2;
                if (y < Defs.AcidStart + 60 || y > Defs.MapH - 40) continue;
                var p = new Vector2(x, y);
                bool far = true;
                foreach (var u in used) if (Vector2.Distance(u, p) < 110f) { far = false; break; }
                if (!far && tries < 350) continue;
                if (t.CircleHits(p, R)) continue;
                used.Add(p);
                return p;
            }
            var fb = new Vector2(rng.Next(300, Defs.MapW - 300), Defs.MapH - 60);
            used.Add(fb);
            return fb;
        }

        void EndMatch()
        {
            World = null;
            Terrain = null;
            BroadcastLobby();
            game.EndMatchLocal();
        }

        // =====================================================================
        // Simulation
        // =====================================================================

        public void Update(float dt)
        {
            if (World == null) return;
            simAcc += Mathf.Min(dt, 0.1f);
            float step = 1f / Defs.SimHz;
            while (simAcc >= step)
            {
                simAcc -= step;
                Tick(step);
                if (World == null) return;
            }
            snapAcc += dt;
            if (snapAcc >= 1f / Defs.SnapHz)
            {
                snapAcc = 0f;
                SendSnapshots();
            }
        }

        void Tick(float dt)
        {
            var w = World;
            simTime += dt;
            if (w.Phase == Phase.GameOver && !scored) FinishScoring();
            var a = w.Active;
            bool control = a != null && a.Alive && (w.Phase == Phase.Turn || w.Phase == Phase.Retreat);

            // 3-2-1 vor dem Zug: Figur steht still, Zeit läuft noch nicht
            bool counting = w.Phase == Phase.Turn && w.Countdown > 0f;
            if (counting)
            {
                w.Countdown = Mathf.Max(0f, w.Countdown - dt);
                control = false;
            }

            bool guided = GuidedActive();
            if ((w.Phase == Phase.Turn || w.Phase == Phase.Retreat) && !guided && !counting) w.Timer -= dt;

            // Zielen
            if (control && w.Phase == Phase.Turn && !w.HasFired)
            {
                if (absPending)
                {
                    a.Facing = absFacing;
                    a.Aim = absAim;
                    absPending = false;
                }
                a.Aim = Mathf.Clamp(a.Aim + inAim * Defs.AimSpeed * dt, Defs.AimMin, Defs.AimMax);
            }

            // Feuern (nicht während Jetpack/Brenner)
            if (control && w.Phase == Phase.Turn && !w.JetActive && w.TorchTime <= 0f && !w.ReelActive) HandleFire(a, dt);
            else { w.Charging = false; if (!w.HasFired) w.Charge = 0f; }

            // Jetpack
            if (w.JetActive)
            {
                if (control) StepJet(a, dt);
                else EndJet();
            }

            fireDown = fireUp = false;

            // Seilwinde
            if (w.ReelActive && !control) EndReel();

            // Bots
            foreach (var b in w.Bots)
            {
                if (control && b == a && w.TorchTime > 0f) { StepTorch(a, dt); continue; }
                if (control && b == a && w.ReelActive) { StepReel(a, dt); continue; }
                int mv = (control && b == a && !w.Charging && !guided) ? inMove : 0;
                StepBot(b, dt, mv);
            }

            StepProjectiles(dt);

            switch (w.Phase)
            {
                case Phase.Turn:
                    if (a == null || !a.Alive || a.Sunk || w.Timer <= 0f) EnterSettle();
                    break;
                case Phase.Retreat:
                    if (a == null || !a.Alive || a.Sunk || w.Timer <= 0f) EnterSettle();
                    break;
                case Phase.Settle:
                    UpdateSettle(dt);
                    break;
            }
        }

        void EnterSettle()
        {
            var w = World;
            if (w.Phase == Phase.Settle || w.Phase == Phase.GameOver) return;
            w.Phase = Phase.Settle;
            w.Timer = 0f;
            w.Charging = false;
            w.JetActive = false;
            w.ReelActive = false;
            w.Drilling = false;
            if (w.TorchTime > 0f)
            {
                w.TorchTime = 0f;
                var a = w.Active;
                if (a != null) a.Grounded = false;
            }
            w.HasTarget = false;
            settleT = 0f;
            settleWait = 0f;
            ResetInput();
        }

        static bool Lingering(ProjState p) =>
            Defs.IsCrate(p.Kind) ||   // Kisten blockieren den Zugwechsel nie (auch nicht, wenn sie noch schweben)
            p.Kind == Defs.Flame ||   // Flammen brennen einfach weiter, auch in den nächsten Zug hinein
            (p.Kind == WeaponId.Mine || p.Kind == WeaponId.Barrel
             || (Defs.IsCustom((int)p.Kind) && !p.Frag && Defs.Custom((int)p.Kind).behavior == "Mine"))
            && p.Resting && !p.Triggered;

        void UpdateSettle(float dt)
        {
            var w = World;
            settleT += dt;

            // Säure steigt langsam und sichtbar an
            if (w.AcidRising)
            {
                acidF = Mathf.MoveTowards(acidF, acidTarget, acidRate * dt);
                w.AcidLevel = Mathf.RoundToInt(acidF);
                if (acidF >= acidTarget - 0.01f)
                {
                    w.AcidRising = false;
                    settleT = 0f;
                    settleWait = 0.9f;
                }
                return;
            }

            if (settleWait > 0f) { settleWait -= dt; return; }

            bool busy = false;
            foreach (var p in w.Projs)
                if (!Lingering(p)) { busy = true; break; }
            if (!busy)
                foreach (var b in w.Bots)
                    if (b.Alive && !b.Sunk && !b.Grounded) { busy = true; break; }

            if (busy && settleT < 7f) return;
            if (settleT < 1.2f) return; // Zeit, um die Explosion zu sehen

            // Zerstörte Figuren explodieren nacheinander – jede erst, wenn die Kamera bei ihr ist
            // (Kettenreaktionen möglich!)
            foreach (var b in w.Bots)
            {
                if (b.Alive && (b.Hp <= 0f || b.Sunk))
                {
                    if (w.DeathFocus != b.Id)
                    {
                        w.DeathFocus = b.Id;   // Kamera fährt hin und zoomt heran
                        settleWait = 1.2f;
                        return;
                    }
                    CountDeath(b);
                    b.Alive = false;
                    b.Hp = 0f;
                    b.Sunk = false;
                    bool revenge = w.Team(b.Team).Gear == GearId.Vengeance;
                    Explode(b.Pos, revenge ? 36 : 22, revenge ? 40f : 20f, revenge ? (byte)3 : (byte)2);
                    settleWait = 1.4f;         // Explosion ansehen, dann die nächste Figur
                    return;
                }
            }
            w.DeathFocus = -1;

            if (CheckWin()) return;

            // Ende einer Runde: im Sudden Death steigt jetzt die Säure – vor dem nächsten Spieler
            if (roundTurnsLeft <= 0 && !roseThisRound && w.SuddenDeathTurn > 0 && w.Round >= w.SuddenDeathTurn && Defs.AcidRisePerTurn > 0)
            {
                roseThisRound = true;
                acidF = w.AcidLevel;
                acidTarget = w.AcidLevel + Defs.AcidRisePerTurn;
                w.AcidTarget = (int)acidTarget;
                // gut sichtbar in der Gesamtansicht steigen; Ertrunkene explodieren danach einzeln
                acidRate = Mathf.Max(6f, Defs.AcidRisePerTurn / 2.8f);
                w.AcidRising = true;
                return;
            }
            StartNextTurn();
        }

        bool CheckWin()
        {
            var w = World;
            int aliveTeams = 0;
            int last = -1;
            foreach (var t in w.Teams)
            {
                bool any = false;
                foreach (var b in w.Bots) if (b.Team == t.Id && b.Alive) { any = true; break; }
                if (any) { aliveTeams++; last = t.Id; }
            }
            if (aliveTeams > 1) return false;
            w.Phase = Phase.GameOver;
            w.Winner = aliveTeams == 1 ? last : -1;
            w.ActiveBot = -1;
            return true;
        }

        void StartNextTurn()
        {
            var w = World;
            int n = w.Teams.Count;
            BotState next = null;
            TeamState nextTeam = null;
            for (int k = 1; k <= n && next == null; k++)
            {
                int idx = ((lastTeamIdx + k) % n + n) % n;
                var t = w.Teams[idx];
                if (!t.Connected) continue;
                var teamBots = w.Bots.FindAll(b => b.Team == t.Id && b.Alive);
                if (teamBots.Count == 0) continue;
                int start = teamBots.FindIndex(b => b.Id == t.LastBot);
                next = teamBots[(start + 1) % teamBots.Count];
                nextTeam = t;
                lastTeamIdx = idx;
            }
            if (next == null)
            {
                CheckWin();
                if (w.Phase != Phase.GameOver) { w.Phase = Phase.GameOver; w.Winner = -1; }
                return;
            }

            // nächster Mitspieler im Team ist dran (getrennte überspringen)
            int mc = nextTeam.MemberIds.Count;
            if (mc > 0)
            {
                for (int k = 0; k < mc; k++)
                {
                    int idx = (nextTeam.MemberTurns + k) % mc;
                    if (net.IsConnected(nextTeam.MemberIds[idx]))
                    {
                        nextTeam.CurMember = (byte)idx;
                        nextTeam.MemberTurns = idx + 1;
                        nextTeam.NextMember = (byte)((idx + 1) % mc);
                        break;
                    }
                }
            }

            w.TurnNumber++;
            MaybeSpawnCrate();
            if (roundTurnsLeft <= 0)
            {
                // neue Runde: jedes noch lebende Team kommt einmal dran
                w.Round++;
                roundTurnsLeft = 0;
                foreach (var t in w.Teams)
                    if (t.Connected && w.Bots.Exists(b => b.Team == t.Id && b.Alive)) roundTurnsLeft++;
            }
            roundTurnsLeft--;
            roseThisRound = false;

            nextTeam.LastBot = next.Id;
            w.ActiveBot = next.Id;
            w.Phase = Phase.Turn;
            w.Timer = w.TurnTime;
            w.Countdown = Defs.TurnCountdown;
            w.HasFired = false;
            w.Charging = false;
            w.Charge = 0f;
            w.JetActive = false;
            w.TorchTime = 0f;
            w.Drilling = false;
            w.ReelActive = false;
            w.HasTarget = false;
            w.BuildAngle = 0;

            // Selbstreparatur: alle Figuren des Teams heilen zu Beginn seines Zugs etwas
            if (nextTeam.Gear == GearId.SelfRepair)
                foreach (var b in w.Bots)
                {
                    if (b.Team != nextTeam.Id || !b.Alive || b.Sunk || b.Hp <= 0f) continue;
                    float before = b.Hp;
                    b.Hp = Mathf.Min(b.MaxHp, b.Hp + 8f);
                    int healed = Mathf.RoundToInt(b.Hp - before);
                    if (healed > 0) EmitDamage(b, -healed);
                }
            w.Wind = Mathf.Round(((float)rng.NextDouble() * 2f - 1f) * 10f) / 10f * Defs.Cfg.wind;
            w.Weapon = Defs.NoWeapon;     // jeder Zug startet ohne Waffe in der Hand
            w.RainDir = 1;
            ResetInput();
        }

        // ---------------- Aktionen ----------------

        void Jump()
        {
            var w = World;
            var a = w.Active;
            if (a == null || !a.Alive || w.Charging || w.TorchTime > 0f || w.Countdown > 0f) return;
            if (w.Phase != Phase.Turn && w.Phase != Phase.Retreat) return;
            if (w.JetActive) { EndJet(); return; }
            if (w.ReelActive) { EndReel(); return; }
            BotPhysics.Jump(a, w.Team(a.Team).Gear, simTime, ref canFlip, ref lastJumpAt);
        }

        void SelectWeapon(byte id)
        {
            var w = World;
            if (w.Phase != Phase.Turn || w.HasFired || w.Charging || w.JetActive || w.TorchTime > 0f || w.ReelActive) return;
            if (id >= Defs.WeaponCount) return;
            var t = w.ActiveTeam;
            if (t == null) return;
            if (!Defs.HasAmmo(t, id)) return;
            w.Weapon = (WeaponId)id;
        }

        void HandleFire(BotState a, float dt)
        {
            var w = World;
            if (w.HasFired) return;
            var def = Defs.Def((int)w.Weapon);
            var team = w.Team(a.Team);
            if (!Defs.IsWeapon(w.Weapon)) return;   // keine Waffe gewählt: Feuer macht nichts
            if (!Defs.HasAmmo(team, (int)w.Weapon)) { w.Weapon = Defs.NoWeapon; return; }
            if (RemoteTurn) return;   // Mitspieler schicken den fertigen Schuss (RemoteFire)

            if (def.Charged)
            {
                if (fireDown && !w.Charging) { w.Charging = true; w.Charge = 0f; }
                if (w.Charging)
                {
                    w.Charge += dt / Defs.ChargeTime;
                    if (w.Charge >= 1f || fireUp || !inFire)
                        Fire(a, team, def, Mathf.Clamp(w.Charge, 0.08f, 1f));
                }
            }
            else if (fireDown)
            {
                Fire(a, team, def, 1f);
            }
        }

        void Fire(BotState a, TeamState team, WeaponDef def, float power)
        {
            var w = World;
            w.Charging = false;

            Vector2 dir = Defs.AimDir(a.Facing, a.Aim);
            Vector2 muzzle = a.Pos + dir * (R + 5f);
            bool custom = Defs.IsCustom((int)def.Id);
            var wm = custom ? null : Defs.Cfg.W(def.Id);
            float sp = custom ? 0f : Mathf.Lerp(wm.speed * 0.25f, wm.speed, power);

            if (custom)
            {
                FireCustom(a, (int)def.Id, dir, muzzle, power);
            }
            else switch (def.Id)
            {
                case WeaponId.Rivet:
                    Spawn(WeaponId.Rivet, muzzle, dir * sp, a, 0f);
                    break;
                case WeaponId.Grenade:
                    Spawn(WeaponId.Grenade, muzzle, dir * sp, a, wm.fuse);
                    break;
                case WeaponId.MagnetBomb:
                    Spawn(WeaponId.MagnetBomb, muzzle, dir * sp, a, 0f);
                    break;
                case WeaponId.Mine:
                    Spawn(WeaponId.Mine, muzzle, dir * sp, a, 0f);
                    break;
                case WeaponId.Barrel:
                    Spawn(WeaponId.Barrel, muzzle, dir * sp, a, 0f);
                    break;
                case WeaponId.Shotgun:
                    for (int i = -2; i <= 2; i++)
                    {
                        float ang = a.Aim + i * 4f + (float)(rng.NextDouble() - 0.5) * 2f;
                        FireRay(muzzle, Defs.AimDir(a.Facing, ang), a);
                    }
                    break;
                case WeaponId.Tesla:
                    Zap(a);
                    break;
                case WeaponId.Hammer:
                    Whack(a);
                    break;
                case WeaponId.ScrapRain:
                {
                    if (!w.HasTarget) return;
                    // Bomben fliegen schräg von links oder rechts ein und treffen (ohne Wind) genau das Ziel
                    Vector2 tgt = new Vector2(Mathf.Clamp(w.Target.x, 20f, Defs.MapW - 20f), Mathf.Clamp(w.Target.y, 0f, Defs.MapH));
                    float vx = w.RainDir * wm.speed, vy0 = -80f;
                    for (int i = 0; i < 5; i++)
                    {
                        float y0 = Defs.MapH + 60f + i * 40f;
                        float dy = y0 - tgt.y;
                        float t = (vy0 + Mathf.Sqrt(vy0 * vy0 + 2f * Defs.Gravity * dy)) / Defs.Gravity;
                        float x0 = tgt.x + (i - 2) * 30f - vx * t;
                        Spawn(WeaponId.ScrapRain, new Vector2(x0, y0), new Vector2(vx, vy0), a, 0f);
                    }
                    break;
                }
                case WeaponId.Repair:
                {
                    float before = a.Hp;
                    a.Hp = Mathf.Min(a.MaxHp, a.Hp + wm.damage);
                    int healed = Mathf.RoundToInt(a.Hp - before);
                    if (healed > 0) EmitDamage(a, -healed);
                    break;
                }
                case WeaponId.Girder:
                {
                    if (!w.HasTarget) return;
                    Vector2 c = new Vector2(Mathf.Round(w.Target.x), Mathf.Round(w.Target.y));
                    if (!w.GirderFits(c, w.BuildAngle, a.Pos)) return; // ungültig: nichts verbrauchen
                    BuildGirder((int)c.x, (int)c.y, w.BuildAngle);
                    break;
                }
                case WeaponId.Jetpack:
                    w.JetActive = true;
                    w.JetFuel = Defs.JetFuelFor(team.Gear);
                    jetT = 0f;
                    break;
                case WeaponId.Grapple:
                {
                    // Haken fliegt geradeaus bis zum ersten Gelände (Reichweite = radius)
                    Vector2 start = a.Pos + dir * (R + 2f);
                    Vector2 p = start;
                    bool hit = false;
                    for (float d = 0f; d < wm.radius; d += 2f)
                    {
                        p = start + dir * d;
                        if (Terrain.SolidAt(p)) { hit = true; break; }
                    }
                    EmitTracer(start, p);
                    if (!hit) return;                       // ins Leere: nichts verbraucht
                    w.ReelActive = true;
                    w.ReelAnchor = p;
                    reelT = 0f;
                    reelStuck = 0f;
                    a.Grounded = false;
                    a.Pos.y += 1f;
                    break;
                }
                case WeaponId.Drill:
                    torchDir = new Vector2(0f, -1f);
                    w.Drilling = true;
                    w.TorchTime = Defs.DrillTime;
                    torchAcc = 5f;
                    torchStuck = 0f;
                    torchHit.Clear();
                    a.Vel = Vector2.zero;
                    break;
                case WeaponId.Teleport:
                {
                    if (!w.HasTarget) return;
                    Vector2 tp = new Vector2(Mathf.Round(w.Target.x), Mathf.Round(w.Target.y));
                    if (!Defs.TeleportFits(Terrain, w.AcidLevel, tp)) return; // kein Platz: nichts verbraucht
                    Vector2 from = a.Pos;
                    Emit(MsgIO.Build(MsgType.EvZap, wr =>
                    {
                        wr.Write((byte)2);
                        wr.WriteV2(from);
                        wr.WriteV2(tp);
                    }));
                    a.Pos = tp;
                    a.Vel = Vector2.zero;
                    a.Grounded = false;
                    w.HasTarget = false;
                    break;
                }
                case WeaponId.Bouncer:
                    Spawn(WeaponId.Bouncer, muzzle, dir * sp, a, wm.fuse);
                    break;
                case WeaponId.Vortex:
                    Spawn(WeaponId.Vortex, muzzle, dir * sp, a, wm.fuse);
                    break;
                case WeaponId.Swapper:
                    SwapRay(a, dir, muzzle);
                    break;
                case WeaponId.Quake:
                    QuakeAll(a);
                    break;
                case WeaponId.SelfDestruct:
                    SelfDestruct(a);
                    break;
                case WeaponId.Walker:
                {
                    var wp = Spawn(WeaponId.Walker, a.Pos + new Vector2(a.Facing * (R + 5f), 2f), new Vector2(a.Facing * wm.speed, 60f), a, wm.fuse);
                    wp.Dir = a.Facing >= 0 ? (sbyte)1 : (sbyte)-1;
                    break;
                }
                case WeaponId.Blower:
                    Blow(a, dir, wm);
                    break;
                case WeaponId.Torch:
                    torchDir = Defs.AimDir(a.Facing, Mathf.Clamp(a.Aim, -60f, 60f));
                    w.Drilling = false;
                    w.TorchTime = Defs.TorchTime;
                    torchAcc = 5f;
                    torchStuck = 0f;
                    torchHit.Clear();
                    a.Vel = Vector2.zero;
                    break;
            }

            if (def.Limited) team.Ammo[(int)def.Id]--;
            team.LastWeapon = def.Id;
            w.Charge = 0f;

            if (def.EndsTurn)
            {
                w.HasFired = true;
                w.Phase = Phase.Retreat;
                w.Timer = Defs.Retreat(team.Gear);
            }
            else if (!Defs.HasAmmo(team, (int)def.Id) && (def.Id == WeaponId.Girder || def.Id == WeaponId.Teleport || def.Id == WeaponId.Barrel))
            {
                w.Weapon = Defs.NoWeapon;
            }
        }

        ProjState Spawn(WeaponId kind, Vector2 pos, Vector2 vel, BotState owner, float fuse)
        {
            var ps = new ProjState
            {
                Id = nextProj++,
                Kind = kind,
                Pos = pos,
                Vel = vel,
                Fuse = fuse,
                Team = owner.Team,
                OwnerBot = owner.Id
            };
            World.Projs.Add(ps);
            return ps;
        }

        // ---------------- Eigene Waffen (Mod-Werkstatt) ----------------

        void FireCustom(BotState a, int idx, Vector2 dir, Vector2 muzzle, float power)
        {
            var c = Defs.Custom(idx);
            int n = Mathf.Max(1, c.count);
            for (int k = 0; k < n; k++)
            {
                float off = (k - (n - 1) * 0.5f) * c.spread;
                Vector2 d = n > 1 ? Rotate(dir, off + (float)(rng.NextDouble() - 0.5) * c.spread * 0.3f) : dir;
                if (c.behavior == "Strahl") { FireBeam(a, idx, c, d, muzzle); continue; }
                float sp = Mathf.Lerp(c.speed * 0.25f, c.speed, power);
                float fuse = (c.behavior == "Granate" || c.behavior == "Mine") ? c.fuse : 0f;
                var pr = Spawn((WeaponId)idx, muzzle, d * sp, a, fuse);
                pr.DrillLeft = c.drill;
            }
        }

        /// <summary>Sofortiger Strahl bis zum ersten Treffer (mit „drill“ schneidet er erst einen Tunnel).</summary>
        void FireBeam(BotState a, int idx, CustomWeapon c, Vector2 dir, Vector2 muzzle)
        {
            Vector2 p = muzzle;
            bool hit = false;
            float drillLeft = c.drill, acc = 0f;
            int tunnel = Mathf.Max(6, c.radius / 2);
            for (float d = 0f; d < c.speed && !hit; d += 2f)
            {
                p = muzzle + dir * d;
                foreach (var b in World.Bots)
                    if (b.Alive && b != a && (b.Pos - p).sqrMagnitude < (R + 1.5f) * (R + 1.5f)) { hit = true; break; }
                if (hit) break;
                if (Terrain.SolidAt(p))
                {
                    if (drillLeft <= 0f) { hit = true; break; }
                    drillLeft -= 2f;
                    acc += 2f;
                    if (acc >= tunnel * 0.7f) { acc = 0f; Explode(p, tunnel, 0f, 5); }
                    if (drillLeft <= 0f) { hit = true; break; }
                }
            }
            EmitTracer(muzzle, p);
            if (hit) CustomImpact(idx, c, p, a, false);
        }

        // Explosions-Zusätze für den Baukasten (werden nur während CustomImpact gesetzt)
        float expKnock = 1f;
        bool expNoCarve;

        /// <summary>Einschlag einer Baukasten-Waffe mit allen Zusatz-Effekten.</summary>
        void CustomImpact(int idx, CustomWeapon c, Vector2 pos, BotState owner, bool frag)
        {
            expKnock = c.knock;
            expNoCarve = !c.carve;
            try
            {
                if (frag)
                {
                    Explode(pos, Mathf.Max(8, c.radius / 2), c.heal ? 0f : c.clusterDamage, c.carve ? (byte)1 : (byte)6);
                    return;
                }
                if (c.heal)
                {
                    HealArea(pos, Mathf.Max(6, c.radius), c.damage);
                }
                else if (c.damage > 0f || (c.carve && c.radius > 0))
                {
                    byte style = !c.carve ? (byte)6 : c.radius >= 34 ? (byte)3 : c.radius < 12 ? (byte)1 : (byte)0;
                    Explode(pos, c.radius, c.damage, style);
                }
                if (c.quake) QuakeArea(pos, Mathf.Max(160f, c.radius * 5f));
                if (c.girder) BuildGirder(Mathf.RoundToInt(pos.x), Mathf.RoundToInt(pos.y + 4f), 0);
                if (c.teleport && owner != null && owner.Alive) TeleportTo(owner, pos);
                if (c.clusters > 0) SpawnFrags(idx, pos, owner ?? World.Bots[0], c.clusters);
                if (c.fire > 0) SpawnFlames(pos, c.fire, owner);
            }
            finally
            {
                expKnock = 1f;
                expNoCarve = false;
            }
        }

        void HealArea(Vector2 pos, int r, float amount)
        {
            int total = 0;
            foreach (var b in World.Bots)
            {
                if (!b.Alive || b.Sunk || b.Hp <= 0f) continue;
                float d = Vector2.Distance(b.Pos, pos);
                float reach = r + R + 4f;
                if (d >= reach) continue;
                float before = b.Hp;
                b.Hp = Mathf.Min(b.MaxHp, b.Hp + amount * (0.6f + 0.4f * (1f - d / reach)));
                int healed = Mathf.RoundToInt(b.Hp - before);
                if (healed > 0) { EmitDamage(b, -healed); total += healed; }
            }
            Emit(MsgIO.Build(MsgType.EvExplosion, wr =>
            {
                wr.Write(Mathf.RoundToInt(pos.x)); wr.Write(Mathf.RoundToInt(pos.y));
                wr.Write((short)Mathf.Min(r, 40)); wr.Write((byte)7);
            }));
            EmitPickup(pos + new Vector2(0f, 20f), total > 0 ? "Heilung!" : "Niemand geheilt");
        }

        void TeleportTo(BotState b, Vector2 pos)
        {
            for (int up = 4; up <= 80; up += 3)
            {
                Vector2 q = pos + new Vector2(0f, up);
                if (Defs.TeleportFits(Terrain, Mathf.RoundToInt(World.AcidLevel), q))
                {
                    b.Pos = q;
                    b.Vel = Vector2.zero;
                    b.Grounded = false;
                    EmitPickup(q + new Vector2(0f, 22f), "Gebeamt!");
                    return;
                }
            }
            EmitPickup(pos + new Vector2(0f, 16f), "Kein Platz zum Beamen!");
        }

        void QuakeArea(Vector2 pos, float range)
        {
            foreach (var b in World.Bots)
            {
                if (!b.Alive || b.Sunk) continue;
                float d = Vector2.Distance(b.Pos, pos);
                if (d > range) continue;
                float f = 1f - d / range * 0.6f;
                b.Vel += new Vector2((float)(rng.NextDouble() * 2.0 - 1.0) * 150f, 220f + (float)rng.NextDouble() * 120f) * f * Defs.KnockMul(World.Team(b.Team).Gear);
                b.Grounded = false;
                b.Pos.y += 1f;
            }
            Emit(MsgIO.Build(MsgType.EvQuake, null));
        }

        // ---------------- Feuer ----------------

        /// <summary>Flammen verteilen sich vom Einschlag aus und kriechen dann als „Feuerschlangen“ über den Boden.</summary>
        void SpawnFlames(Vector2 pos, int n, BotState owner)
        {
            int existing = 0;
            foreach (var o in World.Projs) if (o.Kind == Defs.Flame) existing++;
            n = Mathf.Min(n, 80 - existing);   // Obergrenze, damit es nicht ausufert
            for (int k = 0; k < n; k++)
            {
                float a = Mathf.Lerp(25f, 155f, n == 1 ? 0.5f : k / (n - 1f)) + (float)(rng.NextDouble() - 0.5) * 20f;
                float sp = 90f + (float)rng.NextDouble() * 130f;
                var v = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * sp;
                var f = NewLooseProj(Defs.Flame, pos + Vector2.up * 3f);
                f.Vel = v;
                f.Fuse = 3.5f + (float)rng.NextDouble() * 2.5f;
                f.Dir = v.x >= 0f ? (sbyte)1 : (sbyte)-1;
                f.DrillAcc = (float)rng.NextDouble() * 0.4f;
                if (owner != null) { f.OwnerBot = owner.Id; f.Team = owner.Team; }
            }
        }

        /// <summary>Eine Flamme: fällt, kriecht am Boden entlang, brennt das Gelände leicht weg, versengt Figuren und zündet Fässer/Minen.</summary>
        void StepFlame(ProjState p, float dt)
        {
            var w = World;
            p.Fuse -= dt;
            if (p.Fuse <= 0f || p.Pos.y < w.AcidLevel || p.Pos.y < -50f) { p.Remove = true; return; }

            bool grounded = p.Vel.y <= 0f && Terrain.SolidAt(p.Pos + new Vector2(0f, -2f));
            if (!grounded)
            {
                p.Resting = false;
                MoveBounce(p, dt, 0.1f, Defs.Gravity * 0.8f, w.Wind * 20f);
                if (p.Resting) p.Vel = Vector2.zero;
            }
            else
            {
                const float crawl = 24f;
                float nx = p.Pos.x + p.Dir * crawl * dt;
                int climb = -1;
                for (int up = 0; up <= 4; up++)
                    if (!Terrain.SolidAt(new Vector2(nx, p.Pos.y + up))) { climb = up; break; }
                if (climb >= 0)
                {
                    p.Pos = new Vector2(nx, p.Pos.y + climb);
                    for (int k = 0; k < 6 && !Terrain.SolidAt(p.Pos + new Vector2(0f, -2f)); k++) p.Pos.y -= 1f;
                    p.Vel = new Vector2(p.Dir * crawl, 0f);
                }
                else { p.Dir = (sbyte)-p.Dir; p.Vel = Vector2.zero; }
            }

            // Gelände ganz leicht wegbrennen
            p.DrillAcc += dt;
            if (p.DrillAcc >= 0.45f)
            {
                p.DrillAcc = 0f;
                if (grounded) Explode(p.Pos + new Vector2(0f, -2f), 3, 0f, 5);
            }

            // Figuren versengen (kleiner Schaden, kleiner Hüpfer)
            p.DrillLeft -= dt;
            if (p.DrillLeft <= 0f)
                foreach (var b in w.Bots)
                {
                    if (!b.Alive || b.Sunk) continue;
                    if ((b.Pos - p.Pos).sqrMagnitude < (R + 3f) * (R + 3f))
                    {
                        Damage(b, 3);
                        b.Vel += new Vector2(p.Dir * 20f, 60f);
                        b.Grounded = false;
                        p.DrillLeft = 0.4f;
                        break;
                    }
                }
            // Fässer und Minen fangen Feuer
            foreach (var o in w.Projs)
            {
                if ((o.Kind != WeaponId.Barrel && o.Kind != WeaponId.Mine) || o.Triggered) continue;
                if ((o.Pos - p.Pos).sqrMagnitude < 9f * 9f) { o.Triggered = true; o.Armed = true; o.Fuse = 0.35f; }
            }
        }

        /// <summary>Zerplatzen im Flug: Splitter fliegen in Flugrichtung weiter.</summary>
        void SplitInAir(ProjState p, CustomWeapon c)
        {
            var owner = World.Bot(p.OwnerBot) ?? World.Bots[0];
            int n = Mathf.Max(1, c.clusters);
            float baseSp = Mathf.Max(120f, p.Vel.magnitude * 0.9f);
            for (int k = 0; k < n; k++)
            {
                float off = n == 1 ? 0f : Mathf.Lerp(-28f, 28f, k / (n - 1f));
                var v = Rotate(p.Vel.sqrMagnitude > 1f ? p.Vel.normalized : Vector2.up, off) * baseSp * (0.85f + 0.3f * (float)rng.NextDouble());
                var f = Spawn(p.Kind, p.Pos, v, owner, 0f);
                f.Frag = true;
            }
            p.Remove = true;
            Emit(MsgIO.Build(MsgType.EvExplosion, wr =>
            {
                wr.Write(Mathf.RoundToInt(p.Pos.x)); wr.Write(Mathf.RoundToInt(p.Pos.y));
                wr.Write((short)8); wr.Write((byte)5);
            }));
        }

        /// <summary>Baukasten „drill“: im Gelände geradeaus weiterbohren. true = jetzt explodieren.</summary>
        bool DrillStep(ProjState p, CustomWeapon c, float dt, out bool handled)
        {
            handled = false;
            if (p.DrillLeft <= 0f) return false;
            Vector2 np = p.Pos + p.Vel * dt;
            if (!Terrain.SolidAt(np) && !Terrain.SolidAt(p.Pos)) return false;
            handled = true;
            foreach (var b in World.Bots)
                if (b.Alive && !b.Sunk && b.Id != p.OwnerBot && (b.Pos - np).sqrMagnitude < (R + 2f) * (R + 2f)) return true;
            float dist = (np - p.Pos).magnitude;
            p.Pos = np;
            p.DrillLeft -= dist;
            p.DrillAcc += dist;
            int tunnel = Mathf.Max(7, c.radius / 3);
            if (p.DrillAcc >= tunnel * 0.7f) { p.DrillAcc = 0f; Explode(p.Pos, tunnel, 0f, 5); }
            return p.DrillLeft <= 0f;
        }

        void SpawnFrags(int idx, Vector2 pos, BotState owner, int count)
        {
            for (int k = 0; k < count; k++)
            {
                float ang = Mathf.Lerp(35f, 145f, count == 1 ? 0.5f : k / (count - 1f)) * Mathf.Deg2Rad;
                float spd = 160f + (float)rng.NextDouble() * 160f;
                var f = Spawn((WeaponId)idx, pos + Vector2.up * 4f, new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * spd, owner, 0f);
                f.Frag = true;
            }
        }

        static Vector2 Rotate(Vector2 v, float deg)
        {
            float r = deg * Mathf.Deg2Rad, cs = Mathf.Cos(r), sn = Mathf.Sin(r);
            return new Vector2(v.x * cs - v.y * sn, v.x * sn + v.y * cs);
        }

        /// <summary>Wird gerade eine Lenkrakete des aktiven Spielers gesteuert?</summary>
        bool GuidedActive()
        {
            var w = World;
            if (w.ActiveBot < 0) return false;
            foreach (var p in w.Projs)
            {
                if (p.Frag || !Defs.IsCustom((int)p.Kind) || p.OwnerBot != w.ActiveBot) continue;
                var c = Defs.Custom((int)p.Kind);
                if (c.behavior == "Rakete" && p.Age < c.fuel) return true;
            }
            return false;
        }

        bool StepCustom(ProjState p, float dt)
        {
            var w = World;
            var c = Defs.Custom((int)p.Kind);
            float g = Defs.Gravity * c.gravity;
            float wind = w.Wind * 120f * c.wind;
            if (p.Frag)
            {
                p.Vel += new Vector2(wind * 0.5f, -Defs.Gravity) * dt;
                return MoveImpact(p, dt);
            }
            if (c.splitTime > 0f && p.Age >= c.splitTime && c.behavior != "Mine")
            {
                SplitInAir(p, c);
                return false;
            }
            if (c.drill > 0f && c.behavior != "Granate" && c.behavior != "Mine")
            {
                bool handled;
                bool boom = DrillStep(p, c, dt, out handled);
                if (handled) return boom;
            }
            switch (c.behavior)
            {
                case "Granate":
                    p.Fuse -= dt;
                    if (p.Fuse <= 0f) return true;
                    if (c.bounce <= 0.01f && p.Resting) return false;   // Klebebombe: bleibt, wo sie ist
                    if (MoveBounce(p, dt, c.bounce, g, wind * 0.5f))
                    {
                        p.Bounces++;
                        if (c.bounce <= 0.01f) { p.Vel = Vector2.zero; p.Resting = true; }
                    }
                    return c.bounces > 0 && p.Bounces >= c.bounces;
                case "Rakete":
                    if (p.Age < c.fuel && p.OwnerBot == w.ActiveBot && (w.Phase == Phase.Turn || w.Phase == Phase.Retreat))
                    {
                        float speed = p.Vel.magnitude;
                        p.Vel = Rotate(p.Vel, -inMove * c.turnRate * dt);
                        p.Vel = p.Vel.normalized * speed;
                        p.Vel += new Vector2(wind * 0.3f, -g * 0.3f) * dt;
                    }
                    else p.Vel += new Vector2(wind, -Mathf.Max(g, Defs.Gravity * 0.6f)) * dt; // Treibstoff leer: fällt
                    return MoveImpact(p, dt);
                case "Zielsuchend":
                {
                    p.Vel += new Vector2(wind * 0.4f, -g * 0.5f) * dt;
                    if (p.Age > 0.3f)
                    {
                        BotState target = null;
                        float best = 300f * 300f;
                        foreach (var b in w.Bots)
                        {
                            if (!b.Alive || b.Team == p.Team) continue;
                            float d = (b.Pos - p.Pos).sqrMagnitude;
                            if (d < best) { best = d; target = b; }
                        }
                        if (target != null)
                        {
                            p.Vel += (target.Pos - p.Pos).normalized * 900f * dt;
                            if (p.Vel.sqrMagnitude > c.speed * c.speed) p.Vel = p.Vel.normalized * c.speed;
                        }
                    }
                    return MoveImpact(p, dt);
                }
                case "Mine":
                    if (p.Resting && !Terrain.SolidAt(p.Pos + new Vector2(0f, -3f))) p.Resting = false;
                    if (!p.Resting)
                    {
                        p.Vel.y -= g * dt;
                        MoveStick(p, dt);
                    }
                    if (!p.Armed && p.Age > 1.5f) p.Armed = true;
                    if (p.Armed && !p.Triggered)
                        foreach (var b in w.Bots)
                            if (b.Alive && (b.Pos - p.Pos).sqrMagnitude < 26f * 26f) { p.Triggered = true; p.Fuse = c.fuse; break; }
                    if (p.Triggered) { p.Fuse -= dt; if (p.Fuse <= 0f) return true; }
                    return false;
                default:
                    p.Vel += new Vector2(wind, -g) * dt;
                    return MoveImpact(p, dt);
            }
        }

        void BuildGirder(int cx, int cy, int ang)
        {
            Terrain.Build(cx, cy, ang);
            World.Carves.Add(new Vector3Int(cx, cy, -(ang + 1)));
            Emit(MsgIO.Build(MsgType.EvBuild, wr =>
            {
                wr.Write(cx);
                wr.Write(cy);
                wr.Write((byte)ang);
            }));
        }

        void FireRay(Vector2 from, Vector2 dir, BotState shooter)
        {
            var w = World;
            Vector2 p = from;
            BotState hit = null;
            ProjState barrel = null;
            bool wall = false;
            var sm = Defs.Cfg.W(WeaponId.Shotgun);
            for (float d = 0f; d < sm.speed; d += 2f)
            {
                p = from + dir * d;
                if (Terrain.SolidAt(p)) { wall = true; break; }
                foreach (var b in w.Bots)
                {
                    if (!b.Alive || b == shooter) continue;
                    if ((b.Pos - p).sqrMagnitude < (R + 1.5f) * (R + 1.5f)) { hit = b; break; }
                }
                if (hit != null) break;
                foreach (var pr in w.Projs)
                    if (pr.Kind == WeaponId.Barrel && (pr.Pos - p).sqrMagnitude < 8f * 8f) { barrel = pr; break; }
                if (barrel != null) break;
            }
            EmitTracer(from, p);
            if (hit != null)
            {
                var t = w.Team(hit.Team);
                hit.Vel += dir * 130f * Defs.KnockMul(t.Gear) + Vector2.up * 40f;
                hit.Grounded = false;
                Damage(hit, Mathf.RoundToInt(sm.damage));
            }
            else if (barrel != null)
            {
                if (!barrel.Triggered) { barrel.Triggered = true; barrel.Fuse = 0.05f; }
            }
            else if (wall)
            {
                Explode(p, sm.radius, 0f, 1);
            }
        }

        void Whack(BotState a)
        {
            var w = World;
            var hm = Defs.Cfg.W(WeaponId.Hammer);
            foreach (var b in w.Bots)
            {
                if (!b.Alive || b == a) continue;
                Vector2 d = b.Pos - a.Pos;
                float fx = d.x * a.Facing;
                if (fx >= -3f && fx <= hm.radius && Mathf.Abs(d.y) <= 18f)
                {
                    var t = w.Team(b.Team);
                    b.Vel = new Vector2(a.Facing * hm.speed, hm.speed * 0.6f) * Defs.KnockMul(t.Gear);
                    b.Grounded = false;
                    b.Pos.y += 1f;
                    Damage(b, Mathf.RoundToInt(hm.damage));
                }
            }
            EmitWhack(a.Pos + new Vector2(a.Facing * 14f, 2f), a.Facing);
        }

        void Zap(BotState a)
        {
            var w = World;
            var hits = new List<BotState>();
            var pts = new List<Vector2> { a.Pos + new Vector2(a.Facing * 6f, 8f) };
            var tm = Defs.Cfg.W(WeaponId.Tesla);
            BotState cur = Nearest(a.Pos, tm.radius, a, hits, true);
            while (cur != null && hits.Count < 4)
            {
                hits.Add(cur);
                pts.Add(cur.Pos);
                cur = Nearest(cur.Pos, tm.radius * 0.53f, a, hits, false);
            }
            if (hits.Count == 0) pts.Add(a.Pos + new Vector2(a.Facing * 60f, -14f));

            Emit(MsgIO.Build(MsgType.EvZap, wr =>
            {
                wr.Write((byte)pts.Count);
                foreach (var p in pts) wr.WriteV2(p);
            }));

            foreach (var b in hits)
            {
                b.Vel += new Vector2(0f, 160f);
                b.Grounded = false;
                b.Pos.y += 1f;
                Damage(b, Mathf.RoundToInt(tm.damage));
            }
        }

        BotState Nearest(Vector2 from, float range, BotState self, List<BotState> exclude, bool enemiesOnly)
        {
            BotState best = null;
            float bestD = range * range;
            foreach (var b in World.Bots)
            {
                if (!b.Alive || b == self || exclude.Contains(b)) continue;
                if (enemiesOnly && b.Team == self.Team) continue;
                float d = (b.Pos - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = b; }
            }
            return best;
        }

        // ---------------- Jetpack & Brenner ----------------

        void StepJet(BotState a, float dt)
        {
            var w = World;
            jetT += dt;
            bool thrust = inFire;
            BotPhysics.Jet(a, dt, thrust, inMove);
            w.JetFuel -= dt * (thrust ? 1f : 0.3f);
            if (w.JetFuel <= 0f) EndJet();
            else if (a.Grounded && jetT > 0.5f && !thrust) EndJet();
        }

        void EndJet()
        {
            var w = World;
            if (!w.JetActive) return;
            w.JetActive = false;
            w.JetFuel = 0f;
            var t = w.ActiveTeam;
            w.Weapon = Defs.NoWeapon;
        }

        // ---------------- Seilwinde ----------------

        void StepReel(BotState a, float dt)
        {
            var w = World;
            reelT += dt;
            float speed = Defs.Cfg.W(WeaponId.Grapple).speed;
            Vector2 to = w.ReelAnchor - a.Pos;
            float dist = to.magnitude;
            if (dist < R + 5f || reelT > 3f) { EndReel(); return; }
            Vector2 dirn = to / dist;
            Vector2 np = a.Pos + dirn * Mathf.Min(dist, speed * dt);
            if (Terrain.CircleHits(np, R * 0.95f))
            {
                // kleine Kanten umgehen: erst etwas anheben
                Vector2 up = np + new Vector2(0f, 3f);
                if (!Terrain.CircleHits(up, R * 0.95f)) { a.Pos = up; reelStuck = 0f; }
                else { reelStuck += dt; if (reelStuck > 0.3f) { EndReel(); return; } }
            }
            else { a.Pos = np; reelStuck = 0f; }
            a.Vel = dirn * speed * 0.55f;   // Schwung beim Loslassen
            a.Grounded = false;
            if (Mathf.Abs(dirn.x) > 0.2f) a.Facing = (sbyte)(dirn.x > 0f ? 1 : -1);
        }

        void EndReel()
        {
            var w = World;
            if (!w.ReelActive) return;
            w.ReelActive = false;
            var a = w.Active;
            if (a != null) { a.Grounded = false; a.Vel *= 0.6f; }
            var t = w.ActiveTeam;
            if (t != null && !Defs.HasAmmo(t, (int)WeaponId.Grapple)) w.Weapon = Defs.NoWeapon;
        }

        // ---------------- Druckluftgebläse ----------------

        void Blow(BotState a, Vector2 dir, WeaponMod wm)
        {
            var w = World;
            Vector2 origin = a.Pos + dir * (R + 2f);
            float range = Mathf.Max(20f, wm.radius);
            Vector2 push = (dir * 0.85f + Vector2.up * 0.38f).normalized;
            foreach (var b in w.Bots)
            {
                if (!b.Alive || b.Sunk || b == a) continue;
                Vector2 d = b.Pos - origin;
                float dist = d.magnitude;
                if (dist > range) continue;
                if (dist > 4f && Vector2.Dot(d / dist, dir) < 0.6f) continue;   // ca. 53° Kegel
                float f = 1f - dist / range * 0.55f;
                b.Vel += push * wm.speed * f * Defs.KnockMul(w.Team(b.Team).Gear);
                b.Grounded = false;
                b.Pos.y += 1f;
                if (wm.damage > 0f) Damage(b, Mathf.RoundToInt(wm.damage));
            }
            foreach (var p in w.Projs)
            {
                Vector2 d = p.Pos - origin;
                float dist = d.magnitude;
                if (dist > range) continue;
                if (dist > 4f && Vector2.Dot(d / dist, dir) < 0.6f) continue;
                float f = 1f - dist / range * 0.55f;
                p.Vel += push * wm.speed * 0.8f * f;
                p.Resting = false;
            }
            sbyte dx = (sbyte)Mathf.RoundToInt(dir.x * 100f), dy = (sbyte)Mathf.RoundToInt(dir.y * 100f);
            short rg = (short)range;
            Emit(MsgIO.Build(MsgType.EvGust, wr =>
            {
                wr.WriteV2(origin);
                wr.Write(dx);
                wr.Write(dy);
                wr.Write(rg);
            }));
        }

        void StepTorch(BotState a, float dt)
        {
            var w = World;
            w.TorchTime -= dt;
            var bm = Defs.Cfg.W(w.Drilling ? WeaponId.Drill : WeaponId.Torch);
            float step = bm.speed * dt;

            torchAcc += step;
            Vector2 head = a.Pos + torchDir * 9f;
            if (torchAcc >= 5f)
            {
                torchAcc = 0f;
                Explode(head, Mathf.Max(9, bm.radius), 0f, 4);
            }
            // Figuren in der Flamme: jede einmal pro Brennvorgang treffen (Schaden + wegschleudern)
            foreach (var b in w.Bots)
            {
                if (!b.Alive || b.Sunk || b == a || torchHit.Contains(b)) continue;
                float reach = R + Mathf.Max(9, bm.radius) + 2f;
                if ((b.Pos - head).sqrMagnitude < reach * reach)
                {
                    torchHit.Add(b);
                    if (w.Drilling) b.Vel += new Vector2(b.Pos.x >= a.Pos.x ? 150f : -150f, 170f);   // Bohrer: zur Seite schleudern
                    else b.Vel += torchDir * 180f + Vector2.up * 110f;
                    b.Grounded = false;
                    b.Pos.y += 1f;
                    Damage(b, Mathf.RoundToInt(bm.damage));
                    EmitWhack(head, a.Facing);
                }
            }

            // Nur vorwärts, solange vor dem Brenner noch Material ist – sonst nicht "in die Luft laufen", sondern fallen
            bool solidAhead = false;
            for (float d = 9f; d <= 33f && !solidAhead; d += 4f)
            {
                Vector2 q = a.Pos + torchDir * d;
                solidAhead = Terrain.SolidAt(q) || Terrain.SolidAt(q + new Vector2(0f, -5f)) || Terrain.SolidAt(q + new Vector2(0f, 5f));
            }
            if (solidAhead)
            {
                a.Vel = Vector2.zero;
                a.Grounded = false;
                Vector2 np = a.Pos + torchDir * step;
                if (!Terrain.CircleHits(np, R * 0.95f)) { a.Pos = np; torchStuck = 0f; }
                else
                {
                    // festgefahren: sofort nochmal an der Spitze schneiden statt aufzugeben
                    float before = torchStuck;
                    torchStuck += dt;
                    if (Mathf.FloorToInt(before * 10f) != Mathf.FloorToInt(torchStuck * 10f) || before == 0f)
                        Explode(a.Pos + torchDir * 7f, Mathf.Max(10, bm.radius + 1), 0f, 4);
                }
            }
            else
            {
                StepBot(a, dt, 0); // Schwerkraft wie normal, Brenner läuft weiter
            }

            if (w.TorchTime <= 0f || torchStuck > 2f || !a.Alive)
            {
                w.TorchTime = 0f;
                w.Drilling = false;
                a.Grounded = false;
                w.Weapon = Defs.NoWeapon;
            }
        }

        // ---------------- Physik ----------------

        /// <summary>Figur einen Schritt weiter: gemeinsame Physik (BotPhysics) plus alles, was nur der Host entscheidet.</summary>
        void StepBot(BotState b, float dt, int move)
        {
            if (!b.Alive) return;
            var w = World;
            if (b.Sunk)
            {
                // Wrack treibt an der Oberfläche, bis es an der Reihe ist zu explodieren
                b.Vel = Vector2.zero;
                b.Grounded = false;
                b.Pos.y = w.AcidLevel - R * 0.3f;
                return;
            }
            var gear = w.Team(b.Team).Gear;
            if (b.Grounded) b.ChuteOpen = false;

            if (!BotPhysics.Unstick(Terrain, b)) CutFree(b);
            float impact = BotPhysics.Step(Terrain, b, gear, dt, move);
            if (impact > 0f) FallDamage(b, gear, impact);

            if (b.Pos.y - R * 0.5f < w.AcidLevel)
            {
                if (gear == GearId.Floaters && !b.FloatUsed)
                {
                    b.FloatUsed = true;
                    b.Pos.y = w.AcidLevel + R;
                    b.Vel = new Vector2(b.Vel.x * 0.3f, 520f);
                    b.Grounded = false;
                    EmitSplash(b.Pos);
                    Damage(b, 25);
                }
                else
                {
                    // nicht sofort weg: treibt in der Säure und explodiert später im Fokus
                    b.Sunk = true;
                    if (b.KilledBy < 0 && w.ActiveTeam != null) b.KilledBy = w.ActiveTeam.Id;
                    b.Hp = 0f;
                    b.Vel = Vector2.zero;
                    b.Pos.y = w.AcidLevel - R * 0.3f;
                    EmitSplash(b.Pos);
                    if (b.Id == w.ActiveBot) EnterSettle();
                }
            }
        }

        /// <summary>Komplett eingeschlossen: Platz freischneiden statt durch Decken zu springen.</summary>
        void CutFree(BotState b)
        {
            int cx = Mathf.RoundToInt(b.Pos.x), cy = Mathf.RoundToInt(b.Pos.y), r = Mathf.CeilToInt(R + 2f);
            Terrain.Carve(cx, cy, r);
            World.Carves.Add(new Vector3Int(cx, cy, r));
            Emit(MsgIO.Build(MsgType.EvExplosion, wr => { wr.Write(cx); wr.Write(cy); wr.Write((short)r); wr.Write((byte)5); }));
        }

        void FallDamage(BotState b, GearId gear, float impact)
        {
            if (Defs.NoFallDamage(gear) || impact <= Defs.FallSafeSpeed) return;
            if (b.Id == World.ActiveBot && World.JetActive) return;
            Damage(b, Mathf.RoundToInt((impact - Defs.FallSafeSpeed) * 0.12f * Defs.Cfg.fallDamage));
        }

        void StepProjectiles(float dt)
        {
            var w = World;
            for (int i = w.Projs.Count - 1; i >= 0; i--)
            {
                if (i >= w.Projs.Count) continue;
                var p = w.Projs[i];
                p.Age += dt;
                bool explode = false;

                switch (p.Kind)
                {
                    case WeaponId.Rivet:
                        p.Vel += new Vector2(w.Wind * 120f, -Defs.Gravity * 0.8f) * dt;
                        explode = MoveImpact(p, dt);
                        break;
                    case WeaponId.ScrapRain:
                        p.Vel += new Vector2(w.Wind * 60f, -Defs.Gravity) * dt;
                        explode = MoveImpact(p, dt);
                        break;
                    case WeaponId.MagnetBomb:
                    {
                        p.Vel += new Vector2(w.Wind * 50f, -Defs.Gravity * 0.5f) * dt;
                        if (p.Age > 0.3f)
                        {
                            BotState target = null;
                            float best = 280f * 280f;
                            foreach (var b in w.Bots)
                            {
                                if (!b.Alive || b.Team == p.Team) continue;
                                float d = (b.Pos - p.Pos).sqrMagnitude;
                                if (d < best) { best = d; target = b; }
                            }
                            if (target != null)
                            {
                                p.Vel += (target.Pos - p.Pos).normalized * 900f * dt;
                                if (p.Vel.sqrMagnitude > 650f * 650f) p.Vel = p.Vel.normalized * 650f;
                            }
                        }
                        explode = MoveImpact(p, dt);
                        break;
                    }
                    case WeaponId.Grenade:
                        p.Fuse -= dt;
                        if (p.Fuse <= 0f) explode = true;
                        else MoveBounce(p, dt, 0.45f);
                        break;
                    case WeaponId.Bouncer:
                        p.Fuse -= dt;
                        if (MoveBounce(p, dt, 0.84f, float.NaN, 0f)) p.Bounces++;
                        if (p.Fuse <= 0f || p.Bounces >= 6 || p.Resting) explode = true;
                        break;
                    case WeaponId.Vortex:
                        p.Fuse -= dt;
                        if (!p.Triggered)
                        {
                            MoveBounce(p, dt, 0.3f);
                            if (p.Fuse <= 0f) { p.Triggered = true; p.Fuse = 0.7f; p.Vel = Vector2.zero; Suck(p, true, dt); }
                        }
                        else
                        {
                            Suck(p, false, dt);
                            if (p.Fuse <= 0f) explode = true;
                        }
                        break;
                    case WeaponId.Walker:
                        p.Fuse -= dt;
                        explode = p.Fuse <= 0f || StepWalker(p, dt);
                        break;
                    case WeaponId.Barrel:
                        if (p.Triggered)
                        {
                            p.Fuse -= dt;
                            if (p.Fuse <= 0f) explode = true;
                        }
                        if (!explode) MoveBounce(p, dt, 0.15f);
                        break;
                    case Defs.CrateWeapon:
                    case Defs.CrateHealth:
                        if (StepCrate(p, dt)) { w.Projs.RemoveAt(i); continue; }
                        break;
                    case Defs.Flame:
                        StepFlame(p, dt);
                        break;
                    default:
                        if (Defs.IsCustom((int)p.Kind)) explode = StepCustom(p, dt);
                        break;
                    case WeaponId.Mine:
                        if (p.Resting && !Terrain.SolidAt(p.Pos + new Vector2(0f, -3f))
                            && !Terrain.SolidAt(p.Pos + new Vector2(-3f, -2f))
                            && !Terrain.SolidAt(p.Pos + new Vector2(3f, -2f)))
                            p.Resting = false;
                        if (!p.Resting)
                        {
                            p.Vel.y -= Defs.Gravity * dt;
                            MoveStick(p, dt);
                        }
                        if (!p.Armed && p.Age > 1.5f) p.Armed = true;
                        if (p.Armed && !p.Triggered)
                        {
                            foreach (var b in w.Bots)
                                if (b.Alive && (b.Pos - p.Pos).sqrMagnitude < 26f * 26f)
                                {
                                    p.Triggered = true;
                                    p.Fuse = Mathf.Max(0.1f, Defs.Cfg.W(WeaponId.Mine).fuse);
                                    break;
                                }
                        }
                        if (p.Triggered)
                        {
                            p.Fuse -= dt;
                            if (p.Fuse <= 0f) explode = true;
                        }
                        break;
                }

                if (!explode && p.Pos.y < w.AcidLevel)
                {
                    w.Projs.RemoveAt(i);
                    EmitSplash(p.Pos);
                    continue;
                }
                if (p.Remove || p.Pos.x < -900f || p.Pos.x > Defs.MapW + 900f)
                {
                    w.Projs.RemoveAt(i);
                    continue;
                }
                if (explode)
                {
                    w.Projs.RemoveAt(i);
                    if (Defs.IsCustom((int)p.Kind))
                    {
                        var cw = Defs.Custom((int)p.Kind);
                        CustomImpact((int)p.Kind, cw, p.Pos, w.Bot(p.OwnerBot), p.Frag);
                    }
                    else
                    {
                        var em = Defs.Cfg.W(p.Kind);
                        byte style = (p.Kind == WeaponId.Grenade || p.Kind == WeaponId.Barrel || p.Kind == WeaponId.Walker || p.Kind == WeaponId.Vortex) ? (byte)3 : (byte)0;
                        Explode(p.Pos, em.radius, em.damage, style);
                        if (p.Kind == WeaponId.Barrel) SpawnFlames(p.Pos, 6, w.Bot(p.OwnerBot));   // Öl brennt
                    }
                }
            }
        }

        bool MoveImpact(ProjState p, float dt)
        {
            float dist = p.Vel.magnitude * dt;
            int steps = Mathf.Clamp(Mathf.CeilToInt(dist / 2f), 1, 80);
            Vector2 delta = p.Vel * dt / steps;
            for (int s = 0; s < steps; s++)
            {
                Vector2 np = p.Pos + delta;
                if (Terrain.SolidAt(np)) { p.Pos = np; return true; }
                foreach (var b in World.Bots)
                {
                    if (!b.Alive) continue;
                    if (b.Id == p.OwnerBot && p.Age < 0.25f) continue;
                    if ((b.Pos - np).sqrMagnitude < (R + 3f) * (R + 3f)) { p.Pos = np; return true; }
                }
                foreach (var o in World.Projs)
                {
                    if (o == p || o.Kind != WeaponId.Barrel) continue;
                    if ((o.Pos - np).sqrMagnitude < 8f * 8f) { p.Pos = np; return true; }
                }
                p.Pos = np;
            }
            return false;
        }

        /// <returns>true, wenn das Geschoss in diesem Schritt abgeprallt ist</returns>
        bool MoveBounce(ProjState p, float dt, float restitution, float g = float.NaN, float windAcc = float.NaN)
        {
            if (p.Resting)
            {
                if (Terrain.SolidAt(p.Pos + new Vector2(0f, -3f))) return false;
                p.Resting = false;
            }
            if (float.IsNaN(g)) g = Defs.Gravity;
            if (float.IsNaN(windAcc)) windAcc = World.Wind * 60f;
            p.Vel += new Vector2(windAcc, -g) * dt;
            float dist = p.Vel.magnitude * dt;
            int steps = Mathf.Clamp(Mathf.CeilToInt(dist / 2f), 1, 80);
            Vector2 delta = p.Vel * dt / steps;
            for (int s = 0; s < steps; s++)
            {
                Vector2 np = p.Pos + delta;
                if (Terrain.SolidAt(np))
                {
                    Vector2 n = Terrain.NormalAt(p.Pos);
                    p.Vel = Vector2.Reflect(p.Vel, n) * restitution;
                    if (p.Vel.magnitude < 25f) { p.Vel = Vector2.zero; p.Resting = true; }
                    return true;
                }
                if (BounceOffBot(p, np, Mathf.Max(restitution, 0.3f))) return true;
                p.Pos = np;
            }
            return false;
        }

        // ---------------- Neue Spaßwaffen ----------------

        /// <summary>Sogbombe: zieht Figuren und lose Objekte zur Bombe (erst ein Ruck, dann ständiger Sog bis zum Knall).</summary>
        void Suck(ProjState p, bool first, float dt)
        {
            const float range = 210f;
            foreach (var b in World.Bots)
            {
                if (!b.Alive || b.Sunk) continue;
                Vector2 d = p.Pos - b.Pos;
                float dist = d.magnitude;
                if (dist > range || dist < 2f) continue;
                Vector2 n = d / dist;
                float k = Defs.KnockMul(World.Team(b.Team).Gear);
                if (first)
                {
                    float sp = Mathf.Lerp(200f, 420f, dist / range);
                    b.Vel = (n * sp + Vector2.up * 110f) * k;
                    b.Grounded = false;
                    b.Pos.y += 1f;
                }
                else if (!b.Grounded) b.Vel += n * 700f * dt * k;
            }
            if (!first) return;
            foreach (var o in World.Projs)
            {
                if (o == p || Defs.IsCrate(o.Kind)) continue;
                Vector2 d = p.Pos - o.Pos;
                float dist = d.magnitude;
                if (dist > range || dist < 2f) continue;
                o.Resting = false;
                o.Vel = d / dist * Mathf.Lerp(180f, 380f, dist / range) + Vector2.up * 90f;
            }
            Emit(MsgIO.Build(MsgType.EvGust, wr =>
            {
                wr.WriteV2(p.Pos + Vector2.right * 0f);
                wr.Write((sbyte)0); wr.Write((sbyte)100);
                wr.Write((short)40);
            }));
            EmitPickup(p.Pos + new Vector2(0f, 26f), "SCHLÜRF!");
        }

        /// <summary>Lauf-Robo: läuft am Boden entlang, klettert kleine Stufen, springt über Wände; true = explodieren.</summary>
        bool StepWalker(ProjState p, float dt)
        {
            var w = World;
            var wm = Defs.Cfg.W(WeaponId.Walker);
            foreach (var b in w.Bots)
            {
                if (!b.Alive || b.Sunk) continue;
                if (b.Id == p.OwnerBot && p.Age < 1.5f) continue;
                if ((b.Pos - p.Pos).sqrMagnitude < (R + 6f) * (R + 6f)) return true;
            }
            foreach (var o in w.Projs)
                if (o != p && (o.Kind == WeaponId.Barrel || o.Kind == WeaponId.Mine) && (o.Pos - p.Pos).sqrMagnitude < 10f * 10f) return true;

            bool grounded = p.Vel.y <= 0f && Terrain.SolidAt(p.Pos + new Vector2(0f, -3f));
            if (!grounded)
            {
                p.Resting = false;
                MoveBounce(p, dt, 0.05f, float.NaN, 0f);
                if (p.Resting) p.Vel = Vector2.zero;
                return false;
            }

            float step = p.Dir * wm.speed * dt;
            float nx = p.Pos.x + step;
            int climb = -1;
            for (int up = 0; up <= 9; up++)
            {
                if (!Terrain.SolidAt(new Vector2(nx, p.Pos.y + up)) && !Terrain.SolidAt(new Vector2(nx, p.Pos.y + up + 6f)))
                { climb = up; break; }
            }
            if (climb >= 0)
            {
                p.Pos = new Vector2(nx, p.Pos.y + climb);
                for (int k = 0; k < 10 && !Terrain.SolidAt(p.Pos + new Vector2(0f, -2f)); k++) p.Pos.y -= 1f;
                p.Vel = new Vector2(p.Dir * wm.speed, 0f);
                p.Resting = false;
            }
            else
            {
                // Wand: hochspringen; nach mehreren erfolglosen Sprüngen umdrehen
                p.Jumps++;
                if (p.Jumps > 3) { p.Dir = (sbyte)-p.Dir; p.Jumps = 0; }
                p.Vel = new Vector2(p.Dir * wm.speed * 1.3f, 340f);
                p.Pos.y += 2f;
                p.Resting = false;
            }
            return false;
        }

        /// <summary>Tauschstrahl: sofortiger Strahl, die erste getroffene Figur tauscht mit dem Schützen den Platz.</summary>
        void SwapRay(BotState a, Vector2 dir, Vector2 from)
        {
            var w = World;
            var wm = Defs.Cfg.W(WeaponId.Swapper);
            Vector2 p = from;
            BotState hit = null;
            for (float d = 0f; d < Mathf.Max(60f, wm.speed); d += 2f)
            {
                p = from + dir * d;
                if (Terrain.SolidAt(p)) break;
                foreach (var b in w.Bots)
                {
                    if (!b.Alive || b.Sunk || b == a) continue;
                    if ((b.Pos - p).sqrMagnitude < (R + 2f) * (R + 2f)) { hit = b; break; }
                }
                if (hit != null) break;
            }
            EmitTracer(from, p);
            if (hit == null) { EmitPickup(p + new Vector2(0f, 14f), "Daneben!"); return; }
            Vector2 tmp = a.Pos;
            a.Pos = hit.Pos; hit.Pos = tmp;
            a.Vel = Vector2.zero; hit.Vel = Vector2.zero;
            a.Grounded = false; hit.Grounded = false;
            EmitPickup(a.Pos + new Vector2(0f, 24f), "Getauscht!");
            EmitPickup(hit.Pos + new Vector2(0f, 24f), "Getauscht!");
        }

        /// <summary>Selbstzerstörung: große Explosion an der eigenen Figur, die dabei stirbt (zählt nicht als Eigentor).</summary>
        void SelfDestruct(BotState a)
        {
            var wm = Defs.Cfg.W(WeaponId.SelfDestruct);
            int hp = Mathf.Max(1, Mathf.CeilToInt(a.Hp));
            a.KilledBy = 255;          // kein Team bekommt Kill/Eigentor
            a.Hp = 0f;
            EmitDamage(a, hp);
            a.Alive = false;           // die eigene Explosion trifft die Figur nicht nochmal
            Explode(a.Pos, wm.radius, wm.damage, 3);
            a.Alive = true;            // Todesablauf (Zoom + Explosion) übernimmt der normale Ablauf
            EmitPickup(a.Pos + new Vector2(0f, 30f), "FÜR DEN SCHROTT!");
            EnterSettle();
        }

        /// <summary>Schrottbeben: alle Figuren und losen Objekte hüpfen zufällig, Gegner nehmen etwas Schaden.</summary>
        void QuakeAll(BotState a)
        {
            var w = World;
            var wm = Defs.Cfg.W(WeaponId.Quake);
            foreach (var b in w.Bots)
            {
                if (!b.Alive || b.Sunk) continue;
                float sx = (float)(rng.NextDouble() * 2.0 - 1.0);
                float sy = 0.7f + 0.5f * (float)rng.NextDouble();
                b.Vel += new Vector2(sx * wm.speed * 0.6f, wm.speed * sy) * Defs.KnockMul(w.Team(b.Team).Gear);
                b.Grounded = false;
                b.Pos.y += 1f;
                if (b != a && wm.damage > 0f) Damage(b, Mathf.RoundToInt(wm.damage));
            }
            foreach (var o in w.Projs)
            {
                if (Defs.IsCrate(o.Kind)) continue;
                o.Resting = false;
                o.Vel += new Vector2((float)(rng.NextDouble() * 2.0 - 1.0) * 80f, 160f);
            }
            Emit(MsgIO.Build(MsgType.EvQuake, null));
        }

        /// <summary>Springende Geschosse (Granate, Fass, Mine …) prallen an Figuren ab statt durch sie durchzufliegen.</summary>
        bool BounceOffBot(ProjState p, Vector2 np, float restitution)
        {
            const float hitR = R + 3f;
            foreach (var b in World.Bots)
            {
                if (!b.Alive || b.Sunk) continue;
                if (b.Id == p.OwnerBot && p.Age < 0.25f) continue;
                Vector2 d = np - b.Pos;
                if (d.sqrMagnitude >= hitR * hitR) continue;
                Vector2 n = d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.up;
                if (Vector2.Dot(p.Vel, n) < 0f) p.Vel = Vector2.Reflect(p.Vel, n) * restitution;
                if (p.Vel.sqrMagnitude < 40f * 40f) p.Vel += n * 40f;   // nicht auf der Figur liegen bleiben
                p.Pos = b.Pos + n * (hitR + 0.5f);
                return true;
            }
            return false;
        }

        void MoveStick(ProjState p, float dt)
        {
            float dist = p.Vel.magnitude * dt;
            int steps = Mathf.Clamp(Mathf.CeilToInt(dist / 2f), 1, 80);
            Vector2 delta = p.Vel * dt / steps;
            for (int s = 0; s < steps; s++)
            {
                Vector2 np = p.Pos + delta;
                if (Terrain.SolidAt(np))
                {
                    p.Vel = Vector2.zero;
                    p.Resting = true;
                    return;
                }
                if (BounceOffBot(p, np, 0.3f)) return;
                p.Pos = np;
            }
        }

        // =====================================================================
        // Fässer, Kisten, Punkte
        // =====================================================================

        class TeamStats
        {
            public int Damage, SelfDamage, Kills, TeamKills, Lost, Drowned, Crates;
        }

        readonly Dictionary<byte, TeamStats> stats = new Dictionary<byte, TeamStats>();
        bool scored;

        TeamStats Stat(int team) => stats.TryGetValue((byte)team, out var s) ? s : null;

        ProjState NewLooseProj(WeaponId kind, Vector2 pos)
        {
            var ps = new ProjState { Id = nextProj++, Kind = kind, Pos = pos, Vel = Vector2.zero, Team = 255, OwnerBot = -1 };
            World.Projs.Add(ps);
            return ps;
        }

        /// <summary>Ein paar Explosionsfässer liegen schon zu Beginn auf der Karte.</summary>
        void SpawnMapBarrels(ScrapTerrain t, List<Vector2> used)
        {
            float sizeF = Defs.MapW / 2400f;
            int n = Mathf.RoundToInt((4 + rng.Next(3)) * sizeF * Defs.Cfg.map.barrels);
            for (int k = 0; k < n; k++)
            {
                for (int tries = 0; tries < 60; tries++)
                {
                    int x = rng.Next(120, Defs.MapW - 120);
                    t.FloorsAt(x, floors, 22);
                    if (floors.Count == 0) continue;
                    int y = floors[rng.Next(floors.Count)] + 7;
                    if (y < Defs.AcidStart + 50) continue;
                    var pos = new Vector2(x, y);
                    bool free = true;
                    foreach (var u in used) if (Vector2.Distance(u, pos) < 60f) { free = false; break; }
                    if (!free) continue;
                    used.Add(pos);
                    var b = NewLooseProj(WeaponId.Barrel, pos);
                    b.Resting = true;
                    break;
                }
            }
        }

        /// <summary>Zu Beginn eines Zugs fällt manchmal eine Versorgungs- oder Erste-Hilfe-Kiste.</summary>
        void MaybeSpawnCrate()
        {
            var w = World;
            if (rng.NextDouble() >= Defs.Cfg.crateChance) return;
            int crates = 0;
            foreach (var p in w.Projs) if (Defs.IsCrate(p.Kind)) crates++;
            if (crates >= 5) return;

            for (int tries = 0; tries < 80; tries++)
            {
                int x = rng.Next(100, Defs.MapW - 100);
                Terrain.FloorsAt(x, floors, 34);
                if (floors.Count == 0) continue;
                int floor = floors[rng.Next(floors.Count)];
                if (floor < w.AcidLevel + 40) continue;   // nie über der Säure
                // Platz über dem Boden messen (Höhlendecken!) und darunter starten
                int head = 0;
                while (head < 320 && floor + head < Defs.MapH + 200 && !Terrain.SolidAt(new Vector2(x, floor + head))) head++;
                if (head < 40) continue;
                int y = floor + Mathf.Min(head - 14, 120 + rng.Next(160));
                var c = NewLooseProj(rng.NextDouble() < 0.55 ? Defs.CrateWeapon : Defs.CrateHealth, new Vector2(x, y));
                c.Vel = new Vector2(0f, -40f);
                Emit(MsgIO.Build(MsgType.EvCrate, wr => wr.WriteV2(c.Pos)));
                return;
            }
        }

        /// <summary>Kiste: fällt am Fallschirm, landet, wird von Figuren eingesammelt. true = entfernen.</summary>
        bool StepCrate(ProjState p, float dt)
        {
            var w = World;
            if (!p.Resting)
            {
                MoveBounce(p, dt, 0.1f, Defs.Gravity * 0.5f, 0f);
                if (p.Vel.y < -70f) p.Vel.y = -70f;   // Fallschirm
                p.Vel.x *= 1f - dt * 2f;
            }
            else if (!Terrain.SolidAt(p.Pos + new Vector2(0f, -4f))) p.Resting = false;

            foreach (var b in w.Bots)
            {
                if (!b.Alive || b.Sunk || b.Hp <= 0f) continue;
                if ((b.Pos - p.Pos).sqrMagnitude > (R + 10f) * (R + 10f)) continue;
                var t = w.Team(b.Team);
                var st = Stat(b.Team);
                if (st != null) st.Crates++;
                if (p.Kind == Defs.CrateHealth)
                {
                    float before = b.Hp;
                    b.Hp = Mathf.Min(b.MaxHp, b.Hp + Defs.Cfg.crateHeal);
                    int healed = Mathf.RoundToInt(b.Hp - before);
                    if (healed > 0) EmitDamage(b, -healed);
                    EmitPickup(p.Pos, "Erste Hilfe +" + healed);
                }
                else
                {
                    // zufällige begrenzte Waffe (eingeschaltet), +1 bzw. +2 Munition
                    var pool = new List<int>();
                    for (int i = 0; i < Defs.WeaponCount; i++)
                        if (w.WeaponEnabled != null && i < w.WeaponEnabled.Length && w.WeaponEnabled[i] && Defs.InCrates(i) && t.Ammo[i] >= 0) pool.Add(i);
                    if (pool.Count == 0) { EmitPickup(p.Pos, "Leere Kiste!"); return true; }
                    int wi = pool[rng.Next(pool.Count)];
                    int add = rng.NextDouble() < 0.3 ? 2 : 1;
                    t.Ammo[wi] = Mathf.Min(99, t.Ammo[wi] + add);
                    EmitPickup(p.Pos, "+" + add + " " + Defs.Def(wi).Name);
                }
                return true;
            }
            return false;
        }

        void EmitPickup(Vector2 pos, string text)
        {
            Emit(MsgIO.Build(MsgType.EvPickup, wr => { wr.WriteV2(pos); wr.Write(text ?? ""); }));
        }

        void CountDeath(BotState b)
        {
            var own = Stat(b.Team);
            if (own != null) { own.Lost++; if (b.Sunk) own.Drowned++; }
            if (b.KilledBy < 0) return;
            if (b.KilledBy == b.Team) { if (own != null) own.TeamKills++; }
            else { var k = Stat(b.KilledBy); if (k != null) k.Kills++; }
        }

        /// <summary>Punkte-Abrechnung am Ende eines Matches: an alle schicken und zur Lobby-Summe addieren.</summary>
        void FinishScoring()
        {
            scored = true;
            var w = World;
            var rows = new List<(TeamState t, TeamStats s, int surv, bool win, int total)>();
            foreach (var t in w.Teams)
            {
                var s = Stat(t.Id) ?? new TeamStats();
                int surv = 0;
                foreach (var b in w.Bots) if (b.Team == t.Id && b.Alive && !b.Sunk) surv++;
                bool win = w.Winner == t.Id;
                int total = s.Damage * Defs.PtsPerDamage + s.Kills * Defs.PtsPerKill + (win ? Defs.PtsWin : 0)
                          + s.SelfDamage * Defs.PtsPerSelfDamage + s.TeamKills * Defs.PtsPerTeamKill
                          + surv * Defs.PtsPerSurvivor + s.Crates * Defs.PtsPerCrate;
                rows.Add((t, s, surv, win, total));
                var lt = LobbyTeams.Find(x => x.Id == t.Id);
                if (lt != null) { lt.LobbyPoints += total; if (win) lt.LobbyWins++; }
            }

            // Titel
            var titles = new List<(string title, string desc, TeamState t)>();
            void Best(string title, string unit, System.Func<(TeamState t, TeamStats s, int surv, bool win, int total), int> val, int min = 1)
            {
                int best = int.MinValue; TeamState bt = null; bool tie = false;
                foreach (var r in rows)
                {
                    int v = val(r);
                    if (v > best) { best = v; bt = r.t; tie = false; }
                    else if (v == best) tie = true;
                }
                if (bt != null && best >= min && !tie) titles.Add((title, best + unit, bt));
            }
            Best("Scharfschütze", " Schaden", r => r.s.Damage);
            Best("Terminator", " Abschüsse", r => r.s.Kills);
            Best("Eigentor-König", " Eigenschaden", r => r.s.SelfDamage);
            Best("Säure-Taucher", " ertrunken", r => r.s.Drowned);
            Best("Kistenjäger", " Kisten", r => r.s.Crates);
            Best("Unkaputtbar", " überlebt", r => r.surv);
            foreach (var r in rows)
                if (r.s.Damage == 0 && rows.Count > 1) { titles.Add(("Pazifist", "0 Schaden", r.t)); break; }

            Emit(MsgIO.Build(MsgType.EvMatchResult, wr =>
            {
                wr.Write((byte)rows.Count);
                foreach (var r in rows)
                {
                    var lt = LobbyTeams.Find(x => x.Id == r.t.Id);
                    wr.Write(r.t.ColorIdx);
                    wr.Write(r.t.Name ?? "");
                    wr.Write((short)r.s.Damage);
                    wr.Write((short)r.s.Kills);
                    wr.Write((short)r.s.SelfDamage);
                    wr.Write((short)r.s.TeamKills);
                    wr.Write((short)r.surv);
                    wr.Write((short)r.s.Crates);
                    wr.Write(r.win);
                    wr.Write(r.total);
                    wr.Write(lt != null ? lt.LobbyPoints : r.total);
                    wr.Write((short)(lt != null ? lt.LobbyWins : (r.win ? 1 : 0)));
                }
                wr.Write((byte)titles.Count);
                foreach (var tt in titles)
                {
                    wr.Write(tt.title);
                    wr.Write(tt.desc);
                    wr.Write(tt.t.Name ?? "");
                    wr.Write(tt.t.ColorIdx);
                }
            }));
            BroadcastLobby();
        }

        void Explode(Vector2 p, int r, float dmg, byte style)
        {
            var w = World;
            int cx = Mathf.RoundToInt(p.x), cy = Mathf.RoundToInt(p.y);
            bool cut = style == 4;   // Brenner/Bohrer schneiden auch Stahl
            bool noCarve = expNoCarve || style == 6 || style == 7;
            if (!noCarve)
            {
                Terrain.Carve(cx, cy, r, cut);
                w.Carves.Add(new Vector3Int(cx, cy, cut ? r + ScrapTerrain.CutSteelFlag : r));
            }
            else if (style != 6 && style != 7) style = 6;
            Emit(MsgIO.Build(MsgType.EvExplosion, wr =>
            {
                wr.Write(cx);
                wr.Write(cy);
                wr.Write((short)r);
                wr.Write(style);
            }));

            if (dmg > 0f)
            {
                foreach (var b in w.Bots)
                {
                    if (!b.Alive) continue;
                    float d = Vector2.Distance(b.Pos, p);
                    float reach = r + R + 4f;
                    if (d >= reach) continue;
                    float f = Mathf.Clamp01(1f - d / reach);
                    var t = w.Team(b.Team);
                    float amount = dmg * (0.35f + 0.65f * f) * Defs.BlastMul(t.Gear);
                    Vector2 dir = b.Pos - p;
                    dir = dir.sqrMagnitude < 0.01f ? Vector2.up : dir.normalized;
                    dir.y += 0.5f;
                    dir.Normalize();
                    float kb = expKnock;
                    if (kb < 0f) { dir = (p - b.Pos).normalized; dir.y = Mathf.Max(dir.y, 0.25f); dir.Normalize(); kb = -kb; }
                    b.Vel += dir * (120f + (kb != 1f ? Mathf.Max(dmg, 30f) : dmg) * 6f) * (0.4f + 0.6f * f) * kb * Defs.KnockMul(t.Gear);
                    b.Grounded = false;
                    b.Pos.y += 1f;
                    Damage(b, Mathf.RoundToInt(amount));
                }
            }

            List<ProjState> brokenCrates = null;
            foreach (var pr in w.Projs)
            {
                float d = Vector2.Distance(pr.Pos, p);
                if (d >= r + 14f) continue;
                if (Defs.IsCrate(pr.Kind) && style != 4 && style != 5 && r > 0)
                {
                    (brokenCrates ?? (brokenCrates = new List<ProjState>())).Add(pr);
                    continue;
                }
                if (pr.Kind == WeaponId.Mine)
                {
                    pr.Armed = true;
                    if (!pr.Triggered) { pr.Triggered = true; pr.Fuse = 0.25f; }
                }
                if (pr.Kind == WeaponId.Barrel && style != 4)
                {
                    if (!pr.Triggered) { pr.Triggered = true; pr.Fuse = 0.2f; }
                }
                if (pr.Kind == WeaponId.Mine || pr.Kind == WeaponId.Grenade || pr.Kind == WeaponId.Barrel)
                {
                    Vector2 dir = pr.Pos - p;
                    dir = dir.sqrMagnitude < 0.01f ? Vector2.up : dir.normalized;
                    pr.Resting = false;
                    pr.Vel += dir * 220f;
                }
            }
            if (brokenCrates != null)
                foreach (var c in brokenCrates)
                {
                    w.Projs.Remove(c);
                    EmitPickup(c.Pos, c.Kind == Defs.CrateHealth ? "Kiste kaputt!" : "Kiste kaputt!");
                }
        }

        void Damage(BotState b, int amount)
        {
            if (amount > 0) amount = Mathf.RoundToInt(amount * Defs.Cfg.damage);
            if (!b.Alive || b.Sunk || amount == 0) return;
            var at = World.ActiveTeam;
            if (amount > 0 && at != null && stats.TryGetValue(at.Id, out var st))
            {
                int real = Mathf.Min(amount, Mathf.Max(0, Mathf.CeilToInt(b.Hp)));
                if (at.Id == b.Team) st.SelfDamage += real; else st.Damage += real;
            }
            b.Hp -= amount;
            if (b.Hp <= 0f && b.KilledBy < 0 && at != null) b.KilledBy = at.Id;
            EmitDamage(b, amount);
            var w = World;
            if (amount > 0 && b.Id == w.ActiveBot && (w.Phase == Phase.Turn || w.Phase == Phase.Retreat))
                EnterSettle();
        }

        // ---------------- Events an alle ----------------

        void Emit(byte[] msg)
        {
            net.BroadcastToRemote(msg);
            game.HandleServerEvent(msg);
        }

        void EmitDamage(BotState b, int amount)
        {
            Emit(MsgIO.Build(MsgType.EvDamage, wr => { wr.Write(b.Id); wr.Write((short)amount); }));
        }

        void EmitSplash(Vector2 p)
        {
            Emit(MsgIO.Build(MsgType.EvSplash, wr => wr.WriteV2(p)));
        }

        void EmitTracer(Vector2 a, Vector2 b)
        {
            Emit(MsgIO.Build(MsgType.EvTracer, wr => { wr.WriteV2(a); wr.WriteV2(b); }));
        }

        void EmitWhack(Vector2 p, sbyte facing)
        {
            Emit(MsgIO.Build(MsgType.EvWhack, wr => { wr.WriteV2(p); wr.Write(facing); }));
        }
    }
}
