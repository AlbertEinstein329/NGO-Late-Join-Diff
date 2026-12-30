using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace NgoLateJoinDiff
{
    /// <summary>
    /// Carries messages between NetworkManagers that live in the same process: no sockets, no ports, no packet loss.
    /// </summary>
    [AddComponentMenu("")]
    [DefaultExecutionOrder(-32000)]
    internal sealed class InProcessTransport : NetworkTransport
    {
        private readonly Queue<(NetworkEvent Type, ulong From, byte[] Payload)> m_Inbox = new();
        // The server knows each client by its transport id. A client only knows the server.
        private readonly Dictionary<ulong, InProcessTransport> m_Peers = new();
        private NetworkManager m_NetworkManager;
        private ulong m_Id;
        private ulong m_LastClientId;

        /// <summary>The server's transport, or null if this one is the server's.</summary>
        public InProcessTransport Server { get; set; }

        public override ulong ServerClientId => 0;

        public override void Initialize(NetworkManager networkManager = null)
        {
            m_NetworkManager = networkManager;
        }

        public override bool StartServer()
        {
            m_NetworkManager.NetworkTickSystem.Tick += m_NetworkManager.SetSingleton;
            return true;
        }

        public override bool StartClient()
        {
            m_NetworkManager.NetworkTickSystem.Tick += m_NetworkManager.SetSingleton;
            m_Id = ++Server.m_LastClientId;
            m_Peers[ServerClientId] = Server;
            Server.m_Peers[m_Id] = this;
            m_Inbox.Enqueue((NetworkEvent.Connect, ServerClientId, null));
            Server.m_Inbox.Enqueue((NetworkEvent.Connect, m_Id, null));
            return true;
        }

        public override void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery networkDelivery)
        {
            if (m_Peers.TryGetValue(clientId, out var peer))
            {
                peer.m_Inbox.Enqueue((NetworkEvent.Data, m_Id, payload.ToArray()));
            }
        }

        public override NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload, out float receiveTime)
        {
            // NetworkManager.Singleton can only hold one of the three instances. NGO polls right before it runs an
            // instance's message handlers, so switching here (and on every network tick) lets the game code they call
            // (OnNetworkSpawn, OnValueChanged, RPCs...) find the instance it is running on.
            m_NetworkManager.SetSingleton();

            receiveTime = Time.realtimeSinceStartup;
            if (!m_Inbox.TryDequeue(out var next))
            {
                clientId = 0;
                payload = default;
                return NetworkEvent.Nothing;
            }

            clientId = next.From;
            payload = next.Payload == null ? default : new ArraySegment<byte>(next.Payload);
            return next.Type;
        }

        public override void DisconnectRemoteClient(ulong clientId) => Disconnect(clientId);

        public override void DisconnectLocalClient() => Disconnect(ServerClientId);

        public override ulong GetCurrentRtt(ulong clientId) => 0;

        public override void Shutdown()
        {
            foreach (var peerId in m_Peers.Keys.ToArray())
            {
                Disconnect(peerId);
            }

            m_Inbox.Clear();
        }

        private void Disconnect(ulong peerId)
        {
            if (m_Peers.Remove(peerId, out var peer) && peer.m_Peers.Remove(m_Id))
            {
                peer.m_Inbox.Enqueue((NetworkEvent.Disconnect, m_Id, null));
            }
        }

        private void FixedUpdate() => RestoreSingleton();

        private void Update() => RestoreSingleton();

        /// <summary>Outside network callbacks, NetworkManager.Singleton is always the server.</summary>
        private void RestoreSingleton()
        {
            if (Server is null && m_NetworkManager != null)
            {
                m_NetworkManager.SetSingleton();
            }
        }
    }
}
