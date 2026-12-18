using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GameDevelopmentProject.UI
{
    [DisallowMultipleComponent]
    public class MainMenuController : MonoBehaviour
    {
        [Header("Scene Configuration")]
        [SerializeField] private string gameplaySceneName = "StartingScene";

        [Header("Legacy Inspector Bindings (Preserved for Scene Serialization)")]
        [SerializeField] private Button playButton;
        [SerializeField] private Button optionsButton;
        [SerializeField] private Button creditsButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private GameObject optionsPanel;
        [SerializeField] private GameObject creditsPanel;
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private Dropdown graphicsDropdown;
        [SerializeField] private Toggle fullscreenToggle;

        private const float DefaultVolume = 1.0f;
        private const float DefaultSensitivity = 0.34f;

        private static bool hasShownLaunchSplash;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLaunchSplashState()
        {
            hasShownLaunchSplash = false;
        }

        internal static void ReturnFromGameplay()
        {
            // A session can also start directly in gameplay in the Editor.
            hasShownLaunchSplash = true;
            SceneManager.LoadScene("MainMenuScene");
        }

        private float masterVolume = DefaultVolume;
        private float mouseSensitivity = DefaultSensitivity;
        private int qualityLevel = 2;
        private bool isFullscreen = true;
        private bool isIntroSplashActive;
        private bool isLoadingScene;
        private bool isClosingModal;

        private GameObject uiRoot;
        private GameObject introSplashOverlay;
        private GameObject optionsModalScrim;
        private GameObject optionsModalCard;
        private CanvasGroup optionsModalGroup;
        private GameObject creditsModalScrim;
        private GameObject creditsModalCard;
        private CanvasGroup creditsModalGroup;
        private GameObject loadingOverlay;
        private CanvasGroup loadingGroup;
        private Image loadingFillBar;
        private TextMeshProUGUI loadingPercentText;

        private Slider runtimeVolumeSlider;
        private TextMeshProUGUI runtimeVolumeValue;
        private Slider runtimeSensitivitySlider;
        private TextMeshProUGUI runtimeSensitivityValue;
        private readonly List<(Button btn, Image bg, TextMeshProUGUI label, string title)> qualityButtons =
            new List<(Button btn, Image bg, TextMeshProUGUI label, string title)>();
        private Button runtimeFullscreenButton;
        private Image runtimeFullscreenBg;
        private TextMeshProUGUI runtimeFullscreenLabel;

        private readonly List<CherzoMenuButtonVisual> menuButtons = new List<CherzoMenuButtonVisual>();
        private CherzoMenuButtonVisual defaultPlayVisual;

        private void Awake()
        {
            Time.timeScale = 1f;
            UnlockCursor();
            LoadSettings();
            BuildProductionMenuUi();
        }

        private void Start()
        {
            if (!isIntroSplashActive && defaultPlayVisual != null)
            {
                defaultPlayVisual.SetHighlighted(true, true);
                if (EventSystem.current != null)
                {
                    EventSystem.current.SetSelectedGameObject(defaultPlayVisual.gameObject);
                }
            }
        }

        private void Update()
        {
            if (isIntroSplashActive || isLoadingScene) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if ((optionsModalScrim != null && optionsModalScrim.activeSelf) ||
                    (creditsModalScrim != null && creditsModalScrim.activeSelf))
                {
                    CloseSubPanels();
                }
            }
        }

        private void OnDestroy()
        {
            if (uiRoot != null)
            {
                iTween.Stop(uiRoot);
            }
            if (optionsModalCard != null) iTween.Stop(optionsModalCard);
            if (creditsModalCard != null) iTween.Stop(creditsModalCard);
            if (loadingOverlay != null) iTween.Stop(loadingOverlay);
        }

        private static void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void LoadSettings()
        {
            masterVolume = PlayerPrefs.GetFloat("MasterVolume", DefaultVolume);
            mouseSensitivity = PlayerPrefs.HasKey("MouseSensitivity")
                ? PlayerPrefs.GetFloat("MouseSensitivity", DefaultSensitivity)
                : DefaultSensitivity;
            qualityLevel = PlayerPrefs.GetInt("QualityLevel", QualitySettings.GetQualityLevel());
            if (QualitySettings.names != null && QualitySettings.names.Length > 0)
            {
                qualityLevel = Mathf.Clamp(qualityLevel, 0, Mathf.Min(3, QualitySettings.names.Length - 1));
            }
            isFullscreen = Screen.fullScreen;

            AudioListener.volume = masterVolume;
        }

        private void SaveSettings()
        {
            PlayerPrefs.SetFloat("MasterVolume", masterVolume);
            PlayerPrefs.SetFloat("MouseSensitivity", mouseSensitivity);
            PlayerPrefs.SetInt("QualityLevel", qualityLevel);
            PlayerPrefs.Save();

            AudioListener.volume = masterVolume;
            QualitySettings.SetQualityLevel(qualityLevel, true);
        }

        private void BuildProductionMenuUi()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                Debug.LogError("[MainMenuController] No Canvas found for MainMenuController.", this);
                return;
            }

            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>() ?? canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Hide all legacy child panels/buttons so only the unified Hybrid A+C UI renders
            for (int i = 0; i < canvas.transform.childCount; i++)
            {
                Transform child = canvas.transform.GetChild(i);
                if (child != null)
                {
                    child.gameObject.SetActive(false);
                }
            }

            RectTransform rootRt = CherzoUiTheme.CreateRect(canvas.transform, "CherzoMenuRoot");
            CherzoUiTheme.StretchFull(rootRt);
            uiRoot = rootRt.gameObject;

            BuildBackdrop(rootRt);
            BuildLeftEditorialColumn(rootRt);
            BuildFooterMeta(rootRt);
            BuildOptionsModal(rootRt);
            BuildCreditsModal(rootRt);
            BuildLoadingOverlay(rootRt);
            if (!hasShownLaunchSplash)
            {
                BuildAndStartIntroSplash(rootRt);
            }
        }

        private void BuildAndStartIntroSplash(RectTransform rootRt)
        {
            Texture2D logoTex = Resources.Load<Texture2D>("UI/LogoUMNInformatics");
            if (logoTex == null)
            {
                hasShownLaunchSplash = true;
                return;
            }

            hasShownLaunchSplash = true;
            isIntroSplashActive = true;

            Image overlayBg = CherzoUiTheme.CreateImage(rootRt, "IntroSplashOverlay", new Color(0.028f, 0.035f, 0.048f, 1f));
            CherzoUiTheme.StretchFull(overlayBg.rectTransform);
            overlayBg.raycastTarget = true;
            introSplashOverlay = overlayBg.gameObject;

            CanvasGroup overlayGroup = introSplashOverlay.AddComponent<CanvasGroup>();
            overlayGroup.alpha = 1f;
            overlayGroup.blocksRaycasts = true;
            overlayGroup.interactable = true;

            RectTransform logoContainer = CherzoUiTheme.CreateRect(overlayBg.rectTransform, "IntroSplashLogoBox");
            logoContainer.anchorMin = new Vector2(0.5f, 0.5f);
            logoContainer.anchorMax = new Vector2(0.5f, 0.5f);
            logoContainer.pivot = new Vector2(0.5f, 0.5f);
            logoContainer.anchoredPosition = Vector2.zero;
            logoContainer.sizeDelta = new Vector2(820f, 600f);
            logoContainer.localScale = Vector3.one * 0.95f;

            CanvasGroup logoGroup = logoContainer.gameObject.AddComponent<CanvasGroup>();
            logoGroup.alpha = 0f;

            RectTransform logoImgRt = CherzoUiTheme.CreateRect(logoContainer, "IntroSplashLogoImage");
            CherzoUiTheme.StretchFull(logoImgRt);
            RawImage logoImg = logoImgRt.gameObject.AddComponent<RawImage>();
            logoImg.texture = logoTex;
            logoImg.color = Color.white;
            logoImg.raycastTarget = false;

            AspectRatioFitter fitter = logoImgRt.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = logoTex.width / (float)Mathf.Max(1, logoTex.height);

            StartCoroutine(PlayIntroSplashRoutine(overlayGroup, logoGroup, logoContainer));
        }

        private IEnumerator PlayIntroSplashRoutine(CanvasGroup overlayGroup, CanvasGroup logoGroup, RectTransform logoContainer)
        {
            const float initialDelay = 0.20f;
            const float fadeInDur = 0.75f;
            const float holdDur = 1.85f;
            const float fadeOutDur = 0.40f;
            const float overlayFadeDur = 0.55f;
            const float minTimeBeforeSkip = 0.65f;

            float totalElapsed = 0f;
            bool skipRequested = false;

            static bool HasSkipInput()
            {
                if (Keyboard.current != null &&
                    (Keyboard.current.spaceKey.wasPressedThisFrame ||
                     Keyboard.current.enterKey.wasPressedThisFrame ||
                     Keyboard.current.numpadEnterKey.wasPressedThisFrame ||
                     Keyboard.current.escapeKey.wasPressedThisFrame))
                {
                    return true;
                }
                if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                {
                    return true;
                }
                return false;
            }

            float t = 0f;
            while (t < initialDelay)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                totalElapsed += dt;
                yield return null;
            }

            t = 0f;
            while (t < fadeInDur && !skipRequested)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                totalElapsed += dt;
                float p = Mathf.Clamp01(t / fadeInDur);
                float smooth = Mathf.SmoothStep(0f, 1f, p);
                if (logoGroup != null) logoGroup.alpha = smooth;
                if (logoContainer != null) logoContainer.localScale = Vector3.one * Mathf.Lerp(0.95f, 1.00f, smooth);
                if (totalElapsed >= minTimeBeforeSkip && HasSkipInput())
                {
                    skipRequested = true;
                    break;
                }
                yield return null;
            }

            if (!skipRequested)
            {
                if (logoGroup != null) logoGroup.alpha = 1f;
                if (logoContainer != null) logoContainer.localScale = Vector3.one;

                t = 0f;
                while (t < holdDur)
                {
                    float dt = Time.unscaledDeltaTime;
                    t += dt;
                    totalElapsed += dt;
                    if (totalElapsed >= minTimeBeforeSkip && HasSkipInput())
                    {
                        break;
                    }
                    yield return null;
                }
            }

            float startLogoAlpha = logoGroup != null ? logoGroup.alpha : 1f;
            Vector3 startLogoScale = logoContainer != null ? logoContainer.localScale : Vector3.one;
            t = 0f;
            while (t < fadeOutDur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / fadeOutDur);
                float smooth = Mathf.SmoothStep(0f, 1f, p);
                if (logoGroup != null) logoGroup.alpha = Mathf.Lerp(startLogoAlpha, 0f, smooth);
                if (logoContainer != null) logoContainer.localScale = Vector3.Lerp(startLogoScale, Vector3.one * 1.015f, smooth);
                yield return null;
            }
            if (logoGroup != null) logoGroup.alpha = 0f;

            t = 0f;
            while (t < overlayFadeDur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / overlayFadeDur);
                float alpha = Mathf.Lerp(1f, 0f, Mathf.SmoothStep(0f, 1f, p));
                if (overlayGroup != null)
                {
                    overlayGroup.alpha = alpha;
                    if (alpha < 0.25f)
                    {
                        overlayGroup.blocksRaycasts = false;
                        overlayGroup.interactable = false;
                    }
                }
                yield return null;
            }

            if (introSplashOverlay != null)
            {
                Destroy(introSplashOverlay);
                introSplashOverlay = null;
            }

            isIntroSplashActive = false;

            if (defaultPlayVisual != null)
            {
                defaultPlayVisual.SetHighlighted(true, true);
                if (EventSystem.current != null)
                {
                    EventSystem.current.SetSelectedGameObject(defaultPlayVisual.gameObject);
                }
            }
        }

        private static void BuildBackdrop(RectTransform rootRt)
        {
            CherzoUiAssets assets = CherzoUiAssets.Load();
            Texture2D backdropTex = assets != null && assets.mainMenuBackdrop != null
                ? assets.mainMenuBackdrop
                : Resources.Load<Texture2D>("UI/MainMenuBackdrop");

            Image fallbackBg = CherzoUiTheme.CreateImage(rootRt, "BackdropFallback", CherzoUiTheme.Obsidian);
            CherzoUiTheme.StretchFull(fallbackBg.rectTransform);

            if (backdropTex != null)
            {
                RectTransform rawRt = CherzoUiTheme.CreateRect(rootRt, "BackdropArtwork");
                CherzoUiTheme.StretchFull(rawRt);
                RawImage raw = rawRt.gameObject.AddComponent<RawImage>();
                raw.texture = backdropTex;
                raw.raycastTarget = false;
                AspectRatioFitter fitter = rawRt.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = backdropTex.width / (float)Mathf.Max(1, backdropTex.height);
            }

            Image leftVignette = CherzoUiTheme.CreateImage(rootRt, "LeftVignette", Color.white);
            CherzoUiTheme.StretchFull(leftVignette.rectTransform);
            leftVignette.sprite = CherzoUiTheme.GetLeftVignetteSprite();
            leftVignette.type = Image.Type.Simple;

            Image radialVignette = CherzoUiTheme.CreateImage(rootRt, "RadialVignette", Color.white);
            CherzoUiTheme.StretchFull(radialVignette.rectTransform);
            radialVignette.sprite = CherzoUiTheme.GetRadialVignetteSprite();
            radialVignette.type = Image.Type.Simple;
        }

        private void BuildLeftEditorialColumn(RectTransform rootRt)
        {
            RectTransform col = CherzoUiTheme.CreateRect(rootRt, "LeftEditorialColumn");
            col.anchorMin = new Vector2(0f, 0.5f);
            col.anchorMax = new Vector2(0f, 0.5f);
            col.pivot = new Vector2(0f, 0.5f);
            col.anchoredPosition = new Vector2(116f, 20f);
            col.sizeDelta = new Vector2(440f, 560f);

            // Title container
            RectTransform titleBox = CherzoUiTheme.CreateRect(col, "TitleContainer");
            titleBox.anchorMin = new Vector2(0f, 1f);
            titleBox.anchorMax = new Vector2(1f, 1f);
            titleBox.pivot = new Vector2(0f, 1f);
            titleBox.anchoredPosition = Vector2.zero;
            titleBox.sizeDelta = new Vector2(0f, 132f);
            CanvasGroup titleGroup = titleBox.gameObject.AddComponent<CanvasGroup>();

            TextMeshProUGUI titleShadow = CherzoUiTheme.CreateText(
                titleBox, "TitleShadow", "CHERZO", CherzoUiTheme.Cinzel, 84f,
                new Color(0f, 0f, 0f, 0.72f), TextAlignmentOptions.Left, 14f);
            CherzoUiTheme.StretchFull(titleShadow.rectTransform);
            titleShadow.rectTransform.anchoredPosition = new Vector2(2f, -3f);

            TextMeshProUGUI titleText = CherzoUiTheme.CreateText(
                titleBox, "TitleText", "CHERZO", CherzoUiTheme.Cinzel, 84f,
                CherzoUiTheme.PrimaryText, TextAlignmentOptions.Left, 14f);
            CherzoUiTheme.StretchFull(titleText.rectTransform);

            TextMeshProUGUI subtitle = CherzoUiTheme.CreateText(
                titleBox, "SubTag", "CONTAINMENT PROTOCOL  //  HYDRA-OS", CherzoUiTheme.Sans, 13f,
                CherzoUiTheme.Tungsten, TextAlignmentOptions.Left, 4.5f);
            subtitle.fontStyle = FontStyles.Bold;
            subtitle.rectTransform.anchorMin = new Vector2(0f, 0f);
            subtitle.rectTransform.anchorMax = new Vector2(1f, 0f);
            subtitle.rectTransform.pivot = new Vector2(0f, 0f);
            subtitle.rectTransform.anchoredPosition = new Vector2(4f, 4f);
            subtitle.rectTransform.sizeDelta = new Vector2(0f, 22f);

            CherzoUiITween.AnimateSlideIn(titleBox.gameObject, titleGroup, new Vector2(-28f, 0f), 0.45f, 0.02f);

            // Vertical tungsten guide hairline beside menu items (matches concept art)
            Image guideLine = CherzoUiTheme.CreateImage(
                col, "MenuGuideHairline", new Color(CherzoUiTheme.Tungsten.r, CherzoUiTheme.Tungsten.g, CherzoUiTheme.Tungsten.b, 0.36f));
            guideLine.rectTransform.anchorMin = new Vector2(0f, 0f);
            guideLine.rectTransform.anchorMax = new Vector2(0f, 1f);
            guideLine.rectTransform.pivot = new Vector2(0f, 0.5f);
            guideLine.rectTransform.offsetMin = new Vector2(2f, 24f);
            guideLine.rectTransform.offsetMax = new Vector2(3f, -152f);

            // Menu Buttons stack
            menuButtons.Clear();
            string[] labels = { "PLAY", "OPTIONS", "CREDITS", "QUIT" };
            Action[] actions = { OnPlayClicked, OnOptionsClicked, OnCreditsClicked, OnQuitClicked };

            for (int i = 0; i < labels.Length; i++)
            {
                CherzoMenuButtonVisual visual = CreateMenuItem(col, labels[i], i, actions[i]);
                menuButtons.Add(visual);
                if (i == 0)
                {
                    defaultPlayVisual = visual;
                }
            }
        }

        private CherzoMenuButtonVisual CreateMenuItem(RectTransform parent, string label, int index, Action onClick)
        {
            const float startY = -170f;
            const float rowStride = 82f;

            RectTransform btnRt = CherzoUiTheme.CreateRect(parent, $"MenuBtn_{label}");
            btnRt.anchorMin = new Vector2(0f, 1f);
            btnRt.anchorMax = new Vector2(0f, 1f);
            btnRt.pivot = new Vector2(0.5f, 0.5f);
            btnRt.anchoredPosition = new Vector2(184f, startY - index * rowStride - 34f);
            btnRt.sizeDelta = new Vector2(344f, 68f);

            CanvasGroup entryGroup = btnRt.gameObject.AddComponent<CanvasGroup>();
            Image hitBg = btnRt.gameObject.AddComponent<Image>();
            hitBg.color = new Color(0f, 0f, 0f, 0.001f);
            hitBg.raycastTarget = true;

            Button btn = btnRt.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());

            // Highlight frame (glow wash + 1px border + tungsten corner brackets)
            RectTransform hlRt = CherzoUiTheme.CreateRect(btnRt, "HighlightFrame");
            CherzoUiTheme.StretchFull(hlRt);
            CanvasGroup hlGroup = hlRt.gameObject.AddComponent<CanvasGroup>();
            hlGroup.blocksRaycasts = false;
            hlGroup.interactable = false;

            Image hlFill = CherzoUiTheme.CreateImage(hlRt, "Wash", CherzoUiTheme.TungstenGlow);
            CherzoUiTheme.StretchFull(hlFill.rectTransform);
            CherzoUiTheme.CreateHairlineBorder(hlRt, new Color(CherzoUiTheme.Tungsten.r, CherzoUiTheme.Tungsten.g, CherzoUiTheme.Tungsten.b, 0.78f), 1.5f);
            CherzoUiTheme.CreateCornerBrackets(hlRt, CherzoUiTheme.Tungsten, 12f, 2f, -2f);

            TextMeshProUGUI labelTmp = CherzoUiTheme.CreateText(
                btnRt, "Label", label, CherzoUiTheme.Cinzel, 30f,
                CherzoUiTheme.MutedText, TextAlignmentOptions.Left, 5.5f);
            labelTmp.rectTransform.anchorMin = Vector2.zero;
            labelTmp.rectTransform.anchorMax = Vector2.one;
            labelTmp.rectTransform.offsetMin = new Vector2(26f, 0f);
            labelTmp.rectTransform.offsetMax = new Vector2(-54f, 0f);

            TextMeshProUGUI chevronTmp = CherzoUiTheme.CreateText(
                btnRt, "Chevron", ">", CherzoUiTheme.Sans, 26f,
                CherzoUiTheme.MutedText, TextAlignmentOptions.Right, 0f);
            chevronTmp.fontStyle = FontStyles.Bold;
            chevronTmp.rectTransform.anchorMin = new Vector2(1f, 0f);
            chevronTmp.rectTransform.anchorMax = new Vector2(1f, 1f);
            chevronTmp.rectTransform.pivot = new Vector2(1f, 0.5f);
            chevronTmp.rectTransform.anchoredPosition = new Vector2(-20f, 0f);
            chevronTmp.rectTransform.sizeDelta = new Vector2(36f, 0f);

            CherzoMenuButtonVisual visual = btnRt.gameObject.AddComponent<CherzoMenuButtonVisual>();
            visual.Initialize(hlGroup, labelTmp, chevronTmp);
            visual.Activated += HandleMenuButtonActivated;

            CherzoUiITween.AnimateSlideIn(btnRt.gameObject, entryGroup, new Vector2(-24f, 0f), 0.34f, 0.08f + index * 0.06f);
            return visual;
        }

        private void HandleMenuButtonActivated(CherzoMenuButtonVisual activeButton)
        {
            for (int i = 0; i < menuButtons.Count; i++)
            {
                if (menuButtons[i] != null && menuButtons[i] != activeButton)
                {
                    menuButtons[i].SetHighlighted(false);
                }
            }
        }

        private static void BuildFooterMeta(RectTransform rootRt)
        {
            TextMeshProUGUI sectorTag = CherzoUiTheme.CreateText(
                rootRt, "SectorTag", "NUCLEAR RESEARCH FACILITY  //  SECTOR 04",
                CherzoUiTheme.Sans, 13f, CherzoUiTheme.MutedText, TextAlignmentOptions.BottomLeft, 3.5f);
            sectorTag.rectTransform.anchorMin = new Vector2(0f, 0f);
            sectorTag.rectTransform.anchorMax = new Vector2(0f, 0f);
            sectorTag.rectTransform.pivot = new Vector2(0f, 0f);
            sectorTag.rectTransform.anchoredPosition = new Vector2(118f, 34f);
            sectorTag.rectTransform.sizeDelta = new Vector2(560f, 24f);

            TextMeshProUGUI versionTag = CherzoUiTheme.CreateText(
                rootRt, "VersionTag", "v 1.0",
                CherzoUiTheme.Cinzel, 18f, CherzoUiTheme.MutedText, TextAlignmentOptions.BottomRight, 2.5f);
            versionTag.rectTransform.anchorMin = new Vector2(1f, 0f);
            versionTag.rectTransform.anchorMax = new Vector2(1f, 0f);
            versionTag.rectTransform.pivot = new Vector2(1f, 0f);
            versionTag.rectTransform.anchoredPosition = new Vector2(-42f, 30f);
            versionTag.rectTransform.sizeDelta = new Vector2(140f, 28f);
        }

        private void BuildOptionsModal(RectTransform rootRt)
        {
            CreateModalShell(
                rootRt,
                "OptionsModal",
                new Vector2(780f, 580f),
                "SYSTEM SETTINGS",
                "CONFIGURE AUDIO, INPUT, AND DISPLAY",
                out optionsModalScrim,
                out optionsModalCard,
                out optionsModalGroup,
                out RectTransform contentRt);

            float rowY = -12f;
            const float rowStep = 86f;

            // 1. Master Volume Slider
            CreateSliderRow(
                contentRt, "VolumeRow", rowY, "MASTER VOLUME",
                0f, 1f, masterVolume,
                v => $"{Mathf.RoundToInt(v * 100f)}%",
                v =>
                {
                    masterVolume = v;
                    AudioListener.volume = masterVolume;
                },
                out runtimeVolumeSlider, out runtimeVolumeValue);
            rowY -= rowStep;

            // 2. Mouse Sensitivity Slider
            CreateSliderRow(
                contentRt, "SensitivityRow", rowY, "MOUSE SENSITIVITY",
                0.15f, 2.50f, mouseSensitivity,
                v => $"{v:0.00}x",
                v => mouseSensitivity = v,
                out runtimeSensitivitySlider, out runtimeSensitivityValue);
            rowY -= rowStep;

            // 3. Graphics Quality Segmented Row
            CreateLabel(contentRt, "QualityLabel", new Vector2(0f, rowY), "GRAPHICS QUALITY");
            string[] qualityNames = QualitySettings.names;
            int qCount = qualityNames != null && qualityNames.Length > 0 ? Mathf.Min(4, qualityNames.Length) : 1;
            qualityButtons.Clear();
            float totalWidth = 420f;
            float gap = 8f;
            float segW = (totalWidth - gap * (qCount - 1)) / qCount;
            for (int i = 0; i < qCount; i++)
            {
                int idx = i;
                string qName = qualityNames != null && i < qualityNames.Length ? qualityNames[i] : $"Tier {i + 1}";
                RectTransform segRt = CherzoUiTheme.CreateRect(contentRt, $"QualityBtn_{i}");
                segRt.anchorMin = new Vector2(1f, 1f);
                segRt.anchorMax = new Vector2(1f, 1f);
                segRt.pivot = new Vector2(1f, 1f);
                segRt.anchoredPosition = new Vector2(-((qCount - 1 - i) * (segW + gap)), rowY + 4f);
                segRt.sizeDelta = new Vector2(segW, 42f);

                Image segBg = segRt.gameObject.AddComponent<Image>();
                segBg.color = CherzoUiTheme.Elevated;
                CherzoUiTheme.CreateHairlineBorder(segRt, CherzoUiTheme.Stroke, 1f);

                Button segBtn = segRt.gameObject.AddComponent<Button>();
                segBtn.transition = Selectable.Transition.None;
                segBtn.onClick.AddListener(() =>
                {
                    qualityLevel = idx;
                    QualitySettings.SetQualityLevel(qualityLevel, true);
                    RefreshOptionsVisuals();
                    CherzoUiITween.AnimatePunch(segRt.gameObject, 0.04f, 0.14f);
                });

                TextMeshProUGUI segTmp = CherzoUiTheme.CreateText(
                    segRt, "Text", qName, CherzoUiTheme.Sans, 14f,
                    CherzoUiTheme.PrimaryText, TextAlignmentOptions.Center, 0.5f);
                segTmp.fontStyle = FontStyles.Bold;
                CherzoUiTheme.StretchFull(segTmp.rectTransform, 4f);

                qualityButtons.Add((segBtn, segBg, segTmp, qName));
            }
            rowY -= rowStep;

            // 4. Fullscreen Toggle Row
            CreateLabel(contentRt, "FullscreenLabel", new Vector2(0f, rowY), "DISPLAY MODE");
            RectTransform fsRt = CherzoUiTheme.CreateRect(contentRt, "FullscreenToggleBtn");
            fsRt.anchorMin = new Vector2(1f, 1f);
            fsRt.anchorMax = new Vector2(1f, 1f);
            fsRt.pivot = new Vector2(1f, 1f);
            fsRt.anchoredPosition = new Vector2(0f, rowY + 4f);
            fsRt.sizeDelta = new Vector2(420f, 42f);

            runtimeFullscreenBg = fsRt.gameObject.AddComponent<Image>();
            runtimeFullscreenBg.color = CherzoUiTheme.Elevated;
            CherzoUiTheme.CreateHairlineBorder(fsRt, CherzoUiTheme.Stroke, 1f);

            runtimeFullscreenButton = fsRt.gameObject.AddComponent<Button>();
            runtimeFullscreenButton.transition = Selectable.Transition.None;
            runtimeFullscreenButton.onClick.AddListener(() =>
            {
                isFullscreen = !isFullscreen;
                Screen.fullScreen = isFullscreen;
                RefreshOptionsVisuals();
                CherzoUiITween.AnimatePunch(fsRt.gameObject, 0.04f, 0.14f);
            });

            runtimeFullscreenLabel = CherzoUiTheme.CreateText(
                fsRt, "Text", "[✓] FULLSCREEN", CherzoUiTheme.Sans, 15f,
                CherzoUiTheme.PrimaryText, TextAlignmentOptions.Center, 1.5f);
            runtimeFullscreenLabel.fontStyle = FontStyles.Bold;
            CherzoUiTheme.StretchFull(runtimeFullscreenLabel.rectTransform, 8f);

            // Footer Actions
            CreateModalButton(
                contentRt, "ResetDefaultsBtn",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(210f, 46f),
                "RESET DEFAULTS", false, ResetOptionsToDefaults);

            CreateModalButton(
                contentRt, "ApplyCloseBtn",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(240f, 46f),
                "APPLY & CLOSE", true, CloseSubPanels);

            RefreshOptionsVisuals();
            optionsModalScrim.SetActive(false);
        }

        private void BuildCreditsModal(RectTransform rootRt)
        {
            CreateModalShell(
                rootRt,
                "CreditsModal",
                new Vector2(760f, 550f),
                "DEVELOPMENT TEAM",
                "IF581 GAME DEVELOPMENT  //  UNIVERSITAS MULTIMEDIA NUSANTARA",
                out creditsModalScrim,
                out creditsModalCard,
                out creditsModalGroup,
                out RectTransform contentRt);

            (string name, string nim)[] members =
            {
                ("Alfred Wilson Kwan", "00000105204"),
                ("Aurick Tantyrone", "00000109253"),
                ("Victor Chandra", "00000108273")
            };

            for (int i = 0; i < members.Length; i++)
            {
                RectTransform cardRt = CherzoUiTheme.CreateRect(contentRt, $"MemberCard_{i}");
                cardRt.anchorMin = new Vector2(0f, 1f);
                cardRt.anchorMax = new Vector2(1f, 1f);
                cardRt.pivot = new Vector2(0.5f, 1f);
                cardRt.anchoredPosition = new Vector2(0f, -8f - i * 94f);
                cardRt.sizeDelta = new Vector2(0f, 78f);

                Image cardBg = cardRt.gameObject.AddComponent<Image>();
                cardBg.color = CherzoUiTheme.Elevated;
                CherzoUiTheme.CreateHairlineBorder(cardRt, CherzoUiTheme.Stroke, 1f);

                Image accentBar = CherzoUiTheme.CreateImage(cardRt, "Accent", CherzoUiTheme.Tungsten);
                accentBar.rectTransform.anchorMin = new Vector2(0f, 0f);
                accentBar.rectTransform.anchorMax = new Vector2(0f, 1f);
                accentBar.rectTransform.pivot = new Vector2(0f, 0.5f);
                accentBar.rectTransform.sizeDelta = new Vector2(4f, 0f);

                TextMeshProUGUI nameTmp = CherzoUiTheme.CreateText(
                    cardRt, "Name", members[i].name, CherzoUiTheme.Cinzel, 24f,
                    CherzoUiTheme.PrimaryText, TextAlignmentOptions.Left, 1.5f);
                nameTmp.rectTransform.anchorMin = new Vector2(0f, 0f);
                nameTmp.rectTransform.anchorMax = new Vector2(0.68f, 1f);
                nameTmp.rectTransform.offsetMin = new Vector2(22f, 0f);
                nameTmp.rectTransform.offsetMax = Vector2.zero;

                TextMeshProUGUI nimTmp = CherzoUiTheme.CreateText(
                    cardRt, "NIM", members[i].nim, CherzoUiTheme.RedactionBold, 20f,
                    CherzoUiTheme.Tungsten, TextAlignmentOptions.Right, 1f);
                nimTmp.rectTransform.anchorMin = new Vector2(0.68f, 0f);
                nimTmp.rectTransform.anchorMax = new Vector2(1f, 1f);
                nimTmp.rectTransform.offsetMin = Vector2.zero;
                nimTmp.rectTransform.offsetMax = new Vector2(-22f, 0f);
            }

            TextMeshProUGUI epigraph = CherzoUiTheme.CreateText(
                contentRt, "Epigraph", "\"Technology is a tool. Verification is a responsibility.\"",
                CherzoUiTheme.RedactionItalic, 19f, CherzoUiTheme.MutedText, TextAlignmentOptions.Center, 0.5f);
            epigraph.rectTransform.anchorMin = new Vector2(0f, 0f);
            epigraph.rectTransform.anchorMax = new Vector2(1f, 0f);
            epigraph.rectTransform.pivot = new Vector2(0.5f, 0f);
            epigraph.rectTransform.anchoredPosition = new Vector2(0f, 58f);
            epigraph.rectTransform.sizeDelta = new Vector2(0f, 34f);

            CreateModalButton(
                contentRt, "CreditsBackBtn",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(190f, 46f),
                "BACK  [ESC]", true, CloseSubPanels);

            creditsModalScrim.SetActive(false);
        }

        private void BuildLoadingOverlay(RectTransform rootRt)
        {
            RectTransform scrimRt = CherzoUiTheme.CreateRect(rootRt, "LoadingOverlay");
            CherzoUiTheme.StretchFull(scrimRt);
            Image bg = scrimRt.gameObject.AddComponent<Image>();
            bg.color = new Color(CherzoUiTheme.Obsidian.r, CherzoUiTheme.Obsidian.g, CherzoUiTheme.Obsidian.b, 0.96f);
            bg.raycastTarget = true;

            loadingGroup = scrimRt.gameObject.AddComponent<CanvasGroup>();
            loadingGroup.alpha = 0f;
            loadingOverlay = scrimRt.gameObject;

            RectTransform box = CherzoUiTheme.CreateRect(scrimRt, "LoadingBox");
            box.anchorMin = new Vector2(0.5f, 0.5f);
            box.anchorMax = new Vector2(0.5f, 0.5f);
            box.pivot = new Vector2(0.5f, 0.5f);
            box.sizeDelta = new Vector2(540f, 150f);

            Image boxBg = box.gameObject.AddComponent<Image>();
            boxBg.color = CherzoUiTheme.Surface;
            CherzoUiTheme.CreateHairlineBorder(box, CherzoUiTheme.Stroke, 1f);
            CherzoUiTheme.CreateCornerBrackets(box, CherzoUiTheme.Tungsten, 14f, 2f, -2f);

            TextMeshProUGUI title = CherzoUiTheme.CreateText(
                box, "LoadTitle", "CHERZO", CherzoUiTheme.Cinzel, 32f,
                CherzoUiTheme.PrimaryText, TextAlignmentOptions.Center, 10f);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            title.rectTransform.sizeDelta = new Vector2(-32f, 40f);

            loadingPercentText = CherzoUiTheme.CreateText(
                box, "LoadPercent", "INITIALIZING FACILITY...  0%", CherzoUiTheme.Sans, 14f,
                CherzoUiTheme.Tungsten, TextAlignmentOptions.Center, 3f);
            loadingPercentText.fontStyle = FontStyles.Bold;
            loadingPercentText.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            loadingPercentText.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            loadingPercentText.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            loadingPercentText.rectTransform.sizeDelta = new Vector2(-40f, 24f);

            Image track = CherzoUiTheme.CreateImage(box, "ProgressTrack", CherzoUiTheme.Elevated);
            track.rectTransform.anchorMin = new Vector2(0f, 0f);
            track.rectTransform.anchorMax = new Vector2(1f, 0f);
            track.rectTransform.pivot = new Vector2(0.5f, 0f);
            track.rectTransform.anchoredPosition = new Vector2(0f, 24f);
            track.rectTransform.sizeDelta = new Vector2(-64f, 8f);
            CherzoUiTheme.CreateHairlineBorder(track.rectTransform, CherzoUiTheme.Stroke, 1f);

            loadingFillBar = CherzoUiTheme.CreateImage(track.rectTransform, "ProgressFill", CherzoUiTheme.Tungsten);
            loadingFillBar.rectTransform.anchorMin = new Vector2(0f, 0f);
            loadingFillBar.rectTransform.anchorMax = new Vector2(0f, 1f);
            loadingFillBar.rectTransform.offsetMin = Vector2.zero;
            loadingFillBar.rectTransform.offsetMax = Vector2.zero;

            loadingOverlay.SetActive(false);
        }

        private void CreateModalShell(
            RectTransform parent,
            string name,
            Vector2 cardSize,
            string title,
            string subtitle,
            out GameObject scrimObj,
            out GameObject cardObj,
            out CanvasGroup cardGroup,
            out RectTransform contentRt)
        {
            RectTransform scrimRt = CherzoUiTheme.CreateRect(parent, name + "_Scrim");
            CherzoUiTheme.StretchFull(scrimRt);
            Image scrimImg = scrimRt.gameObject.AddComponent<Image>();
            scrimImg.color = CherzoUiTheme.Scrim;
            scrimImg.raycastTarget = true;
            scrimObj = scrimRt.gameObject;

            RectTransform cardRt = CherzoUiTheme.CreateRect(scrimRt, name + "_Card");
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = cardSize;

            Image cardBg = cardRt.gameObject.AddComponent<Image>();
            cardBg.color = CherzoUiTheme.Surface;
            cardBg.raycastTarget = true;
            CherzoUiTheme.CreateHairlineBorder(cardRt, CherzoUiTheme.Stroke, 1f);
            CherzoUiTheme.CreateCornerBrackets(cardRt, CherzoUiTheme.Tungsten, 16f, 2f, -2f);

            Image topAccent = CherzoUiTheme.CreateImage(cardRt, "TopBar", CherzoUiTheme.Tungsten);
            topAccent.rectTransform.anchorMin = new Vector2(0f, 1f);
            topAccent.rectTransform.anchorMax = new Vector2(1f, 1f);
            topAccent.rectTransform.pivot = new Vector2(0.5f, 1f);
            topAccent.rectTransform.sizeDelta = new Vector2(0f, 3f);

            cardGroup = cardRt.gameObject.AddComponent<CanvasGroup>();
            cardObj = cardRt.gameObject;

            // Header
            TextMeshProUGUI titleTmp = CherzoUiTheme.CreateText(
                cardRt, "Title", title, CherzoUiTheme.Cinzel, 30f,
                CherzoUiTheme.PrimaryText, TextAlignmentOptions.Left, 6f);
            titleTmp.rectTransform.anchorMin = new Vector2(0f, 1f);
            titleTmp.rectTransform.anchorMax = new Vector2(1f, 1f);
            titleTmp.rectTransform.pivot = new Vector2(0f, 1f);
            titleTmp.rectTransform.anchoredPosition = new Vector2(36f, -26f);
            titleTmp.rectTransform.sizeDelta = new Vector2(-180f, 38f);

            TextMeshProUGUI subTmp = CherzoUiTheme.CreateText(
                cardRt, "Subtitle", subtitle, CherzoUiTheme.Sans, 13f,
                CherzoUiTheme.MutedText, TextAlignmentOptions.Left, 2.5f);
            subTmp.rectTransform.anchorMin = new Vector2(0f, 1f);
            subTmp.rectTransform.anchorMax = new Vector2(1f, 1f);
            subTmp.rectTransform.pivot = new Vector2(0f, 1f);
            subTmp.rectTransform.anchoredPosition = new Vector2(36f, -66f);
            subTmp.rectTransform.sizeDelta = new Vector2(-72f, 22f);

            Image divider = CherzoUiTheme.CreateImage(cardRt, "Divider", CherzoUiTheme.Stroke);
            divider.rectTransform.anchorMin = new Vector2(0f, 1f);
            divider.rectTransform.anchorMax = new Vector2(1f, 1f);
            divider.rectTransform.pivot = new Vector2(0.5f, 1f);
            divider.rectTransform.anchoredPosition = new Vector2(0f, -98f);
            divider.rectTransform.sizeDelta = new Vector2(-72f, 1f);

            RectTransform closeRt = CherzoUiTheme.CreateRect(cardRt, "CloseTopBtn");
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-36f, -28f);
            closeRt.sizeDelta = new Vector2(118f, 36f);
            Image closeBg = closeRt.gameObject.AddComponent<Image>();
            closeBg.color = CherzoUiTheme.Elevated;
            CherzoUiTheme.CreateHairlineBorder(closeRt, CherzoUiTheme.Stroke, 1f);
            Button closeBtn = closeRt.gameObject.AddComponent<Button>();
            closeBtn.onClick.AddListener(CloseSubPanels);
            TextMeshProUGUI closeTmp = CherzoUiTheme.CreateText(
                closeRt, "Text", "CLOSE [ESC]", CherzoUiTheme.Sans, 13f,
                CherzoUiTheme.MutedText, TextAlignmentOptions.Center, 1.5f);
            closeTmp.fontStyle = FontStyles.Bold;
            CherzoUiTheme.StretchFull(closeTmp.rectTransform);

            contentRt = CherzoUiTheme.CreateRect(cardRt, "Content");
            contentRt.anchorMin = Vector2.zero;
            contentRt.anchorMax = Vector2.one;
            contentRt.offsetMin = new Vector2(36f, 32f);
            contentRt.offsetMax = new Vector2(-36f, -114f);
        }

        private static void CreateLabel(RectTransform parent, string name, Vector2 anchoredPos, string text)
        {
            TextMeshProUGUI label = CherzoUiTheme.CreateText(
                parent, name, text, CherzoUiTheme.Sans, 15f,
                CherzoUiTheme.PrimaryText, TextAlignmentOptions.Left, 2f);
            label.fontStyle = FontStyles.Bold;
            label.rectTransform.anchorMin = new Vector2(0f, 1f);
            label.rectTransform.anchorMax = new Vector2(0f, 1f);
            label.rectTransform.pivot = new Vector2(0f, 1f);
            label.rectTransform.anchoredPosition = anchoredPos;
            label.rectTransform.sizeDelta = new Vector2(240f, 34f);
        }

        private static void CreateSliderRow(
            RectTransform parent,
            string name,
            float y,
            string title,
            float min,
            float max,
            float initialValue,
            Func<float, string> formatter,
            Action<float> onChanged,
            out Slider sliderOut,
            out TextMeshProUGUI valueTextOut)
        {
            CreateLabel(parent, name + "_Label", new Vector2(0f, y), title);

            TextMeshProUGUI valTmp = CherzoUiTheme.CreateText(
                parent, name + "_Value", formatter(initialValue), CherzoUiTheme.RedactionBold, 18f,
                CherzoUiTheme.Tungsten, TextAlignmentOptions.Right, 1f);
            valTmp.rectTransform.anchorMin = new Vector2(1f, 1f);
            valTmp.rectTransform.anchorMax = new Vector2(1f, 1f);
            valTmp.rectTransform.pivot = new Vector2(1f, 1f);
            valTmp.rectTransform.anchoredPosition = new Vector2(0f, y + 2f);
            valTmp.rectTransform.sizeDelta = new Vector2(90f, 34f);

            RectTransform sliderRt = CherzoUiTheme.CreateRect(parent, name + "_Slider");
            sliderRt.anchorMin = new Vector2(1f, 1f);
            sliderRt.anchorMax = new Vector2(1f, 1f);
            sliderRt.pivot = new Vector2(1f, 1f);
            sliderRt.anchoredPosition = new Vector2(-104f, y - 5f);
            sliderRt.sizeDelta = new Vector2(316f, 24f);

            Image trackBg = CherzoUiTheme.CreateImage(sliderRt, "Background", CherzoUiTheme.Elevated);
            trackBg.rectTransform.anchorMin = new Vector2(0f, 0.35f);
            trackBg.rectTransform.anchorMax = new Vector2(1f, 0.65f);
            trackBg.rectTransform.offsetMin = Vector2.zero;
            trackBg.rectTransform.offsetMax = Vector2.zero;
            CherzoUiTheme.CreateHairlineBorder(trackBg.rectTransform, CherzoUiTheme.Stroke, 1f);

            RectTransform fillArea = CherzoUiTheme.CreateRect(sliderRt, "FillArea");
            fillArea.anchorMin = new Vector2(0f, 0.35f);
            fillArea.anchorMax = new Vector2(1f, 0.65f);
            fillArea.offsetMin = Vector2.zero;
            fillArea.offsetMax = Vector2.zero;
            Image fill = CherzoUiTheme.CreateImage(fillArea, "Fill", CherzoUiTheme.Tungsten);
            CherzoUiTheme.StretchFull(fill.rectTransform);

            RectTransform handleArea = CherzoUiTheme.CreateRect(sliderRt, "HandleSlideArea");
            CherzoUiTheme.StretchFull(handleArea);
            Image handle = CherzoUiTheme.CreateImage(handleArea, "Handle", CherzoUiTheme.PrimaryText, true);
            handle.rectTransform.sizeDelta = new Vector2(14f, 24f);
            CherzoUiTheme.CreateHairlineBorder(handle.rectTransform, CherzoUiTheme.Tungsten, 1.5f);

            Slider slider = sliderRt.gameObject.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.SetValueWithoutNotify(Mathf.Clamp(initialValue, min, max));

            slider.onValueChanged.AddListener(v =>
            {
                valTmp.text = formatter(v);
                onChanged?.Invoke(v);
            });

            sliderOut = slider;
            valueTextOut = valTmp;
        }

        private static void CreateModalButton(
            RectTransform parent,
            string name,
            Vector2 anchor,
            Vector2 anchoredPos,
            Vector2 size,
            string text,
            bool primary,
            Action onClick)
        {
            RectTransform rt = CherzoUiTheme.CreateRect(parent, name);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image bg = rt.gameObject.AddComponent<Image>();
            bg.color = primary ? CherzoUiTheme.TungstenGlow : CherzoUiTheme.Elevated;
            CherzoUiTheme.CreateHairlineBorder(rt, primary ? CherzoUiTheme.Tungsten : CherzoUiTheme.Stroke, primary ? 1.5f : 1f);
            if (primary)
            {
                CherzoUiTheme.CreateCornerBrackets(rt, CherzoUiTheme.Tungsten, 10f, 2f, -1f);
            }

            Button btn = rt.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                CherzoUiITween.AnimatePunch(rt.gameObject, 0.04f, 0.14f);
                onClick?.Invoke();
            });

            TextMeshProUGUI tmp = CherzoUiTheme.CreateText(
                rt, "Label", text, CherzoUiTheme.Sans, 15f,
                primary ? CherzoUiTheme.PrimaryText : CherzoUiTheme.MutedText,
                TextAlignmentOptions.Center, 2f);
            tmp.fontStyle = FontStyles.Bold;
            CherzoUiTheme.StretchFull(tmp.rectTransform, 6f);
        }

        private void RefreshOptionsVisuals()
        {
            if (runtimeVolumeSlider != null)
            {
                runtimeVolumeSlider.SetValueWithoutNotify(masterVolume);
                if (runtimeVolumeValue != null) runtimeVolumeValue.text = $"{Mathf.RoundToInt(masterVolume * 100f)}%";
            }

            if (runtimeSensitivitySlider != null)
            {
                runtimeSensitivitySlider.SetValueWithoutNotify(mouseSensitivity);
                if (runtimeSensitivityValue != null) runtimeSensitivityValue.text = $"{mouseSensitivity:0.00}x";
            }

            for (int i = 0; i < qualityButtons.Count; i++)
            {
                bool active = i == qualityLevel;
                var entry = qualityButtons[i];
                entry.bg.color = active ? CherzoUiTheme.TungstenGlow : CherzoUiTheme.Elevated;
                entry.label.color = active ? CherzoUiTheme.Tungsten : CherzoUiTheme.MutedText;
                entry.label.text = (active ? "[✓] " : "") + entry.title;
            }

            if (runtimeFullscreenBg != null && runtimeFullscreenLabel != null)
            {
                runtimeFullscreenBg.color = isFullscreen ? CherzoUiTheme.TungstenGlow : CherzoUiTheme.Elevated;
                runtimeFullscreenLabel.color = isFullscreen ? CherzoUiTheme.PrimaryText : CherzoUiTheme.MutedText;
                runtimeFullscreenLabel.text = isFullscreen ? "[✓] FULLSCREEN" : "[○] WINDOWED";
            }
        }

        private void ResetOptionsToDefaults()
        {
            masterVolume = DefaultVolume;
            mouseSensitivity = DefaultSensitivity;
            qualityLevel = QualitySettings.names != null && QualitySettings.names.Length > 0
                ? Mathf.Min(2, QualitySettings.names.Length - 1)
                : 0;
            isFullscreen = true;

            AudioListener.volume = masterVolume;
            QualitySettings.SetQualityLevel(qualityLevel, true);
            Screen.fullScreen = isFullscreen;
            RefreshOptionsVisuals();
        }

        public void OnPlayClicked()
        {
            if (isIntroSplashActive || isLoadingScene) return;
            StartCoroutine(LoadGameplaySceneAsync());
        }

        private IEnumerator LoadGameplaySceneAsync()
        {
            isLoadingScene = true;
            Time.timeScale = 1f;

            if (loadingOverlay != null)
            {
                loadingOverlay.SetActive(true);
                CherzoUiITween.AnimateFade(loadingOverlay, 1f, 0.25f, "LoadFade");
            }

            yield return new WaitForSecondsRealtime(0.28f);

            AsyncOperation asyncOp = SceneManager.LoadSceneAsync(gameplaySceneName);
            while (asyncOp != null && !asyncOp.isDone)
            {
                float progress = Mathf.Clamp01(asyncOp.progress / 0.9f);
                if (loadingPercentText != null)
                {
                    loadingPercentText.text = $"INITIALIZING FACILITY...  {Mathf.RoundToInt(progress * 100f)}%";
                }
                if (loadingFillBar != null)
                {
                    loadingFillBar.rectTransform.anchorMax = new Vector2(progress, 1f);
                }
                yield return null;
            }
        }

        public void OnOptionsClicked()
        {
            if (isIntroSplashActive || isLoadingScene || isClosingModal) return;
            if (creditsModalScrim != null) creditsModalScrim.SetActive(false);

            RefreshOptionsVisuals();
            if (optionsModalScrim != null)
            {
                optionsModalScrim.SetActive(true);
                CherzoUiITween.AnimatePanelOpen(optionsModalCard, optionsModalGroup, 0.24f);
            }
        }

        public void OnCreditsClicked()
        {
            if (isIntroSplashActive || isLoadingScene || isClosingModal) return;
            if (optionsModalScrim != null) optionsModalScrim.SetActive(false);

            if (creditsModalScrim != null)
            {
                creditsModalScrim.SetActive(true);
                CherzoUiITween.AnimatePanelOpen(creditsModalCard, creditsModalGroup, 0.24f);
            }
        }

        public void CloseSubPanels()
        {
            if (isClosingModal) return;
            SaveSettings();

            if (optionsModalScrim != null && optionsModalScrim.activeSelf)
            {
                isClosingModal = true;
                CherzoUiITween.AnimatePanelClose(optionsModalCard, optionsModalGroup, () =>
                {
                    if (optionsModalScrim != null) optionsModalScrim.SetActive(false);
                    isClosingModal = false;
                }, 0.16f);
            }

            if (creditsModalScrim != null && creditsModalScrim.activeSelf)
            {
                isClosingModal = true;
                CherzoUiITween.AnimatePanelClose(creditsModalCard, creditsModalGroup, () =>
                {
                    if (creditsModalScrim != null) creditsModalScrim.SetActive(false);
                    isClosingModal = false;
                }, 0.16f);
            }
        }

        public void OnQuitClicked()
        {
            Debug.Log("[MainMenuController] Application quit requested.", this);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
