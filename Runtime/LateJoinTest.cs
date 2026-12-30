using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NgoLateJoinDiff
{
    /// <summary>
    /// Base class for Play Mode tests that check what a client sees when it joins late. It runs a server, a client that
    /// is there from the start and a client that joins at the end, all in one process, and compares both clients.
    /// </summary>
    public abstract class LateJoinTest
    {
        /// <summary>The server. It is also <c>NetworkManager.Singleton</c>, so <c>Spawn()</c> works as in your game.</summary>
        protected NetworkManager Server { get; private set; }

        /// <summary>Client A. It joins before anything happens.</summary>
        protected NetworkManager EarlyClient { get; private set; }

        /// <summary>Client B. It joins when you call <see cref="JoinLateClient"/>.</summary>
        protected NetworkManager LateClient { get; private set; }

        /// <summary>Seconds given to messages, coroutines and animations to finish. Raise it if your effects take longer.</summary>
        protected virtual float SettleSeconds => 0.5f;

        /// <summary>Seconds to wait for a client to connect before the test fails.</summary>
        protected virtual float TimeoutSeconds => 10f;

        /// <summary>Whether the server is also a player, as in games without dedicated servers.</summary>
        protected virtual bool RunAsHost => false;

        /// <summary>Called with each NetworkManager before it starts. Set here your player prefab, connection approval, tick rate...</summary>
        protected virtual void Configure(NetworkManager networkManager)
        {
        }

        /// <summary>
        /// Whether to compare this NetworkObject, given as the server's copy. By default, all but the ones that a client
        /// owns: an owner may rightly see its own object in a different way.
        /// </summary>
        protected virtual bool ShouldCompare(NetworkObject networkObject)
        {
            return networkObject.OwnerClientId != EarlyClient.LocalClientId && networkObject.OwnerClientId != LateClient.LocalClientId;
        }

        /// <summary>Starts the server and connects client A. Pass every network prefab that the test will spawn.</summary>
        protected IEnumerator StartServerAndEarlyClient(params GameObject[] networkPrefabs)
        {
            Assert.That(Application.isPlaying, "Late-join tests need Play Mode. Your test assembly can't be limited to the Editor platform.");
            m_NetworkPrefabs = networkPrefabs;
            Server = CreateNetworkManager("Server");
            Server.SetSingleton();
            Assert.That(RunAsHost ? Server.StartHost() : Server.StartServer(), Is.True, "The server didn't start.");
            EarlyClient = CreateNetworkManager("Early client");
            yield return Connect(EarlyClient);
        }

        /// <summary>Lets client A catch up, connects client B and lets it catch up too.</summary>
        protected IEnumerator JoinLateClient()
        {
            Assert.That(EarlyClient != null, $"Call {nameof(StartServerAndEarlyClient)} first.");
            yield return Settle();
            LateClient = CreateNetworkManager("Late client");
            yield return Connect(LateClient);
            yield return Settle();
        }

        /// <summary>Waits <see cref="SettleSeconds"/>. Use it when one action has to reach client A before the next one.</summary>
        protected IEnumerator Settle()
        {
            var end = Time.realtimeSinceStartup + SettleSeconds;
            for (var frame = 0; frame < 5 || Time.realtimeSinceStartup < end; frame++)
            {
                yield return null;
            }
        }

        /// <summary>Instantiates a network prefab on the server and spawns it.</summary>
        protected NetworkObject Spawn(GameObject networkPrefab)
        {
            var networkObject = Object.Instantiate(networkPrefab).GetComponent<NetworkObject>();
            networkObject.Spawn();
            return networkObject;
        }

        /// <summary>The copy that a client has of an object. Use it to act as that client, for example to send an RPC.</summary>
        protected static NetworkObject CopyOn(NetworkManager client, NetworkObject networkObject)
        {
            return client.SpawnManager.SpawnedObjects[networkObject.NetworkObjectId];
        }

        /// <summary>Compares what both clients see right now.</summary>
        protected LateJoinReport Compare()
        {
            Assert.That(LateClient != null, $"Call {nameof(JoinLateClient)} first.");
            return LateJoinReport.Create(Server, EarlyClient, LateClient, ShouldCompare);
        }

        /// <summary>Fails the test if the late client sees anything differently, or if there was nothing to compare.</summary>
        protected void AssertNoDifferences()
        {
            var report = Compare();
            if (report.ComparedCount == 0)
            {
                Assert.Fail($"Nothing was compared, so this test proves nothing. {report}");
            }

            if (report.Differences.Count > 0)
            {
                Assert.Fail(report.ToString());
            }

            Debug.Log(report);
        }

        /// <summary>Finds a prefab by its path (<c>Assets/Door.prefab</c>) or by its name (<c>Door</c>). Editor only.</summary>
        protected static GameObject LoadPrefab(string pathOrName)
        {
#if UNITY_EDITOR
            var paths = new[] { pathOrName };
            if (!pathOrName.EndsWith(".prefab"))
            {
                paths = UnityEditor.AssetDatabase.FindAssets($"{pathOrName} t:Prefab").Select(UnityEditor.AssetDatabase.GUIDToAssetPath)
                    .Where(path => System.IO.Path.GetFileNameWithoutExtension(path) == pathOrName).ToArray();
                Assert.That(paths, Has.Length.EqualTo(1), $"Expected one prefab named '{pathOrName}'. Pass the path instead.");
            }

            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(paths[0]);
            Assert.That(prefab != null, $"There is no prefab at '{paths[0]}'.");
            return prefab;
#else
            throw new NotSupportedException($"{nameof(LoadPrefab)} only works in the Editor.");
#endif
        }

        /// <summary>Stops the three NetworkManagers and destroys what they spawned. The test runner calls it after each test.</summary>
        [UnityTearDown]
        public IEnumerator StopSession()
        {
            var managers = new[] { LateClient, EarlyClient, Server }.Where(manager => manager != null).ToArray();
            var inactive = managers.Where(manager => manager.SpawnManager != null)
                .SelectMany(manager => manager.SpawnManager.SpawnedObjectsList)
                .Where(networkObject => networkObject != null && !networkObject.gameObject.activeInHierarchy).ToArray();
            foreach (var manager in managers)
            {
                manager.Shutdown();
            }

            // NGO leaves inactive objects behind when it shuts down, and only lets clients destroy them while it is doing so.
            foreach (var networkObject in inactive.Where(networkObject => networkObject != null))
            {
                Object.DestroyImmediate(networkObject.gameObject);
            }

            yield return WaitUntil(() => managers.All(manager => !manager.IsListening), () => "The session didn't shut down.");
            foreach (var manager in managers)
            {
                Object.Destroy(manager.gameObject);
            }

            yield return null;
        }

        private IReadOnlyList<GameObject> m_NetworkPrefabs;

        private NetworkManager CreateNetworkManager(string name)
        {
            var gameObject = new GameObject($"{name} (NGO Late-Join Diff)");
            var transport = gameObject.AddComponent<InProcessTransport>();
            transport.Server = Server == null ? null : (InProcessTransport)Server.NetworkConfig.NetworkTransport;

            var manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            Configure(manager);
            manager.NetworkConfig.NetworkTransport = transport;
            // The three instances share the scenes that this process has loaded, so there is nothing to synchronize.
            manager.NetworkConfig.EnableSceneManagement = false;
            foreach (var networkPrefab in m_NetworkPrefabs)
            {
                manager.AddNetworkPrefab(networkPrefab);
            }

            return manager;
        }

        private IEnumerator Connect(NetworkManager client)
        {
            Assert.That(client.StartClient(), Is.True, $"{client.name} didn't start.");
            yield return WaitUntil(() => client.IsConnectedClient, () => $"{client.name} didn't connect. {client.DisconnectReason}");
        }

        private IEnumerator WaitUntil(Func<bool> condition, Func<string> getFailure)
        {
            var end = Time.realtimeSinceStartup + TimeoutSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end)
                {
                    Assert.Fail(getFailure());
                }

                yield return null;
            }
        }
    }
}
