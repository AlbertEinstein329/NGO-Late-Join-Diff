using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NgoLateJoinDiff.Tests
{
    /// <summary>A lamp with a late-join bug. It also notes which instance NetworkManager.Singleton is in each callback.</summary>
    public class Lamp : NetworkBehaviour
    {
        public static readonly HashSet<string> RightSingleton = new();
        public static readonly HashSet<string> WrongSingleton = new();

        public NetworkVariable<bool> IsLit = new();

        public override void OnNetworkSpawn()
        {
            Note(nameof(OnNetworkSpawn));
            IsLit.OnValueChanged += OnIsLitChanged;
            NetworkManager.NetworkTickSystem.Tick += OnTick;
        }

        public override void OnNetworkDespawn()
        {
            IsLit.OnValueChanged -= OnIsLitChanged;
            NetworkManager.NetworkTickSystem.Tick -= OnTick;
        }

        [Rpc(SendTo.Everyone)]
        public void PingRpc() => Note(nameof(PingRpc));

        private void OnTick() => Note(nameof(OnTick));

        private void OnIsLitChanged(bool wasLit, bool isLit)
        {
            Note(nameof(OnIsLitChanged));
            GetComponent<Renderer>().enabled = !isLit;
        }

        private void Note(string callback)
        {
            var notes = NetworkManager.Singleton == NetworkManager ? RightSingleton : WrongSingleton;
            notes.Add($"{callback} on {NetworkManager.name}");
        }
    }
}
