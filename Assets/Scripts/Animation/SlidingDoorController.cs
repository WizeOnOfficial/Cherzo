using System;
using System.Collections;
using UnityEngine;

namespace GameDevelopmentProject.Animation
{
    [DisallowMultipleComponent]
    public class SlidingDoorController : MonoBehaviour
    {
        [Header("Slide Configuration")]
        [Tooltip("Offset in local coordinates when door is opened.")]
        [SerializeField] private Vector3 openOffset = new Vector3(-1.05f, 0f, 0f);

        [Tooltip("Duration of the sliding animation in seconds.")]
        [SerializeField] private float slideDuration = 1.0f;

        [Header("Audio (Optional)")]
        [SerializeField] private AudioSource doorAudioSource;
        [SerializeField] private AudioClip openClip;
        [SerializeField] private AudioClip closeClip;

        private Vector3 closedLocalPosition;
        private Vector3 openedLocalPosition;
        private Coroutine activeSlideCoroutine;
        private bool isOpen;
        private bool openingBlocked;

        internal void BlockOpening() => openingBlocked = true;

        public bool IsOpen => isOpen;
        public event Action Opened;

        private void Awake()
        {
            closedLocalPosition = transform.localPosition;
            CalculateOpenedPosition();

            if (doorAudioSource == null)
            {
                doorAudioSource = GetComponent<AudioSource>();
            }
        }

        public void ToggleDoor()
        {
            if (isOpen)
            {
                CloseDoor();
            }
            else
            {
                OpenDoor();
            }
        }

        public void OpenDoor()
        {
            if (openingBlocked || isOpen || activeSlideCoroutine != null)
            {
                return;
            }

            activeSlideCoroutine = StartCoroutine(SlideRoutine(openedLocalPosition, true));
        }

        public void CloseDoor()
        {
            if (!isOpen || activeSlideCoroutine != null)
            {
                return;
            }

            if (IsPlayerObstructingDoorway())
            {
                Debug.Log("[SlidingDoorController] Doorway obstructed by player; keeping door open.", this);
                return;
            }

            activeSlideCoroutine = StartCoroutine(SlideRoutine(closedLocalPosition, false));
        }

        private bool IsPlayerObstructingDoorway()
        {
            if (!TryGetComponent(out Collider col)) return false;

            Vector3 localDelta = closedLocalPosition - transform.localPosition;
            Vector3 worldDelta = transform.parent != null
                ? transform.parent.TransformVector(localDelta)
                : localDelta;

            Bounds targetBounds = col.bounds;
            Collider[] hits = Physics.OverlapBox(
                targetBounds.center + worldDelta,
                targetBounds.extents * 0.9f,
                Quaternion.identity,
                ~0,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i] != null && hits[i].GetComponentInParent<PlayerInputScript>() != null)
                {
                    return true;
                }
            }

            return false;
        }

        private IEnumerator SlideRoutine(Vector3 targetLocalPos, bool targetIsOpen)
        {
            Vector3 startPos = transform.localPosition;
            float elapsed = 0f;

            PlaySound(targetIsOpen ? openClip : closeClip);

            while (elapsed < slideDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / slideDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                transform.localPosition = Vector3.Lerp(startPos, targetLocalPos, smoothT);
                yield return null;
            }

            transform.localPosition = targetLocalPos;
            isOpen = targetIsOpen;
            activeSlideCoroutine = null;
            if (isOpen) Opened?.Invoke();
        }

        private void PlaySound(AudioClip clip)
        {
            if (doorAudioSource != null && clip != null)
            {
                doorAudioSource.PlayOneShot(clip);
                return;
            }

            if (clip == null)
            {
                bool opening = Mathf.Approximately(Vector3.Distance(transform.localPosition, closedLocalPosition), 0f)
                    || !isOpen;
                Audio.CherzoAudioManager.Instance?.PlayDoorSlide(opening, transform.position);
            }
        }

        public void SetSlideDuration(float duration)
        {
            if (duration > 0.05f)
            {
                slideDuration = duration;
            }
        }

        public void SetOpenOffset(Vector3 offset)
        {
            openOffset = offset;
            CalculateOpenedPosition();
        }

        public void CalculateOpenedPosition()
        {
            if (closedLocalPosition == default && transform != null)
            {
                closedLocalPosition = transform.localPosition;
            }

            // Transform openOffset from the door's local rotation into the parent's coordinate space.
            // In the door model's local space, openOffset.x is aligned with the door's width.
            // This guarantees that openOffset.x always slides flush along the door's wall,
            // regardless of the room, wall orientation, or world axis!
            Vector3 clampedOffset = openOffset;
            if (Mathf.Abs(clampedOffset.x) > 1.15f)
            {
                clampedOffset.x = Mathf.Sign(clampedOffset.x) * 1.05f;
            }

            Vector3 worldOffset = transform.TransformDirection(clampedOffset);
            if (transform.parent != null)
            {
                Vector3 parentOffset = transform.parent.InverseTransformDirection(worldOffset);
                openedLocalPosition = closedLocalPosition + parentOffset;
            }
            else
            {
                openedLocalPosition = closedLocalPosition + worldOffset;
            }
        }
    }
}
