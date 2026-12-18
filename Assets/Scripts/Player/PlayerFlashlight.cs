using UnityEngine;
using UnityEngine.InputSystem;

internal sealed class PlayerFlashlight
{
    private readonly Light beam;

    internal const string ItemId = "item.flashlight";
    private readonly PickUpController pickup;
    internal bool Equipped => pickup != null && pickup.IsHoldingItem(ItemId);
    internal bool IsOn { get; private set; }

    internal PlayerFlashlight(Transform view, PickUpController pickup)
    {
        this.pickup = pickup;
        beam = new GameObject("Player Flashlight").AddComponent<Light>();
        beam.enabled = false;
        beam.transform.SetParent(view, false);
        beam.transform.localPosition = new Vector3(0.025f, -0.035f, 0.04f);
        beam.type = LightType.Spot;
        beam.color = new Color(1f, 0.96f, 0.88f);
        beam.range = 13f;
        beam.spotAngle = 44f;
        beam.innerSpotAngle = 16f;
        beam.shadows = LightShadows.Hard;
        beam.shadowNearPlane = 0.16f;
        // Keep output fixed. URP applies distance falloff per surface.
        beam.intensity = 3f;
    }

    internal void HandleInput()
    {
        if (!Equipped || Time.timeScale <= 0f || Keyboard.current == null || !Keyboard.current.lKey.wasPressedThisFrame) return;
        Toggle();
    }

    private void Toggle()
    {
        IsOn = !IsOn;
        SetVisible(true);
    }

    internal void SetVisible(bool gameplayActive)
    {
        if (beam == null) return;
        if (!Equipped) IsOn = false;
        beam.enabled = gameplayActive && IsOn;
    }

    internal void UpdateBeam()
    {
        if (IsOn && !Equipped) SetVisible(false);
    }
}
