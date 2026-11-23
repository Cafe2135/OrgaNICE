using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class MovableObject : MonoBehaviour
{
    [SerializeField] private string objectName = "Ironing Board";
    [SerializeField] private float dragFollowSpeed = 12f;
    [SerializeField] private bool enableDebugLogs = true;

    [Header("Ground Magnetization")]
    [SerializeField] private bool magnetizeToGround = true;
    [SerializeField] private float groundMagnetForce = 40f;
    [SerializeField] private float maxFloorCheckDistance = 3f;

    private Rigidbody rb;
    private float pivotToBottomOffset;
    private bool hasValidBounds;
    private bool hasLandedOnFloor;

    public string ObjectName => objectName;
    public float DragFollowSpeed => dragFollowSpeed;
    public Rigidbody Rb => rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        rb.useGravity = true;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        // Unity ignores non-convex MeshColliders on moving Rigidbodies.
        // Force Convex = true on solid colliders so picked-up items can physically rest on top.
        MeshCollider[] meshColliders = GetComponentsInChildren<MeshCollider>();
        foreach (var meshCol in meshColliders)
        {
            if (meshCol != null && !meshCol.isTrigger && !meshCol.convex)
            {
                meshCol.convex = true;
            }
        }

        CalculatePivotToBottomOffset();
    }

    void Start()
    {
        IgnoreAllItemCollisionsAtStart();
    }

    void FixedUpdate()
    {
        if (!magnetizeToGround || rb == null || rb.isKinematic) return;

        // Keep X/Z rotation frozen without touching the object's existing orientation
        RigidbodyConstraints requiredConstraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        if ((rb.constraints & requiredConstraints) != requiredConstraints)
        {
            rb.constraints |= requiredConstraints;
        }

        // 1. Block upward velocity impulses so collisions with other movable objects never launch or lift it
        Vector3 vel = rb.linearVelocity;
        if (vel.y > 0f)
        {
            rb.linearVelocity = new Vector3(vel.x, 0f, vel.z);
        }

        // 2. Apply steady downward magnetic pull to keep it pressed against the floor
        rb.AddForce(Vector3.down * groundMagnetForce, ForceMode.Acceleration);

        // 3. Clamp height to the static floor underneath so other movable objects cannot lift it up
        if (hasValidBounds && TryGetStaticFloorY(out float floorY))
        {
            float groundedPivotY = floorY + pivotToBottomOffset;

            if (!hasLandedOnFloor && transform.position.y <= groundedPivotY + 0.03f)
            {
                hasLandedOnFloor = true;
            }

            if (hasLandedOnFloor && transform.position.y > groundedPivotY + 0.005f)
            {
                Vector3 clampedPos = rb.position;
                clampedPos.y = groundedPivotY;
                rb.position = clampedPos;
                rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
            }
        }
    }

    private void CalculatePivotToBottomOffset()
    {
        Collider[] colliders = GetComponentsInChildren<Collider>();
        bool initialized = false;
        Bounds combinedBounds = default;

        foreach (var col in colliders)
        {
            if (col == null || col.isTrigger) continue;

            if (!initialized)
            {
                combinedBounds = col.bounds;
                initialized = true;
            }
            else
            {
                combinedBounds.Encapsulate(col.bounds);
            }
        }

        if (initialized)
        {
            pivotToBottomOffset = transform.position.y - combinedBounds.min.y;
            hasValidBounds = true;
        }
    }

    private bool TryGetStaticFloorY(out float floorY)
    {
        floorY = 0f;
        Vector3 rayOrigin = transform.position + Vector3.up * 0.2f;
        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, maxFloorCheckDistance, ~0, QueryTriggerInteraction.Ignore);

        float highestStaticFloor = float.NegativeInfinity;
        bool foundFloor = false;

        foreach (var hit in hits)
        {
            if (hit.collider == null) continue;

            // Ignore self, other movable objects, and interactable items so only static room floors count
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.collider.GetComponentInParent<MovableObject>() != null) continue;
            if (hit.collider.GetComponentInParent<InteractableItem>() != null) continue;

            if (hit.point.y > highestStaticFloor)
            {
                highestStaticFloor = hit.point.y;
                foundFloor = true;
            }
        }

        if (foundFloor)
        {
            floorY = highestStaticFloor;
            return true;
        }

        return false;
    }

    /// <summary>
    /// At game start, ignores collisions with all items so items hidden underneath/behind
    /// this movable object do not cause physics explosions or get pushed prematurely.
    /// </summary>
    public void IgnoreAllItemCollisionsAtStart()
    {
        InteractableItem[] items = FindObjectsByType<InteractableItem>(FindObjectsSortMode.None);
        int count = 0;

        foreach (var item in items)
        {
            if (item != null)
            {
                SetCollisionIgnoredWithItem(item, true);
                count++;
            }
        }

        if (enableDebugLogs)
        {
            Debug.Log($"[MovableObject:{objectName}] Ignored start collisions with {count} items in scene.");
        }
    }

    /// <summary>
    /// Enables or disables physics collision between this MovableObject and a specific InteractableItem.
    /// </summary>
    public void SetCollisionIgnoredWithItem(InteractableItem item, bool ignore)
    {
        if (item == null) return;

        Collider[] myColliders = GetComponentsInChildren<Collider>();
        Collider[] itemColliders = item.GetComponentsInChildren<Collider>();

        foreach (var myCol in myColliders)
        {
            if (myCol == null || myCol.isTrigger) continue;

            foreach (var itemCol in itemColliders)
            {
                if (itemCol == null || itemCol.isTrigger) continue;
                Physics.IgnoreCollision(myCol, itemCol, ignore);
            }
        }

        if (enableDebugLogs && !ignore)
        {
            Debug.Log($"[MovableObject:{objectName}] Re-enabled solid collisions with '{item.ItemName}'.");
        }
    }

    /// <summary>
    /// Call this once when the player picks up/discovers an item.
    /// Restores solid collisions between that item and ALL MovableObjects in the scene.
    /// </summary>
    public static void NotifyItemPickedUp(InteractableItem item)
    {
        if (item == null) return;

        MovableObject[] allMovables = FindObjectsByType<MovableObject>(FindObjectsSortMode.None);
        foreach (var movable in allMovables)
        {
            if (movable != null)
            {
                movable.SetCollisionIgnoredWithItem(item, false);
            }
        }
    }
}