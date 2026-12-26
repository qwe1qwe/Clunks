using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;

namespace Clunks
{
    /// <summary>
    /// Dünne Schicht über Netcode for GameObjects. Es werden bewusst keine NetworkObjects/Prefabs
    /// genutzt, sondern nur Named Messages – dadurch braucht das Projekt keinerlei Szenen- oder
    /// Prefab-Setup, und der Host ist voll autoritativ.
    /// </summary>
    public class Net : MonoBehaviour
    {
        const string Channel = "SB";

        public NetworkManager NM { get; private set; }
        UnityTransport utp;        // LAN / direkte IP
        UnityTransport relayUtp;   // Online über Unity Relay (eigene Komponente, damit LAN danach wieder normal läuft)

        public Action<ulong, byte[]> ServerReceived;      // Server: Nachricht von Client
        public Action<byte[]> ClientReceived;             // Client: Nachricht vom Server
        public Action<ulong> ServerClientConnected;
        public Action<ulong> ServerClientDisconnected;
        public Action ClientConnected;
        public Action<string> ClientDisconnected;

        void Awake()
        {
            var go = new GameObject("NetworkManager");
            DontDestroyOnLoad(go);
            utp = go.AddComponent<UnityTransport>();
            NM = go.AddComponent<NetworkManager>();
            if (NM.NetworkConfig == null) NM.NetworkConfig = new NetworkConfig();
            NM.NetworkConfig.NetworkTransport = utp;
            NM.NetworkConfig.EnableSceneManagement = false;
            NM.NetworkConfig.ConnectionApproval = false;
            utp.MaxConnectAttempts = 10;
            utp.ConnectTimeoutMS = 1000;
            var rgo = new GameObject("RelayTransport");
            DontDestroyOnLoad(rgo);
            relayUtp = rgo.AddComponent<UnityTransport>();
            relayUtp.UseWebSockets = UseWss;
            NM.OnClientConnectedCallback += OnConnected;
            NM.OnClientDisconnectCallback += OnDisconnected;
        }

        bool offline;

        public bool IsServer => offline || (NM != null && NM.IsServer);
        public bool IsClient => offline || (NM != null && NM.IsClient);
        public bool Active => offline || (NM != null && (NM.IsServer || NM.IsClient));
        public bool Busy => NM != null && NM.ShutdownInProgress;
        public bool Offline => offline;
        public ulong LocalId => offline ? 0UL : (NM != null ? NM.LocalClientId : 0UL);

        /// <summary>Hot-Seat ohne jedes Netzwerk (funktioniert auch im Browser).</summary>
        public void StartOffline() { offline = true; }

        public bool StartHost(ushort port)
        {
            try
            {
                NM.NetworkConfig.NetworkTransport = utp;
                utp.SetConnectionData("127.0.0.1", port, "0.0.0.0");
                if (!NM.StartHost()) return false;
                Register();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("StartHost: " + e.Message);
                return false;
            }
        }

        public bool StartClient(string ip, ushort port)
        {
            try
            {
                NM.NetworkConfig.NetworkTransport = utp;
                utp.SetConnectionData(ip, port);
                if (!NM.StartClient()) return false;
                Register();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("StartClient: " + e.Message);
                return false;
            }
        }

        // ---------------- Online über Unity Relay (Join-Code, kein eigener Server) ----------------

        static async Task EnsureServices()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        static readonly bool UseWss = true;   // Browser: nur WebSockets möglich
#else
        static readonly bool UseWss = false;
#endif

        static RelayServerEndpoint PickEndpoint(List<RelayServerEndpoint> eps)
        {
            if (UseWss) foreach (var e in eps) if (e.ConnectionType == "wss") return e;
            foreach (var e in eps) if (e.ConnectionType == "dtls") return e;
            foreach (var e in eps) if (e.ConnectionType == "udp") return e;
            return eps[0];
        }

        /// <summary>Startet einen Online-Host und liefert den Join-Code (null bei Fehler).</summary>
        public async Task<string> StartRelayHost(int maxClients)
        {
            await EnsureServices();
            Allocation alloc = await RelayService.Instance.CreateAllocationAsync(maxClients);
            string code = await RelayService.Instance.GetJoinCodeAsync(alloc.AllocationId);
            var ep = PickEndpoint(alloc.ServerEndpoints);
            var data = new RelayServerData(ep.Host, (ushort)ep.Port, alloc.AllocationIdBytes,
                alloc.ConnectionData, alloc.ConnectionData, alloc.Key, ep.Secure, UseWss);
            relayUtp.SetRelayServerData(data);
            NM.NetworkConfig.NetworkTransport = relayUtp;
            if (!NM.StartHost()) return null;
            Register();
            return code;
        }

