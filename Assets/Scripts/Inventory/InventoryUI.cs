using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class InventoryUI : MonoBehaviour
{
    [SerializeField] private GameObject m_slotPrefab;
    [SerializeField] private GameObject m_inventoryPanel;
    [SerializeField] private Transform m_contentContainer;

    [SerializeField, Range(0f, 1f)] float fadeTime = 0.2f;

    private CanvasGroup inventoryCanvasGroup;
    private InventoryUIAnimator inventoryUIAnimator;
    public event System.Action OnInventoryOpened;
    public event System.Action OnInventoryClosed;
    public event System.Action<InventoryItemData> OnItemSelected;
    private bool m_isSubscribed = false;
    private bool isInventoryOpen;
    private GameDevelopmentProject.Quest.VirtualTerminalUI cachedTerminal;
    private GameDevelopmentProject.UI.GameplayHUDController cachedHud;
    private GameDevelopmentProject.UI.ItGuideDocumentViewer itGuideViewer;

    private void Start()
    {
        inventoryUIAnimator = GetComponent<InventoryUIAnimator>();
        inventoryCanvasGroup = m_inventoryPanel != null ? m_inventoryPanel.GetComponent<CanvasGroup>() : null;
        cachedTerminal = FindFirstObjectByType<GameDevelopmentProject.Quest.VirtualTerminalUI>();
        cachedHud = FindFirstObjectByType<GameDevelopmentProject.UI.GameplayHUDController>();
        
        if (m_contentContainer == null)
        {
            m_contentContainer = transform;
        }
        
        if (m_inventoryPanel != null)
        {
            m_inventoryPanel.SetActive(true);
            isInventoryOpen = false;
            if (inventoryUIAnimator != null && inventoryCanvasGroup != null)
            {
                inventoryUIAnimator.InventoryInitialize(inventoryCanvasGroup);
            }
        }

        TrySubscribe();
    }

    public bool IsOpen => m_inventoryPanel != null && m_inventoryPanel.activeSelf;
    public bool IsInventoryOpen => isInventoryOpen;
    public bool IsDocumentViewerOpen => itGuideViewer != null && itGuideViewer.IsOpen;

    private void InventoryVisibility()
    {
        if (m_inventoryPanel == null)
        {
            Debug.LogError("[InventoryUI] m_inventoryPanel is NOT assigned in the Inspector!");
            return;
        }

        if ((cachedTerminal != null && cachedTerminal.IsOpen) ||
            (cachedHud != null && cachedHud.IsGameOver))
        {
            return;
        }

        if (isInventoryOpen && itGuideViewer != null && itGuideViewer.IsOpen)
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                itGuideViewer.Close(animate: true);
                return;
            }

            if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
            {
                itGuideViewer.Close(animate: false);
                ToggleInventory();
                return;
            }
        }

        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
        {
            ToggleInventory();
        }
    }

    public void ToggleInventory()
    {
        if (m_inventoryPanel == null) return;

        bool newState = !isInventoryOpen;
        GameDevelopmentProject.Audio.CherzoAudioManager.Instance?.PlayInventoryToggle(newState);

        if (newState)
        {
            OnUpdateInventory();
            if (inventoryUIAnimator != null && inventoryCanvasGroup != null)
            {
                inventoryUIAnimator.InventoryFadeIn(inventoryCanvasGroup, fadeTime);
            }
            OnInventoryOpened?.Invoke();
            isInventoryOpen = true;
        }
        else
        {
            if (itGuideViewer != null && itGuideViewer.IsOpen)
            {
                itGuideViewer.Close(animate: false);
            }
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
            if (inventoryUIAnimator != null && inventoryCanvasGroup != null)
            {
                inventoryUIAnimator.InventoryFadeOut(inventoryCanvasGroup, fadeTime);
            }
            OnInventoryClosed?.Invoke();
            isInventoryOpen = false;
        }
    }

    private void OnEnable()
    {
        TrySubscribe();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void Update()
    {
        TrySubscribe();
        InventoryVisibility();
    }

    private void TrySubscribe()
    {
        if (m_isSubscribed) return;

        if (InventorySystem.current != null)
        {
            InventorySystem.current.onInventoryChangedEvent += OnUpdateInventory;
            m_isSubscribed = true;
        }
    }

    private void Unsubscribe()
    {
        if (m_isSubscribed && InventorySystem.current != null)
        {
            InventorySystem.current.onInventoryChangedEvent -= OnUpdateInventory;
        }
        m_isSubscribed = false;
    }

    private void OnUpdateInventory()
    {
        if (m_inventoryPanel != null && !m_inventoryPanel.activeInHierarchy) return;

        if (InventorySystem.current == null || InventorySystem.current.inventory == null) return;

        Debug.Log("[InventoryUI] Event received! Redrawing slots. Total items: " + InventorySystem.current.inventory.Count);
        
        for (int i = m_contentContainer.childCount - 1; i >= 0; i--)
        {
            Destroy(m_contentContainer.GetChild(i).gameObject);
        }
        
        DrawInventory();
    }

    public void DrawInventory()
    {
        foreach (InventoryItem item in InventorySystem.current.inventory)
        {
            AddInventorySlot(item);
        }
    }

    public void AddInventorySlot(InventoryItem item)
    {
        if (m_slotPrefab == null)
        {
            Debug.LogError("[InventoryUI] Error: m_slotPrefab is NULL on " + gameObject.name);
            return;
        }

        GameObject obj = Instantiate(m_slotPrefab, m_contentContainer, false);

        ItemSlotUIScript slot = obj.GetComponent<ItemSlotUIScript>();
        if (slot != null)
        {
            slot.Set(item);
            slot.OnItemSelected += HandleItemSelected;
        }
        else
        {
            Debug.LogError("[InventoryUI] Error: ItemSlotScript missing on prefab!");
        }
    }

    private void HandleItemSelected(InventoryItemData itemData)
    {
        if (itemData != null && itemData.id == GameDevelopmentProject.Quest.QuestGameplayIds.GuideItem)
        {
            if (itGuideViewer == null)
            {
                itGuideViewer = GetComponent<GameDevelopmentProject.UI.ItGuideDocumentViewer>();
                if (itGuideViewer == null)
                {
                    itGuideViewer = gameObject.AddComponent<GameDevelopmentProject.UI.ItGuideDocumentViewer>();
                }
            }

            itGuideViewer.Open(
                itemData,
                onEquip: () =>
                {
                    OnItemSelected?.Invoke(itemData);
                    ToggleInventory();
                },
                onClosed: null);
            return;
        }

        OnItemSelected?.Invoke(itemData);
        ToggleInventory();
    }
}
