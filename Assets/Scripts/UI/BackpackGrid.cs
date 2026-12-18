using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameDevelopmentProject.UI
{
    // Only the backpack view changes. InventoryUI still creates, binds and selects the slots.
    [DisallowMultipleComponent]
    internal sealed class BackpackGrid : MonoBehaviour
    {
        private const float Gap = 16f;
        private ScrollRect scroll;
        private InventoryUI inventory;
        private Vector2 lastSize;
        private RectTransform canvasRoot;
        private RectTransform window;
        private CanvasGroup scrollbarGroup;
        private TextMeshProUGUI clock;
        private TextMeshProUGUI summary;
        private TextMeshProUGUI empty;
        private GameplayHUDController hud;
        private Quest.Uas.UasRescueController rescue;
        private string lastClock;
        private const float Header = 118f;
        private const float Footer = 72f;
        private bool dirty = true;
        private bool returnToTop = true;

        internal static void Attach(InventoryUI inventory)
        {
            if (inventory == null) return;
            foreach (var scroll in inventory.GetComponentsInChildren<ScrollRect>(true))
            {
                var content = scroll.content;
                if (content == null || scroll.viewport == null || !scroll.horizontal ||
                    !content.TryGetComponent(out HorizontalLayoutGroup row) ||
                    !content.TryGetComponent(out ContentSizeFitter fitter)) continue;

                row.enabled = false;
                fitter.enabled = false;
                var grid = content.gameObject.AddComponent<BackpackGrid>();
                grid.Configure(inventory, scroll);
                return;
            }
        }

        private void Configure(InventoryUI owner, ScrollRect view)
        {
            inventory = owner;
            scroll = view;
            inventory.OnInventoryOpened += ResetScroll;
            hud = GameplayHUDController.Instance;
            rescue = FindFirstObjectByType<Quest.Uas.UasRescueController>();
            BuildWindow();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 60f;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            var bar = scroll.horizontalScrollbar;
            scroll.horizontalScrollbar = null;
            if (bar != null)
            {
                if (!bar.TryGetComponent(out scrollbarGroup))
                    scrollbarGroup = bar.gameObject.AddComponent<CanvasGroup>();
                bar.SetDirection(Scrollbar.Direction.BottomToTop, true);
                var track = (RectTransform)bar.transform;
                track.anchorMin = new Vector2(1f, 0f);
                track.anchorMax = Vector2.one;
                track.pivot = new Vector2(1f, 1f);
                track.offsetMin = new Vector2(-24f, Footer + Gap);
                track.offsetMax = new Vector2(-12f, -Header - Gap);
                if (bar.TryGetComponent(out Image rail)) rail.color = CherzoUiTheme.Recessed;
                if (bar.targetGraphic != null) bar.targetGraphic.color = CherzoUiTheme.Tungsten;
                if (bar.handleRect != null && bar.handleRect.parent is RectTransform slide)
                {
                    CherzoUiTheme.StretchFull(slide);
                    bar.handleRect.sizeDelta = Vector2.zero;
                }
                scroll.verticalScrollbar = bar;
                scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }

            var viewport = scroll.viewport;
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(18f, Footer);
            viewport.offsetMax = new Vector2(-30f, -Header);
            var content = scroll.content;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
        }

        private void BuildWindow()
        {
            var canvas = scroll.GetComponentInParent<Canvas>();
            canvasRoot = (RectTransform)canvas.transform;
            if (canvas.TryGetComponent(out CanvasScaler scaler))
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
            }
            window = (RectTransform)scroll.transform;
            if (window.parent.TryGetComponent(out Image scrim)) scrim.color = CherzoUiTheme.Scrim;
            if (window.TryGetComponent(out Image background))
            {
                background.sprite = null;
                background.color = CherzoUiTheme.Surface;
            }
            CherzoUiTheme.CreateHairlineBorder(window, CherzoUiTheme.Stroke);
            var line = CherzoUiTheme.CreateImage(window, "Accent", CherzoUiTheme.Tungsten);
            CherzoUiTheme.AnchorTopStretch(line.rectTransform, 0, 3, 0, 0);

            // Preserve the original close button and its serialized ToggleInventory callback.
            var title = scroll.viewport.Find("InventoryTitle");
            if (title != null) title.gameObject.SetActive(false);
            var close = scroll.viewport.Find("CloseInventoryBtn") as RectTransform;
            if (close != null)
            {
                close.SetParent(window, false);
                close.anchorMin = close.anchorMax = close.pivot = Vector2.one;
                close.anchoredPosition = new Vector2(-34f, -32f);
                close.sizeDelta = new Vector2(128f, 52f);
                if (close.TryGetComponent(out Image back))
                {
                    back.sprite = null;
                    back.color = CherzoUiTheme.Elevated;
                }
                CherzoUiTheme.CreateHairlineBorder(close, CherzoUiTheme.Stroke);
                var label = close.GetComponentInChildren<TextMeshProUGUI>(true);
                if (label != null)
                {
                    label.text = "CLOSE";
                    label.font = CherzoUiTheme.Sans;
                    label.fontSize = 20f;
                    label.color = CherzoUiTheme.PrimaryText;
                    label.alignment = TextAlignmentOptions.Center;
                    label.raycastTarget = false;
                    CherzoUiTheme.StretchFull(label.rectTransform);
                }
            }
            var tag = CherzoUiTheme.CreateText(window, "Category", "PERSONAL EQUIPMENT",
                CherzoUiTheme.RedactionBold, 17f, CherzoUiTheme.Tungsten, TextAlignmentOptions.Left, 3f);
            CherzoUiTheme.AnchorTopStretch(tag.rectTransform, 19, 26, 34, 210);
            var heading = CherzoUiTheme.CreateText(window, "Heading", "Inventory",
                CherzoUiTheme.Cinzel, 42f, CherzoUiTheme.PrimaryText);
            CherzoUiTheme.AnchorTopStretch(heading.rectTransform, 44, 58, 34, 210);
            clock = CherzoUiTheme.CreateText(window, "Clock", "", CherzoUiTheme.Sans,
                21f, CherzoUiTheme.Tungsten, TextAlignmentOptions.Right);
            CherzoUiTheme.AnchorTopStretch(clock.rectTransform, 34, 48, 320, 190);
            var divider = CherzoUiTheme.CreateImage(window, "HeaderRule", CherzoUiTheme.Stroke);
            CherzoUiTheme.AnchorTopStretch(divider.rectTransform, Header - 1, 1, 34, 34);
            divider = CherzoUiTheme.CreateImage(window, "FooterRule", CherzoUiTheme.Stroke);
            CherzoUiTheme.AnchorBottomStretch(divider.rectTransform, Footer - 1, 1, 34, 34);
            var help = CherzoUiTheme.CreateText(window, "Controls", "[CLICK]  Select item      [TAB / ESC]  Close",
                CherzoUiTheme.Sans, 20f, CherzoUiTheme.PrimaryText);
            CherzoUiTheme.AnchorBottomStretch(help.rectTransform, 12, 48, 34, 160);
            summary = CherzoUiTheme.CreateText(window, "ItemCount", "", CherzoUiTheme.Sans,
                20f, CherzoUiTheme.MutedText, TextAlignmentOptions.Right);
            CherzoUiTheme.AnchorBottomStretch(summary.rectTransform, 12, 48, 0, 34);
            empty = CherzoUiTheme.CreateText(window, "Empty", "No items collected yet.",
                CherzoUiTheme.Sans, 26f, CherzoUiTheme.MutedText, TextAlignmentOptions.Center);
            CherzoUiTheme.StretchFull(empty.rectTransform);
        }

        private void ResetScroll()
        {
            returnToTop = true;
            dirty = true;
        }

        private void OnTransformChildrenChanged() => dirty = true;

        private void LateUpdate()
        {
            if (scroll == null || inventory == null || !inventory.IsInventoryOpen) return;
            string time = hud != null ? hud.FacilityTime : string.Empty;
            bool inRescue = rescue != null && rescue.IsEncounterActive;
            if (lastClock != time || dirty)
            {
                lastClock = time;
                clock.text = inRescue
                    ? $"RESCUE  {Mathf.CeilToInt(rescue.TimeRemaining)}s    /    HITS  {rescue.HitsTaken}/{Quest.Uas.UasRescueController.HitLimit}"
                    : $"FACILITY   /   {time}";
            }

            Vector2 area = canvasRoot.rect.size;
            if (area.x <= 0f || area.y <= 0f || (!dirty && lastSize == area)) return;
            lastSize = area;
            dirty = false;
            var content = scroll.content;
            int count = content.childCount;
            empty.enabled = count == 0;
            summary.text = count == 1 ? "1 ITEM" : $"{count} ITEMS";
            // Keep the original 1800 x 800 footprint at 1920 x 1080, even for an empty bag.
            window.sizeDelta = new Vector2(area.x * (1800f / 1920f), Mathf.Min(800f, area.y - 72f));
            int columns = Mathf.Clamp(Mathf.FloorToInt((window.rect.width - 48f) / 300f), 1, 4);
            int rows = Mathf.CeilToInt((float)count / columns);
            Vector2 size = scroll.viewport.rect.size;
            float width = (size.x - (columns + 1) * Gap) / columns;
            float height = Mathf.Max(245f, (size.y - 3f * Gap) * 0.5f);
            content.sizeDelta = new Vector2(0f, Mathf.Max(size.y, Gap + rows * (height + Gap)));
            if (scrollbarGroup != null)
            {
                // Ignore subpixel differences between the masked viewport and content at fractional scales.
                bool overflow = content.sizeDelta.y > size.y + 0.5f;
                scrollbarGroup.alpha = overflow ? 1f : 0f;
                scrollbarGroup.blocksRaycasts = overflow;
            }
            for (int i = 0; i < content.childCount; i++)
            {
                var slot = (RectTransform)content.GetChild(i);
                slot.anchorMin = slot.anchorMax = new Vector2(0f, 1f);
                slot.pivot = new Vector2(0f, 1f);
                slot.sizeDelta = new Vector2(width, height);
                slot.anchoredPosition = new Vector2(Gap + i % columns * (width + Gap),
                    -Gap - i / columns * (height + Gap));
                FitSlot(slot, width, height);
            }
            if (!returnToTop) return;
            scroll.StopMovement();
            content.anchoredPosition = Vector2.zero;
            returnToTop = false;
        }

        private static void FitSlot(RectTransform slot, float width, float height)
        {
            if (!slot.TryGetComponent(out ItemSlotUIScript item) || item.Data == null) return;
            bool equipped = PickUpController.Instance != null && PickUpController.Instance.IsHoldingItem(item.Data.id);
            if (slot.TryGetComponent(out Image card))
            {
                card.sprite = null;
                card.color = Color.white;
            }
            if (slot.TryGetComponent(out Button button))
            {
                var colors = button.colors;
                colors.normalColor = equipped ? new Color(0.24f, 0.20f, 0.14f) : CherzoUiTheme.Elevated;
                colors.highlightedColor = new Color(0.31f, 0.26f, 0.18f);
                colors.selectedColor = colors.highlightedColor;
                colors.pressedColor = CherzoUiTheme.Stroke;
                button.colors = colors;
            }

            // All source sprites retain their original identity. Use one matte for opaque and alpha art.
            var matte = slot.Find("Preview") as RectTransform;
            if (matte == null)
            {
                matte = CherzoUiTheme.CreateImage(slot, "Preview", Color.black).rectTransform;
                matte.SetAsFirstSibling();
                CherzoUiTheme.CreateHairlineBorder(slot, equipped ? CherzoUiTheme.Tungsten : CherzoUiTheme.Stroke, 2f);
                if (equipped)
                {
                    var badge = CherzoUiTheme.CreateText(slot, "Equipped", "EQUIPPED", CherzoUiTheme.RedactionBold,
                        16f, CherzoUiTheme.Tungsten, TextAlignmentOptions.Left, 2f);
                    CherzoUiTheme.AnchorTopStretch(badge.rectTransform, 12, 24, 18, 48);
                }
            }
            CherzoUiTheme.StretchFull(matte, 10f);
            matte.offsetMin = new Vector2(10f, 60f);
            if (item.Icon != null)
            {
                var icon = item.Icon.rectTransform;
                icon.anchorMin = icon.anchorMax = icon.pivot = Vector2.one * 0.5f;
                icon.anchoredPosition = new Vector2(0f, 15f);
                icon.sizeDelta = Vector2.one * Mathf.Min(width - 48f, height - 110f);
                item.Icon.raycastTarget = false;
            }
            if (item.StackLabel != null)
            {
                var stack = item.StackLabel;
                stack.font = CherzoUiTheme.Sans;
                stack.fontSize = 19f;
                stack.alignment = TextAlignmentOptions.Right;
                stack.color = CherzoUiTheme.PrimaryText;
                CherzoUiTheme.AnchorTopStretch(stack.rectTransform, 12, 24, 0, 18);
                stack.transform.SetAsLastSibling();
            }
            if (item.Label == null) return;
            var label = item.Label;
            label.font = CherzoUiTheme.Sans;
            label.alignment = TextAlignmentOptions.Center;
            label.color = CherzoUiTheme.PrimaryText;
            CherzoUiTheme.AnchorBottomStretch(label.rectTransform, 6f, 48f, 10f, 10f);
            label.enableAutoSizing = true;
            label.fontSizeMin = 16f;
            label.fontSizeMax = 24f;
            label.textWrappingMode = TextWrappingModes.Normal;
        }

        private void OnDestroy()
        {
            if (inventory != null) inventory.OnInventoryOpened -= ResetScroll;
        }
    }
}
