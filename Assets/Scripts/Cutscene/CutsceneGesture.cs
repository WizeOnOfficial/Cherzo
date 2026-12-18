using UnityEngine;

namespace GameDevelopmentProject.Cutscene
{
    // Copy only the visible meshes. The equipped item keeps its inventory identity and physics.
    internal sealed class CutsceneGesture
    {
        private readonly Transform spine;
        private readonly Quaternion spineRest;
        private readonly Transform upper;
        private readonly Transform lower;
        private readonly Transform hand;
        private readonly Quaternion handRest;
        private readonly Quaternion hipsRotation;
        private readonly Quaternion upperRest;
        private readonly Quaternion lowerRest;
        private readonly Transform prop;
        private readonly bool isCard;
        private readonly bool bareHand;
        private readonly float halfDepth;
        private readonly Transform hips;
        private readonly Vector3 hipsRest;
        private Vector3 shoulderPoint;
        private bool hasStance;

        internal CutsceneGesture(Animator animator, Transform model, bool isCard, bool bareHand = false)
        {
            this.isCard = isCard;
            this.bareHand = bareHand;
            if (animator != null && animator.isHuman)
            {
                if (isCard)
                {
                    spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                    if (spine != null) spineRest = spine.localRotation;
                }
                if (!isCard)
                {
                    hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                    if (hips != null) hipsRest = hips.localPosition;
                }
                upper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                lower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (hand != null) handRest = hand.localRotation;
                if (hips != null) hipsRotation = hips.localRotation;
                if (upper != null && lower != null)
                {
                    upperRest = upper.localRotation;
                    lowerRest = lower.localRotation;
                }
            }
            if (model == null) return;

            prop = new GameObject("Cinematic Prop").transform;
            Bounds bounds = default;
            bool first = true;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || !filter.TryGetComponent(out MeshRenderer source)) continue;
                var part = new GameObject(filter.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(prop, false);
                part.transform.localPosition = model.InverseTransformPoint(filter.transform.position);
                part.transform.localRotation = Quaternion.Inverse(model.rotation) * filter.transform.rotation;
                part.transform.localScale = filter.transform.lossyScale / Mathf.Max(0.001f, model.lossyScale.x);
                part.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var renderer = part.GetComponent<MeshRenderer>();
                renderer.sharedMaterials = source.sharedMaterials;
                if (first) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                first = false;
            }
            foreach (Transform part in prop) part.localPosition -= bounds.center;
            prop.localScale = Vector3.one * ((isCard ? 0.20f : 0.22f) / Mathf.Max(0.001f, bounds.size.magnitude));
            halfDepth = bounds.extents.z * prop.localScale.z;
            prop.gameObject.SetActive(false);
        }

