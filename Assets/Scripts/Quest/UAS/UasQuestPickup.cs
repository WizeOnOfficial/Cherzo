using DefaultNamespace;
using UnityEngine;

namespace GameDevelopmentProject.Quest.Uas
{
    [DisallowMultipleComponent]
    public sealed class UasQuestPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private UasProgression progression;
        [SerializeField] private UasQuestItem item;

        private InventoryItemData definition;
        private GameObject templateRoot;

        public string InteractMsg => progression != null && progression.CanCollect(item)
            ? "[E] Collect " + UasQuestItems.Label(item)
            : string.Empty;

        public void Interact(InteractionController interactionController)
        {
            if (interactionController == null || progression == null || !progression.CanCollect(item)) return;
            if (definition == null) CreateDefinition();
            if (!progression.TryCollect(item, definition)) return;
            if (item == UasQuestItem.DeliveryDevice) progression.DeliveryDevice = transform;
            gameObject.SetActive(false);
        }

        private void CreateDefinition()
        {
            // Clone only the visual hierarchy. The world trigger and pickup stay in the lab.
            Transform visuals = transform.Find("Visuals");
            if (visuals == null)
            {
                Debug.LogError($"Missing Visuals for {item}.", this);
                return;
            }

            definition = ScriptableObject.CreateInstance<InventoryItemData>();
            definition.name = definition.displayName = UasQuestItems.Label(item);
            definition.id = UasQuestItems.Id(item);
            string icon = UasQuestItems.IsSample(item) ? $"Research{item}" :
                item == UasQuestItem.Antidote ? "ChelatorX" : "DeliveryDevice";
            definition.icon = Resources.Load<Sprite>($"UI/{icon}Icon");

            templateRoot = new GameObject($"{definition.displayName} Template");
            templateRoot.SetActive(false);
            templateRoot.transform.SetParent(progression.transform, false);
            var held = new GameObject(definition.displayName);
            held.transform.SetParent(templateRoot.transform, false);
            Transform model = Instantiate(visuals, held.transform, false);
            model.localPosition += new Vector3(-0.06f, 0.105f, 0.025f);
            model.localScale *= item == UasQuestItem.DeliveryDevice ? 0.62f : 0.8f;
            held.AddComponent<PhysicsPickup>().referenceItem = definition;
            // Match the ID Card stow rule so Q never drops a required item.
            held.AddComponent<InventoryPickupAcquisition>();
            definition.prefab = held;
        }

        private void OnDestroy()
        {
            if (templateRoot != null) Destroy(templateRoot);
            if (definition != null) Destroy(definition);
        }
    }
}
