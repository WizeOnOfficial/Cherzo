using UnityEngine;

namespace GameDevelopmentProject.Audio
{
    /// <summary>
    /// Centralized audio bank for CHERZO.
    /// Replace any BGM or SFX clip directly in the Inspector (or swap files on disk) without touching code.
    /// </summary>
    [CreateAssetMenu(fileName = "CherzoAudioBank", menuName = "Cherzo/Audio Bank")]
    public sealed class CherzoAudioBank : ScriptableObject
    {
        [Header("BGM Tracks")]
        public AudioClip mainMenuBgm;
        public AudioClip explorationBgm;
        public AudioClip rescueChaseBgm;

        [Header("Ambient & Spatial Loops")]
        public AudioClip creakingAmbient;
        public AudioClip gasLeakAmbient;
        public AudioClip pumpAmbient;
        public AudioClip emergencyAlert;
        public AudioClip larasFootstep;

        [Header("UI SFX")]
        public AudioClip uiHover;
        public AudioClip uiClick;
        public AudioClip uiError;
        public AudioClip subtitleBlip;
        public AudioClip inventoryOpen;
        public AudioClip objectiveUpdated;

        [Header("World & Movement SFX")]
        public AudioClip footstepWalk;
        public AudioClip footstepRun;
        public AudioClip doorSlideOpen;
        public AudioClip doorSlideClose;
        public AudioClip accessGranted;
        public AudioClip accessDenied;
        public AudioClip pickupItem;
        public AudioClip electricalSpark;
        public AudioClip breakerRepair;
        public AudioClip terminalExecute;

        [Header("UAS Quest SFX")]
        public AudioClip moduleActivate;
        public AudioClip moduleFaultReset;
        public AudioClip synthComplete;

        [Header("Mix Levels")]
        [Range(0f, 1f)] public float bgmVolume = 0.28f;
        [Range(0f, 1f)] public float ambientLayerVolume = 0.28f;
        [Range(0f, 1f)] public float sfxVolume = 0.78f;
        [Range(0f, 1f)] public float uiVolume = 0.60f;
        [Range(0f, 1f)] public float footstepVolume = 0.68f;

        public static CherzoAudioBank Load()
        {
            return Resources.Load<CherzoAudioBank>("Audio/CherzoAudioBank");
        }
    }
}
