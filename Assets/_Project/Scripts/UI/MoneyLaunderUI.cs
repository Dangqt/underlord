using System;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.UI
{
    /// <summary>
    /// Interactive Money Laundering Banking UI for Ashford and all City_* scenes.
    ///   - Auto-bootstraps on City_* scenes and implements IScreen at UILayer.LiveOverlay
    ///     so UIScreenStack automatically frees the cursor and blocks world input.
    ///   - Opened either by interacting with a physical Laundering Station (0–20% rates)
    ///     or remotely with [L] from WorldHud ("Shell Wire / Crypto Drop", 22% fee).
    ///   - Features amount presets ($100, $250, $500, MAX), ownership fee bonuses,
    ///     and an interactive "Cook the Books" oscillating timing bar ([Space] in the green
    ///     zone halves the fee + 0 Heat + +2 bonus XP; miss = normal fee + +2 Heat).
    /// </summary>
    public sealed class MoneyLaunderUI : MonoBehaviour, IScreen
    {
        public const string ScreenIdValue = "money_launder";

        private const string RemoteStationName = "Shell Wire / Crypto Drop";
        private const int RemoteBaseFee = 22;
        private const int RemoteMaxPerWash = 1000;
        private const int RemoteHeatPerWash = 2;

        private const float GreenZoneMin = 0.37f;
        private const float GreenZoneMax = 0.63f;
        private const float NeedleSpeed = 1.45f;

        public static MoneyLaunderUI Instance { get; private set; }

        public string ScreenId { get { return ScreenIdValue; } }
        public UILayer Layer { get { return UILayer.LiveOverlay; } }
        public bool IsOpen { get { return _isOpen; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return false; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Modal; } }
        public int SortOrder { get { return 18; } }

        private bool _isOpen;
        private int _openedFrame = -1;

        private string _stationName = RemoteStationName;
        private string _siteId = "";
        private int _baseFeePercent = RemoteBaseFee;
        private int _ownedFeePercent = RemoteBaseFee;
        private int _maxPerWash = RemoteMaxPerWash;
        private int _heatPerWash = RemoteHeatPerWash;
        private int _selectedAmount = 250;

        // "Cook the Books" timing bar state
        private bool _miniCheckActive;
        private float _needlePos = 0.1f;
        private float _needleDir = 1f;
        private float _lastLockedPos = -1f;
        private bool _lastLockedHit;

        private string _feedback = "";
        private Color _feedbackColor = new Color(0.45f, 0.96f, 0.62f, 1f);

        private Texture2D _whiteTex;
        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _valueStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _btnStyle;
        private GUIStyle _centerBoldStyle;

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
            string sceneName = SceneManager.GetActiveScene().name ?? "";
            if (!sceneName.StartsWith("City_", StringComparison.OrdinalIgnoreCase)) return;
            if (Instance != null) return;

            GameObject go = new GameObject("MoneyLaunderUI");
            go.AddComponent<MoneyLaunderUI>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            UIScreenStack.Register(this);
            GameEvents.OnStateReplaced += HandleStateReplaced;
        }

        private void OnDisable()
        {
            GameEvents.OnStateReplaced -= HandleStateReplaced;
            Close();
            UIScreenStack.Unregister(this);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_whiteTex != null) Destroy(_whiteTex);
        }

        private void HandleStateReplaced()
        {
            Close();
        }

        /// <summary>
        /// Opens the laundering banking card for a specific physical station (called via reflection
        /// from MoneyLaunderInteractable) or for the remote Shell Wire option.
        /// </summary>
        public bool OpenForStation(
            string stationName,
            string siteId,
            int baseFeePercent,
            int ownedFeePercent,
            int maxPerWash,
            int heatPerWash)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return false;
            if (UIScreenRules.FrontMenuActive || Underlord.Gameplay.MinigameDirector.IsActive) return false;

            _stationName = string.IsNullOrEmpty(stationName) ? RemoteStationName : stationName;
            _siteId = siteId ?? "";
            _baseFeePercent = Mathf.Clamp(baseFeePercent, 0, 95);
            _ownedFeePercent = Mathf.Clamp(ownedFeePercent, 0, 95);
            _maxPerWash = Mathf.Max(50, maxPerWash);
            _heatPerWash = Mathf.Max(0, heatPerWash);

            _miniCheckActive = false;
            _needlePos = 0.1f;
            _needleDir = 1f;
            _lastLockedPos = -1f;
            _feedback = "";

            int dirty = gm.State.player.dirtyCash;
            if (dirty <= 0)
            {
                _selectedAmount = Mathf.Min(250, _maxPerWash);
            }
            else
            {
                _selectedAmount = Mathf.Clamp(250, 1, Mathf.Min(dirty, _maxPerWash));
            }

            _isOpen = true;
            _openedFrame = Time.frameCount;
            UIScreenStack.Sync(this);
            return true;
        }

        public bool OpenRemoteWire()
        {
            return OpenForStation(
                RemoteStationName,
                "",
                RemoteBaseFee,
                RemoteBaseFee,
                RemoteMaxPerWash,
                RemoteHeatPerWash);
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            _miniCheckActive = false;
            UIScreenStack.Sync(this);
        }

        private void Update()
        {
            if (_isOpen && _miniCheckActive)
            {
                float dt = Time.unscaledDeltaTime;
                if (dt > 0.05f) dt = 0.05f;
                _needlePos += _needleDir * NeedleSpeed * dt;
                if (_needlePos >= 1f)
                {
                    _needlePos = 1f;
                    _needleDir = -1f;
                }
                else if (_needlePos <= 0f)
                {
                    _needlePos = 0f;
                    _needleDir = 1f;
                }
            }

#if ENABLE_LEGACY_INPUT_MANAGER
            if (!_isOpen)
            {
                if (Input.GetKeyDown(KeyCode.L)
                    && UIScreenStack.CurrentLayer == UILayer.WorldHud
                    && !UIScreenStack.ClosedThisFrame
                    && !UIScreenRules.FrontMenuActive
                    && !Underlord.Gameplay.MinigameDirector.IsActive)
                {
                    OpenRemoteWire();
                }
                return;
            }

            if (Time.frameCount == _openedFrame) return;
            if (!UIScreenStack.IsTop(this)) return;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
                return;
            }

            if (_miniCheckActive)
            {
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    ResolveCookBooksAttempt();
                }
                return;
            }

            if (Input.GetKeyDown(KeyCode.L))
            {
                Close();
            }
