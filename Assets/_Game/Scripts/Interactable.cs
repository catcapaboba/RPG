using UnityEngine;

/// <summary>
/// Simple contract for any object the player can interact with by pressing [E].
/// </summary>
public interface IInteractable
{
    string PromptText { get; }
    bool CanInteract(GameObject interactor);
    void Interact(GameObject interactor);
}

/// <summary>
/// Utility to place objects flush onto terrain or static ground colliders.
/// </summary>
public static class GroundSnap
{
    private static readonly RaycastHit[] RayHits = new RaycastHit[16];

    public static LayerMask GetGroundMask()
    {
        int mask = ~0;
        ExcludeLayer(ref mask, "Player");
        ExcludeLayer(ref mask, "Enemy");
        ExcludeLayer(ref mask, "Interactable");
        ExcludeLayer(ref mask, "Ignore Raycast");
        ExcludeLayer(ref mask, "UI");
        ExcludeLayer(ref mask, "Water");
        return mask;
    }

    public static bool TryGetGroundY(Vector3 position, out float groundY, float searchHeight = 80f, Transform ignoreRoot = null)
    {
        Vector3 origin = new Vector3(position.x, position.y + searchHeight, position.z);
        int mask = GetGroundMask();
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, RayHits, searchHeight * 2f, mask, QueryTriggerInteraction.Ignore);

        float bestDist = float.MaxValue;
        bool found = false;
        groundY = position.y;

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = RayHits[i];
            if (hit.collider == null) continue;
            if (ignoreRoot != null && hit.collider.transform.IsChildOf(ignoreRoot)) continue;
            if (hit.collider.CompareTag("Player") || hit.collider.CompareTag("Enemy")) continue;

            if (hit.distance < bestDist)
            {
                bestDist = hit.distance;
                groundY = hit.point.y;
                found = true;
            }
        }

        if (found) return true;

        if (Terrain.activeTerrain != null)
        {
            groundY = Terrain.activeTerrain.SampleHeight(position) + Terrain.activeTerrain.transform.position.y;
            return true;
        }

        return false;
    }

    public static void SnapTransform(Transform target, float yOffset = 0f)
    {
        if (target == null) return;
        if (TryGetGroundY(target.position, out float y, 80f, target))
        {
            Vector3 pos = target.position;
            pos.y = y + yOffset;
            target.position = pos;
        }
    }

    private static void ExcludeLayer(ref int mask, string layerName)
    {
        int layer = LayerMask.NameToLayer(layerName);
        if (layer >= 0)
        {
            mask &= ~(1 << layer);
        }
    }
}
