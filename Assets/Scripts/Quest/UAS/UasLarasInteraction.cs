using DefaultNamespace;
using UnityEngine;

namespace GameDevelopmentProject.Quest.Uas
{
    [RequireComponent(typeof(CapsuleCollider))]
    [DisallowMultipleComponent]
    public sealed class UasLarasInteraction : MonoBehaviour, IInteractable
    {
        [SerializeField] private UasRescueController rescue;
        [SerializeField] private Transform leftArm;
        [SerializeField] private Transform rightArm;
        [SerializeField] private Transform upperBody;
        [SerializeField] private Renderer stateIndicator;
        [SerializeField] private Vector2 arenaMin = new Vector2(-5.35f, 32.9f);
        [SerializeField] private Vector2 arenaMax = new Vector2(5.15f, 36.05f);
        [SerializeField, Min(0.1f)] private float chaseSpeed = 1.65f;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private readonly RaycastHit[] movementHits = new RaycastHit[16];
        private MaterialPropertyBlock indicatorProperties;
        private CapsuleCollider bodyCollider;
        private Vector3 initialPosition;
        private Quaternion initialRotation;
        private Quaternion initialBodyRotation;
        private Vector3 initialBodyPosition;
        private Vector3 initialBodyScale = Vector3.one;
        private Quaternion leftArmRest;
        private Quaternion rightArmRest;
        private UasRescueStage pose;
        private float lastMovedTime = -10f;
        private float strideCycle;
        private float strideBlend;
        private bool cinematicPose;
        internal bool DeliveryStarted => pose == UasRescueStage.Rescued;

        // Front of the thorax in the current unrigged model's pivot space.
        private static readonly Vector3 Thorax = new Vector3(-0.05817f, 1.23743f, 0.30145f);

