using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace NgoLateJoinDiff.Samples.Door.Tests
{
    public class DoorLateJoinTests : LateJoinTest
    {
        /// <summary>The usual test: do something, let a client join late, and check that it sees the same as everyone.</summary>
        [UnityTest]
        public IEnumerator FixedDoor_LooksTheSameToALateClient()
        {
            yield return OpenDoorBeforeLateClientJoins("FixedDoor");
            AssertNoDifferences();
        }

        /// <summary>The same test on the broken door. Run it by hand to see how a failure looks.</summary>
        [UnityTest, Explicit("Fails on purpose.")]
        public IEnumerator BrokenDoor_FailsWithAReport()
        {
            yield return OpenDoorBeforeLateClientJoins("BrokenDoor");
            AssertNoDifferences();
        }

        /// <summary>Checks that the tool finds the bug: the late client sees a closed door that others walk through.</summary>
        [UnityTest]
        public IEnumerator BrokenDoor_IsCaught()
        {
            yield return OpenDoorBeforeLateClientJoins("BrokenDoor");
            Assert.That(Compare().Differences.Select(difference => $"{difference.Property} {difference.Early} {difference.Late}"),
                Is.EqualTo(new[] { "MeshRenderer.enabled False True", "BoxCollider.enabled False True" }));
        }

        private IEnumerator OpenDoorBeforeLateClientJoins(string prefabName)
        {
            var prefab = LoadPrefab(prefabName);
            yield return StartServerAndEarlyClient(prefab);
            var door = Spawn(prefab).GetComponent<BrokenDoor>();
            door.IsOpen.Value = true;
            yield return JoinLateClient();
        }
    }
}
