using GameDevelopmentProject.Cutscene;
using System.Collections.Generic;
using GameDevelopmentProject.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameDevelopmentProject.Quest.Uas
{
    [DisallowMultipleComponent]
    public sealed class UasRecoveryPanel : MonoBehaviour
    {
        [SerializeField] private UasProgression progression;
        [SerializeField] private InventoryUI inventory;
        [SerializeField] private UasRescueController rescue;

        internal GameplayCutsceneController Cutscenes { get; private set; }
        internal bool IsPlayingCutscene => Cutscenes != null && Cutscenes.Playing;
        private Transform machineryPanel;
        private bool isOpen;
        private UasStation station;
        private UasTerminalTab terminalTab;
        private UasBackupId? selectedBackup;
        private readonly List<UasQuestItem> selectedSamples = new List<UasQuestItem>(3);
        private bool showingNotebook;
        private UasRescueOverlay rescueOverlay;
        private string feedback = string.Empty;
        private bool feedbackIsWarning;

        private InteractionController interaction;
        private PlayerInputScript player;
        private PickUpController pickup;
        private bool interactionWasEnabled;
        private bool playerWasEnabled;
        private bool pickupWasEnabled;
        private bool inventoryWasEnabled;
        private CursorLockMode previousCursorLock;
        private bool previousCursorVisibility;
        private float previousTimeScale;

        private VirtualTerminalUI cachedTerminal;
        private GameplayHUDController cachedHud;
        private InteractionController cachedInteraction;
        private UasPanelUiBuilder uiBuilder;
        private bool isTransitioningScene;

        // Raka narrative trigger & Q1 45s / 90s progressive hint tracking
        private bool shownContradictionSubtitle;
        private UasPhase lastTrackedPhase;
        private UasEvidence lastTrackedEvidence;
        private float q1StallTimer;
        private bool shownHint45;
        private bool shownHint90;

        internal int ActiveModules => progression != null ? progression.ActiveModules : 0;
        public bool IsOpen => isOpen;
        internal bool InventoryIsOpen => inventory != null && inventory.IsInventoryOpen;

        private void Awake()
        {
            cachedTerminal = FindFirstObjectByType<VirtualTerminalUI>();
            cachedHud = FindFirstObjectByType<GameplayHUDController>();
            cachedInteraction = FindFirstObjectByType<InteractionController>();
            if (progression != null && inventory != null && rescue != null)
            {
                Cutscenes = gameObject.AddComponent<GameplayCutsceneController>();
                EnsureUiBuilder();
                lastTrackedPhase = progression.Phase;
                lastTrackedEvidence = progression.Evidence;
                return;
            }

            Debug.LogError("UAS panel requires progression, rescue and inventory UI references.", this);
            enabled = false;
        }

        private void OnDestroy()
        {
            uiBuilder?.DestroyTweens();
        }

        private void EnsureUiBuilder()
        {
            if (uiBuilder != null) return;

            var actions = new UasPanelActions
            {
                CloseRequested = () => { if (CanDismiss) Close(); },
                SelectTerminalTab = HandleSelectTerminalTab,
                SelectBackup = HandleSelectBackup,
                ExecuteBackup = HandleExecuteBackup,
                RunDiagnostics = HandleRunDiagnostics,
                ActivateModule = HandleActivateModule,
                ResetModules = HandleResetModules,
                ToggleNotebookFromSynth = HandleToggleNotebookFromSynth,
                ToggleSample = HandleToggleSample,
                ClearSamples = HandleClearSamples,
                ExecuteSynthesis = HandleExecuteSynthesis,
                RetryRescue = () => rescue?.Retry(),
                RestartRun = TriggerRestart,
                ReturnToMainMenu = TriggerMainMenu
            };
            uiBuilder = new UasPanelUiBuilder(actions);
        }

        internal void RegisterMachineryPanel(Transform target) => machineryPanel = target;

        internal bool CanOpen(UasStation requestedStation)
        {
            if (!isActiveAndEnabled || isOpen || IsPlayingCutscene || progression == null || !progression.isActiveAndEnabled) return false;
            if (InventoryIsOpen || (cachedTerminal != null && cachedTerminal.IsOpen) || (cachedHud != null && cachedHud.IsGameOver))
                return false;

            return requestedStation switch
            {
                UasStation.Terminal or UasStation.RecoveryManual or UasStation.Gauge => (int)progression.Phase >= (int)UasPhase.Evidence,
                UasStation.MachineryManual or UasStation.MachineryPanel => progression.Phase >= UasPhase.Machinery && progression.Phase < UasPhase.RescueEncounter,
                UasStation.Report => progression.Phase >= UasPhase.Report && progression.Phase < UasPhase.RescueEncounter,
                UasStation.ResearchNotebook or UasStation.Synthesizer => progression.Phase == UasPhase.Craft || progression.Phase == UasPhase.RescueReturn,
                _ => false
            };
        }

        internal void Open(UasStation requestedStation, InteractionController source)
        {
            if (!CanOpen(requestedStation) || Cursor.lockState != CursorLockMode.Locked || !CaptureInput(source)) return;

            EnsureUiBuilder();
            station = requestedStation;
            showingNotebook = false;

            switch (station)
            {
                case UasStation.Terminal:
                    terminalTab = progression.Phase == UasPhase.Diagnostics
                        ? UasTerminalTab.Diagnostics
                        : UasTerminalTab.Dashboard;
                    if (terminalTab == UasTerminalTab.Dashboard) progression.Inspect(UasEvidence.Dashboard);
                    break;
                case UasStation.RecoveryManual: progression.Inspect(UasEvidence.RecoveryManual); break;
                case UasStation.Gauge: progression.Inspect(UasEvidence.Gauge); break;
                case UasStation.MachineryManual: progression.InspectMachineryManual(); break;
                case UasStation.Report: progression.InspectReport(); break;
                case UasStation.ResearchNotebook: progression.InspectNotebook(); break;
            }

            CheckContradictionSubtitle();
            SyncQ1ProgressTracker();
            RefreshModal(animateOpen: true);
        }

        internal bool OpenRescueOverlay(UasRescueOverlay overlay, InteractionController source)
        {
            EnsureUiBuilder();
            bool freshOpen = rescueOverlay == UasRescueOverlay.None;
            if (freshOpen)
            {
                if (isOpen || !CaptureInput(source)) return false;
                previousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }

            rescueOverlay = overlay;
            uiBuilder.RenderRescueOverlay(rescueOverlay, CanDismiss, feedback, feedbackIsWarning, animateOpen: freshOpen);
            return true;
        }

        internal void CloseRescueOverlay() => Close();

        public void ForceCloseForGameOver()
        {
            if (isOpen)
            {
                isOpen = false;
                showingNotebook = false;
                rescueOverlay = UasRescueOverlay.None;
                uiBuilder?.HideModal(animate: false);
                if (inventory != null) inventory.enabled = inventoryWasEnabled;
                if (player != null)
                {
                    player.ClearMovementState();
                    player.enabled = false;
                }
                if (pickup != null) pickup.enabled = false;
                if (interaction != null)
                {
                    interaction.ClearInteractionText();
                    interaction.enabled = false;
                }
            }
            uiBuilder?.UpdateRescueHud(false, 0f, string.Empty);
        }

        public bool TogglePause()
        {
            if (isOpen && rescueOverlay == UasRescueOverlay.Pause)
            {
                Close();
                return true;
            }
            return RequestPause();
        }

        public bool RequestPause()
        {
            if (!isActiveAndEnabled || isOpen || IsPlayingCutscene || InventoryIsOpen) return false;
            if ((cachedTerminal != null && cachedTerminal.IsOpen) || (cachedHud != null && cachedHud.IsGameOver)) return false;
            if (progression != null && progression.Phase >= UasPhase.Ending) return false;

            if (rescue != null && rescue.IsEncounterActive)
            {
                rescue.TryPause();
                return isOpen;
            }

            if (cachedInteraction == null) cachedInteraction = FindFirstObjectByType<InteractionController>();
            return OpenRescueOverlay(UasRescueOverlay.Pause, cachedInteraction);
        }

        private bool CaptureInput(InteractionController source)
        {
            InteractionController resolvedInteraction = source != null ? source : FindFirstObjectByType<InteractionController>();
            PlayerInputScript playerSource = (resolvedInteraction != null ? resolvedInteraction.GetComponentInParent<PlayerInputScript>() : null)
                ?? FindFirstObjectByType<PlayerInputScript>();
            PickUpController pickupSource = (resolvedInteraction != null ? resolvedInteraction.GetComponentInParent<PickUpController>() : null)
                ?? FindFirstObjectByType<PickUpController>();

            interaction = resolvedInteraction;
            player = playerSource;
            pickup = pickupSource;

            if (interaction != null)
            {
                interactionWasEnabled = interaction.enabled;
                interaction.ClearInteractionText();
                interaction.enabled = false;
            }
            else
            {
                interactionWasEnabled = false;
            }

            if (player != null)
            {
                playerWasEnabled = player.enabled;
                player.ClearMovementState();
                player.enabled = false;
                if (player.TryGetComponent(out Rigidbody body))
                {
                    Vector3 velocity = body.linearVelocity;
                    body.linearVelocity = new Vector3(0f, velocity.y, 0f);
                }
            }
            else
            {
                playerWasEnabled = false;
            }

            if (pickup != null)
            {
                pickupWasEnabled = pickup.enabled;
                pickup.enabled = false;
            }
            else
            {
                pickupWasEnabled = false;
            }

            if (inventory != null)
            {
                inventoryWasEnabled = inventory.enabled;
                inventory.enabled = false;
            }
            else
            {
                inventoryWasEnabled = false;
            }

            previousCursorLock = Cursor.lockState;
            previousCursorVisibility = Cursor.visible;
            isOpen = true;
            feedback = string.Empty;
            feedbackIsWarning = false;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return true;
        }

        private void Update()
        {
            if (IsPlayingCutscene) return;
            bool escapePressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            bool pauseKeyPressed = Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame;
#if ENABLE_LEGACY_INPUT_MANAGER
            escapePressed |= Input.GetKeyDown(KeyCode.Escape);
            pauseKeyPressed |= Input.GetKeyDown(KeyCode.P);
#endif

            if (!isOpen)
            {
                if (InventoryIsOpen && escapePressed)
                {
                    if (inventory != null && !inventory.IsDocumentViewerOpen)
                    {
                        inventory.ToggleInventory();
                    }
                    return;
                }

                if (escapePressed || pauseKeyPressed)
                {
                    RequestPause();
                    return;
                }
            }
            else
            {
                if (escapePressed && station == UasStation.Synthesizer && showingNotebook)
                {
                    HandleToggleNotebookFromSynth(false);
                    return;
                }
                if ((escapePressed && CanDismiss) || (pauseKeyPressed && rescueOverlay == UasRescueOverlay.Pause))
                {
                    Close();
                    return;
                }
            }

            uiBuilder?.UpdateRescueHud(
                rescue != null && rescue.IsEncounterActive && !isOpen && !InventoryIsOpen &&
                (cachedHud == null || !cachedHud.IsGameOver),
                rescue != null ? rescue.TimeRemaining : 0f,
                rescue != null ? rescue.Status : string.Empty, rescue != null ? rescue.HitsTaken : 0);

            UpdateQ1ProgressiveHints();
        }

        private void OnDisable()
        {
            if (isTransitioningScene)
            {
                isOpen = false;
                Time.timeScale = 1f;
                rescueOverlay = UasRescueOverlay.None;
                uiBuilder?.HideModal(animate: false);
                return;
            }
            Close();
        }

        private void Close()
        {
            if (!isOpen) return;
            isOpen = false;
            showingNotebook = false;

            uiBuilder?.HideModal(animate: gameObject.activeInHierarchy && !isTransitioningScene);

            if (rescueOverlay != UasRescueOverlay.None)
            {
                Time.timeScale = previousTimeScale;
                rescueOverlay = UasRescueOverlay.None;
            }

            if (inventory != null) inventory.enabled = inventoryWasEnabled;
            if (player != null)
            {
                player.ClearMovementState();
                player.enabled = playerWasEnabled;
            }
            if (pickup != null) pickup.enabled = pickupWasEnabled;
            if (interaction != null)
            {
                interaction.SuppressInteraction();
                interaction.enabled = interactionWasEnabled;
            }

            if (!isTransitioningScene && (cachedHud == null || !cachedHud.IsGameOver))
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                Cursor.lockState = previousCursorLock;
                Cursor.visible = previousCursorVisibility;
            }
        }

        private bool CanDismiss => rescueOverlay == UasRescueOverlay.None || rescueOverlay == UasRescueOverlay.Pause;

        private void RefreshModal(bool animateOpen = false)
        {
            if (!isOpen || uiBuilder == null) return;

            if (rescueOverlay != UasRescueOverlay.None)
            {
                uiBuilder.RenderRescueOverlay(rescueOverlay, CanDismiss, feedback, feedbackIsWarning, animateOpen);
                return;
            }

            uiBuilder.RenderStation(
                station,
                terminalTab,
                selectedBackup,
                selectedSamples,
                showingNotebook,
                progression,
                feedback,
                feedbackIsWarning,
                animateOpen);
        }

        private void HandleSelectTerminalTab(UasTerminalTab tab)
        {
            terminalTab = tab;
            feedback = string.Empty;
            feedbackIsWarning = false;
            if (tab == UasTerminalTab.Dashboard) progression.Inspect(UasEvidence.Dashboard);
            if (tab == UasTerminalTab.Logs) progression.Inspect(UasEvidence.Logs);
            CheckContradictionSubtitle();
            SyncQ1ProgressTracker();
            RefreshModal(false);
        }

        private void HandleSelectBackup(UasBackupId id)
        {
            selectedBackup = id;
            feedback = string.Empty;
            feedbackIsWarning = false;
            RefreshModal(false);
        }

        private void HandleExecuteBackup()
        {
            if (!selectedBackup.HasValue) return;

            switch (progression.ExecuteBackup(selectedBackup.Value))
            {
                case UasBackupResult.Accepted:
                    terminalTab = UasTerminalTab.Diagnostics;
                    SetFeedback("Recovery completed. Run diagnostics to verify the result.");
                    Audio.CherzoAudioManager.Instance?.PlayAccessResult(true);
                    SyncQ1ProgressTracker();
                    break;
                case UasBackupResult.IncompatibleHardware:
                    SetFeedback("Hardware profile incompatible. Select a different record.", true);
                    Audio.CherzoAudioManager.Instance?.PlayUiError();
                    break;
                case UasBackupResult.MissingPhysicalValidation:
                    SetFeedback("Physical validation incomplete. Select a different record.", true);
                    Audio.CherzoAudioManager.Instance?.PlayUiError();
                    break;
            }

            RefreshModal(false);
            uiBuilder?.ShowFeedbackPunch(feedbackIsWarning);
        }

        private void HandleRunDiagnostics()
        {
            if (progression.RunDiagnostics())
            {
                SetFeedback("Controller recovered. Read the Machinery Manual to stabilize pressure.");
                Audio.CherzoAudioManager.Instance?.PlayAccessResult(true);
                SyncQ1ProgressTracker();
                RefreshModal(false);
                uiBuilder?.ShowFeedbackPunch(false);
            }
        }

        private void HandleActivateModule(UasModule module)
        {
            string label = module switch
            {
                UasModule.M01 => "M-01",
                UasModule.M02 => "M-02",
                UasModule.M03 => "M-03",
                _ => string.Empty
            };

            switch (progression.ActivateModule(module))
            {
                case UasModuleResult.Duplicate:
                    SetFeedback(label + " is already active.");
                    break;
                case UasModuleResult.Reset:
                    SetFeedback("Incorrect module dependency. Review the Machinery Manual.", true);
                    Audio.CherzoAudioManager.Instance?.PlayModuleFaultReset();
                    break;
                case UasModuleResult.Activated:
                    SetFeedback(label + " active.");
                    Audio.CherzoAudioManager.Instance?.PlayModuleActivate();
                    break;
                case UasModuleResult.Stabilized:
                    Audio.CherzoAudioManager.Instance?.PlayAccessResult(true);
                    if (machineryPanel != null && Cutscenes != null && progression.LabSlide != null)
                    {
                        Close();
                        var slide = progression.LabSlide;
                        if (!Cutscenes.Play(GameplayShot.Machinery, interaction, machineryPanel, slide.OpenDoor, slide))
                            slide.OpenDoor();
                        return;
                    }
                    SetFeedback("Pressure stable. Laboratory interlock released.");
                    break;
            }

            RefreshModal(false);
            if (feedbackIsWarning) uiBuilder?.ShowFeedbackPunch(true);
        }

        private void HandleResetModules()
        {
            progression.ResetModules();
            SetFeedback("Module sequence cleared.");
            Audio.CherzoAudioManager.Instance?.PlayModuleFaultReset();
            RefreshModal(false);
        }

        private void HandleToggleNotebookFromSynth(bool show)
        {
            showingNotebook = show;
            RefreshModal(false);
        }

        private void HandleToggleSample(UasQuestItem item)
        {
            if (selectedSamples.Remove(item))
            {
                SetFeedback(string.Empty);
                RefreshModal(false);
                return;
            }

            if (selectedSamples.Count == 3)
            {
                SetFeedback("Remove a material first.", true);
                RefreshModal(false);
                uiBuilder?.ShowFeedbackPunch(true);
                return;
            }

            selectedSamples.Add(item);
            SetFeedback(string.Empty);
            RefreshModal(false);
        }

        private void HandleClearSamples()
        {
            selectedSamples.Clear();
            SetFeedback(string.Empty);
            RefreshModal(false);
        }

        private void HandleExecuteSynthesis()
        {
            UasSynthesisResult result = progression.Synthesize(selectedSamples);
            if (result == UasSynthesisResult.Crafted)
            {
                selectedSamples.Clear();
                SetFeedback("Synthesis complete. Collect the antidote.");
                Audio.CherzoAudioManager.Instance?.PlaySynthComplete();
            }
            else
            {
                SetFeedback(
                    result == UasSynthesisResult.NotebookRequired
                        ? "Read the Research Notebook first."
                        : "Material compatibility mismatch. Review the Research Notebook.",
                    true);
                Audio.CherzoAudioManager.Instance?.PlayUiError();
            }

            RefreshModal(false);
            uiBuilder?.ShowFeedbackPunch(feedbackIsWarning);
        }

        private void TriggerRestart()
        {
            isTransitioningScene = true;
            Time.timeScale = 1f;
            progression.RestartRun();
        }

        private void TriggerMainMenu()
        {
            isTransitioningScene = true;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            progression.ReturnToMainMenu();
        }

        private void SetFeedback(string message, bool warning = false)
        {
            feedback = message ?? string.Empty;
            feedbackIsWarning = warning;
        }

        private void CheckContradictionSubtitle()
        {
            if (shownContradictionSubtitle || progression == null) return;
            const UasEvidence contradictionPair = UasEvidence.Dashboard | UasEvidence.Gauge;
            if ((progression.Evidence & contradictionPair) == contradictionPair)
            {
                shownContradictionSubtitle = true;
                cachedHud?.ShowSubtitle(
                    "RAKA",
                    "The dashboard says everything is normal, but the pressure gauge says otherwise.",
                    7.0f);
            }
        }

        private void SyncQ1ProgressTracker()
        {
            if (progression == null) return;
            if (progression.Phase != lastTrackedPhase || progression.Evidence != lastTrackedEvidence)
            {
                lastTrackedPhase = progression.Phase;
                lastTrackedEvidence = progression.Evidence;
                q1StallTimer = 0f;
                shownHint45 = false;
                shownHint90 = false;
                cachedHud?.HideHint();
            }
        }

        private void UpdateQ1ProgressiveHints()
        {
            if (progression == null || cachedHud == null) return;

            bool inQ1 = progression.Phase == UasPhase.Evidence || progression.Phase == UasPhase.Diagnostics;
            if (!inQ1)
            {
                if (shownHint45 || shownHint90 || q1StallTimer > 0f)
                {
                    q1StallTimer = 0f;
                    shownHint45 = false;
                    shownHint90 = false;
                    cachedHud.HideHint();
                }
                return;
            }

            if (progression.Phase != lastTrackedPhase || progression.Evidence != lastTrackedEvidence)
            {
                SyncQ1ProgressTracker();
                return;
            }

            if (isOpen || InventoryIsOpen || Time.timeScale <= 0f) return;

            q1StallTimer += Time.deltaTime;
            if (!shownHint45 && q1StallTimer >= 45f)
            {
                shownHint45 = true;
                cachedHud.ShowHint("[!] VERIFICATION HINT", GetQ1Hint(isSecondTier: false));
            }
            else if (!shownHint90 && q1StallTimer >= 90f)
            {
                shownHint90 = true;
                cachedHud.ShowHint("[!] FIELD GUIDANCE", GetQ1Hint(isSecondTier: true));
            }
        }

        private string GetQ1Hint(bool isSecondTier)
        {
            if (progression.Phase == UasPhase.Diagnostics)
            {
                return isSecondTier
                    ? "Open the HYDRA Terminal, select the Diagnostics tab, and click Run Diagnostics."
                    : "Backup restored. Reopen the HYDRA Terminal to run system diagnostics.";
            }

            UasEvidence ev = progression.Evidence;
            if ((ev & (UasEvidence.Dashboard | UasEvidence.Logs)) != (UasEvidence.Dashboard | UasEvidence.Logs))
            {
                return isSecondTier
                    ? "Open the HYDRA Terminal and inspect both the Dashboard and System Logs tabs."
                    : "Check the HYDRA Recovery Terminal tabs to inspect cached telemetry and event logs.";
            }

            if ((ev & (UasEvidence.Gauge | UasEvidence.RecoveryManual)) != (UasEvidence.Gauge | UasEvidence.RecoveryManual))
            {
                return isSecondTier
                    ? "Inspect both the wall-mounted Physical Pressure Gauge and the printed IT Recovery Manual."
                    : "Do not trust cached telemetry alone. Inspect the physical Pressure Gauge and IT Recovery Manual.";
            }

            return isSecondTier
                ? "A compliant backup satisfies ALL three manual rules: Verified integrity, Current hardware, and Passed physical validation."
                : "Review all four records in Backup Manager against the IT Recovery Manual acceptance rules.";
        }
    }
}
