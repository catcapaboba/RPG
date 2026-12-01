using UnityEngine;

/// <summary>
/// Runtime safety net that ensures Terrain trees and scene tree objects have trunk colliders
/// even if their source prefabs shipped without Collider components.
/// </summary>
public class TreeColliderFixer : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureTreeCollidersOnSceneLoad()
    {
        Terrain[] terrains = Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None);
        foreach (Terrain terrain in terrains)
        {
            if (terrain == null || terrain.terrainData == null) continue;
            AddMissingTerrainTreeColliders(terrain);
        }

        // Also check standalone tree GameObjects in scene (without colliders)
        foreach (MeshRenderer mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (mr == null) continue;
            string n = mr.gameObject.name;
            if (!IsTreeName(n)) continue;
            if (mr.GetComponentInParent<Collider>() != null || mr.GetComponentInChildren<Collider>() != null) continue;

            AddTrunkCollider(mr.gameObject, mr.bounds);
        }
    }

    private static void AddMissingTerrainTreeColliders(Terrain terrain)
    {
        TerrainData data = terrain.terrainData;
        TreePrototype[] prototypes = data.treePrototypes;
        if (prototypes == null || prototypes.Length == 0) return;

        bool[] needsCollider = new bool[prototypes.Length];
        float[] trunkRadii = new float[prototypes.Length];
        float[] trunkHeights = new float[prototypes.Length];
        bool anyMissing = false;

        for (int i = 0; i < prototypes.Length; i++)
        {
            GameObject prefab = prototypes[i].prefab;
            if (prefab == null) continue;
            if (IsSmallFoliageName(prefab.name)) continue;

            if (prefab.GetComponent<Collider>() == null)
            {
                needsCollider[i] = true;
                anyMissing = true;

                Bounds bounds = CalculateLocalBounds(prefab);
                trunkRadii[i] = Mathf.Clamp(Mathf.Min(bounds.size.x, bounds.size.z) * 0.14f, 0.35f, 0.85f);
                trunkHeights[i] = Mathf.Clamp(bounds.size.y * 0.75f, 2.5f, 8f);
            }
        }

        if (!anyMissing) return;

        GameObject holder = new GameObject("Runtime_TreeColliders");
        holder.transform.SetParent(terrain.transform, false);
        int groundLayer = LayerMask.NameToLayer("Ground");
        int layer = groundLayer >= 0 ? groundLayer : terrain.gameObject.layer;

        Vector3 terrainPos = terrain.transform.position;
        Vector3 terrainSize = data.size;
        TreeInstance[] instances = data.treeInstances;

        for (int i = 0; i < instances.Length; i++)
        {
            TreeInstance inst = instances[i];
            if (inst.prototypeIndex < 0 || inst.prototypeIndex >= prototypes.Length) continue;
            if (!needsCollider[inst.prototypeIndex]) continue;

            Vector3 worldPos = terrainPos + Vector3.Scale(inst.position, terrainSize);
            GameObject colGo = new GameObject($"TreeCol_{i}");
            colGo.layer = layer;
            colGo.transform.SetParent(holder.transform, false);
            colGo.transform.position = worldPos;

            CapsuleCollider cap = colGo.AddComponent<CapsuleCollider>();
            float widthScale = Mathf.Max(0.4f, inst.widthScale);
            float heightScale = Mathf.Max(0.4f, inst.heightScale);
            cap.radius = trunkRadii[inst.prototypeIndex] * widthScale;
            cap.height = trunkHeights[inst.prototypeIndex] * heightScale;
            cap.center = new Vector3(0f, cap.height * 0.5f, 0f);
        }
    }

    public static Bounds CalculateLocalBounds(GameObject prefab)
    {
        Bounds combined = new Bounds(Vector3.zero, new Vector3(2f, 5f, 2f));
        Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return combined;

        bool init = false;
        foreach (Renderer r in renderers)
        {
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                if (!init)
                {
                    combined = mf.sharedMesh.bounds;
                    init = true;
                }
                else
                {
                    combined.Encapsulate(mf.sharedMesh.bounds);
                }
            }
        }
        return combined;
    }

    private static void AddTrunkCollider(GameObject target, Bounds worldBounds)
    {
        CapsuleCollider cap = target.AddComponent<CapsuleCollider>();
        Vector3 lossy = target.transform.lossyScale;
        float avgXZ = Mathf.Max(0.1f, (Mathf.Abs(lossy.x) + Mathf.Abs(lossy.z)) * 0.5f);
        float scaleY = Mathf.Max(0.1f, Mathf.Abs(lossy.y));

        cap.radius = Mathf.Clamp(Mathf.Min(worldBounds.size.x, worldBounds.size.z) * 0.14f / avgXZ, 0.35f, 0.85f);
        cap.height = Mathf.Clamp(worldBounds.size.y * 0.75f / scaleY, 2.5f, 8f);
        cap.center = new Vector3(0f, cap.height * 0.5f, 0f);
    }

    private static bool IsSmallFoliageName(string name)
    {
        string lower = name.ToLowerInvariant();
        return lower.Contains("clutter") || lower.Contains("grass") || lower.Contains("flower") || lower.Contains("bush");
    }

    private static bool IsTreeName(string name)
    {
        string lower = name.ToLowerInvariant();
        if (IsSmallFoliageName(lower)) return false;
        return lower.Contains("tree") || lower.Contains("oak") || lower.Contains("birch")
            || lower.Contains("ash") || lower.Contains("spruce") || lower.Contains("pine");
    }
}
