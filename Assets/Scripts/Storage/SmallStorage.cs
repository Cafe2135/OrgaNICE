using System.Collections.Generic;
using UnityEngine;

public class SmallStorage : MonoBehaviour
{
    [Header("Storage Type & Sliding")]
    [Tooltip("Enable for sliding drawers. Uncheck later for doorless shelves/cabinets.")]
    [SerializeField] private bool isSlidingDrawer = true;
    [Tooltip("Input 1, 0, or -1 for X, Y, Z local sliding direction.")]
    [SerializeField] private Vector3 slideDirection = new Vector3(0f, 0f, 1f);
    [SerializeField] private float slideDistance = 0.4f;
    [SerializeField] private float slideSpeed = 6f;

    [Header("Camera & Snap Slots")]
    [SerializeField] private Transform cameraAnchor;
    [SerializeField] private List<Transform> snapSlots = new List<Transform>();

    [Header("Optional Scoring Reference")]
    [SerializeField] private ScoreDisplay scoreDisplay;
    [SerializeField] private bool awardScoreOnPlace = true;

    private Vector3 closedLocalPos;
    private Vector3 openLocalPos;
    private bool isOpen = false;

    private readonly Dictionary<Transform, InteractableItem> slotOccupants = new Dictionary<Transform, InteractableItem>();

    public Transform CameraAnchor => cameraAnchor;
    public List<Transform> SnapSlots => snapSlots;
    public bool IsOpen => isOpen;

    void Awake()
    {
        if (scoreDisplay == null)
        {
            scoreDisplay = FindFirstObjectByType<ScoreDisplay>(FindObjectsInactive.Include);
        }

        closedLocalPos = transform.localPosition;
        Vector3 dir = slideDirection.sqrMagnitude > 0.001f ? slideDirection.normalized : Vector3.forward;
        openLocalPos = closedLocalPos + (dir * slideDistance);

        foreach (var slot in snapSlots)
        {
            if (slot != null && !slotOccupants.ContainsKey(slot))
            {
                slotOccupants[slot] = null;
            }
        }
    }

    void Update()
    {
        if (!isSlidingDrawer) return;

        Vector3 targetPos = isOpen ? openLocalPos : closedLocalPos;
        if (Vector3.Distance(transform.localPosition, targetPos) > 0.0005f)
        {
            transform.localPosition = Vector3.Lerp(transform.localPosition, targetPos, Time.deltaTime * slideSpeed);
        }
        else
        {
            transform.localPosition = targetPos;
        }
    }

    public void OpenDrawer()
    {
        isOpen = true;
    }

    public void CloseDrawer()
    {
        isOpen = false;
    }

    public Transform GetClosestFreeSlot(Vector3 worldPoint, float maxDistance = 1.2f)
    {
        Transform bestSlot = null;
        float minDistance = maxDistance;

        foreach (var slot in snapSlots)
        {
            if (slot == null) continue;
            if (slotOccupants.TryGetValue(slot, out InteractableItem occupant) && occupant != null) continue;

            float dist = Vector3.Distance(worldPoint, slot.position);
            if (dist < minDistance)
            {
                minDistance = dist;
                bestSlot = slot;
            }
        }

        return bestSlot;
    }

    public bool PlaceItemInSlot(InteractableItem item, Transform targetSlot, float yRotation = 0f)
    {
        if (item == null || targetSlot == null || !snapSlots.Contains(targetSlot)) return false;

        slotOccupants[targetSlot] = item;
        item.LockInStorage();

        item.gameObject.SetActive(true);
        item.transform.SetParent(targetSlot);
        item.transform.position = targetSlot.position;

        Quaternion baseFlatRot = item.GetFlatBaseRotation(targetSlot);
        item.transform.rotation = Quaternion.AngleAxis(yRotation, Vector3.up) * baseFlatRot;

        ApplyScore(item, isPlacing: true);
        UpdateGlobalObjectiveProgress();
        return true;
    }

    public void RemoveItem(InteractableItem item)
    {
        if (item == null) return;

        Transform slot = GetSlotOfItem(item);
        if (slot != null)
        {
            slotOccupants[slot] = null;
            ApplyScore(item, isPlacing: false);
        }

        item.transform.SetParent(null);
        item.UnlockFromStorage();
        UpdateGlobalObjectiveProgress();
    }

    public Transform GetSlotOfItem(InteractableItem item)
    {
        if (item == null) return null;

        foreach (var pair in slotOccupants)
        {
            if (pair.Value == item) return pair.Key;
        }
        return null;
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
            delta = isPlacing ? item.DrawerPlacementPoints : -item.DrawerPlacementPoints;
        }
        else if (item.Tag == ItemTag.Trash)
        {
            delta = isPlacing ? -item.TrashPoints : item.TrashPoints;
        }

        if (delta != 0)
        {
            scoreDisplay.AddScore(delta);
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