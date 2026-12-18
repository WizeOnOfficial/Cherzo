using System.Collections.Generic;
using GameDevelopmentProject.Audio;
using GameDevelopmentProject.Quest;
using GameDevelopmentProject.Quest.Uas;
using UnityEngine;

namespace GameDevelopmentProject.VFX
{
    /// <summary>
    /// Event-driven native Unity 6 URP ParticleSystem + dynamic accent Light coordinator for CHERZO,
    /// plus uniform per-wall world-scale UV tiling for architectural wall panels.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CherzoVfxController : MonoBehaviour
    {
        private static readonly int BaseMapSt = Shader.PropertyToID("_BaseMap_ST");

        private GameObject vfxRoot;
        private Material smokeMat;
        private Material sparkMat;
        private Material alphaMat;
        private Material additiveMat;

        private BreakerPanelPrototypeInteraction breaker;
        private ParticleSystem breakerSparks;
        private Light breakerLight;
        private float breakerLightIntensity;
        private float nextSparkBurstTime;

        private UasProgression progression;
        private readonly List<ParticleSystem> pressureSteamVents = new List<ParticleSystem>(2);
        private Light controlRoomAlertLight;
        private int lastSteamModules = -1;

        private ParticleSystem synthMist;
        private ParticleSystem antidoteBeacon;
        private Light synthLight;
        private float synthLightIntensity = 1.8f;
        private Transform antidoteTransform;
        private bool wasAntidoteCrafted;

        private UasLarasInteraction laras;
        private ParticleSystem br7Haze;
        private bool wasLarasRescued;

        private ParticleSystem ambientDust;

        private void Start()
        {
            LoadMaterials();
            ResolveCoplanarWallZFighting();
            ApplyUniformWallTiling();
            CacheTargets();
            BuildParticleSystems();
        }

        private void OnDestroy()
        {
            if (vfxRoot != null)
            {
                Destroy(vfxRoot);
            }
        }

        private void LoadMaterials()
        {
            smokeMat = Resources.Load<Material>("VFX/CherzoParticleSmoke");
            sparkMat = Resources.Load<Material>("VFX/CherzoParticleSpark");
            alphaMat = Resources.Load<Material>("VFX/CherzoParticleAlpha");
            additiveMat = Resources.Load<Material>("VFX/CherzoParticleAdditive");

            Shader fallback = null;
            if (smokeMat == null || sparkMat == null || alphaMat == null || additiveMat == null)
            {
                fallback = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            }

            if (fallback != null)
            {
                if (alphaMat == null) alphaMat = new Material(fallback);
                if (additiveMat == null) additiveMat = new Material(fallback);
                if (smokeMat == null) smokeMat = alphaMat;
                if (sparkMat == null) sparkMat = additiveMat;
            }
        }

        private void ResolveCoplanarWallZFighting()
        {
            MeshRenderer[] renderers = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            var walls = new List<MeshRenderer>(48);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null || mr.sharedMaterial == null) continue;
                if (!mr.sharedMaterial.name.StartsWith("Tembok")) continue;
                if (mr.bounds.size.y <= 1.0f) continue;
                walls.Add(mr);
            }

            // Sort taller walls first, then wider horizontal span so full-height walls always keep priority over door lintels
            walls.Sort((a, b) =>
            {
                Bounds ba = a.bounds;
                Bounds bb = b.bounds;
                int cmpH = bb.size.y.CompareTo(ba.size.y);
                if (cmpH != 0) return cmpH;
                float spanA = Mathf.Max(ba.size.x, ba.size.z);
                float spanB = Mathf.Max(bb.size.x, bb.size.z);
                return spanB.CompareTo(spanA);
            });