        public async Task<bool> StartRelayClient(string joinCode)
        {
            await EnsureServices();
            JoinAllocation j = await RelayService.Instance.JoinAllocationAsync(joinCode.Trim().ToUpperInvariant());
            var ep = PickEndpoint(j.ServerEndpoints);
            var data = new RelayServerData(ep.Host, (ushort)ep.Port, j.AllocationIdBytes,
                j.ConnectionData, j.HostConnectionData, j.Key, ep.Secure, UseWss);
            relayUtp.SetRelayServerData(data);
            NM.NetworkConfig.NetworkTransport = relayUtp;
            if (!NM.StartClient()) return false;
            Register();
            return true;
        }

        void Register()
        {
            NM.CustomMessagingManager.RegisterNamedMessageHandler(Channel, OnNamed);
        }

        public void Shutdown()
        {
            if (offline) { offline = false; return; }
            if (NM == null) return;
            if (!NM.IsServer && !NM.IsClient) return;
            try { NM.CustomMessagingManager?.UnregisterNamedMessageHandler(Channel); } catch { }
            NM.Shutdown();
        }

        void OnNamed(ulong sender, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int len);
            if (len < 0 || len > (1 << 22)) return;
            var buf = new byte[len];
            reader.ReadBytesSafe(ref buf, len);
            if (NM.IsServer) ServerReceived?.Invoke(sender, buf);
            else ClientReceived?.Invoke(buf);
        }

        /// <summary>
        /// fast = Zustandsdaten, bei denen nur das Neueste zählt (Snapshots, Eingaben): unzuverlässig-sequenziert,
        /// damit sich bei hohem Ping keine Warteschlange alter Pakete aufstaut. Große Pakete gehen weiter zuverlässig.
        /// </summary>
        const int FastMaxBytes = 1100;

        void Send(ulong target, byte[] data, bool fast = false)
        {
            var cmm = NM.CustomMessagingManager;
            if (cmm == null) return;
            var delivery = fast && data.Length <= FastMaxBytes ? NetworkDelivery.UnreliableSequenced : NetworkDelivery.ReliableFragmentedSequenced;
            using (var w = new FastBufferWriter(data.Length + 16, Allocator.Temp))
            {
                int len = data.Length;
                w.WriteValueSafe(len);
                w.WriteBytesSafe(data, len);
                cmm.SendNamedMessage(Channel, target, w, delivery);
            }
        }

        /// <summary>Auf dem Host wird direkt lokal zugestellt.</summary>
        public void SendToServer(byte[] data, bool fast = false)
        {
            if (!Active) return;
            if (offline) { ServerReceived?.Invoke(0UL, data); return; }
            if (NM.IsServer) ServerReceived?.Invoke(NM.LocalClientId, data);
            else Send(NetworkManager.ServerClientId, data, fast);
        }

        /// <summary>Ping zum Host in ms (nur als Mitspieler, sonst -1).</summary>
        public int PingMs
        {
            get
            {
                if (offline || NM == null || NM.IsServer || !NM.IsClient) return -1;
                try { return (int)NM.NetworkConfig.NetworkTransport.GetCurrentRtt(NetworkManager.ServerClientId); }
                catch { return -1; }
            }
        }

        public void SendToClient(ulong id, byte[] data, bool fast = false)
        {
            if (offline || !IsServer || !IsConnected(id) || id == NM.LocalClientId) return;
            Send(id, data, fast);
        }

        public void BroadcastToRemote(byte[] data, bool fast = false)
        {
            if (offline || !IsServer) return;
            var ids = NM.ConnectedClientsIds;
            for (int i = 0; i < ids.Count; i++)
                if (ids[i] != NM.LocalClientId) Send(ids[i], data, fast);
        }

        public bool IsConnected(ulong id)
        {
            if (offline) return id == 0UL;
            if (!IsServer) return false;
            if (id == NM.LocalClientId) return true;
            var ids = NM.ConnectedClientsIds;
            for (int i = 0; i < ids.Count; i++) if (ids[i] == id) return true;
            return false;
        }

        void OnConnected(ulong id)
        {
            if (NM.IsServer)
            {
                if (id != NM.LocalClientId) ServerClientConnected?.Invoke(id);
            }
            else if (id == NM.LocalClientId)
            {
                ClientConnected?.Invoke();
            }
        }

        void OnDisconnected(ulong id)
        {
            if (NM.IsServer)
            {
                if (id != NM.LocalClientId) ServerClientDisconnected?.Invoke(id);
            }
            else
            {
                string reason = NM.DisconnectReason;
                ClientDisconnected?.Invoke(string.IsNullOrEmpty(reason) ? "Verbindung zum Host getrennt." : reason);
            }
        }
    }
}
