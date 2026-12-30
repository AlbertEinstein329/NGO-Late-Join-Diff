using Unity.Netcode;
using UnityEngine;

namespace NgoLateJoinDiff.Samples.Door
{
    /// <summary>
    /// A door written the way most of us write it the first time: it only reacts to changes. A client that joins after
    /// the door was opened gets the right IsOpen value, but no change to react to, so it sees the door closed.
    /// </summary>
    public class BrokenDoor : NetworkBehaviour
    {
        public NetworkVariable<bool> IsOpen = new NetworkVariable<bool>();

        public override void OnNetworkSpawn()
        {
            IsOpen.OnValueChanged += OnIsOpenChanged;
        }

        public override void OnNetworkDespawn()
        {
            IsOpen.OnValueChanged -= OnIsOpenChanged;
        }

        private void OnIsOpenChanged(bool previous, bool current)
        {
            Show(current);
        }

        /// <summary>An open door can't be seen and doesn't block anyone.</summary>
        protected void Show(bool isOpen)
        {
            GetComponent<Renderer>().enabled = !isOpen;
            GetComponent<Collider>().enabled = !isOpen;
        }
    }
}
