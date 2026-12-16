using UnityEngine;

public class ItemPickup : MonoBehaviour
{
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private float interactionRange = 3f;

    private Inventory inventory;
    private PlayerInteraction playerInteraction;

    void Awake()
    {
        inventory = GetComponent<Inventory>();
        playerInteraction = GetComponent<PlayerInteraction>();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F))
        {
            TryInteract();
        }
    }

    private void TryInteract()
    {
        if (playerInteraction != null && playerInteraction.IsHolding)
        {
            if (playerInteraction.HeldBody.TryGetComponent(out InteractableItem heldItem))
            {
                playerInteraction.ForceRelease();
                heldItem.Collect(inventory);
                return;
            }
        }

        if (Physics.Raycast(cameraTransform.position, cameraTransform.forward, out RaycastHit hit, interactionRange))
        {
            if (hit.collider.TryGetComponent(out InteractableItem item))
            {
                item.Collect(inventory);
            }
        }
    }
}