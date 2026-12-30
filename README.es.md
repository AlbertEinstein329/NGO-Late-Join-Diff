# NGO Late-Join Diff

[English](README.md) · **Español**

Encuentra lo que un cliente que entra tarde ve distinto, en juegos hechos con Netcode for GameObjects (NGO) 2.x de Unity.

Alguien abre una puerta y todos pasan por ella. Después entra un amigo a la partida y para él la puerta sigue cerrada. Es un fallo fácil de escribir, porque NGO no llama a `OnValueChanged` con los valores que un cliente recibe al entrar ([#3186](https://github.com/Unity-Technologies/com.unity.netcode.gameobjects/issues/3186)). También es fácil que se te pase, porque solo se ve si alguien entra en el momento justo.

Este paquete entra en el momento justo por ti. Dentro de un test normal de Play Mode, levanta un servidor, un cliente A y un cliente B que entra tarde, todo en un mismo proceso, y lista qué ven distinto A y B en cada NetworkObject:

```
Late-join diff: 2 differences in 1 compared NetworkObject(s), 0 skipped.
  BrokenDoor#1 › MeshRenderer.enabled: early=false late=true
  BrokenDoor#1 › BoxCollider.enabled: early=false late=true
```

> **Estado: 0.1.0, un prototipo.** Solo compara si cada objeto está activo y si sus renderers y colliders están habilitados. Se ha compilado contra Unity 6000.0 y se ha ejecutado con el código real de NGO 2.0.0, 2.4.4, 2.7.0, 2.11.2, 2.13.3 y 2.14.0 sobre un sustituto del motor de Unity, pero **todavía no dentro del Editor de Unity**. Si falla en el tuyo, por favor [abre un issue](https://github.com/AlbertEinstein329/NGO-Late-Join-Diff/issues/new).

## Instalación

Necesitas Unity 6 (6000.0 o posterior) y NGO 2.x.

1. Abre el Package Manager.
2. Elige **+ > Install package from git URL**.
3. Pega esto y pulsa **Install**:

```
https://github.com/AlbertEinstein329/NGO-Late-Join-Diff.git
```

No añade nada a tus builds: Unity deja fuera de ellos los assemblies de test.

## Míralo encontrar un fallo

1. En el Package Manager, selecciona **NGO Late-Join Diff**, abre su pestaña **Samples** e importa **Door**.
2. Abre **Window > General > Test Runner** y ve a la pestaña **PlayMode**.
3. Selecciona `BrokenDoor_FailsWithAReport` y pulsa **Run Selected**. Falla a propósito, con el informe de arriba. **Run All** se lo salta.

[`BrokenDoor.cs`](Samples~/Door/BrokenDoor.cs) solo reacciona a los cambios. [`FixedDoor.cs`](Samples~/Door/FixedDoor.cs) es la misma puerta con la línea que faltaba, y su test pasa.

NGO añade los dos prefabs del ejemplo a tu lista `DefaultNetworkPrefabs`. Borra el ejemplo cuando termines con él y desaparecen.

## Prueba tu propio prefab

1. En la ventana Project, haz clic derecho y elige **Create > Testing > Tests Assembly Folder**.
2. Selecciona el assembly definition que Unity crea en esa carpeta. En **Assembly Definition References**, añade `NgoLateJoinDiff`, `Unity.Netcode.Runtime` y el assembly de tu juego. Pulsa **Apply**.
3. Crea en esa carpeta un script con un test como este:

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

        // Haz aquí lo que pasa en tu juego antes de que entre el cliente tardío.
        var chest = Spawn(prefab).GetComponent<Chest>();
        chest.IsOpen.Value = true;

        yield return JoinLateClient();
        AssertNoDifferences();
    }
}
```

4. Ejecútalo en el Test Runner, en la pestaña **PlayMode**.

**Mis scripts no tienen assembly definition.** Entonces un test no puede usar tus clases, porque Unity las guarda en `Assembly-CSharp`. Crea un assembly definition en tu carpeta de scripts, o llama a tu código por su nombre: `Spawn(prefab).SendMessage("Open")`.

**Cómo leer una diferencia.** `early` es el cliente A y `late` es el cliente B. Si el que está mal es B, aplica el valor actual en `OnNetworkSpawn`, como hace `FixedDoor`. Si el que está mal es A, el fallo está en el código que reacciona al cambio.

### Otras cosas que puedes hacer

| Para... | Escribe |
|---|---|
| Usar varios prefabs (pasa todos los que se vayan a crear) | `yield return StartServerAndEarlyClient(chestPrefab, keyPrefab);` |
| Actuar como el cliente A, por ejemplo para enviar un RPC | `CopyOn(EarlyClient, chest.NetworkObject).GetComponent<Chest>().OpenRpc();` |
| Dejar que un cambio llegue al cliente A antes de hacer el siguiente | `yield return Settle();` |
| Dar más tiempo a efectos o animaciones lentos | `protected override float SettleSeconds => 2f;` |
| Usar un host en lugar de un servidor dedicado | `protected override bool RunAsHost => true;` |
| Poner tu prefab de jugador, la aprobación de conexiones, el tick rate... | `protected override void Configure(NetworkManager networkManager)` |
| Dejar fuera objetos que deben verse distintos | `protected override bool ShouldCompare(NetworkObject networkObject)` |
| Mirar tú las diferencias | `Compare().Differences` |

Los objetos cuyo dueño es el cliente A o el B se dejan fuera si no sobrescribes `ShouldCompare`, porque es normal que un dueño vea su propio objeto de otra forma.

### En CI

Son tests normales de Play Mode, así que funcionan donde ya funcionen tus tests de Unity. Con [GameCI](https://game.ci/docs/github/test-runner) en GitHub Actions, después de [añadir tu licencia de Unity](https://game.ci/docs/github/activation) como secrets:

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

## Lo que ha encontrado hasta ahora

- **Boss Room, el ejemplo cooperativo de Unity.** Golpea un cristal de portal sin romperlo: los jugadores que ya estaban lo ven hacerse pedazos, pero el servidor y quien entre después lo tienen entero. [`Breakable.cs`](https://github.com/Unity-Technologies/com.unity.multiplayer.samples.coop/blob/1299ba4fc97d83b634e7d32a86c438ba668d7f9c/Assets/Scripts/Gameplay/GameplayObjects/Breakable.cs#L151) muestra la rotura cada vez que el cristal pierde vida, no solo cuando llega a 0. Se encontró ejecutando los scripts y el prefab del cristal de Boss Room, con sustitutos para su modelo y sus pedazos.
- **El ejemplo de la puerta de la documentación de NGO, hasta NGO 2.11.** Los clientes que entran tarde ven cerrada una puerta abierta. Unity reescribió el ejemplo en la 2.12, y el nuevo pasa.

## Límites

- **Aún no compara:** posición, Animator, UI (`Canvas`, `Image`) ni los campos de tus propios scripts.
- **Solo objetos creados con `Spawn` durante el test**, por el test o por el código de tu juego. La gestión de escenas de NGO está apagada, así que los objetos colocados en una escena no se comparan.
- **El test empieza en una escena vacía.** Si tu prefab necesita un manager o una cámara, créalos antes.
- **Las tres copias comparten un proceso.** Las copias de un objeto del servidor, de A y de B están en el mismo sitio del mismo mundo físico, y comparten tus campos estáticos y tus singletons.
- **`NetworkManager.Singleton`** es la instancia correcta dentro de los callbacks de NGO (`OnNetworkSpawn`, `OnValueChanged`, RPCs, ticks). En `Update` y en corrutinas es siempre el servidor, así que usa ahí la propiedad `NetworkManager` de tu NetworkBehaviour.
- **No toda diferencia es un fallo.** Puede que quieras que un cliente tardío vea otra cosa, como un objeto ya roto en lugar de rompiéndose.
- **Solo cliente-servidor con NGO 2.x.** No funciona con Distributed Authority ni con NGO 3.x.

## ¿Lo has probado?

Por favor, [cuéntame qué pasó](https://github.com/AlbertEinstein329/NGO-Late-Join-Diff/issues/new?title=Lo%20he%20probado&body=Versi%C3%B3n%20de%20Unity%3A%0AVersi%C3%B3n%20de%20NGO%3A%0AQu%C3%A9%20encontr%C3%B3%20%28o%20no%20encontr%C3%B3%29%3A%0A), aunque no haya encontrado nada. De eso depende que este proyecto siga.

Para trabajar en el propio paquete, abre `TestProject~` en Unity y ejecuta sus tests de PlayMode.

## Licencia

[MIT](LICENSE). Este proyecto no está afiliado a Unity Technologies.
