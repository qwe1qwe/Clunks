using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Clunks
{
    public class TeamState
    {
        public byte Id;
        public ulong Owner;
        public string Name = "";
        public byte ColorIdx;
        public GearId Gear;
        public int[] Ammo = new int[Defs.BuiltinCount];
        public bool Connected = true;
        public int LastBot = -1;
        public WeaponId LastWeapon = WeaponId.Rivet;

        // Mehrere Spieler pro Team: sie wechseln sich Zug für Zug ab
        public List<ulong> MemberIds = new List<ulong>();
        public List<string> MemberNames = new List<string>();
        public byte CurMember;        // wer gerade steuert (Index in MemberIds)
        public byte NextMember;       // wer beim nächsten Zug des Teams dran ist
        public byte[] Look = new byte[5];   // Robo-Werkstatt: Kopf, Augen, Hut, Antenne, Aufkleber
        public int LobbyPoints, LobbyWins;  // Summe über die Matches dieser Lobby

        public void WriteLook(BinaryWriter w) { for (int i = 0; i < 5; i++) w.Write(Look[i]); }
        public void ReadLook(BinaryReader r) { for (int i = 0; i < 5; i++) Look[i] = r.ReadByte(); }
        public int MemberTurns;       // nur Server: wie oft das Team schon dran war

        public ulong CurrentId => MemberIds.Count > 0 ? MemberIds[CurMember % MemberIds.Count] : Owner;
        public string CurrentName => MemberNames.Count > 0 ? MemberNames[CurMember % MemberNames.Count] : Name;
        public bool HasMember(ulong id) => MemberIds.Contains(id) || (MemberIds.Count == 0 && Owner == id);

        public void AddMember(ulong id, string name)
        {
            MemberIds.Add(id);
            MemberNames.Add(name);
        }

        public void WriteMembers(BinaryWriter w)
        {
            int n = Mathf.Min(MemberIds.Count, 16);
            w.Write((byte)n);
            for (int i = 0; i < n; i++) { w.Write(MemberIds[i]); w.Write(MemberNames[i] ?? ""); }
        }

        public void ReadMembers(BinaryReader r)
        {
            MemberIds.Clear();
            MemberNames.Clear();
            int n = r.ReadByte();
            for (int i = 0; i < n; i++) { MemberIds.Add(r.ReadUInt64()); MemberNames.Add(r.ReadString()); }
        }

        public Color32 Color => Defs.TeamColors[ColorIdx % Defs.TeamColors.Length];
    }

    public class BotState
    {
        public byte Id;
        public byte Team;
        public string Name = "";
        public Vector2 Pos, Vel;     // in Terrain-Pixeln
        public float Hp, MaxHp;
        public bool Alive = true, Grounded;
        public bool FloatUsed;       // Schwimmbojen schon verbraucht (nur Server)
        public bool Sunk;            // in die Säure gefallen – treibt, bis sie explodiert
        public bool ChuteOpen;       // Fallschirm offen (nur Server)
        public int KilledBy = -1;    // Team, in dessen Zug die Figur „erledigt“ wurde (nur Server, für Punkte)
        public sbyte Facing = 1;
        public float Aim = 20f;      // Grad, relativ zur Blickrichtung
        public float NetChanged = -10f;   // nur Host: wann sich die Figur zuletzt geändert hat
        public int NetHash;               // nur Host
    }

    public class ProjState
    {
        public int Id;
        public WeaponId Kind;
        public Vector2 Pos, Vel;
        public float Fuse, Age;
        public bool Resting, Armed, Triggered;
        public byte Team;
        public int OwnerBot;
        public bool Frag;          // Splitter einer eigenen Waffe
        public int Bounces, Jumps; // nur Host: Flummi-Aufpraller, Lauf-Robo-Sprünge
        public sbyte Dir = 1;      // nur Host: Laufrichtung des Lauf-Robos
        public float DrillLeft, DrillAcc;  // nur Host: Bohr-Strecke (Baukasten „drill“)
        public bool Remove;        // nur Host: ohne Explosion entfernen (z. B. nach dem Zerplatzen)
    }

    /// <summary>
    /// Der komplette Spielzustand eines Matches. Auf dem Host wird er simuliert,
    /// auf den Clients aus Snapshots gespiegelt.
    /// </summary>
    public class WorldState
    {
        public int Seed;
        public float TurnTime = 30f;
        public readonly List<TeamState> Teams = new List<TeamState>();
        public readonly List<BotState> Bots = new List<BotState>();
        public readonly List<ProjState> Projs = new List<ProjState>();
        /// <summary>Terrain-Änderungen für Zuschauer: z > 0 = Loch (Radius), z < 0 = Stahlträger (Winkelindex -z-1).</summary>
        public readonly List<Vector3Int> Carves = new List<Vector3Int>();
        public int SuddenDeathTurn = Defs.DefaultSuddenDeath; // in Runden
        public ModConfig Cfg = ModConfig.Default();
        public byte MapStyle = 1;
        public byte MapTheme;            // Index in Themes.All
        public bool[] WeaponEnabled = new bool[Defs.BuiltinCount];

        public Phase Phase = Phase.Settle;
        public float Timer;
        public float Countdown;          // 3-2-1 vor dem Zug (Kamera zoomt schon auf die Figur)
        public int ActiveBot = -1;
        public float Wind;
        public WeaponId Weapon = Defs.NoWeapon;
        public float Charge;
        public bool Charging;
        public bool HasFired;
        public int TurnNumber;
        public int AcidLevel = Defs.AcidStart;
        public int Winner = -1;
        public byte BuildAngle;          // Stahlträger-Winkel in 15°-Schritten
        public bool HasTarget;
        public Vector2 Target;           // Stahlträger-Ziel (px)
        public bool JetActive;
        public float JetFuel;
        public float TorchTime;
        public bool Drilling;            // Brenner-Mechanik läuft als Bohrer (senkrecht nach unten)
        public bool ReelActive;          // Seilwinde zieht gerade
        public Vector2 ReelAnchor;       // Haken-Position (Terrain-Pixel)
        public sbyte RainDir = 1;        // Kran: 1 = von links, -1 = von rechts
        public int Round;                // aktuelle Runde (jedes Team einmal dran = 1 Runde)
        public bool AcidRising;          // Säure steigt gerade (Animation für alle)
        public int AcidTarget;           // Zielpegel beim Steigen
        public int DeathFocus = -1;      // Figur, die gleich explodiert (Kamera zoomt hin)
        public bool CanFlip;             // aktive Figur: Salto noch möglich (für die Vorhersage beim Mitspieler)
        public float SinceJump = 2.5f;   // aktive Figur: Sekunden seit dem letzten Sprung
        public int PredictedBot = -1;    // nur Mitspieler: eigene Figur, deren Position schon vorausberechnet ist
        public float SnapAge;            // nur Mitspieler: Alter des letzten Zustandspakets (zum Weiterbewegen)

        public TeamState Team(byte id)
        {
            for (int i = 0; i < Teams.Count; i++) if (Teams[i].Id == id) return Teams[i];
            return null;
        }

        public BotState Bot(int id) => id >= 0 && id < Bots.Count ? Bots[id] : null;
        public BotState Active => Bot(ActiveBot);

        public TeamState ActiveTeam
        {
            get { var b = Active; return b == null ? null : Team(b.Team); }
        }

        public float TeamHp(byte team)
        {
            float s = 0;
            foreach (var b in Bots) if (b.Team == team && b.Alive) s += Mathf.Max(0, b.Hp);
            return s;
        }

        public float TeamMaxHp(byte team)
        {
            float s = 0;
            foreach (var b in Bots) if (b.Team == team) s += b.MaxHp;
            return s;
        }

        /// <summary>Darf an dieser Stelle ein Stahlträger hin? (nicht zu weit weg, kein Bot darin)</summary>
        public bool GirderFits(Vector2 c, int angIdx, Vector2 from)
        {
            if ((c - from).sqrMagnitude > Defs.GirderRange * Defs.GirderRange) return false;
            if (c.x < 0 || c.x > Defs.MapW || c.y < AcidLevel || c.y > Defs.MapH) return false;
            Vector2 d = Defs.GirderDir(angIdx);
            Vector2 a = c - d * (Defs.GirderLen * 0.5f), b = c + d * (Defs.GirderLen * 0.5f);
            float clear = Defs.GirderThick * 0.5f + Defs.BotRadius + 1f;
            foreach (var bot in Bots)
            {
                if (!bot.Alive) continue;
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(bot.Pos - a, ab) / ab.sqrMagnitude);
                if ((a + ab * t - bot.Pos).sqrMagnitude < clear * clear) return false;
            }
            return true;
        }

        // ---------------- Serialisierung ----------------

        public void WriteStart(BinaryWriter w)
        {
            w.Write(Cfg.ToJson(false));
            w.Write(Seed);
            w.Write(TurnTime);
            w.Write((short)SuddenDeathTurn);
            w.Write(MapStyle);
            w.Write(MapTheme);
            for (int i = 0; i < WeaponEnabled.Length; i++) w.Write(WeaponEnabled[i]);
            w.Write((byte)Teams.Count);
            foreach (var t in Teams)
            {
                w.Write(t.Id);
                w.Write(t.Owner);
                w.Write(t.Name);
                w.Write(t.ColorIdx);
                w.Write((byte)t.Gear);
                t.WriteMembers(w);
                t.WriteLook(w);
            }
            w.Write((byte)Bots.Count);
            foreach (var b in Bots)
            {
                w.Write(b.Id);
                w.Write(b.Team);
                w.Write(b.Name);
                w.Write(b.MaxHp);
                w.WriteV2(b.Pos);
            }
            w.Write(Carves.Count);
            foreach (var c in Carves)
            {
                w.Write(c.x);
                w.Write(c.y);
                w.Write(c.z);
            }
            WriteTeams(w);
            int rr = 0;
            WriteSnapshot(w, 0f, ref rr, int.MaxValue);
        }

        public static WorldState ReadStart(BinaryReader r)
        {
            var ws = new WorldState();
            ws.Cfg = ModConfig.FromJson(r.ReadString());
            int wc = Defs.WeaponCountFor(ws.Cfg);
            ws.WeaponEnabled = new bool[wc];
            ws.Seed = r.ReadInt32();
            ws.TurnTime = r.ReadSingle();
            ws.SuddenDeathTurn = r.ReadInt16();
            ws.MapStyle = r.ReadByte();
            ws.MapTheme = r.ReadByte();
            for (int i = 0; i < ws.WeaponEnabled.Length; i++) ws.WeaponEnabled[i] = r.ReadBoolean();
            int tc = r.ReadByte();
            for (int i = 0; i < tc; i++)
            {
                var t = new TeamState();
                t.Ammo = new int[wc];
                t.Id = r.ReadByte();
                t.Owner = r.ReadUInt64();
                t.Name = r.ReadString();
                t.ColorIdx = r.ReadByte();
                t.Gear = (GearId)r.ReadByte();
                t.ReadMembers(r);
                t.ReadLook(r);
                ws.Teams.Add(t);
            }
            int bc = r.ReadByte();
            for (int i = 0; i < bc; i++)
            {
                var b = new BotState();
                b.Id = r.ReadByte();
                b.Team = r.ReadByte();
                b.Name = r.ReadString();
                b.MaxHp = r.ReadSingle();
                b.Hp = b.MaxHp;
                b.Pos = r.ReadV2();
                ws.Bots.Add(b);
            }
            int cc = r.ReadInt32();
            for (int i = 0; i < cc; i++)
            {
                int x = r.ReadInt32();
                int y = r.ReadInt32();
                int z = r.ReadInt32();
                ws.Carves.Add(new Vector3Int(x, y, z));
            }
            ws.ReadTeams(r);
            ws.ReadSnapshot(r);
            return ws;
        }

        /// <summary>Munition und Mitglieder – ändert sich selten und wird deshalb getrennt vom Zustand geschickt.</summary>
        public void WriteTeams(BinaryWriter w)
        {
            foreach (var t in Teams)
            {
                w.Write(t.Connected);
                w.Write(t.CurMember);
                w.Write(t.NextMember);
                for (int i = 0; i < t.Ammo.Length; i++) w.Write((sbyte)Mathf.Clamp(t.Ammo[i], -1, 99));
            }
        }

        public void ReadTeams(BinaryReader r)
        {
            foreach (var t in Teams)
            {
                t.Connected = r.ReadBoolean();
                t.CurMember = r.ReadByte();
                t.NextMember = r.ReadByte();
                for (int i = 0; i < t.Ammo.Length; i++) t.Ammo[i] = r.ReadSByte();
            }
        }

        static int HashOf(BotState b)
        {
            unchecked
            {
                int h = Mathf.RoundToInt(b.Pos.x * 8f);
                h = h * 31 + Mathf.RoundToInt(b.Pos.y * 8f);
                h = h * 31 + Mathf.RoundToInt(b.Hp * 20f);
                h = h * 31 + Mathf.RoundToInt(b.Aim * 100f);
                return h * 31 + ((b.Alive ? 1 : 0) | (b.Grounded ? 2 : 0) | (b.Sunk ? 4 : 0) | (b.Facing > 0 ? 8 : 0));
            }
        }

        /// <summary>
        /// Zustandspaket. budget begrenzt die Größe: ruhende Figuren kommen reihum (rr), bewegte in jedem Paket.
        /// So passt alles in ein einzelnes Netzwerkpaket und staut sich bei schlechtem WLAN nicht.
        /// </summary>
        public void WriteSnapshot(BinaryWriter w, float now, ref int rr, int budget)
        {
            long start = w.BaseStream.Position;
            var at = ActiveTeam;
            w.Write((byte)Phase);
            int f = (Charging ? 1 : 0) | (HasFired ? 2 : 0) | (HasTarget ? 4 : 0) | (JetActive ? 8 : 0)
                  | (AcidRising ? 16 : 0) | (Drilling ? 32 : 0) | (ReelActive ? 64 : 0) | (CanFlip ? 128 : 0);
            w.Write((byte)f);
            w.Write(Timer);
            w.Write((byte)Mathf.Clamp(Mathf.CeilToInt(Countdown * 50f), 0, 255));
            w.Write((short)ActiveBot);
            w.Write(at != null ? at.CurMember : (byte)0);
            w.Write(Wind);
            w.Write((byte)Weapon);
            w.Write((byte)Mathf.RoundToInt(Mathf.Clamp01(Charge) * 255f));
            w.Write((short)TurnNumber);
            w.Write((short)AcidLevel);
            w.Write((short)Winner);
            w.Write(BuildAngle);
            w.Write(TorchTime);
            w.Write(RainDir);
            w.Write((short)Round);
            w.Write((short)AcidTarget);
            w.Write((short)DeathFocus);
            w.Write((byte)Mathf.Clamp(Mathf.RoundToInt(SinceJump * 100f), 0, 255));
            if (HasTarget) w.WriteV2(Target);
            if (JetActive) w.Write(JetFuel);
            if (ReelActive) w.WriteV2(ReelAnchor);

            // ---- Figuren ----
            bool full = budget == int.MaxValue;
            long countPos = w.BaseStream.Position;
            w.Write((byte)0);
            int written = 0, n = Bots.Count;
            if (!full)
                foreach (var b in Bots)
                {
                    int h = HashOf(b);
                    if (h != b.NetHash) { b.NetHash = h; b.NetChanged = now; }
                }
            var active = Active;
            if (active != null) { WriteBot(w, active); written++; }
            int botLimit = full ? int.MaxValue : budget * 6 / 10;
            int next = n > 0 ? (rr + 2) % n : 0;
            for (int k = 0; k < n; k++)
            {
                int i = ((full ? 0 : rr) + k) % n;
                var b = Bots[i];
                if (b == active) continue;
                if (!full && k >= 2 && now - b.NetChanged > 1f && b.Id != DeathFocus) continue;
                if (!full && w.BaseStream.Position - start > botLimit) { next = i; break; }
                WriteBot(w, b);
                written++;
            }
            rr = next;
            long endPos = w.BaseStream.Position;
            w.BaseStream.Position = countPos;
            w.Write((byte)written);
            w.BaseStream.Position = endPos;

            // ---- Geschosse (Flammen zuletzt, sie sind am ehesten entbehrlich) ----
            countPos = w.BaseStream.Position;
            w.Write((short)0);
            written = 0;
            for (int pass = 0; pass < 2; pass++)
                foreach (var p in Projs)
                {
                    bool flame = p.Kind == Defs.Flame;
                    if (flame != (pass == 1)) continue;
                    if (!full && w.BaseStream.Position - start > budget - 14) break;
                    bool vel = !flame && !p.Resting && p.Vel.sqrMagnitude > 0.01f;
                    w.Write((ushort)p.Id);
                    w.Write((byte)p.Kind);
                    int pf = (p.Resting ? 1 : 0) | (p.Armed ? 2 : 0) | (p.Triggered ? 4 : 0) | (p.Frag ? 8 : 0) | (vel ? 16 : 0);
                    w.Write((byte)pf);
                    w.WritePos(p.Pos);
                    if (vel) w.WriteVel(p.Vel);
                    if (!flame) w.Write((byte)Mathf.Clamp(Mathf.RoundToInt(p.Fuse * 10f), 0, 255));
                    written++;
                }
            endPos = w.BaseStream.Position;
            w.BaseStream.Position = countPos;
            w.Write((short)written);
            w.BaseStream.Position = endPos;
        }

        static void WriteBot(BinaryWriter w, BotState b)
        {
            bool vel = b.Vel.sqrMagnitude > 0.01f;
            w.Write(b.Id);
            int f = (b.Alive ? 1 : 0) | (b.Grounded ? 2 : 0) | (b.Sunk ? 4 : 0) | (b.Facing > 0 ? 8 : 0) | (vel ? 16 : 0) | (b.ChuteOpen ? 32 : 0);
            w.Write((byte)f);
            w.WritePos(b.Pos);
            if (vel) w.WriteVel(b.Vel);
            w.Write((ushort)Mathf.Clamp(Mathf.CeilToInt(b.Hp * 20f), 0, 65535));
            w.Write((short)Mathf.RoundToInt(b.Aim * 100f));
        }

        public void ReadSnapshot(BinaryReader r)
        {
            Phase = (Phase)r.ReadByte();
            int f = r.ReadByte();
            Charging = (f & 1) != 0;
            HasFired = (f & 2) != 0;
            HasTarget = (f & 4) != 0;
            JetActive = (f & 8) != 0;
            AcidRising = (f & 16) != 0;
            Drilling = (f & 32) != 0;
            ReelActive = (f & 64) != 0;
            CanFlip = (f & 128) != 0;
            Timer = r.ReadSingle();
            Countdown = r.ReadByte() / 50f;
            ActiveBot = r.ReadInt16();
            byte cur = r.ReadByte();
            var at = ActiveTeam;
            if (at != null) at.CurMember = cur;
            Wind = r.ReadSingle();
            Weapon = (WeaponId)r.ReadByte();
            Charge = r.ReadByte() / 255f;
            TurnNumber = r.ReadInt16();
            AcidLevel = r.ReadInt16();
            Winner = r.ReadInt16();
            BuildAngle = r.ReadByte();
            TorchTime = r.ReadSingle();
            RainDir = r.ReadSByte();
            Round = r.ReadInt16();
            AcidTarget = r.ReadInt16();
            DeathFocus = r.ReadInt16();
            SinceJump = r.ReadByte() / 100f;
            if (HasTarget) Target = r.ReadV2();
            JetFuel = JetActive ? r.ReadSingle() : 0f;
            if (ReelActive) ReelAnchor = r.ReadV2();

            int bc = r.ReadByte();
            for (int i = 0; i < bc; i++)
            {
                var b = Bot(r.ReadByte());
                if (b == null) throw new InvalidDataException("Figur unbekannt");
                int bf = r.ReadByte();
                b.Alive = (bf & 1) != 0;
                b.Grounded = (bf & 2) != 0;
                b.Sunk = (bf & 4) != 0;
                b.Facing = (bf & 8) != 0 ? (sbyte)1 : (sbyte)-1;
                b.ChuteOpen = (bf & 32) != 0;
                b.Pos = r.ReadPos();
                b.Vel = (bf & 16) != 0 ? r.ReadVel() : Vector2.zero;
                b.Hp = r.ReadUInt16() / 20f;
                b.Aim = r.ReadInt16() / 100f;
            }
            int pc = r.ReadInt16();
            Projs.Clear();
            for (int i = 0; i < pc; i++)
            {
                var p = new ProjState();
                p.Id = r.ReadUInt16();
                p.Kind = (WeaponId)r.ReadByte();
                int pf = r.ReadByte();
                p.Resting = (pf & 1) != 0;
                p.Armed = (pf & 2) != 0;
                p.Triggered = (pf & 4) != 0;
                p.Frag = (pf & 8) != 0;
                p.Pos = r.ReadPos();
                p.Vel = (pf & 16) != 0 ? r.ReadVel() : Vector2.zero;
                p.Fuse = p.Kind == Defs.Flame ? 0f : r.ReadByte() / 10f;
                Projs.Add(p);
            }
        }
    }
}
