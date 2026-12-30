using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.Netcode;
using UnityEngine;

namespace NgoLateJoinDiff
{
    /// <summary>One thing the late client sees differently from the early client.</summary>
    public readonly struct LateJoinDifference
    {
        /// <summary>Where it is: the NetworkObject and its id, then the path to the child. Example: <c>Door#12/Panel</c>.</summary>
        public readonly string Path;

        /// <summary>What differs: <c>active</c>, <c>exists</c>, <c>BoxCollider.enabled</c>...</summary>
        public readonly string Property;

        /// <summary>Value on the early client.</summary>
        public readonly bool Early;

        /// <summary>Value on the late client.</summary>
        public readonly bool Late;

        internal LateJoinDifference(string path, string property, bool early, bool late)
        {
            Path = path;
            Property = property;
            Early = early;
            Late = late;
        }

        /// <inheritdoc/>
        public override string ToString() => $"{Path} › {Property}: early={Text(Early)} late={Text(Late)}";

        private static string Text(bool value) => value ? "true" : "false";
    }

    /// <summary>What a client that joined early and one that joined late see differently.</summary>
    public sealed class LateJoinReport
    {
        private readonly List<LateJoinDifference> m_Differences = new();

        /// <summary>Every difference found, ordered by NetworkObjectId.</summary>
        public IReadOnlyList<LateJoinDifference> Differences => m_Differences;

        /// <summary>How many NetworkObjects were compared.</summary>
        public int ComparedCount { get; private set; }

        /// <summary>How many NetworkObjects were left out: filtered out or hidden from one of the clients.</summary>
        public int SkippedCount { get; private set; }

        /// <summary>Compares every NetworkObject spawned on the server that both clients can see.</summary>
        internal static LateJoinReport Create(NetworkManager server, NetworkManager early, NetworkManager late, Predicate<NetworkObject> filter)
        {
            var report = new LateJoinReport();
            foreach (var source in server.SpawnManager.SpawnedObjectsList.OrderBy(networkObject => networkObject.NetworkObjectId))
            {
                var visible = source.IsNetworkVisibleTo(early.LocalClientId) && source.IsNetworkVisibleTo(late.LocalClientId);
                if (!visible || !filter(source))
                {
                    report.SkippedCount++;
                    continue;
                }

                report.ComparedCount++;
                report.CompareObjects($"{source.name.Replace("(Clone)", "")}#{source.NetworkObjectId}",
                    Find(early, source.NetworkObjectId), Find(late, source.NetworkObjectId));
            }

            return report;
        }

        /// <inheritdoc/>
        public override string ToString()
        {
            var text = new StringBuilder("Late-join diff: ");
            text.Append(m_Differences.Count == 1 ? "1 difference" : $"{m_Differences.Count} differences");
            text.Append($" in {ComparedCount} compared NetworkObject(s), {SkippedCount} skipped.");
            foreach (var difference in m_Differences)
            {
                text.Append("\n  ").Append(difference);
            }

            return text.ToString();
        }

        /// <summary>Compares two copies of the same object. Null means that the client doesn't have it.</summary>
        internal void CompareObjects(string path, Transform early, Transform late)
        {
            if (early == null || late == null)
            {
                Add(path, "exists", early != null, late != null);
                return;
            }

            Add(path, "active", early.gameObject.activeSelf, late.gameObject.activeSelf);
            CompareComponents<Renderer>(path, early, late, renderer => renderer.enabled);
#if NGO_LATE_JOIN_DIFF_PHYSICS
            CompareComponents<Collider>(path, early, late, collider => collider.enabled);
#endif
#if NGO_LATE_JOIN_DIFF_PHYSICS2D
            CompareComponents<Collider2D>(path, early, late, collider => collider.enabled);
#endif
            foreach (var (name, earlyChild, lateChild) in Pair(Children(early), Children(late), child => child.name))
            {
                CompareObjects($"{path}/{name}", earlyChild, lateChild);
            }
        }

        private void CompareComponents<T>(string path, Transform early, Transform late, Func<T, bool> isEnabled) where T : Component
        {
            foreach (var (name, earlyOne, lateOne) in Pair(early.GetComponents<T>(), late.GetComponents<T>(), component => component.GetType().Name))
            {
                if (earlyOne == null || lateOne == null)
                {
                    Add(path, $"{name}.exists", earlyOne != null, lateOne != null);
                }
                else
                {
                    Add(path, $"{name}.enabled", isEnabled(earlyOne), isEnabled(lateOne));
                }
            }
        }

        private void Add(string path, string property, bool early, bool late)
        {
            if (early != late)
            {
                m_Differences.Add(new LateJoinDifference(path, property, early, late));
            }
        }

        private static Transform Find(NetworkManager client, ulong networkObjectId)
        {
            return client.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out var found) && found != null ? found.transform : null;
        }

        /// <summary>Children of the same NetworkObject. A nested NetworkObject is compared on its own.</summary>
        private static IEnumerable<Transform> Children(Transform parent)
        {
            return parent.Cast<Transform>().Where(child => !child.TryGetComponent<NetworkObject>(out _));
        }

        /// <summary>
        /// Matches items by name. When siblings share a name, by order too: the second <c>Hinge</c> is <c>Hinge[1]</c> on both sides.
        /// </summary>
        private static IEnumerable<(string Name, T Early, T Late)> Pair<T>(IEnumerable<T> early, IEnumerable<T> late, Func<T, string> getName) where T : Component
        {
            var lateByName = ByName(late, getName);
            foreach (var item in ByName(early, getName))
            {
                lateByName.Remove(item.Key, out var match);
                yield return (item.Key, item.Value, match);
            }

            foreach (var item in lateByName)
            {
                yield return (item.Key, null, item.Value);
            }
        }

        private static Dictionary<string, T> ByName<T>(IEnumerable<T> items, Func<T, string> getName)
        {
            var byName = new Dictionary<string, T>();
            foreach (var item in items)
            {
                var name = getName(item);
                var key = name;
                for (var i = 1; byName.ContainsKey(key); i++)
                {
                    key = $"{name}[{i}]";
                }

                byName.Add(key, item);
            }

            return byName;
        }
    }
}
