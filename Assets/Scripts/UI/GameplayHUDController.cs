using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using GameDevelopmentProject.Audio;
using GameDevelopmentProject.Quest;
using GameDevelopmentProject.Quest.Uas;
using GameDevelopmentProject.VFX;

namespace GameDevelopmentProject.UI
{
    [DisallowMultipleComponent]
    public class GameplayHUDController : MonoBehaviour
    {
        public static GameplayHUDController Instance { get; private set; }

        [Header("Event Hub Reference")]
        [SerializeField] private GameplayEventHub eventHub;

        [Header("Countdown Timer (20 Minutes)")]
        [SerializeField] private float timeRemainingSeconds = 1200f; // 20 minutes
        [SerializeField] private TextMeshProUGUI timerText;

        [Header("Objective Banner (Atmospheric / Non-explicit)")]
        [SerializeField] private TextMeshProUGUI objectiveText;

        [Header("Win Screen")]
        [SerializeField] private GameObject winScreenPanel;
        [SerializeField] private TextMeshProUGUI winTimeRemainingText;
        [SerializeField] private Button winRestartButton;
        [SerializeField] private Button winMainMenuButton;

        [Header("Lose Screen (Time Expired)")]
        [SerializeField] private GameObject loseScreenPanel;
        [SerializeField] private Button loseRestartButton;
        [SerializeField] private Button loseMainMenuButton;

        private bool isGameOver;
        private bool isUtsObjectivesHandedOff;
        private bool isMissionCountdownComplete;
        private bool isCountdownPaused;
        private bool hasInitializedObjective;
        private bool hasPlayedFirstBanner;
        public bool IsGameOver => isGameOver;
        internal string FacilityTime => timerValueLabel != null ? timerValueLabel.text : string.Empty;
        public void SetCountdownPaused(bool paused) => isCountdownPaused = paused;
        public string CurrentObjective => currentObjective;
        private string currentObjective = "Search the lobby for security clearance credentials.";
        private string currentPhaseTag = "OBJECTIVE";
        private Color currentPhaseAccent = CherzoUiTheme.Tungsten;
        private bool hasKeycard;
        private bool hasOpenedLobbyDoor;
        private bool hasFuse;
        private bool hasRepairedBreaker;
        private bool hasConnectedServer;
        private bool hasElevatedRole;
        private bool hasOpenedControlDoor;

        // Procedural Hybrid A+C HUD references
        private PlayerInputScript cachedPlayerInput;
        private UasRecoveryPanel cachedRecoveryPanel;
        private VirtualTerminalUI cachedTerminal;
        private InventoryUI cachedInventory;
        private Canvas hudCanvas;
        private CanvasGroup hudVisibility;
        private Canvas hudModalCanvas;
        private RectTransform pauseButtonRoot;
        private TextMeshProUGUI flashlightLabel;
        private bool? lastFlashlightState;

        private RectTransform objectiveBannerRoot;
        private CanvasGroup objectiveBannerGroup;
        private Image objectiveAccentBar;
        private Image objectivePing;
        private const float PingDuration = 0.85f;
        private float pingElapsed = PingDuration;
        private TextMeshProUGUI objectiveTagLabel;
        private TextMeshProUGUI objectiveBodyLabel;

        private RectTransform timerPillRoot;
        private Image timerBorderTop;
        private TextMeshProUGUI timerStatusLabel;
        private TextMeshProUGUI timerValueLabel;
        private bool enteredCriticalTimer;

        private RectTransform staminaRoot;
        private CanvasGroup staminaCanvasGroup;
        private RectTransform staminaFillRect;
        private Image staminaFillImage;
        private TextMeshProUGUI staminaStatusLabel;
        private bool staminaVisible;

        private RectTransform subtitleRoot;
        private CanvasGroup subtitleCanvasGroup;
        private TextMeshProUGUI subtitleSpeakerLabel;
        private TextMeshProUGUI subtitleBodyLabel;
        private Coroutine subtitleRoutine;
        private bool isSubtitleActive;

        private RectTransform hintRoot;
        private CanvasGroup hintCanvasGroup;
        private TextMeshProUGUI hintTitleLabel;
        private TextMeshProUGUI hintBodyLabel;
        private bool isHintVisible;

        private RectTransform modalCardRoot;
        private CanvasGroup modalCanvasGroup;
        private TextMeshProUGUI modalBadgeLabel;
        private TextMeshProUGUI modalTitleLabel;
        private TextMeshProUGUI modalSubtitleLabel;
        private TextMeshProUGUI modalMetaLabel;
        private Button modalPrimaryButton;
        private TextMeshProUGUI modalPrimaryLabel;
        private Button modalSecondaryButton;
        private Image modalAccentBorderTop;

        private static readonly Vector2 ObjectiveBannerPos = new Vector2(36f, -26f);
        private static readonly Vector2 HintBannerPos = new Vector2(-40f, 44f);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            Time.timeScale = 1f;

            if (eventHub == null)
            {
                eventHub = FindFirstObjectByType<GameplayEventHub>();
            }
            cachedPlayerInput = FindFirstObjectByType<PlayerInputScript>();
            cachedRecoveryPanel = FindFirstObjectByType<UasRecoveryPanel>();
            cachedTerminal = FindFirstObjectByType<VirtualTerminalUI>();
            cachedInventory = FindFirstObjectByType<InventoryUI>();
            BackpackGrid.Attach(cachedInventory);

            SetupButtons();
            BuildProceduralHud();
            if (GetComponent<CherzoVfxController>() == null)
            {
                gameObject.AddComponent<CherzoVfxController>();
            }
        }

        private void Start()
        {
            if (timerText != null) timerText.gameObject.SetActive(false);
            if (objectiveText != null) objectiveText.gameObject.SetActive(false);
            if (winScreenPanel != null) winScreenPanel.SetActive(false);
            if (loseScreenPanel != null) loseScreenPanel.SetActive(false);

            UpdateTimerDisplay();
            SetObjective("Search the lobby for security clearance credentials.");
        }

        private void Update()
        {
            UpdateStaminaHud();
            UpdatePauseButtonVisibility();
            if (hudVisibility != null)
                hudVisibility.alpha = cachedInventory != null && cachedInventory.IsInventoryOpen ? 0f : 1f;
            UpdateFlashlightStatus();
            UpdateObjectivePing();

            if (isSubtitleActive &&
                Keyboard.current != null &&
                Keyboard.current.fKey.wasPressedThisFrame &&
                Cursor.lockState == CursorLockMode.Locked)
            {
                HideSubtitle();
            }

            if (isGameOver || isMissionCountdownComplete || isCountdownPaused ||
                (cachedRecoveryPanel != null && cachedRecoveryPanel.IsPlayingCutscene))
            {
                return;
            }

            timeRemainingSeconds -= Time.deltaTime;
            if (timeRemainingSeconds <= 0f)
            {
                timeRemainingSeconds = 0f;
                UpdateTimerDisplay();
                TriggerLoseCondition();
            }
            else
            {
                UpdateTimerDisplay();
            }
        }

