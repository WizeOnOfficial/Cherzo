using System;
using System.Collections.Generic;
using GameDevelopmentProject.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GameDevelopmentProject.Quest.Uas
{
    internal enum UasTerminalTab
    {
        Dashboard,
        Logs,
        BackupManager,
        Diagnostics
    }

    internal sealed class UasPanelActions
    {
        public Action CloseRequested;
        public Action<UasTerminalTab> SelectTerminalTab;
        public Action<UasBackupId> SelectBackup;
        public Action ExecuteBackup;
        public Action RunDiagnostics;
        public Action<UasModule> ActivateModule;
        public Action ResetModules;
        public Action<bool> ToggleNotebookFromSynth;
        public Action<UasQuestItem> ToggleSample;
        public Action ClearSamples;
        public Action ExecuteSynthesis;
        public Action RetryRescue;
        public Action RestartRun;
        public Action ReturnToMainMenu;
    }

    /// <summary>
    /// Procedural Hybrid A+C uGUI hierarchy and view binder for all CHERZO UAS stations and rescue overlays.
    /// Zero OnGUI() calls; uses CherzoUiTheme tokens and CherzoUiITween animations.
    /// </summary>
    internal sealed class UasPanelUiBuilder
    {
        private readonly UasPanelActions actions;

        private Canvas hudCanvas;
        private RectTransform rescueHudRoot;
        private TextMeshProUGUI rescueHudHeader;
        private TextMeshProUGUI rescueHudBody;

        private Canvas modalCanvas;
        private RectTransform activeWindowRoot;

        // 1. HYDRA Terminal (1360x780)
        private RectTransform terminalRoot;
        private CanvasGroup terminalGroup;
        private TextMeshProUGUI terminalFeedbackLabel;
        private readonly Button[] terminalTabButtons = new Button[4];
        private readonly Image[] terminalTabAccents = new Image[4];
        private readonly TextMeshProUGUI[] terminalTabLabels = new TextMeshProUGUI[4];
        private readonly RectTransform[] terminalPages = new RectTransform[4];

        // Terminal Dashboard
        private TextMeshProUGUI dashCachedStatusLabel;
        private TextMeshProUGUI dashCachedDetailLabel;
        private Image dashPhysicalBorderAccent;
        private TextMeshProUGUI dashPhysicalStatusLabel;
        private TextMeshProUGUI dashPhysicalDetailLabel;

        // Terminal Backups (Neutral rows - zero spoiler)
        private readonly Button[] backupRowButtons = new Button[4];
        private readonly Image[] backupRowBorders = new Image[4];
        private readonly TextMeshProUGUI[] backupSelectGlyphs = new TextMeshProUGUI[4];
        private TextMeshProUGUI backupMissingLabel;
        private Button executeBackupButton;

        // Terminal Diagnostics
        private TextMeshProUGUI diagHeaderLabel;
        private TextMeshProUGUI diagBodyLabel;
        private Button runDiagnosticsButton;

        // Terminal Audit Rail
        private readonly TextMeshProUGUI[] auditLabels = new TextMeshProUGUI[4];
        private TextMeshProUGUI auditSummaryLabel;

        // 2. Physical Document Viewer (820x700)
        private RectTransform docRoot;
        private CanvasGroup docGroup;
        private Image docPaperBg;
        private Image docTopAccent;
        private TextMeshProUGUI docStampLabel;
        private TextMeshProUGUI docKickerLabel;
        private TextMeshProUGUI docTitleLabel;
        private TextMeshProUGUI docBodyLabel;
        private RectTransform docMachineryDiagram;
        private TextMeshProUGUI docFooterNoteLabel;
        private Button docBackToSynthButton;
        private Button docCloseButton;

        // 3. Physical Pressure Gauge (720x520)
        private RectTransform gaugeRoot;
        private CanvasGroup gaugeGroup;
        private TextMeshProUGUI gaugeReadoutLabel;
        private TextMeshProUGUI gaugeBadgeLabel;
        private TextMeshProUGUI gaugeDetailLabel;
        private readonly Image[] gaugeSegments = new Image[12];

        // 4. Machinery Control Panel (960x560)
        private RectTransform machineryRoot;
        private CanvasGroup machineryGroup;
        private TextMeshProUGUI machineryStatusLabel;
        private TextMeshProUGUI machinerySubLabel;
        private TextMeshProUGUI machineryFeedbackLabel;
        private readonly Button[] moduleButtons = new Button[3];
        private readonly Image[] moduleAccents = new Image[3];
        private readonly TextMeshProUGUI[] moduleStateLabels = new TextMeshProUGUI[3];
        private Button machineryResetButton;

        // 5. Lab Synthesizer (1160x700, Hybrid C cyan)
        private RectTransform synthRoot;
        private CanvasGroup synthGroup;
        private readonly TextMeshProUGUI[] synthSlotLabels = new TextMeshProUGUI[3];
        private readonly Image[] synthSlotBorders = new Image[3];
        private readonly Button[] sampleButtons = new Button[6];
        private readonly TextMeshProUGUI[] sampleTitleLabels = new TextMeshProUGUI[6];
        private readonly TextMeshProUGUI[] sampleStateLabels = new TextMeshProUGUI[6];
        private TextMeshProUGUI synthOutputBannerLabel;
        private TextMeshProUGUI synthFeedbackLabel;
        private Button synthViewNotebookButton;
        private Button synthClearButton;
        private Button synthCraftButton;

        // 6. Rescue / Pause / Retry / Ending Overlay (720x460)
        private RectTransform overlayRoot;
        private CanvasGroup overlayGroup;
        private Image overlayTopAccent;
        private TextMeshProUGUI overlayKickerLabel;
        private TextMeshProUGUI overlayTitleLabel;
        private TextMeshProUGUI overlayBodyLabel;
        private RectTransform endingSealsGroup;
        private TextMeshProUGUI overlayEpigraphLabel;
        private Button overlayCloseButton;
        private Button overlayPrimaryButton;
        private TextMeshProUGUI overlayPrimaryLabel;
        private Button overlaySecondaryButton;
        private TextMeshProUGUI overlaySecondaryLabel;
        private Button overlayTertiaryButton;
        private TextMeshProUGUI overlayTertiaryLabel;

        public UasPanelUiBuilder(UasPanelActions panelActions)
        {
            actions = panelActions;
            BuildHudCanvas();
            BuildModalCanvas();
        }

        public void DestroyTweens()
        {
            StopRootTween(terminalRoot);
            StopRootTween(docRoot);
            StopRootTween(gaugeRoot);
            StopRootTween(machineryRoot);
            StopRootTween(synthRoot);
            StopRootTween(overlayRoot);
        }

        private static void StopRootTween(RectTransform rt)
        {
            if (rt != null) iTween.Stop(rt.gameObject);
        }

        public void UpdateRescueHud(bool active, float timeRemaining, string status, int hits = 0)
        {
            if (rescueHudRoot == null) return;
            if (rescueHudRoot.gameObject.activeSelf != active)
            {
                rescueHudRoot.gameObject.SetActive(active);
            }
            if (!active) return;

            if (rescueHudHeader != null)
            {
                rescueHudHeader.text = $"RESCUE   /   {Mathf.CeilToInt(Mathf.Max(0f, timeRemaining))}s     HITS   {hits}/{UasRescueController.HitLimit}     [ESC] PAUSE";
            }
            if (rescueHudBody != null)
            {
                rescueHudBody.text = status ?? string.Empty;
                rescueHudBody.color = hits >= 2 ? CherzoUiTheme.Tungsten : CherzoUiTheme.PrimaryText;
            }
        }

        public void HideModal(bool animate)
        {
            if (modalCanvas == null || !modalCanvas.gameObject.activeSelf) return;

            if (!animate || activeWindowRoot == null)
            {
                if (activeWindowRoot != null)
                {
                    iTween.Stop(activeWindowRoot.gameObject);
                    CanvasGroup instantCg = activeWindowRoot.GetComponent<CanvasGroup>();
                    if (instantCg != null) instantCg.alpha = 1f;
                }
                SetAllViewsInactive();
                modalCanvas.gameObject.SetActive(false);
                activeWindowRoot = null;
                return;
            }

            RectTransform closing = activeWindowRoot;
            CanvasGroup cg = closing.GetComponent<CanvasGroup>();
            activeWindowRoot = null;
            CherzoUiITween.AnimatePanelClose(closing.gameObject, cg, () =>
            {
                if (activeWindowRoot == null)
                {
                    SetAllViewsInactive();
                    if (cg != null) cg.alpha = 1f;
                    if (modalCanvas != null) modalCanvas.gameObject.SetActive(false);
                }
            }, 0.14f);
        }

        public void ShowFeedbackPunch(bool isWarning)
        {
            if (activeWindowRoot == null) return;
            activeWindowRoot.anchoredPosition = Vector2.zero;
            if (isWarning)
            {
                CherzoUiITween.AnimateErrorShake(activeWindowRoot.gameObject, 8f, 0.22f);
            }
            else
            {
                CherzoUiITween.AnimatePunch(activeWindowRoot.gameObject, 0.02f, 0.16f);
            }
        }

        public void RenderStation(
            UasStation station,
            UasTerminalTab terminalTab,
            UasBackupId? selectedBackup,
            IReadOnlyList<UasQuestItem> selectedSamples,
            bool showingNotebook,
            UasProgression progression,
            string feedback,
            bool feedbackIsWarning,
            bool animateOpen)
        {
            modalCanvas.gameObject.SetActive(true);
            RectTransform targetRoot;

            switch (station)
            {
                case UasStation.Terminal:
                    targetRoot = terminalRoot;
                    BindTerminal(terminalTab, selectedBackup, progression, feedback, feedbackIsWarning);
                    break;
                case UasStation.RecoveryManual:
                case UasStation.MachineryManual:
                case UasStation.Report:
                case UasStation.ResearchNotebook:
                    targetRoot = docRoot;
                    BindDocument(station, progression, backToSynth: false);
                    break;
                case UasStation.Gauge:
                    targetRoot = gaugeRoot;
                    BindGauge(progression);
                    break;
                case UasStation.MachineryPanel:
                    targetRoot = machineryRoot;
                    BindMachinery(progression, feedback, feedbackIsWarning);
                    break;
                case UasStation.Synthesizer:
                    if (showingNotebook)
                    {
                        targetRoot = docRoot;
                        BindDocument(UasStation.ResearchNotebook, progression, backToSynth: true);
                    }
                    else
                    {
                        targetRoot = synthRoot;
                        BindSynthesizer(selectedSamples, progression, feedback, feedbackIsWarning);
                    }
                    break;
                default:
                    targetRoot = overlayRoot;
                    break;
            }

            ActivateWindow(targetRoot, animateOpen);
        }

        public void RenderRescueOverlay(
            UasRescueOverlay overlay,
            bool canDismiss,
            string feedback,
            bool feedbackIsWarning,
            bool animateOpen)
        {
            modalCanvas.gameObject.SetActive(true);
            BindRescueOverlay(overlay, canDismiss, feedback, feedbackIsWarning);
            ActivateWindow(overlayRoot, animateOpen);
        }

        private void ActivateWindow(RectTransform targetRoot, bool animateOpen)
        {
            if (targetRoot == null) return;

            iTween.Stop(targetRoot.gameObject);
            CanvasGroup cg = targetRoot.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.alpha = 1f;
                cg.interactable = true;
                cg.blocksRaycasts = true;
            }

            if (activeWindowRoot != targetRoot)
            {
                SetAllViewsInactive();
                activeWindowRoot = targetRoot;
                targetRoot.gameObject.SetActive(true);
                targetRoot.anchoredPosition = Vector2.zero;
                targetRoot.localScale = Vector3.one;
                if (animateOpen)
                {
                    CherzoUiITween.AnimatePanelOpen(targetRoot.gameObject, cg, 0.20f);
                }
            }
            else if (!targetRoot.gameObject.activeSelf)
            {
                targetRoot.gameObject.SetActive(true);
            }
        }

        private void SetAllViewsInactive()
        {
            if (terminalRoot != null) terminalRoot.gameObject.SetActive(false);
            if (docRoot != null) docRoot.gameObject.SetActive(false);
            if (gaugeRoot != null) gaugeRoot.gameObject.SetActive(false);
            if (machineryRoot != null) machineryRoot.gameObject.SetActive(false);
            if (synthRoot != null) synthRoot.gameObject.SetActive(false);
            if (overlayRoot != null) overlayRoot.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------
        // BUILD HIERARCHIES
        // ------------------------------------------------------------------

        private void BuildHudCanvas()
        {
            hudCanvas = CherzoUiTheme.CreateOverlayCanvas("CherzoUasHudCanvas", 12, interactive: false);
            rescueHudRoot = CherzoUiTheme.CreateRect(hudCanvas.transform, "RescueHudStrip");
            rescueHudRoot.anchorMin = new Vector2(0.5f, 1f);
            rescueHudRoot.anchorMax = new Vector2(0.5f, 1f);
            rescueHudRoot.pivot = new Vector2(0.5f, 1f);
            rescueHudRoot.anchoredPosition = new Vector2(0f, -104f);
            rescueHudRoot.sizeDelta = new Vector2(680f, 88f);

            Image bg = CherzoUiTheme.CreateImage(rescueHudRoot, "Bg", CherzoUiTheme.Recessed);
            CherzoUiTheme.StretchFull(bg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(rescueHudRoot, CherzoUiTheme.Crimson, 1f);

            Image topBar = CherzoUiTheme.CreateImage(rescueHudRoot, "TopAccent", CherzoUiTheme.Crimson);
            topBar.rectTransform.anchorMin = new Vector2(0f, 1f);
            topBar.rectTransform.anchorMax = new Vector2(1f, 1f);
            topBar.rectTransform.pivot = new Vector2(0.5f, 1f);
            topBar.rectTransform.sizeDelta = new Vector2(0f, 3f);

            rescueHudHeader = CherzoUiTheme.CreateText(
                rescueHudRoot,
                "Header",
                "[!] RESCUE WINDOW",
                CherzoUiTheme.RedactionBold,
                14f,
                CherzoUiTheme.Crimson,
                TextAlignmentOptions.Center,
                2.5f);
            rescueHudHeader.rectTransform.anchorMin = new Vector2(0f, 1f);
            rescueHudHeader.rectTransform.anchorMax = new Vector2(1f, 1f);
            rescueHudHeader.rectTransform.pivot = new Vector2(0.5f, 1f);
            rescueHudHeader.rectTransform.anchoredPosition = new Vector2(0f, -10f);
            rescueHudHeader.rectTransform.sizeDelta = new Vector2(-24f, 22f);

            rescueHudBody = CherzoUiTheme.CreateText(
                rescueHudRoot,
                "Body",
                string.Empty,
                CherzoUiTheme.Sans,
                18.5f,
                CherzoUiTheme.PrimaryText,
                TextAlignmentOptions.Center);
            rescueHudBody.rectTransform.anchorMin = new Vector2(0f, 0f);
            rescueHudBody.rectTransform.anchorMax = new Vector2(1f, 1f);
            rescueHudBody.rectTransform.offsetMin = new Vector2(20f, 8f);
            rescueHudBody.rectTransform.offsetMax = new Vector2(-20f, -36f);

            rescueHudRoot.gameObject.SetActive(false);
        }

        private void BuildModalCanvas()
        {
            modalCanvas = CherzoUiTheme.CreateOverlayCanvas("CherzoUasModalCanvas", 32, interactive: true);
            Image scrim = CherzoUiTheme.CreateImage(modalCanvas.transform, "Scrim", CherzoUiTheme.Scrim, raycastTarget: true);
            CherzoUiTheme.StretchFull(scrim.rectTransform);

            BuildTerminalView();
            BuildDocumentView();
            BuildGaugeView();
            BuildMachineryView();
            BuildSynthesizerView();
            BuildRescueOverlayView();

            SetAllViewsInactive();
            modalCanvas.gameObject.SetActive(false);
        }

        private RectTransform CreateWindowShell(
            string name,
            Vector2 size,
            Color bgColor,
            Color borderColor,
            Color bracketColor,
            out CanvasGroup group)
        {
            RectTransform rt = CherzoUiTheme.CreateRect(modalCanvas.transform, name);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            group = rt.gameObject.AddComponent<CanvasGroup>();

            Image bg = CherzoUiTheme.CreateImage(rt, "ShellBg", bgColor, raycastTarget: true);
            CherzoUiTheme.StretchFull(bg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(rt, borderColor, 1f);
            CherzoUiTheme.CreateCornerBrackets(rt, bracketColor, 16f, 2f, -1f);
            return rt;
        }

        private void BuildTerminalView()
        {
            terminalRoot = CreateWindowShell(
                "HydraTerminalView",
                new Vector2(1360f, 780f),
                CherzoUiTheme.Surface,
                CherzoUiTheme.Stroke,
                CherzoUiTheme.Tungsten,
                out terminalGroup);

            // Top Header
            RectTransform header = CherzoUiTheme.CreateRect(terminalRoot, "Header");
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.pivot = new Vector2(0.5f, 1f);
            header.sizeDelta = new Vector2(0f, 62f);

            Image headerBg = CherzoUiTheme.CreateImage(header, "HeaderBg", CherzoUiTheme.Elevated);
            CherzoUiTheme.StretchFull(headerBg.rectTransform);

            TextMeshProUGUI kicker = CherzoUiTheme.CreateText(
                header, "Kicker", "CHERZO CONTROL ROOM  //  HYDRA-OS RECOVERY TERMINAL",
                CherzoUiTheme.RedactionBold, 11f, CherzoUiTheme.Tungsten, TextAlignmentOptions.Left, 2.5f);
            CherzoUiTheme.AnchorTopStretch(kicker.rectTransform, 10f, 16f, 24f, 176f);

            TextMeshProUGUI title = CherzoUiTheme.CreateText(
                header, "Title", "SYSTEM RECOVERY & TELEMETRY AUDIT",
                CherzoUiTheme.Cinzel, 20f, CherzoUiTheme.PrimaryText, TextAlignmentOptions.Left, 2f);
            title.rectTransform.anchorMin = new Vector2(0f, 0f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.offsetMin = new Vector2(24f, 6f);
            title.rectTransform.offsetMax = new Vector2(-180f, -26f);

            Button closeBtn = CherzoUiTheme.CreateStyledButton(
                header, "CloseButton", "CLOSE [ESC]",
                CherzoUiTheme.Recessed, CherzoUiTheme.Stroke, CherzoUiTheme.PrimaryText,
                () => actions.CloseRequested?.Invoke(),
                13f, CherzoUiTheme.RedactionBold, TextAlignmentOptions.Center, 1.5f);
            RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 0.5f);
            closeRt.anchorMax = new Vector2(1f, 0.5f);
            closeRt.pivot = new Vector2(1f, 0.5f);
            closeRt.anchoredPosition = new Vector2(-18f, 0f);
            closeRt.sizeDelta = new Vector2(132f, 36f);

            // Tab Bar
            RectTransform tabBar = CherzoUiTheme.CreateRect(terminalRoot, "TabBar");
            tabBar.anchorMin = new Vector2(0f, 1f);
            tabBar.anchorMax = new Vector2(1f, 1f);
            tabBar.pivot = new Vector2(0.5f, 1f);
            tabBar.anchoredPosition = new Vector2(0f, -62f);
            tabBar.sizeDelta = new Vector2(0f, 46f);
            Image tabBg = CherzoUiTheme.CreateImage(tabBar, "TabBg", CherzoUiTheme.Recessed);
            CherzoUiTheme.StretchFull(tabBg.rectTransform);

            string[] tabTitles = { "DASHBOARD", "SYSTEM LOGS", "BACKUP MANAGER", "DIAGNOSTICS" };
            for (int i = 0; i < 4; i++)
            {
                UasTerminalTab capturedTab = (UasTerminalTab)i;
                Button tabBtn = CherzoUiTheme.CreateStyledButton(
                    tabBar, $"Tab_{i}", tabTitles[i],
                    CherzoUiTheme.Recessed, CherzoUiTheme.Stroke, CherzoUiTheme.MutedText,
                    () => actions.SelectTerminalTab?.Invoke(capturedTab),
                    13f, CherzoUiTheme.RedactionBold, TextAlignmentOptions.Center, 2f);
                RectTransform rt = tabBtn.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(i * 0.25f, 0f);
                rt.anchorMax = new Vector2((i + 1) * 0.25f, 1f);
                rt.offsetMin = new Vector2(i == 0 ? 18f : 4f, 4f);
                rt.offsetMax = new Vector2(i == 3 ? -18f : -4f, -4f);

                Image underline = CherzoUiTheme.CreateImage(rt, "ActiveUnderline", CherzoUiTheme.Tungsten);
                underline.rectTransform.anchorMin = new Vector2(0f, 0f);
                underline.rectTransform.anchorMax = new Vector2(1f, 0f);
                underline.rectTransform.pivot = new Vector2(0.5f, 0f);
                underline.rectTransform.sizeDelta = new Vector2(0f, 3f);

                terminalTabButtons[i] = tabBtn;
                terminalTabAccents[i] = underline;
                terminalTabLabels[i] = tabBtn.GetComponentInChildren<TextMeshProUGUI>();
            }

            // Left Content Area (~64%) + Right Audit Rail (~34%)
            RectTransform leftPane = CherzoUiTheme.CreateRect(terminalRoot, "LeftWorkspace");
            leftPane.anchorMin = new Vector2(0f, 0f);
            leftPane.anchorMax = new Vector2(0.66f, 1f);
            leftPane.offsetMin = new Vector2(22f, 64f);
            leftPane.offsetMax = new Vector2(-10f, -122f);

            RectTransform auditRail = CherzoUiTheme.CreateRect(terminalRoot, "AuditRail");
            auditRail.anchorMin = new Vector2(0.66f, 0f);
            auditRail.anchorMax = new Vector2(1f, 1f);
            auditRail.offsetMin = new Vector2(10f, 64f);
            auditRail.offsetMax = new Vector2(-22f, -122f);
            Image railBg = CherzoUiTheme.CreateImage(auditRail, "RailBg", CherzoUiTheme.Recessed);
            CherzoUiTheme.StretchFull(railBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(auditRail, CherzoUiTheme.Stroke, 1f);

            BuildAuditRail(auditRail);
            BuildTerminalPages(leftPane);

            // Bottom Feedback Bar
            RectTransform footer = CherzoUiTheme.CreateRect(terminalRoot, "Footer");
            footer.anchorMin = new Vector2(0f, 0f);
            footer.anchorMax = new Vector2(1f, 0f);
            footer.pivot = new Vector2(0.5f, 0f);
            footer.sizeDelta = new Vector2(0f, 50f);
            Image footerBg = CherzoUiTheme.CreateImage(footer, "FooterBg", CherzoUiTheme.Elevated);
            CherzoUiTheme.StretchFull(footerBg.rectTransform);

            terminalFeedbackLabel = CherzoUiTheme.CreateText(
                footer, "Feedback", string.Empty,
                CherzoUiTheme.Redaction, 14f, CherzoUiTheme.Tungsten, TextAlignmentOptions.Left);
            CherzoUiTheme.StretchFull(terminalFeedbackLabel.rectTransform, 14f);
            terminalFeedbackLabel.rectTransform.offsetMin = new Vector2(24f, 6f);
        }

        private void BuildAuditRail(RectTransform rail)
        {
            TextMeshProUGUI railTitle = CherzoUiTheme.CreateText(
                rail, "Title", "VERIFICATION AUDIT TRAIL",
                CherzoUiTheme.RedactionBold, 13f, CherzoUiTheme.Tungsten, TextAlignmentOptions.TopLeft, 2.5f);
            CherzoUiTheme.AnchorTopStretch(railTitle.rectTransform, 16f, 22f, 18f, 18f);

            TextMeshProUGUI railSub = CherzoUiTheme.CreateText(
                rail, "Sub", "All 4 facility sources must be inspected to unlock recovery execution.",
                CherzoUiTheme.Sans, 13f, CherzoUiTheme.MutedText, TextAlignmentOptions.TopLeft);
            CherzoUiTheme.AnchorTopStretch(railSub.rectTransform, 42f, 38f, 18f, 18f);
            railSub.textWrappingMode = TextWrappingModes.Normal;

            for (int i = 0; i < 4; i++)
            {
                RectTransform row = CherzoUiTheme.CreateRect(rail, $"AuditRow_{i}");
                row.anchorMin = new Vector2(0f, 1f);
                row.anchorMax = new Vector2(1f, 1f);
                row.pivot = new Vector2(0.5f, 1f);
                row.anchoredPosition = new Vector2(0f, -96f - i * 62f);
                row.sizeDelta = new Vector2(-32f, 52f);

                Image rowBg = CherzoUiTheme.CreateImage(row, "Bg", CherzoUiTheme.Surface);
                CherzoUiTheme.StretchFull(rowBg.rectTransform);
                CherzoUiTheme.CreateHairlineBorder(row, CherzoUiTheme.Stroke, 1f);

                auditLabels[i] = CherzoUiTheme.CreateText(
                    row, "Label", string.Empty,
                    CherzoUiTheme.Redaction, 14f, CherzoUiTheme.MutedText, TextAlignmentOptions.Left);
                CherzoUiTheme.StretchFull(auditLabels[i].rectTransform, 12f);
            }

            auditSummaryLabel = CherzoUiTheme.CreateText(
                rail, "Summary", "0/4 EVIDENCE VERIFIED",
                CherzoUiTheme.RedactionBold, 13f, CherzoUiTheme.MutedText, TextAlignmentOptions.BottomLeft, 2f);
            CherzoUiTheme.AnchorBottomStretch(auditSummaryLabel.rectTransform, 18f, 36f, 18f, 18f);
        }

        private void BuildTerminalPages(RectTransform leftPane)
        {
            // Page 0: Dashboard
            RectTransform dashPage = CherzoUiTheme.CreateRect(leftPane, "Page_Dashboard");
            CherzoUiTheme.StretchFull(dashPage);
            terminalPages[0] = dashPage;

            RectTransform cachedCard = CherzoUiTheme.CreateRect(dashPage, "CachedTelemetryCard");
            cachedCard.anchorMin = new Vector2(0f, 0.52f);
            cachedCard.anchorMax = new Vector2(1f, 1f);
            cachedCard.offsetMin = Vector2.zero;
            cachedCard.offsetMax = Vector2.zero;
            Image ccBg = CherzoUiTheme.CreateImage(cachedCard, "Bg", CherzoUiTheme.Recessed);
            CherzoUiTheme.StretchFull(ccBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(cachedCard, CherzoUiTheme.Stroke, 1f);
            Image ccAccent = CherzoUiTheme.CreateImage(cachedCard, "Accent", CherzoUiTheme.Tungsten);
            ccAccent.rectTransform.anchorMin = new Vector2(0f, 0f);
            ccAccent.rectTransform.anchorMax = new Vector2(0f, 1f);
            ccAccent.rectTransform.pivot = new Vector2(0f, 0.5f);
            ccAccent.rectTransform.sizeDelta = new Vector2(4f, 0f);

            dashCachedStatusLabel = CherzoUiTheme.CreateText(
                cachedCard, "Status", string.Empty,
                CherzoUiTheme.RedactionBold, 18f, CherzoUiTheme.Tungsten, TextAlignmentOptions.TopLeft, 1.5f);
            CherzoUiTheme.AnchorTopStretch(dashCachedStatusLabel.rectTransform, 20f, 28f, 20f, 20f);

            dashCachedDetailLabel = CherzoUiTheme.CreateText(
                cachedCard, "Detail", string.Empty,
                CherzoUiTheme.Sans, 16f, CherzoUiTheme.PrimaryText, TextAlignmentOptions.TopLeft);
            dashCachedDetailLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            dashCachedDetailLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            dashCachedDetailLabel.rectTransform.offsetMin = new Vector2(20f, 18f);
            dashCachedDetailLabel.rectTransform.offsetMax = new Vector2(-20f, -58f);
            dashCachedDetailLabel.textWrappingMode = TextWrappingModes.Normal;

            RectTransform physCard = CherzoUiTheme.CreateRect(dashPage, "PhysicalRealityCard");
            physCard.anchorMin = new Vector2(0f, 0f);
            physCard.anchorMax = new Vector2(1f, 0.48f);
            physCard.offsetMin = Vector2.zero;
            physCard.offsetMax = Vector2.zero;
            Image pcBg = CherzoUiTheme.CreateImage(physCard, "Bg", CherzoUiTheme.Recessed);
            CherzoUiTheme.StretchFull(pcBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(physCard, CherzoUiTheme.Stroke, 1f);
            dashPhysicalBorderAccent = CherzoUiTheme.CreateImage(physCard, "Accent", CherzoUiTheme.MutedText);
            dashPhysicalBorderAccent.rectTransform.anchorMin = new Vector2(0f, 0f);
            dashPhysicalBorderAccent.rectTransform.anchorMax = new Vector2(0f, 1f);
            dashPhysicalBorderAccent.rectTransform.pivot = new Vector2(0f, 0.5f);
            dashPhysicalBorderAccent.rectTransform.sizeDelta = new Vector2(4f, 0f);

            dashPhysicalStatusLabel = CherzoUiTheme.CreateText(
                physCard, "Status", string.Empty,
                CherzoUiTheme.RedactionBold, 18f, CherzoUiTheme.PrimaryText, TextAlignmentOptions.TopLeft, 1.5f);
            CherzoUiTheme.AnchorTopStretch(dashPhysicalStatusLabel.rectTransform, 20f, 28f, 20f, 20f);

            dashPhysicalDetailLabel = CherzoUiTheme.CreateText(
                physCard, "Detail", string.Empty,
                CherzoUiTheme.Sans, 16f, CherzoUiTheme.PrimaryText, TextAlignmentOptions.TopLeft);
            dashPhysicalDetailLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            dashPhysicalDetailLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            dashPhysicalDetailLabel.rectTransform.offsetMin = new Vector2(20f, 18f);
            dashPhysicalDetailLabel.rectTransform.offsetMax = new Vector2(-20f, -58f);
            dashPhysicalDetailLabel.textWrappingMode = TextWrappingModes.Normal;

            // Page 1: System Logs
            RectTransform logsPage = CherzoUiTheme.CreateRect(leftPane, "Page_Logs");
            CherzoUiTheme.StretchFull(logsPage);
            terminalPages[1] = logsPage;
            Image logsBg = CherzoUiTheme.CreateImage(logsPage, "Bg", CherzoUiTheme.Recessed);
            CherzoUiTheme.StretchFull(logsBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(logsPage, CherzoUiTheme.Stroke, 1f);

            TextMeshProUGUI logsTitle = CherzoUiTheme.CreateText(
                logsPage, "Title", "SYSTEM EVENT TIMELINE  //  FACILITY CONTROL LOG",
                CherzoUiTheme.RedactionBold, 15f, CherzoUiTheme.Tungsten, TextAlignmentOptions.TopLeft, 2f);
            CherzoUiTheme.AnchorTopStretch(logsTitle.rectTransform, 20f, 24f, 20f, 20f);

            string[] logTimestamps = { "22:40", "22:50", "23:00", "23:01", "23:02" };
            string[] logMessages =
            {
                "v1.8 operational",
                "v1.9 testing incomplete",
                "v2.0 deployed",
                "Controller failure",
                "Sensor sync failed"
            };

            for (int i = 0; i < logTimestamps.Length; i++)
            {
                RectTransform row = CherzoUiTheme.CreateRect(logsPage, $"LogRow_{i}");
                row.anchorMin = new Vector2(0f, 1f);
                row.anchorMax = new Vector2(1f, 1f);
                row.pivot = new Vector2(0.5f, 1f);
                row.anchoredPosition = new Vector2(0f, -64f - i * 64f);
                row.sizeDelta = new Vector2(-40f, 54f);

                Image rowBg = CherzoUiTheme.CreateImage(row, "Bg", CherzoUiTheme.Surface);
                CherzoUiTheme.StretchFull(rowBg.rectTransform);
                CherzoUiTheme.CreateHairlineBorder(row, CherzoUiTheme.Stroke, 1f);

                TextMeshProUGUI ts = CherzoUiTheme.CreateText(
                    row, "Time", logTimestamps[i],
                    CherzoUiTheme.RedactionBold, 15f, CherzoUiTheme.Tungsten, TextAlignmentOptions.Left, 1.5f);
                ts.rectTransform.anchorMin = new Vector2(0f, 0f);
                ts.rectTransform.anchorMax = new Vector2(0f, 1f);
                ts.rectTransform.pivot = new Vector2(0f, 0.5f);
                ts.rectTransform.anchoredPosition = new Vector2(16f, 0f);
                ts.rectTransform.sizeDelta = new Vector2(82f, 0f);

                TextMeshProUGUI msg = CherzoUiTheme.CreateText(
                    row, "Msg", logMessages[i],
                    CherzoUiTheme.Redaction, 15f, CherzoUiTheme.PrimaryText, TextAlignmentOptions.Left);
                msg.rectTransform.anchorMin = new Vector2(0f, 0f);
                msg.rectTransform.anchorMax = new Vector2(1f, 1f);
                msg.rectTransform.offsetMin = new Vector2(106f, 4f);
                msg.rectTransform.offsetMax = new Vector2(-14f, -4f);
            }

            // Page 2: Backup Manager (Neutral table, zero spoiler)
            RectTransform backupPage = CherzoUiTheme.CreateRect(leftPane, "Page_Backups");
            CherzoUiTheme.StretchFull(backupPage);
            terminalPages[2] = backupPage;

            RectTransform bHeaderRow = CherzoUiTheme.CreateRect(backupPage, "TableHeader");
            CherzoUiTheme.AnchorTopStretch(bHeaderRow, 6f, 26f, 0f, 0f);
            CreateTableColumnCell(bHeaderRow, "ColSel", "SEL", 0.02f, 0.10f, CherzoUiTheme.MutedText, CherzoUiTheme.RedactionBold, 13f, 1.5f);
            CreateTableColumnCell(bHeaderRow, "ColVer", "VERSION", 0.11f, 0.24f, CherzoUiTheme.MutedText, CherzoUiTheme.RedactionBold, 13f, 1.5f);
            CreateTableColumnCell(bHeaderRow, "ColInt", "INTEGRITY", 0.25f, 0.44f, CherzoUiTheme.MutedText, CherzoUiTheme.RedactionBold, 13f, 1.5f);
            CreateTableColumnCell(bHeaderRow, "ColHw", "HARDWARE", 0.45f, 0.66f, CherzoUiTheme.MutedText, CherzoUiTheme.RedactionBold, 13f, 1.5f);
            CreateTableColumnCell(bHeaderRow, "ColVal", "VALIDATION", 0.67f, 0.98f, CherzoUiTheme.MutedText, CherzoUiTheme.RedactionBold, 13f, 1.5f);

            for (int i = 0; i < UasRunState.Backups.Count && i < 4; i++)
            {
                UasBackupRecord rec = UasRunState.Backups[i];
                UasBackupId capturedId = rec.Id;
                string hwText = rec.CurrentHardware ? "Current" : "Legacy";

                Button rowBtn = CherzoUiTheme.CreateStyledButton(
                    backupPage, $"BackupRow_{i}", string.Empty,
                    CherzoUiTheme.Elevated, CherzoUiTheme.Stroke, CherzoUiTheme.PrimaryText,
                    () => actions.SelectBackup?.Invoke(capturedId),
                    15f, CherzoUiTheme.Redaction, TextAlignmentOptions.Left, 0.5f);
                RectTransform rt = rowBtn.GetComponent<RectTransform>();
                CherzoUiTheme.AnchorTopStretch(rt, 42f + i * 68f, 58f, 0f, 0f);

                Image selBorder = CherzoUiTheme.CreateImage(rt, "SelIndicator", CherzoUiTheme.Stroke);
                selBorder.rectTransform.anchorMin = new Vector2(0f, 0f);
                selBorder.rectTransform.anchorMax = new Vector2(0f, 1f);
                selBorder.rectTransform.pivot = new Vector2(0f, 0.5f);
                selBorder.rectTransform.sizeDelta = new Vector2(4f, 0f);

                TextMeshProUGUI glyph = CreateTableColumnCell(rt, "Glyph", "[○]", 0.02f, 0.10f, CherzoUiTheme.MutedText, CherzoUiTheme.RedactionBold, 15f, 0f);
                CreateTableColumnCell(rt, "Version", rec.Version, 0.11f, 0.24f, CherzoUiTheme.PrimaryText, CherzoUiTheme.RedactionBold, 15f, 0.5f);
                CreateTableColumnCell(rt, "Integrity", "Verified", 0.25f, 0.44f, CherzoUiTheme.PrimaryText, CherzoUiTheme.Redaction, 15f, 0.5f);
                CreateTableColumnCell(rt, "Hardware", hwText, 0.45f, 0.66f, CherzoUiTheme.PrimaryText, CherzoUiTheme.Redaction, 15f, 0.5f);
                CreateTableColumnCell(rt, "Validation", rec.ValidationLabel, 0.67f, 0.98f, CherzoUiTheme.PrimaryText, CherzoUiTheme.Redaction, 15f, 0.5f);

                backupRowButtons[i] = rowBtn;
                backupRowBorders[i] = selBorder;
                backupSelectGlyphs[i] = glyph;
            }

            backupMissingLabel = CherzoUiTheme.CreateText(
                backupPage, "MissingNote", string.Empty,
                CherzoUiTheme.Sans, 14f, CherzoUiTheme.Tungsten, TextAlignmentOptions.Left);
            backupMissingLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            backupMissingLabel.rectTransform.anchorMax = new Vector2(1f, 0f);
            backupMissingLabel.rectTransform.pivot = new Vector2(0.5f, 0f);
            backupMissingLabel.rectTransform.anchoredPosition = new Vector2(0f, 66f);
            backupMissingLabel.rectTransform.sizeDelta = new Vector2(0f, 32f);

            executeBackupButton = CherzoUiTheme.CreateStyledButton(
                backupPage, "ExecuteRecoveryButton", "EXECUTE RECOVERY",
                CherzoUiTheme.Elevated, CherzoUiTheme.Tungsten, CherzoUiTheme.Tungsten,
                () => actions.ExecuteBackup?.Invoke(),
                15f, CherzoUiTheme.RedactionBold, TextAlignmentOptions.Center, 2f);
            RectTransform execRt = executeBackupButton.GetComponent<RectTransform>();
            execRt.anchorMin = new Vector2(0f, 0f);
            execRt.anchorMax = new Vector2(1f, 0f);
            execRt.pivot = new Vector2(0.5f, 0f);
            execRt.anchoredPosition = new Vector2(0f, 8f);
            execRt.sizeDelta = new Vector2(0f, 48f);

            // Page 3: Diagnostics
            RectTransform diagPage = CherzoUiTheme.CreateRect(leftPane, "Page_Diagnostics");
            CherzoUiTheme.StretchFull(diagPage);
            terminalPages[3] = diagPage;
            Image diagBg = CherzoUiTheme.CreateImage(diagPage, "Bg", CherzoUiTheme.Recessed);
            CherzoUiTheme.StretchFull(diagBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(diagPage, CherzoUiTheme.Stroke, 1f);

            diagHeaderLabel = CherzoUiTheme.CreateText(
                diagPage, "Header", string.Empty,
                CherzoUiTheme.RedactionBold, 18f, CherzoUiTheme.Tungsten, TextAlignmentOptions.TopLeft, 1.5f);
            CherzoUiTheme.AnchorTopStretch(diagHeaderLabel.rectTransform, 22f, 28f, 22f, 22f);

            diagBodyLabel = CherzoUiTheme.CreateText(
                diagPage, "Body", string.Empty,
                CherzoUiTheme.Redaction, 16f, CherzoUiTheme.PrimaryText, TextAlignmentOptions.TopLeft);
            diagBodyLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            diagBodyLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            diagBodyLabel.rectTransform.offsetMin = new Vector2(22f, 84f);
            diagBodyLabel.rectTransform.offsetMax = new Vector2(-22f, -66f);
            diagBodyLabel.textWrappingMode = TextWrappingModes.Normal;
            diagBodyLabel.lineSpacing = 8f;

            runDiagnosticsButton = CherzoUiTheme.CreateStyledButton(
                diagPage, "RunDiagnosticsButton", "RUN DIAGNOSTICS",
                CherzoUiTheme.Elevated, CherzoUiTheme.Tungsten, CherzoUiTheme.Tungsten,
                () => actions.RunDiagnostics?.Invoke(),
                15f, CherzoUiTheme.RedactionBold, TextAlignmentOptions.Center, 2f);
            RectTransform diagBtnRt = runDiagnosticsButton.GetComponent<RectTransform>();
            diagBtnRt.anchorMin = new Vector2(0f, 0f);
            diagBtnRt.anchorMax = new Vector2(1f, 0f);
            diagBtnRt.pivot = new Vector2(0.5f, 0f);
            diagBtnRt.anchoredPosition = new Vector2(0f, 18f);
            diagBtnRt.sizeDelta = new Vector2(-44f, 48f);
        }

        private void BuildDocumentView()
        {
            docRoot = CreateWindowShell(
                "DocumentViewer",
                new Vector2(820f, 700f),
                CherzoUiTheme.PaperSop,
                CherzoUiTheme.PaperDivider,
                CherzoUiTheme.PaperInk,
                out docGroup);
            docPaperBg = docRoot.Find("ShellBg").GetComponent<Image>();

            docTopAccent = CherzoUiTheme.CreateImage(docRoot, "DocHeaderBand", CherzoUiTheme.PaperInk);
            docTopAccent.rectTransform.anchorMin = new Vector2(0f, 1f);
            docTopAccent.rectTransform.anchorMax = new Vector2(1f, 1f);
            docTopAccent.rectTransform.pivot = new Vector2(0.5f, 1f);
            docTopAccent.rectTransform.sizeDelta = new Vector2(0f, 6f);

            docKickerLabel = CherzoUiTheme.CreateText(
                docRoot, "Kicker", "CHERZO STANDARD OPERATING PROCEDURE",
                CherzoUiTheme.RedactionBold, 12f, CherzoUiTheme.PaperMutedInk, TextAlignmentOptions.TopLeft, 2.5f);
            docKickerLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            docKickerLabel.rectTransform.anchorMax = new Vector2(0.68f, 1f);
            docKickerLabel.rectTransform.pivot = new Vector2(0f, 1f);
            docKickerLabel.rectTransform.anchoredPosition = new Vector2(38f, -28f);
            docKickerLabel.rectTransform.sizeDelta = new Vector2(0f, 20f);

            docStampLabel = CherzoUiTheme.CreateText(
                docRoot, "Stamp", "SOP-HYDRA",
                CherzoUiTheme.RedactionBold, 12f, CherzoUiTheme.Crimson, TextAlignmentOptions.TopRight, 2f);
            docStampLabel.rectTransform.anchorMin = new Vector2(0.65f, 1f);
            docStampLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            docStampLabel.rectTransform.pivot = new Vector2(1f, 1f);
            docStampLabel.rectTransform.anchoredPosition = new Vector2(-38f, -28f);
            docStampLabel.rectTransform.sizeDelta = new Vector2(0f, 20f);

            docTitleLabel = CherzoUiTheme.CreateText(
                docRoot, "Title", string.Empty,
                CherzoUiTheme.Cinzel, 28f, CherzoUiTheme.PaperInk, TextAlignmentOptions.TopLeft, 1.5f);
            docTitleLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            docTitleLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            docTitleLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            docTitleLabel.rectTransform.anchoredPosition = new Vector2(0f, -56f);
            docTitleLabel.rectTransform.sizeDelta = new Vector2(-76f, 44f);

            Image rule = CherzoUiTheme.CreateImage(docRoot, "Rule", CherzoUiTheme.PaperDivider);
            rule.rectTransform.anchorMin = new Vector2(0f, 1f);
            rule.rectTransform.anchorMax = new Vector2(1f, 1f);
            rule.rectTransform.pivot = new Vector2(0.5f, 1f);
            rule.rectTransform.anchoredPosition = new Vector2(0f, -108f);
            rule.rectTransform.sizeDelta = new Vector2(-76f, 2f);

            docBodyLabel = CherzoUiTheme.CreateText(
                docRoot, "Body", string.Empty,
                CherzoUiTheme.Sans, 19f, CherzoUiTheme.PaperInk, TextAlignmentOptions.TopLeft);
            docBodyLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            docBodyLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            docBodyLabel.rectTransform.offsetMin = new Vector2(38f, 165f);
            docBodyLabel.rectTransform.offsetMax = new Vector2(-38f, -128f);
            docBodyLabel.textWrappingMode = TextWrappingModes.Normal;
            docBodyLabel.richText = true;
            docBodyLabel.lineSpacing = 6f;

            // Optional Machinery Manual Dependency Flow Diagram (M-01 -> M-02 -> M-03)
            docMachineryDiagram = CherzoUiTheme.CreateRect(docRoot, "MachineryDiagram");
            docMachineryDiagram.anchorMin = new Vector2(0f, 0f);
            docMachineryDiagram.anchorMax = new Vector2(1f, 0f);
            docMachineryDiagram.pivot = new Vector2(0.5f, 0f);
            docMachineryDiagram.anchoredPosition = new Vector2(0f, 176f);
            docMachineryDiagram.sizeDelta = new Vector2(-76f, 118f);

            string[] nodeIds = { "STEP 1: M-01\nPrimary Ignition", "STEP 2: M-02\nRequires M-01", "STEP 3: M-03\nRequires M-02" };
            for (int i = 0; i < 3; i++)
            {
                RectTransform box = CherzoUiTheme.CreateRect(docMachineryDiagram, $"Node_{i}");
                box.anchorMin = new Vector2(i * 0.36f, 0f);
                box.anchorMax = new Vector2(i * 0.36f + 0.28f, 1f);
                box.offsetMin = Vector2.zero;
                box.offsetMax = Vector2.zero;

                Image boxBg = CherzoUiTheme.CreateImage(box, "Bg", CherzoUiTheme.PaperCard);
                CherzoUiTheme.StretchFull(boxBg.rectTransform);
                CherzoUiTheme.CreateHairlineBorder(box, CherzoUiTheme.PaperInk, 1.5f);

                TextMeshProUGUI txt = CherzoUiTheme.CreateText(
                    box, "Txt", nodeIds[i],
                    CherzoUiTheme.RedactionBold, 14f, CherzoUiTheme.PaperInk, TextAlignmentOptions.Center);
                CherzoUiTheme.StretchFull(txt.rectTransform, 8f);
                txt.textWrappingMode = TextWrappingModes.Normal;

                if (i < 2)
                {
                    TextMeshProUGUI arrow = CherzoUiTheme.CreateText(
                        docMachineryDiagram, $"Arrow_{i}", "-->",
                        CherzoUiTheme.RedactionBold, 18f, CherzoUiTheme.PaperInk, TextAlignmentOptions.Center);
                    arrow.rectTransform.anchorMin = new Vector2(i * 0.36f + 0.28f, 0f);
                    arrow.rectTransform.anchorMax = new Vector2((i + 1) * 0.36f, 1f);
                    arrow.rectTransform.offsetMin = Vector2.zero;
                    arrow.rectTransform.offsetMax = Vector2.zero;
                }
            }
            docMachineryDiagram.gameObject.SetActive(false);

            // Callout box at bottom of paper
            RectTransform noteBox = CherzoUiTheme.CreateRect(docRoot, "FooterNoteBox");
            noteBox.anchorMin = new Vector2(0f, 0f);
            noteBox.anchorMax = new Vector2(1f, 0f);
            noteBox.pivot = new Vector2(0.5f, 0f);
            noteBox.anchoredPosition = new Vector2(0f, 82f);
            noteBox.sizeDelta = new Vector2(-76f, 74f);
            Image noteBg = CherzoUiTheme.CreateImage(noteBox, "Bg", CherzoUiTheme.PaperCard);
            CherzoUiTheme.StretchFull(noteBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(noteBox, CherzoUiTheme.PaperDivider, 1f);

            docFooterNoteLabel = CherzoUiTheme.CreateText(
                noteBox, "Note", string.Empty,
                CherzoUiTheme.Sans, 16f, CherzoUiTheme.PaperInk, TextAlignmentOptions.Left);
            CherzoUiTheme.StretchFull(docFooterNoteLabel.rectTransform, 14f);
            docFooterNoteLabel.textWrappingMode = TextWrappingModes.Normal;

            docBackToSynthButton = CherzoUiTheme.CreateStyledButton(
                docRoot, "BackToSynthButton", "BACK TO SYNTHESIZER",
                CherzoUiTheme.PaperInk, CherzoUiTheme.PaperInk, CherzoUiTheme.PaperSop,
                () => actions.ToggleNotebookFromSynth?.Invoke(false),
                13f, CherzoUiTheme.RedactionBold, TextAlignmentOptions.Center, 1.5f);
            RectTransform btsRt = docBackToSynthButton.GetComponent<RectTransform>();
            btsRt.anchorMin = new Vector2(0f, 0f);
            btsRt.anchorMax = new Vector2(0f, 0f);
            btsRt.pivot = new Vector2(0f, 0f);
            btsRt.anchoredPosition = new Vector2(38f, 22f);
            btsRt.sizeDelta = new Vector2(248f, 42f);

            docCloseButton = CherzoUiTheme.CreateStyledButton(
                docRoot, "CloseButton", "CLOSE DOCUMENT [ESC]",
                CherzoUiTheme.PaperCard, CherzoUiTheme.PaperInk, CherzoUiTheme.PaperInk,
                () => actions.CloseRequested?.Invoke(),
                13f, CherzoUiTheme.RedactionBold, TextAlignmentOptions.Center, 1.5f);
            RectTransform dCloseRt = docCloseButton.GetComponent<RectTransform>();
            dCloseRt.anchorMin = new Vector2(1f, 0f);
            dCloseRt.anchorMax = new Vector2(1f, 0f);
            dCloseRt.pivot = new Vector2(1f, 0f);
            dCloseRt.anchoredPosition = new Vector2(-38f, 22f);
            dCloseRt.sizeDelta = new Vector2(240f, 42f);
        }

        private void BuildGaugeView()
        {
            gaugeRoot = CreateWindowShell(
                "PressureGaugeView",
                new Vector2(720f, 520f),
                CherzoUiTheme.Surface,
                CherzoUiTheme.Bezel,
                CherzoUiTheme.Tungsten,
                out gaugeGroup);

            TextMeshProUGUI header = CherzoUiTheme.CreateText(
                gaugeRoot, "Kicker", "DIRECT FACILITY INSTRUMENT  //  NO TELEMETRY CACHE",
                CherzoUiTheme.RedactionBold, 12f, CherzoUiTheme.MutedText, TextAlignmentOptions.Left, 2.5f);
            CherzoUiTheme.AnchorTopStretch(header.rectTransform, 24f, 20f, 28f, 28f);

            TextMeshProUGUI title = CherzoUiTheme.CreateText(
                gaugeRoot, "Title", "PHYSICAL PRESSURE GAUGE",
                CherzoUiTheme.Cinzel, 26f, CherzoUiTheme.PrimaryText, TextAlignmentOptions.Left, 2f);
            CherzoUiTheme.AnchorTopStretch(title.rectTransform, 52f, 36f, 28f, 28f);

            RectTransform bezel = CherzoUiTheme.CreateRect(gaugeRoot, "ManometerBezel");
            bezel.anchorMin = new Vector2(0f, 1f);
            bezel.anchorMax = new Vector2(1f, 1f);
            bezel.pivot = new Vector2(0.5f, 1f);
            bezel.anchoredPosition = new Vector2(0f, -106f);
            bezel.sizeDelta = new Vector2(-56f, 210f);
            Image bezelBg = CherzoUiTheme.CreateImage(bezel, "Bg", CherzoUiTheme.Recessed);
            CherzoUiTheme.StretchFull(bezelBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(bezel, CherzoUiTheme.Bezel, 2f);

            gaugeBadgeLabel = CherzoUiTheme.CreateText(
                bezel, "Badge", "[!] SENSOR STATUS",
                CherzoUiTheme.RedactionBold, 13f, CherzoUiTheme.Crimson, TextAlignmentOptions.Center, 3f);
            gaugeBadgeLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            gaugeBadgeLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            gaugeBadgeLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            gaugeBadgeLabel.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            gaugeBadgeLabel.rectTransform.sizeDelta = new Vector2(-32f, 22f);

            gaugeReadoutLabel = CherzoUiTheme.CreateText(
                bezel, "Readout", "CRITICAL",
                CherzoUiTheme.RedactionBold, 44f, CherzoUiTheme.Crimson, TextAlignmentOptions.Center, 4f);
            gaugeReadoutLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            gaugeReadoutLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            gaugeReadoutLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            gaugeReadoutLabel.rectTransform.anchoredPosition = new Vector2(0f, -48f);
            gaugeReadoutLabel.rectTransform.sizeDelta = new Vector2(-32f, 56f);

            RectTransform barRow = CherzoUiTheme.CreateRect(bezel, "Segments");
            barRow.anchorMin = new Vector2(0f, 0f);
            barRow.anchorMax = new Vector2(1f, 0f);
            barRow.pivot = new Vector2(0.5f, 0f);
            barRow.anchoredPosition = new Vector2(0f, 28f);
            barRow.sizeDelta = new Vector2(-48f, 36f);

            for (int i = 0; i < 12; i++)
            {
                Image seg = CherzoUiTheme.CreateImage(barRow, $"Seg_{i}", CherzoUiTheme.Elevated);
                seg.rectTransform.anchorMin = new Vector2(i / 12f, 0f);
                seg.rectTransform.anchorMax = new Vector2((i + 1) / 12f, 1f);
                seg.rectTransform.offsetMin = new Vector2(3f, 0f);
                seg.rectTransform.offsetMax = new Vector2(-3f, 0f);
                CherzoUiTheme.CreateHairlineBorder(seg.rectTransform, CherzoUiTheme.Stroke, 1f);
                gaugeSegments[i] = seg;
            }

            gaugeDetailLabel = CherzoUiTheme.CreateText(
                gaugeRoot, "Detail", string.Empty,
                CherzoUiTheme.Sans, 16f, CherzoUiTheme.PrimaryText, TextAlignmentOptions.TopLeft);
            gaugeDetailLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            gaugeDetailLabel.rectTransform.anchorMax = new Vector2(1f, 0f);
            gaugeDetailLabel.rectTransform.pivot = new Vector2(0.5f, 0f);
            gaugeDetailLabel.rectTransform.anchoredPosition = new Vector2(0f, 82f);
            gaugeDetailLabel.rectTransform.sizeDelta = new Vector2(-56f, 96f);
            gaugeDetailLabel.textWrappingMode = TextWrappingModes.Normal;

            Button closeBtn = CherzoUiTheme.CreateStyledButton(
                gaugeRoot, "CloseButton", "CLOSE INSTRUMENT [ESC]",
                CherzoUiTheme.Elevated, CherzoUiTheme.Stroke, CherzoUiTheme.PrimaryText,
                () => actions.CloseRequested?.Invoke(),
                13f, CherzoUiTheme.RedactionBold, TextAlignmentOptions.Center, 2f);
            RectTransform cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0f);
            cRt.anchorMax = new Vector2(0.5f, 0f);
            cRt.pivot = new Vector2(0.5f, 0f);
            cRt.anchoredPosition = new Vector2(0f, 24f);
            cRt.sizeDelta = new Vector2(260f, 44f);
        }

        private void BuildMachineryView()
        {
            machineryRoot = CreateWindowShell(
                "MachineryPanelView",
                new Vector2(960f, 560f),
                CherzoUiTheme.Surface,
                CherzoUiTheme.Bezel,
                CherzoUiTheme.Tungsten,
                out machineryGroup);

            TextMeshProUGUI kicker = CherzoUiTheme.CreateText(
                machineryRoot, "Kicker", "CONTROL ROOM  //  FACILITY STABILIZATION SWITCHGEAR",
                CherzoUiTheme.RedactionBold, 12f, CherzoUiTheme.Tungsten, TextAlignmentOptions.Left, 2.5f);
            CherzoUiTheme.AnchorTopStretch(kicker.rectTransform, 22f, 18f, 28f, 180f);

            TextMeshProUGUI title = CherzoUiTheme.CreateText(
                machineryRoot, "Title", "MACHINERY CONTROL PANEL",
                CherzoUiTheme.Cinzel, 24f, CherzoUiTheme.PrimaryText, TextAlignmentOptions.Left, 2f);
            CherzoUiTheme.AnchorTopStretch(title.rectTransform, 46f, 34f, 28f, 180f);

            Button closeBtn = CherzoUiTheme.CreateStyledButton(
                machineryRoot, "CloseButton", "CLOSE [ESC]",
                CherzoUiTheme.Recessed, CherzoUiTheme.Stroke, CherzoUiTheme.PrimaryText,
                () => actions.CloseRequested?.Invoke(),
                13f, CherzoUiTheme.RedactionBold, TextAlignmentOptions.Center, 1.5f);
            RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-24f, -28f);
            closeRt.sizeDelta = new Vector2(132f, 38f);

            machineryStatusLabel = CherzoUiTheme.CreateText(
                machineryRoot, "StatusBanner", "0/3 ACTIVE  /  PRESSURE: CRITICAL",
                CherzoUiTheme.RedactionBold, 17f, CherzoUiTheme.Tungsten, TextAlignmentOptions.Left, 1.5f);
            CherzoUiTheme.AnchorTopStretch(machineryStatusLabel.rectTransform, 98f, 24f, 28f, 28f);

            machinerySubLabel = CherzoUiTheme.CreateText(
                machineryRoot, "SubLabel", string.Empty,
                CherzoUiTheme.Sans, 15f, CherzoUiTheme.MutedText, TextAlignmentOptions.Left);
            CherzoUiTheme.AnchorTopStretch(machinerySubLabel.rectTransform, 126f, 24f, 28f, 28f);

            // Preserve M-02 | M-03 | M-01 order!
            UasModule[] orderedModules = { UasModule.M02, UasModule.M03, UasModule.M01 };
            string[] moduleLabels = { "M-02", "M-03", "M-01" };
            for (int i = 0; i < 3; i++)
            {
                UasModule capturedMod = orderedModules[i];
                Button modBtn = CherzoUiTheme.CreateStyledButton(
                    machineryRoot, $"Module_{moduleLabels[i]}", string.Empty,
                    CherzoUiTheme.Recessed, CherzoUiTheme.Bezel, CherzoUiTheme.PrimaryText,
                    () => actions.ActivateModule?.Invoke(capturedMod),
                    15f, CherzoUiTheme.RedactionBold);
                RectTransform rt = modBtn.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(i / 3f, 0.5f);
                rt.anchorMax = new Vector2((i + 1) / 3f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.offsetMin = new Vector2(i == 0 ? 28f : 10f, -92f);
                rt.offsetMax = new Vector2(i == 2 ? -28f : -10f, 92f);

                Image topAccent = CherzoUiTheme.CreateImage(rt, "TopAccent", CherzoUiTheme.Stroke);
                topAccent.rectTransform.anchorMin = new Vector2(0f, 1f);
                topAccent.rectTransform.anchorMax = new Vector2(1f, 1f);
                topAccent.rectTransform.pivot = new Vector2(0.5f, 1f);
                topAccent.rectTransform.sizeDelta = new Vector2(0f, 4f);

                TextMeshProUGUI codeLbl = CherzoUiTheme.CreateText(
                    rt, "Code", moduleLabels[i],
                    CherzoUiTheme.Cinzel, 32f, CherzoUiTheme.PrimaryText, TextAlignmentOptions.Center, 3f);
                codeLbl.rectTransform.anchorMin = new Vector2(0f, 0.42f);
                codeLbl.rectTransform.anchorMax = new Vector2(1f, 0.88f);
                codeLbl.rectTransform.offsetMin = Vector2.zero;
                codeLbl.rectTransform.offsetMax = Vector2.zero;

                TextMeshProUGUI stateLbl = CherzoUiTheme.CreateText(
                    rt, "State", "STANDBY",
                    CherzoUiTheme.RedactionBold, 14f, CherzoUiTheme.MutedText, TextAlignmentOptions.Center, 2f);
                stateLbl.rectTransform.anchorMin = new Vector2(0f, 0.12f);
                stateLbl.rectTransform.anchorMax = new Vector2(1f, 0.40f);
                stateLbl.rectTransform.offsetMin = Vector2.zero;
                stateLbl.rectTransform.offsetMax = Vector2.zero;

                moduleButtons[i] = modBtn;
                moduleAccents[i] = topAccent;
                moduleStateLabels[i] = stateLbl;
            }

            machineryResetButton = CherzoUiTheme.CreateStyledButton(
                machineryRoot, "ResetModulesButton", "RESET MODULE SEQUENCE",
                CherzoUiTheme.Recessed, CherzoUiTheme.Stroke, CherzoUiTheme.MutedText,
                () => actions.ResetModules?.Invoke(),
                13f, CherzoUiTheme.RedactionBold, TextAlignmentOptions.Center, 1.5f);
            RectTransform rstRt = machineryResetButton.GetComponent<RectTransform>();
            rstRt.anchorMin = new Vector2(1f, 0f);
            rstRt.anchorMax = new Vector2(1f, 0f);
            rstRt.pivot = new Vector2(1f, 0f);
            rstRt.anchoredPosition = new Vector2(-28f, 68f);
            rstRt.sizeDelta = new Vector2(240f, 40f);

            RectTransform footer = CherzoUiTheme.CreateRect(machineryRoot, "Footer");
            footer.anchorMin = new Vector2(0f, 0f);
            footer.anchorMax = new Vector2(1f, 0f);
            footer.pivot = new Vector2(0.5f, 0f);
            footer.sizeDelta = new Vector2(0f, 50f);
            Image fBg = CherzoUiTheme.CreateImage(footer, "Bg", CherzoUiTheme.Elevated);
            CherzoUiTheme.StretchFull(fBg.rectTransform);
            machineryFeedbackLabel = CherzoUiTheme.CreateText(
                footer, "Feedback", string.Empty,
                CherzoUiTheme.Redaction, 14f, CherzoUiTheme.Tungsten, TextAlignmentOptions.Left);
            CherzoUiTheme.StretchFull(machineryFeedbackLabel.rectTransform, 14f);
            machineryFeedbackLabel.rectTransform.offsetMin = new Vector2(28f, 6f);
        }

        private void BuildSynthesizerView()
        {
            synthRoot = CreateWindowShell(
                "LabSynthesizerView",
                new Vector2(1160f, 700f),
                CherzoUiTheme.Surface,
                CherzoUiTheme.LabCyan,
                CherzoUiTheme.LabCyan,
                out synthGroup);

            TextMeshProUGUI kicker = CherzoUiTheme.CreateText(
                synthRoot, "Kicker", "LABORATORY TESTING  //  CHELATOR-X BIO-SYNTHESIZER",
                CherzoUiTheme.RedactionBold, 12f, CherzoUiTheme.LabCyan, TextAlignmentOptions.Left, 2.5f);
            CherzoUiTheme.AnchorTopStretch(kicker.rectTransform, 20f, 18f, 28f, 180f);

            TextMeshProUGUI title = CherzoUiTheme.CreateText(
                synthRoot, "Title", "COUNTERAGENT REAGENT MIXER",
                CherzoUiTheme.Cinzel, 24f, CherzoUiTheme.PrimaryText, TextAlignmentOptions.Left, 2f);
            CherzoUiTheme.AnchorTopStretch(title.rectTransform, 44f, 32f, 28f, 180f);

            Button closeBtn = CherzoUiTheme.CreateStyledButton(
                synthRoot, "CloseButton", "CLOSE [ESC]",
                CherzoUiTheme.Recessed, CherzoUiTheme.Stroke, CherzoUiTheme.PrimaryText,
                () => actions.CloseRequested?.Invoke(),
                13f, CherzoUiTheme.RedactionBold, TextAlignmentOptions.Center, 1.5f);
            RectTransform cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-24f, -26f);
            cRt.sizeDelta = new Vector2(132f, 38f);

            // 3 Mixing Chambers
            for (int i = 0; i < 3; i++)
            {
                RectTransform slot = CherzoUiTheme.CreateRect(synthRoot, $"ChamberSlot_{i}");
                slot.anchorMin = new Vector2(i / 3f, 1f);
                slot.anchorMax = new Vector2((i + 1) / 3f, 1f);
                slot.pivot = new Vector2(0.5f, 1f);
                slot.offsetMin = new Vector2(i == 0 ? 28f : 10f, -184f);
                slot.offsetMax = new Vector2(i == 2 ? -28f : -10f, -96f);

                Image sBg = CherzoUiTheme.CreateImage(slot, "Bg", CherzoUiTheme.Recessed);
                CherzoUiTheme.StretchFull(sBg.rectTransform);
                CherzoUiTheme.CreateHairlineBorder(slot, CherzoUiTheme.Stroke, 1f);

                Image topBar = CherzoUiTheme.CreateImage(slot, "TopBar", CherzoUiTheme.Stroke);
                topBar.rectTransform.anchorMin = new Vector2(0f, 1f);
                topBar.rectTransform.anchorMax = new Vector2(1f, 1f);
                topBar.rectTransform.pivot = new Vector2(0.5f, 1f);
                topBar.rectTransform.sizeDelta = new Vector2(0f, 3f);

                TextMeshProUGUI lbl = CherzoUiTheme.CreateText(
                    slot, "Label", $"CHAMBER 0{i + 1}\n[○] EMPTY",
                    CherzoUiTheme.RedactionBold, 15f, CherzoUiTheme.MutedText, TextAlignmentOptions.Center);
                CherzoUiTheme.StretchFull(lbl.rectTransform, 10f);
                lbl.textWrappingMode = TextWrappingModes.Normal;

                synthSlotBorders[i] = topBar;
                synthSlotLabels[i] = lbl;
            }

            // 2x3 Specimen Cards (Zero spoiler: all look identical until collected/selected)
            for (int i = 0; i < UasQuestItems.Samples.Count && i < 6; i++)
            {
                int row = i / 3;
                int col = i % 3;
                UasQuestItem item = UasQuestItems.Samples[i];

                Button cardBtn = CherzoUiTheme.CreateStyledButton(
                    synthRoot, $"SpecimenCard_{i}", string.Empty,
                    CherzoUiTheme.Elevated, CherzoUiTheme.Stroke, CherzoUiTheme.PrimaryText,
                    () => actions.ToggleSample?.Invoke(item),
                    15f, CherzoUiTheme.RedactionBold);
                RectTransform rt = cardBtn.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(col / 3f, 1f);
                rt.anchorMax = new Vector2((col + 1) / 3f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.offsetMin = new Vector2(col == 0 ? 28f : 10f, -310f - row * 124f);
                rt.offsetMax = new Vector2(col == 2 ? -28f : -10f, -206f - row * 124f);

                TextMeshProUGUI nameLbl = CherzoUiTheme.CreateText(
                    rt, "SpecimenName", UasQuestItems.Label(item),
                    CherzoUiTheme.RedactionBold, 17f, CherzoUiTheme.PrimaryText, TextAlignmentOptions.Center, 1.5f);
                nameLbl.rectTransform.anchorMin = new Vector2(0f, 0.45f);
                nameLbl.rectTransform.anchorMax = new Vector2(1f, 0.90f);
                nameLbl.rectTransform.offsetMin = new Vector2(8f, 0f);
                nameLbl.rectTransform.offsetMax = new Vector2(-8f, 0f);

                TextMeshProUGUI stateLbl = CherzoUiTheme.CreateText(
                    rt, "SpecimenState", "[○] AVAILABLE",
                    CherzoUiTheme.Redaction, 13f, CherzoUiTheme.MutedText, TextAlignmentOptions.Center, 1.5f);
                stateLbl.rectTransform.anchorMin = new Vector2(0f, 0.12f);
                stateLbl.rectTransform.anchorMax = new Vector2(1f, 0.42f);
                stateLbl.rectTransform.offsetMin = new Vector2(8f, 0f);
                stateLbl.rectTransform.offsetMax = new Vector2(-8f, 0f);

                sampleButtons[i] = cardBtn;
                sampleTitleLabels[i] = nameLbl;
                sampleStateLabels[i] = stateLbl;
            }

            // Two-state Output Strip
            RectTransform outStrip = CherzoUiTheme.CreateRect(synthRoot, "OutputStrip");
            outStrip.anchorMin = new Vector2(0f, 0f);
            outStrip.anchorMax = new Vector2(1f, 0f);
            outStrip.pivot = new Vector2(0.5f, 0f);
            outStrip.anchoredPosition = new Vector2(0f, 126f);
            outStrip.sizeDelta = new Vector2(-56f, 54f);
            Image outBg = CherzoUiTheme.CreateImage(outStrip, "Bg", CherzoUiTheme.Recessed);
            CherzoUiTheme.StretchFull(outBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(outStrip, CherzoUiTheme.LabCyan, 1f);
            synthOutputBannerLabel = CherzoUiTheme.CreateText(
                outStrip, "Text", string.Empty,
                CherzoUiTheme.RedactionBold, 14f, CherzoUiTheme.PrimaryText, TextAlignmentOptions.Center, 1f);
            CherzoUiTheme.StretchFull(synthOutputBannerLabel.rectTransform, 12f);

            // Action Buttons
            synthViewNotebookButton = CherzoUiTheme.CreateStyledButton(
                synthRoot, "NotebookBtn", "VIEW NOTEBOOK",
                CherzoUiTheme.Recessed, CherzoUiTheme.Stroke, CherzoUiTheme.PrimaryText,
                () => actions.ToggleNotebookFromSynth?.Invoke(true),
                14f, CherzoUiTheme.RedactionBold, TextAlignmentOptions.Center, 1.5f);
            RectTransform nbRt = synthViewNotebookButton.GetComponent<RectTransform>();
            nbRt.anchorMin = new Vector2(0f, 0f);
            nbRt.anchorMax = new Vector2(0.32f, 0f);
            nbRt.pivot = new Vector2(0f, 0f);
            nbRt.offsetMin = new Vector2(28f, 64f);
            nbRt.offsetMax = new Vector2(-6f, 110f);

            synthClearButton = CherzoUiTheme.CreateStyledButton(
                synthRoot, "ClearBtn", "CLEAR CHAMBERS",
                CherzoUiTheme.Recessed, CherzoUiTheme.Stroke, CherzoUiTheme.MutedText,
                () => actions.ClearSamples?.Invoke(),
                14f, CherzoUiTheme.RedactionBold, TextAlignmentOptions.Center, 1.5f);
            RectTransform clRt = synthClearButton.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(0.32f, 0f);
            clRt.anchorMax = new Vector2(0.62f, 0f);
            clRt.pivot = new Vector2(0.5f, 0f);
            clRt.offsetMin = new Vector2(6f, 64f);
            clRt.offsetMax = new Vector2(-6f, 110f);

            synthCraftButton = CherzoUiTheme.CreateStyledButton(
                synthRoot, "SynthesizeBtn", "SYNTHESIZE CHELATOR-X",
                CherzoUiTheme.Elevated, CherzoUiTheme.LabCyan, CherzoUiTheme.LabCyan,
                () => actions.ExecuteSynthesis?.Invoke(),
                14f, CherzoUiTheme.RedactionBold, TextAlignmentOptions.Center, 2f);
            RectTransform crRt = synthCraftButton.GetComponent<RectTransform>();
            crRt.anchorMin = new Vector2(0.62f, 0f);
            crRt.anchorMax = new Vector2(1f, 0f);
            crRt.pivot = new Vector2(1f, 0f);
            crRt.offsetMin = new Vector2(6f, 64f);
            crRt.offsetMax = new Vector2(-28f, 110f);

            // Bottom Feedback Bar
            RectTransform footer = CherzoUiTheme.CreateRect(synthRoot, "Footer");
            footer.anchorMin = new Vector2(0f, 0f);
            footer.anchorMax = new Vector2(1f, 0f);
            footer.pivot = new Vector2(0.5f, 0f);
            footer.sizeDelta = new Vector2(0f, 48f);
            Image fBg = CherzoUiTheme.CreateImage(footer, "Bg", CherzoUiTheme.Elevated);
            CherzoUiTheme.StretchFull(fBg.rectTransform);
            synthFeedbackLabel = CherzoUiTheme.CreateText(
                footer, "Feedback", string.Empty,
                CherzoUiTheme.Redaction, 14f, CherzoUiTheme.LabCyan, TextAlignmentOptions.Left);
            CherzoUiTheme.StretchFull(synthFeedbackLabel.rectTransform, 14f);
            synthFeedbackLabel.rectTransform.offsetMin = new Vector2(28f, 6f);
        }

        private void BuildRescueOverlayView()
        {
            overlayRoot = CreateWindowShell(
                "RescueOverlayView",
                new Vector2(720f, 480f),
                CherzoUiTheme.Surface,
                CherzoUiTheme.Stroke,
                CherzoUiTheme.Tungsten,
                out overlayGroup);

            overlayTopAccent = CherzoUiTheme.CreateImage(overlayRoot, "TopRule", CherzoUiTheme.Tungsten);
            overlayTopAccent.rectTransform.anchorMin = new Vector2(0f, 1f);
            overlayTopAccent.rectTransform.anchorMax = new Vector2(1f, 1f);
            overlayTopAccent.rectTransform.pivot = new Vector2(0.5f, 1f);
            overlayTopAccent.rectTransform.sizeDelta = new Vector2(0f, 3f);

            overlayKickerLabel = CherzoUiTheme.CreateText(
                overlayRoot, "Kicker", "CHERZO  //  RESCUE OPERATION",
                CherzoUiTheme.RedactionBold, 12f, CherzoUiTheme.Tungsten, TextAlignmentOptions.Left, 2.5f);
            CherzoUiTheme.AnchorTopStretch(overlayKickerLabel.rectTransform, 26f, 20f, 32f, 140f);

            overlayTitleLabel = CherzoUiTheme.CreateText(
                overlayRoot, "Title", "OPERATION PAUSED",
                CherzoUiTheme.Cinzel, 30f, CherzoUiTheme.PrimaryText, TextAlignmentOptions.Left, 2f);
            CherzoUiTheme.AnchorTopStretch(overlayTitleLabel.rectTransform, 48f, 56f, 32f, 140f);

            overlayCloseButton = CherzoUiTheme.CreateStyledButton(
                overlayRoot, "CloseButton", "[ESC]",
                CherzoUiTheme.Recessed, CherzoUiTheme.Stroke, CherzoUiTheme.MutedText,
                () => actions.CloseRequested?.Invoke(),
                13f, CherzoUiTheme.RedactionBold, TextAlignmentOptions.Center, 1.5f);
            RectTransform ocRt = overlayCloseButton.GetComponent<RectTransform>();
            ocRt.anchorMin = new Vector2(1f, 1f);
            ocRt.anchorMax = new Vector2(1f, 1f);
            ocRt.pivot = new Vector2(1f, 1f);
            ocRt.anchoredPosition = new Vector2(-28f, -28f);
            ocRt.sizeDelta = new Vector2(88f, 36f);

            overlayBodyLabel = CherzoUiTheme.CreateText(
                overlayRoot, "Body", string.Empty,
                CherzoUiTheme.Sans, 16f, CherzoUiTheme.PrimaryText, TextAlignmentOptions.TopLeft);
            overlayBodyLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            overlayBodyLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            overlayBodyLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            overlayBodyLabel.rectTransform.anchoredPosition = new Vector2(0f, -110f);
            overlayBodyLabel.rectTransform.sizeDelta = new Vector2(-64f, 64f);
            overlayBodyLabel.textWrappingMode = TextWrappingModes.Normal;

            endingSealsGroup = CherzoUiTheme.CreateRect(overlayRoot, "EndingSeals");
            endingSealsGroup.anchorMin = new Vector2(0f, 1f);
            endingSealsGroup.anchorMax = new Vector2(1f, 1f);
            endingSealsGroup.pivot = new Vector2(0.5f, 1f);
            endingSealsGroup.anchoredPosition = new Vector2(0f, -168f);
            endingSealsGroup.sizeDelta = new Vector2(-64f, 138f);

            string[] seals =
            {
                "01   HYDRA CONTROLLER VERIFIED",
                "02   COOLING AND PRESSURE STABLE",
                "03   CHELATOR-X DELIVERED"
            };
            for (int i = 0; i < 3; i++)
            {
                RectTransform sealRow = CherzoUiTheme.CreateRect(endingSealsGroup, $"Seal_{i}");
                sealRow.anchorMin = new Vector2(0f, 1f);
                sealRow.anchorMax = new Vector2(1f, 1f);
                sealRow.pivot = new Vector2(0.5f, 1f);
                sealRow.anchoredPosition = new Vector2(0f, -i * 44f);
                sealRow.sizeDelta = new Vector2(0f, 38f);
                Image srBg = CherzoUiTheme.CreateImage(sealRow, "Bg", CherzoUiTheme.VerifiedWash);
                CherzoUiTheme.StretchFull(srBg.rectTransform);
                CherzoUiTheme.CreateHairlineBorder(sealRow, CherzoUiTheme.Verified, 1f);

                TextMeshProUGUI sTxt = CherzoUiTheme.CreateText(
                    sealRow, "Txt", seals[i],
                    CherzoUiTheme.RedactionBold, 14f, CherzoUiTheme.PrimaryText, TextAlignmentOptions.Left, 1.5f);
                CherzoUiTheme.StretchFull(sTxt.rectTransform);
                sTxt.rectTransform.offsetMin = new Vector2(14f, 0f);
                sTxt.rectTransform.offsetMax = new Vector2(-14f, 0f);
            }

            overlayEpigraphLabel = CherzoUiTheme.CreateText(
                overlayRoot, "Epigraph", "The chase is over. Laras is breathing steadily.",
                CherzoUiTheme.RedactionItalic, 17f, CherzoUiTheme.Tungsten, TextAlignmentOptions.Center);
            overlayEpigraphLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            overlayEpigraphLabel.rectTransform.anchorMax = new Vector2(1f, 0f);
            overlayEpigraphLabel.rectTransform.pivot = new Vector2(0.5f, 0f);
            overlayEpigraphLabel.rectTransform.anchoredPosition = new Vector2(0f, 108f);
            overlayEpigraphLabel.rectTransform.sizeDelta = new Vector2(-64f, 40f);
            endingSealsGroup.gameObject.SetActive(false);

            overlayPrimaryButton = CherzoUiTheme.CreateStyledButton(
                overlayRoot, "PrimaryButton", "RESUME",
                CherzoUiTheme.Elevated, CherzoUiTheme.Tungsten, CherzoUiTheme.PrimaryText,
                null, 14f, CherzoUiTheme.RedactionBold, TextAlignmentOptions.Center, 2f);
            RectTransform pRt = overlayPrimaryButton.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0f, 0f);
            pRt.anchorMax = new Vector2(0.32f, 0f);
            pRt.offsetMin = new Vector2(32f, 32f);
            pRt.offsetMax = new Vector2(-6f, 80f);
            overlayPrimaryLabel = overlayPrimaryButton.GetComponentInChildren<TextMeshProUGUI>(true);

            overlaySecondaryButton = CherzoUiTheme.CreateStyledButton(
                overlayRoot, "SecondaryButton", "RESTART",
                CherzoUiTheme.Recessed, CherzoUiTheme.Stroke, CherzoUiTheme.PrimaryText,
                null, 14f, CherzoUiTheme.RedactionBold, TextAlignmentOptions.Center, 2f);
            RectTransform sRt = overlaySecondaryButton.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.34f, 0f);
            sRt.anchorMax = new Vector2(0.66f, 0f);
            sRt.offsetMin = new Vector2(6f, 32f);
            sRt.offsetMax = new Vector2(-6f, 80f);
            overlaySecondaryLabel = overlaySecondaryButton.GetComponentInChildren<TextMeshProUGUI>(true);

            overlayTertiaryButton = CherzoUiTheme.CreateStyledButton(
                overlayRoot, "TertiaryButton", "MAIN MENU",
                CherzoUiTheme.Recessed, CherzoUiTheme.Stroke, CherzoUiTheme.MutedText,
                null, 14f, CherzoUiTheme.RedactionBold, TextAlignmentOptions.Center, 2f);
            RectTransform tRt = overlayTertiaryButton.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.68f, 0f);
            tRt.anchorMax = new Vector2(1f, 0f);
            tRt.offsetMin = new Vector2(6f, 32f);
            tRt.offsetMax = new Vector2(-32f, 80f);
            overlayTertiaryLabel = overlayTertiaryButton.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        // ------------------------------------------------------------------
        // BIND DATA
        // ------------------------------------------------------------------

        private void BindTerminal(
            UasTerminalTab activeTab,
            UasBackupId? selectedBackup,
            UasProgression progression,
            string feedback,
            bool feedbackIsWarning)
        {
            for (int i = 0; i < 4; i++)
            {
                bool active = (int)activeTab == i;
                terminalPages[i].gameObject.SetActive(active);
                terminalTabAccents[i].gameObject.SetActive(active);
                terminalTabLabels[i].color = active ? CherzoUiTheme.Tungsten : CherzoUiTheme.MutedText;
                terminalTabButtons[i].GetComponent<Image>().color = active ? CherzoUiTheme.Elevated : CherzoUiTheme.Recessed;
            }

            // Audit Rail
            UasEvidence ev = progression.Evidence;
            bool[] verified =
            {
                (ev & UasEvidence.Dashboard) != 0,
                (ev & UasEvidence.Logs) != 0,
                (ev & UasEvidence.RecoveryManual) != 0,
                (ev & UasEvidence.Gauge) != 0
            };
            string[] evNames = { "Terminal Dashboard", "System Event Logs", "IT Recovery Manual", "Physical Pressure Gauge" };
            int count = 0;
            for (int i = 0; i < 4; i++)
            {
                if (verified[i]) count++;
                auditLabels[i].text = (verified[i] ? "[✓] " : "[○] ") + evNames[i];
                auditLabels[i].color = verified[i] ? CherzoUiTheme.Verified : CherzoUiTheme.MutedText;
            }
            auditSummaryLabel.text = count == 4 ? "[✓] 4/4 EVIDENCE VERIFIED — READY" : $"[!] {count}/4 EVIDENCE VERIFIED";
            auditSummaryLabel.color = count == 4 ? CherzoUiTheme.Verified : CherzoUiTheme.Tungsten;

            // Dashboard Page
            bool recovered = (int)progression.Phase >= (int)UasPhase.Machinery;
            if (recovered)
            {
                dashCachedStatusLabel.text = $"[✓] LIVE PRESSURE  //  {progression.Pressure}";
                dashCachedStatusLabel.color = CherzoUiTheme.Verified;
                dashCachedDetailLabel.text = "Controller responsive. Sensor telemetry sync restored.";
            }
            else
            {
                dashCachedStatusLabel.text = "[●] DASHBOARD  //  NORMAL (CACHED)";
                dashCachedStatusLabel.color = CherzoUiTheme.Tungsten;
                dashCachedDetailLabel.text = "Last sync failed. The displayed status comes from a cached snapshot — do not trust without physical verification.";
            }

            bool gaugeChecked = (ev & UasEvidence.Gauge) != 0;
            if (gaugeChecked)
            {
                bool critical = progression.Pressure == "CRITICAL";
                dashPhysicalBorderAccent.color = critical ? CherzoUiTheme.Crimson : CherzoUiTheme.Verified;
                dashPhysicalStatusLabel.text = critical
                    ? $"[!] PHYSICAL GAUGE  //  {progression.Pressure} (CONTRADICTION)"
                    : $"[✓] PHYSICAL GAUGE  //  {progression.Pressure}";
                dashPhysicalStatusLabel.color = critical ? CherzoUiTheme.Crimson : CherzoUiTheme.Verified;
                dashPhysicalDetailLabel.text = critical
                    ? "Local analog manometer shows CRITICAL overpressure despite cached dashboard reporting NORMAL."
                    : "Local analog gauge matches live telemetry.";
            }
            else
            {
                dashPhysicalBorderAccent.color = CherzoUiTheme.MutedText;
                dashPhysicalStatusLabel.text = "[○] PHYSICAL GAUGE  //  UNVERIFIED";
                dashPhysicalStatusLabel.color = CherzoUiTheme.MutedText;
                dashPhysicalDetailLabel.text = "Inspect the physical pressure gauge mounted in the Control Room to verify live conditions.";
            }

            // Backups Page (Zero Spoiler)
            for (int i = 0; i < UasRunState.Backups.Count && i < 4; i++)
            {
                bool sel = selectedBackup.HasValue && selectedBackup.Value == UasRunState.Backups[i].Id;
                backupRowButtons[i].GetComponent<Image>().color = sel ? new Color(0.16f, 0.17f, 0.14f, 1f) : CherzoUiTheme.Elevated;
                backupRowBorders[i].color = sel ? CherzoUiTheme.Tungsten : CherzoUiTheme.Stroke;
                backupSelectGlyphs[i].text = sel ? "[●]" : "[○]";
                backupSelectGlyphs[i].color = sel ? CherzoUiTheme.Tungsten : CherzoUiTheme.MutedText;
            }

            bool hasAllEvidence = ev == UasEvidence.All;
            backupMissingLabel.text = hasAllEvidence
                ? "[✓] All evidence verified. Select the compliant record and execute recovery."
                : "[!] Still to inspect: " + BuildMissingEvidenceList(ev);
            backupMissingLabel.color = hasAllEvidence ? CherzoUiTheme.Verified : CherzoUiTheme.Tungsten;
            executeBackupButton.interactable = progression.Phase == UasPhase.Evidence && hasAllEvidence && selectedBackup.HasValue;

            // Diagnostics Page
            if ((int)progression.Phase >= (int)UasPhase.Machinery)
            {
                string labStatus = progression.FacilityStabilized ? "RELEASED" : "LOCKED";
                diagHeaderLabel.text = "[✓] DIAGNOSTICS VERIFIED";
                diagHeaderLabel.color = CherzoUiTheme.Verified;
                diagBodyLabel.text =
                    "[✓] Controller: RESPONSIVE\n" +
                    "[✓] Sensor Sync: RESTORED\n" +
                    $"[!] Physical Pressure: {progression.Pressure}\n" +
                    $"[{(progression.FacilityStabilized ? "✓" : "○")}] Laboratory Interlock: {labStatus}";
                runDiagnosticsButton.interactable = false;
            }
            else
            {
                bool canRun = progression.Phase == UasPhase.Diagnostics;
                diagHeaderLabel.text = canRun ? "[●] READY TO VERIFY" : "[○] DIAGNOSTICS UNAVAILABLE";
                diagHeaderLabel.color = canRun ? CherzoUiTheme.Tungsten : CherzoUiTheme.MutedText;
                diagBodyLabel.text = canRun
                    ? "Verify controller integrity, restore sensor sync, read live pressure, and inspect laboratory interlock."
                    : "Restore a validated backup record from Backup Manager before running diagnostics.";
                runDiagnosticsButton.interactable = canRun;
            }

            SetFooterText(terminalFeedbackLabel, feedback, feedbackIsWarning, CherzoUiTheme.Tungsten);
        }

        private void BindDocument(UasStation station, UasProgression progression, bool backToSynth)
        {
            docMachineryDiagram.gameObject.SetActive(station == UasStation.MachineryManual);
            docBackToSynthButton.gameObject.SetActive(backToSynth);

            switch (station)
            {
                case UasStation.RecoveryManual:
                    docPaperBg.color = CherzoUiTheme.PaperSop;
                    docTopAccent.color = CherzoUiTheme.PaperInk;
                    docKickerLabel.text = "IT INFRASTRUCTURE  //  STANDARD OPERATING PROCEDURE";
                    docStampLabel.text = "SOP-HYDRA-04";
                    docStampLabel.color = CherzoUiTheme.PaperMutedInk;
                    docTitleLabel.text = "IT RECOVERY MANUAL";
                    docBodyLabel.text =
                        "<b>BACKUP ACCEPTANCE CRITERIA</b>\n\n" +
                        "   [1]  Integrity must be marked <b>VERIFIED</b>.\n" +
                        "   [2]  Hardware profile must match <b>CURRENT</b> control hardware.\n" +
                        "   [3]  Physical validation must have <b>PASSED</b>.\n\n" +
                        "A newer release or a passed simulation alone is insufficient for emergency deployment.";
                    docFooterNoteLabel.text = "FIELD NOTE: Compare cached dashboard telemetry against the physical gauge; check system logs for the last clean sync.";
                    break;

                case UasStation.MachineryManual:
                    docPaperBg.color = CherzoUiTheme.PaperSop;
                    docTopAccent.color = CherzoUiTheme.PaperInk;
                    docKickerLabel.text = "FACILITY ENGINEERING  //  LOCKOUT RECOVERY";
                    docStampLabel.text = "ENG-SEQ-02";
                    docStampLabel.color = CherzoUiTheme.PaperMutedInk;
                    docTitleLabel.text = "MACHINERY MANUAL";
                    docBodyLabel.text =
                        "<b>MODULE STARTUP DEPENDENCY SEQUENCE</b>\n\n" +
                        "Activate control modules strictly in dependency order below.\n" +
                        "Note: Switchgear panel layout is physically scrambled — read labels carefully.";
                    docFooterNoteLabel.text = "INTERLOCK RULE: A dependency fault resets the sequence immediately. Laboratory interlock releases once all 3 modules are active.";
                    break;

                case UasStation.Report:
                    docPaperBg.color = CherzoUiTheme.PaperReport;
                    docTopAccent.color = CherzoUiTheme.Crimson;
                    docKickerLabel.text = "MEDICAL INCIDENT DOSSIER  //  CONTAMINATION BRIEF";
                    docStampLabel.text = "[!] BIO-EXPOSURE BR-7";
                    docStampLabel.color = CherzoUiTheme.Crimson;
                    docTitleLabel.text = "EMERGENCY RESEARCH REPORT";
                    docBodyLabel.text =
                        "<b>EXPOSED PERSONNEL:</b>   Dr. Laras\n" +
                        "<b>AGENT CLASS:</b>   BR-7 Aerosolized Compound\n\n" +
                        "<b>REQUIRED COUNTERAGENT:</b>   <b>Chelator-X</b>\n" +
                        "<b>SYNTHESIS LOCATION:</b>   Laboratory Testing Bench\n" +
                        $"<b>PREPARATION STATUS:</b>   {(progression.AntidoteCrafted ? "SYNTHESIZED" : "NOT SYNTHESIZED")}";
                    docFooterNoteLabel.text = "DIRECTIVE: Consult the Research Notebook in Laboratory Testing before combining reagents.";
                    break;

                case UasStation.ResearchNotebook:
                    docPaperBg.color = CherzoUiTheme.PaperNote;
                    docTopAccent.color = CherzoUiTheme.LabCyan;
                    docKickerLabel.text = "DR. LARAS BENCH LOG  //  FORMULATION NOTES";
                    docStampLabel.text = "REF: CX-ACE";
                    docStampLabel.color = CherzoUiTheme.PaperInk;
                    docTitleLabel.text = "RESEARCH NOTEBOOK";
                    docBodyLabel.text =
                        "<b>FORMULA CX-ACE  (BR-7 COUNTERAGENT)</b>\n\n" +
                        "   •  <b>CX-A</b>   —   Base component\n" +
                        "   •  <b>CX-C</b>   —   Neutralization component\n" +
                        "   •  <b>CX-E</b>   —   Stabilizer\n\n" +
                        "Select these three compatible samples in any order at the Laboratory Synthesizer.";
                    docFooterNoteLabel.text = "EXTRACTION REMINDER: Retrieve the separate Delivery Device from the laboratory storage cabinet once synthesis completes.";
                    break;
            }
        }

        private void BindGauge(UasProgression progression)
        {
            string pressure = progression.Pressure;
            bool critical = pressure == "CRITICAL";
            bool stable = pressure == "STABLE";

            Color tone = stable ? CherzoUiTheme.Verified : critical ? CherzoUiTheme.Crimson : CherzoUiTheme.Tungsten;
            int activeCount = stable ? 4 : critical ? 11 : 7;

            gaugeBadgeLabel.text = critical ? "[!] OVERPRESSURE ALERT" : stable ? "[✓] NOMINAL PRESSURE" : "[▲] STABILIZING";
            gaugeBadgeLabel.color = tone;
            gaugeReadoutLabel.text = pressure;
            gaugeReadoutLabel.color = tone;

            for (int i = 0; i < gaugeSegments.Length; i++)
            {
                gaugeSegments[i].color = i < activeCount ? tone : CherzoUiTheme.Elevated;
            }

            gaugeDetailLabel.text =
                "This local manometer reads directly from the primary coolant line and does not depend on HYDRA telemetry sync.\n\n" +
                (critical
                    ? "Controller software can report NORMAL from stale cache while physical facility pressure remains CRITICAL."
                    : "Recheck pressure as machinery stabilization modules come online.");
        }

        private void BindMachinery(UasProgression progression, string feedback, bool feedbackIsWarning)
        {
            bool completed = progression.FacilityStabilized;
            int activeModules = progression.ActiveModules;
            bool unlocked = !completed && progression.MachineryManualRead;

            machineryStatusLabel.text = completed
                ? $"[✓] FACILITY STABILIZED  //  3/3 ACTIVE  ·  PRESSURE: {progression.Pressure}"
                : $"[{(unlocked ? "●" : "○")}] {activeModules}/3 MODULES ACTIVE  ·  PRESSURE: {progression.Pressure}";
            machineryStatusLabel.color = completed ? CherzoUiTheme.Verified : CherzoUiTheme.Tungsten;

            machinerySubLabel.text = completed
                ? "Laboratory interlock released. Proceed to inspect the Emergency Research Report."
                : progression.MachineryManualRead
                    ? "Engage control modules in the dependency sequence specified in the Machinery Manual."
                    : "[!] Read the Machinery Manual in the Control Room to unlock switchgear controls.";

            UasModule[] ordered = { UasModule.M02, UasModule.M03, UasModule.M01 };
            for (int i = 0; i < 3; i++)
            {
                bool active = (int)ordered[i] <= activeModules;
                moduleButtons[i].interactable = unlocked;
                moduleButtons[i].GetComponent<Image>().color = active ? CherzoUiTheme.VerifiedWash : CherzoUiTheme.Recessed;
                moduleAccents[i].color = active ? CherzoUiTheme.Verified : CherzoUiTheme.Stroke;
                moduleStateLabels[i].text = active ? "ACTIVE" : "STANDBY";
                moduleStateLabels[i].color = active ? CherzoUiTheme.Verified : CherzoUiTheme.MutedText;
            }

            machineryResetButton.interactable = unlocked && activeModules > 0 && progression.Phase == UasPhase.Machinery;
            SetFooterText(machineryFeedbackLabel, feedback, feedbackIsWarning, CherzoUiTheme.Tungsten);
        }

        private void BindSynthesizer(
            IReadOnlyList<UasQuestItem> selectedSamples,
            UasProgression progression,
            string feedback,
            bool feedbackIsWarning)
        {
            for (int i = 0; i < 3; i++)
            {
                bool filled = i < selectedSamples.Count;
                synthSlotLabels[i].text = filled
                    ? $"CHAMBER 0{i + 1}\n[●] {UasQuestItems.Label(selectedSamples[i])}"
                    : $"CHAMBER 0{i + 1}\n[○] EMPTY";
                synthSlotLabels[i].color = filled ? CherzoUiTheme.LabCyan : CherzoUiTheme.MutedText;
                synthSlotBorders[i].color = filled ? CherzoUiTheme.LabCyan : CherzoUiTheme.Stroke;
            }

            bool crafted = progression.AntidoteCrafted;
            bool notebookRead = progression.NotebookRead;

            for (int i = 0; i < UasQuestItems.Samples.Count && i < 6; i++)
            {
                UasQuestItem item = UasQuestItems.Samples[i];
                bool hasItem = progression.HasItem(item);
                bool selected = false;
                for (int s = 0; s < selectedSamples.Count; s++)
                {
                    if (selectedSamples[s] == item) { selected = true; break; }
                }

                sampleButtons[i].interactable = !crafted && hasItem && notebookRead;
                if (selected)
                {
                    sampleButtons[i].GetComponent<Image>().color = CherzoUiTheme.LabCyanWash;
                    sampleTitleLabels[i].color = CherzoUiTheme.PrimaryText;
                    sampleStateLabels[i].text = "[✓] SELECTED";
                    sampleStateLabels[i].color = CherzoUiTheme.LabCyan;
                }
                else if (hasItem)
                {
                    sampleButtons[i].GetComponent<Image>().color = CherzoUiTheme.Elevated;
                    sampleTitleLabels[i].color = CherzoUiTheme.PrimaryText;
                    sampleStateLabels[i].text = "[○] AVAILABLE";
                    sampleStateLabels[i].color = CherzoUiTheme.MutedText;
                }
                else
                {
                    sampleButtons[i].GetComponent<Image>().color = CherzoUiTheme.Recessed;
                    sampleTitleLabels[i].color = CherzoUiTheme.MutedText;
                    sampleStateLabels[i].text = "[✕] NOT COLLECTED";
                    sampleStateLabels[i].color = CherzoUiTheme.MutedText;
                }
            }

            if (crafted)
            {
                synthOutputBannerLabel.text = progression.HasItem(UasQuestItem.Antidote)
                    ? "[✓] CHELATOR-X COLLECTED — RETRIEVE DELIVERY DEVICE FROM CABINET"
                    : "[✓] SYNTHESIS COMPLETE — COLLECT CHELATOR-X FROM OUTPUT TRAY";
                synthOutputBannerLabel.color = CherzoUiTheme.Verified;
            }
            else if (!notebookRead)
            {
                synthOutputBannerLabel.text = "[!] INTERLOCK: READ RESEARCH NOTEBOOK TO AUTHORIZE SYNTHESIS";
                synthOutputBannerLabel.color = CherzoUiTheme.Tungsten;
            }
            else
            {
                synthOutputBannerLabel.text = "[●] CHAMBER READY — LOAD THREE COMPATIBLE SAMPLES";
                synthOutputBannerLabel.color = CherzoUiTheme.LabCyan;
            }

            synthViewNotebookButton.interactable = notebookRead;
            synthClearButton.interactable = !crafted && selectedSamples.Count > 0;
            synthCraftButton.interactable = !crafted && notebookRead && selectedSamples.Count == 3;
            SetFooterText(synthFeedbackLabel, feedback, feedbackIsWarning, CherzoUiTheme.LabCyan);
        }

        private void BindRescueOverlay(UasRescueOverlay overlay, bool canDismiss, string feedback, bool feedbackIsWarning)
        {
            overlayCloseButton.gameObject.SetActive(canDismiss);
            endingSealsGroup.gameObject.SetActive(overlay == UasRescueOverlay.Ending);
            overlayEpigraphLabel.gameObject.SetActive(overlay == UasRescueOverlay.Ending);

            overlayPrimaryButton.onClick.RemoveAllListeners();
            overlaySecondaryButton.onClick.RemoveAllListeners();
            overlayTertiaryButton.onClick.RemoveAllListeners();

            switch (overlay)
            {
                case UasRescueOverlay.Pause:
                    overlayTopAccent.color = CherzoUiTheme.Tungsten;
                    overlayKickerLabel.text = "CHERZO  //  SIMULATION PAUSED";
                    overlayKickerLabel.color = CherzoUiTheme.Tungsten;
                    overlayTitleLabel.text = "OPERATION PAUSED";
                    overlayBodyLabel.text = "Timer and player movement are paused. Resume when ready to continue.";
                    SetOverlayButtonSpan(overlayPrimaryButton, 0f, 0.32f, 32f, -6f);
                    SetOverlayButtonSpan(overlaySecondaryButton, 0.34f, 0.66f, 6f, -6f);
                    SetOverlayButtonSpan(overlayTertiaryButton, 0.68f, 1f, 6f, -32f);
                    ConfigureOverlayButton(overlayPrimaryButton, overlayPrimaryLabel, "RESUME [P / ESC]", CherzoUiTheme.Tungsten, () => actions.CloseRequested?.Invoke());
                    ConfigureOverlayButton(overlaySecondaryButton, overlaySecondaryLabel, "RESTART", CherzoUiTheme.Stroke, () => actions.RestartRun?.Invoke());
                    ConfigureOverlayButton(overlayTertiaryButton, overlayTertiaryLabel, "MAIN MENU", CherzoUiTheme.Stroke, () => actions.ReturnToMainMenu?.Invoke());
                    break;

                case UasRescueOverlay.Retry:
                    overlayTopAccent.color = CherzoUiTheme.Crimson;
                    overlayKickerLabel.text = "CHERZO  //  EXTRACTION INTERRUPTED";
                    overlayKickerLabel.color = CherzoUiTheme.Crimson;
                    overlayTitleLabel.text = "RESCUE WINDOW EXPIRED";
                    overlayBodyLabel.text = "Laras still needs help. Retry from the Control Room entrance with Chelator-X and the Delivery Device.";
                    SetOverlayButtonSpan(overlayPrimaryButton, 0f, 0.49f, 32f, -8f);
                    SetOverlayButtonSpan(overlayTertiaryButton, 0.51f, 1f, 8f, -32f);
                    ConfigureOverlayButton(overlayPrimaryButton, overlayPrimaryLabel, "RETRY RESCUE", CherzoUiTheme.Crimson, () => actions.RetryRescue?.Invoke());
                    overlaySecondaryButton.gameObject.SetActive(false);
                    ConfigureOverlayButton(overlayTertiaryButton, overlayTertiaryLabel, "MAIN MENU", CherzoUiTheme.Stroke, () => actions.ReturnToMainMenu?.Invoke());
                    break;

                case UasRescueOverlay.Resolving:
                    overlayTopAccent.color = CherzoUiTheme.Verified;
                    overlayKickerLabel.text = "CHERZO  //  ADMINISTERING COUNTERAGENT";
                    overlayKickerLabel.color = CherzoUiTheme.Verified;
                    overlayTitleLabel.text = "ANTIDOTE DELIVERED";
                    overlayBodyLabel.text = "Chelator-X administered. Monitoring the response.";
                    overlayPrimaryButton.gameObject.SetActive(false);
                    overlaySecondaryButton.gameObject.SetActive(false);
                    overlayTertiaryButton.gameObject.SetActive(false);
                    break;

                case UasRescueOverlay.Ending:
                    overlayTopAccent.color = CherzoUiTheme.Verified;
                    overlayKickerLabel.text = "CHERZO  //  OPERATION CONCLUDED";
                    overlayKickerLabel.color = CherzoUiTheme.Verified;
                    overlayTitleLabel.text = "DR. LARAS RESCUED";
                    overlayBodyLabel.text = "The facility is stable. Dr. Laras is recovering.";
                    SetOverlayButtonSpan(overlayPrimaryButton, 0f, 0.49f, 32f, -8f);
                    SetOverlayButtonSpan(overlayTertiaryButton, 0.51f, 1f, 8f, -32f);
                    ConfigureOverlayButton(overlayPrimaryButton, overlayPrimaryLabel, "RESTART OPERATION", CherzoUiTheme.Tungsten, () => actions.RestartRun?.Invoke());
                    overlaySecondaryButton.gameObject.SetActive(false);
                    ConfigureOverlayButton(overlayTertiaryButton, overlayTertiaryLabel, "MAIN MENU", CherzoUiTheme.Stroke, () => actions.ReturnToMainMenu?.Invoke());
                    break;
            }
        }

        private static TextMeshProUGUI CreateTableColumnCell(
            Transform parent,
            string name,
            string text,
            float minX,
            float maxX,
            Color color,
            TMP_FontAsset font,
            float fontSize,
            float characterSpacing)
        {
            TextMeshProUGUI lbl = CherzoUiTheme.CreateText(
                parent, name, text, font, fontSize, color, TextAlignmentOptions.Left, characterSpacing);
            RectTransform rt = lbl.rectTransform;
            rt.anchorMin = new Vector2(minX, 0f);
            rt.anchorMax = new Vector2(maxX, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return lbl;
        }

        private static void SetOverlayButtonSpan(Button btn, float minX, float maxX, float leftInset, float rightInset)
        {
            if (btn == null) return;
            RectTransform rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(minX, 0f);
            rt.anchorMax = new Vector2(maxX, 0f);
            rt.offsetMin = new Vector2(leftInset, 32f);
            rt.offsetMax = new Vector2(rightInset, 80f);
        }

        private static void ConfigureOverlayButton(Button btn, TextMeshProUGUI label, string text, Color borderColor, Action onClick)
        {
            if (btn == null) return;
            btn.gameObject.SetActive(true);
            if (label != null) label.text = text;
            btn.onClick.AddListener(() => onClick?.Invoke());
            Transform top = btn.transform.Find("BorderTop");
            if (top != null && top.TryGetComponent(out Image img)) img.color = borderColor;
        }

        private static void SetFooterText(TextMeshProUGUI label, string feedback, bool isWarning, Color normalColor)
        {
            if (string.IsNullOrEmpty(feedback))
            {
                label.text = string.Empty;
                return;
            }

            label.text = (isWarning ? "[!] " : "[✓] ") + feedback;
            label.color = isWarning ? CherzoUiTheme.Crimson : normalColor;
        }

        private static string BuildMissingEvidenceList(UasEvidence evidence)
        {
            var missing = new List<string>(4);
            if ((evidence & UasEvidence.Dashboard) == 0) missing.Add("Dashboard");
            if ((evidence & UasEvidence.Logs) == 0) missing.Add("System Logs");
            if ((evidence & UasEvidence.RecoveryManual) == 0) missing.Add("Recovery Manual");
            if ((evidence & UasEvidence.Gauge) == 0) missing.Add("Pressure Gauge");
            return string.Join(", ", missing);
        }
    }
}
