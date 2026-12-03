using UnityEngine;

namespace DeadMile
{
    // Only terrain and roads support the arcade vehicle. Crates, wrecks and roofs do not.
    public sealed class DriveableSurface : MonoBehaviour
    {
        public bool IsRoad;
    }
}
