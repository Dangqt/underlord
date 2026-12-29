using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Ensures every vehicle in gameplay scenes — both static lot/motel vehicles (Hero_MotelPickup,
    /// Hero_MotelSedan, Prop_Hands_Sedan, CD_East_Pickup) and runtime Main Street vehicles
    /// (AmbientTown_Parked_*, AmbientTown_Traffic_*) — has a solid BoxCollider so the player
    /// cannot walk through cars. Keeps AmbientTownAtmosphere's own collider-free contract intact.
    /// </summary>
    public sealed class VehicleColliderBinder : MonoBehaviour
    {
        private static readonly string[] VehiclePrefixes =
        {
            "AmbientTown_Parked_",
            "AmbientTown_Traffic_",
            "Hero_MotelPickup",
            "Hero_MotelSedan",
            "Prop_Hands_Sedan",
            "CD_East_Pickup"
        };

        private float _nextScanTime;
        private int _scansRemaining = 6;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInActiveScene();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureInActiveScene();
        }

        private static void EnsureInActiveScene()
        {
            string name = SceneManager.GetActiveScene().name ?? "";
            if (!name.StartsWith("City_", StringComparison.OrdinalIgnoreCase)) return;
            if (FindAnyObjectByType<VehicleColliderBinder>() != null) return;
            GameObject go = new GameObject("VehicleColliderBinder");
            go.AddComponent<VehicleColliderBinder>();
        }

        private void Start()
        {
            ScanAndBind();
            _nextScanTime = Time.time + 0.5f;
        }

        private void Update()
        {
            if (_scansRemaining <= 0) return;
            if (Time.time < _nextScanTime) return;
            _scansRemaining--;
            _nextScanTime = Time.time + 1.0f;
            ScanAndBind();
        }

        private static void ScanAndBind()
        {
            Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null) continue;
                string n = t.gameObject.name;
                if (!MatchesVehicle(n)) continue;
                EnsureColliderOnVehicle(t.gameObject, n);
            }
        }

        private static bool MatchesVehicle(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            for (int i = 0; i < VehiclePrefixes.Length; i++)
            {
                if (name.StartsWith(VehiclePrefixes[i], StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static void EnsureColliderOnVehicle(GameObject root, string name)
        {
            if (root.GetComponent<Collider>() != null) return;

            // Runtime AmbientTown silhouettes have known exact local dimensions (1.82 x 1.48 x 4.24).
            if (name.StartsWith("AmbientTown_", StringComparison.OrdinalIgnoreCase))
            {
                BoxCollider bc = root.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.74f, 0f);
                bc.size = new Vector3(1.82f, 1.48f, 4.24f);
                return;
            }

            // Static sculpted vehicles: compute tight local bounding box from child renderers.
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;
            Bounds worldBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                if (renderers[i] != null) worldBounds.Encapsulate(renderers[i].bounds);
            }
            if (worldBounds.size.sqrMagnitude < 0.05f) return;

            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = root.transform.InverseTransformPoint(worldBounds.center);
            Vector3 lossy = root.transform.lossyScale;
            float sx = Mathf.Abs(lossy.x) > 0.001f ? Mathf.Abs(lossy.x) : 1f;
            float sy = Mathf.Abs(lossy.y) > 0.001f ? Mathf.Abs(lossy.y) : 1f;
            float sz = Mathf.Abs(lossy.z) > 0.001f ? Mathf.Abs(lossy.z) : 1f;
            box.size = new Vector3(worldBounds.size.x / sx, worldBounds.size.y / sy, worldBounds.size.z / sz);
        }
    }
}
