using UnityEngine;

namespace SundownCounty.Core
{
    /// <summary>
    /// Physics layers. Vehicles and pedestrian bodies don't physically collide (a car would otherwise stop dead
    /// against a kinematic pedestrian); hits are detected by each pedestrian's trigger instead.
    /// </summary>
    public static class GameLayers
    {
        public const int Vehicle = 8;
        public const int Pedestrian = 9;
        public const int MapOnly = 10;     // minimap blips / GPS (gameplay camera never renders this layer)
        public const int NavRoadArea = 3; // NavMesh area index for roads (high cost -> pedestrians use crosswalks)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Apply()
        {
            Physics.IgnoreLayerCollision(Vehicle, Pedestrian, true);
        }

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }
    }
}
