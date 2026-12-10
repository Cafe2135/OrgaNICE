using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class StorageInteractionController : MonoBehaviour
{
    [SerializeField] private Camera playerCamera;
    [SerializeField] private Inventory inventory;
    [SerializeField] private InventorySelector inventorySelector;
    [SerializeField] private float interactRange = 4f;
    [SerializeField] private LayerMask storageLayer = ~0;

    [Header("Gameplay Scripts to Pause in Storage View")]
    [Tooltip("Drag your Player Camera Look and Movement scripts here so moving the mouse to drag doesn't shake the camera.")]
    [SerializeField] private MonoBehaviour[] componentsToDisableInStorage;

    private SmallStorage activeDrawer;
    private CabinetStorage activeCabinet;
    private bool isInStorageView = false;
    private bool justExitedThisFrame = false;

    private Vector3 originalCamPos;
    private Quaternion originalCamRot;

    private InteractableItem draggedItem;
    private int originInventoryIndex = -1;
    private Transform originSlotTransform;
    private SmallStorage originDrawer;
    private float currentDragYRotation = 0f;
    private enum DragSource { None, Inventory, Drawer, Cabinet }
    private DragSource currentDragSource = DragSource.None;

    public static bool IsInStorageMode { get; private set; } = false;
    public static bool JustExitedStorage { get; private set; } = false;

    private Transform ActiveCameraAnchor => activeDrawer != null ? activeDrawer.CameraAnchor : (activeCabinet != null ? activeCabinet.CameraAnchor : null);

    void Awake()
    {
        if (inventory == null) inventory = GetComponent<Inventory>();
        if (inventorySelector == null) inventorySelector = GetComponent<InventorySelector>();
        if (playerCamera == null) playerCamera = Camera.main;
    }

    void Update()
    {
        if (justExitedThisFrame)
        {
            justExitedThisFrame = false;
            JustExitedStorage = false;
        }

        if (Input.GetKeyDown(KeyCode.F))
        {
            if (isInStorageView)
            {
                ExitStorageView();
                return;
            }
            else if (!JustExitedStorage && !ChecklistUI.IsChecklistOpen && !LevelIntroPanel.IsIntroOpen)
            {
                TryEnterStorageView();
            }
        }

        if (isInStorageView)
        {
            if (activeDrawer != null)
            {
                HandleDrawerCycling();
            }

            UpdateCameraToAnchor();
            HandleStorageDragging();
        }
    }

    private void HandleDrawerCycling()
    {
        StorageGroup group = activeDrawer.GetComponentInParent<StorageGroup>();
        if (group == null) return;

        SmallStorage nextDrawer = null;

        if (Input.GetKeyDown(KeyCode.UpArrow))
        {
            nextDrawer = group.GetAdjacentDrawer(activeDrawer, -1);
        }
        else if (Input.GetKeyDown(KeyCode.DownArrow))
        {
            nextDrawer = group.GetAdjacentDrawer(activeDrawer, +1);
        }

        if (nextDrawer != null && nextDrawer.CameraAnchor != null)
        {
            activeDrawer.CloseDrawer();
            activeDrawer = nextDrawer;
            activeDrawer.OpenDrawer();
        }
    }

    private void TryEnterStorageView()
    {
        if (playerCamera == null) return;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        if (Physics.Raycast(ray, out RaycastHit hit, interactRange, storageLayer, QueryTriggerInteraction.Collide))
        {
            SmallStorage drawer = hit.collider.GetComponentInParent<SmallStorage>();
            if (drawer != null && drawer.CameraAnchor != null)
            {
                EnterDrawerStorage(drawer);
                return;
            }

            StorageGroup group = hit.collider.GetComponentInParent<StorageGroup>();
            if (group != null)
            {
                SmallStorage firstDrawer = group.GetFirstAvailableDrawer();
                if (firstDrawer != null && firstDrawer.CameraAnchor != null)
                {
                    EnterDrawerStorage(firstDrawer);
                    return;
                }
            }

            CabinetStorage cabinet = hit.collider.GetComponentInParent<CabinetStorage>();
            if (cabinet != null && cabinet.CameraAnchor != null)
            {
                EnterCabinetStorage(cabinet);
                return;
            }
        }
    }

    private void EnterDrawerStorage(SmallStorage drawer)
    {
        activeDrawer = drawer;
        activeCabinet = null;
        StartStorageView();
        activeDrawer.OpenDrawer();
    }

    private void EnterCabinetStorage(CabinetStorage cabinet)
    {
        activeCabinet = cabinet;
        activeDrawer = null;
        StartStorageView();
        activeCabinet.OpenCabinet();
    }

    private void StartStorageView()
    {
        isInStorageView = true;
        IsInStorageMode = true;

        SetGameplayComponentsEnabled(false);

        originalCamPos = playerCamera.transform.position;
        originalCamRot = playerCamera.transform.rotation;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        UpdateInventoryVisuals(true);
    }

    private void ExitStorageView()
    {
        if (draggedItem != null) CancelDrag();

        if (activeDrawer != null) activeDrawer.CloseDrawer();
        if (activeCabinet != null) activeCabinet.CloseCabinet();

        isInStorageView = false;
        IsInStorageMode = false;
        justExitedThisFrame = true;
        JustExitedStorage = true;

        SetGameplayComponentsEnabled(true);

        playerCamera.transform.position = originalCamPos;
        playerCamera.transform.rotation = originalCamRot;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        UpdateInventoryVisuals(false);
        activeDrawer = null;
        activeCabinet = null;
    }

    private void SetGameplayComponentsEnabled(bool enabledState)
    {
        if (componentsToDisableInStorage == null) return;

        foreach (var comp in componentsToDisableInStorage)
        {
            if (comp != null)
            {
                comp.enabled = enabledState;
            }
        }
    }

    private void UpdateCameraToAnchor()
    {
        Transform anchor = ActiveCameraAnchor;
        if (anchor != null)
        {
            playerCamera.transform.position = Vector3.Lerp(playerCamera.transform.position, anchor.position, Time.deltaTime * 10f);
            playerCamera.transform.rotation = Quaternion.Slerp(playerCamera.transform.rotation, anchor.rotation, Time.deltaTime * 10f);
        }
    }

    private bool CanPlaceInCurrentStorage(InteractableItem item)
    {
        if (item == null) return false;

        if (activeDrawer != null)
        {
            return item.IsStandardItem && item.Size == ItemSize.Small;
        }

        if (activeCabinet != null)
        {
            return item.IsUnfoldedClothes;
        }

        return false;
    }

    private void HandleStorageDragging()
    {
        Transform anchor = ActiveCameraAnchor;
        if (anchor == null) return;

        // 1. START DRAGGING
        if (Input.GetMouseButtonDown(0) && draggedItem == null)
        {
            int clickedSlot = GetClickedInventorySlotIndex();
            if (clickedSlot != -1 && clickedSlot < inventory.Items.Count)
            {
                var itemData = inventory.Items[clickedSlot];
                if (itemData.sourceObject != null && itemData.sourceObject.TryGetComponent(out InteractableItem item))
                {
                    if (CanPlaceInCurrentStorage(item))
                    {
                        StartDragFromInventory(clickedSlot, item);
                    }
                }
            }
            else
            {
                Ray ray = playerCamera.ScreenPointToRay(Input.mousePosition);
                RaycastHit[] hits = Physics.RaycastAll(ray, 15f);
                System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));

                foreach (var hit in hits)
                {
                    InteractableItem item = hit.collider.GetComponentInParent<InteractableItem>();
                    if (item != null && CanPlaceInCurrentStorage(item))
                    {
                        if (activeDrawer != null)
                        {
                            Transform slot = activeDrawer.GetSlotOfItem(item);
                            if (slot != null)
                            {
                                StartDragFromStorage(slot, item, DragSource.Drawer);
                                break;
                            }
                        }
                        else if (activeCabinet != null)
                        {
                            Transform slot = activeCabinet.GetSlotOfItem(item);
                            if (slot != null)
                            {
                                StartDragFromStorage(slot, item, DragSource.Cabinet);
                                break;
                            }
                        }
                    }
                }
            }
        }

        // 2. WHILE DRAGGING
        if (draggedItem != null)
        {
            // Allow R rotation only in Drawer/Shelf mode (disabled in Cabinet mode)
            if (activeDrawer != null && Input.GetKeyDown(KeyCode.R))
            {
                currentDragYRotation += 90f;
                if (currentDragYRotation >= 360f) currentDragYRotation -= 360f;
            }

            Ray ray = playerCamera.ScreenPointToRay(Input.mousePosition);

            Vector3 planeNormal = -anchor.forward;
            Vector3 planePosition = GetActiveSlotsCenter(anchor);

            Plane plane = new Plane(planeNormal, planePosition);
            if (plane.Raycast(ray, out float enter))
            {
                Vector3 hitPoint = ray.GetPoint(enter);

                if (activeCabinet != null)
                {
                    Vector3 flatOutward = Vector3.ProjectOnPlane(-anchor.forward, Vector3.up);
                    if (flatOutward.sqrMagnitude < 0.001f) flatOutward = Vector3.forward;
                    Quaternion hangReferenceRot = Quaternion.LookRotation(flatOutward.normalized, Vector3.up);

                    draggedItem.ApplyHangTransform(hitPoint, hangReferenceRot, 0f);
                }
                else
                {
                    draggedItem.transform.position = hitPoint;
                    Quaternion baseFlatRot = draggedItem.GetFlatBaseRotation(anchor);
                    draggedItem.transform.rotation = Quaternion.AngleAxis(currentDragYRotation, Vector3.up) * baseFlatRot;
                }
            }

            if (Input.GetMouseButtonUp(0)) EndDrag();
        }
    }

    private Vector3 GetActiveSlotsCenter(Transform anchor)
    {
        List<Transform> slots = null;
        if (activeCabinet != null) slots = activeCabinet.SnapSlots;
        else if (activeDrawer != null) slots = activeDrawer.SnapSlots;

        if (slots != null && slots.Count > 0)
        {
            Vector3 sum = Vector3.zero;
            int validCount = 0;

            foreach (var slot in slots)
            {
                if (slot != null)
                {
                    sum += slot.position;
                    validCount++;
                }
            }

            if (validCount > 0)
            {
                return sum / validCount;
            }
        }

        return anchor.position + anchor.forward * 1.2f;
    }

    private void StartDragFromInventory(int slotIndex, InteractableItem item)
    {
        currentDragSource = DragSource.Inventory;
        originInventoryIndex = slotIndex;
        originDrawer = null;
        currentDragYRotation = 0f;

        GameObject obj = inventory.RemoveItemAt(slotIndex);
        draggedItem = obj.GetComponent<InteractableItem>();
        draggedItem.gameObject.SetActive(true);

        SetItemCollidersEnabled(draggedItem, false);
        draggedItem.UnlockFromStorage();
        if (draggedItem.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;

        UpdateInventoryVisuals(true);
    }

    private void StartDragFromStorage(Transform slot, InteractableItem item, DragSource source)
    {
        currentDragSource = source;
        originSlotTransform = slot;
        originDrawer = (source == DragSource.Drawer) ? activeDrawer : null;
        currentDragYRotation = 0f;

        if (source == DragSource.Drawer && activeDrawer != null) activeDrawer.RemoveItem(item);
        else if (source == DragSource.Cabinet && activeCabinet != null) activeCabinet.RemoveItem(item);

        draggedItem = item;
        SetItemCollidersEnabled(draggedItem, false);
        if (draggedItem.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
    }

    private void EndDrag()
    {
        Transform targetSlot = null;
        float maxSnapDistance = 1.2f;

        if (activeDrawer != null)
        {
            targetSlot = activeDrawer.GetClosestFreeSlot(draggedItem.transform.position, maxSnapDistance);
        }
        else if (activeCabinet != null)
        {
            Vector3 checkPoint = draggedItem.HangSnapPoint != null
                ? draggedItem.HangSnapPoint.position
                : draggedItem.transform.position;
            targetSlot = activeCabinet.GetClosestFreeSlot(checkPoint, maxSnapDistance);
        }

        // 1. Place into Drawer or Cabinet Slot
        if (targetSlot != null)
        {
            if (activeDrawer != null)
            {
                activeDrawer.PlaceItemInSlot(draggedItem, targetSlot, currentDragYRotation);
                ApplyFlatSlotPlacement(draggedItem, targetSlot, currentDragYRotation);
            }
            else if (activeCabinet != null)
            {
                SetItemCollidersEnabled(draggedItem, true);
                activeCabinet.PlaceItemInSlot(draggedItem, targetSlot, 0f);
            }

            ClearDragState();
            UpdateInventoryVisuals(true);
            return;
        }

        // 2. Return to Inventory if dropped over UI
        if (IsPointerOverInventoryUI())
        {
            if (inventory.Items.Count < 5)
            {
                SetItemCollidersEnabled(draggedItem, true);
                draggedItem.Collect(inventory);
                ClearDragState();
                UpdateInventoryVisuals(true);
                return;
            }
        }

        // 3. Fallback: Return to origin
        CancelDrag();
    }

    private void CancelDrag()
    {
        if (draggedItem == null) return;

        if (currentDragSource == DragSource.Inventory)
        {
            SetItemCollidersEnabled(draggedItem, true);
            inventory.AddItem(draggedItem.ItemName, "", draggedItem.Icon, draggedItem.Tag, draggedItem.gameObject);
            draggedItem.UnlockFromStorage();
            draggedItem.gameObject.SetActive(false);
        }
        else if (currentDragSource == DragSource.Drawer && originSlotTransform != null && originDrawer != null)
        {
            originDrawer.PlaceItemInSlot(draggedItem, originSlotTransform, currentDragYRotation);
            ApplyFlatSlotPlacement(draggedItem, originSlotTransform, currentDragYRotation);
        }
        else if (currentDragSource == DragSource.Cabinet && originSlotTransform != null && activeCabinet != null)
        {
            SetItemCollidersEnabled(draggedItem, true);
            activeCabinet.PlaceItemInSlot(draggedItem, originSlotTransform, 0f);
        }

        ClearDragState();
        UpdateInventoryVisuals(true);
    }

    private void ApplyFlatSlotPlacement(InteractableItem item, Transform slot, float yRotation)
    {
        if (item == null || slot == null) return;

        SetItemCollidersEnabled(item, true);

        Quaternion baseFlatRot = item.GetFlatBaseRotation(slot);
        item.transform.rotation = Quaternion.AngleAxis(yRotation, Vector3.up) * baseFlatRot;

        Physics.SyncTransforms();

        Renderer[] renderers = item.GetComponentsInChildren<Renderer>();
        bool hasBounds = false;
        Bounds combinedBounds = default;

        foreach (var rend in renderers)
        {
            if (rend == null) continue;
            if (!hasBounds)
            {
                combinedBounds = rend.bounds;
                hasBounds = true;
            }
            else
            {
                combinedBounds.Encapsulate(rend.bounds);
            }
        }

        if (!hasBounds)
        {
            foreach (var col in item.GetComponentsInChildren<Collider>())
            {
                if (col == null || col.isTrigger) continue;
                if (!hasBounds)
                {
                    combinedBounds = col.bounds;
                    hasBounds = true;
                }
                else
                {
                    combinedBounds.Encapsulate(col.bounds);
                }
            }
        }

        if (hasBounds)
        {
            float pivotToBottom = item.transform.position.y - combinedBounds.min.y;
            item.transform.position = new Vector3(
                slot.position.x,
                slot.position.y + pivotToBottom + 0.002f,
                slot.position.z
            );
        }
    }

    private void SetItemCollidersEnabled(InteractableItem item, bool enabledState)
    {
        if (item == null) return;
        foreach (var col in item.GetComponentsInChildren<Collider>())
        {
            if (col != null) col.enabled = enabledState;
        }
    }

    private void ClearDragState()
    {
        draggedItem = null;
        originInventoryIndex = -1;
        originSlotTransform = null;
        originDrawer = null;
        currentDragSource = DragSource.None;
    }

    private void UpdateInventoryVisuals(bool storageActive)
    {
        Image[] allImages = FindObjectsByType<Image>(FindObjectsSortMode.None);
        List<Image> iconImages = new List<Image>();

        foreach (var img in allImages)
        {
            if (img.gameObject.name.Contains("Icon") || img.gameObject.name.Contains("Item") || img.gameObject.name.Contains("Slot"))
            {
                iconImages.Add(img);
            }
        }

        for (int i = 0; i < inventory.Items.Count; i++)
        {
            var itemData = inventory.Items[i];
            if (itemData.sourceObject != null && itemData.sourceObject.TryGetComponent(out InteractableItem item))
            {
                bool isCompatible = !storageActive || CanPlaceInCurrentStorage(item);
                Color slotColor = isCompatible ? Color.white : new Color(0.15f, 0.15f, 0.15f, 0.35f);

                foreach (var img in iconImages)
                {
                    if (img.sprite == itemData.icon || img.gameObject.name.EndsWith((i + 1).ToString()))
                    {
                        img.color = slotColor;
                    }
                }
            }
        }
    }

    private int GetClickedInventorySlotIndex()
    {
        PointerEventData eventData = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(eventData, results);

        foreach (var result in results)
        {
            string name = result.gameObject.name;
            for (int i = 0; i < 5; i++)
            {
                if (name.Contains((i + 1).ToString())) return i;
            }
        }
        return -1;
    }

    private bool IsPointerOverInventoryUI()
    {
        PointerEventData eventData = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
        List<RaycastResult> results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(eventData, results);
        return results.Count > 0;
    }
}