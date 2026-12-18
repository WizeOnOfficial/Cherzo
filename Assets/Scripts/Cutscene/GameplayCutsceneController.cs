using System;
using System.Collections.Generic;
using GameDevelopmentProject.Animation;
using GameDevelopmentProject.Quest.Uas;
using Unity.Cinemachine;
using UnityEngine;

namespace GameDevelopmentProject.Cutscene
{
    internal enum GameplayShot { CardScan, PowerRestored, Machinery, Encounter, Rescue, ScannerInspection, HardwareConnection }

    [DisallowMultipleComponent]
    public sealed class GameplayCutsceneController : MonoBehaviour
    {
        private readonly RaycastHit[] obstacles = new RaycastHit[32];
        private readonly List<Canvas> hiddenCanvases = new();
        private readonly List<Renderer> hiddenRenderers = new();
        private readonly List<Behaviour> suspended = new();
        private CinemachineBrain brain;
        private Camera output;
        private Transform actor;
        private Transform subject;
        private SlidingDoorController door;
        private GameplayShot shot;
        private Action cue;
        private Light accent;
        private Light fill;
        private CutsceneGesture gesture;
        private UasLarasInteraction laras;
        private Vector3 deliveryPoint;
        private MaintenanceDisplay display;
        private bool keepNote;
        private bool rereading;
        private Transform handle;
        private Vector3 handleStart;
        private Vector3 serviceContact;
        private bool IsServiceShot => shot == GameplayShot.PowerRestored ||
            shot == GameplayShot.ScannerInspection || shot == GameplayShot.HardwareConnection;
        private float cameraSide;
        private CardScanApproach scanApproach;
        private Vector3 focus;
        private Vector3 doorFocus;
        private Vector3 forward;
        private Vector3 side;
        private Pose originalView;
        private float originalFov;
        private float elapsed;
        private float duration;
        private float cueTime;
        private float returnTime;
        private bool hasView;

        internal bool Playing { get; private set; }

