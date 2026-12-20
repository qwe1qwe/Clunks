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

        public static string Clean(string s, int max = 16)
        {
            if (string.IsNullOrWhiteSpace(s)) return "Schrotti";
            s = s.Replace("|", "").Replace("\n", "").Replace("\r", "").Trim();
            if (s.Length > max) s = s.Substring(0, max);
            return s.Length == 0 ? "Schrotti" : s;
        }
    }
}