            var insetWalls = new HashSet<Transform>();
            for (int i = 0; i < walls.Count; i++)
            {
                MeshRenderer primary = walls[i];
                if (insetWalls.Contains(primary.transform)) continue;

                Bounds pb = primary.bounds;
                int pThin = pb.size.x < pb.size.z ? 0 : 2;

                for (int j = i + 1; j < walls.Count; j++)
                {
                    MeshRenderer secondary = walls[j];
                    if (insetWalls.Contains(secondary.transform)) continue;

                    Bounds sb = secondary.bounds;
                    int sThin = sb.size.x < sb.size.z ? 0 : 2;
                    if (pThin != sThin) continue;

                    float ox = Mathf.Min(pb.max.x, sb.max.x) - Mathf.Max(pb.min.x, sb.min.x);
                    float oy = Mathf.Min(pb.max.y, sb.max.y) - Mathf.Max(pb.min.y, sb.min.y);
                    float oz = Mathf.Min(pb.max.z, sb.max.z) - Mathf.Max(pb.min.z, sb.min.z);
                    if (ox <= 0.005f || oy <= 0.005f || oz <= 0.005f) continue;

                    bool coplanar = Mathf.Abs(pb.min[pThin] - sb.min[pThin]) < 0.015f ||
                                    Mathf.Abs(pb.max[pThin] - sb.max[pThin]) < 0.015f;
                    if (!coplanar) continue;

                    if (TryResolveWorldThinLocalAxis(secondary.transform, pThin, out int localAxis))
                    {
                        Vector3 ls = secondary.transform.localScale;
                        ls[localAxis] = Mathf.Max(0.05f, ls[localAxis] - 0.016f);
                        secondary.transform.localScale = ls;
                        insetWalls.Add(secondary.transform);
                    }
                }
            }

