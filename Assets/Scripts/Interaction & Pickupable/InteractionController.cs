using DefaultNamespace;
using GameDevelopmentProject.UI;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class InteractionController : MonoBehaviour
{
    [SerializeField] TextMeshProUGUI interactionText;
    [SerializeField] float interactionDistance = 5f;
    [SerializeField] private InventoryUI inventoryUI;

    IInteractable currentTargetedInteractable;
    private bool isInventoryOpen;
    private float suppressInteractionUntilTime;
    private string currentPromptText = string.Empty;
    private string lastRenderedPrompt = string.Empty;

    private Canvas crosshairCanvas;
    private RectTransform crosshairRoot;
    private Image crosshairDot;
    private CanvasGroup bracketsGroup;
    private RectTransform promptRoot;
    private CanvasGroup promptGroup;
    private Image promptKeycapBg;
    private TextMeshProUGUI promptKeycapLabel;
    private TextMeshProUGUI promptActionLabel;
    private bool wasTargetActive;

    public string InteractionText => !string.IsNullOrEmpty(currentPromptText)
        ? currentPromptText
        : (interactionText != null ? interactionText.text : string.Empty);
    public float InteractionDistance => interactionDistance;
    public bool HasTarget => currentTargetedInteractable != null;

    public void SuppressInteraction(float duration = 0.25f)
    {
        suppressInteractionUntilTime = Time.time + duration;
        currentTargetedInteractable = null;
        ClearInteractionText();
    }

    public void ClearInteractionText()
    {
        SetInteractionText(string.Empty);
    }

    public void SetInteractionText(string text)
    {
        string raw = text ?? string.Empty;
        currentPromptText = raw;

        if (interactionText != null)
        {
            interactionText.text = string.Empty;
        }

        UpdatePromptVisuals(raw);
    }

    private void Awake()
    {
        if (inventoryUI == null)
        {
            inventoryUI = FindFirstObjectByType<InventoryUI>();
        }

        if (interactionText == null)
        {
            var texts = FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None);
            foreach (var t in texts)
            {
                if (t != null && t.gameObject.name.ToLower().Contains("interaction"))
                {
                    interactionText = t;
                    break;
                }
            }
        }

        if (interactionText != null)
        {
            interactionText.gameObject.SetActive(false);
        }
        BuildProceduralCrosshair();
    }

    private void OnDestroy()
    {
        if (bracketsGroup != null) iTween.Stop(bracketsGroup.gameObject);
        if (promptRoot != null) iTween.Stop(promptRoot.gameObject);
    }

    private void OnEnable()
    {
        if (inventoryUI == null)
        {
            inventoryUI = FindFirstObjectByType<InventoryUI>();
        }

        if (inventoryUI != null)
        {
            inventoryUI.OnInventoryOpened -= HandleInventoryOpened;
            inventoryUI.OnInventoryOpened += HandleInventoryOpened;
            inventoryUI.OnInventoryClosed -= HandleInventoryClosed;
            inventoryUI.OnInventoryClosed += HandleInventoryClosed;
        }
    }

    private void OnDisable()
    {
        if (inventoryUI != null)
        {
            inventoryUI.OnInventoryOpened -= HandleInventoryOpened;
            inventoryUI.OnInventoryClosed -= HandleInventoryClosed;
        }
    }

    private void HandleInventoryOpened()
    {
        isInventoryOpen = true;
        currentTargetedInteractable = null;
        ClearInteractionText();
    }

    private void HandleInventoryClosed()
    {
        isInventoryOpen = false;
        suppressInteractionUntilTime = Time.time + 0.25f;
        ClearInteractionText();
    }

    public void Update() 
    {
        bool hideHud = isInventoryOpen || Cursor.lockState != CursorLockMode.Locked || Cursor.visible;
        if (crosshairCanvas != null && crosshairCanvas.gameObject.activeSelf == hideHud)
        {
            crosshairCanvas.gameObject.SetActive(!hideHud);
        }

        if (isInventoryOpen || Time.time < suppressInteractionUntilTime)
        {
            currentTargetedInteractable = null;
            SetTargetVisualState(false);
            ClearInteractionText();
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked || Cursor.visible)
        {
            currentTargetedInteractable = null;
            SetTargetVisualState(false);
            ClearInteractionText();
            return;
        }

        UpdateCurrentInteractable();
        SetTargetVisualState(currentTargetedInteractable != null);

        UpdateInteractionText();

        CheckForInteractionInput();
    }

    void UpdateCurrentInteractable()
    {
        if (Camera.main == null) return;
        var ray = Camera.main.ViewportPointToRay(new Vector2(0.5f, 0.5f));

        currentTargetedInteractable = null;

        // 1. Precise ray first, 2. forgiving sphere (0.3m) with line-of-sight check as fallback.
        currentTargetedInteractable =
            FindFirstActiveInteractable(Physics.RaycastAll(ray, interactionDistance, ~0, QueryTriggerInteraction.Ignore), transform, ray.origin, false) ??
            FindFirstActiveInteractable(Physics.SphereCastAll(ray, 0.3f, interactionDistance, ~0, QueryTriggerInteraction.Ignore), transform, ray.origin, true);
    }

    // Returns the nearest interactable that currently has a prompt and is not blocked by a solid wall/door.
    static IInteractable FindFirstActiveInteractable(RaycastHit[] hits, Transform playerRoot, Vector3 rayOrigin, bool requireLineOfSight)
    {
        if (hits == null || hits.Length == 0) return null;

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            if (hit.collider == null || (playerRoot != null && hit.collider.transform.IsChildOf(playerRoot)))
            {
                continue;
            }

            var interactable = hit.collider.GetComponentInParent<IInteractable>();
            if (interactable != null && !string.IsNullOrWhiteSpace(interactable.InteractMsg))
            {
                if (requireLineOfSight && !HasClearLineOfSight(rayOrigin, hit.point, hit.collider, playerRoot))
                {
                    continue;
                }

                return interactable;
            }

            if (!requireLineOfSight && interactable == null && IsStructuralBlocker(hit.collider))
            {
                // Solid structural wall/door hit directly by center ray: do not penetrate through to rooms behind it.
                break;
            }
        }

        return null;
    }

    private static bool IsStructuralBlocker(Collider col)
    {
        if (col == null) return false;
        Transform current = col.transform;
        while (current != null)
        {
            string lower = current.name.ToLowerInvariant();
            if (lower.Contains("tembok") || lower.Contains("pintu") || lower.Contains("wall"))
            {
                return true;
            }
            current = current.parent;
        }
        return false;
    }

    private static bool HasClearLineOfSight(Vector3 origin, Vector3 targetPoint, Collider targetCollider, Transform playerRoot)
    {
        Vector3 delta = targetPoint - origin;
        float distance = delta.magnitude;
        if (distance <= 0.01f) return true;

        RaycastHit[] losHits = Physics.RaycastAll(origin, delta / distance, distance + 0.02f, ~0, QueryTriggerInteraction.Ignore);
        if (losHits == null || losHits.Length == 0) return true;

        System.Array.Sort(losHits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var losHit in losHits)
        {
            if (losHit.collider == null || (playerRoot != null && losHit.collider.transform.IsChildOf(playerRoot)))
            {
                continue;
            }

            if (losHit.collider == targetCollider)
            {
                return true;
            }

            if (losHit.collider.GetComponentInParent<IInteractable>() == null && IsStructuralBlocker(losHit.collider))
            {
                return false;
            }
        }

        return true;
    }

    void UpdateInteractionText()
    {
        if (currentTargetedInteractable == null)
        {
            ClearInteractionText();
            return;
        }

        SetInteractionText(currentTargetedInteractable.InteractMsg);
    }

    private void BuildProceduralCrosshair()
    {
        crosshairCanvas = CherzoUiTheme.CreateOverlayCanvas("CherzoCrosshairCanvas", 11, interactive: false);
        Transform root = crosshairCanvas.transform;

        crosshairRoot = CherzoUiTheme.CreateRect(root, "Reticle");
        crosshairRoot.anchorMin = new Vector2(0.5f, 0.5f);
        crosshairRoot.anchorMax = new Vector2(0.5f, 0.5f);
        crosshairRoot.pivot = new Vector2(0.5f, 0.5f);
        crosshairRoot.sizeDelta = new Vector2(40f, 40f);

        Image shadow = CherzoUiTheme.CreateImage(crosshairRoot, "DotShadow", new Color(0.039f, 0.051f, 0.063f, 0.85f));
        shadow.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        shadow.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        shadow.rectTransform.sizeDelta = new Vector2(6f, 6f);

        crosshairDot = CherzoUiTheme.CreateImage(crosshairRoot, "Dot", CherzoUiTheme.PrimaryText);
        crosshairDot.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        crosshairDot.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        crosshairDot.rectTransform.sizeDelta = new Vector2(4f, 4f);

        RectTransform bracketHolder = CherzoUiTheme.CreateRect(crosshairRoot, "TargetBrackets");
        bracketHolder.anchorMin = new Vector2(0.5f, 0.5f);
        bracketHolder.anchorMax = new Vector2(0.5f, 0.5f);
        bracketHolder.sizeDelta = new Vector2(28f, 24f);
        bracketsGroup = bracketHolder.gameObject.AddComponent<CanvasGroup>();
        bracketsGroup.alpha = 0f;
        CherzoUiTheme.CreateCornerBrackets(bracketHolder, CherzoUiTheme.Tungsten, 7f, 1.5f, 0f);

        // Prompt Pill below reticle
        promptRoot = CherzoUiTheme.CreateRect(root, "InteractionPrompt");
        promptRoot.anchorMin = new Vector2(0.5f, 0.5f);
        promptRoot.anchorMax = new Vector2(0.5f, 0.5f);
        promptRoot.pivot = new Vector2(0.5f, 1f);
        promptRoot.anchoredPosition = new Vector2(0f, -36f);
        promptRoot.sizeDelta = new Vector2(260f, 46f);
        promptGroup = promptRoot.gameObject.AddComponent<CanvasGroup>();
        promptGroup.alpha = 0f;

        Image pillBg = CherzoUiTheme.CreateImage(promptRoot, "Bg", CherzoUiTheme.Recessed);
        CherzoUiTheme.StretchFull(pillBg.rectTransform);
        CherzoUiTheme.CreateHairlineBorder(promptRoot, CherzoUiTheme.Stroke, 1f);

        promptKeycapBg = CherzoUiTheme.CreateImage(promptRoot, "Keycap", CherzoUiTheme.Surface);
        promptKeycapBg.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        promptKeycapBg.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        promptKeycapBg.rectTransform.pivot = new Vector2(0f, 0.5f);
        promptKeycapBg.rectTransform.anchoredPosition = new Vector2(8f, 0f);
        promptKeycapBg.rectTransform.sizeDelta = new Vector2(32f, 32f);
        CherzoUiTheme.CreateHairlineBorder(promptKeycapBg.rectTransform, CherzoUiTheme.Tungsten, 1f);

        promptKeycapLabel = CherzoUiTheme.CreateText(
            promptKeycapBg.rectTransform,
            "KeyText",
            "E",
            CherzoUiTheme.RedactionBold,
            17f,
            CherzoUiTheme.Tungsten,
            TextAlignmentOptions.Center);
        CherzoUiTheme.StretchFull(promptKeycapLabel.rectTransform);

        promptActionLabel = CherzoUiTheme.CreateText(
            promptRoot,
            "ActionLabel",
            string.Empty,
            CherzoUiTheme.Sans,
            18.5f,
            CherzoUiTheme.PrimaryText,
            TextAlignmentOptions.Left);
        promptActionLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
        promptActionLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
        promptActionLabel.rectTransform.offsetMin = new Vector2(48f, 2f);
        promptActionLabel.rectTransform.offsetMax = new Vector2(-14f, -2f);
        promptActionLabel.textWrappingMode = TextWrappingModes.NoWrap;

        promptRoot.gameObject.SetActive(false);
    }

    private void SetTargetVisualState(bool targeted)
    {
        if (wasTargetActive == targeted) return;
        wasTargetActive = targeted;

        if (crosshairDot != null)
        {
            crosshairDot.color = targeted ? CherzoUiTheme.Tungsten : CherzoUiTheme.PrimaryText;
        }

        if (bracketsGroup != null)
        {
            CherzoUiITween.AnimateFade(bracketsGroup.gameObject, targeted ? 1f : 0f, 0.12f, "ReticleFade");
        }
    }

    private void UpdatePromptVisuals(string rawPrompt)
    {
        if (promptRoot == null || promptActionLabel == null) return;

        if (string.IsNullOrWhiteSpace(rawPrompt))
        {
            lastRenderedPrompt = string.Empty;
            if (promptRoot.gameObject.activeSelf)
            {
                promptGroup.alpha = 0f;
                promptRoot.gameObject.SetActive(false);
            }
            return;
        }

        if (promptRoot.gameObject.activeSelf && string.Equals(lastRenderedPrompt, rawPrompt))
        {
            return;
        }
        lastRenderedPrompt = rawPrompt;

        string cleaned = CleanPromptLabel(rawPrompt);
        string lower = cleaned.ToLowerInvariant();
        bool isWarning = lower.Contains("locked") ||
                         lower.Contains("denied") ||
                         lower.Contains("malfunction") ||
                         lower.Contains("restore") ||
                         lower.Contains("requires") ||
                         lower.Contains("missing") ||
                         lower.Contains("hold");

        Color tone = isWarning ? CherzoUiTheme.Crimson : CherzoUiTheme.Tungsten;
        promptActionLabel.text = cleaned;
        promptActionLabel.color = isWarning ? CherzoUiTheme.Crimson : CherzoUiTheme.PrimaryText;
        if (promptKeycapLabel != null)
        {
            promptKeycapLabel.color = tone;
        }
        if (promptKeycapBg != null)
        {
            string[] borderNames = { "BorderTop", "BorderBottom", "BorderLeft", "BorderRight" };
            for (int i = 0; i < borderNames.Length; i++)
            {
                Transform b = promptKeycapBg.transform.Find(borderNames[i]);
                if (b != null && b.TryGetComponent(out Image img))
                {
                    img.color = tone;
                }
            }
        }

        float preferredWidth = promptActionLabel.GetPreferredValues(cleaned).x;
        float pillWidth = Mathf.Clamp(preferredWidth + 68f, 180f, 640f);
        promptRoot.sizeDelta = new Vector2(pillWidth, 46f);

        if (!promptRoot.gameObject.activeSelf)
        {
            promptRoot.gameObject.SetActive(true);
            promptGroup.alpha = 0f;
            CherzoUiITween.AnimateFade(promptRoot.gameObject, 1f, 0.12f, "PromptFade");
        }
    }

    private static string CleanPromptLabel(string raw)
    {
        string text = raw.Trim();
        string[] prefixes =
        {
            "Press [E] to ",
            "Press E to ",
            "[E] to ",
            "[E] - ",
            "[E] ",
            "E - "
        };

        for (int i = 0; i < prefixes.Length; i++)
        {
            string p = prefixes[i];
            if (text.StartsWith(p, System.StringComparison.OrdinalIgnoreCase))
            {
                text = text.Substring(p.Length).TrimStart();
                break;
            }
        }

        if (text.Length > 1 && char.IsLower(text[0]))
        {
            text = char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        return text;
    }

    void CheckForInteractionInput()
    {
        if (isInventoryOpen || Time.time < suppressInteractionUntilTime)
        {
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked || Cursor.visible)
        {
            return;
        }

        if (UnityEngine.EventSystems.EventSystem.current != null &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }

        bool interactPressed = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) ||
                               (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

        if (interactPressed)
        {
            if (currentTargetedInteractable != null)
            {
                currentTargetedInteractable.Interact(this);
            }
            else if (Camera.main != null)
            {
                var ray = Camera.main.ViewportPointToRay(new Vector2(0.5f, 0.5f));
                if (Physics.Raycast(ray, out var hit, interactionDistance))
                {
                    Debug.Log($"[InteractionController] Raycast hit '{hit.collider.name}' (no IInteractable found on it or parent).", hit.collider);
                }
                else
                {
                    Debug.Log($"[InteractionController] Raycast did not hit any collider within {interactionDistance}m.", this);
                }
            }
        }
    }

    private void OnDrawGizmos()
    {
        if (Camera.main != null)
        {
            var ray = Camera.main.ViewportPointToRay(new Vector2(0.5f, 0.5f));
            Gizmos.color = currentTargetedInteractable != null ? Color.green : Color.red;
            Gizmos.DrawRay(ray.origin, ray.direction * interactionDistance);
        }
    }
}   
