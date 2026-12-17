// SP00 spike. Not yet compiled or run in Unity.
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace SpatialLife.Spikes.Sp00
{
    /// <summary>Puts one cube on the floor in front of the user once the room is known.</summary>
    public sealed class Sp00FloorCube : MonoBehaviour
    {
        [SerializeField] private Sp00RoomReport roomReport;
        [Tooltip("Assign a URP material; the primitive's default material may render pink in a build.")]
        [SerializeField] private Material cubeMaterial;
        [SerializeField] private float cubeSizeMeters = 0.2f;
        [SerializeField] private float distanceMeters = 1.0f;
        [SerializeField] private float searchStepDegrees = 45f;

        private GameObject cube;

        private void Awake()
        {
            // Subscribed in Awake so it happens before Sp00RoomReport.Start can load the scene.
            if (roomReport != null)
            {
                roomReport.RoomReady += Place;
            }
            else
            {
                Debug.LogError("[SP00] Sp00FloorCube has no Room Report assigned");
            }
        }

        private void OnDestroy()
        {
            if (roomReport != null)
            {
                roomReport.RoomReady -= Place;
            }
        }

        private void Place(MRUKRoom room)
        {
            var floor = room.FloorAnchor;
            var head = Camera.main;
            if (floor == null || head == null)
            {
                Debug.LogError($"[SP00] cannot place cube floor={floor != null} camera={head != null}");
                return;
            }

            var position = FindSpot(room, floor, head.transform);

            if (cube == null)
            {
                cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = "SP00 Floor Cube";
                if (cubeMaterial != null)
                {
                    cube.GetComponent<Renderer>().sharedMaterial = cubeMaterial;
                }
            }

            cube.transform.localScale = Vector3.one * cubeSizeMeters;
            cube.transform.position = position;
            Debug.Log($"[SP00] cube position={position:F3} floorY={floor.transform.position.y:F3} " +
                      $"headHeight={head.transform.position.y - floor.transform.position.y:F2}");
        }

        private Vector3 FindSpot(MRUKRoom room, MRUKAnchor floor, Transform head)
        {
            var height = floor.transform.position.y + cubeSizeMeters * 0.5f;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            if (forward == Vector3.zero)
            {
                forward = Vector3.forward;
            }

            var step = Mathf.Max(searchStepDegrees, 1f);
            for (var angle = 0f; angle < 360f; angle += step)
            {
                var candidate = head.position + Quaternion.AngleAxis(angle, Vector3.up) * forward * distanceMeters;
                candidate.y = height;
                if (room.IsPositionInRoom(candidate) && !room.IsPositionInSceneVolume(candidate))
                {
                    return candidate;
                }
            }

            Debug.LogWarning("[SP00] no free spot near the user; using the floor centre");
            var center = floor.GetAnchorCenter();
            center.y = height;
            return center;
        }
    }
}
