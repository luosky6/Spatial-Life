// SP00 spike. Not yet compiled or run in Unity.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpatialLife.Spikes.Sp00
{
    /// <summary>Requests the target refresh rate and logs frame time statistics per window.</summary>
    public sealed class Sp00FrameStats : MonoBehaviour
    {
        [SerializeField] private float targetRefreshHz = 72f;
        [SerializeField] private float warmupSeconds = 10f;
        [SerializeField] private float reportIntervalSeconds = 5f;
        [Tooltip("A frame longer than this many refresh periods counts as slow.")]
        [SerializeField] private float slowFramePeriods = 1.5f;

        private readonly List<float> frameMs = new List<float>(1024);
        private float warmupLeft;
        private float windowSeconds;

        private void Start()
        {
            warmupLeft = warmupSeconds;

            var available = OVRManager.display.displayFrequenciesAvailable;
            Debug.Log($"[SP00] refresh available={string.Join("/", available)} before={OVRPlugin.systemDisplayFrequency}");
            if (Array.Exists(available, hz => Mathf.Approximately(hz, targetRefreshHz)))
            {
                OVRPlugin.systemDisplayFrequency = targetRefreshHz;
            }
            else
            {
                Debug.LogWarning($"[SP00] {targetRefreshHz} Hz is not in the available list");
            }
        }

        private void OnApplicationPause(bool paused)
        {
            // Headset removal would otherwise show up as one very long frame.
            warmupLeft = warmupSeconds;
            windowSeconds = 0f;
            frameMs.Clear();
        }

        private void Update()
        {
            var delta = Time.unscaledDeltaTime;
            if (warmupLeft > 0f)
            {
                warmupLeft -= delta;
                return;
            }

            frameMs.Add(delta * 1000f);
            windowSeconds += delta;
            if (windowSeconds >= reportIntervalSeconds)
            {
                Report();
                windowSeconds = 0f;
                frameMs.Clear();
            }
        }

        private void Report()
        {
            var refresh = OVRPlugin.systemDisplayFrequency;
            var slowMs = refresh > 0f ? slowFramePeriods * 1000f / refresh : float.MaxValue;
            var slow = 0;
            var total = 0f;
            foreach (var ms in frameMs)
            {
                total += ms;
                if (ms > slowMs)
                {
                    slow++;
                }
            }

            frameMs.Sort();
            var count = frameMs.Count;
            var p99 = frameMs[Mathf.Clamp(Mathf.CeilToInt(count * 0.99f) - 1, 0, count - 1)];
            Debug.Log($"[SP00] frames n={count} fps={count / windowSeconds:F1} avgMs={total / count:F2} " +
                      $"p99Ms={p99:F2} maxMs={frameMs[count - 1]:F2} slow={slow} refresh={refresh:F0}");
        }
    }
}
