// SP00 spike. Not yet compiled or run in Unity.
using System;
using Meta.XR.MRUtilityKit;
using UnityEngine;
using UnityEngine.Android;

namespace SpatialLife.Spikes.Sp00
{
    /// <summary>Loads the room from the device and logs its planes and volume bounds.</summary>
    public sealed class Sp00RoomReport : MonoBehaviour
    {
        /// <summary>Raised once the scene is loaded and a current room exists.</summary>
        public event Action<MRUKRoom> RoomReady;

        private void Start()
        {
            if (MRUK.Instance == null)
            {
                Debug.LogError("[SP00] no MRUK instance in the scene");
                return;
            }

            MRUK.Instance.RegisterSceneLoadedCallback(OnSceneLoaded);

            if (Permission.HasUserAuthorizedPermission(OVRPermissionsRequester.ScenePermission))
            {
                Load();
                return;
            }

            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => Load();
            callbacks.PermissionDenied += _ => Debug.LogError("[SP00] scene permission denied");
            Permission.RequestUserPermission(OVRPermissionsRequester.ScenePermission, callbacks);
        }

        private async void Load()
        {
            try
            {
                var start = Time.realtimeSinceStartup;
                var result = await MRUK.Instance.LoadSceneFromDevice();
                Debug.Log($"[SP00] load result={result} seconds={Time.realtimeSinceStartup - start:F2}");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        private void OnSceneLoaded()
        {
            var room = MRUK.Instance.GetCurrentRoom();
            if (room == null)
            {
                Debug.LogError("[SP00] scene loaded but there is no room; run Space Setup on the headset");
                return;
            }

            var planes = 0;
            var volumes = 0;
            foreach (var anchor in room.Anchors)
            {
                var line = $"[SP00] anchor label={anchor.Label} center={anchor.GetAnchorCenter():F2}";

                if (anchor.PlaneRect.HasValue)
                {
                    planes++;
                    line += $" plane={anchor.PlaneRect.Value.size:F2}";
                }

                if (anchor.VolumeBounds.HasValue)
                {
                    volumes++;
                    line += $" volume={anchor.VolumeBounds.Value.size:F2}";
                }

                Debug.Log(line);
            }

            Debug.Log($"[SP00] room summary rooms={MRUK.Instance.Rooms.Count} anchors={room.Anchors.Count} " +
                      $"planes={planes} volumes={volumes} os=\"{SystemInfo.operatingSystem}\" unity={Application.unityVersion}");

            RoomReady?.Invoke(room);
        }
    }
}
