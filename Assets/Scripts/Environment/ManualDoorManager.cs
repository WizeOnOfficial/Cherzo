using UnityEngine;
using GameDevelopmentProject.Animation;

namespace GameDevelopmentProject.Environment
{
    /// <summary>
    /// Automatically manages all facility doors across the scene.
    /// Ensures quest doors slide to the left (-1.05m), and equips all non-quest doors
    /// with ManualDoorInteraction (Press [E] to Open / Close) and solid colliders.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-45)]
    public class ManualDoorManager : MonoBehaviour
    {
        private const string MeetingRoomDoor = "PintuRoom2";

        [Header("Configuration")]
        [SerializeField] private Vector3 slideLeftOffset = new Vector3(-1.05f, 0f, 0f);
        [SerializeField] private float slideDuration = 1.0f;

        private void Awake()
        {
            SetupAllDoors();
        }

        [ContextMenu("Setup All Doors Now")]
        public void SetupAllDoors()
        {
            var rootPintu = GameObject.Find("Pintu");
            if (rootPintu == null) return;

            int manualDoorsSetup = 0;
            int questDoorsUpdated = 0;

            Vector3 effectiveOffset = slideLeftOffset;
            if (Mathf.Abs(effectiveOffset.x) > 1.15f)
            {
                effectiveOffset.x = Mathf.Sign(effectiveOffset.x) * 1.05f;
            }

            foreach (Transform doorTf in rootPintu.transform)
            {
                if (doorTf == null) continue;
                string dName = doorTf.name;

                // Ensure SlidingDoorController exists and is configured to slide left
                var sdc = doorTf.GetComponent<SlidingDoorController>();
                if (sdc == null)
                {
                    sdc = doorTf.gameObject.AddComponent<SlidingDoorController>();
                }
                sdc.SetSlideDuration(slideDuration);
                sdc.SetOpenOffset(effectiveOffset);

                // Ensure solid BoxCollider exists
                var col = doorTf.GetComponent<Collider>();
                if (col == null)
                {
                    var box = doorTf.gameObject.AddComponent<BoxCollider>();
                    box.size = new Vector3(0.015513732f, 0.028852351f, 0.020000003f);
                    box.center = new Vector3(0f, 0.0025441863f, 0f);
                    box.isTrigger = false;
                }

                // If not a quest-restricted door (PintuMasuk & PintuConPan), equip with ManualDoorInteraction
                bool isQuestDoor = dName == "PintuMasuk" || dName == "PintuConPan";
                if (!isQuestDoor)
                {
                    var manual = doorTf.GetComponent<ManualDoorInteraction>();
                    if (manual == null)
                    {
                        manual = doorTf.gameObject.AddComponent<ManualDoorInteraction>();
                    }

                    string friendlyName = GetFriendlyDoorName(dName);
                    manual.Initialize(friendlyName, effectiveOffset);
                    if (dName == MeetingRoomDoor)
                    {
                        manual.SetLocked(true, "Meeting Room Door is locked.");
                        sdc.BlockOpening();
                        col = doorTf.GetComponent<Collider>();
                        col.enabled = true;
                        col.isTrigger = false;
                    }
                    manualDoorsSetup++;
                }
                else
                {
                    questDoorsUpdated++;
                }
            }

            Debug.Log($"[ManualDoorManager] Setup {manualDoorsSetup} manual doors and updated {questDoorsUpdated} quest doors to slide left.");
        }

        private static string GetFriendlyDoorName(string rawName)
        {
            switch (rawName)
            {
                case "PintuJanitor": return "Janitor Door";
                case "PintuITRoom": return "IT Center Door";
                case "PintuLab": return "Laboratory Door";
                case MeetingRoomDoor: return "Meeting Room Door";
                case "PintuConRoom": return "Control Room Door";
                default: return "Door";
            }
        }
    }
}
