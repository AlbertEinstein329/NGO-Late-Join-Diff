# NGO Late-Join Diff

**English** · [Español](README.es.md)

Finds what a client that joins late sees differently, in games made with Unity's Netcode for GameObjects (NGO) 2.x.

Someone opens a door and everyone walks through it. Then a friend joins the match, and for them the door is still closed. This bug is easy to write, because NGO doesn't call `OnValueChanged` for the values that a client receives when it joins ([#3186](https://github.com/Unity-Technologies/com.unity.netcode.gameobjects/issues/3186)). It is also easy to miss, because you only see it if somebody joins at the right moment.

This package joins at the right moment for you. Inside a normal Play Mode test, it runs a server, a client A and a client B that joins late, all in one process, and lists what A and B see differently on each NetworkObject:

```
Late-join diff: 2 differences in 1 compared NetworkObject(s), 0 skipped.
  BrokenDoor#1 › MeshRenderer.enabled: early=false late=true
  BrokenDoor#1 › BoxCollider.enabled: early=false late=true
```

> **Status: 0.1.0, a prototype.** It only compares whether each object is active and whether its renderers and colliders are enabled. It has been compiled against Unity 6000.0 and run with the real code of NGO 2.0.0, 2.4.4, 2.7.0, 2.11.2, 2.13.3 and 2.14.0 on a stand-in for the Unity engine, but **not yet inside the Unity Editor**. If it fails in yours, please [open an issue](https://github.com/AlbertEinstein329/NGO-Late-Join-Diff/issues/new).

## Install

You need Unity 6 (6000.0 or newer) and NGO 2.x.

1. Open the Package Manager.
2. Choose **+ > Install package from git URL**.
3. Paste this and press **Install**:

```
https://github.com/AlbertEinstein329/NGO-Late-Join-Diff.git
```

It adds nothing to your builds: Unity leaves test assemblies out of them.

## See it find a bug

1. In the Package Manager, select **NGO Late-Join Diff**, open its **Samples** tab and import **Door**.
2. Open **Window > General > Test Runner** and go to the **PlayMode** tab.
3. Select `BrokenDoor_FailsWithAReport` and press **Run Selected**. It fails on purpose, with the report above. **Run All** skips it.

[`BrokenDoor.cs`](Samples~/Door/BrokenDoor.cs) only reacts to changes. [`FixedDoor.cs`](Samples~/Door/FixedDoor.cs) is the same door with the missing line, and its test passes.

NGO adds the sample's two prefabs to your `DefaultNetworkPrefabs` list. Delete the sample when you are done with it and they go away.

## Test your own prefab

1. In the Project window, right-click and choose **Create > Testing > Tests Assembly Folder**.
2. Select the assembly definition that Unity creates in that folder. Under **Assembly Definition References**, add `NgoLateJoinDiff`, `Unity.Netcode.Runtime` and the assembly of your game. Press **Apply**.
3. Create a script in that folder with a test like this one:

```csharp
using System.Collections;
using NgoLateJoinDiff;
using UnityEngine.TestTools;

public class ChestLateJoinTests : LateJoinTest
{
    [UnityTest]
    public IEnumerator OpenChest()
    {
        var prefab = LoadPrefab("Chest");
        yield return StartServerAndEarlyClient(prefab);

        // Do here what happens in your game before the late client joins.
        var chest = Spawn(prefab).GetComponent<Chest>();
        chest.IsOpen.Value = true;

        yield return JoinLateClient();
        AssertNoDifferences();
    }
}
```

4. Run it in the Test Runner, in the **PlayMode** tab.

**My scripts have no assembly definition.** Then a test can't use your classes, because Unity keeps them in `Assembly-CSharp`. Create an assembly definition in your scripts folder, or call your code by name: `Spawn(prefab).SendMessage("Open")`.

**How to read a difference.** `early` is client A and `late` is client B. If B is the one that is wrong, apply the current value in `OnNetworkSpawn`, as `FixedDoor` does. If A is wrong, the bug is in the code that reacts to the change.

### Other things you can do

| To... | Write |
|---|---|
| Use several prefabs (pass every one that will be spawned) | `yield return StartServerAndEarlyClient(chestPrefab, keyPrefab);` |
| Act as client A, for example to send an RPC | `CopyOn(EarlyClient, chest.NetworkObject).GetComponent<Chest>().OpenRpc();` |
| Let a change reach client A before you make the next one | `yield return Settle();` |
| Give slow effects or animations more time | `protected override float SettleSeconds => 2f;` |
| Run a host instead of a dedicated server | `protected override bool RunAsHost => true;` |
| Set your player prefab, connection approval, tick rate... | `protected override void Configure(NetworkManager networkManager)` |
| Leave out objects that are meant to look different | `protected override bool ShouldCompare(NetworkObject networkObject)` |
| Look at the differences yourself | `Compare().Differences` |

Objects owned by client A or B are left out unless you override `ShouldCompare`, because an owner may rightly see its own object differently.

### In CI

These are ordinary Play Mode tests, so they run anywhere your Unity tests run. With [GameCI](https://game.ci/docs/github/test-runner) on GitHub Actions, after [adding your Unity licence](https://game.ci/docs/github/activation) as secrets:

```yaml
- uses: actions/checkout@v6
- uses: game-ci/unity-test-runner@v4
  env:
    UNITY_LICENSE: ${{ secrets.UNITY_LICENSE }}
    UNITY_EMAIL: ${{ secrets.UNITY_EMAIL }}
    UNITY_PASSWORD: ${{ secrets.UNITY_PASSWORD }}
  with:
    testMode: playmode
```

## What it has found so far

- **Boss Room, Unity's co-op sample.** Hit a portal crystal without breaking it: the players who are already in see it shatter, but the server and anyone who joins later still have it whole. [`Breakable.cs`](https://github.com/Unity-Technologies/com.unity.multiplayer.samples.coop/blob/1299ba4fc97d83b634e7d32a86c438ba668d7f9c/Assets/Scripts/Gameplay/GameplayObjects/Breakable.cs#L151) plays the break effect whenever the crystal loses health, not only when it reaches 0. Found by running Boss Room's own scripts and crystal prefab, with stand-ins for its model and its broken pieces.
- **The door example in NGO's documentation, up to NGO 2.11.** Clients that join late see an open door as closed. Unity rewrote the example in 2.12, and the new one passes.

## Limits

- **Not compared yet:** position, Animator, UI (`Canvas`, `Image`) and the fields of your own scripts.
- **Only objects that are spawned during the test**, by the test or by your game's code. NGO's scene management is off, so objects placed in a scene are not compared.
- **The test starts in an empty scene.** If your prefab needs a manager or a camera, create it first.
- **The three copies share one process.** The server's, A's and B's copies of an object sit in the same place of the same physics world, and share your static fields and singletons.
- **`NetworkManager.Singleton`** is the right instance inside NGO's callbacks (`OnNetworkSpawn`, `OnValueChanged`, RPCs, ticks). In `Update` and in coroutines it is always the server, so use the `NetworkManager` property of your NetworkBehaviour there.
- **Not every difference is a bug.** You may want late clients to see something else, such as an object already broken instead of breaking.
- **Client-server on NGO 2.x only.** Distributed Authority and NGO 3.x are not supported.

## Did you try it?

Please [tell me what happened](https://github.com/AlbertEinstein329/NGO-Late-Join-Diff/issues/new?title=I%20tried%20it&body=Unity%20version%3A%0ANGO%20version%3A%0AWhat%20it%20found%20%28or%20did%20not%20find%29%3A%0A), even if it found nothing. That decides whether this project goes on.

To work on the package itself, open `TestProject~` in Unity and run its PlayMode tests.

## Licence

[MIT](LICENSE). This project is not affiliated with Unity Technologies.
