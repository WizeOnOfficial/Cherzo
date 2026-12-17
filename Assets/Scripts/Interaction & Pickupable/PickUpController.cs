using UnityEngine;
using UnityEngine.InputSystem;

public class PickUpController : MonoBehaviour
{
    public static PickUpController Instance { get; private set; }

    [SerializeField] Transform pickupHolder;
    [SerializeField] InventoryUI inventoryUI;

    IPickupable currentPickup;
    private bool isInventoryOpened;
    private static readonly Vector3 DefaultHolderLocalPos = new Vector3(0.24f, -0.22f, 0.42f);
    private const float MaxHeldItemExtent = 0.24f;
    private const float WallCheckRadius = 0.10f;
    private const float MinCameraDistance = 0.26f;
    private Unity.Cinemachine.CinemachineCamera cachedPlayerCam;
    private InteractionController cachedInteractionController;
    private Vector3 currentHolderLocalPos = DefaultHolderLocalPos;

    public bool HasPickup => currentPickup != null;
    public IPickupable CurrentPickup => currentPickup;

    public bool IsHoldingItem(string itemId)
    {
        if (string.IsNullOrEmpty(itemId) || currentPickup == null)
        {
            return false;
        }

        if (currentPickup is PhysicsPickup physicsPickup && physicsPickup.referenceItem != null)
        {
            return physicsPickup.referenceItem.id == itemId;
        }

        return false;
    }

    public InventoryItemData GetHeldItemData()
    {
        if (currentPickup is PhysicsPickup physicsPickup)
        {
            return physicsPickup.referenceItem;
        }
        return null;
    }

    private void Awake()
    {
        Instance = this;

        if (inventoryUI == null)
        {
            inventoryUI = FindFirstObjectByType<InventoryUI>();
        }

        cachedInteractionController = GetComponent<InteractionController>();
        cachedPlayerCam = GetComponentInChildren<Unity.Cinemachine.CinemachineCamera>();
        EnsurePickupHolderMounted();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void OnEnable()
    {
        if (inventoryUI == null)
        {
            inventoryUI = FindFirstObjectByType<InventoryUI>();
        }

        if (inventoryUI != null)
        {
            inventoryUI.OnItemSelected -= HandleItemSelected;
            inventoryUI.OnItemSelected += HandleItemSelected;
            inventoryUI.OnInventoryClosed -= HandleInventoryClosed;
            inventoryUI.OnInventoryClosed += HandleInventoryClosed;
            inventoryUI.OnInventoryOpened -= HandleInventoryOpened;
            inventoryUI.OnInventoryOpened += HandleInventoryOpened;
        }
    }

    private void OnDisable()
    {
        if (inventoryUI != null)
        {
            inventoryUI.OnItemSelected -= HandleItemSelected;
            inventoryUI.OnInventoryClosed -= HandleInventoryClosed;
            inventoryUI.OnInventoryOpened -= HandleInventoryOpened;
        }
    }

    public void EnsurePickupHolderMounted()
    {
        if (cachedPlayerCam == null)
        {
            cachedPlayerCam = GetComponentInChildren<Unity.Cinemachine.CinemachineCamera>();
        }

        if (cachedPlayerCam != null)
        {
            if (pickupHolder == null)
            {
                var existing = cachedPlayerCam.transform.Find("Pickup Holder");
                if (existing != null)
                {
                    pickupHolder = existing;
                }
                else
                {
                    var holderGo = new GameObject("Pickup Holder");
                    holderGo.transform.SetParent(cachedPlayerCam.transform, false);
                    pickupHolder = holderGo.transform;
                }
            }
            else if (pickupHolder.parent != cachedPlayerCam.transform)
            {
                pickupHolder.SetParent(cachedPlayerCam.transform, false);
            }

            pickupHolder.localPosition = DefaultHolderLocalPos;
            pickupHolder.localRotation = Quaternion.identity;
            pickupHolder.localScale = Vector3.one;
            currentHolderLocalPos = DefaultHolderLocalPos;
        }
    }

    public void EquipItem(InventoryItemData itemData)
    {
        HandleItemSelected(itemData);
    }

    public void Unequip()
    {
        if (currentPickup != null)
        {
            if (currentPickup is Component comp && comp != null)
            {
                Destroy(comp.gameObject);
            }
            currentPickup = null;
        }
    }

    private void HandleItemSelected(InventoryItemData itemData)
    {
        if (itemData == null) return;

        EnsurePickupHolderMounted();

        if (pickupHolder == null)
        {
            Debug.LogError("[PickUpController] Pickup Holder is not assigned!");
            return;
        }

        // If clicking the same item, unequip (toggle off)
        if (HasPickup)
        {
            if (currentPickup is PhysicsPickup currentPhysics && currentPhysics.referenceItem == itemData)
            {
                Unequip();
                return;
            }
            // If switching to a different item, clean up the previous item first
            Unequip();
        }

        GameObject instance = null;
        if (itemData.prefab != null)
        {
            instance = Instantiate(itemData.prefab);
        }
        else
        {
            Debug.LogWarning($"[PickUpController] Selected item '{itemData.displayName}' has no prefab! Creating fallback visual.");
            instance = GameObject.CreatePrimitive(PrimitiveType.Cube);
            instance.name = $"{itemData.displayName}_Visual";
            instance.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
            var pickup = instance.AddComponent<PhysicsPickup>();
            pickup.referenceItem = itemData;
        }

        IPickupable pickupable = instance.GetComponent<IPickupable>();
        if (pickupable == null)
        {
            Debug.LogError($"Prefab '{instance.name}' does not implement IPickupable!");
            Destroy(instance);
            return;
        }

        if (pickupable is PhysicsPickup pp && pp.referenceItem == null)
        {
            pp.referenceItem = itemData;
        }

        HoldPickup(pickupable);
    }

    private void HandleInventoryOpened()
    {
        isInventoryOpened = true;
    }

    private void HandleInventoryClosed()
    {
        isInventoryOpened = false;
    }

    public void HoldPickup(IPickupable newPickup)
    {
        if (newPickup == null) return;

        EnsurePickupHolderMounted();

        if (currentPickup != null && currentPickup != newPickup)
        {
            Unequip();
        }

        currentPickup = newPickup;
        currentPickup.SetPositionInParent(pickupHolder);
        NormalizeHeldItemScale(currentPickup);
    }

    private static void NormalizeHeldItemScale(IPickupable pickupable)
    {
        if (pickupable is not Component comp || comp == null) return;

        var renderers = comp.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0) return;

        Bounds combined = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            combined.Encapsulate(renderers[i].bounds);
        }

