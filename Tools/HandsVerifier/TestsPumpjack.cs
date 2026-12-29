using System;
using System.Collections.Generic;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// AAA Wave 4 first-person tactile polish source guards (Rocco): crosshair interaction pulse
    /// (CrosshairFormat + CrosshairUI), landing-dip camera pulse (CameraFeel + PlayerController)
    /// and the ambient pumpjack nod (AmbientPumpjackRules + AmbientPumpjackMotion). Pure maths is
    /// covered by EditMode AmbientMotionTests / CameraFeelTests (WarRoomVerifier) and the real
    /// components by the rocco_camera_feel_verify harness; these guards pin the wiring / bounds /
    /// no-per-frame-alloc / bootstrap / reduced-motion contracts on the real source text.
    /// </summary>
    public static partial class Tests
    {
        public static void RegisterWave4Rocco(List<KeyValuePair<string, Action>> l)
        {
            l.Add(T("Wave4Rocco_PureHelpers_EngineFree_SourceGuard", Wave4Rocco_PureHelpers_EngineFree_SourceGuard));
            l.Add(T("Wave4Rocco_CrosshairUI_Bootstrap_Canvas_Visibility_SourceGuard", Wave4Rocco_CrosshairUI_Bootstrap_Canvas_Visibility_SourceGuard));
            l.Add(T("Wave4Rocco_LandingDip_CameraFeel_PlayerController_SourceGuard", Wave4Rocco_LandingDip_CameraFeel_PlayerController_SourceGuard));
            l.Add(T("Wave4Rocco_AmbientPumpjackMotion_Bootstrap_Nod_SourceGuard", Wave4Rocco_AmbientPumpjackMotion_Bootstrap_Nod_SourceGuard));
            l.Add(T("Wave4Rocco_PumpjackAxis_PrimitiveZ_HeroX_Preference_SourceGuard", Wave4Rocco_PumpjackAxis_PrimitiveZ_HeroX_Preference_SourceGuard));
        }

        private static void Wave4Rocco_PureHelpers_EngineFree_SourceGuard()
        {
            string crosshair = ReadSource("Gameplay/Economy/CrosshairFormat.cs");
            string pumpjack = ReadSource("Gameplay/Presentation/AmbientPumpjackRules.cs");
            string cameraFeel = ReadSource("Gameplay/Player/CameraFeel.cs");

            Check.False(crosshair.Contains("using UnityEngine"), "CrosshairFormat stays engine-free (no using UnityEngine)");
            Check.False(pumpjack.Contains("using UnityEngine"), "AmbientPumpjackRules stays engine-free (no using UnityEngine)");
            Check.False(crosshair.Contains("MonoBehaviour"), "CrosshairFormat has no MonoBehaviour");
            Check.False(pumpjack.Contains("MonoBehaviour"), "AmbientPumpjackRules has no MonoBehaviour");
            Check.True(crosshair.Contains("namespace Underlord.UI"), "CrosshairFormat namespace Underlord.UI (UL.Gameplay assembly)");
            Check.True(pumpjack.Contains("namespace Underlord.Gameplay"), "AmbientPumpjackRules namespace Underlord.Gameplay (UL.Gameplay assembly)");

            Check.True(crosshair.Contains("public struct CrosshairState"), "CrosshairState struct");
            Check.True(crosshair.Contains("public const float PulseDuration = 0.18f;"), "pulse 0.18 s");
            Check.True(crosshair.Contains("public const float DotSizePx = 4f;"), "dot 4 px");
            Check.True(crosshair.Contains("public const float DotAlphaIdle = 0.40f;") && crosshair.Contains("public const float DotAlphaTarget = 0.90f;"), "dot alpha 0.40 idle / 0.90 target");
            Check.True(crosshair.Contains("public const float RingSizeIdlePx = 26f;") && crosshair.Contains("public const float RingSizeTargetPx = 18f;"), "ring 26 px idle / 18 px target");
            Check.True(crosshair.Contains("public const float RingAlphaIdle = 0.18f;") && crosshair.Contains("public const float RingAlphaTarget = 0.85f;"), "ring alpha 0.18 idle / 0.85 target");
            Check.True(crosshair.Contains("public const float RingPulseExpandPx = 5f;") && crosshair.Contains("public const float RingPulseScaleGain = 0.10f;"), "ring pulse spread +5 px / scale +0.10");
            Check.True(crosshair.Contains("public static float TargetPulse(float elapsedSeconds, float durationSeconds)"), "TargetPulse(elapsed, duration)");
            Check.True(crosshair.Contains("public static CrosshairState Evaluate(bool hasTarget, float pulse, bool reducedMotion)"), "Evaluate(hasTarget, pulse, reducedMotion)");
            Check.True(crosshair.Contains("public static bool Visible(bool timeScalePositive, bool worldInputBlocked, bool titleGateActive, bool hasInteractor, bool minigameWindowOpen = false)"), "Visible(timeScalePositive, worldInputBlocked, titleGateActive, hasInteractor, minigameWindowOpen)");
            Check.True(crosshair.Contains("return timeScalePositive && !worldInputBlocked && !titleGateActive && hasInteractor && !minigameWindowOpen;"), "Visible requires time > 0, unblocked, title gate off, interactor present, no minigame window");
            Check.True(crosshair.Contains("if (reducedMotion)"), "reduced motion branch in Evaluate");
            Check.True(crosshair.Contains("if (float.IsNaN(elapsedSeconds) || float.IsNaN(durationSeconds)) return 0f;"), "TargetPulse NaN guard");
            Check.True(crosshair.Contains("public const string ReticleHex = \"#F5F1E6\";"), "cream reticle tint #F5F1E6");

            Check.True(pumpjack.Contains("public const float AmplitudeDegrees = 3.0f;"), "pumpjack amplitude 3.0 deg");
            Check.True(pumpjack.Contains("public const float FrequencyHz = 0.18f;"), "pumpjack 0.18 Hz");
            Check.True(pumpjack.Contains("public const float ReducedMotionFactor = 0f;"), "reduced motion = fully still");
            Check.True(pumpjack.Contains("public const float PhaseOffsetPerIndexRad = 0.37f;"), "per-index phase offset 0.37 rad");
            Check.True(pumpjack.Contains("public static bool IsPumpjackName(string name)"), "IsPumpjackName");
            Check.True(pumpjack.Contains("public static bool IsBeamName(string name)"), "IsBeamName");
            Check.True(pumpjack.Contains("public enum PumpjackRockAxis"), "PumpjackRockAxis enum (pure: Right / Forward)");
            Check.True(pumpjack.Contains("public static bool IsHeroRootName(string name)"), "IsHeroRootName");
            Check.True(pumpjack.Contains("public static bool IsPrimitiveRootName(string name)"), "IsPrimitiveRootName");
            Check.True(pumpjack.Contains("public static bool IsPrimitiveBeamName(string name)"), "IsPrimitiveBeamName");
            Check.True(pumpjack.Contains("public static PumpjackRockAxis RockAxisFor(string rootName, string beamName)"), "RockAxisFor(rootName, beamName)");
            Check.True(pumpjack.Contains("public const string HeroRootToken = \"hero_pumpjack\";"), "hero root token hero_pumpjack");
            Check.True(pumpjack.Contains("public const string PropHeroRootToken = \"prop_hero_pumpjack\";"), "hero root token prop_hero_pumpjack");
            Check.True(pumpjack.Contains("public const string PrimitiveRootToken = \"pumpjack_prop\";"), "primitive root token pumpjack_prop");
            Check.True(pumpjack.Contains("public const string PrimitiveBeamToken = \"pumpjack_\";"), "primitive beam token pumpjack_");
            Check.True(pumpjack.Contains("public static int PickBeamChild(string[] childNames)"), "PickBeamChild");
            Check.True(pumpjack.Contains("public static float AngleDegrees(float timeSeconds, int index, bool reducedMotion)"), "AngleDegrees(time, index, reducedMotion)");
            Check.True(pumpjack.Contains("if (reducedMotion) return ReducedMotionFactor;"), "reduced motion returns 0 amplitude");

            // landing dip pure helpers live in CameraFeel (BCL)
            string feel = HudCodeOnly(cameraFeel);
            Check.True(feel.Contains("public const float LandingMinSpeed = 2.5f;"), "landing min speed 2.5 m/s");
            Check.True(feel.Contains("public const float LandingFullSpeed = 9f;"), "landing full speed 9 m/s");
            Check.True(feel.Contains("public const float LandingDipMinAmplitude = 0.02f;"), "landing dip min 0.02 m");
            Check.True(feel.Contains("public const float LandingDipMaxAmplitude = 0.065f;"), "landing dip max 0.065 m");
            Check.True(feel.Contains("public const float LandingDipDuration = 0.22f;"), "landing dip 0.22 s");
            Check.True(feel.Contains("public const float LandingMinAirborneSeconds = 0.12f;"), "landing hysteresis 0.12 s");
            Check.True(feel.Contains("public static float LandingDip(float verticalSpeed)"), "LandingDip(verticalSpeed)");
            Check.True(feel.Contains("public static bool ShouldLandDip(float airborneSeconds, float verticalSpeed)"), "ShouldLandDip(airborneSeconds, verticalSpeed)");
            Check.True(feel.Contains("if (airborneSeconds < LandingMinAirborneSeconds) return false;"), "hysteresis gate inside ShouldLandDip");
            Check.True(feel.Contains("return -verticalSpeed >= LandingMinSpeed;"), "speed threshold inside ShouldLandDip");
        }

        private static void Wave4Rocco_CrosshairUI_Bootstrap_Canvas_Visibility_SourceGuard()
        {
            string ui = ReadSource("UI/CrosshairUI.cs");
            string code = HudCodeOnly(ui);

            Check.True(ui.Contains("namespace Underlord.UI"), "CrosshairUI namespace Underlord.UI (UL.UI assembly)");
            Check.True(ui.Contains("public sealed class CrosshairUI : MonoBehaviour"), "CrosshairUI component");
            Check.True(ui.Contains("using UnityEngine.UI;"), "uses legacy uGUI (Image / CanvasScaler), no new shader");
            Check.False(code.Contains("Shader.Find") || code.Contains("SpriteRenderer") || code.Contains("OnGUI"), "no shader lookup / SpriteRenderer / OnGUI path");
            Check.False(code.Contains("GraphicRaycaster"), "no GraphicRaycaster (reticle never catches input)");

            // bootstrap
            Check.True(code.Contains("[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]"), "SubsystemRegistration static reset");
            Check.True(code.Contains("[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]"), "AfterSceneLoad auto-bootstrap");
            Check.True(code.Contains("public static CrosshairUI Install()"), "Install() entry");
            Check.True(code.Contains("go.hideFlags = HideFlags.HideInHierarchy;"), "runner hidden in the hierarchy");
            Check.True(code.Contains("DontDestroyOnLoad(go)"), "runner DontDestroyOnLoad");
            Check.True(code.Contains("if (_instance != null) return _instance;"), "Install idempotent");
            Check.True(code.Contains("if (ReferenceEquals(_instance, this)) _instance = null;"), "OnDestroy clears Instance");
            Check.True(code.Contains("public static void ResetForTests()"), "ResetForTests seam");

            // canvas built lazily, own overlay canvas, cached sprites / textures
            Check.True(code.Contains("new GameObject(CanvasObjectName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler))"), "own Canvas + CanvasScaler child");
            Check.True(code.Contains("_canvas.renderMode = RenderMode.ScreenSpaceOverlay;"), "Screen Space Overlay");
            Check.True(code.Contains("_canvas.sortingOrder = SortingOrder;"), "high sorting order");
            Check.True(ui.Contains("public const int SortingOrder = 32000;"), "SortingOrder 32000");
            Check.True(code.Contains("scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;"), "CanvasScaler ScaleWithScreenSize");
            Check.True(code.Contains("scaler.referenceResolution = new Vector2(CrosshairFormat.ReferenceWidth, CrosshairFormat.ReferenceHeight);"), "1920x1080 reference resolution");
            Check.True(code.Contains("scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;"), "MatchWidthOrHeight");
            Check.True(code.Contains("image.raycastTarget = false;"), "Images never raycast");
            Check.True(code.Contains("new GameObject(objectName, typeof(RectTransform), typeof(Image));"), "two uGUI Image nodes");
            Check.True(code.Contains("return _dot;") && code.Contains("return _ring;"), "dot + ring read-outs");
            Check.True(code.Contains("private static Texture2D BuildDiscTexture(int size)") && code.Contains("private static Texture2D BuildRingTexture(int size, float thicknessPx)"), "procedural disc + ring textures");
            Check.True(code.Contains("Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f)"), "sprites created once from the textures");
            Check.True(code.Contains("if (show && !_built) EnsureBuilt();"), "canvas built lazily on first visible frame");
            Check.True(code.Contains("_canvasGo.SetActive(show);"), "canvas GameObject toggled with visibility");
            Check.True(HudCountOf(code, "EnsureBuilt()") == 2, "EnsureBuilt called from SetShown only (guarded by _built)");

            // visibility rules
            Check.True(code.Contains("bool blocked = UIScreenStack.WorldInputBlocked || MinigameDirector.IsActive;"), "hidden while a UI screen / minigame blocks input");
            Check.True(code.Contains("bool titleGate = HudTitleGate.ScreenGateActive;"), "hidden under title / character-select gate");
            Check.True(code.Contains("bool visible = CrosshairFormat.Visible(Time.timeScale > 0f, blocked, titleGate, hasInteractor, minigameWindowOpen);"), "visibility via pure Visible rule incl. Time.timeScale > 0");
            Check.True(code.Contains("bool hasInteractor = _interactor != null && _interactor.isActiveAndEnabled;"), "hidden when no live PlayerInteractor");
            Check.True(code.Contains("MixStation station = currentTarget as MixStation;"), "still minigame window read from the targeted MixStation (no UI screen entry)");
            Check.True(code.Contains("if (station != null && station.State != MixStationState.Empty) minigameWindowOpen = true;"), "hidden while the targeted MixStation is mid-session (BaseLoaded / Adding / Shaking / Ready)");
            Check.True(code.Contains("SetShown(false);"), "hidden path deactivates the canvas");

            // interactor caching + throttled retry (no per-frame Find)
            string update = HudCodeOnly(HudMethodBody(code, "private void Update()"));
            Check.True(update.Length > 100, "Update body found");
            Check.True(update.Contains("if (_interactor == null && now >= _nextInteractorSearch)"), "interactor lookup gated by the retry timer");
            Check.True(update.Contains("_nextInteractorSearch = now + InteractorRetrySeconds;"), "retry interval (1 s)");
            Check.True(ui.Contains("public const float InteractorRetrySeconds = 1f;"), "InteractorRetrySeconds 1 s");
            Check.True(update.Contains("IInteractable currentTarget = hasInteractor ? _interactor.CurrentTarget : null;"), "single CurrentTarget read per frame");
            Check.True(update.Contains("FindAnyObjectByType<PlayerInteractor>(FindObjectsInactive.Exclude)"), "interactor resolved by FindAnyObjectByType behind the timer");
            Check.Equal(1, HudCountOf(update, "FindAnyObjectByType"), "only the throttled interactor lookup in Update");
            Check.False(update.Contains("GetComponent"), "no GetComponent in Update");
            Check.False(update.Contains("AddComponent"), "no AddComponent in Update");
            Check.False(update.Contains("new GameObject"), "no GameObject created in Update");
            Check.False(update.Contains("new Texture2D"), "no texture rebuild in Update");
            Check.False(update.Contains("Sprite.Create"), "no sprite rebuild in Update");
            Check.False(update.Contains("GetComponentInChildren"), "no hierarchy scan in Update");

            // pulse + reduced motion
            Check.True(update.Contains("if (hasTarget && !_wasTarget)"), "rising edge of CurrentTarget starts the pulse");
            Check.True(update.Contains("CrosshairFormat.TargetPulse(_pulseAge, CrosshairFormat.PulseDuration)"), "pulse via TargetPulse");
            Check.True(update.Contains("Time.unscaledDeltaTime"), "pulse clock on unscaled time");
            Check.True(update.Contains("bool reducedMotion = !AccessibilityState.CameraBob;"), "reduced motion from AccessibilityState.CameraBob");
            Check.True(update.Contains("CrosshairFormat.Evaluate(hasTarget, pulse, reducedMotion)"), "pose via Evaluate");
            Check.True(update.Contains("if (hasTarget) _pulseAge += udt;"), "pulse age advances only while a target is held");

            // change-only image writes (no per-frame colour / rect writes when unchanged)
            string apply = HudCodeOnly(HudMethodBody(code, "private void Apply(CrosshairState state)"));
            Check.True(apply.Contains("if (_dot != null && _appliedDotAlpha != state.DotAlpha)"), "dot colour written only on change");
            Check.True(apply.Contains("if (_appliedRingAlpha != state.RingAlpha)"), "ring alpha written only on change");
            Check.True(apply.Contains("if (_appliedRingSize != state.RingSize)"), "ring size written only on change");
            Check.True(apply.Contains("if (_appliedRingScale != state.RingScale)"), "ring scale written only on change");
            Check.False(apply.Contains("new GameObject") || apply.Contains("new Texture2D") || apply.Contains("Sprite.Create") || apply.Contains("new List") || apply.Contains("string.Format"), "Apply does not allocate (new Color / Vector2 / Vector3 are structs)");

            // cleanup
            Check.True(code.Contains("Destroy(_dotSprite)") && code.Contains("Destroy(_ringSprite)"), "sprites destroyed");
            Check.True(code.Contains("Destroy(_dotTexture)") && code.Contains("Destroy(_ringTexture)"), "textures destroyed");
            Check.True(code.Contains("Destroy(_canvasGo)"), "canvas destroyed");
            Check.False(code.Contains("GameManager"), "view-only: no GameManager access");
        }

        private static void Wave4Rocco_LandingDip_CameraFeel_PlayerController_SourceGuard()
        {
            string pc = ReadSource("Gameplay/Player/PlayerController.cs");
            string code = HudCodeOnly(pc);

            Check.True(code.Contains("UpdateLandingDip(dt);"), "landing detector called from StepMovement");
            int moveIndex = code.IndexOf("_controller.Move((_planarVelocity + Vector3.up * _verticalVelocity) * dt);", StringComparison.Ordinal);
            int detectIndex = code.IndexOf("UpdateLandingDip(dt);", StringComparison.Ordinal);
            int polishIndex = code.IndexOf("UpdateCameraPolish(dt);", StringComparison.Ordinal);
            Check.True(moveIndex > 0 && detectIndex > moveIndex && polishIndex > detectIndex, "order: Move -> IsGrounded -> UpdateLandingDip -> UpdateCameraPolish");

            string land = HudCodeOnly(HudMethodBody(code, "private void UpdateLandingDip(float dt)"));
            Check.True(land.Length > 100, "UpdateLandingDip body found");
            Check.True(land.Contains("if (!_wasGrounded)"), "landing edge = was airborne, now grounded");
            Check.True(land.Contains("CameraFeel.ShouldLandDip(_airborneSeconds, verticalSpeed)"), "hysteresis + threshold via pure ShouldLandDip");
            Check.True(land.Contains("float amplitude = CameraFeel.LandingDip(verticalSpeed);"), "amplitude via pure LandingDip");
            Check.True(land.Contains("AddImpulse(-amplitude, 0f, CameraFeel.LandingDipDuration, CameraImpulseAxis.Vertical, CameraImpulseShape.Pulse)"), "negative vertical half-sine pulse (dips DOWN, returns) through the shared impulse slots");
            Check.True(land.Contains("_airborneSeconds += dt;"), "airborne timer accumulates scaled dt");
            Check.True(land.Contains("_airborneSeconds = 0f;"), "airborne timer resets on the ground");
            Check.True(land.Contains("_wasGrounded = true;") && land.Contains("_wasGrounded = false;"), "grounded flag maintained");
            Check.False(land.Contains("new "), "UpdateLandingDip does not allocate");
            Check.False(land.Contains("Find"), "UpdateLandingDip does not search the scene");
            Check.False(land.Contains("GetComponent"), "UpdateLandingDip does not look up components");
            Check.False(land.Contains("_planarVelocity =") || land.Contains("_verticalVelocity =") || land.Contains("Move("), "detector never changes movement");

            // movement itself untouched (still acceleration + CharacterController.Move + grounded stick)
            Check.True(code.Contains("_planarVelocity = Vector3.MoveTowards(_planarVelocity, target, rate * dt);"), "planar acceleration unchanged");
            Check.True(code.Contains("if (grounded && _verticalVelocity < 0f) _verticalVelocity = groundedStickVelocity;"), "grounded stick unchanged");
            Check.True(code.Contains("_wasGrounded = true;") && HudCountOf(code, "_airborneSeconds = 0f;") >= 3, "landing state reset in OnEnable / OnDisable / UpdateLandingDip");

            // CameraBob gate + 4-impulse cap / 0.25 m clamp still enforced in the shared impulse path
            Check.True(code.Contains("if (!AccessibilityState.CameraBob) return false;"), "CameraBob off drops impulses (landing dip included)");
            Check.True(code.Contains("slot = _impulseCursor % _impulses.Length;"), "4-impulse cap with oldest recycled");
            Check.True(code.Contains("impulse.y = CameraFeel.ClampImpulse(impulse.y);"), "per-axis 0.25 m clamp");
            Check.True(code.Contains("cameraTransform.localPosition = _cameraBaseLocalPosition + offset + impulse;"), "sole-writer camera localPosition contract intact");
            Check.True(code.Contains("public int LandingDipCount { get { return _landingDipCount; } }") && code.Contains("public float LastLandingDipAmplitude { get { return _lastLandingDipAmplitude; } }"), "landing read-outs");
        }

        private static void Wave4Rocco_AmbientPumpjackMotion_Bootstrap_Nod_SourceGuard()
        {
            string motion = ReadSource("Gameplay/Presentation/AmbientPumpjackMotion.cs");
            string code = HudCodeOnly(motion);

            Check.True(motion.Contains("namespace Underlord.Gameplay"), "AmbientPumpjackMotion namespace Underlord.Gameplay");
            Check.True(motion.Contains("public sealed class AmbientPumpjackMotion : MonoBehaviour"), "runner component");
            Check.True(code.Contains("[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]"), "SubsystemRegistration static reset");
            Check.True(code.Contains("[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]"), "AfterSceneLoad auto-bootstrap");
            Check.True(code.Contains("public static AmbientPumpjackMotion Install()"), "Install() entry");
            Check.True(code.Contains("go.hideFlags = HideFlags.HideInHierarchy;"), "runner hidden in the hierarchy");
            Check.True(code.Contains("DontDestroyOnLoad(go)"), "runner DontDestroyOnLoad");
            Check.True(code.Contains("if (_instance != null) return _instance;"), "Install idempotent");
            Check.True(code.Contains("if (ReferenceEquals(_instance, this)) _instance = null;"), "OnDestroy clears Instance");
            Check.True(code.Contains("SceneManager.sceneLoaded += HandleSceneLoaded;"), "rescan on sceneLoaded");
            Check.True(code.Contains("public const float RescanIntervalSeconds = 0.1f;"), "10 Hz scene-change check");
            Check.True(code.Contains("AmbientPumpjackRules.IsPumpjackName(rootName)"), "pumpjack discovery by name convention");
            Check.True(code.Contains("AmbientPumpjackRules.IsBeamName(SafeName(child))"), "beam child by Beam / Horsehead / Walking name");
            Check.True(code.Contains("FindObjectsByType<Transform>(FindObjectsInactive.Exclude)"), "active transforms only");
            Check.True(code.Contains("record.BaseRotation = beam.localRotation;"), "base localRotation captured once");
            Check.True(code.Contains("if (FindRecord(beam) != null) continue;"), "rescan keeps existing records (no duplicate, no re-based rotation)");
            Check.True(code.Contains("record.Index = _nextIndex++;"), "monotonic per-pumpjack index");
            Check.True(code.Contains("public int PumpjackCount { get { return _records.Count; } }"), "PumpjackCount read-out");
            Check.True(code.Contains("public bool IsActive { get { return _records.Count > 0; } }"), "IsActive read-out");
            Check.True(code.Contains("public float LastAngleDeg { get { return _lastAngleDeg; } }"), "LastAngleDeg read-out");

            string update = HudCodeOnly(HudMethodBody(code, "private void Update()"));
            Check.True(update.Length > 100, "Update body found");
            Check.True(update.Contains("float dt = Time.deltaTime;"), "scaled deltaTime (pauses at timeScale 0)");
            Check.True(update.Contains("AmbientPumpjackRules.WrapClock(_clock + dt)"), "clock wrapped through the pure rules");
            Check.False(update.Contains("new "), "Update does not allocate");
            Check.False(update.Contains("Find"), "Update does not search the scene");
            Check.False(update.Contains("GetComponent"), "Update does not look up components");
            Check.False(update.Contains("GetChild"), "Update never walks the hierarchy (beam transform cached at rescan)");

            string apply = HudCodeOnly(HudMethodBody(code, "private void Apply(float time)"));
            Check.True(apply.Contains("bool reducedMotion = !AccessibilityState.CameraBob;"), "reduced motion from AccessibilityState.CameraBob");
            Check.True(apply.Contains("AmbientPumpjackRules.AngleDegrees(time, record.Index, reducedMotion)"), "angle via pure AngleDegrees(time, index, reducedMotion)");
            Check.True(apply.Contains("Vector3 axis = record.Axis == PumpjackRockAxis.Forward ? Vector3.forward : Vector3.right;"), "rock axis per record: Forward -> Vector3.forward (Z), Right -> Vector3.right (X)");
            Check.True(apply.Contains("record.Beam.localRotation = record.BaseRotation * Quaternion.AngleAxis(angle, axis);"), "beam only: localRotation around the record's rock axis");
            Check.False(apply.Contains("AngleAxis(angle, Vector3.right)"), "no hard-coded X-axis roll (MAJOR-1 fix)");
            Check.True(apply.Contains("if (!record.Applied || record.LastAngle != angle)"), "skips the write when the angle is unchanged");
            Check.False(apply.Contains("new "), "Apply does not allocate");
            Check.False(apply.Contains("SetParent") || apply.Contains("position =") || apply.Contains("SetActive"), "root / children / active state never touched");

            string rescan = HudCodeOnly(HudMethodBody(code, "public void Rescan()"));
            Check.True(rescan.Contains("if (record == null || record.Beam == null || record.Root == null)"), "destroyed records pruned");
            Check.True(rescan.Contains("if (heroPresent && AmbientPumpjackRules.IsPrimitiveRootName(SafeName(record.Root)))"), "primitive record restored + dropped while a hero root exists");
            Check.True(rescan.Contains("if (heroPresent && AmbientPumpjackRules.IsPrimitiveRootName(rootName)) continue;"), "primitive root skipped while a hero root exists");
            Check.True(rescan.Contains("if (!AmbientPumpjackRules.IsHeroRootName(SafeName(candidate))) continue;"), "hero preference: candidate roots by IsHeroRootName");
            Check.True(rescan.Contains("if (FindBeamChild(candidate) == null) continue;"), "hero preference: only a hero root with a beam child counts");
            Check.True(rescan.Contains("record.Axis = AmbientPumpjackRules.RockAxisFor(rootName, SafeName(beam));"), "axis captured per entry from RockAxisFor(rootName, beamName)");
            Check.False(rescan.Contains("Destroy("), "never destroys scene objects");

            Check.False(code.Contains("sharedMaterial") || code.Contains("SetPropertyBlock") || code.Contains("MaterialPropertyBlock"), "no material / MPB touches");
            Check.False(code.Contains("Collider"), "no collider touches");
            Check.True(code.Contains("private void RestoreBase()") && code.Contains("record.Beam.localRotation = record.BaseRotation;"), "RestoreBase writes the base rotation back");
            Check.True(code.Contains("AmbientPumpjackRules.IsBeamName"), "beam convention referenced");
        }

        private static void Wave4Rocco_PumpjackAxis_PrimitiveZ_HeroX_Preference_SourceGuard()
        {
            // Pure rules exercised with the REAL scene names (City_Ashford / City_B: Pumpjack_Prop / Pumpjack_Beam children)
            // and Antigravity's hero names (Prop_Hero_Pumpjack / WalkingBeam).
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.IsPumpjackName("Pumpjack_Prop"), "scene root Pumpjack_Prop is discovered");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.IsPrimitiveRootName("Pumpjack_Prop"), "Pumpjack_Prop is the primitive root");
            Check.False(Underlord.Gameplay.AmbientPumpjackRules.IsHeroRootName("Pumpjack_Prop"), "Pumpjack_Prop is not a hero root");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.IsHeroRootName("Prop_Hero_Pumpjack"), "Prop_Hero_Pumpjack is a hero root");
            Check.False(Underlord.Gameplay.AmbientPumpjackRules.IsPrimitiveRootName("Prop_Hero_Pumpjack"), "Prop_Hero_Pumpjack is not a primitive root");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.IsHeroRootName("Hero Pumpjack"), "spaced hero root");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.IsHeroRootName("Hero_Pumpjack"), "Hero_Pumpjack");

            string[] sceneChildren = { "Pumpjack_Skid", "Pumpjack_Frame_L", "Pumpjack_Frame_R", "Pumpjack_Saddle", "Pumpjack_Beam", "Pumpjack_HorseHead", "Pumpjack_Counterweight", "Pumpjack_Wellhead", "Pumpjack_Rod" };
            int picked = Underlord.Gameplay.AmbientPumpjackRules.PickBeamChild(sceneChildren);
            Check.Equal(4, picked, "primitive scene children pick Pumpjack_Beam (index 4)");
            Check.Equal("Pumpjack_Beam", sceneChildren[picked], "picked child name");

            // axis: primitive hierarchy rocks about Z (Vector3.forward), hero about X (Vector3.right), default X
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.RockAxisFor("Pumpjack_Prop", "Pumpjack_Beam") == Underlord.Gameplay.PumpjackRockAxis.Forward, "MAJOR-1: Pumpjack_Prop / Pumpjack_Beam rocks about local Z (Forward)");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.RockAxisFor("Pumpjack_Prop", "Pumpjack_HorseHead") == Underlord.Gameplay.PumpjackRockAxis.Forward, "Pumpjack_Prop / Pumpjack_HorseHead -> Z");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.RockAxisFor("Ashford_Pumpjack", "Pumpjack_Beam") == Underlord.Gameplay.PumpjackRockAxis.Forward, "primitive Pumpjack_* beam name -> Z");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.RockAxisFor("Prop_Hero_Pumpjack", "WalkingBeam") == Underlord.Gameplay.PumpjackRockAxis.Right, "Prop_Hero_Pumpjack / WalkingBeam -> X (pitch)");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.RockAxisFor("Prop_Hero_Pumpjack", "Horsehead") == Underlord.Gameplay.PumpjackRockAxis.Right, "Prop_Hero_Pumpjack / Horsehead -> X");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.RockAxisFor("Prop_Hero_Pumpjack", "Pumpjack_Beam") == Underlord.Gameplay.PumpjackRockAxis.Right, "hero root beats a primitive beam name -> X");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.RockAxisFor("Ashford_Pumpjack", "Beam") == Underlord.Gameplay.PumpjackRockAxis.Right, "unknown root / plain Beam -> default X");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.RockAxisFor(null, null) == Underlord.Gameplay.PumpjackRockAxis.Right, "null -> default X");

            // the beam token list still covers the hero + primitive names (case-insensitive)
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.IsBeamName("WalkingBeam"), "WalkingBeam token");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.IsBeamName("Horsehead"), "Horsehead token");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.IsBeamName("Pumpjack_Beam"), "Pumpjack_Beam token");
            Check.False(Underlord.Gameplay.AmbientPumpjackRules.IsBeamName("Pumpjack_Counterweight"), "counterweight is not a beam");
        }

        // ================================================================== Wave 5 Rocco

        public static void RegisterWave5Rocco(List<KeyValuePair<string, Action>> l)
        {
            l.Add(T("Wave5Rocco_SprintSettle_CameraFeel_PlayerController_SourceGuard", Wave5Rocco_SprintSettle_CameraFeel_PlayerController_SourceGuard));
            l.Add(T("Wave5Rocco_DoorFeel_DoorCue_PlayerInteractor_SourceGuard", Wave5Rocco_DoorFeel_DoorCue_PlayerInteractor_SourceGuard));
            l.Add(T("Wave5Rocco_PumpjackHeroName_Hero_Pumpjack_WalkingBeam_SourceGuard", Wave5Rocco_PumpjackHeroName_Hero_Pumpjack_WalkingBeam_SourceGuard));
        }

        private static void Wave5Rocco_SprintSettle_CameraFeel_PlayerController_SourceGuard()
        {
            string cameraFeel = ReadSource("Gameplay/Player/CameraFeel.cs");
            string feel = HudCodeOnly(cameraFeel);
            string pc = ReadSource("Gameplay/Player/PlayerController.cs");
            string code = HudCodeOnly(pc);

            // pure helpers in CameraFeel (BCL only)
            Check.False(cameraFeel.Contains("using UnityEngine"), "CameraFeel stays engine-free (pure BCL)");
            Check.True(feel.Contains("public const float SprintSettleMaxAmplitude = 0.025f;"), "sprint settle scale bounded at 0.025 m");
            Check.True(feel.Contains("public const float SprintSettleDuration = 0.35f;"), "sprint settle 0.35 s");
            Check.True(feel.Contains("public const float SprintSettleMinSpeed = 3.9f;"), "settle requires a real stop speed (3.9 m/s)");
            Check.True(feel.Contains("public const float SprintSettleFullSpeed = 6.24f;"), "full strength at 6.24 m/s");
            Check.True(feel.Contains("public const float SprintSettleVerticalShare = 0.45f;"), "vertical share 0.45");
            Check.True(feel.Contains("public static float SprintSettleAmplitude(float speed, bool wasSprinting, float elapsed)"), "SprintSettleAmplitude(speed, wasSprinting, elapsed)");
            Check.True(feel.Contains("if (!wasSprinting) return 0f;"), "settle only after a sprint stop");
            Check.True(feel.Contains("if (elapsed <= 0f || elapsed >= SprintSettleDuration) return 0f;"), "0 outside the settle window");
            Check.True(feel.Contains("double envelope = (1.0 - x) * (1.0 - x);") && feel.Contains("double wave = Math.Sin(2.0 * Math.PI * x);"), "decaying sine waveform (closed form)");
            Check.True(feel.Contains("return (float)(SprintSettleMaxAmplitude * strength * wave * envelope);"), "scale * speed strength * wave * envelope");

            // PlayerController wiring
            Check.True(code.Contains("private bool _wasSprinting;"), "previous-frame sprint state tracked");
            Check.True(code.Contains("private bool _sprintSettleActive;") && code.Contains("private float _sprintSettleAge;") && code.Contains("private float _sprintSettleOffset;"), "settle view state fields");
            Check.True(code.Contains("UpdateSprintSettle(planarSpeedBefore, sprinting, hasInput);"), "settle trigger called each StepMovement");
            int isSprintIdx = code.IndexOf("IsSprinting = sprinting;");
            int settleCallIdx = code.IndexOf("UpdateSprintSettle(planarSpeedBefore, sprinting, hasInput);");
            int moveIdx = code.IndexOf("_controller.Move((_planarVelocity + Vector3.up * _verticalVelocity) * dt);");
            Check.True(isSprintIdx > 0 && settleCallIdx > isSprintIdx && moveIdx > settleCallIdx, "order: IsSprinting -> UpdateSprintSettle -> Move (settle never alters the move)");
            Check.True(code.Contains("float planarSpeedBefore = _planarVelocity.magnitude;"), "pre-deceleration speed captured before MoveTowards");
            string trigger = HudCodeOnly(HudMethodBody(code, "private void UpdateSprintSettle(float planarSpeedBefore, bool sprinting, bool hasInput)"));
            Check.True(trigger.Length > 80, "UpdateSprintSettle body found");
            Check.True(trigger.Contains("if (!wasSprinting || sprinting || hasInput) return;"), "only a true stop from sprint triggers (not release-to-walk)");
            Check.True(trigger.Contains("if (planarSpeedBefore < CameraFeel.SprintSettleMinSpeed) return;"), "speed threshold gate");
            Check.False(trigger.Contains("_planarVelocity") || trigger.Contains("Move(") || trigger.Contains("AddImpulse") || trigger.Contains("AddCameraPulse"), "trigger never changes movement or queues an impulse");
            string clear = HudCodeOnly(HudMethodBody(code, "private void ClearSprintSettle()"));
            Check.True(clear.Contains("_sprintSettleActive = false;") && clear.Contains("_sprintSettleAge = 0f;") && clear.Contains("_sprintSettleOffset = 0f;"), "ClearSprintSettle resets active/age/offset");
            Check.True(HudCountOf(code, "ClearSprintSettle();") >= 5, "settle cleared in OnEnable / OnDisable / OnAccessibilityChanged / RestoreCameraBase / CameraBob-off polish");
            Check.True(HudCountOf(code, "_wasSprinting = false;") >= 3, "_wasSprinting reset on enable/disable/restore");

            string polish = HudCodeOnly(HudMethodBody(code, "private void UpdateCameraPolish(float dt)"));
            Check.True(polish.Contains("if (bobAllowed && _sprintSettleActive)"), "settle gated on bobAllowed (head bob + CameraBob)");
            Check.True(polish.Contains("settle = CameraFeel.SprintSettleAmplitude(_sprintSettleSpeed, true, _sprintSettleAge);"), "settle sampled through the pure helper");
            Check.True(polish.Contains("_sprintSettleAge += dt;"), "settle clock advances on scaled dt (pauses at timeScale 0)");
            Check.True(polish.Contains("if (_sprintSettleAge >= CameraFeel.SprintSettleDuration)"), "settle ends after the duration");
            Check.True(polish.Contains("else if (!bobAllowed && _sprintSettleActive)"), "CameraBob/head-bob off clears an active settle");
            Check.True(polish.Contains("_sprintSettleOffset = settle;"), "SprintSettleOffset read-out updated");
            Check.True(polish.Contains("offset += Vector3.forward * settle + Vector3.up * (-settle * CameraFeel.SprintSettleVerticalShare);"), "settle composed onto the bob offset (forward + slight down)");
            Check.True(polish.Contains("cameraTransform.localPosition = _cameraBaseLocalPosition + offset + impulse;"), "sole-writer camera contract intact (base + bob/settle + impulses)");
            Check.True(code.Contains("public bool SprintSettleActive { get { return _sprintSettleActive; } }") && code.Contains("public float SprintSettleOffset { get { return _sprintSettleOffset; } }"), "settle read-outs");
            Check.True(code.Contains("if (!AccessibilityState.CameraBob) return false;"), "CameraBob off still drops impulses");
            Check.True(code.Contains("public void SetFovOffset(float degrees)") && code.Contains("cameraTransform.localPosition = _cameraBaseLocalPosition;"), "RestoreCameraBase + SetFovOffset contracts kept");
            Check.False(polish.Contains("new "), "no allocation in UpdateCameraPolish");
        }

        private static void Wave5Rocco_DoorFeel_DoorCue_PlayerInteractor_SourceGuard()
        {
            string cameraFeel = ReadSource("Gameplay/Player/CameraFeel.cs");
            string feel = HudCodeOnly(cameraFeel);
            string interactor = ReadSource("Gameplay/Player/PlayerInteractor.cs");
            string it = HudCodeOnly(interactor);
            string pc = ReadSource("Gameplay/Player/PlayerController.cs");
            string code = HudCodeOnly(pc);

            // pure door cue + hinge tween maths live in CameraFeel.cs (BCL only, compiled by every verifier)
            Check.True(feel.Contains("public const float DoorPulseAmplitude = 0.015f;"), "door cue 0.015 m");
            Check.True(feel.Contains("public const float DoorPulseDuration = 0.14f;"), "door cue 0.14 s");
            Check.True(feel.Contains("public static float DoorPulse(float age)"), "DoorPulse(age) helper");
            Check.True(feel.Contains("return Pulse(age, DoorPulseAmplitude, DoorPulseDuration);"), "door cue is a half-sine pulse");
            Check.True(feel.Contains("public static class DoorFeel"), "DoorFeel pure tween class");
            Check.True(feel.Contains("public const float SwingDuration = 0.20f;"), "swing 0.20 s (0.18..0.24)");
            Check.True(feel.Contains("public const float SwingOpenDegrees = 72f;"), "swing 72 deg (65..80)");
            Check.True(feel.Contains("public static float EaseOut(float t)"), "cubic ease-out helper");
            Check.True(feel.Contains("public static float SwingAngle(float fromDegrees, float closedDegrees, float openDegrees, bool opening, float elapsedSeconds)"), "SwingAngle reverses from the current angle");
            Check.True(feel.Contains("public static bool IsSettled(float angleDegrees, bool opening, float closedDegrees, float openDegrees)"), "IsSettled helper");

            // marker interface + interactor pulse selection (one pulse per interact, never both)
            Check.True(it.Contains("public interface IDoorInteractable : IInteractable"), "IDoorInteractable marker interface");
            Check.True(it.Contains("PulseCameraOnInteract(target);"), "interactor passes the interacted target to the pulse");
            Check.True(it.Contains("if (target is IDoorInteractable)"), "door targets detected by marker interface");
            string pulse = HudCodeOnly(HudMethodBody(it, "private void PulseCameraOnInteract(IInteractable target)"));
            Check.True(pulse.Length > 200, "PulseCameraOnInteract body found");
            Check.True(pulse.Contains("if (target is IDoorInteractable)"), "door branch");
            Check.True(pulse.Contains("controller.AddCameraPulse(CameraFeel.DoorPulseAmplitude, CameraFeel.DoorPulseDuration, CameraImpulseAxis.Forward);"), "door branch queues the 0.015 m / 0.14 s forward pulse");
            Check.True(pulse.Contains("controller.AddCameraPulse(CameraFeel.InteractPulseAmplitude, CameraFeel.InteractPulseDuration, CameraImpulseAxis.Forward);"), "non-door branch keeps the 0.025 m / 0.12 s interact dip");
            Check.Equal(2, HudCountOf(pulse, "AddCameraPulse("), "exactly one AddCameraPulse executes per interact (if/else, no double pulse)");
            Check.True(pulse.Contains("}") && pulse.Contains("else"), "door / generic branches are mutually exclusive");
            int interactCall = it.IndexOf("target.Interact();");
            int pulseCall = it.IndexOf("PulseCameraOnInteract(target);");
            Check.True(interactCall > 0 && pulseCall > interactCall, "pulse only after the target's Interact() returns");
            Check.True(it.Contains("if (MinigameDirector.IsActive) return;") && it.Contains("if (UIScreenRules.WorldInputBlocked) return;") && it.Contains("if (!IsAlive(target)) return;"), "interact gates unchanged");
            Check.True(code.Contains("if (!AccessibilityState.CameraBob) return false;"), "door cue respects CameraBob via PlayerController.AddImpulse");
            Check.False(it.Contains("new "), "no allocation in PlayerInteractor");
        }

        private static void Wave5Rocco_PumpjackHeroName_Hero_Pumpjack_WalkingBeam_SourceGuard()
        {
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.IsPumpjackName("Hero_Pumpjack"), "Hero_Pumpjack discovered");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.IsHeroRootName("Hero_Pumpjack"), "Hero_Pumpjack is a hero root");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.IsHeroRootName("Prop_Hero_Pumpjack"), "Prop_Hero_Pumpjack is a hero root");
            Check.False(Underlord.Gameplay.AmbientPumpjackRules.IsPrimitiveRootName("Hero_Pumpjack"), "Hero_Pumpjack is not primitive");
            Check.False(Underlord.Gameplay.AmbientPumpjackRules.IsPrimitiveRootName("Prop_Hero_Pumpjack"), "Prop_Hero_Pumpjack is not primitive");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.IsBeamName("WalkingBeam"), "WalkingBeam is the beam child");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.IsBeamName("Hero_Pumpjack_Beam"), "Hero_Pumpjack_Beam is a beam child");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.IsBeamName("Beam"), "Beam is a beam child");
            Check.Equal(2, Underlord.Gameplay.AmbientPumpjackRules.PickBeamChild(new[] { "Base", "Tower", "WalkingBeam" }), "WalkingBeam picked from hero children");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.RockAxisFor("Hero_Pumpjack", "WalkingBeam") == Underlord.Gameplay.PumpjackRockAxis.Right, "Hero_Pumpjack / WalkingBeam rocks about X");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.RockAxisFor("Prop_Hero_Pumpjack", "WalkingBeam") == Underlord.Gameplay.PumpjackRockAxis.Right, "Prop_Hero_Pumpjack / WalkingBeam rocks about X");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.RockAxisFor("Hero_Pumpjack", "Hero_Pumpjack_Beam") == Underlord.Gameplay.PumpjackRockAxis.Right, "Hero_Pumpjack / Hero_Pumpjack_Beam rocks about X");
            Check.True(Underlord.Gameplay.AmbientPumpjackRules.RockAxisFor("Hero_Pumpjack", "Beam") == Underlord.Gameplay.PumpjackRockAxis.Right, "Hero_Pumpjack / Beam rocks about X");

            string motion = ReadSource("Gameplay/Presentation/AmbientPumpjackMotion.cs");
            string code = HudCodeOnly(motion);
            string rescan = HudCodeOnly(HudMethodBody(code, "public void Rescan()"));
            Check.True(rescan.Contains("if (!AmbientPumpjackRules.IsHeroRootName(SafeName(candidate))) continue;"), "hero discovery by IsHeroRootName");
            Check.True(rescan.Contains("if (FindBeamChild(candidate) == null) continue;"), "hero root must have a beam child");
            Check.True(rescan.Contains("if (heroPresent && AmbientPumpjackRules.IsPrimitiveRootName(SafeName(record.Root)))"), "primitive record restored + dropped when hero exists");
            Check.True(rescan.Contains("if (heroPresent && AmbientPumpjackRules.IsPrimitiveRootName(rootName)) continue;"), "primitive Pumpjack_Prop skipped when hero exists");
            Check.True(rescan.Contains("record.Axis = AmbientPumpjackRules.RockAxisFor(rootName, SafeName(beam));"), "axis per record from the pure rules");
            Check.True(code.Contains("Vector3 axis = record.Axis == PumpjackRockAxis.Forward ? Vector3.forward : Vector3.right;"), "Right -> Vector3.right (hero pitch)");
            Check.True(code.Contains("record.Beam.localRotation = record.BaseRotation * Quaternion.AngleAxis(angle, axis);"), "beam child only");
            Check.False(code.Contains("Cloth") || code.Contains("contributeGI") || code.Contains("staticEditorFlags"), "motion does not care about mesh static / ContributeGI flags");
        }
    }
}
