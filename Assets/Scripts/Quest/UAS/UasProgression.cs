using GameDevelopmentProject.Animation;
using GameDevelopmentProject.Environment;
using GameDevelopmentProject.UI;
using System.Collections.Generic;
using UnityEngine;

namespace GameDevelopmentProject.Quest.Uas
{
    [DisallowMultipleComponent]
    public sealed class UasProgression : MonoBehaviour
    {
        [SerializeField] private GameplayEventHub eventHub;
        [SerializeField] private GameplayHUDController hud;
        [SerializeField] private SlidingDoorController controlRoomDoor;
        [SerializeField] private ManualDoorInteraction labDoor;
        [SerializeField] private UasQuestPickup antidotePickup;

        private readonly UasRunState state = new UasRunState();
        private bool controlRoomAuthorized;

        public bool WaitingForControlRoomEntry => state.Phase == UasPhase.AwaitEntry;
        internal UasPhase Phase => state.Phase;
        internal UasEvidence Evidence => state.Evidence;
        internal bool MachineryManualRead => state.MachineryManualRead;
        internal int ActiveModules => state.ActiveModules;
        internal bool FacilityStabilized => ActiveModules == 3;
        internal string CurrentObjective => hud != null ? hud.CurrentObjective : string.Empty;
        internal bool NotebookRead => state.NotebookRead;
        internal bool AntidoteCrafted => state.AntidoteCrafted;
        internal string Pressure => FacilityStabilized ? "STABLE" : ActiveModules > 0 ? "FALLING" : "CRITICAL";

        private void Awake()
        {
            if (eventHub == null || hud == null || controlRoomDoor == null || labDoor == null || antidotePickup == null)
            {
                Debug.LogError("UAS progression requires the event hub, HUD, both doors and the antidote pickup.", this);
                enabled = false;
                return;
            }

            labDoor.SetLocked(true, "[E] Safety interlock active");
            antidotePickup.gameObject.SetActive(false);
            ApplyDepthTestedWorldTextMaterials();
        }

        private static void ApplyDepthTestedWorldTextMaterials()
        {
            Material templateMat = Resources.Load<Material>("WorldText3D");
            Shader shader = templateMat != null ? templateMat.shader : Shader.Find("Cherzo/WorldText3D");
            if (shader == null || !shader.isSupported) return;

            var materialsByTexture = new Dictionary<Texture, Material>();
            TextMesh[] textMeshes = FindObjectsByType<TextMesh>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (TextMesh textMesh in textMeshes)
            {
                if (textMesh == null || !textMesh.TryGetComponent(out MeshRenderer renderer)) continue;

                Material existing = renderer.sharedMaterial;
                if (existing != null && existing.shader != null && existing.shader.name != "GUI/Text Shader") continue;

                Texture fontTexture = textMesh.font != null && textMesh.font.material != null
                    ? textMesh.font.material.mainTexture
                    : existing != null ? existing.mainTexture : null;
                if (fontTexture == null) continue;

                if (!materialsByTexture.TryGetValue(fontTexture, out Material depthMat))
                {
                    depthMat = new Material(shader)
                    {
                        mainTexture = fontTexture,
                        color = Color.white
                    };
                    materialsByTexture.Add(fontTexture, depthMat);
                }

                renderer.sharedMaterial = depthMat;
            }
        }

        private void OnEnable()
        {
            eventHub.AccessResolved += OnAccessResolved;
            eventHub.AreaEntered += OnAreaEntered;
            controlRoomDoor.Opened += OnControlRoomDoorOpened;
            if (controlRoomAuthorized && controlRoomDoor.IsOpen) OnControlRoomDoorOpened();
        }

        private void OnDisable()
        {
            if (eventHub != null)
            {
                eventHub.AccessResolved -= OnAccessResolved;
                eventHub.AreaEntered -= OnAreaEntered;
            }

            if (controlRoomDoor != null) controlRoomDoor.Opened -= OnControlRoomDoorOpened;
        }

        private void OnAccessResolved(AccessEvent access)
        {
            if (Phase != UasPhase.Uts || access.AccessPointId != QuestGameplayIds.ControlRoom ||
                access.Result != GameplayInteractionResult.Success) return;

            controlRoomAuthorized = true;
            hud.SetCountdownPaused(true);
            if (controlRoomDoor.IsOpen) OnControlRoomDoorOpened();
        }

        private void OnControlRoomDoorOpened()
        {
            if (Phase != UasPhase.Uts || !controlRoomAuthorized || !hud.TryCompleteUtsCountdown()) return;

            state.CompleteUts();
            UpdateObjective();
        }

        private void OnAreaEntered(AreaEnteredEvent area)
        {
            if (area.AreaId == QuestGameplayIds.ControlRoom && state.EnterControlRoom()) UpdateObjective();
        }

        internal void Inspect(UasEvidence source)
        {
            if (state.Inspect(source)) UpdateObjective();
        }

        internal UasBackupResult ExecuteBackup(UasBackupId backup)
        {
            UasBackupResult result = state.ExecuteBackup(backup);
            if (result == UasBackupResult.Accepted) UpdateObjective();
            return result;
        }

        internal bool RunDiagnostics()
        {
            if (!state.RunDiagnostics()) return false;
            UpdateObjective();
            return true;
        }

        internal void InspectMachineryManual()
        {
            if (state.InspectMachineryManual()) UpdateObjective();
        }

        internal UasModuleResult ActivateModule(UasModule module)
        {
            UasModuleResult result = state.ActivateModule(module);
            if (result == UasModuleResult.Stabilized)
            {
                labDoor.SetLocked(false);
                UpdateObjective();
            }
            return result;
        }

