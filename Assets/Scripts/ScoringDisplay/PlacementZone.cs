using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class PlacementZone : MonoBehaviour
{
    [Header("Zone Validation Rules")]
    [SerializeField] private bool allowSmallItems = true;
    [SerializeField] private bool allowLargeItems = true;
    [SerializeField] private bool requireMatchingTag = true;
    [SerializeField] private ItemTag requiredTag = ItemTag.Needed;

    [Header("Movable Zone Protection")]
    [Tooltip("Prevents outside objects from attaching while this tray/container is being held or moving.")]
    [SerializeField] private bool blockCaptureWhileZoneMoves = true;
    [SerializeField] private float maxZoneSpeed = 0.05f;
    [SerializeField] private float maxItemSpeed = 0.25f;
    [Tooltip("Seconds an item must rest calmly inside the zone before snapping (prevents brush-by captures).")]
    [SerializeField] private float settleDelay = 0.15f;

    [Header("Surface Snap Alignment")]
    [SerializeField] private bool snapToSurfaceHeight = true;
    [SerializeField] private float surfaceYOffset = 0.002f;
    [Tooltip("Maximum height above the item's bottom a raycast surface can snap it upward (prevents snapping onto overhanging shelves).")]
    [SerializeField] private float maxSnapUpHeight = 0.15f;

    [Header("Optional Scoring Reference")]
    [SerializeField] private ScoreDisplay scoreDisplay;
    [SerializeField] private bool awardScoreOnPlace = true;

    [Header("Diagnostics")]
    [SerializeField] private bool enableDebugLogs = true;

    private readonly List<InteractableItem> placedItems = new List<InteractableItem>();
    private readonly Dictionary<InteractableItem, float> candidateTimers = new Dictionary<InteractableItem, float>();
    private readonly Dictionary<InteractableItem, Vector3> snappedLocalPositions = new Dictionary<InteractableItem, Vector3>();
    private Rigidbody zoneRigidbody;
    private bool zoneIsMovableObject;

    void Awake()
    {
        if (scoreDisplay == null)
        {
            scoreDisplay = FindFirstObjectByType<ScoreDisplay>(FindObjectsInactive.Include);
        }

        zoneRigidbody = GetComponentInParent<Rigidbody>();
        if (zoneRigidbody != null)
        {
            zoneIsMovableObject =
                zoneRigidbody.GetComponent<InteractableItem>() != null ||
                zoneRigidbody.GetComponent<MovableObject>() != null;
        }

        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.isTrigger = true;
        }
        else if (enableDebugLogs)
        {
            Debug.LogError($"[PlacementZone:{name}] Missing Collider component!");
        }
    }

    void Update()
    {
        for (int i = placedItems.Count - 1; i >= 0; i--)
        {
            InteractableItem item = placedItems[i];
            if (item == null || !item.gameObject.activeInHierarchy || item.transform.parent != transform)
            {
                ReleaseItemAtIndex(i);
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryCaptureItem(other, logRejection: enableDebugLogs);
    }

    private void OnTriggerStay(Collider other)
    {
        TryCaptureItem(other, logRejection: false);
    }

    private void OnTriggerExit(Collider other)
    {
        InteractableItem item = other.GetComponentInParent<InteractableItem>();
        if (item == null) return;

        candidateTimers.Remove(item);

        if (!placedItems.Contains(item)) return;

        // Ignore spurious OnTriggerExit triggered when AlignItemToSurface snaps a stacked item
        // near or above the top edge of a shallow trigger collider.
        if (snappedLocalPositions.TryGetValue(item, out Vector3 lockedLocalPos))
        {
            Vector3 lockedWorldPos = transform.TransformPoint(lockedLocalPos);
            float driftSq = (item.transform.position - lockedWorldPos).sqrMagnitude;
            if (driftSq < 0.0025f) // less than 5 cm moved in world space
            {
                return;
            }
        }

        ReleaseItem(item);
    }

    /// <summary>
    /// Cleanly removes an item from this PlacementZone, deducts points, and unparents it.
    /// </summary>
    public void ReleaseItem(InteractableItem item)
    {
        if (item == null) return;

        candidateTimers.Remove(item);
        snappedLocalPositions.Remove(item);

        int index = placedItems.IndexOf(item);
        if (index != -1)
        {
            ReleaseItemAtIndex(index);
        }
        else if (item.transform.parent == transform)
        {
            item.transform.SetParent(null);
        }
    }

    private void ReleaseItemAtIndex(int index)
    {
        InteractableItem item = placedItems[index];
        placedItems.RemoveAt(index);

        if (item != null)
        {
            candidateTimers.Remove(item);
            snappedLocalPositions.Remove(item);

            if (item.transform.parent == transform)
            {
                item.transform.SetParent(null);
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[PlacementZone:{name}] Item '{item.ItemName}' removed from zone.");
            }

            ApplyScore(item, isPlacing: false);

            if (item.gameObject.activeInHierarchy && item.transform.parent == null && !item.IsInStorage)
            {
                if (item.TryGetComponent(out Rigidbody rb))
                {
                    rb.isKinematic = false;
                    rb.useGravity = true;
                }
            }
        }

        UpdateGlobalObjectiveProgress();
    }

    private void TryCaptureItem(Collider other, bool logRejection)
    {
        InteractableItem item = other.GetComponentInParent<InteractableItem>();
        if (item == null) return;
        if (placedItems.Contains(item)) return;

        // Prevent a movable tray/container from vacuuming up items while carried or sliding
        if (blockCaptureWhileZoneMoves && IsZoneHeldOrMoving())
        {
            candidateTimers.Remove(item);
            if (logRejection)
                Debug.Log($"[PlacementZone:{name}] Ignored '{item.ItemName}' — placement zone itself is being held or moving.");
            return;
        }

        if (item.IsInStorage)
        {
            candidateTimers.Remove(item);
            if (logRejection)
                Debug.Log($"[PlacementZone:{name}] Rejected '{item.ItemName}' — item.IsInStorage is true.");
            return;
        }

        if (item.Size == ItemSize.Small && !allowSmallItems)
        {
            if (logRejection)
                Debug.Log($"[PlacementZone:{name}] Rejected '{item.ItemName}' — Small items are disabled on this zone.");
            return;
        }

        if (item.Size == ItemSize.Large && !allowLargeItems)
        {
            if (logRejection)
                Debug.Log($"[PlacementZone:{name}] Rejected '{item.ItemName}' — Large items are disabled on this zone.");
            return;
        }

        // Ignore items still actively held by the player
        if (IsItemHeldByPlayer(item))
        {
            candidateTimers.Remove(item);
            if (logRejection)
                Debug.Log($"[PlacementZone:{name}] Waiting on '{item.ItemName}' — still held by player.");
            return;
        }

        // Ignore items already claimed by a different PlacementZone
        PlacementZone existingZone = item.GetComponentInParent<PlacementZone>();
        if (existingZone != null && existingZone != this)
        {
            candidateTimers.Remove(item);
            return;
        }

        // Wait until the item stops moving and settles inside the zone
        if (item.TryGetComponent(out Rigidbody itemRb) && !itemRb.isKinematic)
        {
            if (itemRb.linearVelocity.sqrMagnitude > maxItemSpeed * maxItemSpeed)
            {
                candidateTimers.Remove(item);
                return;
            }
        }

        if (settleDelay > 0f)
        {
            if (!candidateTimers.TryGetValue(item, out float enterTime))
            {
                candidateTimers[item] = Time.time;
                return;
            }

            if (Time.time - enterTime < settleDelay)
            {
                return;
            }
        }

        candidateTimers.Remove(item);
        StickItemToSurface(item);
    }

    private bool IsZoneHeldOrMoving()
    {
        if (GetComponentInParent<Camera>() != null || GetComponentInParent<CharacterController>() != null)
        {
            return true;
        }

        if (zoneRigidbody != null)
        {
            if (zoneIsMovableObject && (zoneRigidbody.isKinematic || zoneRigidbody.transform.parent != null))
            {
                return true;
            }

            if (!zoneRigidbody.isKinematic)
            {
                float speedSq = zoneRigidbody.linearVelocity.sqrMagnitude;
                float angSpeedSq = zoneRigidbody.angularVelocity.sqrMagnitude;
                float limitSq = maxZoneSpeed * maxZoneSpeed;
                if (speedSq > limitSq || angSpeedSq > limitSq)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool IsItemHeldByPlayer(InteractableItem item)
    {
        if (item.transform.parent != null)
        {
            return true;
        }

        if (item.TryGetComponent(out Rigidbody rb) && rb.isKinematic)
        {
            return true;
        }

        if (item.GetComponentInParent<Camera>() != null || item.GetComponentInParent<CharacterController>() != null)
        {
            return true;
        }

        return false;
    }

    private void StickItemToSurface(InteractableItem item)
    {
        placedItems.Add(item);

        MovableObject.NotifyItemPickedUp(item);

        if (item.TryGetComponent(out Rigidbody rb))
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        if (snapToSurfaceHeight)
        {
            AlignItemToSurface(item);
        }

        item.transform.SetParent(transform);
        snappedLocalPositions[item] = item.transform.localPosition;

        Collider[] colliders = item.GetComponentsInChildren<Collider>();
        foreach (var col in colliders)
        {
            col.enabled = true;
        }

        ApplyScore(item, isPlacing: true);
        UpdateGlobalObjectiveProgress();
    }

    private void AlignItemToSurface(InteractableItem item)
    {
        Collider itemCol = GetPrimarySolidCollider(item);
        if (itemCol == null) return;

        float pivotToBottom = item.transform.position.y - itemCol.bounds.min.y;
        Vector3 rayOrigin = new Vector3(itemCol.bounds.center.x, itemCol.bounds.max.y + 0.02f, itemCol.bounds.center.z);
        float rayDistance = itemCol.bounds.size.y + 0.5f;

        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, rayDistance, ~0, QueryTriggerInteraction.Ignore);
        if (hits.Length == 0) return;

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        float maxAllowedSurfaceY = itemCol.bounds.min.y + maxSnapUpHeight;

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || hit.collider.transform.IsChildOf(item.transform))
                continue;

            // Skip overhanging shelves or surfaces far above the item's bottom
            if (hit.point.y > maxAllowedSurfaceY)
                continue;

            float targetY = hit.point.y + pivotToBottom + surfaceYOffset;
            if (Mathf.Abs(targetY - item.transform.position.y) > 0.002f)
            {
                Vector3 snappedPos = item.transform.position;
                snappedPos.y = targetY;
                item.transform.position = snappedPos;
            }
            return;
        }
    }

    private Collider GetPrimarySolidCollider(InteractableItem item)
    {
        Collider[] colliders = item.GetComponentsInChildren<Collider>();
        foreach (var col in colliders)
        {
            if (col != null && !col.isTrigger)
                return col;
        }

        return colliders.Length > 0 ? colliders[0] : null;
    }

    public bool IsItemInCorrectZone(InteractableItem item)
    {
        if (item == null || !placedItems.Contains(item)) return false;
        if (item.Size == ItemSize.Small && !allowSmallItems) return false;
        if (item.Size == ItemSize.Large && !allowLargeItems) return false;
        if (requireMatchingTag && item.Tag != requiredTag) return false;

        return true;
    }

    private void ApplyScore(InteractableItem item, bool isPlacing)
    {
        if (!awardScoreOnPlace || item == null) return;

        if (scoreDisplay == null)
        {
            scoreDisplay = FindFirstObjectByType<ScoreDisplay>(FindObjectsInactive.Include);
            if (scoreDisplay == null) return;
        }

        int delta = 0;

        if (item.Tag == ItemTag.Needed)
        {
            delta = isPlacing ? item.TablePlacementPoints : -item.TablePlacementPoints;
        }
        else if (item.Tag == ItemTag.Trash)
        {
            delta = isPlacing ? -item.TrashPoints : item.TrashPoints;
        }

        if (delta != 0)
        {
            scoreDisplay.AddScore(delta);
            if (enableDebugLogs)
                Debug.Log($"[PlacementZone:{name}] {(delta > 0 ? "Added" : "Removed")} {Mathf.Abs(delta)} score for '{item.ItemName}' (Tag: {item.Tag}).");
        }
    }

    private void UpdateGlobalObjectiveProgress()
    {
        if (LevelObjectiveManager.Instance == null) return;

        int totalCorrectlyPlaced = 0;
        PlacementZone[] allZones = FindObjectsByType<PlacementZone>(FindObjectsSortMode.None);
        InteractableItem[] allItems = FindObjectsByType<InteractableItem>(FindObjectsSortMode.None);

        foreach (var item in allItems)
        {
            if (item == null || !item.gameObject.activeInHierarchy || item.Tag != ItemTag.Needed) continue;

            if (item.IsInStorage)
            {
                totalCorrectlyPlaced++;
                continue;
            }

            foreach (var zone in allZones)
            {
                if (zone != null && zone.IsItemInCorrectZone(item))
                {
                    totalCorrectlyPlaced++;
                    break;
                }
            }
        }

        LevelObjectiveManager.Instance.ReportPlacementChange(totalCorrectlyPlaced);
    }
}