        Vector3 size = combined.size;
        float maxExtent = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        if (maxExtent > MaxHeldItemExtent && maxExtent > 0.0001f)
        {
            comp.transform.localScale *= (MaxHeldItemExtent / maxExtent);
        }
    }

    private void LateUpdate()
    {
        if (!HasPickup || pickupHolder == null || cachedPlayerCam == null)
        {
            return;
        }

        Transform camTf = cachedPlayerCam.transform;
        Vector3 camPos = camTf.position;
        Vector3 idealWorldPos = camTf.TransformPoint(DefaultHolderLocalPos);
        Vector3 toIdeal = idealWorldPos - camPos;
        float idealDist = toIdeal.magnitude;
        if (idealDist < 0.01f)
        {
            return;
        }

        RaycastHit[] hits = Physics.SphereCastAll(
            camPos,
            WallCheckRadius,
            toIdeal / idealDist,
            idealDist + 0.08f,
            ~0,
            QueryTriggerInteraction.Ignore);

        float nearestHit = float.PositiveInfinity;
        if (hits != null)
        {
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || col.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (hits[i].distance < nearestHit)
                {
                    nearestHit = hits[i].distance;
                }
            }
        }

        Vector3 targetLocalPos = DefaultHolderLocalPos;
        if (nearestHit < idealDist + 0.08f)
        {
            float allowedWorldDist = Mathf.Max(MinCameraDistance, nearestHit - 0.12f);
            float ratio = Mathf.Clamp01(allowedWorldDist / idealDist);
            targetLocalPos = DefaultHolderLocalPos * ratio;
            if (nearestHit < 0.30f)
            {
                targetLocalPos.y -= Mathf.Lerp(0f, 0.10f, 1f - Mathf.Clamp01((nearestHit - 0.15f) / 0.15f));
            }
        }

        currentHolderLocalPos = Vector3.Lerp(currentHolderLocalPos, targetLocalPos, Mathf.Clamp01(Time.deltaTime * 22f));
        pickupHolder.localPosition = currentHolderLocalPos;
    }

    void Update()
    {
        CheckDropInput();
        CheckUsePickupInput();
    }

    void CheckDropInput()
    {
        if (Cursor.lockState != CursorLockMode.Locked || Cursor.visible)
        {
            return;
        }

        if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame && HasPickup && !isInventoryOpened)
        {
            if (IsQuestItem(GetHeldItemData()) ||
                (currentPickup is Component pickupComp && pickupComp.GetComponent<GameDevelopmentProject.Quest.InventoryPickupAcquisition>() != null))
            {
                Unequip();
                return;
            }

            currentPickup.Drop(this);
            currentPickup = null;
        }
    }

    void CheckUsePickupInput()
    {
        if (Cursor.lockState != CursorLockMode.Locked || Cursor.visible)
        {
            return;
        }

        if (cachedInteractionController != null && cachedInteractionController.HasTarget)
        {
            return;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && HasPickup && !isInventoryOpened)
        {
            currentPickup.Use();  
        }
    }

    private static bool IsQuestItem(InventoryItemData itemData)
    {
        if (itemData == null || string.IsNullOrEmpty(itemData.id))
        {
            return false;
        }

        return itemData.id == GameDevelopmentProject.Quest.QuestGameplayIds.IdCardItem ||
               itemData.id == GameDevelopmentProject.Quest.QuestGameplayIds.ExternalFuseItem ||
               itemData.id == GameDevelopmentProject.Quest.QuestGameplayIds.GuideItem;
    }
}
