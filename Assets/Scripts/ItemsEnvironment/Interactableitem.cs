using UnityEngine;

public enum ItemTag { Trash, Neutral, Needed }
public enum ItemSize { Small, Large }
public enum ItemCategory { Standard, FoldedClothes, UnfoldedClothes }
public enum DonationTag { None, Donation, NonDonation }
public enum UpAxis { PositiveY, PositiveX, PositiveZ, NegativeY, NegativeX, NegativeZ }

public class InteractableItem : MonoBehaviour
{
    [SerializeField] private string itemName = "Item";
    [SerializeField] private Sprite icon;

    [Header("Category & Tags")]
    [SerializeField] private ItemCategory itemCategory = ItemCategory.Standard;
    [SerializeField] private ItemTag itemTag = ItemTag.Neutral;
    [SerializeField] private DonationTag donationTag = DonationTag.None;
    [SerializeField] private ItemSize itemSize = ItemSize.Small;
    [SerializeField, TextArea] private string description = "An item.";

    [Header("Scoring Points")]
    [SerializeField] private int tablePlacementPoints = 100;
    [SerializeField] private int drawerPlacementPoints = 300;
    [SerializeField] private int cabinetPlacementPoints = 300;
    [SerializeField] private int donationPoints = 250;
    [SerializeField] private int trashPoints = 250;

    [Header("Drawer Flat Snapping")]
    [Tooltip("Automatically lays the item on its broadest flat face using mesh bounds.")]
    [SerializeField] private bool autoDetectFlatAxis = true;
    [SerializeField] private UpAxis flatUpAxis = UpAxis.PositiveY;
    [SerializeField] private Vector3 customRotationOffset = Vector3.zero;

    [Header("Cabinet Collar Hanging")]
    [Tooltip("Empty child Transform placed at the collar hole where the clothes hang onto the cabinet bar.")]
    [SerializeField] private Transform hangSnapPoint;
    [Tooltip("Optional rotation tweak if the clothing model faces sideways when hung.")]
    [SerializeField] private Vector3 hangRotationOffset = Vector3.zero;

    public string ItemName => itemName;
    public Sprite Icon => icon;
    public ItemCategory Category => itemCategory;
    public ItemTag Tag => itemTag;
    public DonationTag DonationStatus => donationTag;
    public ItemSize Size => itemSize;
    public string Description => description;

    public int TablePlacementPoints => tablePlacementPoints;
    public int DrawerPlacementPoints => drawerPlacementPoints;
    public int CabinetPlacementPoints => cabinetPlacementPoints;
    public int DonationPoints => donationPoints;
    public int TrashPoints => trashPoints;

    public Transform HangSnapPoint => hangSnapPoint;

    public bool IsStandardItem => itemCategory == ItemCategory.Standard;
    public bool IsClothes => itemCategory == ItemCategory.FoldedClothes || itemCategory == ItemCategory.UnfoldedClothes;
    public bool IsFoldedClothes => itemCategory == ItemCategory.FoldedClothes;
    public bool IsUnfoldedClothes => itemCategory == ItemCategory.UnfoldedClothes;

    public bool IsInStorage { get; private set; } = false;
    public bool HasBeenDiscovered { get; private set; } = false;

    void Start()
    {
        IgnoreHeavyObjectCollisions();
    }

    public void IgnoreHeavyObjectCollisions()
    {
        SetHeavyObjectCollisionsIgnored(true);
    }

    public void RestoreHeavyObjectCollisions()
    {
        SetHeavyObjectCollisionsIgnored(false);
    }

    private void SetHeavyObjectCollisionsIgnored(bool ignore)
    {
        Collider[] myColliders = GetComponentsInChildren<Collider>();
        MovableObject[] heavyObjects = FindObjectsByType<MovableObject>(FindObjectsSortMode.None);

        foreach (var heavy in heavyObjects)
        {
            if (heavy == null) continue;

            Collider[] heavyColliders = heavy.GetComponentsInChildren<Collider>();
            foreach (var myCol in myColliders)
            {
                if (myCol == null || myCol.isTrigger) continue;

                foreach (var heavyCol in heavyColliders)
                {
                    if (heavyCol == null || heavyCol.isTrigger) continue;
                    Physics.IgnoreCollision(myCol, heavyCol, ignore);
                }
            }
        }
    }

    public Quaternion GetFlatBaseRotation(Transform referenceTransform)
    {
        Vector3 flatForward = Vector3.forward;
        if (referenceTransform != null)
        {
            flatForward = Vector3.ProjectOnPlane(referenceTransform.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.001f)
            {
                flatForward = Vector3.ProjectOnPlane(referenceTransform.up, Vector3.up);
            }
            if (flatForward.sqrMagnitude < 0.001f)
            {
                flatForward = Vector3.forward;
            }
        }

        Quaternion uprightReferenceRot = Quaternion.LookRotation(flatForward.normalized, Vector3.up);
        Vector3 localUpVector = GetRootLocalFlatUpAxis();
        Quaternion alignment = Quaternion.FromToRotation(localUpVector, Vector3.up);

        return uprightReferenceRot * alignment * Quaternion.Euler(customRotationOffset);
    }

