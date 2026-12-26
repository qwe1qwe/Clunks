using System;
using System.IO;
using UnityEngine;

namespace Clunks
{
    public enum MsgType : byte
    {
        // Client -> Server
        Hello = 1,
        SetGear = 2,
        AddLocalTeam = 3,
        RemoveTeam = 4,
        SetOptions = 5,
        RequestStart = 6,
        Input = 7,
        CmdJump = 8,
        CmdWeapon = 9,
        RequestLobby = 10,
        CmdRotate = 11,
        SetAmmo = 12,
        SetGearAllowed = 13,
        SetConfig = 14,
        JoinTeam = 15,        // byte teamId (255 = eigenes neues Team)
        AddLocalMember = 16,  // byte teamId, string name (nur Host: weiterer Spieler am selben Gerät)
        SetLook = 17,         // byte teamId, 5 Byte Aussehen
        SetReady = 18,        // bool bereit
        RenameMember = 19,    // byte teamId, byte Mitglied-Index, string neuer Name
        Spectate = 20,        // bool zuschauen (true) / wieder mitspielen (false)
        SnapAck = 21,         // ushort: zuletzt empfangenes Zustandspaket
        Control = 22,         // Steuerung eines Mitspielers (ControlMsg, unzuverlässig, immer kompletter Stand)
        CmdFire = 23,         // ControlMsg, byte Waffe, float Stärke (zuverlässig)

        // Server -> Client
        Lobby = 50,
        MatchStart = 51,
        Snapshot = 52,
        EvExplosion = 53,
        EvDamage = 54,
        EvSplash = 55,
        EvTracer = 56,
        EvWhack = 57,
        EvBuild = 58,
        EvZap = 59,
        EvGust = 60,
        EvMatchResult = 61,   // Punkte-Abrechnung am Ende eines Matches
        TeamInfo = 65,        // Munition/Mitglieder der Teams (nur bei Änderung)
        EvQuake = 64,         // Schrottbeben: Kamera wackelt
        EvPickup = 62,        // Kiste eingesammelt: Position + Text
        EvCrate = 63,         // neue Kiste fällt (Kamera kurz hin)
    }

    /// <summary>Einfache Binär-Serialisierung: 1 Byte Typ + Nutzdaten.</summary>
    public static class MsgIO
    {
        public static byte[] Build(MsgType type, Action<BinaryWriter> body)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)type);
                body?.Invoke(w);
                w.Flush();
                return ms.ToArray();
            }
        }

        public static void WriteV2(this BinaryWriter w, Vector2 v)
        {
            w.Write(v.x);
            w.Write(v.y);
        }

        public static Vector2 ReadV2(this BinaryReader r)
        {
            float x = r.ReadSingle();
            float y = r.ReadSingle();
            return new Vector2(x, y);
        }

        // Kompakte Zahlen für Zustandspakete: Position 1/8 px, Geschwindigkeit 1/8 px/s
        public static void WritePos(this BinaryWriter w, Vector2 v)
        {
            w.Write((ushort)Mathf.Clamp(Mathf.RoundToInt((v.x + 1100f) * 8f), 0, 65535));
            w.Write((ushort)Mathf.Clamp(Mathf.RoundToInt((v.y + 1100f) * 8f), 0, 65535));
        }

        public static Vector2 ReadPos(this BinaryReader r)
        {
            float x = r.ReadUInt16() / 8f - 1100f;
            float y = r.ReadUInt16() / 8f - 1100f;
            return new Vector2(x, y);
        }

        public static void WriteVel(this BinaryWriter w, Vector2 v)
        {
            w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v.x * 8f), -32767, 32767));
            w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v.y * 8f), -32767, 32767));
        }

        public static Vector2 ReadVel(this BinaryReader r)
        {
            float x = r.ReadInt16() / 8f;
            float y = r.ReadInt16() / 8f;
            return new Vector2(x, y);
        }

        public static string Clean(string s, int max = 16)
        {
            if (string.IsNullOrWhiteSpace(s)) return "Schrotti";
            s = s.Replace("|", "").Replace("\n", "").Replace("\r", "").Trim();
            if (s.Length > max) s = s.Substring(0, max);
            return s.Length == 0 ? "Schrotti" : s;
        }
    }
}
