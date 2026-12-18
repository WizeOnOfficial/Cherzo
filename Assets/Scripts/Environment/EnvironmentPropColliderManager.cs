using System.Collections.Generic;
using UnityEngine;
using DefaultNamespace;

namespace GameDevelopmentProject.Environment
{
    /// <summary>
    /// Automatically generates fitted MeshColliders (when readable) or interactable-safe BoxColliders
    /// for all environment furniture, props, tables, cabinets, and machines across facility rooms.
    /// Guarantees zero overlap with Player spawn and preserves unobstructed raycast/pickup clearance
    /// around every IInteractable (e.g., IDCard on bench, terminals, switches, quest items).
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    public class EnvironmentPropColliderManager : MonoBehaviour
    {
        [Header("Room Root GameObjects")]
        [SerializeField] private GameObject[] roomRoots;

        [Header("Configuration")]
        [SerializeField] private bool autoGenerateOnAwake = true;

        private GameObject proxyContainer;

        private void Awake()
        {
            if (autoGenerateOnAwake)
            {
                GenerateAllPropColliders();
            }
        }

        private void OnDestroy()
        {
            if (proxyContainer != null)
            {
                Destroy(proxyContainer);
                proxyContainer = null;
            }
        }

        [ContextMenu("Generate Colliders Now")]
        public void GenerateAllPropColliders()
        {
            if (proxyContainer != null)
            {
                if (Application.isPlaying) Destroy(proxyContainer);
                else DestroyImmediate(proxyContainer);
                proxyContainer = null;
            }

            EnsureRoomRoots();

            var playerScript = Object.FindFirstObjectByType<PlayerInputScript>();
            bool hasSpawnBounds = playerScript != null;
            Bounds spawnBounds = hasSpawnBounds
                ? new Bounds(playerScript.transform.position, new Vector3(1.2f, 2.2f, 1.2f))
                : default;

            List<Bounds> interactableBounds = CollectInteractableClearanceBounds();
            var processedIds = new HashSet<int>();

            int meshCollidersAdded = 0;
            int boxCollidersAdded = 0;
            int proxyCollidersAdded = 0;
            int trimmedForInteractables = 0;
            int totalRoomsProcessed = 0;

            foreach (var room in roomRoots)
            {
                if (room == null) continue;
                totalRoomsProcessed++;

                int roomColliders = 0;
                var meshFilters = room.GetComponentsInChildren<MeshFilter>(true);
                foreach (var mf in meshFilters)
                {
                    if (mf == null) continue;
                    if (!processedIds.Add(mf.gameObject.GetInstanceID())) continue;

                    if (TryAddPropCollider(
                        mf.gameObject,
                        hasSpawnBounds,
                        spawnBounds,
                        interactableBounds,
                        ref meshCollidersAdded,
                        ref boxCollidersAdded,
                        ref proxyCollidersAdded,
                        ref trimmedForInteractables))
                    {
                        roomColliders++;
                    }
                }

                Debug.Log($"[EnvironmentPropColliderManager] Room '{room.name}': Added {roomColliders} prop colliders.");
            }

            Debug.Log(
                $"[EnvironmentPropColliderManager] Finished across {totalRoomsProcessed} rooms: " +
                $"{meshCollidersAdded} MeshColliders + {boxCollidersAdded} BoxColliders + {proxyCollidersAdded} ProxyBoxColliders added " +
                $"({trimmedForInteractables} trimmed to keep interactables unobstructed).");
        }

        private GameObject GetOrCreateProxyContainer()
        {
            if (proxyContainer == null)
            {
                proxyContainer = new GameObject("__GeneratedPropColliders");
                proxyContainer.transform.position = Vector3.zero;
                proxyContainer.transform.rotation = Quaternion.identity;
                proxyContainer.transform.localScale = Vector3.one;
            }
            return proxyContainer;
        }

        private static List<Bounds> CollectInteractableClearanceBounds()
        {
            var list = new List<Bounds>(64);
            var behaviours = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb == null || !(mb is IInteractable)) continue;

                Bounds b;
                if (mb.TryGetComponent(out Collider col))
                {
                    b = col.bounds;
                }
                else if (mb.TryGetComponent(out Renderer rend))
                {
                    b = rend.bounds;
                }
                else
                {
                    b = new Bounds(mb.transform.position, new Vector3(0.35f, 0.35f, 0.35f));
                }

                b.Expand(0.16f); // 0.08m clearance margin on every side
                list.Add(b);
            }
            return list;
        }

        private void EnsureRoomRoots()
        {
            if (roomRoots != null && roomRoots.Length > 0) return;

            var list = new HashSet<GameObject>();

            var mapGo = GameObject.Find("Map");
            if (mapGo != null)
            {
                foreach (Transform child in mapGo.transform)
                {
                    if (child == null) continue;
                    string cName = child.name.ToLower();
                    if (cName.Contains("tanah") || cName.Contains("tembok") || cName.Contains("pintu") ||
                        cName.Contains("atap") || cName.Contains("cherzomigrateddecor"))
                    {
                        continue;
                    }

                    list.Add(child.gameObject);
                }
            }

            string[] defaultRoomNames = new string[]
            {
                "MainLobby", "lab", "janitor", "ITCenter", "ControlPanel", "room1",
                "UASControlRoomStations", "UASLaboratoryStations"
            };

            foreach (var rName in defaultRoomNames)
            {
                var rGo = GameObject.Find(rName);
                if (rGo != null)
                {
                    list.Add(rGo);
                }
            }

            roomRoots = new GameObject[list.Count];
            list.CopyTo(roomRoots);
        }

        private static bool HasEnclosingAncestorCollider(GameObject target, Bounds targetBounds)
        {
            Transform parent = target.transform.parent;
            while (parent != null)
            {
                Collider[] cols = parent.GetComponents<Collider>();
                for (int i = 0; i < cols.Length; i++)
                {
                    Collider col = cols[i];
                    if (col == null || !col.enabled || col.isTrigger) continue;

                    Bounds cb = col.bounds;
                    if (cb.Contains(targetBounds.min) && cb.Contains(targetBounds.max))
                    {
                        return true;
                    }

                    if (cb.Contains(targetBounds.center) &&
                        cb.size.x >= targetBounds.size.x * 0.85f &&
                        cb.size.y >= targetBounds.size.y * 0.85f &&
                        cb.size.z >= targetBounds.size.z * 0.85f)
                    {
                        return true;
                    }
                }
                parent = parent.parent;
            }
            return false;
        }

        private bool TryAddPropCollider(
            GameObject target,
            bool hasSpawnBounds,
            Bounds spawnBounds,
            List<Bounds> interactableBounds,
            ref int meshCollidersAdded,
            ref int boxCollidersAdded,
            ref int proxyCollidersAdded,
            ref int trimmedForInteractables)
        {
            if (target == null) return false;

            // Only skip if THIS exact object already has a collider or belongs directly to an interactive item/station
            if (target.GetComponent<Collider>() != null)
            {
                return false;
            }

            if (target.GetComponent<IInteractable>() != null ||
                target.GetComponentInParent<IInteractable>() != null)
            {
                return false;
            }

            string nameLower = target.name.ToLower();
            if (nameLower.Contains("light") || nameLower.Contains("lampu") ||
                nameLower.Contains("trigger") || nameLower.Contains("camera") ||
                nameLower.Contains("exit") || nameLower.Contains("kabel") ||
                nameLower.Contains("cable") || nameLower.Contains("pcylinder") ||
                nameLower.Contains("psphere") || nameLower.Contains("pcube39"))
            {
                return false;
            }

            var mf = target.GetComponent<MeshFilter>();
            var mr = target.GetComponent<MeshRenderer>();
            if (mf == null || mf.sharedMesh == null || mr == null || !mr.enabled)
            {
                return false;
            }

            if (mf.sharedMesh.vertexCount < 3)
            {
                return false;
            }

            Bounds worldBounds = mr.bounds;
            Vector3 worldSize = worldBounds.size;

            if (HasEnclosingAncestorCollider(target, worldBounds))
            {
                return false;
            }

            // Skip tiny decorative items, flat floor papers/mats (keep waist-high tabletops/shelves!), overhead ceiling fixtures, and giant shells
            if (worldSize.x < 0.16f && worldSize.y < 0.16f && worldSize.z < 0.16f) return false;
            if (worldSize.y < 0.08f && worldBounds.max.y < 0.14f) return false;
            if (worldBounds.min.y > 2.35f) return false;
            if (worldSize.x > 14f || worldSize.z > 14f) return false;

            if (mf.sharedMesh.isReadable)
            {
                MeshCollider mc = target.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;

                if (hasSpawnBounds && mc.bounds.Intersects(spawnBounds))
                {
                    Destroy(mc);
                    return false;
                }

                for (int i = 0; i < interactableBounds.Count; i++)
                {
                    if (mc.bounds.Intersects(interactableBounds[i]))
                    {
                        Destroy(mc);
                        return false;
                    }
                }

                meshCollidersAdded++;
                return true;
            }

            // Non-readable mesh fallback: fitted BoxCollider (or positive-scale world proxy when parent/self scale is negative)
            // with automatic interactable top-clearance trim
            Vector3 ls = target.transform.lossyScale;
            bool hasNegativeOrDegenerateScale = ls.x <= 0.0001f || ls.y <= 0.0001f || ls.z <= 0.0001f;

            BoxCollider bc;
            GameObject colliderHost;
            int resolvedUpAxis;
            float resolvedAxisWorldY;

            if (hasNegativeOrDegenerateScale)
            {
                GameObject proxyGo = new GameObject($"Col_{target.name}");
                proxyGo.transform.SetParent(GetOrCreateProxyContainer().transform, false);
                proxyGo.layer = target.layer;
                proxyGo.transform.position = worldBounds.center;
                proxyGo.transform.rotation = Quaternion.identity;
                proxyGo.transform.localScale = Vector3.one;

                bc = proxyGo.AddComponent<BoxCollider>();
                bc.center = Vector3.zero;
                bc.size = worldBounds.size;
                colliderHost = proxyGo;
                resolvedUpAxis = 1;
                resolvedAxisWorldY = 1f;
            }
            else
            {
                bc = target.AddComponent<BoxCollider>();
                bc.center = mf.sharedMesh.bounds.center;
                bc.size = mf.sharedMesh.bounds.size;
                colliderHost = null;
                resolvedUpAxis = -1;
                resolvedAxisWorldY = 0f;
            }

            Physics.SyncTransforms();

            Object cleanupTarget = colliderHost != null ? (Object)colliderHost : bc;

            if (hasSpawnBounds && bc.bounds.Intersects(spawnBounds))
            {
                Destroy(cleanupTarget);
                return false;
            }

            bool wasTrimmed = false;
            float lowestSafeTopY = float.PositiveInfinity;
            Bounds bcBounds = bc.bounds;

            for (int i = 0; i < interactableBounds.Count; i++)
            {
                Bounds ib = interactableBounds[i];
                if (!bcBounds.Intersects(ib)) continue;

                float candidateTopY = ib.min.y - 0.06f;
                if (candidateTopY < lowestSafeTopY)
                {
                    lowestSafeTopY = candidateTopY;
                }
            }

            if (!float.IsPositiveInfinity(lowestSafeTopY))
            {
                float currentBottomY = bcBounds.min.y;
                bool canResolveUp = hasNegativeOrDegenerateScale ||
                                    TryResolveWorldUpAxis(target.transform, out resolvedUpAxis, out resolvedAxisWorldY);
                if (lowestSafeTopY - currentBottomY < 0.25f || !canResolveUp)
                {
                    Destroy(cleanupTarget);
                    return false;
                }

                float trimWorld = bcBounds.max.y - lowestSafeTopY;
                if (trimWorld > 0f)
                {
                    float scaleFactorY = Mathf.Abs(resolvedAxisWorldY);
                    float trimLocal = trimWorld / scaleFactorY;
                    Vector3 s = bc.size;
                    Vector3 c = bc.center;
                    float newAxisSize = s[resolvedUpAxis] - trimLocal;
                    if (newAxisSize <= 0.04f)
                    {
                        Destroy(cleanupTarget);
                        return false;
                    }

                    float shiftDownSign = resolvedAxisWorldY >= 0f ? -1f : 1f;
                    s[resolvedUpAxis] = newAxisSize;
                    c[resolvedUpAxis] += shiftDownSign * (trimLocal * 0.5f);
                    bc.size = s;
                    bc.center = c;
                    Physics.SyncTransforms();
                    wasTrimmed = true;
                }
            }

            // Final verification pass: ensure no IInteractable remains enclosed after trimming
            Bounds finalBounds = bc.bounds;
            for (int i = 0; i < interactableBounds.Count; i++)
            {
                if (finalBounds.Intersects(interactableBounds[i]))
                {
                    Destroy(cleanupTarget);
                    return false;
                }
            }

            if (wasTrimmed) trimmedForInteractables++;
            if (hasNegativeOrDegenerateScale)
                proxyCollidersAdded++;
            else
                boxCollidersAdded++;
            return true;
        }

        private static bool TryResolveWorldUpAxis(Transform t, out int axisIndex, out float axisWorldY)
        {
            Vector3[] localAxes = { Vector3.right, Vector3.up, Vector3.forward };
            float bestAlignment = 0.85f;
            axisIndex = -1;
            axisWorldY = 0f;

            for (int i = 0; i < 3; i++)
            {
                Vector3 wv = t.TransformVector(localAxes[i]);
                float mag = wv.magnitude;
                if (mag <= 0.0001f) continue;

                float alignment = Mathf.Abs(wv.y) / mag;
                if (alignment > bestAlignment)
                {
                    bestAlignment = alignment;
                    axisIndex = i;
                    axisWorldY = wv.y;
                }
            }

            return axisIndex >= 0 && Mathf.Abs(axisWorldY) > 0.001f;
        }
    }
}