    /// <summary>
    /// Aligns the clothing item so its HangSnapPoint (collar hole) matches the target position and orientation.
    /// </summary>
    public void ApplyHangTransform(Vector3 targetWorldPosition, Quaternion targetReferenceRotation, float yRotation)
    {
        Quaternion desiredHangRot = Quaternion.AngleAxis(yRotation, Vector3.up)
                                    * targetReferenceRotation
                                    * Quaternion.Euler(hangRotationOffset);

        if (hangSnapPoint != null)
        {
            // Rotate the root so hangSnapPoint's world rotation matches desiredHangRot
            transform.rotation = desiredHangRot * Quaternion.Inverse(hangSnapPoint.localRotation);

            // Shift the root so hangSnapPoint's world position sits dead-on targetWorldPosition
            Vector3 collarOffset = targetWorldPosition - hangSnapPoint.position;
            transform.position += collarOffset;
        }
        else
        {
            transform.rotation = desiredHangRot;
            transform.position = targetWorldPosition;
        }
    }

    private Vector3 GetRootLocalFlatUpAxis()
    {
        if (!autoDetectFlatAxis)
        {
            switch (flatUpAxis)
            {
                case UpAxis.PositiveY: return Vector3.up;
                case UpAxis.NegativeY: return Vector3.down;
                case UpAxis.PositiveX: return Vector3.right;
                case UpAxis.NegativeX: return Vector3.left;
                case UpAxis.PositiveZ: return Vector3.forward;
                case UpAxis.NegativeZ: return Vector3.back;
            }
        }

        MeshFilter[] meshFilters = GetComponentsInChildren<MeshFilter>();
        bool hasBounds = false;
        Bounds rootLocalBounds = default;

        foreach (var mf in meshFilters)
        {
            if (mf == null || mf.sharedMesh == null) continue;

            Bounds mb = mf.sharedMesh.bounds;
            Vector3 min = mb.min;
            Vector3 max = mb.max;

            for (int x = 0; x <= 1; x++)
            {
                for (int y = 0; y <= 1; y++)
                {
                    for (int z = 0; z <= 1; z++)
                    {
                        Vector3 localCorner = new Vector3(
                            x == 0 ? min.x : max.x,
                            y == 0 ? min.y : max.y,
                            z == 0 ? min.z : max.z
                        );
                        Vector3 worldCorner = mf.transform.TransformPoint(localCorner);
                        Vector3 rootCorner = transform.InverseTransformPoint(worldCorner);

                        if (!hasBounds)
                        {
                            rootLocalBounds = new Bounds(rootCorner, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            rootLocalBounds.Encapsulate(rootCorner);
                        }
                    }
                }
            }
        }

        if (!hasBounds) return Vector3.up;

        Vector3 size = rootLocalBounds.size;
        if (size.x <= size.y && size.x <= size.z) return Vector3.right;
        if (size.z <= size.y && size.z <= size.x) return Vector3.forward;
        return Vector3.up;
    }

    public void MarkDiscovered()
    {
        if (!HasBeenDiscovered)
        {
            HasBeenDiscovered = true;
            RestoreHeavyObjectCollisions();

            if (itemTag == ItemTag.Needed && LevelObjectiveManager.Instance != null)
            {
                LevelObjectiveManager.Instance.ReportNeededItemDiscovered();
            }
        }
    }

    public void LockInStorage()
    {
        DetachFromPlacementZone();
        IsInStorage = true;
        if (TryGetComponent(out Rigidbody rb))
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }
    }

    public void UnlockFromStorage()
    {
        IsInStorage = false;
        if (TryGetComponent(out Rigidbody rb))
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.WakeUp();
        }
    }

    public void Collect(Inventory inventory)
    {
        if (IsInStorage) return;

        DetachFromPlacementZone();
        MarkDiscovered();
        RestoreHeavyObjectCollisions();
        UnlockFromStorage();

        if (inventory.AddItem(itemName, description, icon, itemTag, gameObject))
        {
            gameObject.SetActive(false);
        }
    }

    public void DetachFromPlacementZone()
    {
        PlacementZone currentZone = GetComponentInParent<PlacementZone>();
        if (currentZone != null)
        {
            currentZone.ReleaseItem(this);
        }
        else if (transform.parent != null && transform.parent.GetComponent<PlacementZone>() != null)
        {
            transform.SetParent(null);
        }
    }
}