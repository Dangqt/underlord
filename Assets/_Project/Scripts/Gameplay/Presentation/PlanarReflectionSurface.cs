using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Underlord.Gameplay
{
    /// <summary>
    /// VT-02: planar reflection surface for the wet-street puddles (the "Underlord/PuddleWet" shader
    /// samples its mirror RT with the main camera's screen UV). Put it on a Wet_Puddle_* quad on
    /// layer 4 (Unity's built-in "Water" layer). View-only: no WorldState, no gameplay state.
    ///
    /// What it does every LateUpdate (camera rendering starts after LateUpdate, so the mirror RT is
    /// ready for the same frame):
    ///   1. Main camera = Camera.main, re-cached every 0.5 s (null-safe; nothing renders without one).
    ///   2. Gate: skip when the main camera is beyond maxDistance or lies on the plane itself
    ///      (ShouldRender); the last reflection texture simply stays bound.
    ///   3. Lazy off-screen camera "PlanarReflectionCam" (disabled, never rendered by the engine;
    ///      rendered manually with Camera.Render()): URP Base camera, no post-processing (the main
    ///      camera's ACES pass tonemaps the blended puddle once), shadows on, no depth/opaque copies.
    ///      cullingMask = reflectLayers without layer 4 (Water) and without this object's layer.
    ///      targetTexture = a 512x512 RT (textureWidth/Height, recreated on size change).
    ///   4. Mirror: transform.position = main camera position mirrored across the plane through
    ///      transform.position + normal * planeHeightOffset (normal = transform.TransformDirection(
    ///      planeNormalLocal); the Unity Quad's face normal is local -Z, so a quad laid flat with
    ///      rotation x = 90 points world up — transform.up would be horizontal for such a quad).
    ///      mirror.transform.rotation = LookRotation(reflected forward, reflected up).
    ///      The view matrix is main.worldToCameraMatrix * Reflection4x4(plane); the projection is the
    ///      main projection with an oblique near plane at the waterline (Lengyel,
    ///      CalculateObliqueMatrix) pushed up by clipPlaneOffset. The reflected view flips winding,
    ///      so the render runs under GL.invertCulling = true. Because the reflection camera shares
    ///      the main projection, a point on the plane lands on the same screen pixel in both cameras
    ///      and the shader samples the RT with the main camera's screen UV (no horizontal flip).
    ///   5. Binds _ReflectionTex on this object's Renderer through a cached MaterialPropertyBlock
    ///      (only re-applied when the texture changes; zero per-frame allocations).
    ///
    /// OnDestroy destroys the mirror camera object and releases/destroys the RT.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlanarReflectionSurface : MonoBehaviour
    {
        /// <summary>Unity's built-in layer 4 ("Water"): puddles live there and the mirror never renders that layer.</summary>
        public const int WaterLayer = 4;

        private const string MirrorCameraObjectName = "PlanarReflectionCam";
        private const float MainCameraRefreshSeconds = 0.5f;
        private const float PlaneEpsilon = 0.0001f;

        private static readonly int ReflectionTexId = Shader.PropertyToID("_ReflectionTex");

        [Header("Plane")]
        [Tooltip("Local-space normal of the puddle surface. Unity's Quad primitive has its face normal along local -Z; with the quad laid flat (rotation x = 90) that points world up. Use (0,1,0) for a mesh whose normal is local +Y.")]
        [SerializeField] private Vector3 planeNormalLocal = new Vector3(0f, 0f, -1f);
        [Tooltip("Metres the mirror plane is raised along the plane normal from transform.position.")]
        [SerializeField] private float planeHeightOffset = 0.01f;
        [Tooltip("Metres the oblique near clip plane is pushed along the normal so geometry at the waterline is not clipped.")]
        [SerializeField] private float clipPlaneOffset = 0.02f;

        [Header("Reflection texture")]
        [Tooltip("Reflection render texture width in pixels.")]
        [SerializeField] private int textureWidth = 512;
        [Tooltip("Reflection render texture height in pixels.")]
        [SerializeField] private int textureHeight = 512;
        [Tooltip("The mirror camera is only rendered while the main camera is within this distance (metres) of the surface. 0 or less = no distance limit.")]
        [SerializeField] private int maxDistance = 45;
        [Tooltip("Layers the mirror camera renders. Layer 4 (built-in Water, where the puddles live) is always excluded.")]
        [SerializeField] private LayerMask reflectLayers = ~(1 << WaterLayer);
        [Tooltip("On: the mirror camera clears with the skybox. Off: it clears to a dark version of RenderSettings.fogColor.")]
        [SerializeField] private bool includeSkybox = true;

        private Camera _mirrorCamera;
        private GameObject _mirrorCameraObject;
        private RenderTexture _reflectionTexture;
        private Renderer _surfaceRenderer;
        private MaterialPropertyBlock _block;
        private Texture _boundTexture;
        private Camera _mainCamera;
        private float _nextMainCameraRefresh;
        private bool _isRendering;

        /// <summary>The reflection RenderTexture (null until the first render). Released and destroyed in OnDestroy.</summary>
        public RenderTexture ReflectionTexture { get { return _reflectionTexture; } }

        /// <summary>The off-screen mirror camera on the "PlanarReflectionCam" object (null until the first render).</summary>
        public Camera MirrorCamera { get { return _mirrorCamera; } }

        /// <summary>True when the last LateUpdate/RenderNow actually rendered the mirror camera.</summary>
        public bool IsRendering { get { return _isRendering; } }

        /// <summary>Read-only LayerMask value used for the mirror camera (layer 4 and the own layer are stripped at render time).</summary>
        public LayerMask ReflectLayers { get { return reflectLayers; } }

        // ------------------------------------------------------------------ Unity lifecycle

        private void Awake()
        {
            _surfaceRenderer = GetComponent<Renderer>();
        }

        private void LateUpdate()
        {
            // -batchmode -nographics (PlayMode test runs / headless boots) has no graphics device: a manual
            // camera render + RenderTexture.Create would only log errors and spam SetConstantBuffer. Skip.
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                _isRendering = false;
                return;
            }
            Camera main = ResolveMainCamera();
            if (main == null)
            {
                _isRendering = false;
                return;
            }
            RenderNow(main);
        }

        private void OnDestroy()
        {
            if (_mirrorCameraObject != null) Destroy(_mirrorCameraObject);
            else if (_mirrorCamera != null) Destroy(_mirrorCamera.gameObject);
            _mirrorCameraObject = null;
            _mirrorCamera = null;
            if (_reflectionTexture != null)
            {
                _reflectionTexture.Release();
                Destroy(_reflectionTexture);
                _reflectionTexture = null;
            }
            _boundTexture = null;
            _block = null;
            _surfaceRenderer = null;
            _mainCamera = null;
            _isRendering = false;
        }

        // ------------------------------------------------------------------ public API

        /// <summary>
        /// World-space mirror plane: point = transform.position + normal * planeHeightOffset,
        /// normal = normalized transform.TransformDirection(planeNormalLocal) (fallback transform.up).
        /// </summary>
        public void GetPlane(out Vector3 planePoint, out Vector3 planeNormal)
        {
            planeNormal = SurfaceNormal();
            planePoint = transform.position + planeNormal * planeHeightOffset;
        }

        /// <summary>
        /// True when the surface would render the mirror for <paramref name="main"/>: a real camera
        /// (not null, not the mirror camera, active and enabled), on the front side of the plane
        /// (any nonzero side counts, so camera above or quad flipped both work) and within
        /// maxDistance (maxDistance &lt;= 0 = unlimited).
        /// </summary>
        public bool ShouldRender(Camera main)
        {
            if (main == null || main == _mirrorCamera) return false;
            if (!main.isActiveAndEnabled) return false;
            Vector3 normal = SurfaceNormal();
            Vector3 planePoint = transform.position + normal * planeHeightOffset;
            Vector3 toCamera = main.transform.position - planePoint;
            float side = Vector3.Dot(toCamera, normal);
            if (Mathf.Abs(side) <= PlaneEpsilon) return false;
            if (maxDistance > 0 && toCamera.sqrMagnitude > (float)maxDistance * maxDistance) return false;
            return true;
        }

        /// <summary>
        /// Renders the mirror camera for <paramref name="main"/> right now: mirrors view/projection
        /// across the plane with an oblique near clip, renders into the reflection texture and binds
        /// _ReflectionTex on this object's Renderer (MaterialPropertyBlock). No-op (IsRendering = false)
        /// when <paramref name="main"/> is null / the mirror camera / gated out by ShouldRender.
        /// Never throws without a Renderer, and works without a GameManager.
        /// </summary>
        public void RenderNow(Camera main)
        {
            _isRendering = false;
            if (main == null || main == _mirrorCamera) return;

            Vector3 normal = SurfaceNormal();
            Vector3 planePoint = transform.position + normal * planeHeightOffset;
            Vector3 toCamera = main.transform.position - planePoint;
            float side = Vector3.Dot(toCamera, normal);
            if (Mathf.Abs(side) <= PlaneEpsilon) return;
            if (maxDistance > 0 && toCamera.sqrMagnitude > (float)maxDistance * maxDistance) return;
            // Plane normal oriented toward the camera: the oblique keep side is the camera side.
            Vector3 clipNormal = side > 0f ? normal : -normal;

            EnsureMirrorCamera();
            EnsureReflectionTexture();
            if (_mirrorCamera == null || _reflectionTexture == null) return;

            Camera mirror = _mirrorCamera;

            // Culling: reflectLayers minus layer 4 (built-in Water / the puddles) minus this object's layer.
            int mask = reflectLayers.value & ~(1 << WaterLayer);
            int ownLayer = gameObject != null ? gameObject.layer : 0;
            mask &= ~(1 << ownLayer);
            mirror.cullingMask = mask;

            // Output and clear state.
            mirror.targetTexture = _reflectionTexture;
            mirror.clearFlags = includeSkybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            if (!includeSkybox)
            {
                Color fog = RenderSettings.fogColor;
                mirror.backgroundColor = new Color(fog.r * 0.5f, fog.g * 0.5f, fog.b * 0.5f, 1f);
            }
            mirror.depth = main.depth - 10f;
            mirror.allowHDR = false;
            mirror.allowMSAA = false;
            mirror.nearClipPlane = main.nearClipPlane;
            mirror.farClipPlane = main.farClipPlane;
            mirror.orthographic = main.orthographic;

            // Mirrored transform (position + reflected forward/up).
            mirror.transform.position = MirrorPosition(main.transform.position, planePoint, normal);
            Vector3 forward = MirrorDirection(main.transform.forward, normal);
            Vector3 up = MirrorDirection(main.transform.up, normal);
            if (forward.sqrMagnitude > 1e-8f && up.sqrMagnitude > 1e-8f)
            {
                mirror.transform.rotation = Quaternion.LookRotation(forward, up);
            }

            // View = main view reflected across the plane: a point on the plane maps to the same
            // screen pixel in both cameras, so the shader can sample the RT with the main camera's
            // screen UV (the reflection is not mirrored left-right on screen).
            Matrix4x4 reflection = Reflection4x4(normal, planePoint);
            mirror.worldToCameraMatrix = main.worldToCameraMatrix * reflection;

            // Oblique near plane at the waterline, pushed clipPlaneOffset toward the camera side.
            Vector3 clipPoint = planePoint + clipNormal * clipPlaneOffset;
            Vector4 clipPlane = CameraSpacePlane(mirror.worldToCameraMatrix, clipPoint, clipNormal, 1f);
            mirror.projectionMatrix = CalculateObliqueMatrix(main.projectionMatrix, clipPlane);

            // The reflected view flips triangle winding: render with inverted culling.
            bool previousCulling = GL.invertCulling;
            GL.invertCulling = true;
            try
            {
                mirror.Render();
            }
            finally
            {
                GL.invertCulling = previousCulling;
            }

            _isRendering = true;
            BindReflectionTexture();
        }

        // ------------------------------------------------------------------ static math helpers

        /// <summary>Mirror of a position across the plane (planePoint, planeNormal).</summary>
        public static Vector3 MirrorPosition(Vector3 position, Vector3 planePoint, Vector3 planeNormal)
        {
            Vector3 n = planeNormal.normalized;
            return position - 2f * Vector3.Dot(position - planePoint, n) * n;
        }

        /// <summary>Mirror of a direction across the plane with normal <paramref name="planeNormal"/>.</summary>
        public static Vector3 MirrorDirection(Vector3 direction, Vector3 planeNormal)
        {
            Vector3 n = planeNormal.normalized;
            return direction - 2f * Vector3.Dot(direction, n) * n;
        }

        /// <summary>Householder reflection matrix of the plane: p -> p - 2 n (n . (p - planePoint)).</summary>
        public static Matrix4x4 Reflection4x4(Vector3 planeNormal, Vector3 planePoint)
        {
            Vector3 n = planeNormal.normalized;
            float d = Vector3.Dot(n, planePoint);
            Matrix4x4 m = Matrix4x4.identity;
            m.m00 = 1f - 2f * n.x * n.x; m.m01 = -2f * n.x * n.y; m.m02 = -2f * n.x * n.z; m.m03 = 2f * d * n.x;
            m.m10 = -2f * n.y * n.x; m.m11 = 1f - 2f * n.y * n.y; m.m12 = -2f * n.y * n.z; m.m13 = 2f * d * n.y;
            m.m20 = -2f * n.z * n.x; m.m21 = -2f * n.z * n.y; m.m22 = 1f - 2f * n.z * n.z; m.m23 = 2f * d * n.z;
            m.m30 = 0f; m.m31 = 0f; m.m32 = 0f; m.m33 = 1f;
            return m;
        }

        /// <summary>
        /// World-space plane (planePoint, planeNormal) in the camera space of <paramref name="worldToCamera"/>
        /// as a plane vector (nx, ny, nz, d): points with nx*x + ny*y + nz*z + d &gt;= 0 are on the
        /// keep side (the side <paramref name="sideSign"/> * planeNormal points to).
        /// </summary>
        public static Vector4 CameraSpacePlane(Matrix4x4 worldToCamera, Vector3 planePoint, Vector3 planeNormal, float sideSign)
        {
            Vector3 camPoint = worldToCamera.MultiplyPoint(planePoint);
            Vector3 camNormal = worldToCamera.MultiplyVector(planeNormal).normalized * sideSign;
            return new Vector4(camNormal.x, camNormal.y, camNormal.z, -Vector3.Dot(camPoint, camNormal));
        }

        /// <summary>
        /// Eric Lengyel's oblique near-plane clip: replaces the near plane of <paramref name="projection"/>
        /// with the camera-space plane <paramref name="clipPlane"/> (keep side &gt;= 0) so nothing below
        /// the puddle is reflected. Points on the plane map to clip.z = -clip.w; points behind it are clipped.
        /// </summary>
        public static Matrix4x4 CalculateObliqueMatrix(Matrix4x4 projection, Vector4 clipPlane)
        {
            Matrix4x4 oblique = projection;
            Vector4 q = projection.inverse * new Vector4(
                Mathf.Sign(clipPlane.x),
                Mathf.Sign(clipPlane.y),
                1f,
                1f);
            float denom = Vector4.Dot(clipPlane, q);
            if (Mathf.Abs(denom) < 1e-8f) return projection; // degenerate plane: leave the projection untouched
            Vector4 c = clipPlane * (2f / denom);
            // row 3 (clip z) = c - row 4 (clip w)
            oblique[2, 0] = c.x - projection[3, 0];
            oblique[2, 1] = c.y - projection[3, 1];
            oblique[2, 2] = c.z - projection[3, 2];
            oblique[2, 3] = c.w - projection[3, 3];
            return oblique;
        }

        // ------------------------------------------------------------------ internals

        private Vector3 SurfaceNormal()
        {
            Vector3 n = transform.TransformDirection(planeNormalLocal);
            if (n.sqrMagnitude > 1e-8f) return n.normalized;
            Vector3 up = transform.up;
            return up.sqrMagnitude > 1e-8f ? up.normalized : Vector3.up;
        }

        private Camera ResolveMainCamera()
        {
            float now = Time.unscaledTime;
            if (now < _nextMainCameraRefresh && IsUsableMain(_mainCamera)) return _mainCamera;
            _nextMainCameraRefresh = now + MainCameraRefreshSeconds;
            Camera main = Camera.main;
            if (main != null && main != _mirrorCamera && main.isActiveAndEnabled)
            {
                _mainCamera = main;
            }
            else if (!IsUsableMain(_mainCamera))
            {
                _mainCamera = null;
            }
            return _mainCamera;
        }

        private bool IsUsableMain(Camera cam)
        {
            return cam != null && cam != _mirrorCamera && cam.isActiveAndEnabled;
        }

        private void EnsureMirrorCamera()
        {
            if (_mirrorCamera != null) return;
            GameObject go = new GameObject(MirrorCameraObjectName);
            _mirrorCameraObject = go;
            go.layer = WaterLayer;
            Camera cam = go.AddComponent<Camera>();
            cam.enabled = false; // manual render only (RenderNow), never rendered by the engine
            UniversalAdditionalCameraData urp = go.GetComponent<UniversalAdditionalCameraData>();
            if (urp == null) urp = go.AddComponent<UniversalAdditionalCameraData>();
            urp.renderType = CameraRenderType.Base;
            urp.renderPostProcessing = false; // the main camera's ACES pass tonemaps the blended puddle once
            urp.renderShadows = true;
            urp.requiresDepthTexture = false;
            urp.requiresColorTexture = false;
            _mirrorCamera = cam;
        }

        private void EnsureReflectionTexture()
        {
            int w = Mathf.Max(16, textureWidth);
            int h = Mathf.Max(16, textureHeight);
            if (_reflectionTexture != null && (_reflectionTexture.width != w || _reflectionTexture.height != h))
            {
                _reflectionTexture.Release();
                Destroy(_reflectionTexture);
                _reflectionTexture = null;
                _boundTexture = null;
            }
            if (_reflectionTexture != null) return;

            RenderTexture rt = new RenderTexture(w, h, 16, RenderTextureFormat.Default);
            rt.name = "PlanarReflection_" + name;
            rt.wrapMode = TextureWrapMode.Clamp;
            rt.filterMode = FilterMode.Bilinear;
            rt.antiAliasing = 1;
            rt.useMipMap = false;
            rt.autoGenerateMips = false;
            if (!rt.Create())
            {
                Destroy(rt);
                return;
            }
            _reflectionTexture = rt;
        }

        private void BindReflectionTexture()
        {
            if (_surfaceRenderer == null) _surfaceRenderer = GetComponent<Renderer>();
            if (_surfaceRenderer == null || _reflectionTexture == null) return;
            if (_block == null)
            {
                _block = new MaterialPropertyBlock();
                _surfaceRenderer.GetPropertyBlock(_block);
            }
            if (!ReferenceEquals(_boundTexture, _reflectionTexture))
            {
                _block.SetTexture(ReflectionTexId, _reflectionTexture);
                _surfaceRenderer.SetPropertyBlock(_block);
                _boundTexture = _reflectionTexture;
            }
        }
    }
}