        private void UpdateTimerDisplay()
        {
            int minutes = Mathf.FloorToInt(timeRemainingSeconds / 60f);
            int seconds = Mathf.FloorToInt(timeRemainingSeconds % 60f);
            string formatted = string.Format("{0:00}:{1:00}", minutes, seconds);

            if (timerValueLabel != null)
            {
                timerValueLabel.text = formatted;
                bool isCritical = timeRemainingSeconds < 180f;
                timerValueLabel.color = isCritical ? CherzoUiTheme.Crimson : CherzoUiTheme.PrimaryText;

                if (timerStatusLabel != null)
                {
                    timerStatusLabel.text = isCritical ? "[!] CRITICAL WINDOW" : "FACILITY TIMER";
                    timerStatusLabel.color = isCritical ? CherzoUiTheme.Crimson : CherzoUiTheme.MutedText;
                }

                if (timerBorderTop != null)
                {
                    timerBorderTop.color = isCritical ? CherzoUiTheme.Crimson : CherzoUiTheme.Tungsten;
                }

                if (isCritical && !enteredCriticalTimer)
                {
                    enteredCriticalTimer = true;
                    CherzoUiITween.AnimatePunch(timerPillRoot.gameObject, 0.08f, 0.30f);
                }
            }
        }

        public void SetPhaseTag(string phaseTag, Color accentColor)
        {
            currentPhaseTag = "OBJECTIVE";
            currentPhaseAccent = accentColor;

            if (objectiveTagLabel != null)
            {
                objectiveTagLabel.text = currentPhaseTag;
                objectiveTagLabel.color = currentPhaseAccent;
            }

            if (objectiveAccentBar != null)
            {
                objectiveAccentBar.color = currentPhaseAccent;
            }
        }

        public void SetObjective(string message)
        {
            string next = message ?? string.Empty;
            bool changed = !string.Equals(currentObjective, next, System.StringComparison.Ordinal);
            bool shouldNotify = hasInitializedObjective && changed && !string.IsNullOrWhiteSpace(next);

            currentObjective = next;
            hasInitializedObjective = true;

            if (objectiveBodyLabel != null)
            {
                objectiveBodyLabel.text = currentObjective;
            }

            if (!hasPlayedFirstBanner && objectiveBannerRoot != null && objectiveBannerGroup != null)
            {
                hasPlayedFirstBanner = true;
                iTween.Stop(objectiveBannerRoot.gameObject);
                objectiveBannerRoot.anchoredPosition = ObjectiveBannerPos;
                objectiveBannerRoot.localScale = Vector3.one;
                CherzoUiITween.AnimateSlideIn(objectiveBannerRoot.gameObject, objectiveBannerGroup, new Vector2(-18f, 0f), 0.28f);
            }

            if (shouldNotify) pingElapsed = 0f;
            else if (changed) pingElapsed = PingDuration;
        }

