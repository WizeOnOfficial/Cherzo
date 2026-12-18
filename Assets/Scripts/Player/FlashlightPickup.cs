using System.Collections.Generic;
using DefaultNamespace;
using GameDevelopmentProject.Quest;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class FlashlightPickup : MonoBehaviour, IInteractable
{
    private readonly List<Material> materials = new();
    private InventoryItemData item;
    private InventoryPickupAcquisition acquisition;
    private GameObject templates;
    private bool collected;

    public string InteractMsg => "[E] Pick up flashlight";

    internal static void PlaceInLobby(InventoryCompatibilityAdapter inventory)
    {
        var root = new GameObject("Flashlight Pickup");
        // Rear lobby bench, on the seat nearest the bin.
        root.transform.SetPositionAndRotation(new Vector3(-3.95f, 1.114f, -3.86f),
            Quaternion.Euler(0f, -5f, 0f));
        var pickup = root.AddComponent<FlashlightPickup>();
        pickup.Build(inventory);
    }

    private void Build(InventoryCompatibilityAdapter inventory)
    {
        templates = new GameObject("Flashlight Template");
        templates.SetActive(false);
        var held = new GameObject("Flashlight");
        held.transform.SetParent(templates.transform, false);
        var model = BuildModel(held.transform);
        model.localRotation = Quaternion.Euler(-6f, -8f, 0f);
        model.localPosition = new Vector3(-0.03f, 0.045f, 0f);

        item = ScriptableObject.CreateInstance<InventoryItemData>();
        item.name = item.displayName = "Flashlight";
        item.id = PlayerFlashlight.ItemId;
        item.prefab = held;
        item.icon = Resources.Load<Sprite>("UI/FlashlightIcon");
        held.AddComponent<PhysicsPickup>().referenceItem = item;
        // Q stows inventory equipment through the same rule as the ID card.
        held.AddComponent<InventoryPickupAcquisition>();
        inventory.RegisterRuntimeItem(item);
        acquisition = gameObject.AddComponent<InventoryPickupAcquisition>();

        var display = Instantiate(model, transform, false);
        display.localPosition = Vector3.zero;
        display.localRotation = Quaternion.Euler(-4.5f, 0f, 0f);
        display.localScale = Vector3.one * 1.2f;
        // Keep the interaction face ahead of the bench's full-height collision box.
        var hitbox = gameObject.AddComponent<BoxCollider>();
        hitbox.center = new Vector3(0.035f, 0.045f, 0f);
        hitbox.size = new Vector3(0.20f, 0.26f, 0.32f);
    }

    public void Interact(InteractionController source)
    {
        if (collected || source == null || !isActiveAndEnabled) return;
        collected = true;
        if (acquisition.TryAcquire(item))
            gameObject.SetActive(false);
        else
            collected = false;
    }

    private Material Finish(string label, Color color, float metallic, float emission)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = label };
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", 0.48f);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", color * emission);
        materials.Add(material);
        return material;
    }

    private Transform BuildModel(Transform parent)
    {
        var model = new GameObject("Inspection Light").transform;
        model.SetParent(parent, false);
        var rubber = Finish("Ribbed grip", new Color(0.12f, 0.15f, 0.18f), 0.1f, 0.16f);
        var steel = Finish("Gunmetal", new Color(0.36f, 0.42f, 0.46f), 0.7f, 0.2f);
        var amber = Finish("Safety orange", new Color(1f, 0.45f, 0.045f), 0.25f, 0.64f);
        var lens = Finish("Reflector", new Color(0.72f, 0.9f, 1f), 0.5f, 0.75f);

        void Ring(string label, float z, float diameter, float length, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            part.name = label;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            part.transform.SetParent(model, false);
            part.transform.localPosition = Vector3.forward * z;
            part.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            part.transform.localScale = new Vector3(diameter, length / 2f, diameter);
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        Ring("Barrel", -0.025f, 0.046f, 0.166f, steel);
        Ring("Tail cap", -0.104f, 0.055f, 0.018f, rubber);
        Ring("Tail band", -0.093f, 0.055f, 0.006f, amber);
        for (int i = 0; i < 10; i++)
            Ring("Grip", -0.083f + i * 0.01f, 0.051f, 0.008f, rubber);
        Ring("Switch collar", 0.029f, 0.055f, 0.032f, amber);
        Ring("Neck", 0.055f, 0.064f, 0.021f, rubber);
        Ring("Head", 0.079f, 0.081f, 0.033f, steel);
        Ring("Reflective band", 0.09f, 0.084f, 0.009f, amber);
        Ring("Bezel", 0.104f, 0.088f, 0.018f, rubber);
        Ring("Lens", 0.113f, 0.073f, 0.002f, lens);
        return model;
    }

    private void OnDestroy()
    {
        if (templates != null) Destroy(templates);
        if (item != null) Destroy(item);
        foreach (var material in materials) Destroy(material);
    }
}
