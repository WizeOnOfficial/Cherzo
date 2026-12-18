using System;
using GameDevelopmentProject.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameDevelopmentProject.UI
{
    /// <summary>
    /// Cherzo-branded Hybrid A+C SOP Document Viewer rendered from Inventory when inspecting IT Guide.
    /// Zero OnGUI() calls; uses CherzoUiTheme tokens and CherzoUiITween animations.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ItGuideDocumentViewer : MonoBehaviour
    {
        private Canvas viewerCanvas;
        private RectTransform cardRoot;
        private CanvasGroup cardGroup;
        private TextMeshProUGUI titleLabel;
        private Button equipButton;

        private Action onEquipRequested;
        private Action onClosedCallback;
        private bool isOpen;

        public bool IsOpen => isOpen;

        public void Open(InventoryItemData itemData, Action onEquip, Action onClosed)
        {
            EnsureBuilt();
            onEquipRequested = onEquip;
            onClosedCallback = onClosed;

            if (titleLabel != null)
            {
                string itemTitle = itemData != null && !string.IsNullOrWhiteSpace(itemData.displayName)
                    ? itemData.displayName.ToUpperInvariant()
                    : "IT OPERATIONS GUIDE";
                titleLabel.text = $"{itemTitle}  —  HYDRA ACCESS SOP";
            }

            if (equipButton != null)
            {
                bool hasEquipAction = onEquipRequested != null;
                equipButton.gameObject.SetActive(hasEquipAction);
            }

            isOpen = true;
            viewerCanvas.gameObject.SetActive(true);
            iTween.Stop(cardRoot.gameObject);
            cardRoot.anchoredPosition = Vector2.zero;
            cardRoot.localScale = Vector3.one;

            if (cardGroup != null)
            {
                cardGroup.alpha = 1f;
                cardGroup.interactable = true;
                cardGroup.blocksRaycasts = true;
            }

            CherzoUiITween.AnimatePanelOpen(cardRoot.gameObject, cardGroup, 0.22f);
            CherzoAudioManager.Instance?.PlayUiClick();
        }

        public void Close(bool animate = true)
        {
            if (!isOpen && (viewerCanvas == null || !viewerCanvas.gameObject.activeSelf))
            {
                return;
            }

            isOpen = false;
            Action closedCb = onClosedCallback;
            onClosedCallback = null;
            onEquipRequested = null;

            if (viewerCanvas == null)
            {
                closedCb?.Invoke();
                return;
            }

            if (!animate || cardRoot == null || !gameObject.activeInHierarchy)
            {
                if (cardRoot != null)
                {
                    iTween.Stop(cardRoot.gameObject);
                }
                if (cardGroup != null)
                {
                    cardGroup.alpha = 1f;
                    cardGroup.interactable = false;
                    cardGroup.blocksRaycasts = false;
                }
                viewerCanvas.gameObject.SetActive(false);
                closedCb?.Invoke();
                return;
            }

            if (cardGroup != null)
            {
                cardGroup.interactable = false;
                cardGroup.blocksRaycasts = false;
            }

            CherzoUiITween.AnimatePanelClose(cardRoot.gameObject, cardGroup, () =>
            {
                if (!isOpen)
                {
                    if (cardGroup != null)
                    {
                        cardGroup.alpha = 1f;
                    }
                    if (viewerCanvas != null)
                    {
                        viewerCanvas.gameObject.SetActive(false);
                    }
                }
                closedCb?.Invoke();
            }, 0.14f);
        }

        private void HandleEquipClicked()
        {
            Action equipCb = onEquipRequested;
            Close(animate: false);
            equipCb?.Invoke();
        }

        private void OnDisable()
        {
            if (isOpen)
            {
                Close(animate: false);
            }
        }

        private void OnDestroy()
        {
            if (cardRoot != null)
            {
                iTween.Stop(cardRoot.gameObject);
            }

            if (viewerCanvas != null)
            {
                Destroy(viewerCanvas.gameObject);
                viewerCanvas = null;
            }
        }

        private void EnsureBuilt()
        {
            if (viewerCanvas != null)
            {
                return;
            }

            viewerCanvas = CherzoUiTheme.CreateOverlayCanvas("CherzoItGuideViewerCanvas", 65, interactive: true);
            viewerCanvas.transform.SetParent(transform, false);

            // Scrim backdrop (clicking outside the SOP card returns cleanly to Inventory)
            Image scrim = CherzoUiTheme.CreateImage(viewerCanvas.transform, "Scrim", CherzoUiTheme.Scrim, raycastTarget: true);
            CherzoUiTheme.StretchFull(scrim.rectTransform);
            Button scrimBtn = scrim.gameObject.AddComponent<Button>();
            scrimBtn.transition = Selectable.Transition.None;
            scrimBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            scrimBtn.onClick.AddListener(() => Close(animate: true));

            // Main SOP Card (840 x 700)
            cardRoot = CherzoUiTheme.CreateRect(viewerCanvas.transform, "ItGuideDocumentCard");
            cardRoot.anchorMin = new Vector2(0.5f, 0.5f);
            cardRoot.anchorMax = new Vector2(0.5f, 0.5f);
            cardRoot.pivot = new Vector2(0.5f, 0.5f);
            cardRoot.sizeDelta = new Vector2(840f, 700f);
            cardRoot.anchoredPosition = Vector2.zero;

            cardGroup = cardRoot.gameObject.AddComponent<CanvasGroup>();
            cardGroup.alpha = 1f;

            Image paperBg = CherzoUiTheme.CreateImage(cardRoot, "PaperSurface", CherzoUiTheme.PaperSop, raycastTarget: true);
            CherzoUiTheme.StretchFull(paperBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(cardRoot, CherzoUiTheme.PaperDivider, 1.5f);
            CherzoUiTheme.CreateCornerBrackets(cardRoot, CherzoUiTheme.Tungsten, 16f, 2f, -2f);

            // Top tungsten header rule
            Image topBand = CherzoUiTheme.CreateImage(cardRoot, "TopBand", CherzoUiTheme.Tungsten);
            topBand.rectTransform.anchorMin = new Vector2(0f, 1f);
            topBand.rectTransform.anchorMax = new Vector2(1f, 1f);
            topBand.rectTransform.pivot = new Vector2(0.5f, 1f);
            topBand.rectTransform.sizeDelta = new Vector2(0f, 6f);

            // Kicker & stamp
            TextMeshProUGUI kicker = CherzoUiTheme.CreateText(
                cardRoot,
                "Kicker",
                "DOC-IT-04  //  CHERZO FACILITY IT OPERATIONS",
                CherzoUiTheme.RedactionBold,
                12f,
                CherzoUiTheme.PaperMutedInk,
                TextAlignmentOptions.TopLeft,
                2.4f);
            kicker.rectTransform.anchorMin = new Vector2(0f, 1f);
            kicker.rectTransform.anchorMax = new Vector2(0.72f, 1f);
            kicker.rectTransform.pivot = new Vector2(0f, 1f);
            kicker.rectTransform.anchoredPosition = new Vector2(38f, -26f);
            kicker.rectTransform.sizeDelta = new Vector2(0f, 20f);

            TextMeshProUGUI stamp = CherzoUiTheme.CreateText(
                cardRoot,
                "Stamp",
                "INTERNAL SOP",
                CherzoUiTheme.RedactionBold,
                12f,
                CherzoUiTheme.Crimson,
                TextAlignmentOptions.TopRight,
                2f);
            stamp.rectTransform.anchorMin = new Vector2(0.70f, 1f);
            stamp.rectTransform.anchorMax = new Vector2(1f, 1f);
            stamp.rectTransform.pivot = new Vector2(1f, 1f);
            stamp.rectTransform.anchoredPosition = new Vector2(-38f, -26f);
            stamp.rectTransform.sizeDelta = new Vector2(0f, 20f);

            // Title
            titleLabel = CherzoUiTheme.CreateText(
                cardRoot,
                "Title",
                "IT GUIDE  —  HYDRA ACCESS SOP",
                CherzoUiTheme.Cinzel,
                27f,
                CherzoUiTheme.PaperInk,
                TextAlignmentOptions.TopLeft,
                1.5f);
            titleLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            titleLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            titleLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            titleLabel.rectTransform.anchoredPosition = new Vector2(0f, -52f);
            titleLabel.rectTransform.sizeDelta = new Vector2(-76f, 42f);

            Image divider = CherzoUiTheme.CreateImage(cardRoot, "HeaderRule", CherzoUiTheme.PaperDivider);
            divider.rectTransform.anchorMin = new Vector2(0f, 1f);
            divider.rectTransform.anchorMax = new Vector2(1f, 1f);
            divider.rectTransform.pivot = new Vector2(0.5f, 1f);
            divider.rectTransform.anchoredPosition = new Vector2(0f, -100f);
            divider.rectTransform.sizeDelta = new Vector2(-76f, 2f);

            // Section 1: Workstation Setup
            TextMeshProUGUI setupText = CherzoUiTheme.CreateText(
                cardRoot,
                "SetupSection",
                "<b>1. WORKSTATION & READER SETUP</b>\n" +
                "• Restore facility power and connect the <b>Access Hardware Module</b> at the IT Center server rack to unlock the IT Workstation Terminal.\n" +
                "• Equip your <b>ID Card</b> in hand from Inventory (<color=#8C5E14><b>[TAB]</b></color>) before executing elevation commands so the terminal detects your badge.",
                CherzoUiTheme.Sans,
                16f,
                CherzoUiTheme.PaperInk,
                TextAlignmentOptions.TopLeft);
            setupText.richText = true;
            setupText.textWrappingMode = TextWrappingModes.Normal;
            setupText.lineSpacing = 4f;
            setupText.rectTransform.anchorMin = new Vector2(0f, 1f);
            setupText.rectTransform.anchorMax = new Vector2(1f, 1f);
            setupText.rectTransform.pivot = new Vector2(0.5f, 1f);
            setupText.rectTransform.anchoredPosition = new Vector2(0f, -116f);
            setupText.rectTransform.sizeDelta = new Vector2(-76f, 118f);

            // Section 2: Forensic Console Inset Box with Exact Commands
            RectTransform consoleBox = CherzoUiTheme.CreateRect(cardRoot, "CommandReferenceBox");
            consoleBox.anchorMin = new Vector2(0f, 1f);
            consoleBox.anchorMax = new Vector2(1f, 1f);
            consoleBox.pivot = new Vector2(0.5f, 1f);
            consoleBox.anchoredPosition = new Vector2(0f, -242f);
            consoleBox.sizeDelta = new Vector2(-76f, 250f);

            Image consoleBg = CherzoUiTheme.CreateImage(consoleBox, "ConsoleBg", CherzoUiTheme.Recessed);
            CherzoUiTheme.StretchFull(consoleBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(consoleBox, CherzoUiTheme.Stroke, 1.5f);

            Image consoleTopBar = CherzoUiTheme.CreateImage(consoleBox, "ConsoleTopBar", CherzoUiTheme.Elevated);
            consoleTopBar.rectTransform.anchorMin = new Vector2(0f, 1f);
            consoleTopBar.rectTransform.anchorMax = new Vector2(1f, 1f);
            consoleTopBar.rectTransform.pivot = new Vector2(0.5f, 1f);
            consoleTopBar.rectTransform.sizeDelta = new Vector2(0f, 34f);

            TextMeshProUGUI consoleHeader = CherzoUiTheme.CreateText(
                consoleTopBar.rectTransform,
                "ConsoleHeader",
                "2. HYDRA WORKSTATION CLI  —  VERIFIED COMMAND REFERENCE",
                CherzoUiTheme.RedactionBold,
                12.5f,
                CherzoUiTheme.Tungsten,
                TextAlignmentOptions.Left,
                1.8f);
            CherzoUiTheme.StretchFull(consoleHeader.rectTransform, 12f);

            TextMeshProUGUI consoleBody = CherzoUiTheme.CreateText(
                consoleBox,
                "ConsoleBody",
                "<color=#E8B96B><b>  help</b></color>                   <color=#8D969E>List all supported workstation CLI commands</color>\n" +
                "<color=#E8B96B><b>  help chmod</b></color>             <color=#8D969E>Inspect permission syntax & target format</color>\n" +
                "<color=#E8B96B><b>  ls -l</b></color>                  <color=#8D969E>Display current permission string on id_card</color>\n" +
                "<color=#E8B96B><b>  cat id_card</b></color>            <color=#8D969E>Inspect current ID Card role assignment</color>\n" +
                "<color=#6CC28A><b>  chmod u=rwx id_card</b></color>    <color=#ECE7DC>Elevate ID Card to Control Room Administrator</color>\n" +
                "<color=#E8B96B><b>  clear</b></color>                  <color=#8D969E>Clear terminal session log</color>",
                CherzoUiTheme.Redaction,
                15f,
                CherzoUiTheme.PrimaryText,
                TextAlignmentOptions.TopLeft);
            consoleBody.richText = true;
            consoleBody.textWrappingMode = TextWrappingModes.Normal;
            consoleBody.lineSpacing = 8f;
            consoleBody.rectTransform.anchorMin = new Vector2(0f, 0f);
            consoleBody.rectTransform.anchorMax = new Vector2(1f, 1f);
            consoleBody.rectTransform.offsetMin = new Vector2(18f, 14f);
            consoleBody.rectTransform.offsetMax = new Vector2(-18f, -44f);

            // Section 3: Verification Callout Box
            RectTransform verifyBox = CherzoUiTheme.CreateRect(cardRoot, "VerificationBox");
            verifyBox.anchorMin = new Vector2(0f, 0f);
            verifyBox.anchorMax = new Vector2(1f, 0f);
            verifyBox.pivot = new Vector2(0.5f, 0f);
            verifyBox.anchoredPosition = new Vector2(0f, 86f);
            verifyBox.sizeDelta = new Vector2(-76f, 100f);

            Image verifyBg = CherzoUiTheme.CreateImage(verifyBox, "VerifyBg", CherzoUiTheme.PaperCard);
            CherzoUiTheme.StretchFull(verifyBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(verifyBox, CherzoUiTheme.PaperDivider, 1f);

            TextMeshProUGUI verifyText = CherzoUiTheme.CreateText(
                verifyBox,
                "VerifyText",
                "<b>3. CLEARANCE VERIFICATION</b>\n" +
                "Once <b>id_card</b> confirms <b>rwx (Control Room Administrator)</b>, return to the Control Room scanner while holding your ID Card to unlock access.",
                CherzoUiTheme.Sans,
                15f,
                CherzoUiTheme.PaperInk,
                TextAlignmentOptions.TopLeft);
            verifyText.richText = true;
            verifyText.textWrappingMode = TextWrappingModes.Normal;
            verifyText.lineSpacing = 4f;
            CherzoUiTheme.StretchFull(verifyText.rectTransform, 14f);

            // Footer Buttons
            equipButton = CherzoUiTheme.CreateStyledButton(
                cardRoot,
                "EquipGuideButton",
                "HOLD IN HAND",
                CherzoUiTheme.PaperCard,
                CherzoUiTheme.PaperInk,
                CherzoUiTheme.PaperInk,
                HandleEquipClicked,
                13f,
                CherzoUiTheme.RedactionBold,
                TextAlignmentOptions.Center,
                1.5f);
            RectTransform equipRt = equipButton.GetComponent<RectTransform>();
            equipRt.anchorMin = new Vector2(0f, 0f);
            equipRt.anchorMax = new Vector2(0f, 0f);
            equipRt.pivot = new Vector2(0f, 0f);
            equipRt.anchoredPosition = new Vector2(38f, 22f);
            equipRt.sizeDelta = new Vector2(210f, 44f);

            Button backButton = CherzoUiTheme.CreateStyledButton(
                cardRoot,
                "BackToInventoryButton",
                "BACK TO INVENTORY  [ESC]",
                CherzoUiTheme.PaperInk,
                CherzoUiTheme.Tungsten,
                CherzoUiTheme.PaperSop,
                () => Close(animate: true),
                13f,
                CherzoUiTheme.RedactionBold,
                TextAlignmentOptions.Center,
                1.5f);
            RectTransform backRt = backButton.GetComponent<RectTransform>();
            backRt.anchorMin = new Vector2(1f, 0f);
            backRt.anchorMax = new Vector2(1f, 0f);
            backRt.pivot = new Vector2(1f, 0f);
            backRt.anchoredPosition = new Vector2(-38f, 22f);
            backRt.sizeDelta = new Vector2(276f, 44f);

            viewerCanvas.gameObject.SetActive(false);
        }
    }
}
