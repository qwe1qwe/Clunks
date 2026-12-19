using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace Clunks
{
    /// <summary>
    /// LAN-Suche per UDP-Broadcast (Port 47777). Der Host antwortet mit Name/Port/Spielern.
    /// Funktioniert ohne Internet – ideal für LAN-Partys.
    /// </summary>
    public class LanDiscovery
    {
        public class HostInfo
        {
            public string Address;
            public ushort Port;
            public string Name;
            public int Players;
            public bool InMatch;
            public float LastSeen;
        }

        const string Req = "CLUNKS?";
        const string Resp = "CLUNKS!";

        UdpClient udp;
        bool isServer;
        float nextPing;

        public readonly List<HostInfo> Hosts = new List<HostInfo>();
        public Func<string> ServerInfo; // "name|port|players|inMatch"

#if UNITY_WEBGL && !UNITY_EDITOR
        // Im Browser gibt es keine UDP-Sockets – LAN-Suche ist dort deaktiviert.
        public void StartServer() { }
        public void StartClient() { Hosts.Clear(); }
        public void Stop() { }
        public void Update() { }
        public static string LocalIPv4List() => "(im Browser nicht verfügbar)";
#else
        public void StartServer()
        {
            Stop();
            isServer = true;
            try
            {
                udp = new UdpClient();
                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, Defs.DiscoveryPort));
                udp.EnableBroadcast = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Discovery-Server: " + e.Message);
                udp = null;
            }
        }

        public void StartClient()
        {
            Stop();
            isServer = false;
            Hosts.Clear();
            try
            {
                udp = new UdpClient(0);
                udp.EnableBroadcast = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Discovery-Client: " + e.Message);
                udp = null;
            }
            nextPing = 0;
        }

        public void Stop()
        {
            if (udp != null)
            {
                try { udp.Close(); } catch { }
                udp = null;
            }
        }

        public void Update()
        {
            if (udp == null) return;
            try
            {
                if (!isServer && Time.unscaledTime >= nextPing)
                {
                    nextPing = Time.unscaledTime + 1f;
                    Ping();
                }
                while (udp != null && udp.Available > 0)
                {
                    var ep = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = udp.Receive(ref ep);
                    string s = Encoding.UTF8.GetString(data);
                    if (isServer)
                    {
                        if (s == Req && ServerInfo != null)
                        {
                            var b = Encoding.UTF8.GetBytes(Resp + ServerInfo());
                            udp.Send(b, b.Length, ep);
                        }
                    }
                    else if (s.StartsWith(Resp))
                    {
                        var parts = s.Substring(Resp.Length).Split('|');
                        if (parts.Length < 4) continue;
                        string addr = ep.Address.ToString();
                        ushort port;
                        if (!ushort.TryParse(parts[1], out port)) continue;
                        int players;
                        int.TryParse(parts[2], out players);
                        var h = Hosts.Find(x => x.Address == addr && x.Port == port);
                        if (h == null)
                        {
                            h = new HostInfo { Address = addr, Port = port };
                            Hosts.Add(h);
                        }
                        h.Name = parts[0];
                        h.Players = players;
                        h.InMatch = parts[3] == "1";
                        h.LastSeen = Time.unscaledTime;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Discovery: " + e.Message);
            }
            if (!isServer) Hosts.RemoveAll(h => Time.unscaledTime - h.LastSeen > 4f);
        }

        void Ping()
        {
            var b = Encoding.UTF8.GetBytes(Req);
            var targets = new HashSet<IPAddress> { IPAddress.Broadcast, IPAddress.Loopback };
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null) continue;
                        var ip = ua.Address.GetAddressBytes();
                        var mask = ua.IPv4Mask.GetAddressBytes();
                        if (ip.Length != 4 || mask.Length != 4) continue;
                        var bc = new byte[4];
                        for (int i = 0; i < 4; i++) bc[i] = (byte)(ip[i] | ~mask[i]);
                        targets.Add(new IPAddress(bc));
                    }
                }
            }
            catch { /* auf manchen Android-Geräten nicht verfügbar */ }

            foreach (var t in targets)
            {
                try { udp.Send(b, b.Length, new IPEndPoint(t, Defs.DiscoveryPort)); } catch { }
            }
        }

        public static string LocalIPv4List()
        {
            var list = new List<string>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                            list.Add(ua.Address.ToString());
                }
            }
            catch { }
            return list.Count == 0 ? "(unbekannt)" : string.Join(", ", list);
        }
#endif
    }
}