        internal Vector3 PoseForCamera(Vector3 towardPlayer, float time, float cueTime, bool delivery)
        {
            if (upperBody == null || leftArm != null || rightArm != null)
                return bodyCollider.bounds.center;

            cinematicPose = true;
            float beat = time - cueTime;
            float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1.7f, 0f, beat));
            float settle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.65f, beat));
            Quaternion facing = Quaternion.LookRotation(towardPlayer);
            float pitch;
            float roll;
            if (delivery)
            {
                // Keep the contact patch still until the applicator lifts away.
                float release = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.55f, 2.95f, beat));
                float exhale = Mathf.Sin(release * Mathf.PI);
                pitch = Mathf.Lerp(7f, 19f, settle) - 10f * release;
                roll = -3f * settle * (1f - release);
                upperBody.localPosition -= Vector3.up * (0.045f * exhale);
            }
            else
            {
                facing = Quaternion.Slerp(initialRotation * Quaternion.Euler(0f, 32f, 0f), facing, turn);
                float flinch = Mathf.Exp(-beat * beat * 11f);
                pitch = Mathf.Lerp(12f, 5f, turn) + 1.1f * Mathf.Sin(time * 3f) + 4f * flinch;
                roll = -4f * Mathf.Sin(turn * Mathf.PI);
            }

            upperBody.localScale = initialBodyScale;
            upperBody.localPosition = initialBodyPosition;
            upperBody.rotation = facing * initialBodyRotation * Quaternion.Euler(pitch, 0f, roll);
            return upperBody.TransformPoint(Thorax);
        }

        internal void ReleaseCameraPose() => cinematicPose = false;

        internal bool IsMovingInChase => pose == UasRescueStage.Chase && (Time.time - lastMovedTime) <= 0.28f;

        public string InteractMsg => rescue != null && rescue.DeliveryReady ? "[E] Administer Chelator-X" : string.Empty;

        private void Awake()
        {
            bodyCollider = GetComponent<CapsuleCollider>();
            indicatorProperties = new MaterialPropertyBlock();
            initialPosition = transform.position;
            initialRotation = transform.rotation;
            if (upperBody != null)
            {
                initialBodyRotation = upperBody.localRotation;
                initialBodyPosition = upperBody.localPosition;
                initialBodyScale = upperBody.localScale;
            }
            if (leftArm != null) leftArmRest = leftArm.localRotation;
            if (rightArm != null) rightArmRest = rightArm.localRotation;
            SetPose(UasRescueStage.Inactive);
        }

        public void Interact(InteractionController interactionController)
        {
            if (rescue != null) rescue.TryDeliver(interactionController);
        }

        internal bool IsTargetedBy(InteractionController source)
        {
            Camera view = Camera.main;
            if (source == null || view == null) return false;
            // Start at the camera, otherwise the near clip plane skips close obstacles.
            Ray ray = new Ray(view.transform.position, view.transform.forward);
            Collider first = null;
            // Keep delivery within reach even if general interaction range is longer.
            float distance = Mathf.Min(source.InteractionDistance, 1.5f);
            foreach (RaycastHit hit in Physics.RaycastAll(ray, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= distance || hit.collider.transform.IsChildOf(source.transform)) continue;
                distance = hit.distance;
                first = hit.collider;
            }
            return first == bodyCollider;
        }

        internal void ResetPose() => transform.SetPositionAndRotation(initialPosition, initialRotation);

        internal void SetPose(UasRescueStage next)
        {
            pose = next;
            if (stateIndicator == null) return;

            indicatorProperties ??= new MaterialPropertyBlock();

            if (leftArm == null && rightArm == null)
            {
                Color emission = pose switch
                {
                    UasRescueStage.Chase => new Color(0.55f, 0.14f, 0.04f),
                    UasRescueStage.Recovery => new Color(0.10f, 0.72f, 0.58f),
                    UasRescueStage.Rescued => new Color(0.12f, 0.52f, 0.28f),
                    _ => new Color(0.16f, 0.11f, 0.04f)
                };
                indicatorProperties.SetColor(EmissionColor, emission);
                stateIndicator.SetPropertyBlock(indicatorProperties);
                return;
            }

            Color color = pose switch
            {
                UasRescueStage.Recovery => new Color(0.34f, 1f, 0.81f),
                UasRescueStage.Rescued => new Color(0.42f, 1f, 0.64f),
                UasRescueStage.Chase => new Color(0.95f, 0.41f, 0.17f),
                _ => new Color(0.90f, 0.71f, 0.32f)
            };
            indicatorProperties.SetColor(BaseColor, color);
            stateIndicator.SetPropertyBlock(indicatorProperties);
        }

        internal float StrikeProgress { get; set; }

        internal bool CanStrike(PlayerInputScript player)
        {
            const float reach = 1.25f;
            Vector3 offset = player.transform.position - transform.position;
            if (Mathf.Abs(offset.y) > 0.85f) return false;
            offset.y = 0f;
            if (offset.sqrMagnitude > reach * reach || Vector3.Dot(transform.forward, offset.normalized) < 0.5f)
                return false;

            Vector3 chest = transform.position + Vector3.up * 0.9f;
            int count = Physics.RaycastNonAlloc(chest, offset.normalized, movementHits, offset.magnitude,
                ~0, QueryTriggerInteraction.Ignore);
            if (count == movementHits.Length) return false;
            for (int i = 0; i < count; i++)
            {
                Transform hit = movementHits[i].collider.transform;
                if (!hit.IsChildOf(transform) && !hit.IsChildOf(player.transform)) return false;
            }
            return true;
        }

        internal void Pursue(PlayerInputScript player, float deltaTime)
        {
            Vector3 position = transform.position;
            Vector3 target = player.transform.position;
            target.x = Mathf.Clamp(target.x, arenaMin.x, arenaMax.x);
            target.y = position.y;
            target.z = Mathf.Clamp(target.z, arenaMin.y, arenaMax.y);
            Vector3 offset = target - position;
            if (offset.sqrMagnitude < 0.0025f) return;

            Vector3 direction = offset.normalized;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 310f * deltaTime);
            float step = Mathf.Min(offset.magnitude, chaseSpeed * deltaTime);
            Vector3 displacement = direction * step;
            if (TryMove(displacement)) return;
            if (Mathf.Abs(displacement.x) >= Mathf.Abs(displacement.z))
            {
                if (!TryMove(new Vector3(displacement.x, 0f, 0f))) TryMove(new Vector3(0f, 0f, displacement.z));
            }
            else
            {
                if (!TryMove(new Vector3(0f, 0f, displacement.z))) TryMove(new Vector3(displacement.x, 0f, 0f));
            }
        }

        private bool TryMove(Vector3 displacement)
        {
            float length = displacement.magnitude;
            if (length < 0.0001f) return false;
            Vector3 direction = displacement / length;
            Vector3 center = transform.position + Vector3.up * 0.9f;
            int count = Physics.SphereCastNonAlloc(center, bodyCollider.radius, direction, movementHits,
                length + 0.025f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider obstacle = movementHits[i].collider;
                if (obstacle != null && !obstacle.transform.IsChildOf(transform)) return false;
            }
            transform.position += displacement;
            lastMovedTime = Time.time;
            return true;
        }

        private void LateUpdate()
        {
            if (cinematicPose) return;
            if (upperBody != null && leftArm == null && rightArm == null)
            {
                float dt = Time.unscaledDeltaTime * 7f;
                float targetBlend = IsMovingInChase ? 1f : 0f;
                strideBlend = Mathf.MoveTowards(strideBlend, targetBlend, Time.deltaTime * 8f);
                if (strideBlend > 0.01f)
                {
                    strideCycle += Time.deltaTime * 9.5f;
                }

                Vector3 targetPos = initialBodyPosition;
                Vector3 targetScale = initialBodyScale;
                float pitchLean = 0f;
                float yawTwist = 0f;
                float rollSway = 0f;

                switch (pose)
                {
                    case UasRescueStage.Chase:
                    {
                        float stomp = Mathf.Abs(Mathf.Sin(strideCycle));
                        float lift = Mathf.Pow(stomp, 0.7f) * 0.14f * strideBlend;
                        targetPos.y += lift;
                        targetPos.z += Mathf.Sin(strideCycle * 2f) * 0.09f * strideBlend;
                        targetPos.x += Mathf.Sin(strideCycle) * 0.06f * strideBlend;

                        pitchLean = Mathf.Lerp(5f, 14f + Mathf.Cos(strideCycle * 2f) * 6.5f, strideBlend);
                        yawTwist = Mathf.Sin(strideCycle) * 11.5f * strideBlend;
                        rollSway = Mathf.Sin(strideCycle) * 4.5f * strideBlend;

                        // Pull back, then lunge. Only the visual body moves during the strike.
                        float brace = Mathf.SmoothStep(0f, 1f, StrikeProgress / 0.58f);
                        float swing = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.58f, 1f, StrikeProgress));
                        targetPos.z += -0.12f * brace + 0.36f * swing;
                        pitchLean += -12f * brace + 35f * swing;
                        yawTwist += 18f * brace - 30f * swing;

                        float impact = (1f - stomp) * strideBlend;
                        float scaleY = 1f - impact * 0.04f;
                        float scaleXZ = 1f + impact * 0.025f;
                        targetScale = new Vector3(
                            initialBodyScale.x * scaleXZ,
                            initialBodyScale.y * scaleY,
                            initialBodyScale.z * scaleXZ);
                        break;
                    }
                    case UasRescueStage.Recovery:
                    {
                        pitchLean = 24f + Mathf.Sin(Time.time * 4.5f) * 3f;
                        float breath = 1f + Mathf.Sin(Time.time * 4.5f) * 0.03f;
                        targetScale = new Vector3(
                            initialBodyScale.x * (1f - (breath - 1f) * 0.35f),
                            initialBodyScale.y * breath,
                            initialBodyScale.z * (1f - (breath - 1f) * 0.35f));
                        break;
                    }
                    case UasRescueStage.Rescued:
                    {
                        // Continue from the end of the shot, even while the overlay pauses game time.
                        pitchLean = 9f;
                        float breath = 1f + Mathf.Sin(Time.unscaledTime * 2.0f) * 0.008f;
                        targetScale = new Vector3(initialBodyScale.x, initialBodyScale.y * breath, initialBodyScale.z);
                        break;
                    }
                    case UasRescueStage.Idle:
                    case UasRescueStage.Inactive:
                    default:
                    {
                        pitchLean = 6f;
                        yawTwist = Mathf.Sin(Time.time * 1.4f) * 2.5f;
                        float breath = 1f + Mathf.Sin(Time.time * 2.4f) * 0.018f;
                        targetScale = new Vector3(initialBodyScale.x, initialBodyScale.y * breath, initialBodyScale.z);
                        break;
                    }
                }

                upperBody.localRotation = Quaternion.Slerp(
                    upperBody.localRotation,
                    initialBodyRotation * Quaternion.Euler(pitchLean, yawTwist, rollSway),
                    dt);
                upperBody.localPosition = Vector3.Lerp(upperBody.localPosition, targetPos, dt);
                upperBody.localScale = Vector3.Lerp(upperBody.localScale, targetScale, dt);
                return;
            }

            float walk = pose == UasRescueStage.Chase ? Mathf.Sin(Time.time * 8f) * 23f : 0f;
            float lean = pose is UasRescueStage.Recovery or UasRescueStage.Inactive ? 17f : 0f;
            if (upperBody != null)
                upperBody.localRotation = Quaternion.Slerp(upperBody.localRotation, initialBodyRotation * Quaternion.Euler(lean, 0f, 0f), Time.unscaledDeltaTime * 5f);
            if (leftArm != null) leftArm.localRotation = leftArmRest * Quaternion.Euler(walk, 0f, 0f);
            if (rightArm != null) rightArm.localRotation = rightArmRest * Quaternion.Euler(-walk, 0f, 0f);
        }
    }
}