        internal bool Play(GameplayShot kind, InteractionController source, Transform target,
            Action onCue = null, SlidingDoorController revealDoor = null, Transform device = null,
            MaintenanceDisplay mountedNote = null)
        {
            if (Playing || !isActiveAndEnabled || source == null || target == null) return false;
            output = Camera.main;
            if (output == null || !output.TryGetComponent(out brain) || !brain.isActiveAndEnabled) return false;

            var player = source.GetComponentInParent<PlayerInputScript>();
            if (player == null || !player.TryGetComponent(out PickUpController pickup)) return false;
            var held = pickup.CurrentPickup as Component;
            if (kind == GameplayShot.CardScan && (held == null || revealDoor == null)) return false;

            shot = kind;
            actor = player.transform;
            subject = target;
            door = revealDoor;
            elapsed = 0f;
            returnTime = 0f;
            (duration, cueTime) = kind switch
            {
                GameplayShot.CardScan => (3.5f, 1.45f),
                GameplayShot.ScannerInspection => (2.5f, 1.45f),
                GameplayShot.PowerRestored => (3.2f, 1.65f),
                GameplayShot.HardwareConnection => (3.1f, 1.52f),
                GameplayShot.Machinery => (3.4f, 1.7f),
                GameplayShot.Encounter => (4.5f, 3f),
                _ => (4.6f, 1.6f)
            };

            Playing = true;
            try
            {
                focus = GetTargetPoint(target);
                forward = Vector3.ProjectOnPlane(focus - actor.position, Vector3.up).normalized;
                if (forward.sqrMagnitude < 0.5f) forward = actor.forward;
                if (kind == GameplayShot.CardScan)
                {
                    Vector3 normal = Vector3.ProjectOnPlane(target.forward, Vector3.up);
                    if (normal.sqrMagnitude > 0.001f) forward = normal.normalized;
                    if (Vector3.Dot(focus - actor.position, forward) < 0f) forward = -forward;
                    focus = ReaderContact(target, forward);
                    scanApproach = new CardScanApproach(player, target, focus, forward);
                }
                if (kind == GameplayShot.PowerRestored || kind == GameplayShot.Machinery)
                {
                    // SwitchListrik is mounted on its local Y axis. The console faces local -X.
                    Vector3 normal = kind == GameplayShot.PowerRestored ? -target.up : target.right;
                    normal = Vector3.ProjectOnPlane(normal, Vector3.up);
                    if (normal.sqrMagnitude > 0.001f)
                        forward = Vector3.Dot(normal, forward) < 0f ? -normal.normalized : normal.normalized;
                }
                side = Vector3.Cross(Vector3.up, forward);
                keepNote = kind == GameplayShot.ScannerInspection && mountedNote != null;
                rereading = keepNote && mountedNote.IsMounted;
                if (rereading) cueTime = 0f;
                if (IsServiceShot) PrepareServiceShot(mountedNote);
                if (kind == GameplayShot.Encounter || kind == GameplayShot.Rescue)
                {
                    laras = target.GetComponent<UasLarasInteraction>();
                    UpdateLarasPose();
                    cameraSide = 1f;
                    if (kind == GameplayShot.Rescue)
                    {
                        Vector3 offset = Vector3.up * 0.28f - forward * 0.6f;
                        float right = Clearance(focus, side * 1.6f + offset);
                        float left = Clearance(focus, -side * 1.6f + offset);
                        if (right < 1.15f && left > right + 0.2f) cameraSide = -1f;
                    }
                }
                if (door != null) doorFocus = door.transform.position;

                Suspend(player);
                Suspend(source);
                Suspend(pickup);
                Suspend(FindFirstObjectByType<InventoryUI>());
                foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                {
                    if (!canvas.enabled || !canvas.isRootCanvas || canvas.renderMode == RenderMode.WorldSpace) continue;
                    hiddenCanvases.Add(canvas);
                    canvas.enabled = false;
                }
                if (held != null)
                {
                    foreach (var renderer in held.GetComponentsInChildren<Renderer>())
                    {
                        if (!renderer.enabled) continue;
                        hiddenRenderers.Add(renderer);
                        renderer.enabled = false;
                    }
                }

                if (kind == GameplayShot.PowerRestored || kind == GameplayShot.HardwareConnection)
                    gesture = new CutsceneGesture(player.GetComponentInChildren<Animator>(), null, false, true);
                if (kind == GameplayShot.CardScan || kind == GameplayShot.Rescue)
                {
                    Transform model = kind == GameplayShot.CardScan ? held.transform : device;
                    gesture = new CutsceneGesture(player.GetComponentInChildren<Animator>(), model, kind == GameplayShot.CardScan);
                }
                accent = new GameObject("Interaction Highlight").AddComponent<Light>();
                accent.transform.SetParent(transform, false);
                accent.transform.position = focus - forward * 0.28f + Vector3.up * 0.14f;
                accent.range = laras != null ? 1.8f : 0.62f;
                accent.intensity = 0f;
                fill = new GameObject("Cinematic Rim Light").AddComponent<Light>();
                fill.transform.SetParent(transform, false);
                fill.color = new Color(0.83f, 0.9f, 1f);
                fill.range = 3f;
                fill.intensity = 0f;
                CinemachineCore.CameraUpdatedEvent.AddListener(FrameCamera);
                cue = onCue;
                return true;
            }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                Finish();
                return false;
            }
        }

