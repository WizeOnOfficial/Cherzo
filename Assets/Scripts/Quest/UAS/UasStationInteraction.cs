using DefaultNamespace;
using UnityEngine;

namespace GameDevelopmentProject.Quest.Uas
{
    internal enum UasStation
    {
        Terminal,
        RecoveryManual,
        Gauge,
        MachineryManual,
        MachineryPanel,
        Report,
        ResearchNotebook,
        Synthesizer
    }

    [DisallowMultipleComponent]
    public sealed class UasStationInteraction : MonoBehaviour, IInteractable
    {
        [SerializeField] private UasStation station;
        [SerializeField] private UasRecoveryPanel panel;
        [SerializeField] private Transform gaugeNeedle;
        [SerializeField] private Renderer[] moduleLights;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int[] ModuleOrder = { 2, 3, 1 };
        private MaterialPropertyBlock lightProperties;
        private int displayedModules = -1;

        internal UasStation StationType => station;

        public string InteractMsg => panel != null && panel.CanOpen(station) ? station switch
        {
            UasStation.Terminal => "[E] Use HYDRA terminal",
            UasStation.RecoveryManual => "[E] Read Recovery Manual",
            UasStation.Gauge => "[E] Inspect pressure gauge",
            UasStation.MachineryManual => "[E] Read Machinery Manual",
            UasStation.MachineryPanel => "[E] Use machinery panel",
            UasStation.Report => "[E] Read Emergency Research Report",
            UasStation.ResearchNotebook => "[E] Read Research Notebook",
            UasStation.Synthesizer => "[E] Use Laboratory Synthesizer",
            _ => string.Empty
        } : string.Empty;

        private void Start()
        {
            if (station == UasStation.MachineryPanel && panel != null)
                panel.RegisterMachineryPanel(transform);
        }

        public void Interact(InteractionController interactionController)
        {
            if (panel != null) panel.Open(station, interactionController);
        }

        private void LateUpdate()
        {
            if (panel == null || (gaugeNeedle == null && (moduleLights == null || moduleLights.Length != 3))) return;

            int active = panel.ActiveModules;
            if (displayedModules == active) return;
            displayedModules = active;

            if (gaugeNeedle != null)
            {
                gaugeNeedle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(58f, -58f, active / 3f));
            }

            if (moduleLights == null || moduleLights.Length != 3) return;

            lightProperties ??= new MaterialPropertyBlock();
            for (int i = 0; i < ModuleOrder.Length; i++)
            {
                if (moduleLights[i] == null) continue;
                Color color = ModuleOrder[i] <= active ? new Color(0.38f, 0.98f, 0.63f) : new Color(0.45f, 0.25f, 0.12f);
                lightProperties.SetColor(BaseColor, color);
                moduleLights[i].SetPropertyBlock(lightProperties);
            }
        }
    }
}
