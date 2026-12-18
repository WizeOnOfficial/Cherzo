using GameDevelopmentProject.Cutscene;
using GameDevelopmentProject.Audio;
using GameDevelopmentProject.UI;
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
        Rescued,
        Defeated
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
        private PickUpController equipment;
        private InteractionController interaction;
        internal const int HitLimit = 3;
        private const float WindupDuration = 0.5f;
        private const float StrikeInterval = 2.25f;
        private float windup;
        private float cooldown;
        private float impactTime;
        internal int HitsTaken { get; private set; }
        private float checkpointStamina;
        private float stageTime;
        private float remainingTime;
        private float resolveTime;
        private bool introducingLaras;
        internal bool IntroducingLaras => introducingLaras;
        private UasRescueStage stage;

        internal UasRescueStage Stage => stage;
        internal bool IsEncounterActive => stage is UasRescueStage.Idle or UasRescueStage.Chase or UasRescueStage.Recovery;
        internal float TimeRemaining => remainingTime;
        private bool DeviceEquipped => equipment != null && equipment.IsHoldingItem(UasQuestItems.DeviceId);
        internal bool DeliveryReady => stage == UasRescueStage.Recovery && stageTime > 0f && remainingTime > 0f &&
            progression.Phase == UasPhase.RescueEncounter && DeviceEquipped && !panel.IsPlayingCutscene &&
            !panel.IsOpen && !panel.InventoryIsOpen && progression.HasItem(UasQuestItem.Antidote) &&
            progression.HasItem(UasQuestItem.DeliveryDevice) && laras.IsTargetedBy(interaction);
        internal string Status => stage switch
        {
            UasRescueStage.Idle when !DeviceEquipped => "Open your backpack (Tab) and equip the Delivery Device.",
            UasRescueStage.Idle => "Laras is moving. Give her space.",
            UasRescueStage.Chase when windup > 0f => "Laras is striking. Move away!",
            UasRescueStage.Chase when impactTime > 0f => "Hit by Laras! Back away and keep moving.",
            UasRescueStage.Chase => "Keep moving. Wait for a recovery window.",
            UasRescueStage.Recovery when !DeviceEquipped => "Equip the Delivery Device from your backpack (Tab).",
            UasRescueStage.Recovery => $"Recovery  /  {Mathf.CeilToInt(stageTime)}s. Move close and aim at Laras.",
            _ => string.Empty
        };

        private void Awake()
        {
            if (progression != null && panel != null && laras != null && retryPoint != null && observationGate != null)
            {
                if (alarmSource != null)
                {
                    AudioClip teamAlert = CherzoAudioBank.Load()?.emergencyAlert;
                    if (teamAlert != null) alarmSource.clip = teamAlert;
                }
                return;
            }
            Debug.LogError("UAS rescue requires progression, panel, Laras, the retry point and the observation gate.", this);
            enabled = false;
        }

        internal bool TryStart(PlayerInputScript candidate)
        {
            if (!isActiveAndEnabled || candidate == null || progression.Phase != UasPhase.RescueReturn ||
                panel.IsOpen || panel.InventoryIsOpen || panel.IsPlayingCutscene) return false;
            InteractionController source = candidate.GetComponent<InteractionController>();
            if (source == null || !candidate.TryGetComponent(out PickUpController heldItems) || !progression.BeginRescue()) return false;

            ResetStrikes();
            player = candidate;
            interaction = source;
            equipment = heldItems;
            checkpointStamina = candidate.stamina;
            observationGate.SetActive(false);
            laras.ResetPose();
            if (panel.Cutscenes == null || !panel.Cutscenes.Play(GameplayShot.Encounter, interaction, laras.transform, FacePlayer))
                ResetEncounter();
            else
                introducingLaras = true;
            return true;
        }

        private void FacePlayer()
        {
            if (laras == null || player == null) return;
            Vector3 direction = Vector3.ProjectOnPlane(player.transform.position - laras.transform.position, Vector3.up);
            if (direction.sqrMagnitude > 0.001f) laras.transform.rotation = Quaternion.LookRotation(direction);
            AudioClip warning = CherzoAudioBank.Load()?.larasFootstep;
            if (cueSource != null && warning != null)
            {
                cueSource.clip = warning;
                cueSource.Play();
                cueSource.SetScheduledEndTime(AudioSettings.dspTime + 0.9);
            }
        }

        private void Update()
        {
            if (stage == UasRescueStage.Defeated) return;
            if (GameplayHUDController.Instance != null && GameplayHUDController.Instance.IsGameOver)
            {
                StopEncounter();
                return;
            }
            UpdateAlarm();
            if (panel.IsPlayingCutscene) return;
            if (introducingLaras)
            {
                introducingLaras = false;
                remainingTime = timeLimit;
                SetStage(UasRescueStage.Idle, idleDuration);
                return;
            }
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
                if (panel.OpenRescueOverlay(UasRescueOverlay.Retry, interaction))
                    SetStage(UasRescueStage.TimedOut, 0f);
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
            if (stage != UasRescueStage.Chase || player == null || panel.IsPlayingCutscene ||
                panel.IsOpen || panel.InventoryIsOpen || remainingTime <= 0f || stageTime <= 0f) return;
            var hud = GameplayHUDController.Instance;
            if (hud == null || hud.IsGameOver) return;

            float dt = Time.fixedDeltaTime;
            cooldown = Mathf.Max(0f, cooldown - dt);
            impactTime = Mathf.Max(0f, impactTime - dt);
            if (windup > 0f)
            {
                windup = Mathf.Max(0f, windup - dt);
                laras.StrikeProgress = 1f - windup / WindupDuration;
                if (windup > 0f) return;

                // Resolve only once, after giving the player time to dodge or break line of sight.
                cooldown = StrikeInterval;
                if (!laras.CanStrike(player)) return;
                HitsTaken++;
                impactTime = 0.8f;
                if (HitsTaken >= HitLimit)
                {
                    StopEncounter();
                    hud.LoseToLaras();
                }
                return;
            }

            if (cooldown > StrikeInterval - 0.35f) return;
            laras.StrikeProgress = 0f;
            laras.Pursue(player, dt);
            if (cooldown <= 0f && stageTime > WindupDuration && remainingTime > WindupDuration &&
                laras.CanStrike(player)) windup = WindupDuration;
        }

        private void StopEncounter()
        {
            SetStage(UasRescueStage.Defeated, 0f);
            if (alarmSource != null) alarmSource.Stop();
            if (cueSource != null) cueSource.Stop();
        }

        private void ResetStrikes()
        {
            HitsTaken = 0;
            cooldown = 0f;
            impactTime = 0f;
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
            if (source == null || source != interaction || !DeliveryReady) return false;
            if (!panel.OpenRescueOverlay(UasRescueOverlay.Resolving, interaction)) return false;
            if (!progression.DeliverAntidote())
            {
                panel.CloseRescueOverlay();
                return false;
            }

            stage = UasRescueStage.Rescued;
            if (alarmSource != null) alarmSource.Stop();
            resolveTime = 1.3f;
            if (panel.Cutscenes == null || !panel.Cutscenes.Play(GameplayShot.Rescue, source, laras.transform,
                PlayRescueCue, device: progression.DeliveryDevice))
                PlayRescueCue();
            return true;
        }

        private void PlayRescueCue()
        {
            if (laras != null) laras.SetPose(UasRescueStage.Rescued);
            if (cueSource != null && successCue != null) cueSource.PlayOneShot(successCue);
        }

        private void ResetEncounter()
        {
            ResetStrikes();
            laras.ResetPose();
            remainingTime = timeLimit;
            SetStage(UasRescueStage.Idle, idleDuration);
        }

        private void SetStage(UasRescueStage next, float duration)
        {
            windup = cooldown = impactTime = 0f;
            laras.StrikeProgress = 0f;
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
