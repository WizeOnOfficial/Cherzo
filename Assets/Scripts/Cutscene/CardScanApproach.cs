using UnityEngine;

namespace GameDevelopmentProject.Cutscene
{
    // Align the right shoulder with the reader without moving through the wall or into the next room.
    internal sealed class CardScanApproach
    {
        private readonly Rigidbody body;
        private readonly Animator animator;
        private readonly PlayerInputScript player;
        private readonly Vector3 destination;
        private readonly Vector3 facing;
        private float timeLeft = 0.72f;

        internal CardScanApproach(PlayerInputScript player, Transform reader, Vector3 contact, Vector3 facing)
        {
            this.player = player;
            this.facing = facing;
            body = player.GetComponent<Rigidbody>();
            animator = player.GetComponentInChildren<Animator>();
            if (body == null || body.isKinematic) return;

            Vector3 right = Vector3.Cross(Vector3.up, facing);
            // Step back as well as forward. Retaining a point-blank starting depth
            // forces the wrist behind the elbow when the player is against the wall.
            float depth = 0.53f;
            // The control room reader has a larger solid interaction box. Leave room to sidestep.
            if (reader.TryGetComponent(out Collider volume) && !volume.isTrigger &&
                player.TryGetComponent(out CapsuleCollider capsule))
            {
                Vector3 front = volume.bounds.ClosestPoint(contact - facing * 2f);
                float clearance = Vector3.Dot(contact - front, facing) + capsule.bounds.extents.x + 0.035f;
                depth = Mathf.Max(depth, clearance);
            }
            destination = contact - facing * depth - right * 0.15f;
            destination.y = body.position.y;
        }

        internal void Step()
        {
            if (timeLeft <= 0f || body == null || body.isKinematic || player == null) return;
            timeLeft -= Time.fixedDeltaTime;
            Vector3 delta = Vector3.ProjectOnPlane(destination - body.position, Vector3.up);
            float outward = Vector3.Dot(delta, facing);
            if (outward < -0.025f)
                delta = facing * outward + Vector3.ProjectOnPlane(delta, facing) * 0.25f;
            float distance = delta.magnitude;
            float travelTime = outward < -0.025f ? 0.14f : timeLeft;
            float speed = Mathf.Min(2.6f, distance / Mathf.Max(0.045f, travelTime));

            // Use the player's existing physics body. Preserve gravity and stop short of solid obstacles.
            if (timeLeft <= 0f || distance < 0.012f ||
                body.SweepTest(delta.normalized, out _, speed * Time.fixedDeltaTime + 0.02f, QueryTriggerInteraction.Ignore))
                speed = 0f;

            Vector3 velocity = delta.normalized * speed;
            velocity.y = body.linearVelocity.y;
            body.linearVelocity = velocity;
            player.FaceScanner(facing);
            if (animator != null) animator.SetBool("isWalking", speed > 0.12f);
        }

        internal bool InPosition
        {
            get
            {
                if (body == null || body.isKinematic || player == null) return false;
                Vector3 error = Vector3.ProjectOnPlane(destination - body.position, Vector3.up);
                return error.sqrMagnitude <= 0.10f * 0.10f && Vector3.Dot(player.transform.forward, facing) > 0.94f;
            }
        }

        internal void Stop()
        {
            if (player != null) player.ClearMovementState();
            timeLeft = 0f;
        }
    }
}
