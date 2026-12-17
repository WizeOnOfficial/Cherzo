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
        private readonly RaycastHit[] movementHits = new RaycastHit[16];
        private MaterialPropertyBlock indicatorProperties;
        private CapsuleCollider bodyCollider;
        private Vector3 initialPosition;
        private Quaternion initialRotation;
        private Quaternion initialBodyRotation;
        private Quaternion leftArmRest;
        private Quaternion rightArmRest;
        private UasRescueStage pose;

        public string InteractMsg => rescue != null && rescue.DeliveryReady ? "[E] Deliver Chelator-X to Laras" : string.Empty;

        private void Awake()
        {
            bodyCollider = GetComponent<CapsuleCollider>();
            indicatorProperties = new MaterialPropertyBlock();
            initialPosition = transform.position;
            initialRotation = transform.rotation;
            if (upperBody != null) initialBodyRotation = upperBody.localRotation;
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
            if (source == null || Camera.main == null) return false;
            Ray ray = Camera.main.ViewportPointToRay(new Vector2(0.5f, 0.5f));
            Collider first = null;
            float distance = source.InteractionDistance;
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
            return true;
        }

        private void LateUpdate()
        {
            float walk = pose == UasRescueStage.Chase ? Mathf.Sin(Time.time * 8f) * 23f : 0f;
            float lean = pose is UasRescueStage.Recovery or UasRescueStage.Inactive ? 17f : 0f;
            if (upperBody != null)
                upperBody.localRotation = Quaternion.Slerp(upperBody.localRotation, initialBodyRotation * Quaternion.Euler(lean, 0f, 0f), Time.unscaledDeltaTime * 5f);
            if (leftArm != null) leftArm.localRotation = leftArmRest * Quaternion.Euler(walk, 0f, 0f);
            if (rightArm != null) rightArm.localRotation = rightArmRest * Quaternion.Euler(-walk, 0f, 0f);
        }
    }
}
