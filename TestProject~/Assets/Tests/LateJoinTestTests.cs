using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;

namespace NgoLateJoinDiff.Tests
{
    /// <summary>The session with a dedicated server: which objects it compares, and what it leaves behind.</summary>
    public class LateJoinTestTests : LateJoinTest
    {
        private const string k_Lamp = "Assets/Tests/Lamp.prefab";

        [UnityTest]
        public IEnumerator ObjectOwnedByAClient_IsSkipped()
        {
            var prefab = LoadPrefab(k_Lamp);
            yield return StartServerAndEarlyClient(prefab);
            Spawn(prefab).ChangeOwnership(EarlyClient.LocalClientId);
            yield return JoinLateClient();

            Assert.That((Compare().ComparedCount, Compare().SkippedCount), Is.EqualTo((0, 1)));
            Assert.That(AssertNoDifferences, Throws.TypeOf<AssertionException>().With.Message.Contains("Nothing was compared"));
        }

        [UnityTest]
        public IEnumerator ObjectHiddenFromAClient_IsSkipped()
        {
            var prefab = LoadPrefab(k_Lamp);
            yield return StartServerAndEarlyClient(prefab);
            Spawn(prefab);
            Spawn(prefab).NetworkHide(EarlyClient.LocalClientId);
            yield return JoinLateClient();

            Assert.That((Compare().ComparedCount, Compare().SkippedCount), Is.EqualTo((1, 1)));
            AssertNoDifferences();
        }

        [UnityTest]
        public IEnumerator Singleton_IsTheInstanceThatRunsTheCallback()
        {
            Lamp.RightSingleton.Clear();
            Lamp.WrongSingleton.Clear();
            var prefab = LoadPrefab(k_Lamp);
            yield return StartServerAndEarlyClient(prefab);
            var lamp = Spawn(prefab).GetComponent<Lamp>();
            yield return JoinLateClient();
            lamp.IsLit.Value = true;
            lamp.PingRpc();
            yield return Settle();

            Assert.That(Lamp.WrongSingleton, Is.Empty);
            // Four callbacks (spawn, value changed, tick and RPC) on three instances.
            Assert.That(Lamp.RightSingleton, Has.Count.EqualTo(12));
            Assert.That(NetworkManager.Singleton, Is.SameAs(Server));
        }

        [UnityTest]
        public IEnumerator StopSession_DestroysEverything()
        {
            var prefab = LoadPrefab(k_Lamp);
            yield return StartServerAndEarlyClient(prefab);
            Spawn(prefab);
            var inactiveOnA = Spawn(prefab);
            yield return JoinLateClient();
            CopyOn(EarlyClient, inactiveOnA).gameObject.SetActive(false);
            Assert.That(FindAll<Lamp>(), Has.Length.EqualTo(6));

            yield return StopSession();

            Assert.That(FindAll<Lamp>(), Is.Empty);
            Assert.That(FindAll<NetworkManager>(), Is.Empty);
        }

        private static T[] FindAll<T>() where T : Object
        {
            return Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }
    }

    /// <summary>The session with a host, a player prefab and connection approval.</summary>
    public class LateJoinHostTests : LateJoinTest
    {
        protected override bool RunAsHost => true;

        protected override void Configure(NetworkManager networkManager)
        {
            networkManager.NetworkConfig.PlayerPrefab = LoadPrefab("Lamp");
            networkManager.NetworkConfig.ConnectionApproval = true;
            networkManager.ConnectionApprovalCallback = (_, response) =>
            {
                response.Approved = true;
                response.CreatePlayerObject = true;
            };
        }

        [UnityTest]
        public IEnumerator HostPlayer_IsCompared_AndTheOthersAreNot()
        {
            yield return StartServerAndEarlyClient();
            Server.LocalClient.PlayerObject.GetComponent<Lamp>().IsLit.Value = true;
            yield return JoinLateClient();

            var report = Compare();
            Assert.That((report.ComparedCount, report.SkippedCount), Is.EqualTo((1, 2)));
            Assert.That(report.Differences.Single().ToString(), Does.EndWith("› MeshRenderer.enabled: early=false late=true"));
        }
    }
}
