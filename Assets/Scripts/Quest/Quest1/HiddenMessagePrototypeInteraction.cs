using DefaultNamespace;
using GameDevelopmentProject.Cutscene;
using UnityEngine;

namespace GameDevelopmentProject.Quest
{
    public sealed class HiddenMessagePrototypeInteraction : MonoBehaviour, IInteractable
    {
        [SerializeField] private GameplayEventHub eventHub;

        private readonly MaintenanceDisplay note = new();

        public bool IsAvailable { get; private set; }
        public bool HasBeenFound { get; private set; }

        // Empty prompt = not interactable yet. InteractionController skips it,
        // so nothing is revealed before the scanner has been inspected.
        public string InteractMsg =>
            !IsAvailable ? string.Empty
            : HasBeenFound ? "Press E to Read Maintenance Note"
            : "Press E to Inspect Back of Scanner";

        public void Interact(InteractionController interactionController)
        {
            var director = eventHub != null ? eventHub.GetComponent<GameplayCutsceneController>() : null;
            if (director != null && director.Playing) return;
            if (eventHub == null)
            {
                Debug.LogError($"{nameof(HiddenMessagePrototypeInteraction)} requires a GameplayEventHub reference.", this);
                return;
            }

            if (!IsAvailable)
            {
                Debug.Log("Hidden Message is unavailable. Inspect the Control Panel first.", this);
                eventHub.PublishInteractionCompleted(
                    QuestGameplayIds.HiddenMessage,
                    GameplayInteractionResult.InvalidState,
                    "Control Panel inspection is required.");
                return;
            }

            if (director != null && director.Play(GameplayShot.ScannerInspection, interactionController,
                transform, ReadMessage, mountedNote: note)) return;
            ReadMessage();
        }

        private void ReadMessage()
        {
            if (this == null || eventHub == null || HasBeenFound) return;
            HasBeenFound = true;
            Debug.Log("Hidden Message found successfully.", this);
            eventHub.PublishInteractionCompleted(
                QuestGameplayIds.HiddenMessage,
                GameplayInteractionResult.Success,
                "Hidden Message found.");
        }

        private void OnDestroy() => note.Clear();

        private void Awake()
        {
            EnsureDependencies();
        }

        private void OnEnable()
        {
            EnsureDependencies();

            if (eventHub != null)
            {
                eventHub.InteractionCompleted += HandleInteractionCompleted;
            }
        }

        private void EnsureDependencies()
        {
            if (eventHub == null)
            {
                eventHub = FindFirstObjectByType<GameplayEventHub>();
            }
        }

        private void OnDisable()
        {
            if (eventHub != null)
            {
                eventHub.InteractionCompleted -= HandleInteractionCompleted;
            }
        }

        private void HandleInteractionCompleted(InteractionEvent interactionEvent)
        {
            if (interactionEvent.InteractionId == QuestGameplayIds.ControlPanelInspection &&
                interactionEvent.Result == GameplayInteractionResult.Success)
            {
                IsAvailable = true;
                Debug.Log("Hidden Message is now available after Control Panel inspection.", this);
            }
        }
    }
}