#endif
        }

        // ------------------------------------------------------------------ Economy & Mini-Check Logic

        private bool IsSiteOwned(GameManager gm)
        {
            if (gm == null || gm.State == null || string.IsNullOrEmpty(_siteId)) return false;
            BusinessState biz = gm.State.FindBusiness(_siteId, out CityState _);
            return biz != null && biz.owner == OwnerIds.Player;
        }

        private int GetEffectiveFeePercent(GameManager gm)
        {
            return IsSiteOwned(gm) ? _ownedFeePercent : _baseFeePercent;
        }

        private int ComputeWashAmount(GameManager gm)
        {
            if (gm == null || gm.State == null || gm.State.player == null) return 0;
            int maxAllowed = Mathf.Min(gm.State.player.dirtyCash, _maxPerWash);
            if (maxAllowed <= 0) return 0;
            return Mathf.Clamp(_selectedAmount, 1, maxAllowed);
        }

        private void StartCookBooksMiniCheck()
        {
            GameManager gm = GameManager.Instance;
            int gross = ComputeWashAmount(gm);
            if (gross <= 0)
            {
                SetFeedback("No dirty cash available to wash.", false);
                return;
            }

            _miniCheckActive = true;
            _needlePos = 0.06f;
            _needleDir = 1f;
            _lastLockedPos = -1f;
            SetFeedback("Cook the Books active — hit [Space] inside the green zone!", true);
        }

        private void ResolveCookBooksAttempt()
        {
            if (!_miniCheckActive) return;
            _miniCheckActive = false;
            _lastLockedPos = _needlePos;

            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return;

            int baseFee = GetEffectiveFeePercent(gm);
            bool hit = _needlePos >= GreenZoneMin && _needlePos <= GreenZoneMax;
            _lastLockedHit = hit;

            if (hit)
            {
                int halvedFee = baseFee / 2;
                ExecuteWash(gm, halvedFee, 0, 4, "COOKED THE BOOKS! Fee halved to " + halvedFee + "%, 0 Heat, +2 bonus XP!");
            }
            else
            {
                int penaltyHeat = _heatPerWash + 2;
                ExecuteWash(gm, baseFee, penaltyHeat, 2, "Audit slip! Normal " + baseFee + "% fee & +" + penaltyHeat + " Heat.");
            }
        }

        private void ExecuteStandardWash()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return;

            int fee = GetEffectiveFeePercent(gm);
            ExecuteWash(gm, fee, _heatPerWash, 2, null);
        }

        private void ExecuteWash(GameManager gm, int appliedFeePercent, int appliedHeat, int xpGain, string customPrefix)
        {
            if (gm == null || gm.State == null || gm.State.player == null) return;
            PlayerProgress p = gm.State.player;
            int gross = ComputeWashAmount(gm);
            if (gross <= 0)
            {
                SetFeedback("No dirty cash available to wash.", false);
                return;
            }

            int feeDollars = appliedFeePercent <= 0 ? 0 : Mathf.RoundToInt(gross * (appliedFeePercent / 100f));
            int netClean = Mathf.Max(1, gross - feeDollars);

            gm.AddDirtyCash(-gross);
            gm.AddCleanCash(netClean);
            p.totalLaundered += netClean;
            gm.AddXp(xpGain);

            if (appliedHeat > 0)
            {
                string cityId = string.IsNullOrEmpty(p.currentCityId) ? "ashford" : p.currentCityId;
                gm.AddHeat(cityId, appliedHeat);
            }

            // Re-clamp selected amount if dirty cash dropped below it
            if (p.dirtyCash > 0 && _selectedAmount > p.dirtyCash)
            {
                _selectedAmount = Mathf.Min(p.dirtyCash, _maxPerWash);
            }

            string summary = "Washed $" + gross + " -> +$" + netClean + " Clean Cash";
            if (appliedHeat > 0) summary += " (+" + appliedHeat + " Heat)";
            if (!string.IsNullOrEmpty(customPrefix))
            {
                SetFeedback(customPrefix + "  " + summary, appliedHeat <= _heatPerWash);
            }
            else
            {
                SetFeedback(summary + "  (+" + xpGain + " XP)", true);
            }
        }

        private void SetFeedback(string msg, bool ok)
        {
            _feedback = msg ?? "";
            _feedbackColor = ok
                ? new Color(0.42f, 0.96f, 0.62f, 1f)
                : new Color(1.00f, 0.48f, 0.36f, 1f);
        }

        // ------------------------------------------------------------------ IMGUI Styling & Rendering

        private void EnsureStyles()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }
            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 21, fontStyle = FontStyle.Bold };
                _titleStyle.normal.textColor = new Color(0.98f, 0.84f, 0.38f, 1f);
            }
            if (_subtitleStyle == null)
            {
                _subtitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold };
                _subtitleStyle.normal.textColor = new Color(0.48f, 0.95f, 0.68f, 1f);
            }
            if (_headerStyle == null)
            {
                _headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
                _headerStyle.normal.textColor = new Color(0.92f, 0.86f, 0.68f, 1f);
            }
            if (_valueStyle == null)
            {
                _valueStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
                _valueStyle.normal.textColor = new Color(0.96f, 0.98f, 0.95f, 1f);
            }
            if (_bodyStyle == null)
            {
                _bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
                _bodyStyle.normal.textColor = new Color(0.86f, 0.92f, 0.88f, 1f);
            }
            if (_smallStyle == null)
            {
                _smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
                _smallStyle.normal.textColor = new Color(0.68f, 0.78f, 0.72f, 1f);
            }
            if (_btnStyle == null)
            {
                _btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 12, fontStyle = FontStyle.Bold };
                _btnStyle.normal.textColor = Color.white;
            }
            if (_centerBoldStyle == null)
            {
                _centerBoldStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _centerBoldStyle.normal.textColor = Color.white;
            }
        }

        private void DrawRect(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, _whiteTex);
            GUI.color = Color.white;
        }

        private bool IsHovered(Rect r)
        {
            return Event.current != null && r.Contains(Event.current.mousePosition);
        }

        private void DrawHoverFrame(Rect r, bool hovered)
        {
            if (!hovered) return;
            DrawRect(r, new Color(1f, 0.94f, 0.72f, 0.16f));
            Color rim = new Color(1f, 0.90f, 0.48f, 0.98f);
            DrawRect(new Rect(r.x, r.y, r.width, 2f), rim);
            DrawRect(new Rect(r.x, r.yMax - 2f, r.width, 2f), rim);
            DrawRect(new Rect(r.x, r.y, 2f, r.height), rim);
            DrawRect(new Rect(r.xMax - 2f, r.y, 2f, r.height), rim);
        }

        private void OnGUI()
        {
            if (!_isOpen) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return;
            EnsureStyles();

            PlayerProgress p = gm.State.player;
            bool owned = IsSiteOwned(gm);
            int effectiveFee = GetEffectiveFeePercent(gm);
            int gross = ComputeWashAmount(gm);
            int feeDollars = gross > 0 && effectiveFee > 0 ? Mathf.RoundToInt(gross * (effectiveFee / 100f)) : 0;
            int netClean = gross > 0 ? Mathf.Max(1, gross - feeDollars) : 0;

            // Dimmed backdrop
            DrawRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.01f, 0.04f, 0.03f, 0.74f));

            float pw = Mathf.Min(Mathf.Clamp(Screen.width * 0.68f, 840f, 1100f), Screen.width - 36f);
            float ph = Mathf.Min(Mathf.Clamp(Screen.height * 0.74f, 580f, 740f), Screen.height - 36f);
            float px = (Screen.width - pw) * 0.5f;
            float py = (Screen.height - ph) * 0.5f;

            // Gold outer border + deep emerald banking card
            DrawRect(new Rect(px - 2f, py - 2f, pw + 4f, ph + 4f), new Color(0.90f, 0.74f, 0.30f, 0.92f));
            DrawRect(new Rect(px, py, pw, ph), new Color(0.04f, 0.10f, 0.08f, 0.98f));
            // Subtle top emerald header band
            DrawRect(new Rect(px, py, pw, 72f), new Color(0.06f, 0.17f, 0.13f, 0.98f));
            DrawRect(new Rect(px, py + 72f, pw, 2f), new Color(0.84f, 0.68f, 0.26f, 0.70f));

            // Title & Ownership Banner
            GUI.Label(new Rect(px + 20f, py + 12f, pw - 120f, 28f), _stationName.ToUpperInvariant(), _titleStyle);

            string ownerBanner;
            Color ownerColor;
            if (string.IsNullOrEmpty(_siteId))
            {
                ownerBanner = "PUBLIC / REMOTE TERMINAL — " + effectiveFee + "% CUT  ·  Visit owned businesses for 0–4% rates!";
                ownerColor = new Color(0.98f, 0.78f, 0.36f, 1f);
            }
            else if (owned)
            {
                ownerBanner = effectiveFee == 0
                    ? "OWNED — 0% FEE!  (Full Front-Business Wash)"
                    : "OWNED — " + effectiveFee + "% FEE!  (Owner Discount Active)";
                ownerColor = new Color(0.36f, 0.98f, 0.62f, 1f);
            }
            else
            {
                ownerBanner = "Not Owned — " + effectiveFee + "% cut  (Buy this front for " + _ownedFeePercent + "% fee!)";
                ownerColor = new Color(0.98f, 0.66f, 0.38f, 1f);
            }
            _subtitleStyle.normal.textColor = ownerColor;
            GUI.Label(new Rect(px + 20f, py + 43f, pw - 120f, 22f), ownerBanner, _subtitleStyle);

            Rect closeBtn = new Rect(px + pw - 90f, py + 18f, 70f, 30f);
            bool hoverClose = IsHovered(closeBtn);
            if (GUI.Button(closeBtn, "[Esc]", _btnStyle))
            {
                Close();
                return;
            }
            DrawHoverFrame(closeBtn, hoverClose);

            // Cash Stat Strip (3 cards: Dirty Cash, Clean Cash, Lifetime Laundered)
            float stripY = py + 86f;
            float cardGap = 12f;
            float cardW = (pw - 40f - cardGap * 2f) / 3f;
            DrawStatCard(new Rect(px + 20f, stripY, cardW, 60f), "DIRTY CASH", "$" + p.dirtyCash, new Color(0.96f, 0.66f, 0.36f, 1f));
            DrawStatCard(new Rect(px + 20f + cardW + cardGap, stripY, cardW, 60f), "CLEAN CASH", "$" + p.cleanCash, new Color(0.38f, 0.96f, 0.62f, 1f));
            DrawStatCard(new Rect(px + 20f + (cardW + cardGap) * 2f, stripY, cardW, 60f), "LIFETIME LAUNDERED", "$" + p.totalLaundered, new Color(0.96f, 0.84f, 0.42f, 1f));

            // Amount Selector Section
            float amtY = stripY + 74f;
            GUI.Label(new Rect(px + 20f, amtY, pw - 40f, 20f),
                "SELECT WASH AMOUNT   (Station Limit: $" + _maxPerWash + " per wash)", _headerStyle);

            float btnY = amtY + 26f;
            float btnGap = 10f;
            float amtBtnW = (pw - 40f - btnGap * 3f) / 4f;
            int maxAvailable = Mathf.Min(p.dirtyCash, _maxPerWash);

            DrawAmountPresetButton(new Rect(px + 20f, btnY, amtBtnW, 34f), "$100", 100, maxAvailable);
            DrawAmountPresetButton(new Rect(px + 20f + (amtBtnW + btnGap), btnY, amtBtnW, 34f), "$250", 250, maxAvailable);
            DrawAmountPresetButton(new Rect(px + 20f + (amtBtnW + btnGap) * 2f, btnY, amtBtnW, 34f), "$500", 500, maxAvailable);
            DrawAmountPresetButton(new Rect(px + 20f + (amtBtnW + btnGap) * 3f, btnY, amtBtnW, 34f), "MAX ($" + maxAvailable + ")", maxAvailable, maxAvailable);

            // Transaction Preview Box
            float prevY = btnY + 46f;
            Rect prevRect = new Rect(px + 20f, prevY, pw - 40f, 54f);
            DrawRect(prevRect, new Color(0.06f, 0.14f, 0.11f, 0.96f));
            DrawRect(new Rect(prevRect.x, prevRect.y, 4f, prevRect.height), new Color(0.90f, 0.74f, 0.30f, 0.95f));

            string heatLabel = _heatPerWash > 0 ? "+" + _heatPerWash + " Heat" : "0 Heat";
            string previewLine1 = gross > 0
                ? "Wash $" + gross + " Dirty  ->  +$" + netClean + " Clean   (Fee: " + effectiveFee + "% / -$" + feeDollars + "  ·  " + heatLabel + ")"
                : "You have $0 Dirty Cash to wash right now.";
            string previewLine2 = "Cook Books Bonus: Hit [Space] in the green zone for " + (effectiveFee / 2) + "% fee, 0 Heat & +2 bonus XP!  (Miss = +" + (_heatPerWash + 2) + " Heat)";
            GUI.Label(new Rect(prevRect.x + 14f, prevRect.y + 7f, prevRect.width - 24f, 20f), previewLine1, _bodyStyle);
            GUI.Label(new Rect(prevRect.x + 14f, prevRect.y + 29f, prevRect.width - 24f, 18f), previewLine2, _smallStyle);

            // Interactive "Cook the Books" Timing Bar
            float barSectionY = prevY + 66f;
            GUI.Label(new Rect(px + 20f, barSectionY, pw - 40f, 20f), "COOK THE BOOKS TIMING BAR", _headerStyle);

            Rect barRect = new Rect(px + 20f, barSectionY + 24f, pw - 40f, 34f);
            DrawRect(barRect, new Color(0.14f, 0.08f, 0.08f, 0.98f));

            // Green sweet-spot zone
            float gzX = barRect.x + barRect.width * GreenZoneMin;
            float gzW = barRect.width * (GreenZoneMax - GreenZoneMin);
            DrawRect(new Rect(gzX, barRect.y + 2f, gzW, barRect.height - 4f), new Color(0.12f, 0.68f, 0.36f, 0.92f));
            DrawRect(new Rect(gzX, barRect.y, 2f, barRect.height), new Color(0.96f, 0.84f, 0.38f, 0.95f));
            DrawRect(new Rect(gzX + gzW - 2f, barRect.y, 2f, barRect.height), new Color(0.96f, 0.84f, 0.38f, 0.95f));

            // Zone caption
            GUI.Label(new Rect(gzX, barRect.y, gzW, barRect.height), "SWEET SPOT", _centerBoldStyle);

            // Oscillating or last-locked needle
            if (_miniCheckActive)
            {
                float nx = barRect.x + barRect.width * _needlePos;
                DrawRect(new Rect(nx - 3f, barRect.y - 4f, 6f, barRect.height + 8f), new Color(1.00f, 0.92f, 0.42f, 1f));
            }
            else if (_lastLockedPos >= 0f)
            {
                float nx = barRect.x + barRect.width * _lastLockedPos;
                Color lockCol = _lastLockedHit
                    ? new Color(0.40f, 1.00f, 0.64f, 1f)
                    : new Color(1.00f, 0.36f, 0.30f, 1f);
                DrawRect(new Rect(nx - 3f, barRect.y - 3f, 6f, barRect.height + 6f), lockCol);
            }

            // Action Buttons
            float actY = barSectionY + 72f;
            float actW = (pw - 52f) * 0.5f;

            bool canStdWash = gross > 0 && !_miniCheckActive;
            GUI.enabled = canStdWash;
            Rect stdBtn = new Rect(px + 20f, actY, actW, 42f);
            bool hoverStd = canStdWash && IsHovered(stdBtn);
            DrawRect(stdBtn, canStdWash
                ? (hoverStd ? new Color(0.20f, 0.60f, 0.40f, 0.98f) : new Color(0.14f, 0.48f, 0.32f, 0.95f))
                : new Color(0.16f, 0.20f, 0.18f, 0.70f));
            if (GUI.Button(stdBtn, "Wash Now (Standard " + effectiveFee + "% Fee)", _btnStyle))
            {
                ExecuteStandardWash();
            }
            DrawHoverFrame(stdBtn, hoverStd);
            GUI.enabled = true;

            Rect cookBtn = new Rect(px + 32f + actW, actY, actW, 42f);
            if (_miniCheckActive)
            {
                bool hoverLock = IsHovered(cookBtn);
                DrawRect(cookBtn, hoverLock ? new Color(0.96f, 0.74f, 0.22f, 0.98f) : new Color(0.86f, 0.64f, 0.14f, 0.98f));
                if (GUI.Button(cookBtn, "LOCK LEDGER NOW  [SPACE]", _btnStyle))
                {
                    ResolveCookBooksAttempt();
                }
                DrawHoverFrame(cookBtn, hoverLock);
            }
            else
            {
                bool canCook = gross > 0;
                GUI.enabled = canCook;
                bool hoverCook = canCook && IsHovered(cookBtn);
                DrawRect(cookBtn, canCook
                    ? (hoverCook ? new Color(0.80f, 0.62f, 0.20f, 0.98f) : new Color(0.68f, 0.52f, 0.14f, 0.96f))
                    : new Color(0.18f, 0.20f, 0.18f, 0.70f));
                if (GUI.Button(cookBtn, "Cook Books Mini-Check  (Half Fee)", _btnStyle))
                {
                    StartCookBooksMiniCheck();
                }
                DrawHoverFrame(cookBtn, hoverCook);
                GUI.enabled = true;
            }

            // Bottom feedback bar
            float fbY = py + ph - 44f;
            DrawRect(new Rect(px + 20f, fbY, pw - 40f, 30f), new Color(0.03f, 0.08f, 0.06f, 0.95f));
            if (!string.IsNullOrEmpty(_feedback))
            {
                GUIStyle fbStyle = new GUIStyle(_bodyStyle) { fontStyle = FontStyle.Bold };
                fbStyle.normal.textColor = _feedbackColor;
                GUI.Label(new Rect(px + 30f, fbY + 5f, pw - 60f, 22f), _feedback, fbStyle);
            }
            else
            {
                GUI.Label(new Rect(px + 30f, fbY + 6f, pw - 60f, 20f),
                    "Tip: Press [L] anytime in town for Remote Wire, or visit Ashford fronts for 0–12% rates.", _smallStyle);
            }
        }

        private void DrawStatCard(Rect r, string label, string value, Color accent)
        {
            DrawRect(r, new Color(0.07f, 0.15f, 0.12f, 0.96f));
            DrawRect(new Rect(r.x, r.y, r.width, 3f), accent);
            GUI.Label(new Rect(r.x + 10f, r.y + 8f, r.width - 20f, 16f), label, _smallStyle);
            GUIStyle val = new GUIStyle(_valueStyle);
            val.normal.textColor = accent;
            GUI.Label(new Rect(r.x + 10f, r.y + 26f, r.width - 20f, 26f), value, val);
        }

        private void DrawAmountPresetButton(Rect r, string label, int amount, int maxAvailable)
        {
            int clamped = maxAvailable > 0 ? Mathf.Clamp(amount, 1, maxAvailable) : amount;
            bool selected = maxAvailable > 0 && _selectedAmount == clamped;
            bool interactive = !_miniCheckActive && maxAvailable > 0;
            bool hovered = interactive && IsHovered(r);
            Color bg = selected
                ? new Color(0.18f, 0.56f, 0.36f, 0.98f)
                : (hovered ? new Color(0.14f, 0.28f, 0.22f, 0.98f) : new Color(0.09f, 0.17f, 0.14f, 0.95f));
            DrawRect(r, bg);
            if (selected)
            {
                DrawRect(new Rect(r.x, r.y + r.height - 3f, r.width, 3f), new Color(0.96f, 0.82f, 0.34f, 1f));
            }
            if (GUI.Button(r, label, _btnStyle) && interactive)
            {
                _selectedAmount = clamped;
            }
            DrawHoverFrame(r, hovered);
        }
    }
}