        private void PrepareServiceShot(MaintenanceDisplay mountedNote)
        {
            bool breaker = shot == GameplayShot.PowerRestored;
            bool scanner = shot == GameplayShot.ScannerInspection;
            if (!breaker)
            {
                // The server console extends along local -X. Its interaction box is at floor level.
                Vector3 axis = scanner ? subject.forward : subject.right;
                Vector3 normal = Vector3.ProjectOnPlane(axis, Vector3.up);
                if (normal.sqrMagnitude > 0.001f) forward = normal.normalized;
                side = Vector3.Cross(Vector3.up, forward);
            }

            serviceContact = focus;
            if (scanner && subject.parent != null)
                serviceContact = MaintenanceDisplay.NotePoint(subject, forward);
            if (!scanner && !breaker)
            {
                focus = MaintenanceDisplay.LinkPoint(subject);
                serviceContact = focus + side * 0.1104f;
                return;
            }
            if (breaker)
            {
                foreach (var mesh in subject.GetComponentsInChildren<MeshRenderer>())
                {
                    if (mesh.name != "handle") continue;
                    Bounds bounds = mesh.bounds;
                    float depth = Mathf.Abs(forward.x) * bounds.extents.x + Mathf.Abs(forward.z) * bounds.extents.z;
                    serviceContact = bounds.center - forward * (depth + 0.012f);
                    // The horizontal bar sits near the top of the sliding frame.
                    serviceContact += Vector3.up * (bounds.extents.y * 0.78f);
                    if (mesh.transform != subject && mesh.GetComponentInChildren<Collider>() == null)
                    {
                        handle = mesh.transform;
                        handleStart = handle.position;
                    }
                    break;
                }
            }
            focus = breaker ? serviceContact - Vector3.up * 0.08f : serviceContact;
            if (breaker) return;
            display = keepNote ? mountedNote : new MaintenanceDisplay();
            if (rereading) return;
            display.Mount(serviceContact, forward, scanner);
            if (keepNote) display.AttachTo(subject);
        }

        private float Clearance(Vector3 origin, Vector3 ray)
        {
            float distance = ray.magnitude;
            int hits = Physics.SphereCastNonAlloc(origin, 0.12f, ray.normalized, obstacles, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                var hit = obstacles[i];
                if (hit.transform.IsChildOf(actor) || hit.transform.IsChildOf(subject) ||
                    (door != null && hit.transform.IsChildOf(door.transform)) || hit.distance < 0.05f) continue;
                distance = Mathf.Min(distance, hit.distance);
            }
            return distance;
        }

        private void UpdateLarasPose()
        {
            if (laras == null) return;
            bool delivery = shot == GameplayShot.Rescue;
            Vector3 surface = laras.PoseForCamera(-forward, elapsed, cueTime, delivery);
            if (delivery && elapsed <= cueTime + 0.55f) deliveryPoint = surface;
            focus = delivery ? deliveryPoint : subject.position + Vector3.up * 1.12f;
        }

        private static Vector3 ReaderContact(Transform target, Vector3 facing)
        {
            // The interaction volume can extend well beyond the physical reader.
            var meshes = target.GetComponentsInChildren<MeshRenderer>();
            if (meshes.Length == 0) return GetTargetPoint(target);
            Bounds reader = meshes[0].bounds;
            foreach (var mesh in meshes) reader.Encapsulate(mesh.bounds);
            float depth = Mathf.Abs(facing.x) * reader.extents.x + Mathf.Abs(facing.z) * reader.extents.z;
            return reader.center - facing * (depth + 0.012f) - Vector3.up * 0.025f;
        }

        private static Vector3 GetTargetPoint(Transform target)
        {
            if (target.TryGetComponent(out Collider hitbox)) return hitbox.bounds.center;
            var child = target.GetComponentInChildren<Collider>();
            return child != null ? child.bounds.center : target.position;
        }

        private void Suspend(Behaviour behaviour)
        {
            if (behaviour == null || !behaviour.enabled) return;
            suspended.Add(behaviour);
            behaviour.enabled = false;
        }

