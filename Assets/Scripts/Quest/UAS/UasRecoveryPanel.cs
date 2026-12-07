using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameDevelopmentProject.Quest.Uas
{
    [DisallowMultipleComponent]
    public sealed class UasRecoveryPanel : MonoBehaviour
    {
        private enum TerminalPage { Dashboard, Logs, BackupManager, Diagnostics }

        [SerializeField] private UasProgression progression;
        [SerializeField] private InventoryUI inventory;
        [SerializeField] private UasRescueController rescue;

        private static readonly Color Background = new Color(0.044f, 0.082f, 0.095f);
        private static readonly Color Surface = new Color(0.072f, 0.139f, 0.16f);
        private static readonly Color Accent = new Color(0.47f, 0.92f, 0.88f);
        private static readonly Color Foreground = new Color(0.91f, 0.96f, 0.96f);
        private static readonly Color Muted = new Color(0.65f, 0.75f, 0.77f);
        private static readonly Color Warning = new Color(1f, 0.70f, 0.36f);

        private bool isOpen;
        private UasStation station;
        private TerminalPage terminalPage;
        private UasBackupId? selectedBackup;
        private readonly List<UasQuestItem> selectedSamples = new List<UasQuestItem>(3);
        private bool showingNotebook;
        private UasRescueOverlay rescueOverlay;
        private string feedback;
        private bool feedbackIsWarning;
        private System.Action pendingAction;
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
        private GUIStyle titleStyle;
        private GUIStyle headingStyle;
        private GUIStyle bodyStyle;
        private GUIStyle subtleStyle;
        private GUIStyle feedbackStyle;
        private GUIStyle buttonStyle;

        internal int ActiveModules => progression != null ? progression.ActiveModules : 0;
        internal bool IsOpen => isOpen;
        internal bool InventoryIsOpen => inventory != null && inventory.IsInventoryOpen;

        private void Awake()
        {
            if (progression != null && inventory != null && rescue != null) return;
            Debug.LogError("UAS panel requires progression, rescue and inventory UI references.", this);
            enabled = false;
        }

        internal bool CanOpen(UasStation requestedStation)
        {
            if (!isActiveAndEnabled || isOpen || progression == null || !progression.isActiveAndEnabled) return false;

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

            station = requestedStation;
            showingNotebook = false;
            switch (station)
            {
                case UasStation.Terminal:
                    SelectTerminalPage(progression.Phase == UasPhase.Diagnostics ? TerminalPage.Diagnostics : TerminalPage.Dashboard);
                    break;
                case UasStation.RecoveryManual: progression.Inspect(UasEvidence.RecoveryManual); break;
                case UasStation.Gauge: progression.Inspect(UasEvidence.Gauge); break;
                case UasStation.MachineryManual: progression.InspectMachineryManual(); break;
                case UasStation.Report: progression.InspectReport(); break;
                case UasStation.ResearchNotebook: progression.InspectNotebook(); break;
            }
        }

        internal bool OpenRescueOverlay(UasRescueOverlay overlay, InteractionController source)
        {
            if (rescueOverlay == UasRescueOverlay.None)
            {
                if (isOpen || !CaptureInput(source)) return false;
                previousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }
            rescueOverlay = overlay;
            return true;
        }

        internal void CloseRescueOverlay() => Close();

        private bool CaptureInput(InteractionController source)
        {
            if (source == null) return false;

            PlayerInputScript playerSource = source.GetComponentInParent<PlayerInputScript>();
            PickUpController pickupSource = source.GetComponentInParent<PickUpController>();
            if (playerSource == null || pickupSource == null)
            {
                Debug.LogWarning("UAS station could not locate the interacting player's input components.", source);
                return false;
            }

            interaction = source;
            player = playerSource;
            pickup = pickupSource;
            interactionWasEnabled = interaction.enabled;
            playerWasEnabled = player.enabled;
            pickupWasEnabled = pickup.enabled;
            inventoryWasEnabled = inventory.enabled;
            previousCursorLock = Cursor.lockState;
            previousCursorVisibility = Cursor.visible;
            isOpen = true;
            feedback = string.Empty;

            interaction.ClearInteractionText();
            interaction.enabled = false;
            player.enabled = false;
            pickup.enabled = false;
            inventory.enabled = false;
            if (player.TryGetComponent(out Rigidbody body))
            {
                Vector3 velocity = body.linearVelocity;
                body.linearVelocity = new Vector3(0f, velocity.y, 0f);
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return true;
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (!isOpen) rescue.TryPause();
                else if (CanDismiss) Close();
                return;
            }
            if (!isOpen) return;

            System.Action action = pendingAction;
            pendingAction = null;
            action?.Invoke();
        }

        private void OnDisable() => Close();

        private void Close()
        {
            if (!isOpen) return;
            isOpen = false;
            pendingAction = null;
            if (rescueOverlay != UasRescueOverlay.None)
            {
                Time.timeScale = previousTimeScale;
                rescueOverlay = UasRescueOverlay.None;
            }

            if (inventory != null) inventory.enabled = inventoryWasEnabled;
            if (player != null) player.enabled = playerWasEnabled;
            if (pickup != null) pickup.enabled = pickupWasEnabled;
            if (interaction != null)
            {
                interaction.SuppressInteraction();
                interaction.enabled = interactionWasEnabled;
            }

            Cursor.lockState = previousCursorLock;
            Cursor.visible = previousCursorVisibility;
        }

        private bool CanDismiss => rescueOverlay == UasRescueOverlay.None || rescueOverlay == UasRescueOverlay.Pause;

        private void SelectTerminalPage(TerminalPage page)
        {
            terminalPage = page;
            feedback = string.Empty;
            if (page == TerminalPage.Dashboard) progression.Inspect(UasEvidence.Dashboard);
            if (page == TerminalPage.Logs) progression.Inspect(UasEvidence.Logs);
        }

        private void OnGUI()
        {
            EnsureStyles();
            if (!isOpen)
            {
                if (rescue != null && rescue.IsEncounterActive) DrawRescueHud();
                return;
            }

            int previousDepth = GUI.depth;
            GUI.depth = -20;
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.015f, 0.032f, 0.038f, 0.80f));
            const float width = 820f;
            const float height = 558f;
            float scale = Mathf.Min(1.35f, Mathf.Min((Screen.width - 32f) / width, (Screen.height - 32f) / height));
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - width * scale) / 2f,
                (Screen.height - height * scale) / 2f, 0f), Quaternion.identity, new Vector3(scale, scale, 1f));

            Fill(new Rect(0, 0, width, height), Background);
            Fill(new Rect(0, 0, width, 3), Accent);
            Fill(new Rect(0, 3, width, 82), Surface);
            string location = rescueOverlay != UasRescueOverlay.None ? "RESCUE OPERATION" :
                station is UasStation.ResearchNotebook or UasStation.Synthesizer ? "LABORATORY TESTING" : "CONTROL ROOM";
            GUI.Label(new Rect(28, 15, 640, 26), "CHERZO  /  " + location, subtleStyle);
            GUI.Label(new Rect(28, 37, 640, 37), rescueOverlay == UasRescueOverlay.None ? StationTitle() : RescueTitle(), titleStyle);
            bool closeRequested = CanDismiss && GUI.Button(new Rect(width - 151, 25, 123, 40), "Close  [Esc]", buttonStyle);

            GUILayout.BeginArea(new Rect(28, 104, width - 56, 384));
            if (rescueOverlay == UasRescueOverlay.None) DrawStation();
            else DrawRescueOverlay();
            GUILayout.EndArea();

            Fill(new Rect(0, 494, width, 64), Surface);
            feedbackStyle.normal.textColor = feedbackIsWarning ? Warning : Accent;
            GUI.Label(new Rect(28, 503, width - 56, 42), feedback ?? string.Empty, feedbackStyle);
            GUI.matrix = previousMatrix;
            GUI.depth = previousDepth;

            if (closeRequested) Close();
        }

        private string StationTitle() => station switch
        {
            UasStation.Terminal => "HYDRA Recovery Terminal",
            UasStation.RecoveryManual => "IT Recovery Manual",
            UasStation.Gauge => "Physical Pressure Gauge",
            UasStation.MachineryManual => "Machinery Manual",
            UasStation.MachineryPanel => "Machinery Control Panel",
            UasStation.Report => "Emergency Research Report",
            UasStation.ResearchNotebook => "Research Notebook",
            UasStation.Synthesizer => "Laboratory Synthesizer",
            _ => string.Empty
        };

        private void DrawStation()
        {
            switch (station)
            {
                case UasStation.Terminal: DrawTerminal(); break;
                case UasStation.RecoveryManual:
                    Section("Backup acceptance criteria", "Integrity must be VERIFIED. The hardware profile must be CURRENT. Physical validation must have PASSED.",
                        "A newer release or a passed simulation can still be unsuitable. Compare the dashboard with the physical gauge; check logs for the last successful sync.");
                    break;
                case UasStation.Gauge:
                    Section("Actual pressure  /  " + progression.Pressure, "This local instrument reads directly from the facility. It does not depend on the dashboard sync.",
                        progression.Pressure == "CRITICAL" ? "The controller can be online while facility pressure remains unsafe." : "Recheck the reading as machinery modules come online.");
                    break;
                case UasStation.MachineryManual:
                    Section("Module dependencies", "M-01 can start on its own.\nM-02 requires M-01 active.\nM-03 requires M-02 active.",
                        "A dependency fault clears the current sequence. The laboratory interlock releases when all three modules are active.");
                    break;
                case UasStation.MachineryPanel: DrawMachineryPanel(); break;
                case UasStation.Report:
                    Section("Dr. Laras  /  BR-7 exposure", "Counteragent: Chelator-X\nLocation: Laboratory Testing\nStatus: Not synthesized",
                        "Use the research notebook in Laboratory Testing to prepare Laras's counteragent.");
                    break;
                case UasStation.ResearchNotebook: DrawNotebook(); break;
                case UasStation.Synthesizer: DrawSynthesizer(); break;
            }
        }

        private void DrawTerminal()
        {
            GUILayout.BeginHorizontal();
            DrawTab(TerminalPage.Dashboard, "Dashboard");
            DrawTab(TerminalPage.Logs, "System Logs");
            DrawTab(TerminalPage.BackupManager, "Backup Manager");
            DrawTab(TerminalPage.Diagnostics, "Diagnostics");
            GUILayout.EndHorizontal();
            GUILayout.Space(18f);

            switch (terminalPage)
            {
                case TerminalPage.Dashboard:
                    bool recovered = (int)progression.Phase >= (int)UasPhase.Machinery;
                    Section(recovered ? "LIVE PRESSURE  /  " + progression.Pressure : "DASHBOARD  /  NORMAL (CACHED)",
                        recovered ? "Controller responsive. Sensor sync restored." : "Last sync failed. The displayed status comes from a cached reading.",
                        recovered ? "Use the physical gauge to confirm the facility reading." : "Compare this status with the physical pressure gauge in the Control Room.");
                    break;
                case TerminalPage.Logs:
                    Section("System event log", "22:40    v1.8 operational\n22:50    v1.9 testing incomplete\n23:00    v2.0 deployed\n23:01    Controller failure\n23:02    Sensor sync failed");
                    break;
                case TerminalPage.BackupManager: DrawBackups(); break;
                case TerminalPage.Diagnostics: DrawDiagnostics(); break;
            }
        }

        private void DrawTab(TerminalPage page, string label)
        {
            Color previousColor = GUI.backgroundColor;
            if (terminalPage == page) GUI.backgroundColor = Accent;
            if (GUILayout.Button(label, buttonStyle, GUILayout.Height(39)) && terminalPage != page)
            {
                pendingAction = () => SelectTerminalPage(page);
            }
            GUI.backgroundColor = previousColor;
        }

        private void DrawBackups()
        {
            GUILayout.Label("Choose a recovery record", headingStyle);
            foreach (UasBackupRecord backup in UasRunState.Backups)
            {
                bool selected = selectedBackup == backup.Id;
                string hardware = backup.CurrentHardware ? "Current" : "Legacy";
                string record = $"{(selected ? "Selected" : "Select")} {backup.Version}    /    Verified    /    {hardware} hardware    /    {backup.ValidationLabel}";
                if (GUILayout.Button(record, buttonStyle, GUILayout.Height(33)))
                {
                    selectedBackup = backup.Id;
                    feedback = string.Empty;
                }
            }

            GUILayout.Space(9f);
            bool hasEvidence = progression.Evidence == UasEvidence.All;
            if (!hasEvidence) GUILayout.Label("Still to inspect: " + MissingEvidence(), subtleStyle);

            bool previousEnabled = GUI.enabled;
            GUI.enabled = progression.Phase == UasPhase.Evidence && hasEvidence && selectedBackup.HasValue;
            if (GUILayout.Button("Execute recovery", buttonStyle, GUILayout.Height(38)) && selectedBackup.HasValue)
            {
                UasBackupId backup = selectedBackup.Value;
                pendingAction = () => ExecuteBackup(backup);
            }
            GUI.enabled = previousEnabled;
        }

        private void ExecuteBackup(UasBackupId backup)
        {
            switch (progression.ExecuteBackup(backup))
            {
                case UasBackupResult.Accepted:
                    SelectTerminalPage(TerminalPage.Diagnostics);
                    SetFeedback("Recovery completed. Run diagnostics to verify the result.");
                    break;
                case UasBackupResult.IncompatibleHardware:
                    SetFeedback("Hardware profile incompatible. Select a different record.", true);
                    break;
                case UasBackupResult.MissingPhysicalValidation:
                    SetFeedback("Physical validation incomplete. Select a different record.", true);
                    break;
            }
        }

        private string MissingEvidence()
        {
            var missing = new System.Collections.Generic.List<string>(4);
            UasEvidence evidence = progression.Evidence;
            if ((evidence & UasEvidence.Dashboard) == 0) missing.Add("Dashboard");
            if ((evidence & UasEvidence.Logs) == 0) missing.Add("System Logs");
            if ((evidence & UasEvidence.RecoveryManual) == 0) missing.Add("Recovery Manual");
            if ((evidence & UasEvidence.Gauge) == 0) missing.Add("Pressure Gauge");
            return string.Join(", ", missing);
        }

        private void DrawDiagnostics()
        {
            if ((int)progression.Phase >= (int)UasPhase.Machinery)
            {
                string labStatus = progression.FacilityStabilized ? "RELEASED" : "LOCKED";
                Section("Diagnostics verified", $"Controller responsive\nSensor sync restored\nPhysical pressure: {progression.Pressure}\nLaboratory interlock: {labStatus}");
                return;
            }

            bool canRun = progression.Phase == UasPhase.Diagnostics;
            Section(canRun ? "Ready to verify" : "Diagnostics unavailable", canRun
                ? "Verify the controller, sensor sync, facility pressure, and laboratory interlock."
                : "Restore a validated backup before running diagnostics.");
            bool previousEnabled = GUI.enabled;
            GUI.enabled = canRun;
            if (GUILayout.Button("Run diagnostics", buttonStyle, GUILayout.Height(38)))
            {
                pendingAction = () =>
                {
                    if (progression.RunDiagnostics()) SetFeedback("Controller recovered. Read the Machinery Manual to stabilize pressure.");
                };
            }
            GUI.enabled = previousEnabled;
        }

        private void DrawMachineryPanel()
        {
            bool completed = progression.FacilityStabilized;
            Section(completed ? "Facility stabilized" : "Module status", $"{progression.ActiveModules}/3 active  /  Pressure: {progression.Pressure}",
                completed ? "Laboratory interlock released." : progression.MachineryManualRead
                    ? "Activate the modules according to their dependencies."
                    : "Read the Machinery Manual to enable the controls.");

            bool previousEnabled = GUI.enabled;
            GUI.enabled = !completed && progression.MachineryManualRead;
            GUILayout.BeginHorizontal();
            DrawModule(UasModule.M02, "M-02");
            DrawModule(UasModule.M03, "M-03");
            DrawModule(UasModule.M01, "M-01");
            GUILayout.EndHorizontal();
            GUILayout.Space(10f);
            GUI.enabled &= progression.ActiveModules > 0 && progression.Phase == UasPhase.Machinery;
            if (GUILayout.Button("Reset modules", buttonStyle, GUILayout.Height(38)))
            {
                progression.ResetModules();
                SetFeedback("Module sequence cleared.");
            }
            GUI.enabled = previousEnabled;
        }

        private void DrawModule(UasModule module, string label)
        {
            bool active = (int)module <= progression.ActiveModules;
            if (!GUILayout.Button($"{label}   /   {(active ? "ACTIVE" : "STANDBY")}", buttonStyle, GUILayout.Height(52))) return;

            switch (progression.ActivateModule(module))
            {
                case UasModuleResult.Duplicate: SetFeedback(label + " is already active."); break;
                case UasModuleResult.Reset: SetFeedback("Incorrect module dependency. Review the Machinery Manual.", true); break;
                case UasModuleResult.Activated: SetFeedback(label + " active."); break;
                case UasModuleResult.Stabilized: SetFeedback("Pressure stable. Laboratory interlock released."); break;
            }
        }

        private void Section(string heading, string body, string detail = null)
        {
            GUILayout.Label(heading, headingStyle);
            GUILayout.Space(10f);
            GUILayout.Label(body, bodyStyle);
            GUILayout.Space(14f);
            if (!string.IsNullOrEmpty(detail)) GUILayout.Label(detail, subtleStyle);
            GUILayout.Space(12f);
        }

        private void SetFeedback(string message, bool warning = false)
        {
            feedback = message;
            feedbackIsWarning = warning;
        }

        private void DrawNotebook()
        {
            Section("Formula CX-ACE  /  BR-7 counteragent",
                "CX-A   Base component\nCX-C   Neutralization component\nCX-E   Stabilizer",
                "Select these three research samples in any order. Retrieve the separate Delivery Device from the lab cabinet.");
        }

        private void DrawSynthesizer()
        {
            if (showingNotebook)
            {
                DrawNotebook();
                if (GUILayout.Button("Back to synthesizer", buttonStyle, GUILayout.Height(38))) pendingAction = () => showingNotebook = false;
                return;
            }

            if (progression.AntidoteCrafted)
            {
                Section("Synthesis complete", progression.HasItem(UasQuestItem.Antidote) ? "Chelator-X has been collected. Return to Laras when the Delivery Device is ready." :
                    "Collect Chelator-X from the output tray. The Delivery Device is stored separately.");
                return;
            }

            GUILayout.Label("Chelator-X  /  Select three unique samples", headingStyle);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < 3; i++)
                GUILayout.Label(i < selectedSamples.Count ? UasQuestItems.Label(selectedSamples[i]) : "Empty slot", subtleStyle, GUILayout.Height(32));
            GUILayout.EndHorizontal();

            for (int row = 0; row < 2; row++)
            {
                GUILayout.BeginHorizontal();
                for (int column = 0; column < 3; column++)
                {
                    UasQuestItem item = UasQuestItems.Samples[row * 3 + column];
                    bool hasItem = progression.HasItem(item);
                    bool wasEnabled = GUI.enabled;
                    GUI.enabled = hasItem && progression.NotebookRead;
                    string status = selectedSamples.Contains(item) ? " / Selected" : hasItem ? "" : " / Missing";
                    if (GUILayout.Button(UasQuestItems.Label(item) + status, buttonStyle, GUILayout.Height(38)))
                        pendingAction = () => ToggleSample(item);
                    GUI.enabled = wasEnabled;
                }
                GUILayout.EndHorizontal();
            }

            if (!progression.NotebookRead) GUILayout.Label("Read the Research Notebook at the lab station to unlock synthesis.", subtleStyle);
            GUILayout.Space(15f);
            GUILayout.BeginHorizontal();
            bool previousEnabled = GUI.enabled;
            GUI.enabled = progression.NotebookRead;
            if (GUILayout.Button("View notebook", buttonStyle, GUILayout.Height(40))) pendingAction = () => showingNotebook = true;
            GUI.enabled = selectedSamples.Count > 0;
            if (GUILayout.Button("Clear materials", buttonStyle, GUILayout.Height(40))) pendingAction = selectedSamples.Clear;
            GUI.enabled = progression.NotebookRead && selectedSamples.Count == 3;
            if (GUILayout.Button("Synthesize antidote", buttonStyle, GUILayout.Height(40))) pendingAction = ExecuteSynthesis;
            GUI.enabled = previousEnabled;
            GUILayout.EndHorizontal();
        }

        private void ToggleSample(UasQuestItem item)
        {
            if (selectedSamples.Remove(item)) return;
            if (selectedSamples.Count == 3)
            {
                SetFeedback("Remove a material first.", true);
                return;
            }
            selectedSamples.Add(item);
            SetFeedback(string.Empty);
        }

        private void ExecuteSynthesis()
        {
            UasSynthesisResult result = progression.Synthesize(selectedSamples);
            if (result == UasSynthesisResult.Crafted)
            {
                selectedSamples.Clear();
                SetFeedback("Synthesis complete. Collect the antidote.");
                return;
            }
            SetFeedback(result == UasSynthesisResult.NotebookRequired ? "Read the Research Notebook first." :
                "Material compatibility mismatch. Review the Research Notebook.", true);
        }

        private string RescueTitle() => rescueOverlay switch
        {
            UasRescueOverlay.Pause => "Rescue paused",
            UasRescueOverlay.Retry => "Rescue window expired",
            UasRescueOverlay.Resolving => "Antidote delivered",
            UasRescueOverlay.Ending => "Mission complete",
            _ => string.Empty
        };

        private void DrawRescueOverlay()
        {
            switch (rescueOverlay)
            {
                case UasRescueOverlay.Pause:
                    Section("Operation paused", "The rescue timer is paused. Resume when you are ready.");
                    if (GUILayout.Button("Resume rescue", buttonStyle, GUILayout.Height(44))) pendingAction = Close;
                    break;
                case UasRescueOverlay.Retry:
                    Section("Laras still needs help", "Retry from the Control Room entrance with Chelator-X and the Delivery Device.");
                    if (GUILayout.Button("Retry rescue", buttonStyle, GUILayout.Height(44))) pendingAction = rescue.Retry;
                    break;
                case UasRescueOverlay.Resolving:
                    Section("Counteragent accepted", "Stand by for Laras's status.");
                    return;
                case UasRescueOverlay.Ending:
                    Section("Facility stabilized  /  Laras rescued", "Technology is a tool. Verification is a responsibility.");
                    if (GUILayout.Button("Restart operation", buttonStyle, GUILayout.Height(44))) pendingAction = progression.RestartRun;
                    break;
            }
            if (GUILayout.Button("Main menu", buttonStyle, GUILayout.Height(44))) pendingAction = progression.ReturnToMainMenu;
        }

        private void DrawRescueHud()
        {
            float width = Mathf.Min(550f, Screen.width - 28f);
            Rect bar = new Rect((Screen.width - width) / 2f, Screen.height - 93f, width, 72f);
            Fill(bar, Background);
            GUI.Label(new Rect(bar.x + 16f, bar.y + 6f, width - 32f, 27f),
                $"RESCUE  /  {Mathf.CeilToInt(rescue.TimeRemaining)}s   ·   [Esc] Pause", subtleStyle);
            GUI.Label(new Rect(bar.x + 16f, bar.y + 31f, width - 32f, 34f), rescue.Status, bodyStyle);
        }

        private void EnsureStyles()
        {
            if (titleStyle != null) return;

            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, normal = { textColor = Foreground } };
            headingStyle = new GUIStyle(GUI.skin.label) { fontSize = 23, fontStyle = FontStyle.Bold, wordWrap = true, normal = { textColor = Accent } };
            bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, wordWrap = true, normal = { textColor = Foreground } };
            subtleStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true, normal = { textColor = Muted } };
            feedbackStyle = new GUIStyle(subtleStyle) { alignment = TextAnchor.MiddleLeft };
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 17, wordWrap = true };
        }

        private static void Fill(Rect rect, Color color)
        {
            Color previousColor = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previousColor;
        }
    }
}
