using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class DonationBin : MonoBehaviour
{
    [Header("Validation Rules")]
    [Tooltip("If checked, clothes must have ItemCategory = FoldedClothes to earn points.")]
    [SerializeField] private bool requireFoldedClothes = true;

    [Tooltip("If checked, clothes must have DonationStatus = Donation to earn points.")]
    [SerializeField] private bool requireDonationStatus = true;

    [Header("Scoring")]
    [SerializeField] private ScoreDisplay scoreDisplay;
    [Tooltip("Uses the item's Donation Points field when deducting points for wrong clothes.")]
    [SerializeField] private bool useItemPointsForPenalty = true;
    [SerializeField] private int wrongClothesPenalty = 150;

    [Header("Disposal & Diagnostics")]
    [Tooltip("If true, destroys the clothing GameObject; if false, deactivates it cleanly.")]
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
        TryProcessItem(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryProcessItem(other);
    }

    private void TryProcessItem(Collider other)
    {
        InteractableItem item = other.GetComponentInParent<InteractableItem>();
        if (item == null || processedItems.Contains(item)) return;
        if (item.IsInStorage) return;

        // Ignore non-clothing items so they physically plop inside the bin without disappearing
        if (!item.IsClothes) return;

        // Wait until the player actually drops/releases the item
        if (IsItemHeldByPlayer(item)) return;

        processedItems.Add(item);
        DisposeAndScoreClothes(item);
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

    private void DisposeAndScoreClothes(InteractableItem item)
    {
        item.DetachFromPlacementZone();

        bool foldedValid = !requireFoldedClothes || item.IsFoldedClothes;
        bool donationValid = !requireDonationStatus || item.DonationStatus == DonationTag.Donation;
        bool isCorrectDonation = foldedValid && donationValid;

        if (scoreDisplay == null)
        {
            scoreDisplay = FindFirstObjectByType<ScoreDisplay>(FindObjectsInactive.Include);
        }

        if (scoreDisplay != null)
        {
            if (isCorrectDonation)
            {
                scoreDisplay.AddScore(item.DonationPoints);
                if (enableDebugLogs)
                {
                    Debug.Log($"[DonationBin] Accepted '{item.ItemName}' (+{item.DonationPoints} pts).");
                }
            }
            else
            {
                int penalty = useItemPointsForPenalty ? item.DonationPoints : wrongClothesPenalty;
                scoreDisplay.AddScore(-penalty);
                if (enableDebugLogs)
                {
                    Debug.Log($"[DonationBin] Wrong clothing '{item.ItemName}' (Category: {item.Category}, Status: {item.DonationStatus}) (-{penalty} pts).");
                }
            }
        }

        if (destroyOnDispose)
        {
            Destroy(item.gameObject);
        }
        else
        {
            item.gameObject.SetActive(false);
        }
    }
}