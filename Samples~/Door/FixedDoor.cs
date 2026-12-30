namespace NgoLateJoinDiff.Samples.Door
{
    /// <summary>The same door, with the missing line.</summary>
    public class FixedDoor : BrokenDoor
    {
        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            Show(IsOpen.Value);
        }
    }
}