        internal void ResetModules() => state.ResetModules();

        internal void InspectReport()
        {
            if (state.ReadEmergencyReport()) UpdateObjective();
        }

        internal void InspectNotebook()
        {
            if (state.ReadNotebook()) UpdateObjective();
        }

        internal bool HasItem(UasQuestItem item) => state.HasItem(item);
        internal bool CanCollect(UasQuestItem item) => state.CanCollect(item);

        internal bool TryCollect(UasQuestItem item)
        {
            if (!state.Collect(item)) return false;
            UpdateObjective();
            return true;
        }

        internal UasSynthesisResult Synthesize(IReadOnlyList<UasQuestItem> selected)
        {
            UasSynthesisResult result = state.Synthesize(selected);
            if (result == UasSynthesisResult.Crafted)
            {
                antidotePickup.gameObject.SetActive(true);
                UpdateObjective();
            }
            return result;
        }

        internal bool BeginRescue()
        {
            if (!state.BeginRescue()) return false;
            UpdateObjective();
            return true;
        }

        internal bool DeliverAntidote()
        {
            if (!state.DeliverAntidote()) return false;
            UpdateObjective();
            return true;
        }

        internal bool CompleteMission()
        {
            if (!state.CompleteMission()) return false;
            UpdateObjective();
            return true;
        }

        internal void RestartRun() => hud.RestartGame();
        internal void ReturnToMainMenu() => hud.ReturnToMainMenu();

        private void UpdateObjective()
        {
            string phaseTag;
            Color phaseAccent;
            switch (Phase)
            {
                case UasPhase.AwaitEntry:
                    phaseTag = "PHASE 02 // CONTROL ROOM";
                    phaseAccent = CherzoUiTheme.Tungsten;
                    break;
                case UasPhase.Evidence:
                    phaseTag = "QUEST 1 // DATA VERIFICATION";
                    phaseAccent = CherzoUiTheme.Tungsten;
                    break;
                case UasPhase.Diagnostics:
                    phaseTag = "QUEST 1 // DIAGNOSTICS";
                    phaseAccent = CherzoUiTheme.Tungsten;
                    break;
                case UasPhase.Machinery:
                    phaseTag = "QUEST 2 // STABILIZATION";
                    phaseAccent = CherzoUiTheme.Tungsten;
                    break;
                case UasPhase.Report:
                    phaseTag = "QUEST 2 // EMERGENCY REPORT";
                    phaseAccent = CherzoUiTheme.LabCyan;
                    break;
                case UasPhase.Craft:
                    phaseTag = "QUEST 3 // LAB SYNTHESIS";
                    phaseAccent = CherzoUiTheme.LabCyan;
                    break;
                case UasPhase.RescueReturn:
                    phaseTag = "QUEST 4 // EXTRACTION";
                    phaseAccent = CherzoUiTheme.Crimson;
                    break;
                case UasPhase.RescueEncounter:
                    phaseTag = "QUEST 4 // RESCUE ENCOUNTER";
                    phaseAccent = CherzoUiTheme.Crimson;
                    break;
                case UasPhase.Ending:
                case UasPhase.Completed:
                    phaseTag = "MISSION COMPLETE";
                    phaseAccent = CherzoUiTheme.Verified;
                    break;
                default:
                    phaseTag = "ACTIVE OBJECTIVE";
                    phaseAccent = CherzoUiTheme.Tungsten;
                    break;
            }
            hud.SetPhaseTag(phaseTag, phaseAccent);

            string objective = Phase switch
            {
                UasPhase.AwaitEntry => "Enter the Control Room.",
                UasPhase.Evidence when (Evidence & UasEvidence.Dashboard) == 0 => "Investigate the system failure at the HYDRA terminal.",
                UasPhase.Evidence when (Evidence & UasEvidence.Gauge) == 0 => "Compare the dashboard with the physical pressure gauge.",
                UasPhase.Evidence when (Evidence & (UasEvidence.Logs | UasEvidence.RecoveryManual)) !=
                    (UasEvidence.Logs | UasEvidence.RecoveryManual) => "Read the system logs and Recovery Manual.",
                UasPhase.Evidence => "Select a backup verified on the current hardware.",
                UasPhase.Diagnostics => "Run diagnostics to verify the restored controller.",
                UasPhase.Machinery when !MachineryManualRead => "Stabilize the facility. Read the Machinery Manual.",
                UasPhase.Machinery => "Activate the modules in the order described in the manual.",
                UasPhase.Report => "Facility stabilized. Inspect the Emergency Research Report.",
                UasPhase.Craft when !NotebookRead => "Go to Laboratory Testing and read the Research Notebook.",
                UasPhase.Craft when !AntidoteCrafted && state.CollectedSamples < 3 => "Collect research samples and use the laboratory synthesizer.",
                UasPhase.Craft when !AntidoteCrafted => "Use the notebook to select three compatible samples in the synthesizer.",
                UasPhase.Craft when !HasItem(UasQuestItem.Antidote) => "Synthesis complete. Collect Chelator-X from the output tray.",
                UasPhase.Craft => "Find and take the Delivery Device at the lab cabinet.",
                UasPhase.RescueReturn => "Return to Laras in the Control Room with the antidote and Delivery Device.",
                UasPhase.RescueEncounter => "Stay clear of Laras, then approach when the rescue window opens.",
                UasPhase.Ending or UasPhase.Completed => "Mission completed.",
                _ => string.Empty
            };
            hud.SetObjective(objective);
        }
    }
}
