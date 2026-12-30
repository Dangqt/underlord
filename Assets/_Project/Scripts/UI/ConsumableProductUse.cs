using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.UI
{
    /// <summary>
    /// Hold Left Click (LMB) while holding any product in your selected Hotbar slot (1-8) to use
    /// or consume it with a first-person 3D hand animation and product-specific post-use effect:
    ///   - bourbon : Chug animation -> Drunk camera wobble (roll + sway) + warm amber glow (25 s)
    ///   - herb    : Smoke puff -> Relaxed emerald haze + dreamy FOV zoom-out + slow float (28 s)
    ///   - pods    : Vape inhale -> Cyan vapor exhale cloud burst + crisp adrenaline FOV kick (18 s)
    ///   - caps    : Eat caps -> Psychedelic rainbow wash + wavy FOV + floating camera tilt (30 s)
    ///   - elixir  : Chug flask -> Electric-cobalt hyper-rush FOV surge + high-energy hum (24 s)
    ///   - packs   : Rip foil pack -> Holo rarity pull gamble (+Respect &amp; bonus dirty cash!) (12 s)
    ///   - blocks  : Sniff/sample -> Stark white-gold wired adrenaline surge + snappy FOV (22 s)
    ///   - parts   : Inspect/tune -> Metallic flash + +1 XP (12 s)
    /// </summary>
    public sealed class ConsumableProductUse : MonoBehaviour
    {
        private const float HoldDelaySeconds = 0.14f;
        private const float ConsumeDurationSeconds = 1.25f;

        public static ConsumableProductUse Instance { get; private set; }

        private HotbarHudUI _hotbar;
        private PlayerController _playerController;
        private float _nextCacheSearch;

        // Hold-to-use state
        private bool _holding;
        private float _holdElapsed;
        private int _holdSlot = -1;
        private string _holdProductId = "";

        // Active post-use effect state
        private string _activeEffectProduct = "";
        private string _activeEffectLabel = "";
        private float _effectRemaining;
        private float _effectDuration;
        private float _effectClock;
        private float _cloudFlash;

        // Toast banner for Pack Pulls / use feedback
        private string _toast = "";
        private Color _toastColor = new Color(1f, 0.86f, 0.44f, 1f);
        private float _toastTimer;

        // IMGUI helpers
        private Texture2D _whiteTex;
        private GUIStyle _pillStyle;
        private GUIStyle _toastStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            HeldItemViewmodel.ConsumeProgress01 = 0f;
            HeldItemViewmodel.ConsumeStyle = "";
        }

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
            if (Instance != null) return;
            GameObject go = new GameObject("ConsumableProductUse");
            go.AddComponent<ConsumableProductUse>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnEnable()
        {
            GameEvents.OnStateReplaced += HandleStateReplaced;
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            ResetUseAndEffects();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            ResetUseAndEffects();
            if (_whiteTex != null) Destroy(_whiteTex);
        }

        private void HandleStateReplaced()
        {
            ResetUseAndEffects();
        }

        private void ResetUseAndEffects()
        {
            _holding = false;
            _holdElapsed = 0f;
            HeldItemViewmodel.ConsumeProgress01 = 0f;
            HeldItemViewmodel.ConsumeStyle = "";
            _effectRemaining = 0f;
            _activeEffectProduct = "";
            _activeEffectLabel = "";
            _cloudFlash = 0f;
            if (_playerController != null) _playerController.SetFovOffset(0f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float udt = Time.unscaledDeltaTime;

            if (_toastTimer > 0f)
            {
                _toastTimer -= udt;
                if (_toastTimer <= 0f) _toast = "";
            }
            if (_cloudFlash > 0f) _cloudFlash = Mathf.Max(0f, _cloudFlash - dt * 0.45f);

            if (Time.unscaledTime >= _nextCacheSearch)
            {
                _nextCacheSearch = Time.unscaledTime + 1.0f;
                if (_hotbar == null) _hotbar = FindFirstObjectByType<HotbarHudUI>();
                if (_playerController == null) _playerController = FindFirstObjectByType<PlayerController>();
            }

            if (_effectRemaining > 0f)
            {
                _effectRemaining -= dt;
                _effectClock += dt;
                if (_effectRemaining <= 0f)
                {
                    _effectRemaining = 0f;
                    _activeEffectProduct = "";
                    _activeEffectLabel = "";
                    if (_playerController != null) _playerController.SetFovOffset(0f);
                }
            }

#if ENABLE_LEGACY_INPUT_MANAGER
            bool canUse = CanConsumeNow(out int slot, out string prodId);
            if (!canUse)
            {
                CancelHold();
                return;
            }

            if (Input.GetMouseButton(0))
            {
                if (!_holding || slot != _holdSlot || !string.Equals(prodId, _holdProductId, StringComparison.Ordinal))
                {
                    _holding = true;
                    _holdElapsed = 0f;
                    _holdSlot = slot;
                    _holdProductId = prodId;
                }
                _holdElapsed += dt;
                if (_holdElapsed > HoldDelaySeconds)
                {
                    float progress = Mathf.Clamp01((_holdElapsed - HoldDelaySeconds) / ConsumeDurationSeconds);
                    HeldItemViewmodel.ConsumeProgress01 = progress;
                    HeldItemViewmodel.ConsumeStyle = GestureFor(prodId);
                    if (progress >= 1f)
                    {
                        CompleteConsume(slot, prodId);
                        CancelHold();
                    }
                }
            }
            else if (_holding)
            {
                CancelHold();
            }
#endif
        }

        private void LateUpdate()
        {
            if (_effectRemaining <= 0f || string.IsNullOrEmpty(_activeEffectProduct)) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            // Fade smoothly in/out over the first 1.2s and last 3.0s
            float elapsed = _effectDuration - _effectRemaining;
            float env = Mathf.Clamp01(elapsed / 1.2f) * Mathf.Clamp01(_effectRemaining / 3.0f);
            float t = _effectClock;

            float rollDeg = 0f;
            float pitchDeg = 0f;
            float fovOffset = 0f;

            switch (_activeEffectProduct)
            {
                case "bourbon":
                    // Drunken wobble: unmistakable Dutch-tilt roll + sleepy sway
                    rollDeg = (Mathf.Sin(t * 1.7f) * 6.2f + Mathf.Sin(t * 0.75f) * 2.8f) * env;
                    pitchDeg = Mathf.Cos(t * 1.35f) * 2.2f * env;
                    fovOffset = (Mathf.Sin(t * 1.2f) * 3.5f + 2.5f) * env;
                    break;
                case "herb":
                    // Dreamy chill float + relaxed wide FOV
                    rollDeg = Mathf.Sin(t * 0.85f) * 2.8f * env;
                    pitchDeg = Mathf.Sin(t * 0.6f) * 1.5f * env;
                    fovOffset = 6.5f * env;
                    break;
                case "pods":
                    // Brisk nicotine/cloud rush FOV kick
                    rollDeg = Mathf.Sin(t * 2.4f) * 1.2f * env;
                    fovOffset = (7.5f + Mathf.Sin(t * 3.0f) * 1.2f) * env;
                    break;
                case "caps":
                    // Psychedelic wavy FOV breathing + floating tilt
                    rollDeg = Mathf.Sin(t * 1.15f) * 5.0f * env;
                    pitchDeg = Mathf.Cos(t * 0.95f) * 2.4f * env;
                    fovOffset = (Mathf.Sin(t * 1.4f) * 8.5f + 4.0f) * env;
                    break;
                case "elixir":
                    // Hyper-charged cobalt surge
                    rollDeg = Mathf.Sin(t * 6.5f) * 0.9f * env;
                    fovOffset = 11.0f * env;
                    break;
                case "blocks":
                    // Stark wired adrenaline rush
                    rollDeg = Mathf.Sin(t * 8.0f) * 0.7f * env;
                    fovOffset = 10.0f * env;
                    break;
            }

            if (AccessibilityState.CameraBob && (Mathf.Abs(rollDeg) > 0.01f || Mathf.Abs(pitchDeg) > 0.01f))
            {
                Vector3 e = cam.transform.localEulerAngles;
                cam.transform.localEulerAngles = new Vector3(e.x + pitchDeg * 0.35f, e.y, rollDeg);
            }
            if (_playerController != null)
            {
                _playerController.SetFovOffset(fovOffset);
            }
        }

        private bool CanConsumeNow(out int slotIndex, out string productId)
        {
            slotIndex = -1;
            productId = "";
            if (UIScreenStack.CurrentLayer != UILayer.WorldHud) return false;
            if (MinigameDirector.IsActive) return false;
            if (PropertyGridController.Instance != null && PropertyGridController.Instance.IsBuildMode) return false;
            if (_hotbar == null || !_hotbar.IsVisible) return false;

            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.State.player.bottles == null) return false;

            int idx = _hotbar.SelectedIndex;
            List<BottleStock> bottles = gm.State.player.bottles;
            if (idx < 0 || idx >= bottles.Count) return false;
            BottleStock stock = bottles[idx];
            if (stock == null || stock.count <= 0 || string.IsNullOrEmpty(stock.productId)) return false;

            slotIndex = idx;
            productId = stock.productId.Trim().ToLowerInvariant();
            return true;
        }

        private void CancelHold()
        {
            _holding = false;
            _holdElapsed = 0f;
            HeldItemViewmodel.ConsumeProgress01 = 0f;
            HeldItemViewmodel.ConsumeStyle = "";
        }

        private void CompleteConsume(int slotIndex, string prodId)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.State.player.bottles == null) return;
            List<BottleStock> bottles = gm.State.player.bottles;
            if (slotIndex < 0 || slotIndex >= bottles.Count) return;
            BottleStock stock = bottles[slotIndex];
            if (stock == null || stock.count <= 0) return;

            stock.count--;
            if (stock.count <= 0) bottles.RemoveAt(slotIndex);
            GameEvents.RaiseBottlesChanged(gm.BottleCount, 0);

            _activeEffectProduct = prodId;
            _effectClock = 0f;

            switch (prodId)
            {
                case "bourbon":
                    _activeEffectLabel = "TIPSY · Bourbon Wobble";
                    _effectDuration = 25f;
                    _effectRemaining = 25f;
                    ShowToast("Chugged Bourbon! Feeling warm & wobbly...", new Color(1f, 0.78f, 0.34f, 1f), 3.2f);
                    break;
                case "herb":
                    _activeEffectLabel = "CHILL · Heartland Haze";
                    _effectDuration = 28f;
                    _effectRemaining = 28f;
                    _cloudFlash = 0.65f;
                    ShowToast("Lit up Heartland Green... everything feels smooth.", new Color(0.42f, 0.96f, 0.56f, 1f), 3.2f);
                    break;
                case "pods":
                    _activeEffectLabel = "CLOUD RUSH · Vape Buzz";
                    _effectDuration = 18f;
                    _effectRemaining = 18f;
                    _cloudFlash = 1.0f;
                    ShowToast("HUGE Vape Cloud! Crisp nicotine head-rush!", new Color(0.32f, 0.92f, 1f, 1f), 3.0f);
                    break;
                case "caps":
                    _activeEffectLabel = "TRIPPING · Bioluminescent Caps";
                    _effectDuration = 30f;
                    _effectRemaining = 30f;
                    ShowToast("Ate Shroom Caps... the colors are breathing!", new Color(0.86f, 0.46f, 1f, 1f), 3.5f);
                    break;
                case "elixir":
                    _activeEffectLabel = "HYPER-CHARGED · Lab Elixir";
                    _effectDuration = 24f;
                    _effectRemaining = 24f;
                    gm.AddXp(1);
                    ShowToast("Drank Lab Elixir! Hyper-charged focus (+1 XP)!", new Color(0.36f, 0.78f, 1f, 1f), 3.2f);
                    break;
                case "blocks":
                    _activeEffectLabel = "WIRED · Pure Adrenaline";
                    _effectDuration = 22f;
                    _effectRemaining = 22f;
                    ShowToast("Sampled Pressed Block! Heart racing at 180 BPM!", new Color(1f, 0.94f, 0.72f, 1f), 3.2f);
                    break;
                case "packs":
                    _activeEffectLabel = "HOLO LUCK";
                    _effectDuration = 10f;
                    _effectRemaining = 10f;
                    float roll = UnityEngine.Random.value;
                    if (roll > 0.80f)
                    {
                        gm.AddDirtyCash(150);
                        gm.AddXp(4);
                        ShowToast("★ ULTRA-RARE HOLO PULL! +$150 collector value & +4 XP!", new Color(1f, 0.86f, 0.28f, 1f), 4.5f);
                    }
                    else if (roll > 0.40f)
                    {
                        gm.AddDirtyCash(60);
                        gm.AddXp(2);
                        ShowToast("RARE FOIL PULL! +$60 value & +2 XP!", new Color(0.40f, 0.92f, 1f, 1f), 3.5f);
                    }
                    else
                    {
                        gm.AddDirtyCash(20);
                        ShowToast("Common pack pull (+$20 trade-in).", new Color(0.86f, 0.84f, 0.78f, 1f), 2.8f);
                    }
                    break;
                default:
                    _activeEffectLabel = "TUNED UP";
                    _effectDuration = 12f;
                    _effectRemaining = 12f;
                    gm.AddXp(1);
                    ShowToast("Used " + prodId + " (+1 XP)!", new Color(1f, 0.84f, 0.46f, 1f), 2.8f);
                    break;
            }
        }

        private void ShowToast(string msg, Color col, float sec)
        {
            _toast = msg;
            _toastColor = col;
            _toastTimer = sec;
        }

        // ------------------------------------------------------------------ Visual Screen Effects & Progress HUD

        private void EnsureStyles()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }
            if (_pillStyle == null)
            {
                _pillStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _pillStyle.normal.textColor = Color.white;
            }
            if (_toastStyle == null)
            {
                _toastStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            }
        }

        private void OnGUI()
        {
            EnsureStyles();

            // 1. Full-screen translucent color/cloud tint for active product effects
            if (_effectRemaining > 0f && !string.IsNullOrEmpty(_activeEffectProduct))
            {
                float elapsed = _effectDuration - _effectRemaining;
                float env = Mathf.Clamp01(elapsed / 1.0f) * Mathf.Clamp01(_effectRemaining / 3.0f);
                Color tint = Color.clear;

                switch (_activeEffectProduct)
                {
                    case "bourbon":
                        tint = new Color(0.95f, 0.56f, 0.14f, (0.10f + Mathf.Sin(_effectClock * 2.0f) * 0.03f) * env);
                        break;
                    case "herb":
                        tint = new Color(0.18f, 0.72f, 0.34f, (0.12f + Mathf.Sin(_effectClock * 1.1f) * 0.03f) * env);
                        break;
                    case "pods":
                        tint = new Color(0.24f, 0.88f, 0.96f, 0.08f * env);
                        break;
                    case "caps":
                        Color rainbow = Color.HSVToRGB((_effectClock * 0.14f) % 1f, 0.72f, 0.95f);
                        tint = new Color(rainbow.r, rainbow.g, rainbow.b, 0.17f * env);
                        break;
                    case "elixir":
                        tint = new Color(0.16f, 0.54f, 1f, (0.11f + Mathf.Sin(_effectClock * 5f) * 0.03f) * env);
                        break;
                    case "blocks":
                        tint = new Color(1f, 0.95f, 0.82f, (0.09f + Mathf.Sin(_effectClock * 7f) * 0.03f) * env);
                        break;
                }

                if (tint.a > 0.002f)
                {
                    GUI.color = tint;
                    GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _whiteTex);
                    GUI.color = Color.white;
                }

                // Active effect timer badge (top-center below clock)
                string badge = _activeEffectLabel + "  (" + Mathf.CeilToInt(_effectRemaining) + "s)";
                Rect br = new Rect(Screen.width * 0.5f - 155f, 54f, 310f, 26f);
                GUI.color = new Color(0.06f, 0.06f, 0.08f, 0.84f);
                GUI.DrawTexture(br, _whiteTex);
                GUI.color = Color.white;
                GUI.Label(br, badge, _pillStyle);
            }

            // Exhale vapor / smoke puff flash
            if (_cloudFlash > 0.01f)
            {
                Color c = _activeEffectProduct == "herb"
                    ? new Color(0.55f, 0.88f, 0.62f, _cloudFlash * 0.42f)
                    : new Color(0.84f, 0.96f, 1f, _cloudFlash * 0.48f);
                GUI.color = c;
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), _whiteTex);
                GUI.color = Color.white;
            }

            // 2. Hold-LMB consumption progress bar
            if (_holding && _holdElapsed > HoldDelaySeconds)
            {
                float progress = Mathf.Clamp01((_holdElapsed - HoldDelaySeconds) / ConsumeDurationSeconds);
                float bw = 260f;
                float bx = (Screen.width - bw) * 0.5f;
                float by = Screen.height * 0.5f + 46f;
                GUI.color = new Color(0.06f, 0.05f, 0.05f, 0.90f);
                GUI.DrawTexture(new Rect(bx - 4f, by - 4f, bw + 8f, 34f), _whiteTex);
                GUI.color = new Color(0.96f, 0.76f, 0.28f, 0.95f);
                GUI.DrawTexture(new Rect(bx, by, bw * progress, 26f), _whiteTex);
                GUI.color = Color.white;
                GUI.Label(new Rect(bx, by, bw, 26f), VerbFor(_holdProductId) + " " + Mathf.RoundToInt(progress * 100f) + "%", _pillStyle);
            }
            else if (CanConsumeNow(out _, out string heldProd))
            {
                // Subtle bottom-right hint showing you can hold LMB to use your held item
                Rect hr = new Rect(Screen.width - 250f, Screen.height - 46f, 232f, 26f);
                GUI.color = new Color(0.06f, 0.06f, 0.07f, 0.72f);
                GUI.DrawTexture(hr, _whiteTex);
                GUI.color = new Color(1f, 0.88f, 0.56f, 0.95f);
                GUI.Label(hr, "[Hold LMB] " + VerbFor(heldProd), _pillStyle);
                GUI.color = Color.white;
            }

            // 3. Feedback toast
            if (!string.IsNullOrEmpty(_toast))
            {
                float tw = Mathf.Min(640f, Screen.width - 40f);
                Rect tr = new Rect((Screen.width - tw) * 0.5f, 92f, tw, 34f);
                GUI.color = new Color(0.06f, 0.05f, 0.05f, 0.90f);
                GUI.DrawTexture(tr, _whiteTex);
                GUI.color = Color.white;
                _toastStyle.normal.textColor = _toastColor;
                GUI.Label(tr, _toast, _toastStyle);
            }
        }

        private static string GestureFor(string prodId)
        {
            switch (prodId)
            {
                case "bourbon":
                case "elixir":
                    return "drink";
                case "pods":
                case "herb":
                    return "puff";
                case "packs":
                    return "rip";
                default:
                    return "pop";
            }
        }

        private static string VerbFor(string prodId)
        {
            switch (prodId)
            {
                case "bourbon": return "Drink Bourbon";
                case "herb": return "Smoke Bud";
                case "pods": return "Hit Vape";
                case "caps": return "Eat Shrooms";
                case "elixir": return "Drink Elixir";
                case "packs": return "Rip Foil Pack";
                case "blocks": return "Sample Block";
                case "parts": return "Inspect Part";
                default: return "Use Item";
            }
        }
    }
}
