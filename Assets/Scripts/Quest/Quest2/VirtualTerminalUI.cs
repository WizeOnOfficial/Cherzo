using System;
using System.Collections.Generic;
using GameDevelopmentProject.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameDevelopmentProject.Quest
{
    public sealed class VirtualTerminalUI : MonoBehaviour
    {
        [SerializeField] private VirtualTerminalCommandParser commandParser;
        [SerializeField] private TMP_InputField commandInput;
        [SerializeField] private TextMeshProUGUI outputText;
        [SerializeField] private GameObject terminalPanel;
        [SerializeField] private PlayerInputScript playerInputScript;
        [SerializeField] private InteractionController interactionController;
        [SerializeField] private PickUpController pickUpController;
        [SerializeField] private InventoryUI inventoryUI;

        private bool isOpen;
        private bool playerInputWasEnabled;
        private bool interactionControllerWasEnabled;
        private bool pickUpWasEnabled;
        private bool inventoryWasEnabled;
        private string interactionPromptBeforeOpen;

        private Canvas terminalCanvas;
        private RectTransform terminalShellRect;
        private CanvasGroup terminalShellGroup;
        private ScrollRect terminalScrollRect;
        private TextMeshProUGUI runtimeOutputText;
        private TMP_InputField runtimeCommandInput;
        private readonly List<string> logEntries = new List<string>();
        private static readonly Vector2 TerminalShellPos = Vector2.zero;

        public bool IsOpen => isOpen;

        public void Open()
        {
            EnsureDependencies();
            EnsureProceduralUi();

            if (isOpen)
            {
                FocusCommandInput();
                return;
            }

            isOpen = true;

            if (playerInputScript != null)
            {
                playerInputWasEnabled = playerInputScript.enabled;
                playerInputScript.ClearMovementState();
                playerInputScript.enabled = false;
            }

            if (pickUpController != null)
            {
                pickUpWasEnabled = pickUpController.enabled;
                pickUpController.enabled = false;
            }

            if (inventoryUI != null)
            {
                inventoryWasEnabled = inventoryUI.enabled;
                inventoryUI.enabled = false;
            }

            if (interactionController != null)
            {
                interactionControllerWasEnabled = interactionController.enabled;
                interactionPromptBeforeOpen = interactionController.InteractionText;
                interactionController.enabled = false;
                interactionController.ClearInteractionText();
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (terminalPanel != null && terminalPanel != gameObject)
            {
                terminalPanel.SetActive(false);
            }

            if (logEntries.Count == 0)
            {
                AppendLogLine("<color=#8D969E>CHERZO IT WORKSTATION CLI v2.4 — SESSION AUTHENTICATED</color>");
                AppendLogLine("Type <color=#E8B96B>help</color> for available commands.");
            }

            if (terminalCanvas != null)
            {
                terminalCanvas.gameObject.SetActive(true);
                iTween.Stop(terminalShellRect.gameObject);
                terminalShellRect.anchoredPosition = TerminalShellPos;
                CherzoUiITween.AnimatePanelOpen(terminalShellRect.gameObject, terminalShellGroup, 0.22f);
            }

            if (runtimeCommandInput != null)
            {
                runtimeCommandInput.text = string.Empty;
            }
            FocusCommandInput();
        }

        public void Close()
        {
            if (!isOpen)
            {
                return;
            }

            isOpen = false;

            if (terminalPanel != null && terminalPanel != gameObject)
            {
                terminalPanel.SetActive(false);
            }

            if (terminalCanvas != null && terminalCanvas.gameObject.activeSelf)
            {
                if (gameObject.activeInHierarchy && terminalShellRect != null && terminalShellGroup != null)
                {
                    CherzoUiITween.AnimatePanelClose(terminalShellRect.gameObject, terminalShellGroup, () =>
                    {
                        if (!isOpen && terminalCanvas != null)
                        {
                            terminalCanvas.gameObject.SetActive(false);
                        }
                    }, 0.14f);
                }
                else
                {
                    terminalCanvas.gameObject.SetActive(false);
                }
            }

            if (playerInputScript != null)
            {
                playerInputScript.ClearMovementState();
                playerInputScript.enabled = playerInputWasEnabled;
            }

            if (pickUpController != null)
            {
                pickUpController.enabled = pickUpWasEnabled;
            }

            if (inventoryUI != null)
            {
                inventoryUI.enabled = inventoryWasEnabled;
            }

            if (interactionController != null)
            {
                interactionController.enabled = interactionControllerWasEnabled;
                if (interactionControllerWasEnabled)
                {
                    interactionController.SuppressInteraction(0.25f);
                    interactionController.SetInteractionText(interactionPromptBeforeOpen);
                }
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void SubmitCommand()
        {
            if (!isOpen) return;
            EnsureDependencies();
            if (commandParser == null) return;

            string command = runtimeCommandInput != null
                ? runtimeCommandInput.text
                : (commandInput != null ? commandInput.text : string.Empty);

            if (!string.IsNullOrWhiteSpace(command))
            {
                ExecuteCommand(command.Trim());
            }

            if (runtimeCommandInput != null)
            {
                runtimeCommandInput.text = string.Empty;
            }
            if (commandInput != null)
            {
                commandInput.text = string.Empty;
            }

            FocusCommandInput();
        }

        public void SubmitCommandFromInput(string _)
        {
            SubmitCommand();
        }

        private void ExecuteCommand(string command)
        {
            if (commandParser == null)
            {
                EnsureDependencies();
            }

            if (commandParser == null)
            {
                return;
            }

            bool commandSucceeded = commandParser.TryExecuteCommand(command, out string output);
            Audio.CherzoAudioManager.Instance?.PlayTerminalExecute(commandSucceeded);

            if (string.Equals(command, "clear", StringComparison.OrdinalIgnoreCase) && commandSucceeded)
            {
                logEntries.Clear();
                RefreshLogDisplay();
                if (outputText != null) outputText.text = string.Empty;
                return;
            }

            string promptHeader = $"<color=#E8B96B>raka@cherzo-it:~$</color> {EscapeRichText(command)}";
            string statusColor = commandSucceeded ? "#6CC28A" : "#E53935";
            string statusTag = commandSucceeded ? "[✓]" : "[!]";
            string formattedOut = $"<color={statusColor}>{statusTag} {EscapeRichText(output ?? string.Empty)}</color>";

            AppendLogLine(promptHeader);
            AppendLogLine(formattedOut);

            if (outputText != null)
            {
                string resultPrefix = commandSucceeded ? "$ " : "! ";
                outputText.text += $"\n{resultPrefix}{command}\n{output}";
            }

            if (!commandSucceeded && terminalShellRect != null)
            {
                terminalShellRect.anchoredPosition = TerminalShellPos;
                CherzoUiITween.AnimateErrorShake(terminalShellRect.gameObject, 8f, 0.22f);
            }
        }

        private void Update()
        {
            if (!isOpen) return;

            bool escapePressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#if ENABLE_LEGACY_INPUT_MANAGER
            escapePressed |= Input.GetKeyDown(KeyCode.Escape);
#endif

            if (escapePressed)
            {
                Close();
            }
        }

        private void FocusCommandInput()
        {
            if (runtimeCommandInput != null)
            {
                UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(runtimeCommandInput.gameObject);
                runtimeCommandInput.ActivateInputField();
                runtimeCommandInput.Select();
            }
            else if (commandInput != null)
            {
                UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(commandInput.gameObject);
                commandInput.ActivateInputField();
                commandInput.Select();
            }
        }

        private void AppendLogLine(string richLine)
        {
            logEntries.Add(richLine);
            if (logEntries.Count > 120)
            {
                logEntries.RemoveAt(0);
            }
            RefreshLogDisplay();
        }

        private void RefreshLogDisplay()
        {
            if (runtimeOutputText == null) return;

            runtimeOutputText.text = string.Join("\n", logEntries);
            if (terminalScrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                terminalScrollRect.verticalNormalizedPosition = 0f;
            }
        }

        private static string EscapeRichText(string text)
        {
            return string.IsNullOrEmpty(text)
                ? string.Empty
                : text.Replace("<", "&lt;").Replace(">", "&gt;");
        }

        private void EnsureProceduralUi()
        {
            if (terminalCanvas != null) return;

            terminalCanvas = CherzoUiTheme.CreateOverlayCanvas("CherzoItTerminalCanvas", 30, interactive: true);
            Image scrim = CherzoUiTheme.CreateImage(terminalCanvas.transform, "Scrim", CherzoUiTheme.Scrim, raycastTarget: true);
            CherzoUiTheme.StretchFull(scrim.rectTransform);

            terminalShellRect = CherzoUiTheme.CreateRect(terminalCanvas.transform, "TerminalShell");
            terminalShellRect.anchorMin = new Vector2(0.5f, 0.5f);
            terminalShellRect.anchorMax = new Vector2(0.5f, 0.5f);
            terminalShellRect.pivot = new Vector2(0.5f, 0.5f);
            terminalShellRect.anchoredPosition = TerminalShellPos;
            terminalShellRect.sizeDelta = new Vector2(1040f, 640f);
            terminalShellGroup = terminalShellRect.gameObject.AddComponent<CanvasGroup>();

            Image shellBg = CherzoUiTheme.CreateImage(terminalShellRect, "Bg", CherzoUiTheme.Surface, raycastTarget: true);
            CherzoUiTheme.StretchFull(shellBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(terminalShellRect, CherzoUiTheme.Stroke, 1f);
            CherzoUiTheme.CreateCornerBrackets(terminalShellRect, CherzoUiTheme.Tungsten, 16f, 2f, -1f);

            // Header bar
            RectTransform headerBar = CherzoUiTheme.CreateRect(terminalShellRect, "HeaderBar");
            headerBar.anchorMin = new Vector2(0f, 1f);
            headerBar.anchorMax = new Vector2(1f, 1f);
            headerBar.pivot = new Vector2(0.5f, 1f);
            headerBar.sizeDelta = new Vector2(0f, 52f);

            Image headerBg = CherzoUiTheme.CreateImage(headerBar, "HeaderBg", CherzoUiTheme.Elevated);
            CherzoUiTheme.StretchFull(headerBg.rectTransform);
            Image headerDivider = CherzoUiTheme.CreateImage(headerBar, "Divider", CherzoUiTheme.Stroke);
            headerDivider.rectTransform.anchorMin = new Vector2(0f, 0f);
            headerDivider.rectTransform.anchorMax = new Vector2(1f, 0f);
            headerDivider.rectTransform.pivot = new Vector2(0.5f, 0f);
            headerDivider.rectTransform.sizeDelta = new Vector2(0f, 1f);

            TextMeshProUGUI titleText = CherzoUiTheme.CreateText(
                headerBar,
                "Title",
                "IT WORKSTATION // ACCESS CONTROL CLI v2.4",
                CherzoUiTheme.RedactionBold,
                15f,
                CherzoUiTheme.Tungsten,
                TextAlignmentOptions.Left,
                2.5f);
            titleText.rectTransform.anchorMin = new Vector2(0f, 0f);
            titleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            titleText.rectTransform.offsetMin = new Vector2(22f, 0f);
            titleText.rectTransform.offsetMax = new Vector2(-160f, 0f);

            Button exitBtn = CherzoUiTheme.CreateStyledButton(
                headerBar,
                "ExitButton",
                "EXIT [ESC]",
                CherzoUiTheme.Recessed,
                CherzoUiTheme.Stroke,
                CherzoUiTheme.PrimaryText,
                Close,
                13f,
                CherzoUiTheme.RedactionBold,
                TextAlignmentOptions.Center,
                1.5f);
            RectTransform exitRt = exitBtn.GetComponent<RectTransform>();
            exitRt.anchorMin = new Vector2(1f, 0.5f);
            exitRt.anchorMax = new Vector2(1f, 0.5f);
            exitRt.pivot = new Vector2(1f, 0.5f);
            exitRt.anchoredPosition = new Vector2(-16f, 0f);
            exitRt.sizeDelta = new Vector2(124f, 34f);

            // Log ScrollRect
            RectTransform logFrame = CherzoUiTheme.CreateRect(terminalShellRect, "LogFrame");
            logFrame.anchorMin = new Vector2(0f, 0f);
            logFrame.anchorMax = new Vector2(1f, 1f);
            logFrame.offsetMin = new Vector2(20f, 108f);
            logFrame.offsetMax = new Vector2(-20f, -68f);

            Image logBg = CherzoUiTheme.CreateImage(logFrame, "LogBg", CherzoUiTheme.Recessed, raycastTarget: true);
            CherzoUiTheme.StretchFull(logBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(logFrame, CherzoUiTheme.Stroke, 1f);

            terminalScrollRect = logFrame.gameObject.AddComponent<ScrollRect>();
            terminalScrollRect.horizontal = false;
            terminalScrollRect.vertical = true;
            terminalScrollRect.movementType = ScrollRect.MovementType.Clamped;
            terminalScrollRect.scrollSensitivity = 28f;

            RectTransform viewport = CherzoUiTheme.CreateRect(logFrame, "Viewport");
            CherzoUiTheme.StretchFull(viewport, 10f);
            viewport.gameObject.AddComponent<RectMask2D>();
            terminalScrollRect.viewport = viewport;

            RectTransform content = CherzoUiTheme.CreateRect(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0f, 1f);
            content.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup contentLayout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            contentLayout.childControlWidth = true;
            contentLayout.childControlHeight = true;
            contentLayout.childForceExpandWidth = true;
            contentLayout.childForceExpandHeight = false;
            contentLayout.padding = new RectOffset(8, 8, 6, 8);

            ContentSizeFitter contentFitter = content.gameObject.AddComponent<ContentSizeFitter>();
            contentFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            contentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            runtimeOutputText = CherzoUiTheme.CreateText(
                content,
                "LogText",
                string.Empty,
                CherzoUiTheme.Redaction,
                15f,
                CherzoUiTheme.PrimaryText,
                TextAlignmentOptions.TopLeft);
            runtimeOutputText.textWrappingMode = TextWrappingModes.Normal;
            runtimeOutputText.richText = true;
            runtimeOutputText.lineSpacing = 4f;
            terminalScrollRect.content = content;

            // Syntax reference strip
            RectTransform refStrip = CherzoUiTheme.CreateRect(terminalShellRect, "SyntaxStrip");
            refStrip.anchorMin = new Vector2(0f, 0f);
            refStrip.anchorMax = new Vector2(1f, 0f);
            refStrip.pivot = new Vector2(0.5f, 0f);
            refStrip.anchoredPosition = new Vector2(0f, 70f);
            refStrip.sizeDelta = new Vector2(-40f, 28f);

            TextMeshProUGUI refText = CherzoUiTheme.CreateText(
                refStrip,
                "SyntaxText",
                "SYNTAX REF:  help   |   ls   |   whoami   |   chmod <mode> <target>   |   clear",
                CherzoUiTheme.Redaction,
                12f,
                CherzoUiTheme.MutedText,
                TextAlignmentOptions.Left,
                1f);
            CherzoUiTheme.StretchFull(refText.rectTransform, 4f);

            // Bottom command input bar
            RectTransform inputBar = CherzoUiTheme.CreateRect(terminalShellRect, "InputBar");
            inputBar.anchorMin = new Vector2(0f, 0f);
            inputBar.anchorMax = new Vector2(1f, 0f);
            inputBar.pivot = new Vector2(0.5f, 0f);
            inputBar.anchoredPosition = new Vector2(0f, 18f);
            inputBar.sizeDelta = new Vector2(-40f, 46f);

            Image inputBarBg = CherzoUiTheme.CreateImage(inputBar, "InputBg", CherzoUiTheme.Recessed, raycastTarget: true);
            CherzoUiTheme.StretchFull(inputBarBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(inputBar, CherzoUiTheme.TungstenSoft, 1f);

            TextMeshProUGUI promptLabel = CherzoUiTheme.CreateText(
                inputBar,
                "PromptPrefix",
                "raka@cherzo-it:~$",
                CherzoUiTheme.RedactionBold,
                15f,
                CherzoUiTheme.Tungsten,
                TextAlignmentOptions.Left);
            promptLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            promptLabel.rectTransform.anchorMax = new Vector2(0f, 1f);
            promptLabel.rectTransform.pivot = new Vector2(0f, 0.5f);
            promptLabel.rectTransform.anchoredPosition = new Vector2(14f, 0f);
            promptLabel.rectTransform.sizeDelta = new Vector2(168f, 0f);

            RectTransform inputFieldRect = CherzoUiTheme.CreateRect(inputBar, "CommandInputField");
            inputFieldRect.anchorMin = new Vector2(0f, 0f);
            inputFieldRect.anchorMax = new Vector2(1f, 1f);
            inputFieldRect.offsetMin = new Vector2(186f, 4f);
            inputFieldRect.offsetMax = new Vector2(-148f, -4f);

            RectTransform textArea = CherzoUiTheme.CreateRect(inputFieldRect, "TextArea");
            CherzoUiTheme.StretchFull(textArea);
            textArea.gameObject.AddComponent<RectMask2D>();

            TextMeshProUGUI placeholder = CherzoUiTheme.CreateText(
                textArea,
                "Placeholder",
                "Enter command...",
                CherzoUiTheme.RedactionItalic,
                15f,
                CherzoUiTheme.MutedText,
                TextAlignmentOptions.Left);
            CherzoUiTheme.StretchFull(placeholder.rectTransform);

            TextMeshProUGUI inputText = CherzoUiTheme.CreateText(
                textArea,
                "Text",
                string.Empty,
                CherzoUiTheme.Redaction,
                15f,
                CherzoUiTheme.PrimaryText,
                TextAlignmentOptions.Left);
            CherzoUiTheme.StretchFull(inputText.rectTransform);

            runtimeCommandInput = inputFieldRect.gameObject.AddComponent<TMP_InputField>();
            runtimeCommandInput.textViewport = textArea;
            runtimeCommandInput.textComponent = inputText;
            runtimeCommandInput.placeholder = placeholder;
            runtimeCommandInput.fontAsset = CherzoUiTheme.Redaction;
            runtimeCommandInput.pointSize = 15f;
            runtimeCommandInput.caretColor = CherzoUiTheme.Tungsten;
            runtimeCommandInput.customCaretColor = true;
            runtimeCommandInput.selectionColor = CherzoUiTheme.TungstenGlow;
            runtimeCommandInput.onSubmit.AddListener(SubmitCommandFromInput);

            Button execBtn = CherzoUiTheme.CreateStyledButton(
                inputBar,
                "ExecuteButton",
                "EXECUTE",
                CherzoUiTheme.Elevated,
                CherzoUiTheme.Tungsten,
                CherzoUiTheme.Tungsten,
                SubmitCommand,
                13f,
                CherzoUiTheme.RedactionBold,
                TextAlignmentOptions.Center,
                2f);
            RectTransform execRt = execBtn.GetComponent<RectTransform>();
            execRt.anchorMin = new Vector2(1f, 0.5f);
            execRt.anchorMax = new Vector2(1f, 0.5f);
            execRt.pivot = new Vector2(1f, 0.5f);
            execRt.anchoredPosition = new Vector2(-6f, 0f);
            execRt.sizeDelta = new Vector2(132f, 34f);

            terminalCanvas.gameObject.SetActive(false);
        }

        private void EnsureDependencies()
        {
            if (commandParser == null)
            {
                commandParser = GetComponent<VirtualTerminalCommandParser>() ?? FindFirstObjectByType<VirtualTerminalCommandParser>();
            }

            if (playerInputScript == null)
            {
                playerInputScript = FindFirstObjectByType<PlayerInputScript>();
            }

            if (interactionController == null)
            {
                interactionController = FindFirstObjectByType<InteractionController>();
            }

            if (pickUpController == null)
            {
                pickUpController = FindFirstObjectByType<PickUpController>();
            }

            if (inventoryUI == null)
            {
                inventoryUI = FindFirstObjectByType<InventoryUI>();
            }
        }

        private void OnDisable()
        {
            Close();
        }

        private void Awake()
        {
            EnsureDependencies();

            if (terminalPanel != null && terminalPanel != gameObject)
            {
                terminalPanel.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (terminalShellRect != null) iTween.Stop(terminalShellRect.gameObject);
        }
    }
}
