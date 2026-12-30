using System;
using System.Reflection;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.UI
{
    /// <summary>
    /// Interactive Story Character Hub UI (IScreen at UILayer.LiveOverlay, auto-bootstraps on City_* scenes).
    /// Opened when pressing [E] on any of the 20 story characters via
    /// StoryCharacterInteractionUI.OpenForCharacter(characterId).
    ///
    /// Features a dark-gold dossier card (78% screen, max 1120x720) with crisp hover glow borders:
    ///   - Character Name, Role Title, Home City, Stance badge (NEUTRAL / ALLIED / RIVAL / AT WAR),
    ///     Trust meter (0-100), and stance-reactive voiced story quote.
    ///   - 5 Interactive Actions:
    ///       1. Offer Co-Op Alliance ($200 buy-in or high Trust)
    ///       2. Split a Co-Op Deal (+$120..$260 shared profit, when Allied)
    ///       3. Gift Product / Bribe ($100 -> +18 Trust, cools tension & rivalries)
    ///       4. Call as Wingman Follower (when Allied -> AllyWingmanFollower.SummonWingman via reflection)
    ///       5. DECLARE HIGH-STAKES TURF WAR! (AtWar -> TurfWarRules.StartWar -> Banner -> Close)
    /// </summary>
    public sealed class StoryCharacterInteractionUI : MonoBehaviour, IScreen
    {
        public const string ScreenIdValue = "story_character_interaction";

        private const int AllianceBuyInCash = 200;
        private const int GiftBribeCost = 100;
        private const int GiftTrustGain = 18;
        private const int GiftTensionRelief = -12;
        private const float CoopDealCooldownSeconds = 4f;

        public static StoryCharacterInteractionUI Instance { get; private set; }

        public string ScreenId { get { return ScreenIdValue; } }
        public UILayer Layer { get { return UILayer.LiveOverlay; } }
        public bool IsOpen { get { return _isOpen; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return false; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Modal; } }
        public int SortOrder { get { return 22; } }

        private bool _isOpen;
        private int _openedFrame = -1;
        private StoryNpcProfile _activeProfile;
        private string _feedback = "";
        private Color _feedbackColor = new Color(0.95f, 0.80f, 0.36f, 1f);
        private float _lastDealTime = -999f;
        private bool _wingmanSummonedThisVisit;

        // Cached reflection handle for AllyWingmanFollower.SummonWingman(string)
        private static bool _wingmanMethodSearched;
        private static MethodInfo _summonWingmanMethod;

        // Procedural IMGUI texture & cached styles (cleaned up in OnDestroy)
        private Texture2D _whiteTex;
        private GUIStyle _kickerStyle;
        private GUIStyle _nameStyle;
        private GUIStyle _roleStyle;
        private GUIStyle _badgeStyle;
        private GUIStyle _statLabelStyle;
        private GUIStyle _statValueStyle;
        private GUIStyle _quoteStyle;
        private GUIStyle _quoteAttrStyle;
        private GUIStyle _sectionStyle;
        private GUIStyle _btnTitleStyle;
        private GUIStyle _btnSubStyle;
        private GUIStyle _feedbackStyle;
        private GUIStyle _footerStyle;
        private GUIStyle _monogramStyle;
        private GUIStyle _centerBoldStyle;

        // Palette
        private static readonly Color ColBackdrop = new Color(0.02f, 0.02f, 0.035f, 0.72f);
        private static readonly Color ColCardBg = new Color(0.075f, 0.067f, 0.058f, 0.98f);
        private static readonly Color ColPanelBg = new Color(0.110f, 0.098f, 0.084f, 0.96f);
        private static readonly Color ColGold = new Color(0.945f, 0.765f, 0.310f, 1f);
        private static readonly Color ColGoldDim = new Color(0.56f, 0.44f, 0.18f, 0.75f);
        private static readonly Color ColEmerald = new Color(0.22f, 0.88f, 0.56f, 1f);
        private static readonly Color ColAmber = new Color(0.96f, 0.62f, 0.20f, 1f);
        private static readonly Color ColCrimson = new Color(0.92f, 0.23f, 0.28f, 1f);
        private static readonly Color ColCyan = new Color(0.28f, 0.84f, 0.96f, 1f);
        private static readonly Color ColTextMain = new Color(0.96f, 0.94f, 0.88f, 1f);
        private static readonly Color ColTextMuted = new Color(0.70f, 0.66f, 0.58f, 1f);

        // ------------------------------------------------------------------ Auto-Bootstrap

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

            GameObject go = new GameObject("StoryCharacterInteractionUI");
            go.AddComponent<StoryCharacterInteractionUI>();
        }

        // ------------------------------------------------------------------ Lifecycle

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
            if (_whiteTex != null)
            {
                Destroy(_whiteTex);
                _whiteTex = null;
            }
        }

        private void HandleStateReplaced()
        {
            Close();
        }

        // ------------------------------------------------------------------ Public Open / Close API

        /// <summary>
        /// Static entry point invoked via reflection by StoryNpcInteractable when pressing [E]
        /// on any of the 20 story characters in the world.
        /// </summary>
        public static bool OpenForCharacter(string characterId)
        {
            if (Instance == null)
            {
                EnsureInActiveScene();
            }
            if (Instance == null)
            {
                GameObject go = new GameObject("StoryCharacterInteractionUI");
                go.AddComponent<StoryCharacterInteractionUI>();
            }
            return Instance != null && Instance.Open(characterId);
        }

        public bool Open(string characterId)
        {
            if (string.IsNullOrEmpty(characterId)) return false;
            if (UIScreenRules.FrontMenuActive || Underlord.Gameplay.MinigameDirector.IsActive) return false;

            StoryNpcProfile profile = StoryCharacterRegistry.Find(characterId);
            if (profile == null) return false;

            FriendRivalryRules.RuntimeStandings.GetOrCreate(
                profile.id,
                profile.displayName,
                profile.homeCityId);

            _activeProfile = profile;
            _isOpen = true;
            _openedFrame = Time.frameCount;
            _wingmanSummonedThisVisit = false;
            _feedback = "";
            _feedbackColor = ColGold;

            UIScreenStack.Poll();
            return true;
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            _activeProfile = null;
            UIScreenStack.Poll();
        }

        private void Update()
        {
            if (!_isOpen) return;

            if (Time.frameCount > _openedFrame && Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
            }
        }

        // ------------------------------------------------------------------ 5 Interactive Actions

        private void ActionOfferAlliance(StoryNpcProfile profile, FriendStanding standing)
        {
            if (profile == null || standing == null) return;
            if (standing.stance == SocialStance.Allied)
            {
                SetFeedback(profile.displayName + " is already Allied with your syndicate.", ColEmerald);
                return;
            }

            GameManager gm = GameManager.Instance;
            int playerRespect = GetPlayerRespect(gm);
            int totalCash = GetTotalPlayerCash(gm);

            bool highTrustWaiver = standing.trust >= FriendRivalryRules.AlliedThreshold;
            int buyIn = highTrustWaiver ? 0 : AllianceBuyInCash;

            if (buyIn > 0 && totalCash < buyIn)
            {
                SetFeedback("Need $" + buyIn + " cash for the alliance buy-in (you have $" + totalCash + ").", ColCrimson);
                return;
            }

            var eval = FriendRivalryRules.EvaluateAllianceOffer(standing.trust, playerRespect, buyIn);
            if (eval.accepted)
            {
                if (buyIn > 0)
                {
                    SpendPlayerCash(gm, buyIn);
                }

                FriendRivalryRules.RuntimeStandings.AdjustTrust(
                    profile.id,
                    eval.trustDelta,
                    profile.displayName,
                    profile.homeCityId);
                FriendRivalryRules.RuntimeStandings.SetStance(
                    profile.id,
                    SocialStance.Allied,
                    profile.displayName,
                    profile.homeCityId);

                if (gm != null) gm.AddXp(15);

                string sub = profile.displayName + " joined your Co-Op circle — Wingman & Deal Splits unlocked!";
                HighStakesEventBannerUI.Show(
                    "ALLIANCE FORGED",
                    profile.displayName.ToUpperInvariant(),
                    sub,
                    HighStakesEventBannerUI.AccentGold);

                SetFeedback("ALLIANCE FORGED! " + eval.reason + " (Wingman unlocked)", ColEmerald);
            }
            else
            {
                if (eval.trustDelta != 0)
                {
                    FriendRivalryRules.RuntimeStandings.AdjustTrust(
                        profile.id,
                        eval.trustDelta,
                        profile.displayName,
                        profile.homeCityId);
                }

                string deltaNote = eval.trustDelta > 0
                    ? " (+" + eval.trustDelta + " Trust — Gift $100 or build Respect to close the deal)"
                    : " (Gift $100 to warm them up first)";
                SetFeedback(eval.reason + deltaNote, ColAmber);
            }
        }

        private void ActionSplitCoopDeal(StoryNpcProfile profile, FriendStanding standing)
        {
            if (profile == null || standing == null) return;
            if (standing.stance != SocialStance.Allied)
            {
                SetFeedback("Forge a Co-Op Alliance with " + profile.displayName + " before splitting deals.", ColAmber);
                return;
            }

            float remainingCooldown = (_lastDealTime + CoopDealCooldownSeconds) - Time.unscaledTime;
            if (remainingCooldown > 0.05f)
            {
                SetFeedback("Next street drop ready in " + Mathf.CeilToInt(remainingCooldown) + "s.", ColAmber);
                return;
            }

            GameManager gm = GameManager.Instance;
            // Gross revenue scaled so player's 55%-75% cut lands cleanly in +$120..$260
            int seed = (standing.dealsTogether * 37) + (profile.districtIndex * 29) + (standing.trust * 3);
            int grossRevenue = 210 + (Mathf.Abs(seed) % 141); // $210..$350
            var split = FriendRivalryRules.ComputeCoopSplit(grossRevenue, standing.trust);
            int playerCut = Mathf.Clamp(split.playerShare, 120, 260);
            int friendCut = Mathf.Max(40, grossRevenue - playerCut);

            if (gm != null)
            {
                gm.AddDirtyCash(playerCut);
                gm.AddXp(12);
                gm.AddRespect(1);
            }

            FriendRivalryRules.RuntimeStandings.RecordCoopDeal(
                profile.id,
                4,
                profile.displayName,
                profile.homeCityId);

            _lastDealTime = Time.unscaledTime;
            SetFeedback(
                "Co-Op Deal Split! You pocketed +$" + playerCut +
                " (" + profile.displayName + " took $" + friendCut + ") · +4 Trust · +12 XP",
                ColEmerald);
        }

        private void ActionGiftBribe(StoryNpcProfile profile, FriendStanding standing)
        {
            if (profile == null || standing == null) return;
            GameManager gm = GameManager.Instance;
            int totalCash = GetTotalPlayerCash(gm);
            if (totalCash < GiftBribeCost)
            {
                SetFeedback("Need $" + GiftBribeCost + " cash to gift product / bribe.", ColCrimson);
                return;
            }

            SocialStance previousStance = standing.stance;
            SpendPlayerCash(gm, GiftBribeCost);

            FriendStanding updated = FriendRivalryRules.RuntimeStandings.AdjustTrust(
                profile.id,
                GiftTrustGain,
                profile.displayName,
                profile.homeCityId);

            string cityId = ResolveActiveCityId(gm, profile.homeCityId);
            TurfDistrictStatus district = TurfWarRules.FindDistrict(cityId, profile.districtIndex);
            if (district != null)
            {
                TurfWarRules.AdjustTension(district, GiftTensionRelief);
            }

            if (gm != null) gm.AddXp(6);

            if (previousStance != SocialStance.Allied && updated != null && updated.stance == SocialStance.Allied)
            {
                HighStakesEventBannerUI.Show(
                    "ALLIANCE FORGED",
                    profile.displayName.ToUpperInvariant(),
                    "Your generosity won them over — Co-Op Deals & Wingman unlocked!",
                    HighStakesEventBannerUI.AccentGold);
                SetFeedback(
                    "Gifted $" + GiftBribeCost + " -> +" + GiftTrustGain +
                    " Trust! " + profile.displayName + " is now ALLIED!",
                    ColEmerald);
            }
            else
            {
                SetFeedback(
                    "Gifted $" + GiftBribeCost + " -> +" + GiftTrustGain +
                    " Trust & cooled District " + profile.districtIndex + " tension.",
                    ColGold);
            }
        }

        private void ActionCallWingman(StoryNpcProfile profile, FriendStanding standing)
        {
            if (profile == null || standing == null) return;
            if (standing.stance != SocialStance.Allied)
            {
                SetFeedback("Only Allied friends can be called as a Wingman Follower.", ColAmber);
                return;
            }

            bool invoked = InvokeSummonWingman(profile.id);
            _wingmanSummonedThisVisit = true;
            if (invoked)
            {
                SetFeedback(profile.displayName + " is rolling with you as your Wingman!", ColCyan);
            }
            else
            {
                SetFeedback(profile.displayName + " acknowledged the call — standing by in the streets.", ColCyan);
            }
        }

        private void ActionDeclareTurfWar(StoryNpcProfile profile, FriendStanding standing)
        {
            if (profile == null || standing == null) return;
            if (TurfWarRules.ActiveWar != null)
            {
                SetFeedback(
                    "Finish the active Turf War in " + TurfWarRules.ActiveWar.districtName + " first!",
                    ColCrimson);
                return;
            }

            GameManager gm = GameManager.Instance;
            string cityId = ResolveActiveCityId(gm, profile.homeCityId);

            FriendRivalryRules.RuntimeStandings.RecordTurfClash(
                profile.id,
                -25,
                profile.displayName,
                profile.homeCityId);
            FriendRivalryRules.RuntimeStandings.SetStance(
                profile.id,
                SocialStance.AtWar,
                profile.displayName,
                profile.homeCityId);

            TurfDistrictStatus war = TurfWarRules.StartWar(
                cityId,
                profile.districtIndex,
                profile.id,
                profile.displayName);

            string districtLabel = war != null && !string.IsNullOrEmpty(war.districtName)
                ? war.districtName
                : ("District " + profile.districtIndex);
            int wager = war != null ? war.wagerCash : 650;
            int enemies = war != null ? war.totalEnemies : 4;

            HighStakesEventBannerUI.Show(
                "TURF WAR DECLARED",
                profile.displayName.ToUpperInvariant() + " · " + districtLabel.ToUpperInvariant(),
                "$" + wager + " On The Line · Defeat " + enemies + " Enforcers to Claim the Block!",
                HighStakesEventBannerUI.AccentCrimson);

            Close();
        }

        // ------------------------------------------------------------------ Reflection Helper

        private static bool InvokeSummonWingman(string characterId)
        {
            if (!_wingmanMethodSearched)
            {
                _wingmanMethodSearched = true;
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    Type t = assemblies[i].GetType("Underlord.Gameplay.AllyWingmanFollower", false);
                    if (t != null)
                    {
                        _summonWingmanMethod = t.GetMethod(
                            "SummonWingman",
                            BindingFlags.Public | BindingFlags.Static,
                            null,
                            new[] { typeof(string) },
                            null);
                        if (_summonWingmanMethod != null) break;
                    }
                }
            }

            if (_summonWingmanMethod == null) return false;
            try
            {
                _summonWingmanMethod.Invoke(null, new object[] { characterId });
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[StoryCharacterInteractionUI] SummonWingman invocation failed: " + ex.Message);
                return false;
            }
        }

        // ------------------------------------------------------------------ Cash & City Helpers

        private static int GetTotalPlayerCash(GameManager gm)
        {
            if (gm == null || gm.State == null || gm.State.player == null) return 0;
            return Mathf.Max(0, gm.State.player.dirtyCash) + Mathf.Max(0, gm.State.player.cleanCash);
        }

        private static int GetPlayerRespect(GameManager gm)
        {
            if (gm == null || gm.State == null || gm.State.player == null) return 0;
            return gm.State.player.respect;
        }

        private static void SpendPlayerCash(GameManager gm, int amount)
        {
            if (gm == null || gm.State == null || gm.State.player == null || amount <= 0) return;
            int dirtyAvail = Mathf.Max(0, gm.State.player.dirtyCash);
            int fromDirty = Mathf.Min(dirtyAvail, amount);
            if (fromDirty > 0) gm.AddDirtyCash(-fromDirty);
            int remainder = amount - fromDirty;
            if (remainder > 0) gm.AddCleanCash(-remainder);
        }

        private static string ResolveActiveCityId(GameManager gm, string fallbackCityId)
        {
            if (gm != null && gm.State != null && gm.State.player != null &&
                !string.IsNullOrEmpty(gm.State.player.currentCityId))
            {
                return gm.State.player.currentCityId;
            }
            return string.IsNullOrEmpty(fallbackCityId) ? "ashford" : fallbackCityId;
        }

        private void SetFeedback(string message, Color color)
        {
            _feedback = message ?? "";
            _feedbackColor = color;
        }

        // ------------------------------------------------------------------ IMGUI Rendering

        private void OnGUI()
        {
            if (!_isOpen || _activeProfile == null) return;

            EnsureResources();

            StoryNpcProfile profile = _activeProfile;
            FriendStanding standing = FriendRivalryRules.RuntimeStandings.GetOrCreate(
                profile.id,
                profile.displayName,
                profile.homeCityId);

            GameManager gm = GameManager.Instance;
            int dirtyCash = gm != null && gm.State != null && gm.State.player != null ? gm.State.player.dirtyCash : 0;
            int cleanCash = gm != null && gm.State != null && gm.State.player != null ? gm.State.player.cleanCash : 0;
            int respect = GetPlayerRespect(gm);

            Color factionCol = ParseHexOrDefault(profile.factionColorHex, ColGold);
            Color accentCol = ParseHexOrDefault(profile.accentColorHex, ColGold);
            Color stanceCol = ColorForStance(standing.stance);

            // Fullscreen dim
            DrawSolid(new Rect(0f, 0f, Screen.width, Screen.height), ColBackdrop);

            // Card dimensions: 78% screen, max 1120x720
            float cardW = Mathf.Min(1120f, Screen.width * 0.78f);
            float cardH = Mathf.Min(720f, Screen.height * 0.86f);
            cardW = Mathf.Max(640f, Mathf.Min(cardW, Screen.width - 24f));
            cardH = Mathf.Max(520f, Mathf.Min(cardH, Screen.height - 24f));

            Rect card = new Rect(
                Mathf.Round((Screen.width - cardW) * 0.5f),
                Mathf.Round((Screen.height - cardH) * 0.5f),
                Mathf.Round(cardW),
                Mathf.Round(cardH));

            // Card shell + double dark-gold border
            DrawSolid(new Rect(card.x - 4f, card.y - 4f, card.width + 8f, card.height + 8f), new Color(0f, 0f, 0f, 0.55f));
            DrawSolid(card, ColCardBg);
            DrawBorder(card, 2f, ColGold);
            DrawBorder(new Rect(card.x + 5f, card.y + 5f, card.width - 10f, card.height - 10f), 1f, ColGoldDim);

            // Top faction accent bar
            DrawSolid(new Rect(card.x + 2f, card.y + 2f, card.width - 4f, 5f), factionCol);

            float pad = 26f;
            float innerX = card.x + pad;
            float innerW = card.width - pad * 2f;
            float y = card.y + 20f;

            // ---------------- Header Row ----------------
            Rect closeRect = new Rect(card.xMax - pad - 118f, y, 118f, 34f);
            if (DrawCloseButton(closeRect, "CLOSE [ESC]"))
            {
                Close();
                return;
            }

            // Portrait monogram crest
            Rect crestRect = new Rect(innerX, y, 76f, 76f);
            DrawSolid(crestRect, new Color(factionCol.r * 0.25f, factionCol.g * 0.25f, factionCol.b * 0.25f, 1f));
            DrawBorder(crestRect, 2f, accentCol);
            DrawSolid(new Rect(crestRect.x + 4f, crestRect.yMax - 8f, crestRect.width - 8f, 4f), factionCol);
            _monogramStyle.normal.textColor = accentCol;
            GUI.Label(crestRect, BuildInitials(profile.displayName), _monogramStyle);

            float headerTextX = crestRect.xMax + 18f;
            float headerTextW = closeRect.x - headerTextX - 14f;

            _kickerStyle.normal.textColor = ColGold;
            GUI.Label(
                new Rect(headerTextX, y, headerTextW, 18f),
                "SYNDICATE DOSSIER  ·  " + FormatCityName(profile.homeCityId).ToUpperInvariant() + "  ·  DISTRICT " + profile.districtIndex,
                _kickerStyle);

            GUI.Label(new Rect(headerTextX, y + 18f, headerTextW, 34f), profile.displayName, _nameStyle);

            _roleStyle.normal.textColor = ColTextMuted;
            GUI.Label(
                new Rect(headerTextX, y + 52f, headerTextW, 22f),
                profile.roleTitle + "   ·   Style: " + (profile.archetype ?? "Street"),
                _roleStyle);

            // Stance Badge (right of header, below Close)
            Rect stanceRect = new Rect(card.xMax - pad - 150f, y + 42f, 150f, 30f);
            DrawSolid(stanceRect, new Color(stanceCol.r * 0.22f, stanceCol.g * 0.22f, stanceCol.b * 0.22f, 0.95f));
            DrawBorder(stanceRect, 2f, stanceCol);
            _badgeStyle.normal.textColor = stanceCol;
            GUI.Label(stanceRect, FormatStanceLabel(standing.stance), _badgeStyle);

            y = crestRect.yMax + 14f;

            // ---------------- Divider + Player & Standing Strip ----------------
            DrawSolid(new Rect(innerX, y, innerW, 1f), ColGoldDim);
            y += 10f;

            Rect stripRect = new Rect(innerX, y, innerW, 44f);
            DrawSolid(stripRect, ColPanelBg);
            DrawBorder(stripRect, 1f, new Color(ColGoldDim.r, ColGoldDim.g, ColGoldDim.b, 0.45f));

            float colW = innerW / 5f;
            DrawStatCell(new Rect(innerX + colW * 0f, y, colW, 44f), "DIRTY CASH", "$" + dirtyCash, ColEmerald);
            DrawStatCell(new Rect(innerX + colW * 1f, y, colW, 44f), "CLEAN CASH", "$" + cleanCash, ColCyan);
            DrawStatCell(new Rect(innerX + colW * 2f, y, colW, 44f), "RESPECT", respect.ToString(), ColGold);
            DrawStatCell(new Rect(innerX + colW * 3f, y, colW, 44f), "CO-OP DEALS", standing.dealsTogether.ToString(), ColTextMain);
            DrawStatCell(new Rect(innerX + colW * 4f, y, colW, 44f), "TURF CLASHES", standing.turfClashes.ToString(), standing.turfClashes > 0 ? ColCrimson : ColTextMuted);

            y = stripRect.yMax + 12f;

            // ---------------- Trust Meter (0-100) ----------------
            Rect trustHeaderRect = new Rect(innerX, y, innerW, 20f);
            _sectionStyle.normal.textColor = ColGold;
            GUI.Label(trustHeaderRect, "TRUST METER", _sectionStyle);

            _statValueStyle.alignment = TextAnchor.MiddleRight;
            _statValueStyle.normal.textColor = stanceCol;
            GUI.Label(trustHeaderRect, standing.trust + " / 100  (" + FormatStanceLabel(standing.stance) + ")", _statValueStyle);
            _statValueStyle.alignment = TextAnchor.MiddleLeft;
            y += 22f;

            Rect barBg = new Rect(innerX, y, innerW, 18f);
            DrawSolid(barBg, new Color(0.04f, 0.04f, 0.05f, 1f));
            DrawBorder(barBg, 1f, ColGoldDim);

            float fill01 = Mathf.Clamp01(standing.trust / 100f);
            if (fill01 > 0.001f)
            {
                Rect barFill = new Rect(barBg.x + 2f, barBg.y + 2f, (barBg.width - 4f) * fill01, barBg.height - 4f);
                DrawSolid(barFill, stanceCol);
            }

            // Threshold markers (10 AtWar, 25 Rival, 65 Allied)
            DrawThresholdTick(barBg, 0.10f, ColCrimson);
            DrawThresholdTick(barBg, 0.25f, ColAmber);
            DrawThresholdTick(barBg, 0.65f, ColEmerald);

            y = barBg.yMax + 14f;

            // ---------------- Voiced Story Quote Box ----------------
            Rect quoteBox = new Rect(innerX, y, innerW, 82f);
            DrawSolid(quoteBox, ColPanelBg);
            DrawBorder(quoteBox, 1f, new Color(accentCol.r, accentCol.g, accentCol.b, 0.45f));
            DrawSolid(new Rect(quoteBox.x, quoteBox.y, 4f, quoteBox.height), stanceCol);

            string quote = SelectQuoteForStance(profile, standing.stance);
            GUI.Label(
                new Rect(quoteBox.x + 16f, quoteBox.y + 8f, quoteBox.width - 28f, 48f),
                "\"" + quote + "\"",
                _quoteStyle);
            GUI.Label(
                new Rect(quoteBox.x + 16f, quoteBox.yMax - 24f, quoteBox.width - 28f, 20f),
                "— " + profile.displayName + ", " + profile.roleTitle,
                _quoteAttrStyle);

            y = quoteBox.yMax + 16f;

            // ---------------- 5 Interactive Actions ----------------
            _sectionStyle.normal.textColor = ColGold;
            GUI.Label(new Rect(innerX, y, innerW, 20f), "SYNDICATE ACTIONS", _sectionStyle);
            y += 24f;

            float gap = 12f;
            float halfW = (innerW - gap) * 0.5f;
            float btnH = 66f;

            bool isAllied = standing.stance == SocialStance.Allied;
            bool highTrustWaiver = standing.trust >= FriendRivalryRules.AlliedThreshold;
            int totalCash = dirtyCash + cleanCash;

            // Row 1: Action 1 (Offer Alliance) + Action 2 (Split Co-Op Deal)
            string allianceTitle = isAllied
                ? "1. CO-OP ALLIANCE ACTIVE"
                : (highTrustWaiver ? "1. OFFER CO-OP ALLIANCE (TRUST PACT)" : "1. OFFER CO-OP ALLIANCE ($" + AllianceBuyInCash + ")");
            string allianceSub = isAllied
                ? "Already Allied — Co-Op Deals & Wingman unlocked"
                : "Evaluate pact via Trust & Respect -> Unlocks Wingman & Deal Splits";

            if (DrawActionButton(
                    new Rect(innerX, y, halfW, btnH),
                    allianceTitle,
                    allianceSub,
                    ColGold,
                    !isAllied))
            {
                ActionOfferAlliance(profile, standing);
            }

            float cdRem = (_lastDealTime + CoopDealCooldownSeconds) - Time.unscaledTime;
            bool dealReady = isAllied && cdRem <= 0.05f;
            string dealTitle = "2. SPLIT A CO-OP DEAL (+$120–$260)";
            string dealSub = !isAllied
                ? "Requires ALLIED stance — forge an alliance first"
                : (cdRem > 0.05f
                    ? "Cooling down (" + Mathf.CeilToInt(cdRem) + "s)..."
                    : "Share street run profit (" + FormatSplitPreview(standing.trust) + ") + Trust & XP");

            if (DrawActionButton(
                    new Rect(innerX + halfW + gap, y, halfW, btnH),
                    dealTitle,
                    dealSub,
                    ColEmerald,
                    dealReady))
            {
                ActionSplitCoopDeal(profile, standing);
            }

            y += btnH + gap;

            // Row 2: Action 3 (Gift Product / Bribe) + Action 4 (Call Wingman)
            bool canGift = totalCash >= GiftBribeCost;
            string giftTitle = "3. GIFT PRODUCT / BRIBE ($" + GiftBribeCost + ")";
            string giftSub = canGift
                ? "Raises Trust +" + GiftTrustGain + ", lowers district tension, cools rivalries"
                : "Insufficient cash (need $" + GiftBribeCost + ")";

            if (DrawActionButton(
                    new Rect(innerX, y, halfW, btnH),
                    giftTitle,
                    giftSub,
                    ColAmber,
                    canGift))
            {
                ActionGiftBribe(profile, standing);
            }

            string wingmanTitle = _wingmanSummonedThisVisit
                ? "4. WINGMAN CALLED (ROLLING WITH YOU)"
                : "4. CALL AS WINGMAN FOLLOWER";
            string wingmanSub = isAllied
                ? "Summons " + profile.displayName + " to follow & back you up in street fights"
                : "Requires ALLIED stance to summon as your street Wingman";

            if (DrawActionButton(
                    new Rect(innerX + halfW + gap, y, halfW, btnH),
                    wingmanTitle,
                    wingmanSub,
                    ColCyan,
                    isAllied))
            {
                ActionCallWingman(profile, standing);
            }

            y += btnH + gap;

            // Row 3: Action 5 (DECLARE HIGH-STAKES TURF WAR! — full width dramatic button)
            bool warActive = TurfWarRules.ActiveWar != null;
            string cityId = ResolveActiveCityId(gm, profile.homeCityId);
            TurfDistrictStatus targetDistrict = TurfWarRules.FindDistrict(cityId, profile.districtIndex);
            string districtName = targetDistrict != null && !string.IsNullOrEmpty(targetDistrict.districtName)
                ? targetDistrict.districtName
                : ("District " + profile.districtIndex);
            int previewTension = targetDistrict != null ? Mathf.Max(35, targetDistrict.tension) : 45;
            var previewStakes = TurfWarRules.ComputeStakes(profile.districtIndex, TurfWarRules.TierForTension(previewTension));

            string warTitle = warActive
                ? "5. TURF WAR ALREADY ACTIVE IN STREETS"
                : "5. DECLARE HIGH-STAKES TURF WAR!  (" + districtName.ToUpperInvariant() + ")";
            string warSub = warActive
                ? "Finish the active turf battle in " + TurfWarRules.ActiveWar.districtName + " before starting another"
                : "Sets AT WAR · $" + previewStakes.wagerCash + " Wager · " + previewStakes.enemyCount + " Enforcers · Closes immediately for street combat!";

            if (DrawActionButton(
                    new Rect(innerX, y, innerW, btnH),
                    warTitle,
                    warSub,
                    ColCrimson,
                    !warActive,
                    true))
            {
                ActionDeclareTurfWar(profile, standing);
                return;
            }

            y += btnH + 12f;

            // ---------------- Feedback Banner & Footer ----------------
            if (!string.IsNullOrEmpty(_feedback))
            {
                Rect fbRect = new Rect(innerX, y, innerW, 34f);
                DrawSolid(fbRect, new Color(_feedbackColor.r * 0.16f, _feedbackColor.g * 0.16f, _feedbackColor.b * 0.16f, 0.95f));
                DrawBorder(fbRect, 1f, _feedbackColor);
                _feedbackStyle.normal.textColor = _feedbackColor;
                GUI.Label(new Rect(fbRect.x + 12f, fbRect.y, fbRect.width - 24f, fbRect.height), _feedback, _feedbackStyle);
            }

            Rect footerRect = new Rect(innerX, card.yMax - 28f, innerW, 20f);
            GUI.Label(
                footerRect,
                "Press [ESC] or Close to return to the streets  ·  Open [J] anytime for the full 20-Character Corkboard",
                _footerStyle);
        }

        // ------------------------------------------------------------------ IMGUI Helpers

        private void DrawStatCell(Rect rect, string label, string value, Color valueColor)
        {
            _statLabelStyle.normal.textColor = ColTextMuted;
            GUI.Label(new Rect(rect.x + 10f, rect.y + 4f, rect.width - 16f, 16f), label, _statLabelStyle);
            _statValueStyle.normal.textColor = valueColor;
            GUI.Label(new Rect(rect.x + 10f, rect.y + 20f, rect.width - 16f, 20f), value, _statValueStyle);
        }

        private void DrawThresholdTick(Rect barBg, float normalized, Color color)
        {
            float tx = barBg.x + barBg.width * normalized;
            DrawSolid(new Rect(tx - 1f, barBg.y - 2f, 2f, barBg.height + 4f), color);
        }

        private bool DrawActionButton(
            Rect rect,
            string title,
            string subtitle,
            Color accent,
            bool enabled,
            bool danger = false)
        {
            bool hovered = enabled && rect.Contains(Event.current.mousePosition);

            // Outer hover glow border
            if (hovered)
            {
                DrawBorder(
                    new Rect(rect.x - 3f, rect.y - 3f, rect.width + 6f, rect.height + 6f),
                    2f,
                    new Color(accent.r, accent.g, accent.b, 0.45f));
            }

            Color bg;
            if (!enabled)
            {
                bg = new Color(0.085f, 0.080f, 0.075f, 0.72f);
            }
            else if (hovered)
            {
                bg = danger
                    ? new Color(0.28f, 0.07f, 0.09f, 0.98f)
                    : new Color(0.16f, 0.14f, 0.11f, 0.98f);
            }
            else
            {
                bg = danger
                    ? new Color(0.18f, 0.05f, 0.065f, 0.95f)
                    : new Color(0.115f, 0.102f, 0.086f, 0.96f);
            }

            DrawSolid(rect, bg);

            Color borderCol = !enabled
                ? new Color(0.32f, 0.30f, 0.27f, 0.55f)
                : (hovered ? accent : new Color(accent.r, accent.g, accent.b, 0.62f));
            DrawBorder(rect, hovered ? 2.5f : 1.5f, borderCol);

            // Left accent bar
            DrawSolid(
                new Rect(rect.x + 2f, rect.y + 2f, 5f, rect.height - 4f),
                enabled ? accent : new Color(0.35f, 0.33f, 0.30f, 0.6f));

            _btnTitleStyle.normal.textColor = enabled
                ? (hovered ? Color.white : (danger ? new Color(1f, 0.85f, 0.85f, 1f) : ColTextMain))
                : new Color(0.55f, 0.52f, 0.48f, 0.85f);
            _btnSubStyle.normal.textColor = enabled
                ? (hovered ? new Color(0.95f, 0.92f, 0.84f, 1f) : ColTextMuted)
                : new Color(0.45f, 0.43f, 0.40f, 0.8f);

            GUI.Label(new Rect(rect.x + 16f, rect.y + 9f, rect.width - 26f, 24f), title, _btnTitleStyle);
            GUI.Label(new Rect(rect.x + 16f, rect.y + 34f, rect.width - 26f, 24f), subtitle, _btnSubStyle);

            if (!enabled) return false;
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private bool DrawCloseButton(Rect rect, string label)
        {
            bool hovered = rect.Contains(Event.current.mousePosition);
            if (hovered)
            {
                DrawBorder(
                    new Rect(rect.x - 2f, rect.y - 2f, rect.width + 4f, rect.height + 4f),
                    2f,
                    new Color(ColGold.r, ColGold.g, ColGold.b, 0.45f));
            }

            DrawSolid(rect, hovered ? new Color(0.24f, 0.18f, 0.08f, 0.98f) : new Color(0.13f, 0.11f, 0.09f, 0.95f));
            DrawBorder(rect, hovered ? 2f : 1.5f, hovered ? ColGold : ColGoldDim);
            _centerBoldStyle.normal.textColor = hovered ? Color.white : ColGold;
            GUI.Label(rect, label, _centerBoldStyle);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private void DrawSolid(Rect rect, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _whiteTex);
            GUI.color = prev;
        }

        private void DrawBorder(Rect rect, float thickness, Color color)
        {
            DrawSolid(new Rect(rect.x, rect.y, rect.width, thickness), color);
            DrawSolid(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            DrawSolid(new Rect(rect.x, rect.y, thickness, rect.height), color);
            DrawSolid(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }

        private void EnsureResources()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }

            if (_nameStyle != null) return;

            _kickerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };

            _nameStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            _nameStyle.normal.textColor = ColTextMain;

            _roleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };

            _badgeStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip
            };

            _statLabelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };

            _statValueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };

            _quoteStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Italic,
                wordWrap = true,
                alignment = TextAnchor.UpperLeft,
                clipping = TextClipping.Clip
            };
            _quoteStyle.normal.textColor = ColTextMain;

            _quoteAttrStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                clipping = TextClipping.Clip
            };
            _quoteAttrStyle.normal.textColor = ColGold;

            _sectionStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };

            _btnTitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };

            _btnSubStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };

            _feedbackStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };

            _footerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip
            };
            _footerStyle.normal.textColor = ColTextMuted;

            _monogramStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip
            };

            _centerBoldStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip
            };
        }

        // ------------------------------------------------------------------ Formatting Helpers

        private static string SelectQuoteForStance(StoryNpcProfile profile, SocialStance stance)
        {
            if (profile == null) return "";
            switch (stance)
            {
                case SocialStance.Allied:
                    return !string.IsNullOrEmpty(profile.allyLine) ? profile.allyLine : profile.greetingLine;
                case SocialStance.Rival:
                    return !string.IsNullOrEmpty(profile.rivalLine) ? profile.rivalLine : profile.greetingLine;
                case SocialStance.AtWar:
                    return !string.IsNullOrEmpty(profile.warTauntLine) ? profile.warTauntLine : profile.rivalLine;
                default:
                    return profile.greetingLine ?? "";
            }
        }

        private static string FormatStanceLabel(SocialStance stance)
        {
            switch (stance)
            {
                case SocialStance.Allied: return "ALLIED";
                case SocialStance.Rival: return "RIVAL";
                case SocialStance.AtWar: return "AT WAR";
                default: return "NEUTRAL";
            }
        }

        private static Color ColorForStance(SocialStance stance)
        {
            switch (stance)
            {
                case SocialStance.Allied: return ColEmerald;
                case SocialStance.Rival: return ColAmber;
                case SocialStance.AtWar: return ColCrimson;
                default: return ColGold;
            }
        }

        private static string FormatSplitPreview(int trust)
        {
            var sample = FriendRivalryRules.ComputeCoopSplit(100, trust);
            return sample.playerShare + "/" + sample.friendShare + " split";
        }

        private static string FormatCityName(string cityId)
        {
            if (string.IsNullOrEmpty(cityId)) return "Ashford";
            string[] parts = cityId.Replace('-', '_').Split('_');
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length > 0)
                {
                    parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
                }
            }
            return string.Join(" ", parts);
        }

        private static string BuildInitials(string displayName)
        {
            if (string.IsNullOrEmpty(displayName)) return "??";
            string[] parts = displayName.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1)
            {
                return parts[0].Length >= 2
                    ? parts[0].Substring(0, 2).ToUpperInvariant()
                    : parts[0].ToUpperInvariant();
            }
            return (char.ToUpperInvariant(parts[0][0]).ToString() +
                    char.ToUpperInvariant(parts[parts.Length - 1][0]).ToString());
        }

        private static Color ParseHexOrDefault(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            string formatted = hex[0] == '#' ? hex : ("#" + hex);
            if (ColorUtility.TryParseHtmlString(formatted, out Color parsed))
            {
                return parsed;
            }
            return fallback;
        }
    }
}
