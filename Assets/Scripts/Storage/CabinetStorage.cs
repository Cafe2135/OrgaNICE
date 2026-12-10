using System.Collections.Generic;
using UnityEngine;

public class CabinetStorage : MonoBehaviour
{
    [Header("Swinging Doors")]
    [SerializeField] private Transform leftDoor;
    [SerializeField] private Transform rightDoor;
    [Tooltip("Local axis the doors hinge around. Use (0,1,0) for standard Unity orientation or (0,0,1) for -90° Blender imports.")]
    [SerializeField] private Vector3 doorRotationAxis = new Vector3(0f, 1f, 0f);
    [SerializeField] private float leftDoorOpenAngle = -105f;
    [SerializeField] private float rightDoorOpenAngle = 105f;
    [SerializeField] private float doorSwingSpeed = 6f;

    [Header("Camera & Hanging Bar Slots")]
    [SerializeField] private Transform cameraAnchor;
    [SerializeField] private List<Transform> snapSlots = new List<Transform>();

    [Header("Visibility While Closed")]
    [Tooltip("Temporarily hides hung clothes while cabinet doors are shut so oversized models don't poke through.")]
    [SerializeField] private bool hideStoredClothesWhenClosed = true;

    [Header("Optional Scoring Reference")]
    [SerializeField] private ScoreDisplay scoreDisplay;
    [SerializeField] private bool awardScoreOnPlace = true;

    private Quaternion leftClosedRot;
    private Quaternion leftOpenRot;
    private Quaternion rightClosedRot;
    private Quaternion rightOpenRot;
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

        Vector3 axis = doorRotationAxis.sqrMagnitude > 0.001f ? doorRotationAxis.normalized : Vector3.up;

        if (leftDoor != null)
        {
            leftClosedRot = leftDoor.localRotation;
            leftOpenRot = leftClosedRot * Quaternion.AngleAxis(leftDoorOpenAngle, axis);
        }

        if (rightDoor != null)
        {
            rightClosedRot = rightDoor.localRotation;
            rightOpenRot = rightClosedRot * Quaternion.AngleAxis(rightDoorOpenAngle, axis);
        }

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
        if (leftDoor != null)
        {
            Quaternion targetLeft = isOpen ? leftOpenRot : leftClosedRot;
            leftDoor.localRotation = Quaternion.Slerp(leftDoor.localRotation, targetLeft, Time.deltaTime * doorSwingSpeed);
        }

        if (rightDoor != null)
        {
            Quaternion targetRight = isOpen ? rightOpenRot : rightClosedRot;
            rightDoor.localRotation = Quaternion.Slerp(rightDoor.localRotation, targetRight, Time.deltaTime * doorSwingSpeed);
        }
    }

    public void OpenCabinet()
    {
        isOpen = true;
        if (hideStoredClothesWhenClosed)
        {
            SetStoredItemsVisible(true);
        }
    }

    public void CloseCabinet()
    {
        isOpen = false;
        if (hideStoredClothesWhenClosed)
        {
            SetStoredItemsVisible(false);
        }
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
        item.ApplyHangTransform(targetSlot.position, targetSlot.rotation, yRotation);

        SetItemVisible(item, isOpen || !hideStoredClothesWhenClosed);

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

        SetItemVisible(item, true);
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

    private void SetStoredItemsVisible(bool visible)
    {
        foreach (var pair in slotOccupants)
        {
            if (pair.Value != null)
            {
                SetItemVisible(pair.Value, visible);
            }
        }
    }

    private void SetItemVisible(InteractableItem item, bool visible)
    {
        if (item == null) return;

        // Toggle Renderers & Colliders instead of SetActive(false) so LevelObjectiveManager still counts stored clothes
        foreach (var rend in item.GetComponentsInChildren<Renderer>())
        {
            if (rend != null) rend.enabled = visible;
        }

        foreach (var col in item.GetComponentsInChildren<Collider>())
        {
            if (col != null) col.enabled = visible;
        }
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
        if (item.IsUnfoldedClothes || item.Tag == ItemTag.Needed)
        {
            delta = isPlacing ? item.CabinetPlacementPoints : -item.CabinetPlacementPoints;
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