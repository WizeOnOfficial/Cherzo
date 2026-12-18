using System;
using System.Collections.Generic;
using GameDevelopmentProject.Quest;
using GameDevelopmentProject.Quest.Uas;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameDevelopmentProject.Audio
{
    /// <summary>
    /// Persistent audio manager handling crossfaded BGM, ambient & spatial facility loops,
    /// distance-synced player & Laras footsteps, UI audio, and spatial world SFX backed by CherzoAudioBank.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CherzoAudioManager : MonoBehaviour
    {
        private static CherzoAudioManager instance;

        public static CherzoAudioManager Instance
        {
            get
            {
                if (instance == null && Application.isPlaying)
                {
                    EnsureInstance();
                }
                return instance;
            }
        }

        private CherzoAudioBank bank;
        private AudioSource bgmA;
        private AudioSource bgmB;
        private AudioSource activeBgm;
        private AudioSource outgoingBgm;
        private float crossfadeProgress = 1f;
        private float crossfadeDuration = 1f;

        private AudioSource uiSource;
        private AudioSource sfxSource;
        private AudioSource footstepSource;
        private AudioSource openingSource;
        private AudioClip openingCue;
        private AudioClip scannerCue;
        private AudioClip pickupCue;
        private AudioSource creakingSource;
        private AudioSource gasLeakSource;
        private AudioSource pumpSource;
        private AudioSource larasFootstepSource;
        private AudioSource[] spatialPool;
        private int spatialCursor;

        private GameplayEventHub cachedEventHub;
        private PlayerInputScript cachedPlayer;
        private Rigidbody cachedPlayerBody;
        private UasProgression cachedProgression;
        private UasRescueController cachedRescue;
        private UasLarasInteraction cachedLaras;
        private Transform gasLeakAnchor;
        private Transform pumpAnchor;

        private AudioClip[] extractedWalkSteps = Array.Empty<AudioClip>();
        private AudioClip[] extractedRunSteps = Array.Empty<AudioClip>();
        private readonly List<AudioClip> runtimeGeneratedClips = new List<AudioClip>(8);
        private int nextStepIndex;
        private float stepDistanceAccum;
        private bool wasMovingLastFrame;
        private float lastStepTime = -10f;

        private bool isGameplayScene;
        private Vector3 lastPlayerPos;
        private bool hasLastPlayerPos;
        private bool footstepAlternate;
        private bool wasRescueEncounter;
        private float lastUiHoverTime = -10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            EnsureInstance();
        }

        private static void EnsureInstance()
        {
            if (instance != null) return;

            var existing = FindFirstObjectByType<CherzoAudioManager>();
            if (existing != null)
            {
                instance = existing;
                return;
            }

            var go = new GameObject("CherzoAudioManager");
            instance = go.AddComponent<CherzoAudioManager>();
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);

            AudioListener.volume = PlayerPrefs.GetFloat("MasterVolume", 1f);
            bank = CherzoAudioBank.Load();
            PrepareRuntimeClips();

            bgmA = CreateAudioSource("BGM_A", loop: true, spatial: false);
            bgmB = CreateAudioSource("BGM_B", loop: true, spatial: false);
            activeBgm = bgmA;
            outgoingBgm = bgmB;

            uiSource = CreateAudioSource("UI_SFX", loop: false, spatial: false);
            sfxSource = CreateAudioSource("SFX_2D", loop: false, spatial: false);
            footstepSource = CreateAudioSource("Footsteps", loop: false, spatial: false);

            creakingSource = CreateAudioSource("Ambient_Creaking", loop: true, spatial: false);
            gasLeakSource = CreateAudioSource("Ambient_GasLeak3D", loop: true, spatial: true, minDist: 1.5f, maxDist: 12f);
            pumpSource = CreateAudioSource("Ambient_Pump3D", loop: true, spatial: true, minDist: 2.0f, maxDist: 15f);
            larasFootstepSource = CreateAudioSource("Laras_Footsteps3D", loop: true, spatial: true, minDist: 2.5f, maxDist: 22f);

            // Preserve direction while keeping the remote lab door audible during a camera cut.
            openingSource = CreateAudioSource("DoorOpening", loop: false, spatial: true, minDist: 3f, maxDist: 18f);
            openingSource.spatialBlend = 0.6f;

            spatialPool = new AudioSource[4];
            for (int i = 0; i < spatialPool.Length; i++)
            {
                spatialPool[i] = CreateAudioSource($"Spatial_SFX_{i}", loop: false, spatial: true);
            }

            SceneManager.sceneLoaded += HandleSceneLoaded;
            RefreshSceneReferences(SceneManager.GetActiveScene().name);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnsubscribeEventHub();
            DisposeRuntimeClips();
            if (instance == this)
            {
                instance = null;
            }
        }

        private void DisposeRuntimeClips()
        {
            for (int i = 0; i < runtimeGeneratedClips.Count; i++)
            {
                if (runtimeGeneratedClips[i] != null)
                {
                    Destroy(runtimeGeneratedClips[i]);
                }
            }
            runtimeGeneratedClips.Clear();
            extractedWalkSteps = Array.Empty<AudioClip>();
            extractedRunSteps = Array.Empty<AudioClip>();
            openingCue = scannerCue = pickupCue = null;
        }

        private void PrepareRuntimeClips()
        {
            DisposeRuntimeClips();
            if (bank == null) return;

            openingCue = PrepareCue(bank.doorSlideOpen, 0.24f);
            scannerCue = PrepareCue(bank.accessGranted, 0.18f);
            pickupCue = PrepareCue(bank.pickupItem, 0.20f, trimLead: true);

            extractedWalkSteps = ExtractStepClips(bank.footstepWalk, "CherzoWalkStep");
            Debug.Log($"[CherzoAudioManager] Prepared {extractedWalkSteps.Length} walk step slices.");
            if (bank.footstepRun == bank.footstepWalk)
            {
                extractedRunSteps = extractedWalkSteps;
            }
            else
            {
                extractedRunSteps = ExtractStepClips(bank.footstepRun, "CherzoRunStep");
            }
        }

        // Balance short effects once at load time. Never modify the bank's shared clips.
        private AudioClip PrepareCue(AudioClip source, float targetPeak, bool trimLead = false)
        {
            if (source == null || source.loadType != AudioClipLoadType.DecompressOnLoad ||
                source.length > 5f || source.samples <= 0 || source.channels <= 0)
                return source;

            if (source.loadState == AudioDataLoadState.Unloaded) source.LoadAudioData();
            if (source.loadState != AudioDataLoadState.Loaded) return source;

            int channels = source.channels;
            var samples = new float[source.samples * channels];
            if (!source.GetData(samples, 0)) return source;

            float peak = 0f;
            int first = samples.Length;
            for (int i = 0; i < samples.Length; i++)
            {
                float level = Mathf.Abs(samples[i]);
                peak = Mathf.Max(peak, level);
                if (level > 0.003f && first == samples.Length) first = i;
            }
            if (peak < 0.004f) return source;

            int skip = trimLead ? Mathf.Max(0, first / channels - source.frequency / 50) : 0;
            float gain = Mathf.Clamp(targetPeak / peak, 1f, 5f);
            if (gain <= 1f && skip == 0) return source;

            int frames = source.samples - skip;
            var data = new float[frames * channels];
            for (int i = 0; i < data.Length; i++) data[i] = samples[skip * channels + i] * gain;
            var clip = AudioClip.Create(source.name + "_Balanced", frames, channels, source.frequency, false);
            if (clip == null) return source;
            if (!clip.SetData(data, 0))
            {
                Destroy(clip);
                return source;
            }
            runtimeGeneratedClips.Add(clip);
            return clip;
        }

        private AudioClip[] ExtractStepClips(AudioClip sourceClip, string prefix)
        {
            if (sourceClip == null) return Array.Empty<AudioClip>();
            if (sourceClip.length <= 0.65f) return new[] { sourceClip };

            try
            {
                int channels = Mathf.Max(1, sourceClip.channels);
                int sampleRate = Mathf.Max(8000, sourceClip.frequency);
                int totalFrames = sourceClip.samples;
                if (totalFrames <= 0) return Array.Empty<AudioClip>();

                float[] raw = new float[totalFrames * channels];
                if (sourceClip.loadState != AudioDataLoadState.Loaded)
                {
                    sourceClip.LoadAudioData();
                }
                if (!sourceClip.GetData(raw, 0))
                {
                    return Array.Empty<AudioClip>();
                }

                float[] mono = new float[totalFrames];
                float invCh = 1f / channels;
                for (int f = 0; f < totalFrames; f++)
                {
                    float sum = 0f;
                    int baseIdx = f * channels;
                    for (int c = 0; c < channels; c++)
                    {
                        sum += raw[baseIdx + c];
                    }
                    mono[f] = sum * invCh;
                }

                int winLen = Mathf.Max(1, sampleRate / 100); // 10ms windows
                int numWin = totalFrames / winLen;
                if (numWin < 3) return Array.Empty<AudioClip>();

                float[] rms = new float[numWin];
                float maxRms = 0f;
                int maxRmsIdx = 0;
                for (int w = 0; w < numWin; w++)
                {
                    double sq = 0.0;
                    int start = w * winLen;
                    for (int j = 0; j < winLen; j++)
                    {
                        float s = mono[start + j];
                        sq += s * s;
                    }
                    float val = Mathf.Sqrt((float)(sq / winLen));
                    rms[w] = val;
                    if (val > maxRms)
                    {
                        maxRms = val;
                        maxRmsIdx = w;
                    }
                }

                if (maxRms < 0.001f) return Array.Empty<AudioClip>();

                float threshold = maxRms * 0.35f;
                var candidates = new List<int>(16);
                for (int w = 1; w < numWin - 1; w++)
                {
                    if (rms[w] >= threshold && rms[w] >= rms[w - 1] && rms[w] >= rms[w + 1])
                    {
                        candidates.Add(w);
                    }
                }

                // Rank strongest local peaks first so we slice up to 4 cleanest hits separated by >= 0.35s
                candidates.Sort((a, b) => rms[b].CompareTo(rms[a]));
                var chosen = new List<int>(4);
                const int minGapWin = 35;
                for (int i = 0; i < candidates.Count && chosen.Count < 4; i++)
                {
                    int w = candidates[i];
                    bool tooClose = false;
                    for (int k = 0; k < chosen.Count; k++)
                    {
                        if (Mathf.Abs(chosen[k] - w) < minGapWin)
                        {
                            tooClose = true;
                            break;
                        }
                    }
                    if (!tooClose) chosen.Add(w);
                }

                if (chosen.Count == 0) chosen.Add(maxRmsIdx);
                chosen.Sort();

                int preRoll = Mathf.RoundToInt(0.025f * sampleRate);
                int sliceFrames = Mathf.Min(totalFrames, Mathf.RoundToInt(0.26f * sampleRate));
                int fadeInFrames = Mathf.Max(1, Mathf.RoundToInt(0.008f * sampleRate));
                int fadeOutFrames = Mathf.Max(1, Mathf.RoundToInt(0.035f * sampleRate));

                var result = new List<AudioClip>(chosen.Count);
                for (int k = 0; k < chosen.Count; k++)
                {
                    int startFrame = Mathf.Clamp(chosen[k] * winLen - preRoll, 0, Mathf.Max(0, totalFrames - sliceFrames));
                    float[] slice = new float[sliceFrames];
                    float peak = 0f;

                    for (int i = 0; i < sliceFrames; i++)
                    {
                        float s = mono[startFrame + i];
                        if (i < fadeInFrames)
                        {
                            s *= i / (float)fadeInFrames;
                        }
                        else if (i >= sliceFrames - fadeOutFrames)
                        {
                            float t = (sliceFrames - 1 - i) / (float)fadeOutFrames;
                            s *= 0.5f - 0.5f * Mathf.Cos(Mathf.PI * t);
                        }
                        slice[i] = s;
                        float abs = Mathf.Abs(s);
                        if (abs > peak) peak = abs;
                    }

                    if (peak > 0.0001f)
                    {
                        float norm = 0.82f / peak;
                        for (int i = 0; i < sliceFrames; i++)
                        {
                            slice[i] = Mathf.Clamp(slice[i] * norm, -1f, 1f);
                        }
                    }

                    AudioClip clip = AudioClip.Create($"{prefix}_{k}", sliceFrames, 1, sampleRate, false);
                    clip.SetData(slice, 0);
                    runtimeGeneratedClips.Add(clip);
                    result.Add(clip);
                }

                return result.ToArray();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CherzoAudioManager] Failed slicing '{sourceClip.name}' into single steps; falling back to loop mode. {ex.Message}");
                return Array.Empty<AudioClip>();
            }
        }

        private AudioSource CreateAudioSource(string childName, bool loop, bool spatial, float minDist = 1.5f, float maxDist = 14f)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            var src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.ignoreListenerPause = true;
            if (spatial)
            {
                src.spatialBlend = 1f;
                src.minDistance = minDist;
                src.maxDistance = maxDist;
                src.rolloffMode = AudioRolloffMode.Linear;
            }
            else
            {
                src.spatialBlend = 0f;
            }
            return src;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RefreshSceneReferences(scene.name);
        }

        private void RefreshSceneReferences(string sceneName)
        {
            UnsubscribeEventHub();

            cachedEventHub = FindFirstObjectByType<GameplayEventHub>();
            cachedPlayer = FindFirstObjectByType<PlayerInputScript>();
            cachedPlayerBody = cachedPlayer != null ? cachedPlayer.GetComponent<Rigidbody>() : null;
            cachedProgression = FindFirstObjectByType<UasProgression>();
            cachedRescue = FindFirstObjectByType<UasRescueController>();
            cachedLaras = FindFirstObjectByType<UasLarasInteraction>();

            gasLeakAnchor = null;
            pumpAnchor = null;
            var stations = FindObjectsByType<UasStationInteraction>(FindObjectsSortMode.None);
            for (int i = 0; i < stations.Length; i++)
            {
                if (stations[i] == null) continue;
                if (stations[i].StationType == UasStation.Gauge)
                {
                    gasLeakAnchor = stations[i].transform;
                }
                else if (stations[i].StationType == UasStation.MachineryPanel)
                {
                    pumpAnchor = stations[i].transform;
                }
            }
            if (gasLeakAnchor == null) gasLeakAnchor = pumpAnchor;
            if (pumpAnchor == null) pumpAnchor = gasLeakAnchor;

            if (cachedEventHub != null)
            {
                cachedEventHub.ItemAdded += HandleItemAdded;
                cachedEventHub.AccessResolved += HandleAccessResolved;
                cachedEventHub.InteractionCompleted += HandleInteractionCompleted;
                cachedEventHub.AccessRoleModified += HandleAccessRoleModified;
            }

            hasLastPlayerPos = false;
            stepDistanceAccum = 0f;
            wasMovingLastFrame = false;
            lastStepTime = -10f;
            wasRescueEncounter = false;
            StopClipLoop(footstepSource);

            if (bank == null)
            {
                bank = CherzoAudioBank.Load();
                PrepareRuntimeClips();
            }

            if (bank == null) return;

            bool isMainMenu = string.Equals(sceneName, "MainMenuScene", StringComparison.OrdinalIgnoreCase)
                              || (cachedEventHub == null && cachedProgression == null);
            isGameplayScene = !isMainMenu;

            if (isMainMenu)
            {
                StopAllAmbientLoops();
            }

            CrossfadeBgm(isMainMenu ? bank.mainMenuBgm : bank.explorationBgm, isMainMenu ? 0.8f : 1.0f);
        }

        private void UnsubscribeEventHub()
        {
            if (cachedEventHub == null) return;
            cachedEventHub.ItemAdded -= HandleItemAdded;
            cachedEventHub.AccessResolved -= HandleAccessResolved;
            cachedEventHub.InteractionCompleted -= HandleInteractionCompleted;
            cachedEventHub.AccessRoleModified -= HandleAccessRoleModified;
            cachedEventHub = null;
        }

        private void StopAllAmbientLoops()
        {
            StopClipLoop(creakingSource);
            StopClipLoop(gasLeakSource);
            StopClipLoop(pumpSource);
            StopClipLoop(larasFootstepSource);
        }

        private static void StopClipLoop(AudioSource src)
        {
            if (src != null && src.isPlaying)
            {
                src.Stop();
            }
            if (src != null)
            {
                src.volume = 0f;
            }
        }

        private void Update()
        {
            UpdateBgmCrossfadeAndDucking();
            UpdateAmbientAndSpatialLoops();
            UpdateDynamicRescueBgm();
            UpdateFootsteps();
        }

        private void UpdateBgmCrossfadeAndDucking()
        {
            float baseVol = bank != null ? bank.bgmVolume : 0.28f;
            float chaseBoost = wasRescueEncounter ? 1.15f : 1f;
            float duck = Time.timeScale < 0.05f || (cachedRescue != null && cachedRescue.IntroducingLaras) ? 0.50f : 1f;
            float targetVol = baseVol * chaseBoost * duck;

            if (crossfadeProgress < 1f)
            {
                crossfadeProgress = Mathf.Min(1f, crossfadeProgress + Time.unscaledDeltaTime / Mathf.Max(0.05f, crossfadeDuration));
                if (activeBgm != null)
                {
                    activeBgm.volume = targetVol * crossfadeProgress;
                }
                if (outgoingBgm != null)
                {
                    outgoingBgm.volume = targetVol * (1f - crossfadeProgress);
                    if (crossfadeProgress >= 1f && outgoingBgm.isPlaying)
                    {
                        outgoingBgm.Stop();
                    }
                }
            }
            else if (activeBgm != null && activeBgm.isPlaying)
            {
                activeBgm.volume = Mathf.MoveTowards(activeBgm.volume, targetVol, Time.unscaledDeltaTime * 2f);
            }
        }

        private void UpdateAmbientAndSpatialLoops()
        {
            if (bank == null || !isGameplayScene)
            {
                StopAllAmbientLoops();
                return;
            }

            float duck = Time.timeScale < 0.05f || (cachedRescue != null && cachedRescue.IntroducingLaras) ? 0.35f : 1f;
            float ambBase = bank.ambientLayerVolume;

            DriveLoopSource(creakingSource, bank.creakingAmbient, true, ambBase * 0.42f * duck, null);

            bool gasLeakActive = cachedProgression != null
                                 && (int)cachedProgression.Phase >= (int)UasPhase.Evidence
                                 && !cachedProgression.FacilityStabilized;
            float gasScale = gasLeakActive ? Mathf.Clamp01((3 - cachedProgression.ActiveModules) / 3f) : 0f;
            DriveLoopSource(
                gasLeakSource,
                bank.gasLeakAmbient,
                gasLeakActive && gasScale > 0.01f,
                ambBase * 1.45f * gasScale * duck,
                gasLeakAnchor != null ? gasLeakAnchor.position : (Vector3?)null);

            bool pumpActive = cachedProgression != null
                              && (int)cachedProgression.Phase >= (int)UasPhase.Evidence
                              && (int)cachedProgression.Phase < (int)UasPhase.Ending;
            float pumpScale = 0f;
            if (pumpActive)
            {
                pumpScale = cachedProgression.ActiveModules switch
                {
                    0 => 0.25f,
                    1 => 0.45f,
                    2 => 0.68f,
                    _ => 0.90f
                };
            }
            DriveLoopSource(
                pumpSource,
                bank.pumpAmbient,
                pumpActive,
                ambBase * pumpScale * duck,
                pumpAnchor != null ? pumpAnchor.position : (Vector3?)null);

            bool larasChasing = cachedRescue != null
                                && cachedRescue.Stage == UasRescueStage.Chase
                                && Time.timeScale > 0.05f
                                && cachedLaras != null
                                && cachedLaras.IsMovingInChase;
            DriveLoopSource(
                larasFootstepSource,
                bank.larasFootstep,
                larasChasing,
                bank.footstepVolume * 1.05f,
                cachedLaras != null ? cachedLaras.transform.position : (Vector3?)null);
        }

        private static void DriveLoopSource(AudioSource src, AudioClip clip, bool active, float targetVolume, Vector3? worldPos)
        {
            if (src == null) return;
            if (worldPos.HasValue)
            {
                src.transform.position = worldPos.Value;
            }

            if (clip == null || !active)
            {
                if (src.isPlaying)
                {
                    src.volume = Mathf.MoveTowards(src.volume, 0f, Time.unscaledDeltaTime * 3.5f);
                    if (src.volume <= 0.005f)
                    {
                        src.Pause();
                    }
                }
                return;
            }

            if (src.clip != clip)
            {
                src.clip = clip;
                src.loop = true;
                src.volume = 0f;
            }

            if (!src.isPlaying)
            {
                src.Play();
            }

            src.volume = Mathf.MoveTowards(src.volume, targetVolume, Time.unscaledDeltaTime * 2.5f);
        }

        private void UpdateDynamicRescueBgm()
        {
            if (bank == null || cachedRescue == null) return;

            bool rescueNow = cachedRescue.IsEncounterActive;
            if (rescueNow && !wasRescueEncounter)
            {
                wasRescueEncounter = true;
                CrossfadeBgm(bank.rescueChaseBgm, 0.7f);
            }
            else if (!rescueNow && wasRescueEncounter)
            {
                wasRescueEncounter = false;
                bool isEnding = cachedProgression != null && (int)cachedProgression.Phase >= (int)UasPhase.Ending;
                CrossfadeBgm(bank.explorationBgm, isEnding ? 1.6f : 1.0f);
            }
        }

        private void UpdateFootsteps()
        {
            if (bank == null || cachedPlayer == null || footstepSource == null) return;

            bool canMoveAudio = cachedPlayer.isActiveAndEnabled
                                && Time.timeScale > 0.05f
                                && Cursor.lockState == CursorLockMode.Locked;

            if (!canMoveAudio)
            {
                hasLastPlayerPos = false;
                stepDistanceAccum = 0f;
                wasMovingLastFrame = false;
                FadePauseLoopFootsteps();
                return;
            }

            Vector3 currentPos = cachedPlayer.transform.position;
            float deltaXZ = 0f;
            if (hasLastPlayerPos)
            {
                Vector3 delta = currentPos - lastPlayerPos;
                delta.y = 0f;
                deltaXZ = delta.magnitude;
            }
            lastPlayerPos = currentPos;
            hasLastPlayerPos = true;

            // Ignore checkpoint teleports / respawn jumps
            if (deltaXZ > 1.5f)
            {
                stepDistanceAccum = 0f;
                wasMovingLastFrame = false;
                return;
            }

            bool running = cachedPlayer.IsRunning;
            AudioClip[] steps = running && extractedRunSteps.Length > 0 ? extractedRunSteps : extractedWalkSteps;

            if (steps != null && steps.Length > 0)
            {
                if (footstepSource.loop)
                {
                    footstepSource.Stop();
                    footstepSource.loop = false;
                }
                footstepSource.volume = 1f;

                // Standing still or blocked by a wall/prop -> zero ghost footsteps
                if (deltaXZ < 0.002f)
                {
                    stepDistanceAccum = 0f;
                    wasMovingLastFrame = false;
                    return;
                }

                float speedXZ = Time.deltaTime > 0.0001f ? deltaXZ / Time.deltaTime : 0f;
                float sprintBlend = Mathf.InverseLerp(2.3f, 5.5f, speedXZ);
                if (!running && speedXZ < 2.4f) sprintBlend = 0f;

                float stride = Mathf.Lerp(1.08f, 2.15f, sprintBlend);
                if (!wasMovingLastFrame)
                {
                    wasMovingLastFrame = true;
                    stepDistanceAccum = Mathf.Max(0f, stride - 0.22f);
                }

                stepDistanceAccum += deltaXZ;
                const float minStepInterval = 0.24f;
                if (stepDistanceAccum >= stride && Time.time - lastStepTime >= minStepInterval)
                {
                    stepDistanceAccum -= stride;
                    if (stepDistanceAccum >= stride) stepDistanceAccum %= stride;
                    lastStepTime = Time.time;

                    AudioClip stepClip = steps[nextStepIndex % steps.Length];
                    nextStepIndex++;
                    footstepAlternate = !footstepAlternate;
                    float basePitch = Mathf.Lerp(1.00f, 1.11f, sprintBlend);
                    footstepSource.pitch = basePitch + UnityEngine.Random.Range(-0.03f, 0.03f);
                    float alt = footstepAlternate ? 1.0f : 0.92f;
                    float vol = bank.footstepVolume * Mathf.Lerp(0.92f, 1.04f, sprintBlend) * alt;
                    footstepSource.PlayOneShot(stepClip, vol);
                }
                return;
            }

            // Fallback loop mode only if clip wasn't DecompressOnLoad
            AudioClip fallbackClip = running && bank.footstepRun != null ? bank.footstepRun : bank.footstepWalk;
            if (fallbackClip == null) return;

            bool isMoving = Time.deltaTime > 0.0001f && (deltaXZ / Time.deltaTime) > 0.35f;
            if (footstepSource.clip != fallbackClip || !footstepSource.loop)
            {
                footstepSource.Stop();
                footstepSource.clip = fallbackClip;
                footstepSource.loop = true;
                footstepSource.volume = 0f;
            }

            if (isMoving)
            {
                footstepSource.pitch = running ? 1.28f : 1.0f;
                if (!footstepSource.isPlaying) footstepSource.Play();
                footstepSource.volume = Mathf.MoveTowards(footstepSource.volume, bank.footstepVolume, Time.deltaTime * 14f);
            }
            else
            {
                FadePauseLoopFootsteps();
            }
        }

        private void FadePauseLoopFootsteps()
        {
            if (footstepSource == null || !footstepSource.loop || !footstepSource.isPlaying) return;
            footstepSource.volume = Mathf.MoveTowards(footstepSource.volume, 0f, Time.unscaledDeltaTime * 16f);
            if (footstepSource.volume <= 0.01f)
            {
                footstepSource.Pause();
            }
        }

        public void CrossfadeBgm(AudioClip nextClip, float fadeSeconds = 1.1f)
        {
            if (nextClip == null || activeBgm == null) return;
            if (activeBgm.clip == nextClip && activeBgm.isPlaying) return;

            AudioSource prev = activeBgm;
            activeBgm = outgoingBgm;
            outgoingBgm = prev;

            activeBgm.clip = nextClip;
            activeBgm.volume = 0f;
            activeBgm.Play();

            crossfadeDuration = Mathf.Max(0.1f, fadeSeconds);
            crossfadeProgress = 0f;
        }

        // ------------------------------------------------------------------
        // PUBLIC AUDIO HOOKS
        // ------------------------------------------------------------------

        public void PlayUiHover()
        {
            if (bank == null || bank.uiHover == null || uiSource == null) return;
            if (Time.unscaledTime - lastUiHoverTime < 0.04f) return;
            lastUiHoverTime = Time.unscaledTime;
            uiSource.PlayOneShot(bank.uiHover, bank.uiVolume * 0.65f);
        }

        public void PlayUiClick()
        {
            if (bank == null || bank.uiClick == null || uiSource == null) return;
            uiSource.PlayOneShot(bank.uiClick, bank.uiVolume);
        }

        public void PlayUiError()
        {
            if (bank == null || bank.uiError == null || uiSource == null) return;
            uiSource.PlayOneShot(bank.uiError, bank.uiVolume);
        }

        public void PlaySubtitleBlip()
        {
            if (bank == null || bank.subtitleBlip == null || uiSource == null) return;
            uiSource.PlayOneShot(bank.subtitleBlip, bank.uiVolume * 0.7f);
        }

        public void PlayInventoryToggle(bool opening)
        {
            if (bank == null || bank.inventoryOpen == null || uiSource == null) return;
            uiSource.PlayOneShot(bank.inventoryOpen, bank.uiVolume * (opening ? 0.90f : 0.72f));
        }

        public void PlayDoorSlide(bool opening, Vector3 worldPos)
        {
            if (bank == null) return;
            if (opening && openingSource != null && openingCue != null)
            {
                openingSource.transform.position = worldPos;
                openingSource.PlayOneShot(openingCue, bank.sfxVolume);
                return;
            }
            AudioClip clip = opening ? bank.doorSlideOpen : bank.doorSlideClose;
            PlaySpatial(clip, worldPos, bank.sfxVolume * 0.85f, opening ? 1.0f : 0.86f);
        }

        public void PlayAccessResult(bool granted)
        {
            if (bank == null || sfxSource == null) return;
            AudioClip clip = granted ? bank.accessGranted : bank.accessDenied;
            if (clip != null) sfxSource.PlayOneShot(clip, bank.sfxVolume);
        }

        public void PlayPickup()
        {
            if (bank == null || bank.pickupItem == null || sfxSource == null) return;
            sfxSource.PlayOneShot(pickupCue != null ? pickupCue : bank.pickupItem, bank.sfxVolume);
        }

        public void PlayBreakerRepair(Vector3 worldPos)
        {
            if (bank == null || bank.breakerRepair == null) return;
            PlaySpatial(bank.breakerRepair, worldPos, bank.sfxVolume);
        }

        public void PlayElectricalSpark(Vector3 worldPos)
        {
            if (bank == null || bank.electricalSpark == null) return;
            PlaySpatial(bank.electricalSpark, worldPos, bank.sfxVolume * 0.45f);
        }

        public void PlayTerminalExecute(bool succeeded)
        {
            if (bank == null || sfxSource == null) return;
            AudioClip clip = succeeded ? bank.terminalExecute : bank.uiError;
            if (clip != null) sfxSource.PlayOneShot(clip, bank.uiVolume * 0.85f);
        }

        public void PlayModuleActivate()
        {
            if (bank == null || bank.moduleActivate == null || sfxSource == null) return;
            sfxSource.PlayOneShot(bank.moduleActivate, bank.sfxVolume);
        }

        public void PlayModuleFaultReset()
        {
            if (bank == null || bank.moduleFaultReset == null || sfxSource == null) return;
            sfxSource.PlayOneShot(bank.moduleFaultReset, bank.sfxVolume);
        }

        public void PlaySynthComplete()
        {
            if (bank == null || bank.synthComplete == null || sfxSource == null) return;
            sfxSource.PlayOneShot(bank.synthComplete, bank.sfxVolume);
        }

        private void PlaySpatial(AudioClip clip, Vector3 worldPos, float volume, float pitch = 1f)
        {
            if (clip == null || spatialPool == null || spatialPool.Length == 0) return;

            AudioSource src = spatialPool[spatialCursor % spatialPool.Length];
            spatialCursor = (spatialCursor + 1) % spatialPool.Length;
            src.transform.position = worldPos;
            src.pitch = pitch;
            src.PlayOneShot(clip, volume);
        }

        // ------------------------------------------------------------------
        // EVENT HUB HANDLERS
        // ------------------------------------------------------------------

        private void HandleItemAdded(ItemChangedEvent evt)
        {
            PlayPickup();
        }

        private void HandleAccessResolved(AccessEvent evt)
        {
            bool granted = evt.Result == GameplayInteractionResult.Success;
            bool scanner = evt.AccessPointId == QuestGameplayIds.MaintenanceWingAccess ||
                           evt.AccessPointId == QuestGameplayIds.ControlRoom;
            if (scanner && granted && bank != null && scannerCue != null && sfxSource != null)
                sfxSource.PlayOneShot(scannerCue, bank.sfxVolume);
            else
                PlayAccessResult(granted);
        }

        private void HandleInteractionCompleted(InteractionEvent evt)
        {
            if (evt.InteractionId == QuestGameplayIds.BreakerPanel && evt.Result == GameplayInteractionResult.Success)
            {
                Vector3 pos = cachedPlayer != null ? cachedPlayer.transform.position : Vector3.zero;
                PlayBreakerRepair(pos);
            }
        }

        private void HandleAccessRoleModified(AccessRoleModifiedEvent evt)
        {
            PlayAccessResult(true);
        }
    }
}
