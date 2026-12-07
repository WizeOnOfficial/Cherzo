using UnityEngine;

namespace GameDevelopmentProject.Quest.Uas
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class UasRescueArenaTrigger : MonoBehaviour
    {
        [SerializeField] private UasRescueController rescue;

        private void OnTriggerEnter(Collider other) => TryStart(other);
        private void OnTriggerStay(Collider other) => TryStart(other);

        private void TryStart(Collider other)
        {
            if (rescue != null && other.GetComponentInParent<PlayerInputScript>() is PlayerInputScript player)
                rescue.TryStart(player);
        }
    }
}