        internal void Pose(Transform actor, Vector3 target, Vector3 forward, float weight, bool pulling)
        {
            Vector3 cardOffset = forward * 0.15f + Vector3.up * 0.06f;
            Vector3 grip = isCard ? target - cardOffset : target - forward * (halfDepth + 0.075f);
            Vector3 rightAxis = Vector3.Cross(Vector3.up, forward);
            // The current rig has one rigid hand mesh. Local -Z runs along the fingers.
            Vector3 fingers = (forward * (pulling ? 0.62f : 0.78f) + Vector3.up * (pulling ? 0.78f : 0.62f)
                - rightAxis * 0.12f).normalized;
            if (bareHand)
            {
                // Slide the bar with the palm, tap the server with the fingertips.
                grip = target - fingers * (pulling ? 0.10f : 0.145f);
                if (pulling) grip -= forward * 0.034f;
            }
            if (spine != null)
            {
                spine.localRotation = spineRest;
                float depth = Vector3.Dot(target - actor.position, forward);
                float lean = Mathf.Lerp(6f, 23f, Mathf.InverseLerp(0.51f, 0.65f, depth));
                spine.rotation = Quaternion.AngleAxis(lean * weight, actor.right) * spine.rotation;
            }
            if (upper != null && lower != null && hand != null)
            {
                upper.localRotation = upperRest;
                lower.localRotation = lowerRest;
                if (!isCard && hips != null)
                {
                    // Stage the visible rig for this close-up. Never move the player collider.
                    hips.localPosition = hipsRest;
                    if (bareHand)
                    {
                        hips.localRotation = hipsRotation;
                        Quaternion turnToPanel = Quaternion.AngleAxis(
                            Vector3.SignedAngle(actor.forward, forward, Vector3.up), Vector3.up);
                        hips.rotation = Quaternion.Slerp(Quaternion.identity, turnToPanel,
                            Mathf.SmoothStep(0f, 1f, weight * 2f)) * hips.rotation;
                        hand.localRotation = handRest;
                    }
                    Vector3 offset = Vector3.ProjectOnPlane(grip - upper.position, Vector3.up);
                    float step = Mathf.Lerp(0.50f, 0.40f, Mathf.SmoothStep(0f, 1f, weight));
                    Vector3 stance = forward * step - Vector3.Cross(Vector3.up, forward) * 0.10f;
                    if (bareHand)
                    {
                        // The maintenance targets sit above the shoulder on the current humanoid.
                        // Keep the shoulder steady while the hand presses or pulls.
                        stance = forward * (pulling ? 0.215f : 0.29f) - rightAxis * 0.035f;
                        if (pulling) stance += Vector3.up * 0.015f;
                        float lift = Mathf.Clamp(grip.y - upper.position.y - 0.30f, 0f, 0.19f);
                        offset += Vector3.up * lift;
                    }
                    if (bareHand)
                    {
                        if (!hasStance)
                        {
                            shoulderPoint = upper.position + offset - stance;
                            hasStance = true;
                        }
                        offset = shoulderPoint - upper.position + stance;
                    }
                    float blend = bareHand ? Mathf.SmoothStep(0f, 1f, weight * 2f) : 1f;
                    hips.position += (offset - stance) * blend;
                }
                // Solve the end pose once, then blend local joint rotations. Interpolating
                // the wrist through the shoulder can flip the elbow pole mid-reach.
                Vector3 offsetToGrip = grip - upper.position;
                float arm = Vector3.Distance(upper.position, lower.position);
                float forearm = Vector3.Distance(lower.position, hand.position);
                if (arm < 0.001f || forearm < 0.001f || offsetToGrip.sqrMagnitude < 0.000001f) return;
                Vector3 axis = offsetToGrip.normalized;
                float minReach = Mathf.Max(Mathf.Abs(arm - forearm) + 0.001f, (arm + forearm) * 0.52f);
                float distance = Mathf.Clamp(offsetToGrip.magnitude, minReach, (arm + forearm) * 0.985f);
                Vector3 wrist = upper.position + axis * distance;
                float along = (arm * arm - forearm * forearm + distance * distance) / (2f * distance);
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                Vector3 bend = Vector3.ProjectOnPlane(right * 0.65f - Vector3.up, axis);
                if (bend.sqrMagnitude < 0.001f) bend = Vector3.ProjectOnPlane(right, axis);
                bend.Normalize();
                Vector3 elbow = axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, arm * arm - along * along));
                Quaternion turn = Quaternion.FromToRotation(lower.position - upper.position, elbow);
                upper.rotation = turn * upper.rotation;
                turn = Quaternion.FromToRotation(hand.position - lower.position, wrist - lower.position);
                lower.rotation = turn * lower.rotation;
                lower.localRotation = Quaternion.Slerp(lowerRest, lower.localRotation, weight);
                upper.localRotation = Quaternion.Slerp(upperRest, upper.localRotation, weight);
                if (bareHand)
                {
                    Quaternion orientation = Quaternion.LookRotation(-fingers, -rightAxis);
                    hand.rotation = Quaternion.Slerp(hand.rotation, orientation, weight);
                }
                grip = hand.position + (isCard ? cardOffset : forward * 0.075f);
            }
            else
            {
                grip = Vector3.Lerp(actor.position + actor.right * 0.35f + Vector3.up * 0.7f, grip, weight);
            }
            if (prop == null) return;
            prop.gameObject.SetActive(weight > 0.02f);
            // Settle flat on the reader for the access cue, then peel away with the wrist.
            float press = isCard ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.78f, 1f, weight)) : 0f;
            if (isCard) grip = Vector3.MoveTowards(grip, target, 0.06f * press);
            else
            {
                press = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, weight));
                grip = Vector3.Lerp(grip, target - forward * halfDepth, press);
            }
            var tilt = Quaternion.Euler(0f, isCard ? -28f * (1f - press) : 0f, -12f * (1f - press));
            prop.SetPositionAndRotation(grip, Quaternion.LookRotation(forward) * tilt);
        }

        internal void Restore()
        {
            if (spine != null) spine.localRotation = spineRest;
            if (upper != null && lower != null)
            {
                upper.localRotation = upperRest;
                lower.localRotation = lowerRest;
            }
            if (hips != null) hips.localPosition = hipsRest;
            if (bareHand && hips != null) hips.localRotation = hipsRotation;
            if (bareHand && hand != null) hand.localRotation = handRest;
            if (prop != null) Object.Destroy(prop.gameObject);
        }
    }
}