        private void Update()
        {
            if (!Playing) return;
            // Keep the scan cue behind the physical approach even after a rendering stall.
            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            elapsed += delta;
            if (actor == null || subject == null || brain == null || !brain.isActiveAndEnabled ||
                output == null || !output.isActiveAndEnabled || accent == null || fill == null)
            {
                Finish();
                return;
            }
            UpdateLarasPose();
            if (elapsed >= cueTime && cue != null)
            {
                try
                {
                    if (shot == GameplayShot.ScannerInspection && display.Reading())
                    {
                        elapsed = cueTime;
                        return;
                    }
                    FireCue();
                    if (rereading)
                    {
                        Finish();
                        return;
                    }
                }
                catch (Exception error)
                {
                    Debug.LogException(error, this);
                    Finish();
                    return;
                }
            }
            if (!Playing) return;

            float pulse = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - cueTime) * 6f));
            accent.color = shot == GameplayShot.Encounter ? new Color(1f, 0.18f, 0.06f) : new Color(0.19f, 1f, 0.65f);
            float fade = Mathf.Clamp01(elapsed * 3f) * Mathf.Clamp01(duration - elapsed);
            // Keep the confirmation glow close to the panel instead of washing the wall.
            accent.intensity = pulse * fade * 0.055f;
            if (shot == GameplayShot.HardwareConnection)
            {
                accent.color = Color.Lerp(new Color(0.24f, 0.66f, 0.8f), accent.color, pulse);
                accent.intensity = fade * 0.11f;
            }
            if (shot == GameplayShot.CardScan)
            {
                accent.color = Color.Lerp(new Color(0.32f, 0.61f, 0.76f), accent.color, pulse);
                accent.intensity = fade * Mathf.Lerp(0.035f, 0.065f, pulse);
            }
            fill.transform.position = focus - forward * 0.9f + side * 0.85f + Vector3.up * 0.35f;
            if (shot == GameplayShot.CardScan)
            {
                fill.transform.position = actor.position + Vector3.up * 1.62f + side * 0.54f - forward * 0.24f;
            }
            fill.color = new Color(0.50f, 0.74f, 0.82f);
            fill.range = 1.55f;
            fill.intensity = fade * (shot == GameplayShot.CardScan ? 0.24f : 0.10f);
            if (laras != null)
            {
                fill.range = 3f;
                fill.color = new Color(0.83f, 0.9f, 1f);
                bool delivery = shot == GameplayShot.Rescue;
                float response = Mathf.Exp(-Mathf.Pow((elapsed - cueTime) * 3f, 2f));
                accent.transform.position = delivery
                    ? focus - forward * 0.19f + side * 0.14f + Vector3.up * 0.12f
                    : focus + forward * 0.80f - side * 0.65f + Vector3.up * 0.65f;
                accent.color = delivery ? new Color(0.24f, 1f, 0.79f) : new Color(1f, 0.32f, 0.15f);
                accent.intensity = fade * (delivery ? response * 0.21f : 3.8f + response);
                fill.transform.position = focus - forward * 1.12f + side * 0.66f + Vector3.up * 0.82f;
                fill.intensity = Mathf.Lerp(0.35f, 1f, fade) * (delivery ? 2.3f : 6.3f);
            }
            if (elapsed < duration - 0.5f) return;

            // Let the actual slide finish, with a bounded fallback for an interrupted door.
            if (door != null && !door.IsOpen && elapsed < duration + 2f) return;
            returnTime += delta;
            if (returnTime >= 0.5f) Finish();
        }

        private void FixedUpdate()
        {
            if (Playing && scanApproach != null) scanApproach.Step();
        }

        private void LateUpdate()
        {
            if (!Playing || gesture == null || actor == null) return;
            const float approachTime = 0.72f;
            // An obstacle may have stopped the body. Keep the reader shot and the accepted
            // access cue without reaching through geometry or displacing a detached card.
            if (scanApproach != null && elapsed >= approachTime && !scanApproach.InPosition)
            {
                gesture.Restore();
                gesture = null;
                return;
            }
            float start = shot == GameplayShot.CardScan ? approachTime : 0.35f;
            float contact = cueTime - (handle != null ? 0.48f :
                shot == GameplayShot.HardwareConnection ? 0.23f : 0.12f);
            float reach = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, contact, elapsed));
            reach *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(cueTime + 0.4f, cueTime + 1.2f, elapsed));
            Vector3 target = IsServiceShot ? serviceContact : focus;
            if (shot == GameplayShot.HardwareConnection)
            {
                // Approach the switch, press at the cue, then lift away before lowering the arm.
                float press = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(cueTime - 0.23f, cueTime, elapsed));
                float release = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(cueTime + 0.10f, cueTime + 0.40f, elapsed));
                target -= forward * (0.055f * (1f - press) + 0.09f * release);
            }
            if (handle != null)
            {
                float pull = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(cueTime - 0.38f, cueTime, elapsed));
                Vector3 offset = Vector3.down * (0.16f * pull);
                handle.position = handleStart + offset;
                target += offset;
                float release = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(cueTime + 0.14f, cueTime + 0.4f, elapsed));
                target += (Vector3.up * 0.045f - forward * 0.085f) * release;
            }
            gesture.Pose(actor, target, forward, reach, shot == GameplayShot.PowerRestored);
        }

        // Use the final Cinemachine pose each frame so FPS aim and camera noise stay intact.
        private void FrameCamera(CinemachineBrain updated)
        {
            if (!Playing || rereading || brain != updated || output == null || actor == null) return;
            var cameraTransform = output.transform;
            originalView = new Pose(cameraTransform.position, cameraTransform.rotation);
            originalFov = output.fieldOfView;
            hasView = true;
            float blend = Mathf.SmoothStep(0f, 1f, elapsed / 0.45f) * (1f - Mathf.SmoothStep(0f, 1f, returnTime / 0.5f));
            float progress = Mathf.Clamp01(elapsed / duration);
            Vector3 eye = originalView.position;
            Vector3 lookAt = focus;
            Vector3 position = eye + side * 0.75f - forward * 0.68f + Vector3.up * 0.28f;
            if (shot == GameplayShot.Encounter)
            {
                // A direct cut keeps the viewpoint inside the containment bay.
                blend = 1f;
                float reveal = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.80f, progress));
                lookAt = focus + Vector3.up * Mathf.Lerp(-0.15f, 0.18f, reveal);
                position = focus - forward * Mathf.Lerp(3.15f, 2.14f, reveal)
                    + side * Mathf.Lerp(0.95f, 0.32f, reveal) + Vector3.up * Mathf.Lerp(-0.43f, 0.09f, reveal);
            }
            else if (IsServiceShot)
            {
                float approach = Mathf.SmoothStep(0f, 1f, elapsed / cueTime);
                float release = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(cueTime, duration - 0.5f, elapsed));
                if (shot == GameplayShot.ScannerInspection)
                {
                    lookAt += Vector3.up * (0.16f * (1f - approach));
                    position = lookAt - forward * Mathf.Lerp(0.75f, 0.36f, approach)
                        + side * Mathf.Lerp(0.26f, 0.045f, approach);
                }
                else
                {
                    bool breaker = shot == GameplayShot.PowerRestored;
                    lookAt += Vector3.up * (breaker ? 0.07f - 0.12f * approach : 0f);
                    position = lookAt - forward * (0.78f - 0.26f * approach + 0.28f * release)
                        + side * (breaker ? 0.54f : 0.32f) + Vector3.up * (breaker ? 0.13f : 0.08f);
                }
            }
            else if (door != null)
            {
                if (shot == GameplayShot.Machinery)
                {
                    // Show all three indicators before cutting to the remote lab door.
                    float sweep = Mathf.SmoothStep(0f, 1f, elapsed / cueTime);
                    lookAt = focus + Vector3.up * 0.11f + side * Mathf.Lerp(0.18f, -0.12f, sweep);
                    position = focus - forward * 1.09f + side * Mathf.Lerp(0.38f, 0.18f, sweep)
                        + Vector3.up * 0.21f;
                    if (elapsed >= cueTime)
                    {
                        Vector3 approach = Vector3.ProjectOnPlane(focus - doorFocus, Vector3.up).normalized;
                        float reveal = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(cueTime, duration, elapsed));
                        position = doorFocus + approach * Mathf.Lerp(2.95f, 2.60f, reveal) + Vector3.up * 0.18f;
                        lookAt = doorFocus;
                        blend = 1f;
                    }
                }
                else
                {
                    // Hold on the actual reader through validation, then follow the opening door.
                    float pan = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(cueTime + 0.12f, cueTime + 1.24f, elapsed));
                    Vector3 scan = focus - forward * 0.16f - side * 0.06f;
                    lookAt = Vector3.Lerp(scan, doorFocus, pan);
                    Vector3 closeUp = scan + side * 0.74f - forward * 0.64f + Vector3.up * 0.12f;
                    Vector3 wide = focus + side * 0.28f - forward * 1.72f + Vector3.up * 0.34f;
                    if (gesture == null)
                    {
                        lookAt = Vector3.Lerp(focus, doorFocus, pan);
                        closeUp = focus - forward * 0.38f + side * 0.10f;
                    }
                    position = Vector3.Lerp(closeUp, wide, pan);
                }
            }
            else if (shot == GameplayShot.Rescue)
            {
                // Cut to the applicator, then widen as the arm withdraws.
                blend = 1f;
                float release = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(cueTime + 0.4f, duration, elapsed));
                float approach = Mathf.SmoothStep(0f, 1f, elapsed / cueTime);
                lookAt = focus - forward * (0.11f * (1f - release)) + Vector3.up * (release * 0.14f);
                position = lookAt + side * cameraSide * (1.28f - 0.44f * approach + 0.99f * release)
                    - forward * (0.37f + 0.40f * release) + Vector3.up * (0.23f + release * 0.12f);
            }

            Vector3 ray = position - lookAt;
            if (ray.sqrMagnitude < 0.01f) return;
            float distance = Clearance(lookAt, ray);
            position = lookAt + ray.normalized * distance;
            var rotation = Quaternion.LookRotation(lookAt - position);
            cameraTransform.SetPositionAndRotation(Vector3.Lerp(eye, position, blend),
                Quaternion.Slerp(originalView.rotation, rotation, blend));
            output.fieldOfView = Mathf.Lerp(originalFov, shot == GameplayShot.Encounter ? 46f : 55f, blend);
        }

        private void FireCue()
        {
            var action = cue;
            cue = null;
            action?.Invoke();
        }

        private void OnDisable() => Finish();

        private void Finish()
        {
            if (!Playing) return;
            Playing = false;
            CinemachineCore.CameraUpdatedEvent.RemoveListener(FrameCamera);
            if (output != null && hasView)
            {
                output.transform.SetPositionAndRotation(originalView.position, originalView.rotation);
                output.fieldOfView = originalFov;
            }
            hasView = false;
            scanApproach?.Stop();
            scanApproach = null;
            if (laras != null) laras.ReleaseCameraPose();
            laras = null;
            // An interrupted accepted repair still commits through FireCue below.
            if (handle != null && (cue != null || elapsed >= cueTime))
                handle.position = handleStart + Vector3.down * 0.16f;
            handle = null;
            if (keepNote) display?.CloseReader();
            else display?.Clear();
            keepNote = false;
            rereading = false;
            display = null;
            gesture?.Restore();
            gesture = null;
            if (accent != null) Destroy(accent.gameObject);
            if (fill != null) Destroy(fill.gameObject);
            foreach (var canvas in hiddenCanvases) if (canvas != null) canvas.enabled = true;
            foreach (var renderer in hiddenRenderers) if (renderer != null) renderer.enabled = true;
            foreach (var behaviour in suspended)
            {
                if (behaviour == null) continue;
                if (behaviour is InteractionController interaction) interaction.SuppressInteraction();
                behaviour.enabled = true;
            }
            hiddenCanvases.Clear();
            hiddenRenderers.Clear();
            suspended.Clear();
            if (gameObject.scene.isLoaded) FireCue();
            cue = null;
        }
    }
}