            if (insetWalls.Count > 0)
            {
                Physics.SyncTransforms();
                Debug.Log($"[CherzoVfxController] Resolved coplanar Z-fighting on {insetWalls.Count} wall segment(s).");
            }
        }

        private static bool TryResolveWorldThinLocalAxis(Transform t, int worldAxis, out int localAxis)
        {
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            float best = 0.85f;
            localAxis = -1;
            for (int i = 0; i < 3; i++)
            {
                Vector3 wv = t.TransformVector(axes[i]);
                float mag = wv.magnitude;
                if (mag <= 0.0001f) continue;
                float align = Mathf.Abs(wv[worldAxis]) / mag;
                if (align > best)
                {
                    best = align;
                    localAxis = i;
                }
            }
            return localAxis >= 0;
        }

        private void ApplyUniformWallTiling()
        {
            var block = new MaterialPropertyBlock();
            MeshRenderer[] renderers = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null || mr.sharedMaterial == null) continue;
                if (!mr.sharedMaterial.name.StartsWith("Tembok")) continue;

                Bounds b = mr.bounds;
                float span = Mathf.Max(b.size.x, b.size.z);
                float height = b.size.y;
                float tileX = Mathf.Max(1f, Mathf.Round(span / 2.6f));
                float tileY = height < 2.5f
                    ? Mathf.Clamp(height / 4.0f, 0.35f, 0.65f)
                    : (height > 5.2f ? Mathf.Max(1f, Mathf.Round(height / 3.8f)) : 1f);
                float offsetY = height < 2.5f ? 1f - tileY : 0f;

                mr.GetPropertyBlock(block);
                block.SetVector(BaseMapSt, new Vector4(tileX, tileY, 0f, offsetY));
                mr.SetPropertyBlock(block);
            }
        }

        private void CacheTargets()
        {
            breaker = FindFirstObjectByType<BreakerPanelPrototypeInteraction>();
            progression = FindFirstObjectByType<UasProgression>();
            laras = FindFirstObjectByType<UasLarasInteraction>();
            antidoteTransform = progression != null ? progression.AntidoteTransform : null;
        }

        private void BuildParticleSystems()
        {
            vfxRoot = new GameObject("CherzoVfxRoot");

            if (breaker != null)
            {
                Vector3 bPos = breaker.transform.position + Vector3.up * 0.25f;
                Vector3 outward = ResolveOpenOutwardDirection(bPos, breaker.transform.forward);
                breakerSparks = CreateBreakerSparks(bPos + outward * 0.14f, outward);
                breakerLight = CreateAccentLight("Light_BreakerSpark", bPos + outward * 0.30f, new Color(0.75f, 0.88f, 1f), 0f, 3.2f);
                nextSparkBurstTime = Time.time + 0.6f;
            }

            Transform machineryAnchor = FindStationTransform(UasStation.MachineryPanel);
            Transform gaugeAnchor = FindStationTransform(UasStation.Gauge);
            if (machineryAnchor != null)
            {
                pressureSteamVents.Add(CreatePressureSteam("VFX_CriticalPressureSteam_Panel", machineryAnchor.position + Vector3.up * 0.55f));
            }
            if (gaugeAnchor != null)
            {
                pressureSteamVents.Add(CreatePressureSteam("VFX_CriticalPressureSteam_Gauge", gaugeAnchor.position + Vector3.up * 0.35f));
            }

            Transform alertAnchor = machineryAnchor ?? gaugeAnchor;
            if (alertAnchor != null)
            {
                // Keep the lamp above and in front of the cabinet, away from the indicator glass.
                Vector3 lampPosition = alertAnchor.position + Vector3.up * 1.4f;
                if (machineryAnchor != null)
                    lampPosition += Vector3.up * 0.75f - machineryAnchor.right * 0.72f;
                controlRoomAlertLight = CreateAccentLight("Light_ControlRoomStatus", lampPosition, new Color(0.95f, 0.22f, 0.18f), 0f, 9.5f);
            }

            Transform synthAnchor = FindStationTransform(UasStation.Synthesizer);
            if (synthAnchor != null)
            {
                Vector3 sPos = synthAnchor.position + Vector3.up * 0.45f;
                synthMist = CreateSynthesizerMist(sPos);
                synthLight = CreateAccentLight("Light_SynthesizerCyan", sPos + Vector3.up * 0.45f, new Color(0.35f, 0.82f, 0.90f), 1.8f, 4.5f);
            }

            if (antidoteTransform != null)
            {
                antidoteBeacon = CreateAntidoteBeacon(antidoteTransform.position + Vector3.up * 0.14f);
            }

            if (laras != null)
            {
                br7Haze = CreateBr7Haze(laras.transform.position + Vector3.up * 0.9f);
            }

            Vector3 initialCam = Camera.main != null ? Camera.main.transform.position : Vector3.up * 2f;
            ambientDust = CreateAmbientDust(initialCam);
        }

        private Transform FindStationTransform(UasStation targetType)
        {
            var stations = FindObjectsByType<UasStationInteraction>(FindObjectsSortMode.None);
            for (int i = 0; i < stations.Length; i++)
            {
                if (stations[i] != null && stations[i].StationType == targetType)
                {
                    return stations[i].transform;
                }
            }
            return null;
        }

        private void Update()
        {
            UpdateBreakerSparks();
            UpdatePressureSteamAndAlertLight();
            UpdateSynthesizerAndAntidote();
            UpdateBr7Haze();
            UpdateAmbientDust();
        }

        private void UpdateBreakerSparks()
        {
            if (breakerLight != null && breakerLightIntensity > 0f)
            {
                breakerLightIntensity = Mathf.MoveTowards(breakerLightIntensity, 0f, Time.deltaTime * 18f);
                breakerLight.intensity = breakerLightIntensity;
            }

            if (breakerSparks == null || breaker == null) return;
            if (breaker.HasRepairedElectricalShort || Time.timeScale <= 0.05f) return;

            if (Time.time >= nextSparkBurstTime)
            {
                nextSparkBurstTime = Time.time + Random.Range(0.9f, 2.1f);
                breakerSparks.Emit(Random.Range(10, 19));

                breakerLightIntensity = 2.6f;
                if (breakerLight != null) breakerLight.intensity = breakerLightIntensity;

                Camera cam = Camera.main;
                if (cam != null && (cam.transform.position - breakerSparks.transform.position).sqrMagnitude <= 100f)
                {
                    CherzoAudioManager.Instance?.PlayElectricalSpark(breakerSparks.transform.position);
                }
            }
        }

        private void UpdatePressureSteamAndAlertLight()
        {
            if (progression == null) return;

            int active = progression.ActiveModules;
            bool inHazardPhase = (int)progression.Phase >= (int)UasPhase.Evidence && !progression.FacilityStabilized;
            int effectiveLevel = inHazardPhase ? Mathf.Clamp(3 - active, 0, 3) : 0;

            if (effectiveLevel != lastSteamModules)
            {
                lastSteamModules = effectiveLevel;
                float rate = effectiveLevel switch
                {
                    3 => 32f,
                    2 => 20f,
                    1 => 10f,
                    _ => 0f
                };

                for (int i = 0; i < pressureSteamVents.Count; i++)
                {
                    if (pressureSteamVents[i] == null) continue;
                    var emission = pressureSteamVents[i].emission;
                    emission.rateOverTime = rate;
                }
            }

            if (controlRoomAlertLight != null)
            {
                if ((int)progression.Phase < (int)UasPhase.Evidence)
                {
                    controlRoomAlertLight.intensity = 0f;
                }
                else if (progression.FacilityStabilized)
                {
                    controlRoomAlertLight.color = new Color(0.42f, 0.85f, 0.58f);
                    controlRoomAlertLight.intensity = 1.3f;
                    controlRoomAlertLight.range = 6.5f;
                }
                else
                {
                    controlRoomAlertLight.color = new Color(0.92f, 0.20f, 0.18f);
                    controlRoomAlertLight.range = 9.5f;
                    controlRoomAlertLight.intensity = Mathf.Lerp(0.8f, 3.0f, 0.5f + 0.5f * Mathf.Sin(Time.time * 3.8f));
                }
            }
        }

        private void UpdateSynthesizerAndAntidote()
        {
            if (progression == null) return;

            if (synthMist != null)
            {
                bool inCraft = progression.Phase == UasPhase.Craft && !progression.AntidoteCrafted;
                var emission = synthMist.emission;
                emission.rateOverTime = inCraft ? 14f : 0f;

                if (progression.AntidoteCrafted && !wasAntidoteCrafted)
                {
                    wasAntidoteCrafted = true;
                    synthMist.Emit(40);
                    synthLightIntensity = 4.2f;
                }
            }

            if (synthLight != null)
            {
                bool activeLab = (int)progression.Phase >= (int)UasPhase.Report;
                float target = activeLab ? 1.8f : 0.6f;
                synthLightIntensity = Mathf.MoveTowards(synthLightIntensity, target, Time.deltaTime * 2.5f);
                synthLight.intensity = synthLightIntensity;
            }

            if (antidoteBeacon != null && antidoteTransform != null)
            {
                antidoteBeacon.transform.position = antidoteTransform.position + Vector3.up * 0.14f;
                bool showBeacon = antidoteTransform.gameObject.activeInHierarchy && !progression.HasItem(UasQuestItem.Antidote);
                var emission = antidoteBeacon.emission;
                emission.rateOverTime = showBeacon ? 16f : 0f;
            }
        }

        private void UpdateBr7Haze()
        {
            if (br7Haze == null || laras == null || progression == null) return;

            br7Haze.transform.position = laras.transform.position + Vector3.up * 0.48f;
            // The resolving overlay pauses game time before the actual contact cue.
            var main = br7Haze.main;
            bool resolving = progression.Phase == UasPhase.Ending;
            if (main.useUnscaledTime != resolving) main.useUnscaledTime = resolving;
            bool rescued = laras.DeliveryStarted || progression.Phase == UasPhase.Completed;
            if (rescued && !wasLarasRescued)
            {
                wasLarasRescued = true;
                var emission = br7Haze.emission;
                emission.rateOverTime = 0f;
                return;
            }

            if (!rescued)
            {
                bool visiblePhase = (int)progression.Phase >= (int)UasPhase.Evidence;
                var emission = br7Haze.emission;
                emission.rateOverTime = visiblePhase ? 5f : 0f;
            }
        }

        private void UpdateAmbientDust()
        {
            if (ambientDust == null) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 fwd = cam.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.001f) fwd.Normalize();
            else fwd = Vector3.forward;

            float offset = Physics.Raycast(cam.transform.position, fwd, out RaycastHit hit, 1.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0.25f, hit.distance * 0.45f)
                : 1.1f;

            Vector3 pos = cam.transform.position + fwd * offset;
            pos.y = Mathf.Clamp(cam.transform.position.y + 0.15f, 1.1f, 3.1f);
            ambientDust.transform.position = pos;
        }

        // ------------------------------------------------------------------
        // NATIVE URP BUILDERS
        // ------------------------------------------------------------------

        private static void ConfigureWorldCollision(
            ParticleSystem ps,
            float bounce,
            float dampen,
            float lifetimeLoss,
            float radiusScale)
        {
            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.collidesWith = Physics.DefaultRaycastLayers;
            collision.enableDynamicColliders = false;
            collision.quality = ParticleSystemCollisionQuality.Medium;
            collision.bounce = bounce;
            collision.dampen = dampen;
            collision.lifetimeLoss = lifetimeLoss;
            collision.radiusScale = radiusScale;
        }

        private static Vector3 ResolveOpenOutwardDirection(Vector3 origin, Vector3 fallbackForward)
        {
            Vector3 primary = fallbackForward;
            primary.y = 0f;
            if (primary.sqrMagnitude > 0.001f) primary.Normalize();
            else primary = Vector3.forward;

            Vector3[] candidates =
            {
                primary,
                -primary,
                Vector3.right,
                Vector3.left,
                Vector3.forward,
                Vector3.back
            };

            Vector3 bestDir = primary;
            float bestDist = -1f;
            for (int i = 0; i < candidates.Length; i++)
            {
                Vector3 dir = candidates[i];
                float dist = Physics.Raycast(origin, dir, out RaycastHit hit, 2.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    ? hit.distance
                    : 2.0f;

                if (dist > bestDist)
                {
                    bestDist = dist;
                    bestDir = dir;
                }

                if (dist >= 1.99f && i == 0)
                {
                    return dir;
                }
            }

            return bestDir;
        }

        private Light CreateAccentLight(string lightName, Vector3 worldPos, Color color, float intensity, float range)
        {
            var go = new GameObject(lightName);
            go.transform.SetParent(vfxRoot.transform, false);
            go.transform.position = worldPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        private ParticleSystem CreateSystem(
            string psName,
            Vector3 worldPos,
            Material mat,
            int maxParticles,
            bool worldSpace,
            ParticleSystemRenderMode renderMode = ParticleSystemRenderMode.Billboard)
        {
            var go = new GameObject(psName);
            go.transform.SetParent(vfxRoot.transform, false);
            go.transform.position = worldPos;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.maxParticles = maxParticles;
            main.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = renderMode;
            if (mat != null) renderer.sharedMaterial = mat;

            return ps;
        }

        private ParticleSystem CreateBreakerSparks(Vector3 pos, Vector3 outward)
        {
            ParticleSystem ps = CreateSystem("VFX_ElectricalShortSparks", pos, sparkMat, 60, true, ParticleSystemRenderMode.Stretch);
            ps.transform.rotation = Quaternion.LookRotation(outward);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.velocityScale = 0.08f;
            renderer.lengthScale = 2.2f;

            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.10f);
            main.gravityModifier = 0.9f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.80f, 0.32f, 1f),
                new Color(0.55f, 0.90f, 1f, 1f));

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 45f;
            shape.radius = 0.08f;

            var colOverLifetime = ps.colorOverLifetime;
            colOverLifetime.enabled = true;
            colOverLifetime.color = CreateFadeOutGradient(Color.white);

            ConfigureWorldCollision(ps, 0.42f, 0.35f, 0.15f, 0.25f);

            ps.Play();
            return ps;
        }

        private ParticleSystem CreatePressureSteam(string name, Vector3 pos)
        {
            ParticleSystem ps = CreateSystem(name, pos, smokeMat, 95, true);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.10f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.36f, 0.75f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.92f, 0.88f, 0.82f, 0.48f);

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = 0.22f;
            ps.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

            var rotOverLifetime = ps.rotationOverLifetime;
            rotOverLifetime.enabled = true;
            rotOverLifetime.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 2.1f));

            var colOverLifetime = ps.colorOverLifetime;
            colOverLifetime.enabled = true;
            colOverLifetime.color = CreateBellAlphaGradient(Color.white);

            ConfigureWorldCollision(ps, 0.04f, 0.72f, 0.45f, 0.35f);

            ps.Play();
            return ps;
        }

        private ParticleSystem CreateSynthesizerMist(Vector3 pos)
        {
            ParticleSystem ps = CreateSystem("VFX_SynthesizerMist", pos, smokeMat, 65, true);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.30f, 0.75f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.52f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.349f, 0.80f, 0.88f, 0.68f);

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.22f;
            ps.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

            var colOverLifetime = ps.colorOverLifetime;
            colOverLifetime.enabled = true;
            colOverLifetime.color = CreateBellAlphaGradient(Color.white);

            ConfigureWorldCollision(ps, 0.04f, 0.72f, 0.45f, 0.35f);

            ps.Play();
            return ps;
        }

        private ParticleSystem CreateAntidoteBeacon(Vector3 pos)
        {
            ParticleSystem ps = CreateSystem("VFX_AntidoteBeacon", pos, sparkMat ?? additiveMat, 35, false);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.18f);
            main.startColor = new Color(0.42f, 0.96f, 0.92f, 0.92f);

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.14f;

            var colOverLifetime = ps.colorOverLifetime;
            colOverLifetime.enabled = true;
            colOverLifetime.color = CreateBellAlphaGradient(Color.white);

            ps.Play();
            return ps;
        }

        private ParticleSystem CreateBr7Haze(Vector3 pos)
        {
            ParticleSystem ps = CreateSystem("VFX_BR7HazardHaze", pos, smokeMat, 55, true);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.20f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.52f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.56f, 0.18f, 0.13f, 0.16f);

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.55f;

            var rotOverLifetime = ps.rotationOverLifetime;
            rotOverLifetime.enabled = true;
            rotOverLifetime.z = new ParticleSystem.MinMaxCurve(-0.45f, 0.45f);

            var colOverLifetime = ps.colorOverLifetime;
            colOverLifetime.enabled = true;
            colOverLifetime.color = CreateBellAlphaGradient(Color.white);

            ConfigureWorldCollision(ps, 0.04f, 0.72f, 0.45f, 0.35f);

            ps.Play();
            return ps;
        }

        private ParticleSystem CreateAmbientDust(Vector3 pos)
        {
            ParticleSystem ps = CreateSystem("VFX_AmbientFacilityDust", pos, alphaMat, 32, true);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.8f, 4.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.07f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.026f);
            main.startColor = new Color(0.76f, 0.84f, 0.86f, 0.22f);

            var emission = ps.emission;
            emission.rateOverTime = 8f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2.8f, 1.5f, 2.8f);

            var colOverLifetime = ps.colorOverLifetime;
            colOverLifetime.enabled = true;
            colOverLifetime.color = CreateBellAlphaGradient(Color.white);

            ConfigureWorldCollision(ps, 0f, 1f, 1.0f, 0.4f);

            ps.Play();
            return ps;
        }

        private static ParticleSystem.MinMaxGradient CreateFadeOutGradient(Color baseColor)
        {
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(baseColor, 0f), new GradientColorKey(baseColor, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(grad);
        }

        private static ParticleSystem.MinMaxGradient CreateBellAlphaGradient(Color baseColor)
        {
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(baseColor, 0f), new GradientColorKey(baseColor, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.28f),
                    new GradientAlphaKey(0.85f, 0.68f),
                    new GradientAlphaKey(0f, 1f)
                });
            return new ParticleSystem.MinMaxGradient(grad);
        }
    }
}
