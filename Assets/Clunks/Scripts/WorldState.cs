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
            WriteSnapshot(w);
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
            ws.ReadSnapshot(r);
            return ws;
        }

        public void WriteSnapshot(BinaryWriter w)
        {
            w.Write((byte)Phase);
            w.Write(Timer);
            w.Write(Countdown);
            w.Write((short)ActiveBot);
            w.Write(Wind);
            w.Write((byte)Weapon);
            w.Write(Charge);
            w.Write(Charging);
            w.Write(HasFired);
            w.Write((short)TurnNumber);
            w.Write((short)AcidLevel);
            w.Write((short)Winner);
            w.Write(BuildAngle);
            w.Write(HasTarget);
            w.WriteV2(Target);
            w.Write(JetActive);
            w.Write(JetFuel);
            w.Write(TorchTime);
            w.Write(RainDir);
            w.Write((short)Round);
            w.Write(AcidRising);
            w.Write((short)AcidTarget);
            w.Write((short)DeathFocus);
            w.Write(Drilling);
            w.Write(ReelActive);
            w.WriteV2(ReelAnchor);

            foreach (var t in Teams)
            {
                w.Write(t.Connected);
                w.Write(t.CurMember);
                w.Write(t.NextMember);
                for (int i = 0; i < t.Ammo.Length; i++) w.Write((sbyte)Mathf.Clamp(t.Ammo[i], -1, 99));
            }
            foreach (var b in Bots)
            {
                w.WriteV2(b.Pos);
                w.WriteV2(b.Vel);
                w.Write(b.Hp);
                w.Write(b.Alive);
                w.Write(b.Grounded);
                w.Write(b.Sunk);
                w.Write(b.Facing);
                w.Write(b.Aim);
            }
            w.Write((short)Projs.Count);
            foreach (var p in Projs)
            {
                w.Write(p.Id);
                w.Write((byte)p.Kind);
                w.WriteV2(p.Pos);
                w.WriteV2(p.Vel);
                w.Write(p.Fuse);
                byte flags = 0;
                if (p.Resting) flags |= 1;
                if (p.Armed) flags |= 2;
                if (p.Triggered) flags |= 4;
                if (p.Frag) flags |= 8;
                w.Write(flags);
            }
        }

        public void ReadSnapshot(BinaryReader r)
        {
            Phase = (Phase)r.ReadByte();
            Timer = r.ReadSingle();
            Countdown = r.ReadSingle();
            ActiveBot = r.ReadInt16();
            Wind = r.ReadSingle();
            Weapon = (WeaponId)r.ReadByte();
            Charge = r.ReadSingle();
            Charging = r.ReadBoolean();
            HasFired = r.ReadBoolean();
            TurnNumber = r.ReadInt16();
            AcidLevel = r.ReadInt16();
            Winner = r.ReadInt16();
            BuildAngle = r.ReadByte();
            HasTarget = r.ReadBoolean();
            Target = r.ReadV2();
            JetActive = r.ReadBoolean();
            JetFuel = r.ReadSingle();
            TorchTime = r.ReadSingle();
            RainDir = r.ReadSByte();
            Round = r.ReadInt16();
            AcidRising = r.ReadBoolean();
            AcidTarget = r.ReadInt16();
            DeathFocus = r.ReadInt16();
            Drilling = r.ReadBoolean();
            ReelActive = r.ReadBoolean();
            ReelAnchor = r.ReadV2();

            foreach (var t in Teams)
            {
                t.Connected = r.ReadBoolean();
                t.CurMember = r.ReadByte();
                t.NextMember = r.ReadByte();
                for (int i = 0; i < t.Ammo.Length; i++) t.Ammo[i] = r.ReadSByte();
            }
            foreach (var b in Bots)
            {
                b.Pos = r.ReadV2();
                b.Vel = r.ReadV2();
                b.Hp = r.ReadSingle();
                b.Alive = r.ReadBoolean();
                b.Grounded = r.ReadBoolean();
                b.Sunk = r.ReadBoolean();
                b.Facing = r.ReadSByte();
                b.Aim = r.ReadSingle();
            }
            int pc = r.ReadInt16();
            Projs.Clear();
            for (int i = 0; i < pc; i++)
            {
                var p = new ProjState();
                p.Id = r.ReadInt32();
                p.Kind = (WeaponId)r.ReadByte();
                p.Pos = r.ReadV2();
                p.Vel = r.ReadV2();
                p.Fuse = r.ReadSingle();
                byte flags = r.ReadByte();
                p.Resting = (flags & 1) != 0;
                p.Armed = (flags & 2) != 0;
                p.Triggered = (flags & 4) != 0;
                p.Frag = (flags & 8) != 0;
                Projs.Add(p);
            }
        }
    }
}
