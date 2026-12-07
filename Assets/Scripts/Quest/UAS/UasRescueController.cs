using UnityEngine;

namespace GameDevelopmentProject.Quest.Uas
{
    internal enum UasRescueStage
    {
        Inactive,
        Idle,
        Chase,
        Recovery,
        TimedOut,
        Rescued
    }

    internal enum UasRescueOverlay
    {
        None,
        Pause,
        Retry,
        Resolving,
        Ending
    }

    [DisallowMultipleComponent]
    public sealed class UasRescueController : MonoBehaviour
    {
        [SerializeField] private UasProgression progression;
        [SerializeField] private UasRecoveryPanel panel;
        [SerializeField] private UasLarasInteraction laras;
        [SerializeField] private Transform retryPoint;
        [SerializeField] private GameObject observationGate;
        [SerializeField] private AudioSource alarmSource;
        [SerializeField] private AudioSource cueSource;
        [SerializeField] private AudioClip recoveryCue;
        [SerializeField] private AudioClip successCue;
        [SerializeField, Min(1f)] private float timeLimit = 120f;
        [SerializeField, Min(0.1f)] private float idleDuration = 1.5f;
        [SerializeField, Min(0.1f)] private float chaseDuration = 5f;
        [SerializeField, Min(0.1f)] private float recoveryDuration = 3f;

        private PlayerInputScript player;
        private InteractionController interaction;
        private float checkpointStamina;
        private float stageTime;
        private float remainingTime;
        private float resolveTime;
        private UasRescueStage stage;

        internal UasRescueStage Stage => stage;
        internal bool IsEncounterActive => stage is UasRescueStage.Idle or UasRescueStage.Chase or UasRescueStage.Recovery;
        internal float TimeRemaining => remainingTime;
        internal bool DeliveryReady => stage == UasRescueStage.Recovery && progression.Phase == UasPhase.RescueEncounter &&
            !panel.IsOpen && !panel.InventoryIsOpen && progression.HasItem(UasQuestItem.Antidote) &&
            progression.HasItem(UasQuestItem.DeliveryDevice);
        internal string Status => stage switch
        {
            UasRescueStage.Idle => "Laras is moving. Give her space.",
            UasRescueStage.Chase => "Keep moving. Wait for a recovery window.",
            UasRescueStage.Recovery => $"Rescue window available  /  {Mathf.CeilToInt(stageTime)}s. Aim at Laras and press E.",
            _ => string.Empty
        };

        private void Awake()
        {
            if (progression != null && panel != null && laras != null && retryPoint != null && observationGate != null) return;
            Debug.LogError("UAS rescue requires progression, panel, Laras, the retry point and the observation gate.", this);
            enabled = false;
        }

        internal bool TryStart(PlayerInputScript candidate)
        {
            if (!isActiveAndEnabled || candidate == null || progression.Phase != UasPhase.RescueReturn) return false;
            InteractionController source = candidate.GetComponent<InteractionController>();
            if (source == null || candidate.GetComponent<PickUpController>() == null || !progression.BeginRescue()) return false;

            player = candidate;
            interaction = source;
            checkpointStamina = candidate.stamina;
            observationGate.SetActive(false);
            ResetEncounter();
            return true;
        }

        private void Update()
        {
            UpdateAlarm();
            if (stage == UasRescueStage.Rescued && progression.Phase == UasPhase.Ending)
            {
                resolveTime -= Time.unscaledDeltaTime;
                if (resolveTime <= 0f && panel.OpenRescueOverlay(UasRescueOverlay.Ending, interaction))
                    progression.CompleteMission();
                return;
            }

            if (!IsEncounterActive || panel.IsOpen || panel.InventoryIsOpen) return;
            float deltaTime = Time.deltaTime;
            remainingTime = Mathf.Max(0f, remainingTime - deltaTime);
            if (remainingTime <= 0f)
            {
                if (panel.OpenRescueOverlay(UasRescueOverlay.Retry, interaction)) stage = UasRescueStage.TimedOut;
                return;
            }

            stageTime -= deltaTime;
            if (stageTime > 0f) return;
            if (stage == UasRescueStage.Chase)
            {
                SetStage(UasRescueStage.Recovery, recoveryDuration);
                if (cueSource != null && recoveryCue != null) cueSource.PlayOneShot(recoveryCue);
            }
            else
            {
                SetStage(UasRescueStage.Chase, chaseDuration);
            }
        }

        private void FixedUpdate()
        {
            if (player != null && stage == UasRescueStage.Chase && !panel.IsOpen && !panel.InventoryIsOpen)
                laras.Pursue(player, Time.fixedDeltaTime);
        }

        internal void TryPause()
        {
            if (IsEncounterActive && !panel.InventoryIsOpen) panel.OpenRescueOverlay(UasRescueOverlay.Pause, interaction);
        }

        internal void Retry()
        {
            if (stage != UasRescueStage.TimedOut || player == null) return;
            player.RestoreRescueCheckpoint(retryPoint.position, retryPoint.rotation.eulerAngles.y, checkpointStamina);
            ResetEncounter();
            panel.CloseRescueOverlay();
        }

        internal bool TryDeliver(InteractionController source)
        {
            if (source != interaction || !DeliveryReady || !laras.IsTargetedBy(source)) return false;
            if (!panel.OpenRescueOverlay(UasRescueOverlay.Resolving, interaction)) return false;
            if (!progression.DeliverAntidote())
            {
                panel.CloseRescueOverlay();
                return false;
            }

            SetStage(UasRescueStage.Rescued, 0f);
            if (alarmSource != null) alarmSource.Stop();
            if (cueSource != null && successCue != null) cueSource.PlayOneShot(successCue);
            resolveTime = 1.3f;
            return true;
        }

        private void ResetEncounter()
        {
            laras.ResetPose();
            remainingTime = timeLimit;
            SetStage(UasRescueStage.Idle, idleDuration);
        }

        private void SetStage(UasRescueStage next, float duration)
        {
            stage = next;
            stageTime = duration;
            laras.SetPose(next);
        }

        private void UpdateAlarm()
        {
            if (alarmSource == null || alarmSource.clip == null ||
                progression.Phase < UasPhase.Evidence || progression.Phase >= UasPhase.Ending) return;

            alarmSource.volume = progression.FacilityStabilized ? 0.10f : 0.20f;
            if (!alarmSource.isPlaying) alarmSource.Play();
        }
    }
}
