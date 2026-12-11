using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class MovableObject : MonoBehaviour
{
    [SerializeField] private string objectName = "Ironing Board";
    [SerializeField] private float dragFollowSpeed = 12f;
    [SerializeField] private bool enableDebugLogs = true;

    [Header("Hover & Anti-Tip Settings")]
    [Tooltip("How high (in meters) the object hovers above the floor while being moved.")]
    [SerializeField] private float hoverHeight = 0.05f;
    [Tooltip("How smoothly the object lifts to hover height and settles back onto the floor.")]
    [SerializeField] private float hoverSmoothSpeed = 15f;
    [SerializeField] private float maxFloorCheckDistance = 3f;

    private Rigidbody rb;
    private float pivotToBottomOffset;
    private bool hasValidBounds;
    private float hoverKeepAliveTimer;
    private bool externalDragActive;

    public string ObjectName => objectName;
    public float DragFollowSpeed => dragFollowSpeed;
    public Rigidbody Rb => rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();

        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.useGravity = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        PhysicsMaterial frictionlessMat = new PhysicsMaterial("MovableObject_Frictionless")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };

        MeshCollider[] meshColliders = GetComponentsInChildren<MeshCollider>();
        foreach (var meshCol in meshColliders)
        {
            if (meshCol != null && !meshCol.isTrigger && !meshCol.convex)
            {
                meshCol.convex = true;
            }
        }

        Collider[] allColliders = GetComponentsInChildren<Collider>();
        foreach (var col in allColliders)
        {
            if (col != null && !col.isTrigger)
            {
                col.sharedMaterial = frictionlessMat;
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
        if (rb == null || rb.isKinematic) return;

        if ((rb.constraints & RigidbodyConstraints.FreezeRotation) != RigidbodyConstraints.FreezeRotation)
        {
            rb.constraints |= RigidbodyConstraints.FreezeRotation;
        }
        rb.angularVelocity = Vector3.zero;

        float horizontalSpeedSq = new Vector2(rb.linearVelocity.x, rb.linearVelocity.z).sqrMagnitude;
        if (externalDragActive || !rb.useGravity || horizontalSpeedSq > 0.02f)
        {
            hoverKeepAliveTimer = 0.15f;
        }
        else if (hoverKeepAliveTimer > 0f)
        {
            hoverKeepAliveTimer -= Time.fixedDeltaTime;
        }

        bool shouldHover = hoverKeepAliveTimer > 0f;

        if (hasValidBounds && TryGetStaticFloorY(out float floorY))
        {
            float targetPivotY = floorY + pivotToBottomOffset + (shouldHover ? hoverHeight : 0f);
            float heightError = targetPivotY - rb.position.y;
            float smoothVelY = Mathf.Abs(heightError) < 0.001f
                ? 0f
                : Mathf.Clamp(heightError * hoverSmoothSpeed, -3f, 3f);

            // Prevent any stray impulse from pushing the movable object above its target height
            if (rb.position.y > targetPivotY + 0.01f && smoothVelY > 0f)
            {
                smoothVelY = 0f;
            }

            rb.linearVelocity = new Vector3(rb.linearVelocity.x, smoothVelY, rb.linearVelocity.z);
        }
    }

    public void SetDragging(bool isDragging)
    {
        externalDragActive = isDragging;
        if (isDragging)
        {
            hoverKeepAliveTimer = 0.15f;
        }
    }

    public void LockRotationAndHover(bool active)
    {
        SetDragging(active);
    }

    public void SetDragPhysicsState(bool isDragging)
    {
        SetDragging(isDragging);
    }

    private void CalculatePivotToBottomOffset()
    {
        Physics.SyncTransforms();

        Collider[] colliders = GetComponentsInChildren<Collider>();
        bool initialized = false;
        Bounds combinedBounds = default;

        foreach (var col in colliders)
        {
            if (col == null || col.isTrigger) continue;

            // Skip colliders belonging to child InteractableItems so stored items don't skew bounds
            if (col.GetComponentInParent<InteractableItem>() != null) continue;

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
        Vector3 rayOrigin = transform.position + Vector3.up * 0.25f;
        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, maxFloorCheckDistance, ~0, QueryTriggerInteraction.Ignore);

        float highestStaticFloor = float.NegativeInfinity;
        bool foundFloor = false;

        foreach (var hit in hits)
        {
            if (hit.collider == null) continue;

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

    public void SetCollisionIgnoredWithItem(InteractableItem item, bool ignore)
    {
        if (item == null) return;
        if (!ignore && item.IsInStorage) return;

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

    public static void NotifyItemPickedUp(InteractableItem item)
    {
        if (item == null || item.IsInStorage) return;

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