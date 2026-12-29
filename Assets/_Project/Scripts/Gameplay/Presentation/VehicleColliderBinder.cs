using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Upgrades runtime Main Street vehicles (AmbientTown_Parked_*, AmbientTown_Traffic_*) into
    /// 4 distinct vintage Heartland vehicle styles (1970s Pickup Truck, 1980s Classic Sedan,
    /// Vintage Muscle Coupe, Family Station Wagon) with tinted windshields &amp; side windows,
    /// door panels, chrome handles, side mirrors, front grilles, chrome bumpers, glowing red
    /// taillights, and 4 hubcap wheels — AND ensures every static &amp; runtime vehicle in the
    /// scene has a solid BoxCollider so the player cannot walk through cars.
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

        private static readonly Color[] CarPalette =
        {
            new Color(0.68f, 0.18f, 0.16f, 1f), // Cherry Red Pickup
            new Color(0.20f, 0.54f, 0.58f, 1f), // 1970s Turquoise Sedan
            new Color(0.78f, 0.68f, 0.46f, 1f), // Heartland Cream Station Wagon
            new Color(0.22f, 0.36f, 0.58f, 1f), // Steel Blue Muscle Coupe
            new Color(0.20f, 0.45f, 0.28f, 1f)  // Forest Green Sedan
        };

        private float _nextScanTime;
        private int _scansRemaining = 6;
        private Material _glassMat;
        private Material _chromeMat;
        private Material _tireMat;
        private Material _tailLightMat;
        private Material _bedWoodMat;
        private Material[] _paintMats;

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
            EnsureMaterials();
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

        private void OnDestroy()
        {
            if (_glassMat != null) Destroy(_glassMat);
            if (_chromeMat != null) Destroy(_chromeMat);
            if (_tireMat != null) Destroy(_tireMat);
            if (_tailLightMat != null) Destroy(_tailLightMat);
            if (_bedWoodMat != null) Destroy(_bedWoodMat);
            if (_paintMats != null)
            {
                for (int i = 0; i < _paintMats.Length; i++)
                    if (_paintMats[i] != null) Destroy(_paintMats[i]);
            }
        }

        private void EnsureMaterials()
        {
            if (_glassMat != null) return;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) lit = Shader.Find("Standard");
            if (lit == null) return;

            Texture2D paintBase = Resources.Load<Texture2D>("Vehicles/T_Car_Paint_Base");
            Texture2D paintNrm = Resources.Load<Texture2D>("Vehicles/T_Car_Paint_Normal");
            Texture2D tireBase = Resources.Load<Texture2D>("Vehicles/T_Car_Tire_Base");
            Texture2D tireNrm = Resources.Load<Texture2D>("Vehicles/T_Car_Tire_Normal");

            _paintMats = new Material[CarPalette.Length];
            for (int i = 0; i < CarPalette.Length; i++)
            {
                Material m = new Material(lit);
                m.SetColor("_BaseColor", CarPalette[i]);
                m.SetFloat("_Metallic", 0.16f);
                m.SetFloat("_Smoothness", 0.72f);
                if (paintBase != null) { m.SetTexture("_BaseMap", paintBase); m.SetTextureScale("_BaseMap", new Vector2(1.5f, 1.5f)); }
                if (paintNrm != null) { m.SetTexture("_BumpMap", paintNrm); m.SetTextureScale("_BumpMap", new Vector2(1.5f, 1.5f)); m.EnableKeyword("_NORMALMAP"); }
                _paintMats[i] = m;
            }

            _glassMat = new Material(lit);
            _glassMat.SetColor("_BaseColor", new Color(0.10f, 0.16f, 0.22f, 1f));
            _glassMat.SetFloat("_Metallic", 0.25f);
            _glassMat.SetFloat("_Smoothness", 0.94f);

            _chromeMat = new Material(lit);
            _chromeMat.SetColor("_BaseColor", new Color(0.76f, 0.78f, 0.80f, 1f));
            _chromeMat.SetFloat("_Metallic", 0.72f);
            _chromeMat.SetFloat("_Smoothness", 0.88f);

            _tireMat = new Material(lit);
            _tireMat.SetColor("_BaseColor", new Color(0.16f, 0.16f, 0.18f, 1f));
            _tireMat.SetFloat("_Metallic", 0.02f);
            _tireMat.SetFloat("_Smoothness", 0.22f);
            if (tireBase != null) _tireMat.SetTexture("_BaseMap", tireBase);
            if (tireNrm != null) { _tireMat.SetTexture("_BumpMap", tireNrm); _tireMat.EnableKeyword("_NORMALMAP"); }

            _bedWoodMat = new Material(lit);
            _bedWoodMat.SetColor("_BaseColor", new Color(0.30f, 0.21f, 0.14f, 1f));
            _bedWoodMat.SetFloat("_Metallic", 0.02f);
            _bedWoodMat.SetFloat("_Smoothness", 0.25f);

            Shader emissive = Shader.Find("Underlord/EmissiveGlow");
            _tailLightMat = new Material(emissive != null ? emissive : lit);
            _tailLightMat.SetColor("_BaseColor", new Color(0.95f, 0.12f, 0.10f, 1f));
            if (_tailLightMat.HasProperty("_EmissionColor"))
                _tailLightMat.SetColor("_EmissionColor", new Color(1.4f, 0.12f, 0.08f, 1f));
        }

        private void ScanAndBind()
        {
            Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int streetIdx = 0;
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null) continue;
                string n = t.gameObject.name;
                if (!MatchesVehicle(n)) continue;
                EnsureColliderOnVehicle(t.gameObject, n);
                if (n.StartsWith("AmbientTown_", StringComparison.OrdinalIgnoreCase))
                {
                    UpgradeStreetVehicleVisuals(t, streetIdx);
                    streetIdx++;
                }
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

            if (name.StartsWith("AmbientTown_", StringComparison.OrdinalIgnoreCase))
            {
                BoxCollider bc = root.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.74f, 0f);
                bc.size = new Vector3(1.86f, 1.50f, 4.30f);
                return;
            }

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

        /// <summary>
        /// Replaces the crude 2-cube AmbientTown visuals with 4 distinct vintage vehicle silhouettes
        /// (0 = Pickup Truck, 1 = Classic Sedan, 2 = Station Wagon, 3 = Muscle Coupe) with doors,
        /// tinted windows, chrome handles, mirrors, grille, bumpers, taillights, and 4 hubcap wheels.
        /// </summary>
        private void UpgradeStreetVehicleVisuals(Transform root, int styleIndex)
        {
            if (root == null || _paintMats == null || _paintMats.Length == 0) return;
            if (root.Find("DetailedBody") != null) return;

            // Hide crude 2-cube & axle renderers while keeping their transforms intact.
            HideRenderer(root.Find("Body"));
            HideRenderer(root.Find("Cabin"));
            HideRenderer(root.Find("Wheel_Front"));
            HideRenderer(root.Find("Wheel_Rear"));

            GameObject shell = new GameObject("DetailedBody");
            Transform p = shell.transform;
            p.SetParent(root, false);

            Material paint = _paintMats[styleIndex % _paintMats.Length];
            int variant = styleIndex % 4; // 0: Pickup, 1: Sedan, 2: Wagon, 3: Coupe

            // Lower chassis body
            Part(p, "LowerBody", PrimitiveType.Cube, new Vector3(0f, 0.58f, 0f), new Vector3(1.80f, 0.54f, 4.24f), Quaternion.identity, paint);

            if (variant == 0)
            {
                // 1970s Pickup Truck: upright cab + open ribbed truck bed + tailgate
                Part(p, "Hood", PrimitiveType.Cube, new Vector3(0f, 0.88f, 1.32f), new Vector3(1.74f, 0.16f, 1.48f), Quaternion.identity, paint);
                Part(p, "CabRoof", PrimitiveType.Cube, new Vector3(0f, 1.48f, 0.12f), new Vector3(1.62f, 0.10f, 1.24f), Quaternion.identity, paint);
                Part(p, "CabCore", PrimitiveType.Cube, new Vector3(0f, 1.15f, 0.12f), new Vector3(1.56f, 0.58f, 1.16f), Quaternion.identity, paint);
                Part(p, "Windshield", PrimitiveType.Cube, new Vector3(0f, 1.18f, 0.72f), new Vector3(1.48f, 0.46f, 0.06f), Quaternion.Euler(-16f, 0f, 0f), _glassMat);
                Part(p, "RearGlass", PrimitiveType.Cube, new Vector3(0f, 1.18f, -0.47f), new Vector3(1.42f, 0.40f, 0.05f), Quaternion.identity, _glassMat);
                // Side cab windows + door panels + handles
                AddSideDoor(p, -1f, 0.12f, 1.02f, paint);
                AddSideDoor(p, 1f, 0.12f, 1.02f, paint);
                // Open truck bed floor + side walls
                Part(p, "BedFloor", PrimitiveType.Cube, new Vector3(0f, 0.84f, -1.32f), new Vector3(1.58f, 0.06f, 1.56f), Quaternion.identity, _bedWoodMat);
                Part(p, "BedWallL", PrimitiveType.Cube, new Vector3(-0.84f, 0.94f, -1.32f), new Vector3(0.12f, 0.22f, 1.62f), Quaternion.identity, paint);
                Part(p, "BedWallR", PrimitiveType.Cube, new Vector3(0.84f, 0.94f, -1.32f), new Vector3(0.12f, 0.22f, 1.62f), Quaternion.identity, paint);
                Part(p, "Tailgate", PrimitiveType.Cube, new Vector3(0f, 0.94f, -2.08f), new Vector3(1.78f, 0.22f, 0.10f), Quaternion.identity, paint);
            }
            else if (variant == 2)
            {
                // Family Station Wagon: long roof + cargo side windows + roof rack rails
                Part(p, "Hood", PrimitiveType.Cube, new Vector3(0f, 0.86f, 1.40f), new Vector3(1.74f, 0.12f, 1.32f), Quaternion.identity, paint);
                Part(p, "CabinCore", PrimitiveType.Cube, new Vector3(0f, 1.14f, -0.58f), new Vector3(1.60f, 0.56f, 2.74f), Quaternion.identity, paint);
                Part(p, "Roof", PrimitiveType.Cube, new Vector3(0f, 1.45f, -0.58f), new Vector3(1.62f, 0.08f, 2.70f), Quaternion.identity, paint);
                Part(p, "Windshield", PrimitiveType.Cube, new Vector3(0f, 1.16f, 0.80f), new Vector3(1.50f, 0.46f, 0.06f), Quaternion.Euler(-20f, 0f, 0f), _glassMat);
                Part(p, "RearGlass", PrimitiveType.Cube, new Vector3(0f, 1.16f, -1.96f), new Vector3(1.46f, 0.44f, 0.06f), Quaternion.Euler(14f, 0f, 0f), _glassMat);
                Part(p, "RackL", PrimitiveType.Cube, new Vector3(-0.62f, 1.52f, -0.75f), new Vector3(0.05f, 0.06f, 1.90f), Quaternion.identity, _chromeMat);
                Part(p, "RackR", PrimitiveType.Cube, new Vector3(0.62f, 1.52f, -0.75f), new Vector3(0.05f, 0.06f, 1.90f), Quaternion.identity, _chromeMat);
                AddSideDoor(p, -1f, 0.14f, 0.92f, paint);
                AddSideDoor(p, 1f, 0.14f, 0.92f, paint);
                AddSideDoor(p, -1f, -0.86f, 0.88f, paint);
                AddSideDoor(p, 1f, -0.86f, 0.88f, paint);
                // Cargo windows
                Part(p, "CargoWinL", PrimitiveType.Cube, new Vector3(-0.81f, 1.18f, -1.58f), new Vector3(0.03f, 0.36f, 0.56f), Quaternion.identity, _glassMat);
                Part(p, "CargoWinR", PrimitiveType.Cube, new Vector3(0.81f, 1.18f, -1.58f), new Vector3(0.03f, 0.36f, 0.56f), Quaternion.identity, _glassMat);
            }
            else if (variant == 3)
            {
                // Vintage Muscle Coupe: sleek lower cabin, long hood, fastback rear glass, chrome spoiler
                Part(p, "Hood", PrimitiveType.Cube, new Vector3(0f, 0.87f, 1.24f), new Vector3(1.74f, 0.12f, 1.62f), Quaternion.identity, paint);
                Part(p, "HoodStripe", PrimitiveType.Cube, new Vector3(0f, 0.935f, 1.24f), new Vector3(0.32f, 0.02f, 1.58f), Quaternion.identity, _chromeMat);
                Part(p, "CabinCore", PrimitiveType.Cube, new Vector3(0f, 1.09f, -0.26f), new Vector3(1.56f, 0.48f, 1.68f), Quaternion.identity, paint);
                Part(p, "Roof", PrimitiveType.Cube, new Vector3(0f, 1.35f, -0.22f), new Vector3(1.54f, 0.07f, 1.40f), Quaternion.identity, paint);
                Part(p, "Windshield", PrimitiveType.Cube, new Vector3(0f, 1.12f, 0.58f), new Vector3(1.46f, 0.42f, 0.06f), Quaternion.Euler(-26f, 0f, 0f), _glassMat);
                Part(p, "RearGlass", PrimitiveType.Cube, new Vector3(0f, 1.10f, -1.16f), new Vector3(1.42f, 0.44f, 0.06f), Quaternion.Euler(34f, 0f, 0f), _glassMat);
                Part(p, "Spoiler", PrimitiveType.Cube, new Vector3(0f, 0.92f, -2.02f), new Vector3(1.66f, 0.06f, 0.22f), Quaternion.identity, paint);
                AddSideDoor(p, -1f, -0.14f, 1.14f, paint);
                AddSideDoor(p, 1f, -0.14f, 1.14f, paint);
            }
            else
            {
                // 1980s Classic 4-Door Sedan
                Part(p, "Hood", PrimitiveType.Cube, new Vector3(0f, 0.86f, 1.36f), new Vector3(1.74f, 0.12f, 1.38f), Quaternion.identity, paint);
                Part(p, "CabinCore", PrimitiveType.Cube, new Vector3(0f, 1.13f, -0.20f), new Vector3(1.58f, 0.54f, 2.02f), Quaternion.identity, paint);
                Part(p, "Roof", PrimitiveType.Cube, new Vector3(0f, 1.42f, -0.20f), new Vector3(1.56f, 0.08f, 1.88f), Quaternion.identity, paint);
                Part(p, "Windshield", PrimitiveType.Cube, new Vector3(0f, 1.15f, 0.82f), new Vector3(1.48f, 0.45f, 0.06f), Quaternion.Euler(-22f, 0f, 0f), _glassMat);
                Part(p, "RearGlass", PrimitiveType.Cube, new Vector3(0f, 1.15f, -1.22f), new Vector3(1.44f, 0.44f, 0.06f), Quaternion.Euler(22f, 0f, 0f), _glassMat);
                AddSideDoor(p, -1f, 0.24f, 0.90f, paint);
                AddSideDoor(p, 1f, 0.24f, 0.90f, paint);
                AddSideDoor(p, -1f, -0.68f, 0.84f, paint);
                AddSideDoor(p, 1f, -0.68f, 0.84f, paint);
            }

            // Shared automotive trim: chrome grille, front/rear bumpers, taillights, side mirrors, 4 hubcap wheels
            Part(p, "FrontGrille", PrimitiveType.Cube, new Vector3(0f, 0.62f, 2.13f), new Vector3(1.10f, 0.26f, 0.06f), Quaternion.identity, _chromeMat);
            Part(p, "FrontBumper", PrimitiveType.Cube, new Vector3(0f, 0.36f, 2.17f), new Vector3(1.88f, 0.14f, 0.14f), Quaternion.identity, _chromeMat);
            Part(p, "RearBumper", PrimitiveType.Cube, new Vector3(0f, 0.36f, -2.17f), new Vector3(1.88f, 0.14f, 0.14f), Quaternion.identity, _chromeMat);
            Part(p, "TailLight_L", PrimitiveType.Cube, new Vector3(-0.66f, 0.68f, -2.13f), new Vector3(0.34f, 0.14f, 0.06f), Quaternion.identity, _tailLightMat);
            Part(p, "TailLight_R", PrimitiveType.Cube, new Vector3(0.66f, 0.68f, -2.13f), new Vector3(0.34f, 0.14f, 0.06f), Quaternion.identity, _tailLightMat);
            Part(p, "Mirror_L", PrimitiveType.Cube, new Vector3(-0.98f, 0.98f, 0.66f), new Vector3(0.16f, 0.10f, 0.10f), Quaternion.identity, _chromeMat);
            Part(p, "Mirror_R", PrimitiveType.Cube, new Vector3(0.98f, 0.98f, 0.66f), new Vector3(0.16f, 0.10f, 0.10f), Quaternion.identity, _chromeMat);

            // 4 individual wheels with silver hubcaps
            AddWheel(p, "Wheel_FL", -0.88f, 1.35f);
            AddWheel(p, "Wheel_FR", 0.88f, 1.35f);
            AddWheel(p, "Wheel_RL", -0.88f, -1.35f);
            AddWheel(p, "Wheel_RR", 0.88f, -1.35f);
        }

        private void AddSideDoor(Transform parent, float sideSign, float centerZ, float widthZ, Material paint)
        {
            string tag = sideSign < 0f ? "L" : "R";
            // Side door window
            Part(parent, "Win_" + tag + "_" + centerZ.ToString("0.0"), PrimitiveType.Cube,
                new Vector3(sideSign * 0.80f, 1.16f, centerZ), new Vector3(0.04f, 0.36f, widthZ * 0.84f), Quaternion.identity, _glassMat);
            // Subtle door seam frame + chrome door handle
            Part(parent, "DoorTrim_" + tag + "_" + centerZ.ToString("0.0"), PrimitiveType.Cube,
                new Vector3(sideSign * 0.91f, 0.62f, centerZ), new Vector3(0.02f, 0.04f, widthZ * 0.92f), Quaternion.identity, _chromeMat);
            Part(parent, "Handle_" + tag + "_" + centerZ.ToString("0.0"), PrimitiveType.Cube,
                new Vector3(sideSign * 0.92f, 0.78f, centerZ - widthZ * 0.28f), new Vector3(0.04f, 0.04f, 0.16f), Quaternion.identity, _chromeMat);
        }

        private void AddWheel(Transform parent, string name, float x, float z)
        {
            Quaternion rot = Quaternion.Euler(0f, 0f, 90f);
            Part(parent, name + "_Tire", PrimitiveType.Cylinder, new Vector3(x, 0.32f, z), new Vector3(0.64f, 0.13f, 0.64f), rot, _tireMat);
            Part(parent, name + "_Hub", PrimitiveType.Cylinder, new Vector3(x + (x < 0f ? -0.02f : 0.02f), 0.32f, z), new Vector3(0.36f, 0.135f, 0.36f), rot, _chromeMat);
        }

        private static void Part(Transform parent, string name, PrimitiveType kind, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(kind);
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }

        private static void HideRenderer(Transform t)
        {
            if (t == null) return;
            Renderer r = t.GetComponent<Renderer>();
            if (r != null) r.enabled = false;
        }
    }
}