        private void UpdateObjectivePing()
        {
            if (objectivePing == null) return;
            // Coalesce changes behind modals and show only the latest objective on return.
            bool hidden = isGameOver || !hudCanvas.isActiveAndEnabled ||
                (cachedRecoveryPanel != null && (cachedRecoveryPanel.IsPlayingCutscene || cachedRecoveryPanel.IsOpen)) ||
                (cachedTerminal != null && cachedTerminal.IsOpen) ||
                (cachedInventory != null && cachedInventory.IsInventoryOpen);
            if (hidden || pingElapsed >= PingDuration)
            {
                if (objectivePing.enabled)
                {
                    objectivePing.enabled = false;
                    objectiveAccentBar.rectTransform.sizeDelta = new Vector2(3f, 0f);
                }
                return;
            }

            pingElapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float rise = Mathf.SmoothStep(0f, 1f, pingElapsed / 0.14f);
            float fade = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.14f, PingDuration, pingElapsed));
            float pulse = rise * fade;
            Color tint = currentPhaseAccent;
            tint.a = 0.19f * pulse;
            objectivePing.color = tint;
            objectivePing.enabled = true;
            objectiveAccentBar.rectTransform.sizeDelta = new Vector2(3f + 5f * pulse, 0f);
        }

        public void ShowSubtitle(string speaker, string line, float duration = 5.5f)
        {
            if (subtitleRoot == null || subtitleCanvasGroup == null || string.IsNullOrWhiteSpace(line))
            {
                return;
            }

            if (subtitleRoutine != null)
            {
                StopCoroutine(subtitleRoutine);
                subtitleRoutine = null;
            }

            if (subtitleSpeakerLabel != null)
            {
                subtitleSpeakerLabel.text = string.IsNullOrWhiteSpace(speaker) ? "RAKA" : speaker.Trim().ToUpperInvariant();
            }

            if (subtitleBodyLabel != null)
            {
                subtitleBodyLabel.text = line;
            }

            isSubtitleActive = true;
            subtitleRoot.gameObject.SetActive(true);
            iTween.Stop(subtitleRoot.gameObject);
            subtitleCanvasGroup.alpha = 0f;
            CherzoUiITween.AnimateFade(subtitleRoot.gameObject, 1f, 0.20f, "SubtitleFade");
            CherzoAudioManager.Instance?.PlaySubtitleBlip();
            subtitleRoutine = StartCoroutine(AutoHideSubtitle(Mathf.Max(2f, duration)));
        }

        public void HideSubtitle()
        {
            if (subtitleRoutine != null)
            {
                StopCoroutine(subtitleRoutine);
                subtitleRoutine = null;
            }

            isSubtitleActive = false;
            if (subtitleRoot == null || !subtitleRoot.gameObject.activeSelf) return;

            iTween.Stop(subtitleRoot.gameObject);
            CherzoUiITween.AnimatePanelClose(subtitleRoot.gameObject, subtitleCanvasGroup, () =>
            {
                if (subtitleRoot != null && !isSubtitleActive)
                {
                    subtitleRoot.gameObject.SetActive(false);
                }
            }, 0.16f);
        }

        public void ShowHint(string title, string body)
        {
            if (hintRoot == null || hintCanvasGroup == null || string.IsNullOrWhiteSpace(body))
            {
                return;
            }

            if (hintTitleLabel != null)
            {
                hintTitleLabel.text = string.IsNullOrWhiteSpace(title) ? "[!] FIELD HINT" : title.Trim().ToUpperInvariant();
            }

            if (hintBodyLabel != null)
            {
                hintBodyLabel.text = body;
            }

            if (!isHintVisible)
            {
                isHintVisible = true;
                hintRoot.gameObject.SetActive(true);
                iTween.Stop(hintRoot.gameObject);
                hintRoot.anchoredPosition = HintBannerPos;
                hintRoot.localScale = Vector3.one;
                CherzoUiITween.AnimateSlideIn(hintRoot.gameObject, hintCanvasGroup, new Vector2(20f, 0f), 0.28f);
            }
            else
            {
                CherzoUiITween.AnimatePunch(hintRoot.gameObject, 0.03f, 0.20f);
            }
        }

        public void HideHint()
        {
            if (!isHintVisible || hintRoot == null) return;
            isHintVisible = false;

            iTween.Stop(hintRoot.gameObject);
            CherzoUiITween.AnimatePanelClose(hintRoot.gameObject, hintCanvasGroup, () =>
            {
                if (hintRoot != null && !isHintVisible)
                {
                    hintRoot.gameObject.SetActive(false);
                }
            }, 0.16f);
        }

        private IEnumerator AutoHideSubtitle(float duration)
        {
            yield return new WaitForSecondsRealtime(duration);
            subtitleRoutine = null;
            HideSubtitle();
        }

        private void UpdateStaminaHud()
        {
            if (staminaRoot == null || staminaCanvasGroup == null) return;

            if (cachedPlayerInput == null)
            {
                cachedPlayerInput = FindFirstObjectByType<PlayerInputScript>();
                if (cachedPlayerInput == null) return;
            }

            float norm = cachedPlayerInput.StaminaNormalized;
            bool fatigued = cachedPlayerInput.IsFatigued;
            bool shouldShow = !isGameOver && (fatigued || norm < 0.99f);

            if (staminaFillRect != null)
            {
                staminaFillRect.anchorMax = new Vector2(Mathf.Clamp01(norm), 1f);
            }

            if (staminaFillImage != null)
            {
                staminaFillImage.color = fatigued ? CherzoUiTheme.Crimson : CherzoUiTheme.Tungsten;
            }

            if (staminaStatusLabel != null)
            {
                staminaStatusLabel.text = fatigued ? "[!] FATIGUED" : "STAMINA";
                staminaStatusLabel.color = fatigued ? CherzoUiTheme.Crimson : CherzoUiTheme.MutedText;
            }

            if (shouldShow != staminaVisible)
            {
                staminaVisible = shouldShow;
                CherzoUiITween.AnimateFade(staminaRoot.gameObject, shouldShow ? 1f : 0f, 0.20f, "StaminaFade");
            }
        }

        private void UpdateFlashlightStatus()
        {
            if (flashlightLabel == null || cachedPlayerInput == null) return;
            bool equipped = cachedPlayerInput.FlashlightEquipped;
            flashlightLabel.enabled = equipped;
            if (!equipped) return;
            bool isOn = cachedPlayerInput.FlashlightOn;
            if (lastFlashlightState == isOn) return;
            lastFlashlightState = isOn;
            flashlightLabel.text = isOn ? "[L]  FLASHLIGHT  ON" : "[L]  FLASHLIGHT  OFF";
            flashlightLabel.color = isOn ? CherzoUiTheme.Tungsten : CherzoUiTheme.MutedText;
        }

        private void UpdatePauseButtonVisibility()
        {
            if (pauseButtonRoot == null) return;

            bool showPauseBtn = !isGameOver &&
                                (cachedRecoveryPanel == null || !cachedRecoveryPanel.IsOpen) &&
                                (cachedTerminal == null || !cachedTerminal.IsOpen) &&
                                (cachedInventory == null || !cachedInventory.IsInventoryOpen);

            if (pauseButtonRoot.gameObject.activeSelf != showPauseBtn)
            {
                pauseButtonRoot.gameObject.SetActive(showPauseBtn);
            }
        }

        private void HandlePauseButtonClicked()
        {
            if (cachedRecoveryPanel == null)
            {
                cachedRecoveryPanel = FindFirstObjectByType<UasRecoveryPanel>();
            }
            cachedRecoveryPanel?.TogglePause();
        }

        private void BuildProceduralHud()
        {
            hudCanvas = CherzoUiTheme.CreateOverlayCanvas("CherzoGameplayHudCanvas", 10, interactive: true);
            hudVisibility = hudCanvas.gameObject.AddComponent<CanvasGroup>();
            Transform hudRoot = hudCanvas.transform;

            // Top-Right Pause Button (hybrid HUD control; interactive even when cursor unlocked)
            Button pauseBtn = CherzoUiTheme.CreateStyledButton(
                hudRoot,
                "PauseButton",
                "||  PAUSE  [P]",
                CherzoUiTheme.Recessed,
                CherzoUiTheme.Stroke,
                CherzoUiTheme.PrimaryText,
                HandlePauseButtonClicked,
                15f,
                CherzoUiTheme.RedactionBold,
                TextAlignmentOptions.Center,
                2f);
            pauseButtonRoot = pauseBtn.GetComponent<RectTransform>();
            pauseButtonRoot.anchorMin = new Vector2(1f, 1f);
            pauseButtonRoot.anchorMax = new Vector2(1f, 1f);
            pauseButtonRoot.pivot = new Vector2(1f, 1f);
            pauseButtonRoot.anchoredPosition = new Vector2(-36f, -24f);
            pauseButtonRoot.sizeDelta = new Vector2(190f, 48f);

            Image pauseAccent = CherzoUiTheme.CreateImage(pauseButtonRoot, "TopAccent", CherzoUiTheme.Tungsten);
            pauseAccent.rectTransform.anchorMin = new Vector2(0f, 1f);
            pauseAccent.rectTransform.anchorMax = new Vector2(1f, 1f);
            pauseAccent.rectTransform.pivot = new Vector2(0.5f, 1f);
            pauseAccent.rectTransform.sizeDelta = new Vector2(0f, 2f);

            flashlightLabel = CherzoUiTheme.CreateText(
                pauseButtonRoot, "FlashlightStatus", string.Empty, CherzoUiTheme.RedactionBold,
                15f, CherzoUiTheme.Tungsten, TextAlignmentOptions.Center, 1f);
            CherzoUiTheme.AnchorTopStretch(flashlightLabel.rectTransform, 54f, 24f, 0f, 0f);

            // 1. Top-Left Objective Banner
            objectiveBannerRoot = CherzoUiTheme.CreateRect(hudRoot, "ObjectiveBanner");
            objectiveBannerRoot.anchorMin = new Vector2(0f, 1f);
            objectiveBannerRoot.anchorMax = new Vector2(0f, 1f);
            objectiveBannerRoot.pivot = new Vector2(0f, 1f);
            objectiveBannerRoot.anchoredPosition = ObjectiveBannerPos;
            objectiveBannerRoot.sizeDelta = new Vector2(650f, 98f);
            objectiveBannerGroup = objectiveBannerRoot.gameObject.AddComponent<CanvasGroup>();

            Image bannerBg = CherzoUiTheme.CreateImage(objectiveBannerRoot, "BannerGradient", Color.white);
            CherzoUiTheme.StretchFull(bannerBg.rectTransform);
            bannerBg.sprite = CherzoUiTheme.GetHorizontalBannerSprite();
            bannerBg.type = Image.Type.Simple;

            objectivePing = CherzoUiTheme.CreateImage(objectiveBannerRoot, "ObjectivePing", Color.clear);
            CherzoUiTheme.StretchFull(objectivePing.rectTransform);
            objectivePing.enabled = false;

            objectiveAccentBar = CherzoUiTheme.CreateImage(objectiveBannerRoot, "AccentBar", currentPhaseAccent);
            objectiveAccentBar.rectTransform.anchorMin = new Vector2(0f, 0f);
            objectiveAccentBar.rectTransform.anchorMax = new Vector2(0f, 1f);
            objectiveAccentBar.rectTransform.pivot = new Vector2(0f, 0.5f);
            objectiveAccentBar.rectTransform.sizeDelta = new Vector2(3f, 0f);

            objectiveTagLabel = CherzoUiTheme.CreateText(
                objectiveBannerRoot,
                "ObjectiveTag",
                currentPhaseTag,
                CherzoUiTheme.RedactionBold,
                14f,
                currentPhaseAccent,
                TextAlignmentOptions.TopLeft,
                3f);
            CherzoUiTheme.AnchorTopStretch(objectiveTagLabel.rectTransform, 10f, 22f, 18f, 18f);

            objectiveBodyLabel = CherzoUiTheme.CreateText(
                objectiveBannerRoot,
                "ObjectiveBody",
                currentObjective,
                CherzoUiTheme.Sans,
                19f,
                CherzoUiTheme.PrimaryText,
                TextAlignmentOptions.TopLeft);
            objectiveBodyLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            objectiveBodyLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            objectiveBodyLabel.rectTransform.offsetMin = new Vector2(18f, 10f);
            objectiveBodyLabel.rectTransform.offsetMax = new Vector2(-24f, -36f);
            objectiveBodyLabel.textWrappingMode = TextWrappingModes.Normal;

            // 2. Top-Center Timer Pill
            timerPillRoot = CherzoUiTheme.CreateRect(hudRoot, "TimerPill");
            timerPillRoot.anchorMin = new Vector2(0.5f, 1f);
            timerPillRoot.anchorMax = new Vector2(0.5f, 1f);
            timerPillRoot.pivot = new Vector2(0.5f, 1f);
            timerPillRoot.anchoredPosition = new Vector2(0f, -24f);
            timerPillRoot.sizeDelta = new Vector2(252f, 68f);

            Image timerBg = CherzoUiTheme.CreateImage(timerPillRoot, "Bg", CherzoUiTheme.Recessed);
            CherzoUiTheme.StretchFull(timerBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(timerPillRoot, CherzoUiTheme.Stroke, 1f);

            timerBorderTop = CherzoUiTheme.CreateImage(timerPillRoot, "TopAccent", CherzoUiTheme.Tungsten);
            timerBorderTop.rectTransform.anchorMin = new Vector2(0f, 1f);
            timerBorderTop.rectTransform.anchorMax = new Vector2(1f, 1f);
            timerBorderTop.rectTransform.pivot = new Vector2(0.5f, 1f);
            timerBorderTop.rectTransform.sizeDelta = new Vector2(0f, 2f);

            timerStatusLabel = CherzoUiTheme.CreateText(
                timerPillRoot,
                "TimerStatus",
                "FACILITY TIMER",
                CherzoUiTheme.Redaction,
                12.5f,
                CherzoUiTheme.MutedText,
                TextAlignmentOptions.Center,
                2.5f);
            timerStatusLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            timerStatusLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            timerStatusLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            timerStatusLabel.rectTransform.anchoredPosition = new Vector2(0f, -6f);
            timerStatusLabel.rectTransform.sizeDelta = new Vector2(-12f, 18f);

            timerValueLabel = CherzoUiTheme.CreateText(
                timerPillRoot,
                "TimerValue",
                "20:00",
                CherzoUiTheme.RedactionBold,
                30f,
                CherzoUiTheme.PrimaryText,
                TextAlignmentOptions.Center,
                3f);
            timerValueLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            timerValueLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            timerValueLabel.rectTransform.offsetMin = new Vector2(8f, 4f);
            timerValueLabel.rectTransform.offsetMax = new Vector2(-8f, -22f);

            // 3. Bottom-Left Stamina Bar (fades out at 100%)
            staminaRoot = CherzoUiTheme.CreateRect(hudRoot, "StaminaBar");
            staminaRoot.anchorMin = new Vector2(0f, 0f);
            staminaRoot.anchorMax = new Vector2(0f, 0f);
            staminaRoot.pivot = new Vector2(0f, 0f);
            staminaRoot.anchoredPosition = new Vector2(36f, 34f);
            staminaRoot.sizeDelta = new Vector2(286f, 32f);
            staminaCanvasGroup = staminaRoot.gameObject.AddComponent<CanvasGroup>();
            staminaCanvasGroup.alpha = 0f;

            staminaStatusLabel = CherzoUiTheme.CreateText(
                staminaRoot,
                "StaminaLabel",
                "STAMINA",
                CherzoUiTheme.RedactionBold,
                13f,
                CherzoUiTheme.MutedText,
                TextAlignmentOptions.BottomLeft,
                2.5f);
            staminaStatusLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            staminaStatusLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            staminaStatusLabel.rectTransform.offsetMin = new Vector2(0f, 11f);
            staminaStatusLabel.rectTransform.offsetMax = Vector2.zero;

            Image staminaTrack = CherzoUiTheme.CreateImage(staminaRoot, "Track", CherzoUiTheme.Recessed);
            staminaTrack.rectTransform.anchorMin = new Vector2(0f, 0f);
            staminaTrack.rectTransform.anchorMax = new Vector2(1f, 0f);
            staminaTrack.rectTransform.pivot = new Vector2(0.5f, 0f);
            staminaTrack.rectTransform.sizeDelta = new Vector2(0f, 8f);
            CherzoUiTheme.CreateHairlineBorder(staminaTrack.rectTransform, CherzoUiTheme.Stroke, 1f);

            staminaFillImage = CherzoUiTheme.CreateImage(staminaTrack.rectTransform, "Fill", CherzoUiTheme.Tungsten);
            staminaFillRect = staminaFillImage.rectTransform;
            staminaFillRect.anchorMin = new Vector2(0f, 0f);
            staminaFillRect.anchorMax = new Vector2(1f, 1f);
            staminaFillRect.offsetMin = new Vector2(1f, 1f);
            staminaFillRect.offsetMax = new Vector2(-1f, -1f);

            // 4. Bottom-Center Raka Subtitle Strip (non-overlapping with bottom-right hints)
            subtitleRoot = CherzoUiTheme.CreateRect(hudRoot, "SubtitleStrip");
            subtitleRoot.anchorMin = new Vector2(0.5f, 0f);
            subtitleRoot.anchorMax = new Vector2(0.5f, 0f);
            subtitleRoot.pivot = new Vector2(0.5f, 0f);
            subtitleRoot.anchoredPosition = new Vector2(0f, 44f);
            subtitleRoot.sizeDelta = new Vector2(860f, 96f);
            subtitleCanvasGroup = subtitleRoot.gameObject.AddComponent<CanvasGroup>();
            subtitleCanvasGroup.alpha = 0f;

            Image subBg = CherzoUiTheme.CreateImage(subtitleRoot, "Bg", new Color(0.039f, 0.051f, 0.063f, 0.90f));
            CherzoUiTheme.StretchFull(subBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(subtitleRoot, CherzoUiTheme.Stroke, 1f);
            Image subLeftAccent = CherzoUiTheme.CreateImage(subtitleRoot, "Accent", CherzoUiTheme.Tungsten);
            subLeftAccent.rectTransform.anchorMin = new Vector2(0f, 0f);
            subLeftAccent.rectTransform.anchorMax = new Vector2(0f, 1f);
            subLeftAccent.rectTransform.pivot = new Vector2(0f, 0.5f);
            subLeftAccent.rectTransform.sizeDelta = new Vector2(3f, 0f);

            subtitleSpeakerLabel = CherzoUiTheme.CreateText(
                subtitleRoot,
                "Speaker",
                "RAKA",
                CherzoUiTheme.RedactionBold,
                14f,
                CherzoUiTheme.Tungsten,
                TextAlignmentOptions.TopLeft,
                3f);
            subtitleSpeakerLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            subtitleSpeakerLabel.rectTransform.anchorMax = new Vector2(0.6f, 1f);
            subtitleSpeakerLabel.rectTransform.pivot = new Vector2(0f, 1f);
            subtitleSpeakerLabel.rectTransform.anchoredPosition = new Vector2(18f, -10f);
            subtitleSpeakerLabel.rectTransform.sizeDelta = new Vector2(0f, 20f);

            TextMeshProUGUI skipHint = CherzoUiTheme.CreateText(
                subtitleRoot,
                "SkipHint",
                "[F] DISMISS",
                CherzoUiTheme.Redaction,
                12.5f,
                CherzoUiTheme.MutedText,
                TextAlignmentOptions.TopRight,
                2f);
            skipHint.rectTransform.anchorMin = new Vector2(0.6f, 1f);
            skipHint.rectTransform.anchorMax = new Vector2(1f, 1f);
            skipHint.rectTransform.pivot = new Vector2(1f, 1f);
            skipHint.rectTransform.anchoredPosition = new Vector2(-14f, -10f);
            skipHint.rectTransform.sizeDelta = new Vector2(0f, 20f);

            subtitleBodyLabel = CherzoUiTheme.CreateText(
                subtitleRoot,
                "Body",
                string.Empty,
                CherzoUiTheme.Sans,
                20f,
                CherzoUiTheme.PrimaryText,
                TextAlignmentOptions.TopLeft);
            subtitleBodyLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            subtitleBodyLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            subtitleBodyLabel.rectTransform.offsetMin = new Vector2(18f, 10f);
            subtitleBodyLabel.rectTransform.offsetMax = new Vector2(-18f, -34f);
            subtitleBodyLabel.textWrappingMode = TextWrappingModes.Normal;
            subtitleRoot.gameObject.SetActive(false);

            // 5. Bottom-Right Field Hint Toast (45s / 90s Q1 progression)
            hintRoot = CherzoUiTheme.CreateRect(hudRoot, "FieldHintToast");
            hintRoot.anchorMin = new Vector2(1f, 0f);
            hintRoot.anchorMax = new Vector2(1f, 0f);
            hintRoot.pivot = new Vector2(1f, 0f);
            hintRoot.anchoredPosition = HintBannerPos;
            hintRoot.sizeDelta = new Vector2(450f, 112f);
            hintCanvasGroup = hintRoot.gameObject.AddComponent<CanvasGroup>();
            hintCanvasGroup.alpha = 0f;

            Image hintBg = CherzoUiTheme.CreateImage(hintRoot, "Bg", CherzoUiTheme.Surface);
            CherzoUiTheme.StretchFull(hintBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(hintRoot, CherzoUiTheme.TungstenSoft, 1f);
            Image hintAccent = CherzoUiTheme.CreateImage(hintRoot, "Accent", CherzoUiTheme.Tungsten);
            hintAccent.rectTransform.anchorMin = new Vector2(0f, 0f);
            hintAccent.rectTransform.anchorMax = new Vector2(0f, 1f);
            hintAccent.rectTransform.pivot = new Vector2(0f, 0.5f);
            hintAccent.rectTransform.sizeDelta = new Vector2(3f, 0f);

            hintTitleLabel = CherzoUiTheme.CreateText(
                hintRoot,
                "HintTitle",
                "[!] FIELD HINT",
                CherzoUiTheme.RedactionBold,
                14f,
                CherzoUiTheme.Tungsten,
                TextAlignmentOptions.TopLeft,
                2.5f);
            CherzoUiTheme.AnchorTopStretch(hintTitleLabel.rectTransform, 10f, 20f, 16f, 14f);

            hintBodyLabel = CherzoUiTheme.CreateText(
                hintRoot,
                "HintBody",
                string.Empty,
                CherzoUiTheme.Sans,
                17.5f,
                CherzoUiTheme.PrimaryText,
                TextAlignmentOptions.TopLeft);
            hintBodyLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
            hintBodyLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            hintBodyLabel.rectTransform.offsetMin = new Vector2(16f, 10f);
            hintBodyLabel.rectTransform.offsetMax = new Vector2(-14f, -34f);
            hintBodyLabel.textWrappingMode = TextWrappingModes.Normal;
            hintRoot.gameObject.SetActive(false);

            // 6. Modal Canvas (Win / Lose)
            hudModalCanvas = CherzoUiTheme.CreateOverlayCanvas("CherzoGameplayHudModalCanvas", 70, interactive: true);
            Image scrim = CherzoUiTheme.CreateImage(hudModalCanvas.transform, "Scrim", CherzoUiTheme.Scrim, raycastTarget: true);
            CherzoUiTheme.StretchFull(scrim.rectTransform);

            modalCardRoot = CherzoUiTheme.CreateRect(hudModalCanvas.transform, "ModalCard");
            modalCardRoot.anchorMin = new Vector2(0.5f, 0.5f);
            modalCardRoot.anchorMax = new Vector2(0.5f, 0.5f);
            modalCardRoot.pivot = new Vector2(0.5f, 0.5f);
            modalCardRoot.sizeDelta = new Vector2(680f, 376f);
            modalCanvasGroup = modalCardRoot.gameObject.AddComponent<CanvasGroup>();

            Image cardBg = CherzoUiTheme.CreateImage(modalCardRoot, "CardBg", CherzoUiTheme.Surface, raycastTarget: true);
            CherzoUiTheme.StretchFull(cardBg.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(modalCardRoot, CherzoUiTheme.Stroke, 1f);
            CherzoUiTheme.CreateCornerBrackets(modalCardRoot, CherzoUiTheme.Tungsten, 16f, 2f, -1f);

            modalAccentBorderTop = CherzoUiTheme.CreateImage(modalCardRoot, "TopRule", CherzoUiTheme.Tungsten);
            modalAccentBorderTop.rectTransform.anchorMin = new Vector2(0f, 1f);
            modalAccentBorderTop.rectTransform.anchorMax = new Vector2(1f, 1f);
            modalAccentBorderTop.rectTransform.pivot = new Vector2(0.5f, 1f);
            modalAccentBorderTop.rectTransform.sizeDelta = new Vector2(0f, 3f);

            modalBadgeLabel = CherzoUiTheme.CreateText(
                modalCardRoot,
                "Badge",
                "[✓] PROTOCOL STATUS",
                CherzoUiTheme.RedactionBold,
                14f,
                CherzoUiTheme.Tungsten,
                TextAlignmentOptions.Center,
                3f);
            modalBadgeLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            modalBadgeLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            modalBadgeLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            modalBadgeLabel.rectTransform.anchoredPosition = new Vector2(0f, -26f);
            modalBadgeLabel.rectTransform.sizeDelta = new Vector2(-60f, 24f);

            modalTitleLabel = CherzoUiTheme.CreateText(
                modalCardRoot,
                "Title",
                "FACILITY ACCESS RESTORED",
                CherzoUiTheme.Cinzel,
                32f,
                CherzoUiTheme.PrimaryText,
                TextAlignmentOptions.Center,
                2.5f);
            modalTitleLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            modalTitleLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            modalTitleLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            modalTitleLabel.rectTransform.anchoredPosition = new Vector2(0f, -58f);
            modalTitleLabel.rectTransform.sizeDelta = new Vector2(-48f, 48f);

            modalSubtitleLabel = CherzoUiTheme.CreateText(
                modalCardRoot,
                "Subtitle",
                string.Empty,
                CherzoUiTheme.Sans,
                19f,
                CherzoUiTheme.PrimaryText,
                TextAlignmentOptions.Center);
            modalSubtitleLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            modalSubtitleLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            modalSubtitleLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            modalSubtitleLabel.rectTransform.anchoredPosition = new Vector2(0f, -118f);
            modalSubtitleLabel.rectTransform.sizeDelta = new Vector2(-64f, 72f);
            modalSubtitleLabel.textWrappingMode = TextWrappingModes.Normal;

            modalMetaLabel = CherzoUiTheme.CreateText(
                modalCardRoot,
                "Meta",
                string.Empty,
                CherzoUiTheme.Redaction,
                16f,
                CherzoUiTheme.MutedText,
                TextAlignmentOptions.Center,
                2f);
            modalMetaLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            modalMetaLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            modalMetaLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
            modalMetaLabel.rectTransform.anchoredPosition = new Vector2(0f, -202f);
            modalMetaLabel.rectTransform.sizeDelta = new Vector2(-64f, 32f);

            modalPrimaryButton = CherzoUiTheme.CreateStyledButton(
                modalCardRoot,
                "PrimaryButton",
                "PLAY AGAIN",
                CherzoUiTheme.Elevated,
                CherzoUiTheme.Tungsten,
                CherzoUiTheme.PrimaryText,
                RestartGame,
                17f,
                CherzoUiTheme.RedactionBold,
                TextAlignmentOptions.Center,
                2f);
            RectTransform priRt = modalPrimaryButton.GetComponent<RectTransform>();
            priRt.anchorMin = new Vector2(0.5f, 0f);
            priRt.anchorMax = new Vector2(0.5f, 0f);
            priRt.pivot = new Vector2(1f, 0f);
            priRt.anchoredPosition = new Vector2(-14f, 34f);
            priRt.sizeDelta = new Vector2(236f, 52f);
            modalPrimaryLabel = modalPrimaryButton.GetComponentInChildren<TextMeshProUGUI>();

            modalSecondaryButton = CherzoUiTheme.CreateStyledButton(
                modalCardRoot,
                "SecondaryButton",
                "MAIN MENU",
                CherzoUiTheme.Recessed,
                CherzoUiTheme.Stroke,
                CherzoUiTheme.MutedText,
                ReturnToMainMenu,
                17f,
                CherzoUiTheme.RedactionBold,
                TextAlignmentOptions.Center,
                2f);
            RectTransform secRt = modalSecondaryButton.GetComponent<RectTransform>();
            secRt.anchorMin = new Vector2(0.5f, 0f);
            secRt.anchorMax = new Vector2(0.5f, 0f);
            secRt.pivot = new Vector2(0f, 0f);
            secRt.anchoredPosition = new Vector2(14f, 34f);
            secRt.sizeDelta = new Vector2(236f, 52f);

            hudModalCanvas.gameObject.SetActive(false);
        }

        private void ShowOutcomeModal(bool win, string badge, string title, string subtitle, string meta, string primaryLabelText)
        {
            if (hudModalCanvas == null) return;

            Color accent = win ? CherzoUiTheme.Verified : CherzoUiTheme.Crimson;
            if (modalAccentBorderTop != null) modalAccentBorderTop.color = accent;
            if (modalBadgeLabel != null)
            {
                modalBadgeLabel.text = badge;
                modalBadgeLabel.color = accent;
            }
            if (modalTitleLabel != null) modalTitleLabel.text = title;
            if (modalSubtitleLabel != null) modalSubtitleLabel.text = subtitle;
            if (modalMetaLabel != null) modalMetaLabel.text = meta;
            if (modalPrimaryLabel != null) modalPrimaryLabel.text = primaryLabelText;

            hudModalCanvas.gameObject.SetActive(true);
            CherzoUiITween.AnimatePanelOpen(modalCardRoot.gameObject, modalCanvasGroup, 0.24f);
        }

        private void OnEnable()
        {
            if (eventHub != null && !isUtsObjectivesHandedOff)
            {
                eventHub.ItemAdded += HandleItemAdded;
                eventHub.AccessResolved += HandleAccessResolved;
                eventHub.InteractionCompleted += HandleInteractionCompleted;
                eventHub.AccessRoleModified += HandleAccessRoleModified;
                eventHub.QuestObjectiveCompleted += HandleQuestObjectiveCompleted;
            }
        }

        private void OnDisable()
        {
            UnsubscribeFromUtsObjectives();
        }

        private void OnDestroy()
        {
            if (objectiveBannerRoot != null) iTween.Stop(objectiveBannerRoot.gameObject);
            if (timerPillRoot != null) iTween.Stop(timerPillRoot.gameObject);
            if (staminaRoot != null) iTween.Stop(staminaRoot.gameObject);
            if (subtitleRoot != null) iTween.Stop(subtitleRoot.gameObject);
            if (hintRoot != null) iTween.Stop(hintRoot.gameObject);
            if (modalCardRoot != null) iTween.Stop(modalCardRoot.gameObject);
            if (Instance == this) Instance = null;
        }

        private void UnsubscribeFromUtsObjectives()
        {
            if (eventHub != null)
            {
                eventHub.ItemAdded -= HandleItemAdded;
                eventHub.AccessResolved -= HandleAccessResolved;
                eventHub.InteractionCompleted -= HandleInteractionCompleted;
                eventHub.AccessRoleModified -= HandleAccessRoleModified;
                eventHub.QuestObjectiveCompleted -= HandleQuestObjectiveCompleted;
            }
        }

        private void HandleQuestObjectiveCompleted(QuestObjectiveEvent objectiveEvent)
        {
            if (objectiveEvent.ObjectiveId == QuestGameplayIds.Quest1FindIdCard)
            {
                SetObjective("Hold ID Card in hand (Tab) and scan at the lobby terminal.");
            }
            else if (objectiveEvent.ObjectiveId == QuestGameplayIds.Quest1TryInitialControlPanelAccess)
            {
                SetObjective("Scanner malfunction. Inspect the scanner panel for diagnostics.");
            }
            else if (objectiveEvent.ObjectiveId == QuestGameplayIds.Quest1InspectControlPanel)
            {
                SetObjective("Scanner locked. Inspect the rear casing for maintenance overrides.");
            }
            else if (objectiveEvent.ObjectiveId == QuestGameplayIds.Quest1FindHiddenMessage)
            {
                SetObjective("Override notes found. Retrieve an External Fuse in the utility area.");
            }
            else if (objectiveEvent.ObjectiveId == QuestGameplayIds.Quest1FindExternalFuse)
            {
                SetObjective("Hold External Fuse in hand (Tab) and install on the scanner panel.");
            }
            else if (objectiveEvent.ObjectiveId == QuestGameplayIds.Quest1InstallExternalFuse)
            {
                SetObjective("Power restored. Hold ID Card in hand (Tab) and scan to open blast door.");
            }
            else if (objectiveEvent.ObjectiveId == QuestGameplayIds.Quest1ScanIdCardAfterFuse)
            {
                SetObjective("Blast door unlocked. Proceed into the Maintenance Wing.");
            }
            else if (objectiveEvent.ObjectiveId == QuestGameplayIds.Quest1EnterMaintenanceWing)
            {
                SetObjective("Maintenance Wing accessed. Proceed to the Control Room scanner.");
            }
            else if (objectiveEvent.ObjectiveId == QuestGameplayIds.Quest2RepairElectricalShort)
            {
                SetObjective("Facility power restored. Search the IT wing for administrator guidelines.");
            }
            else if (objectiveEvent.ObjectiveId == QuestGameplayIds.Quest2RoleDenied)
            {
                SetObjective("Security clearance insufficient. Search the IT wing for administrator guidelines.");
            }
            else if (objectiveEvent.ObjectiveId == QuestGameplayIds.Quest2FindItGuide)
            {
                SetObjective("IT Guide found. Connect the access hardware module at the server rack.");
            }
            else if (objectiveEvent.ObjectiveId == QuestGameplayIds.Quest2ConnectHardware)
            {
                SetObjective("Hardware linked. Hold ID Card in hand (Tab) and run terminal commands.");
            }
            else if (objectiveEvent.ObjectiveId == QuestGameplayIds.Quest2ModifyAccessRole)
            {
                SetObjective("Administrator rights flashed. Hold ID Card in hand (Tab) and scan at Control Room.");
            }
        }

        private void HandleItemAdded(ItemChangedEvent itemEvent)
        {
            if (itemEvent.ItemId == QuestGameplayIds.IdCardItem && !hasKeycard)
            {
                hasKeycard = true;
                if (!hasOpenedLobbyDoor)
                {
                    SetObjective("Hold ID Card in hand (Tab) and scan at the lobby terminal.");
                }
            }
            else if (itemEvent.ItemId == QuestGameplayIds.ExternalFuseItem && !hasFuse)
            {
                hasFuse = true;
                if (!hasOpenedLobbyDoor)
                {
                    SetObjective("Hold External Fuse in hand (Tab) and install on the scanner panel.");
                }
            }
        }

        private void HandleAccessResolved(AccessEvent accessEvent)
        {
            if (accessEvent.AccessPointId == QuestGameplayIds.MaintenanceWingAccess &&
                accessEvent.Result == GameplayInteractionResult.Success)
            {
                hasOpenedLobbyDoor = true;
                if (!hasRepairedBreaker)
                {
                    SetObjective("Blast door unlocked. Proceed into the Maintenance Wing.");
                }
            }
            else if (accessEvent.AccessPointId == QuestGameplayIds.ControlRoom)
            {
                if (accessEvent.Result == GameplayInteractionResult.PowerUnavailable && !hasRepairedBreaker)
                {
                    SetObjective("Power short detected. Locate and repair the circuit breaker.");
                }
                else if (accessEvent.Result == GameplayInteractionResult.Denied && !hasElevatedRole)
                {
                    SetObjective("Security clearance insufficient. Search the IT wing for administrator guidelines.");
                }
                else if (accessEvent.Result == GameplayInteractionResult.Success)
                {
                    hasOpenedControlDoor = true;
                    SetObjective("Control Room access granted. Enter the Main Control Room.");
                }
            }
        }

        private void HandleInteractionCompleted(InteractionEvent interactionEvent)
        {
            if (interactionEvent.InteractionId == QuestGameplayIds.BreakerPanel &&
                interactionEvent.Result == GameplayInteractionResult.Success)
            {
                hasRepairedBreaker = true;
                if (!hasConnectedServer)
                {
                    SetObjective("Facility power restored. Search the IT wing for administrator guidelines.");
                }
            }
            else if (interactionEvent.InteractionId == QuestGameplayIds.HardwareConnection &&
                     interactionEvent.Result == GameplayInteractionResult.Success)
            {
                hasConnectedServer = true;
                if (!hasElevatedRole)
                {
                    SetObjective("Hardware linked. Hold ID Card in hand (Tab) and run terminal commands.");
                }
            }
        }

        private void HandleAccessRoleModified(AccessRoleModifiedEvent roleEvent)
        {
            if (roleEvent.AccessSubjectId == QuestGameplayIds.IdCardAccessSubject &&
                roleEvent.PermissionValue == QuestGameplayIds.ControlRoomAdministratorPermission)
            {
                hasElevatedRole = true;
                if (!hasOpenedControlDoor)
                {
                    SetObjective("Administrator rights flashed. Hold ID Card in hand (Tab) and scan at Control Room.");
                }
            }
        }

        public bool TryCompleteUtsCountdown()
        {
            if (isGameOver || isUtsObjectivesHandedOff || timeRemainingSeconds <= 0f) return false;

            isUtsObjectivesHandedOff = true;
            UnsubscribeFromUtsObjectives();
            return true;
        }

        public void CompleteMissionCountdown(bool hideTimerPill = false)
        {
            isMissionCountdownComplete = true;
            if (hideTimerPill)
            {
                if (timerText != null) timerText.enabled = false;
                if (timerPillRoot != null) timerPillRoot.gameObject.SetActive(false);
            }
        }

        public void TriggerWinCondition()
        {
            if (isGameOver || isMissionCountdownComplete) return;
            isGameOver = true;

            int minutes = Mathf.FloorToInt(timeRemainingSeconds / 60f);
            int seconds = Mathf.FloorToInt(timeRemainingSeconds % 60f);
            string timeMeta = $"TIME REMAINING: {minutes:00}:{seconds:00}";

            if (winTimeRemainingText != null)
            {
                winTimeRemainingText.text = $"Time Remaining: {minutes:00}:{seconds:00}";
            }

            HideHint();
            HideSubtitle();
            CherzoAudioManager.Instance?.PlayAccessResult(true);
            ShowOutcomeModal(
                true,
                "[✓] SECURITY CLEARANCE VERIFIED",
                "FACILITY ACCESS RESTORED",
                "Security clearances verified. Control Room reached.",
                timeMeta,
                "PLAY AGAIN");

            FindFirstObjectByType<PlayerInputScript>()?.ClearMovementState();
            UnlockCursor();
        }

        public void TriggerLoseCondition() => ShowLoss(false);

        internal void LoseToLaras() => ShowLoss(true);

        private void ShowLoss(bool caught)
        {
            if (isGameOver || isMissionCountdownComplete) return;
            isGameOver = true;

            if (cachedRecoveryPanel == null) cachedRecoveryPanel = FindFirstObjectByType<UasRecoveryPanel>();
            if (cachedTerminal == null) cachedTerminal = FindFirstObjectByType<VirtualTerminalUI>();
            if (cachedInventory == null) cachedInventory = FindFirstObjectByType<InventoryUI>();

            cachedRecoveryPanel?.ForceCloseForGameOver();
            if (cachedTerminal != null && cachedTerminal.IsOpen) cachedTerminal.Close();
            if (cachedInventory != null && cachedInventory.IsInventoryOpen) cachedInventory.ToggleInventory();

            Time.timeScale = 0f;
            HideHint();
            HideSubtitle();
            CherzoAudioManager.Instance?.PlayAccessResult(false);
            ShowOutcomeModal(
                false,
                caught ? "[!] RESCUE FAILED" : "[!] FACILITY LOCKDOWN",
                caught ? "TAKEN DOWN" : "LOCKDOWN INITIATED",
                caught ? "Laras struck you three times before you could deliver the antidote."
                    : "Facility timer expired. Security protocols remain active.",
                caught ? "HITS TAKEN: 3 / 3" : "TIME REMAINING: 00:00",
                "TRY AGAIN");

            FindFirstObjectByType<PlayerInputScript>()?.ClearMovementState();
            UnlockCursor();
        }

        [ContextMenu("Set Timer to 5 Seconds (Quick Test)")]
        public void SetTimerTo5Seconds()
        {
            timeRemainingSeconds = 5f;
            Debug.Log("[GameplayHUDController] Timer set to 5 seconds for rapid testing.", this);
        }

        [ContextMenu("Trigger Lose Now (Instant Test)")]
        public void TriggerLoseNow()
        {
            timeRemainingSeconds = 0f;
            UpdateTimerDisplay();
            TriggerLoseCondition();
            Debug.Log("[GameplayHUDController] Lose condition triggered manually via ContextMenu.", this);
        }

        private void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void SetupButtons()
        {
            if (winRestartButton != null)
            {
                winRestartButton.onClick.AddListener(RestartGame);
            }

            if (winMainMenuButton != null)
            {
                winMainMenuButton.onClick.AddListener(ReturnToMainMenu);
            }

            if (loseRestartButton != null)
            {
                loseRestartButton.onClick.AddListener(RestartGame);
            }

            if (loseMainMenuButton != null)
            {
                loseMainMenuButton.onClick.AddListener(ReturnToMainMenu);
            }
        }

        public void RestartGame()
        {
            Time.timeScale = 1f;
            Scene activeScene = SceneManager.GetActiveScene();
            SceneManager.LoadScene(activeScene.buildIndex);
        }

        public void ReturnToMainMenu()
        {
            Time.timeScale = 1f;
            MainMenuController.ReturnFromGameplay();
        }
    }
}
