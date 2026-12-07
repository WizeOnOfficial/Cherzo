using DefaultNamespace;
using UnityEngine;

namespace GameDevelopmentProject.Quest.Uas
{
    [DisallowMultipleComponent]
    public sealed class UasQuestPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private UasProgression progression;
        [SerializeField] private UasQuestItem item;

        public string InteractMsg => progression != null && progression.CanCollect(item)
            ? "[E] Collect " + UasQuestItems.Label(item)
            : string.Empty;

        public void Interact(InteractionController interactionController)
        {
            if (interactionController == null || progression == null || !progression.TryCollect(item)) return;
            gameObject.SetActive(false);
        }
    }
}
