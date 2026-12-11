using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class TrashBin : MonoBehaviour
{
    [Header("Scoring")]
    [SerializeField] private ScoreDisplay scoreDisplay;
    [Tooltip("Penalty applied when Needed items or Clothes are thrown in the trash. Uses item's Trash Points if enabled.")]
    [SerializeField] private bool useItemTrashPointsForPenalty = true;
    [SerializeField] private int fallbackPenaltyPoints = 250;
    [SerializeField] private int neutralItemPoints = 0;

    [Header("Disposal & Diagnostics")]
    [SerializeField] private bool destroyOnDispose = false;
    [SerializeField] private bool enableDebugLogs = true;

    private readonly HashSet<InteractableItem> processedItems = new HashSet<InteractableItem>();

    void Awake()
    {
        if (scoreDisplay == null)
        {
            scoreDisplay = FindFirstObjectByType<ScoreDisplay>(FindObjectsInactive.Include);
        }

        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryTrashItem(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryTrashItem(other);
    }

    private void TryTrashItem(Collider other)
    {
        InteractableItem item = other.GetComponentInParent<InteractableItem>();
        if (item == null || processedItems.Contains(item)) return;
        if (item.IsInStorage) return;

        if (IsItemHeldByPlayer(item)) return;

        processedItems.Add(item);
        DisposeAndScoreItem(item);
    }

    private bool IsItemHeldByPlayer(InteractableItem item)
    {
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

    private void DisposeAndScoreItem(InteractableItem item)
    {
        item.DetachFromPlacementZone();

        if (scoreDisplay == null)
        {
            scoreDisplay = FindFirstObjectByType<ScoreDisplay>(FindObjectsInactive.Include);
        }

        int delta = 0;

        if (item.IsClothes)
        {
            int penalty = useItemTrashPointsForPenalty ? item.TrashPoints : fallbackPenaltyPoints;
            delta = -penalty;
        }
        else if (item.Tag == ItemTag.Trash)
        {
            delta = item.TrashPoints;

            // Credit the trash cleanup minor objective
            if (LevelObjectiveManager.Instance != null)
            {
                LevelObjectiveManager.Instance.ReportTrashDestroyed();
            }
        }
        else if (item.Tag == ItemTag.Needed)
        {
            int penalty = useItemTrashPointsForPenalty ? item.TrashPoints : fallbackPenaltyPoints;
            delta = -penalty;
        }
        else
        {
            delta = neutralItemPoints;
        }

        if (scoreDisplay != null && delta != 0)
        {
            scoreDisplay.AddScore(delta);
        }

        if (enableDebugLogs)
        {
            Debug.Log($"[TrashBin] Disposed '{item.ItemName}' (Category: {item.Category}, Tag: {item.Tag}) -> Score change: {delta}.");
        }

        if (destroyOnDispose)
        {
            Destroy(item.gameObject);
        }
        else
        {
            item.gameObject.SetActive(false);
        }

        UpdateGlobalObjectiveProgress();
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