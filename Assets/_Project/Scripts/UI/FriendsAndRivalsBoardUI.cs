using System;
using System.Collections.Generic;
using System.Reflection;
using Underlord.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.UI
{
    /// <summary>
    /// [J] Friends, Rivals &amp; Turf Syndicate Corkboard UI.
    /// Full-size IMGUI corkboard (84% screen, max 1320x820) showing all 20 story characters
    /// (excluding the player's own character) with stance tabs, trust bars, quick diplomacy /
    /// wingman / turf-war actions, and a right-hand summary strip for the current city's 5 districts.
    ///
    /// Implements IScreen at UILayer.LiveOverlay so UIScreenStack automatically frees the cursor
    /// and blocks world input while keeping the live city world running. Auto-bootstraps on City_* scenes.
    /// </summary>
    public sealed class FriendsAndRivalsBoardUI : MonoBehaviour, IScreen
    {
        public const string ScreenIdValue = "friends_rivals_board";

        private enum FilterTab
        {
            All = 0,
            Allies = 1,
            Rivals = 2,
            AtWar = 3
        }

        public static FriendsAndRivalsBoardUI Instance { get; private set; }

        // IScreen
        public string ScreenId { get { return ScreenIdValue; } }
        public UILayer Layer { get { return UILayer.LiveOverlay; } }
        public bool IsOpen { get { return _isOpen; } }
        public bool BlocksWorldInput { get { return true; } }
        public bool PausesTime { get { return false; } }
        public UIInputMap InputMap { get { return UIInputMap.UI_Live; } }
        public int SortOrder { get { return 20; } }

        private const int GiftCost = 100;
        private const int AllyPactOfferCash = 250;

        private bool _isOpen;
        private int _openedFrame = -1;
        private FilterTab _activeTab = FilterTab.All;
        private Vector2 _rosterScroll = Vector2.zero;
        private Vector2 _districtScroll = Vector2.zero;
        private string _activeWingmanId = "";
        private string _feedback = "";
        private Color _feedbackColor = new Color(0.45f, 0.96f, 0.62f, 1f);
        private float _feedbackUntilTime = 0f;

        private Texture2D _whiteTex;
        private GUIStyle _titleStyle;
        private GUIStyle _subtitleStyle;
        private GUIStyle _sectionStyle;
        private GUIStyle _cardNameStyle;
        private GUIStyle _cardSubStyle;
        private GUIStyle _quoteStyle;
        private GUIStyle _pillStyle;
        private GUIStyle _tabStyle;
        private GUIStyle _btnStyle;
        private GUIStyle _smallBtnStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _rightSmallStyle;

        // Reusable filtered buffer to avoid per-frame allocations
        private readonly List<StoryNpcProfile> _filtered = new List<StoryNpcProfile>(20);

        // Palette
        private static readonly Color ScrimColor = new Color(0.02f, 0.02f, 0.03f, 0.78f);
        private static readonly Color BoardBg = new Color(0.08f, 0.07f, 0.06f, 0.97f);
        private static readonly Color BoardRim = new Color(0.92f, 0.72f, 0.30f, 0.92f);
        private static readonly Color PanelBg = new Color(0.11f, 0.10f, 0.09f, 0.94f);
        private static readonly Color CardBg = new Color(0.14f, 0.13f, 0.11f, 0.96f);
        private static readonly Color CardHoverBg = new Color(0.19f, 0.17f, 0.14f, 0.98f);
        private static readonly Color GoldAccent = new Color(1.00f, 0.84f, 0.42f, 1.00f);
        private static readonly Color CreamText = new Color(0.95f, 0.93f, 0.88f, 1.00f);
        private static readonly Color MutedText = new Color(0.72f, 0.71f, 0.68f, 1.00f);
        private static readonly Color AlliedColor = new Color(0.24f, 0.82f, 0.56f, 1.00f);
        private static readonly Color NeutralColor = new Color(0.84f, 0.72f, 0.36f, 1.00f);
        private static readonly Color RivalColor = new Color(0.96f, 0.52f, 0.24f, 1.00f);
        private static readonly Color AtWarColor = new Color(0.95f, 0.26f, 0.28f, 1.00f);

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
            GameObject go = new GameObject("FriendsAndRivalsBoardUI");
            go.AddComponent<FriendsAndRivalsBoardUI>();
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
            _activeWingmanId = "";
            Close();
        }

        public bool Open()
        {
            if (_isOpen) return true;
            if (UIScreenRules.FrontMenuActive || Underlord.Gameplay.MinigameDirector.IsActive) return false;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return false;

            EnsureRosterSeeded(gm);
            _isOpen = true;
            _openedFrame = Time.frameCount;
            UIScreenStack.Sync(this);
            return true;
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            UIScreenStack.Sync(this);
        }

        public void Toggle()
        {
            if (_isOpen) Close();
            else Open();
        }

        private void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (_isOpen)
            {
                if (Time.frameCount == _openedFrame) return;
                if (!UIScreenStack.IsTop(this)) return;
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.J))
                {
                    Close();
                }
                return;
            }

            if (Input.GetKeyDown(KeyCode.J))
            {
                if (UIScreenStack.ClosedThisFrame) return;
                if (UIScreenRules.FrontMenuActive || Underlord.Gameplay.MinigameDirector.IsActive) return;
                if (UIScreenStack.WorldInputBlocked || UIScreenStack.CurrentLayer != UILayer.WorldHud) return;
                Open();
            }
#endif
        }

        // ------------------------------------------------------------------ Actions

        private static void EnsureRosterSeeded(GameManager gm)
        {
            string playerId = gm != null && gm.State != null && gm.State.player != null
                ? (gm.State.player.characterId ?? "")
                : "";
            IReadOnlyList<StoryNpcProfile> roster = StoryCharacterRegistry.All;
            for (int i = 0; i < roster.Count; i++)
            {
                StoryNpcProfile npc = roster[i];
                if (npc == null || string.IsNullOrEmpty(npc.id)) continue;
                if (!string.IsNullOrEmpty(playerId) &&
                    string.Equals(npc.id, playerId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                FriendRivalryRules.RuntimeStandings.GetOrCreate(
                    npc.id,
                    npc.displayName,
                    npc.homeCityId,
                    FriendRivalryRules.DefaultTrust);
            }
        }

        private void HandleAllyPact(GameManager gm, StoryNpcProfile npc, FriendStanding standing)
        {
            if (gm == null || gm.State == null || gm.State.player == null || npc == null || standing == null) return;
            PlayerProgress p = gm.State.player;

            int offerCash = standing.stance == SocialStance.AtWar ? 1000 : AllyPactOfferCash;
            if (p.dirtyCash + p.cleanCash < offerCash)
            {
                SetFeedback("Need $" + offerCash + " (dirty or clean) to propose an Ally Pact with " + npc.displayName + ".", false);
                return;
            }

            var eval = FriendRivalryRules.EvaluateAllianceOffer(standing.trust, p.respect, offerCash);
            TrySpendDirtyOrClean(gm, offerCash);

            if (eval.accepted)
            {
                FriendRivalryRules.RuntimeStandings.AdjustTrust(npc.id, eval.trustDelta, npc.displayName, npc.homeCityId);
                FriendRivalryRules.RuntimeStandings.SetStance(npc.id, SocialStance.Allied, npc.displayName, npc.homeCityId);
                TryShowEventBanner(
                    "SYNDICATE ALLIANCE",
                    "ALLIANCE FORGED",
                    npc.displayName + " joined your co-op network · Call Wingman unlocked!",
                    AlliedColor);
                SetFeedback("ALLIED with " + npc.displayName + " (-$" + offerCash + "): " + eval.reason, true);
            }
            else
            {
                FriendRivalryRules.RuntimeStandings.AdjustTrust(npc.id, eval.trustDelta, npc.displayName, npc.homeCityId);
                SetFeedback(npc.displayName + " (-$" + offerCash + ", Trust " + (eval.trustDelta >= 0 ? "+" : "") + eval.trustDelta + "): " + eval.reason, false);
            }
        }

        private void HandleGiftCash(GameManager gm, StoryNpcProfile npc)
        {
            if (gm == null || npc == null) return;
            if (!TrySpendDirtyOrClean(gm, GiftCost))
            {
                SetFeedback("Need $" + GiftCost + " (dirty or clean) to send a street gift to " + npc.displayName + ".", false);
                return;
            }

            FriendStanding updated = FriendRivalryRules.RuntimeStandings.AdjustTrust(
                npc.id,
                12,
                npc.displayName,
                npc.homeCityId);
            int newTrust = updated != null ? updated.trust : 50;
            SocialStance newStance = updated != null ? updated.stance : SocialStance.Neutral;
            SetFeedback("Gifted $" + GiftCost + " to " + npc.displayName + " · Trust +12 (now " + newTrust + "/100 · " + StanceLabel(newStance) + ")", true);
        }

        private void HandleDeclareTurfWar(GameManager gm, StoryNpcProfile npc, string currentCityId)
        {
            if (gm == null || npc == null) return;
            FriendRivalryRules.RuntimeStandings.RecordTurfClash(npc.id, -25, npc.displayName, npc.homeCityId);
            FriendRivalryRules.RuntimeStandings.SetStance(npc.id, SocialStance.AtWar, npc.displayName, npc.homeCityId);

            int targetDistrict = PickRivalDistrictIndex(currentCityId, npc.districtIndex);
            TurfDistrictStatus war = TurfWarRules.StartWar(currentCityId, targetDistrict, npc.id, npc.displayName);
            if (war != null)
            {
                TryShowEventBanner(
                    "HIGH-STAKES CONFLICT",
                    "TURF WAR DECLARED!",
                    npc.displayName + " vs YOU in " + war.districtName + " · $" + war.wagerCash + " at stake!",
                    AtWarColor);
                SetFeedback("TURF WAR launched against " + npc.displayName + " in " + war.districtName + " ($" + war.wagerCash + " wager)!", true);
                Close();
            }
            else
            {
                SetFeedback("Declared blood feud with " + npc.displayName + " — stance set to AT WAR.", false);
            }
        }

        private void HandleCallWingman(StoryNpcProfile npc)
        {
            if (npc == null) return;
            bool summoned = TryInvokeWingmanSummon(npc.id);
            if (summoned)
            {
                _activeWingmanId = npc.id;
                SetFeedback("Wingman summoned: " + npc.displayName + " is rolling with you on the streets!", true);
            }
            else
            {
                _activeWingmanId = npc.id;
                SetFeedback(npc.displayName + " is on standby as your Allied Wingman!", true);
            }
        }

        private void HandleTriggerDistrictRaid(GameManager gm, string currentCityId, TurfDistrictStatus district)
        {
            if (gm == null || district == null) return;
            if (string.Equals(district.ownerId, TurfWarRules.PlayerOwnerId, StringComparison.OrdinalIgnoreCase))
            {
                SetFeedback(district.districtName + " is already under your Syndicate's control.", true);
                return;
            }

            string rivalId = string.IsNullOrEmpty(district.ownerId) ? "rival_crew" : district.ownerId;
            string rivalName = string.IsNullOrEmpty(district.ownerName) ? "Rival Crew" : district.ownerName;

            // If a story character matches this district, escalate their rivalry too
            StoryNpcProfile rivalNpc = StoryCharacterRegistry.Find(rivalId);
            if (rivalNpc != null)
            {
                FriendRivalryRules.RuntimeStandings.RecordTurfClash(rivalNpc.id, -18, rivalNpc.displayName, rivalNpc.homeCityId);
            }

            TurfDistrictStatus war = TurfWarRules.StartWar(currentCityId, district.districtIndex, rivalId, rivalName);
            if (war != null)
            {
                TryShowEventBanner(
                    "HIGH-STAKES TURF RAID",
                    war.districtName.ToUpperInvariant() + " UNDER SIEGE",
                    war.totalEnemies + " Enforcers · $" + war.wagerCash + " Wager · Claim the district!",
                    AtWarColor);
                SetFeedback("Turf Raid started in " + war.districtName + " ($" + war.wagerCash + " wager, " + war.totalEnemies + " enforcers)!", true);
                Close();
            }
        }

        private static int PickRivalDistrictIndex(string cityId, int preferredDistrict)
        {
            List<TurfDistrictStatus> districts = TurfWarRules.GetOrSeedDistricts(cityId);
            int clamped = Mathf.Clamp(preferredDistrict, 1, TurfWarRules.DistrictCount);
            for (int i = 0; i < districts.Count; i++)
            {
                if (districts[i].districtIndex == clamped &&
                    !string.Equals(districts[i].ownerId, TurfWarRules.PlayerOwnerId, StringComparison.OrdinalIgnoreCase))
                {
                    return clamped;
                }
            }
            for (int i = 0; i < districts.Count; i++)
            {
                if (!string.Equals(districts[i].ownerId, TurfWarRules.PlayerOwnerId, StringComparison.OrdinalIgnoreCase))
                {
                    return districts[i].districtIndex;
                }
            }
            return clamped;
        }

        private static bool TrySpendDirtyOrClean(GameManager gm, int cost)
        {
            if (gm == null || gm.State == null || gm.State.player == null) return false;
            if (cost <= 0) return true;
            PlayerProgress p = gm.State.player;
            if (p.dirtyCash + p.cleanCash < cost) return false;
            int fromDirty = Mathf.Min(p.dirtyCash, cost);
            int fromClean = cost - fromDirty;
            if (fromDirty > 0) gm.AddDirtyCash(-fromDirty);
            if (fromClean > 0) gm.AddCleanCash(-fromClean);
            return true;
        }

        private static bool TryInvokeWingmanSummon(string characterId)
        {
            try
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    Type t = assemblies[i].GetType("Underlord.Gameplay.AllyWingmanFollower");
                    if (t == null) continue;
                    MethodInfo mi = t.GetMethod("SummonWingman", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
                    if (mi != null)
                    {
                        mi.Invoke(null, new object[] { characterId });
                        return true;
                    }
                }
            }
            catch (Exception)
            {
                // Graceful fallback if wingman component is not loaded yet
            }
            return false;
        }

        private static void TryShowEventBanner(string kicker, string headline, string subline, Color accent)
        {
            try
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    Type t = assemblies[i].GetType("Underlord.UI.HighStakesEventBannerUI");
                    if (t == null) continue;
                    MethodInfo mi = t.GetMethod(
                        "Show",
                        BindingFlags.Public | BindingFlags.Static,
                        null,
                        new[] { typeof(string), typeof(string), typeof(string), typeof(Color) },
                        null);
                    if (mi != null)
                    {
                        mi.Invoke(null, new object[] { kicker, headline, subline, accent });
                        return;
                    }
                }
            }
            catch (Exception)
            {
                // Optional banner hook
            }
        }

        private void SetFeedback(string msg, bool ok)
        {
            _feedback = msg ?? "";
            _feedbackColor = ok ? new Color(0.45f, 0.96f, 0.60f, 1f) : new Color(1.00f, 0.48f, 0.40f, 1f);
            _feedbackUntilTime = Time.unscaledTime + 7f;
        }

        // ------------------------------------------------------------------ IMGUI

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
                _titleStyle.normal.textColor = GoldAccent;
            }
            if (_subtitleStyle == null)
            {
                _subtitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 12 };
                _subtitleStyle.normal.textColor = MutedText;
            }
            if (_sectionStyle == null)
            {
                _sectionStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
                _sectionStyle.normal.textColor = GoldAccent;
            }
            if (_cardNameStyle == null)
            {
                _cardNameStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
                _cardNameStyle.normal.textColor = CreamText;
            }
            if (_cardSubStyle == null)
            {
                _cardSubStyle = new GUIStyle(GUI.skin.label) { fontSize = 11 };
                _cardSubStyle.normal.textColor = MutedText;
            }
            if (_quoteStyle == null)
            {
                _quoteStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Italic, wordWrap = true };
                _quoteStyle.normal.textColor = new Color(0.84f, 0.80f, 0.72f, 0.92f);
            }
            if (_pillStyle == null)
            {
                _pillStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 10,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _pillStyle.normal.textColor = Color.white;
            }
            if (_tabStyle == null)
            {
                _tabStyle = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _tabStyle.normal.textColor = CreamText;
            }
            if (_btnStyle == null)
            {
                _btnStyle = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _btnStyle.normal.textColor = Color.white;
            }
            if (_smallBtnStyle == null)
            {
                _smallBtnStyle = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 11,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _smallBtnStyle.normal.textColor = Color.white;
            }
            if (_bodyStyle == null)
            {
                _bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
                _bodyStyle.normal.textColor = CreamText;
            }
            if (_smallStyle == null)
            {
                _smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
                _smallStyle.normal.textColor = MutedText;
            }
            if (_rightSmallStyle == null)
            {
                _rightSmallStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    alignment = TextAnchor.MiddleRight
                };
                _rightSmallStyle.normal.textColor = CreamText;
            }
        }

        private void DrawRect(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, _whiteTex);
            GUI.color = Color.white;
        }

        private void DrawBorder(Rect r, Color c, float thickness = 1f)
        {
            DrawRect(new Rect(r.x, r.y, r.width, thickness), c);
            DrawRect(new Rect(r.x, r.yMax - thickness, r.width, thickness), c);
            DrawRect(new Rect(r.x, r.y, thickness, r.height), c);
            DrawRect(new Rect(r.xMax - thickness, r.y, thickness, r.height), c);
        }

        private bool IsHovered(Rect r)
        {
            return Event.current != null && r.Contains(Event.current.mousePosition);
        }

        private void DrawHoverFrame(Rect r, bool hovered, Color? glowColor = null)
        {
            if (!hovered) return;
            Color rim = glowColor ?? new Color(1.00f, 0.90f, 0.48f, 0.98f);
            DrawRect(r, new Color(rim.r, rim.g, rim.b, 0.14f));
            DrawBorder(r, rim, 2f);
        }

        private void OnGUI()
        {
            if (!_isOpen) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null) return;
            EnsureStyles();
            EnsureRosterSeeded(gm);

            // Dim scrim
            DrawRect(new Rect(0f, 0f, Screen.width, Screen.height), ScrimColor);

            // Large 84% screen IMGUI board (max 1320x820)
            float pw = Mathf.Min(Mathf.Clamp(Screen.width * 0.84f, 940f, 1320f), Screen.width - 24f);
            float ph = Mathf.Min(Mathf.Clamp(Screen.height * 0.84f, 600f, 820f), Screen.height - 24f);
            float px = (Screen.width - pw) * 0.5f;
            float py = (Screen.height - ph) * 0.5f;

            // Outer gold frame + board body
            DrawRect(new Rect(px - 2f, py - 2f, pw + 4f, ph + 4f), BoardRim);
            DrawRect(new Rect(px, py, pw, ph), BoardBg);

            PlayerProgress p = gm.State.player;
            string playerCharId = p.characterId ?? "";
            string currentCityId = !string.IsNullOrEmpty(p.currentCityId) ? p.currentCityId : "ashford";
            string cityLabel = FormatCityName(gm, currentCityId);

            // Header bar
            GUI.Label(new Rect(px + 20f, py + 12f, pw - 220f, 28f),
                "FRIENDS, RIVALS & TURF SYNDICATE CORKBOARD", _titleStyle);
            GUI.Label(new Rect(px + 20f, py + 39f, pw - 220f, 20f),
                "Cash: $" + p.dirtyCash + " Dirty · $" + p.cleanCash + " Clean   |   Respect: " + p.respect +
                "   |   Current City: " + cityLabel, _subtitleStyle);

            Rect closeBtn = new Rect(px + pw - 118f, py + 16f, 98f, 30f);
            bool hoverClose = IsHovered(closeBtn);
            DrawRect(closeBtn, hoverClose ? new Color(0.32f, 0.22f, 0.14f, 0.98f) : new Color(0.18f, 0.15f, 0.12f, 0.95f));
            if (GUI.Button(closeBtn, "[J / Esc] Close", _btnStyle))
            {
                Close();
                return;
            }
            DrawHoverFrame(closeBtn, hoverClose);

            // Gather roster counts & filtered list
            IReadOnlyList<StoryNpcProfile> allRoster = StoryCharacterRegistry.All;
            int totalCount = 0;
            int alliesCount = 0;
            int rivalsCount = 0;
            int atWarCount = 0;
            _filtered.Clear();

            for (int i = 0; i < allRoster.Count; i++)
            {
                StoryNpcProfile npc = allRoster[i];
                if (npc == null || string.IsNullOrEmpty(npc.id)) continue;
                if (!string.IsNullOrEmpty(playerCharId) &&
                    string.Equals(npc.id, playerCharId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                totalCount++;
                FriendStanding st = FriendRivalryRules.RuntimeStandings.GetOrCreate(
                    npc.id, npc.displayName, npc.homeCityId, FriendRivalryRules.DefaultTrust);
                SocialStance stance = st != null ? st.stance : SocialStance.Neutral;

                if (stance == SocialStance.Allied) alliesCount++;
                else if (stance == SocialStance.Rival) rivalsCount++;
                else if (stance == SocialStance.AtWar) atWarCount++;

                bool include = _activeTab == FilterTab.All
                    || (_activeTab == FilterTab.Allies && stance == SocialStance.Allied)
                    || (_activeTab == FilterTab.Rivals && stance == SocialStance.Rival)
                    || (_activeTab == FilterTab.AtWar && stance == SocialStance.AtWar);

                if (include) _filtered.Add(npc);
            }

            // Layout split: Left 66% (Story Roster), Right 34% (Current City's 5 Districts)
            float contentY = py + 68f;
            float footerH = 38f;
            float contentH = ph - (contentY - py) - footerH;
            float rightW = Mathf.Clamp(pw * 0.33f, 310f, 410f);
            float leftW = pw - rightW - 52f;
            float leftX = px + 20f;
            float rightX = leftX + leftW + 12f;

            // Tabs across the left column
            DrawFilterTabs(leftX, contentY, leftW, totalCount, alliesCount, rivalsCount, atWarCount);

            // Left roster scroll area
            float rosterY = contentY + 38f;
            float rosterH = contentH - 38f;
            DrawRosterPanel(gm, leftX, rosterY, leftW, rosterH, currentCityId);

            // Right summary strip: Current City's 5 Districts
            DrawDistrictSummaryStrip(gm, rightX, contentY, rightW, contentH, currentCityId, cityLabel);

            // Bottom status / feedback strip
            DrawFooterBar(px, py + ph - footerH, pw, footerH);
        }

        private void DrawFilterTabs(
            float x,
            float y,
            float width,
            int totalCount,
            int alliesCount,
            int rivalsCount,
            int atWarCount)
        {
            float gap = 8f;
            float tabW = (width - gap * 3f) * 0.25f;
            float tabH = 30f;

            DrawTabButton(new Rect(x, y, tabW, tabH),
                "ALL (" + totalCount + ")", FilterTab.All, GoldAccent);
            DrawTabButton(new Rect(x + (tabW + gap), y, tabW, tabH),
                "ALLIES (Co-Op) · " + alliesCount, FilterTab.Allies, AlliedColor);
            DrawTabButton(new Rect(x + (tabW + gap) * 2f, y, tabW, tabH),
                "RIVALS · " + rivalsCount, FilterTab.Rivals, RivalColor);
            DrawTabButton(new Rect(x + (tabW + gap) * 3f, y, tabW, tabH),
                "AT WAR · " + atWarCount, FilterTab.AtWar, AtWarColor);
        }

        private void DrawTabButton(Rect r, string label, FilterTab tab, Color accent)
        {
            bool active = _activeTab == tab;
            bool hover = IsHovered(r);
            Color bg = active
                ? new Color(accent.r * 0.34f, accent.g * 0.34f, accent.b * 0.34f, 0.98f)
                : (hover ? new Color(0.20f, 0.18f, 0.15f, 0.96f) : new Color(0.13f, 0.12f, 0.10f, 0.95f));
            DrawRect(r, bg);
            DrawBorder(r, active ? accent : new Color(0.35f, 0.32f, 0.26f, 0.70f), active ? 2f : 1f);

            if (GUI.Button(r, label, _tabStyle))
            {
                _activeTab = tab;
                _rosterScroll = Vector2.zero;
            }
            DrawHoverFrame(r, hover, accent);
        }

        private void DrawRosterPanel(
            GameManager gm,
            float x,
            float y,
            float w,
            float h,
            string currentCityId)
        {
            Rect frame = new Rect(x, y, w, h);
            DrawRect(frame, PanelBg);
            DrawBorder(frame, new Color(0.32f, 0.28f, 0.22f, 0.75f), 1f);

            if (_filtered.Count == 0)
            {
                GUI.Label(new Rect(x + 20f, y + 26f, w - 40f, 50f),
                    "No story characters match this filter yet.\nUse Gift $100, Ally Pact, or Declare Turf War on characters in ALL to shift their stance.",
                    _bodyStyle);
                return;
            }

            float pad = 10f;
            float colGap = 10f;
            float rowGap = 10f;
            int cols = w >= 660f ? 2 : 1;
            float viewW = w - 22f; // room for vertical scrollbar
            float cardW = (viewW - pad * 2f - colGap * (cols - 1)) / cols;
            float cardH = 148f;
            int rows = (_filtered.Count + cols - 1) / cols;
            float contentHeight = Mathf.Max(h - 4f, pad * 2f + rows * (cardH + rowGap));

            Rect viewRect = new Rect(x + 2f, y + 2f, w - 4f, h - 4f);
            Rect contentRect = new Rect(0f, 0f, viewW, contentHeight);

            _rosterScroll = GUI.BeginScrollView(viewRect, _rosterScroll, contentRect, false, true);

            for (int i = 0; i < _filtered.Count; i++)
            {
                int col = i % cols;
                int row = i / cols;
                float cx = pad + col * (cardW + colGap);
                float cy = pad + row * (cardH + rowGap);
                DrawCharacterCard(gm, new Rect(cx, cy, cardW, cardH), _filtered[i], currentCityId);
            }

            GUI.EndScrollView();
        }

        private void DrawCharacterCard(
            GameManager gm,
            Rect card,
            StoryNpcProfile npc,
            string currentCityId)
        {
            FriendStanding st = FriendRivalryRules.RuntimeStandings.GetOrCreate(
                npc.id, npc.displayName, npc.homeCityId, FriendRivalryRules.DefaultTrust);
            int trust = st != null ? st.trust : FriendRivalryRules.DefaultTrust;
            SocialStance stance = st != null ? st.stance : SocialStance.Neutral;
            Color stanceColor = StanceColor(stance);
            Color factionColor = ParseHexOrDefault(npc.factionColorHex, GoldAccent);

            bool cardHover = IsHovered(card);
            DrawRect(card, cardHover ? CardHoverBg : CardBg);
            DrawRect(new Rect(card.x, card.y, 5f, card.height), factionColor);
            DrawBorder(card, new Color(0.30f, 0.27f, 0.23f, 0.85f), 1f);

            // Top row: Name + Stance pill
            float pillW = 78f;
            float pillH = 20f;
            Rect pillRect = new Rect(card.xMax - pillW - 10f, card.y + 8f, pillW, pillH);

            GUI.Label(new Rect(card.x + 12f, card.y + 6f, card.width - pillW - 26f, 22f),
                npc.displayName, _cardNameStyle);

            DrawRect(pillRect, new Color(stanceColor.r, stanceColor.g, stanceColor.b, 0.24f));
            DrawBorder(pillRect, stanceColor, 1f);
            GUIStyle pillStyle = new GUIStyle(_pillStyle);
            pillStyle.normal.textColor = stanceColor;
            GUI.Label(pillRect, StanceLabel(stance), pillStyle);

            // Role + Home City
            string homeCity = FormatCityName(gm, npc.homeCityId);
            bool inCurrentCity = string.Equals(npc.homeCityId, currentCityId, StringComparison.OrdinalIgnoreCase);
            string locationTag = inCurrentCity ? homeCity + " (HERE · D" + npc.districtIndex + ")" : homeCity + " · D" + npc.districtIndex;
            GUI.Label(new Rect(card.x + 12f, card.y + 27f, card.width - 24f, 18f),
                npc.roleTitle + "  ·  " + locationTag, _cardSubStyle);

            // Trust bar (0-100)
            float barX = card.x + 12f;
            float barY = card.y + 50f;
            float barW = card.width - 110f;
            float barH = 12f;
            DrawRect(new Rect(barX, barY, barW, barH), new Color(0.06f, 0.06f, 0.06f, 0.95f));
            float fillW = Mathf.Clamp01(trust / 100f) * (barW - 2f);
            if (fillW > 0.5f)
            {
                DrawRect(new Rect(barX + 1f, barY + 1f, fillW, barH - 2f), stanceColor);
            }
            DrawBorder(new Rect(barX, barY, barW, barH), new Color(0.35f, 0.33f, 0.28f, 0.85f), 1f);

            GUI.Label(new Rect(barX + barW + 6f, barY - 3f, 88f, 18f),
                "Trust " + trust + "/100", _rightSmallStyle);

            // Contextual voice line
            string line = QuoteForStance(npc, stance);
            GUI.Label(new Rect(card.x + 12f, card.y + 68f, card.width - 24f, 34f),
                "\"" + line + "\"", _quoteStyle);

            // Quick Action buttons row
            float btnY = card.yMax - 34f;
            float btnH = 26f;
            float btnGap = 6f;
            float availW = card.width - 24f;
            float btnW = (availW - btnGap * 2f) / 3f;

            // Button 1: Call Wingman (when Allied) OR Ally Pact
            Rect btn1 = new Rect(card.x + 12f, btnY, btnW, btnH);
            bool hover1 = IsHovered(btn1);
            if (stance == SocialStance.Allied)
            {
                bool isActiveWingman = string.Equals(_activeWingmanId, npc.id, StringComparison.OrdinalIgnoreCase);
                DrawRect(btn1, hover1 ? new Color(0.18f, 0.54f, 0.38f, 0.98f) : new Color(0.12f, 0.40f, 0.28f, 0.95f));
                DrawBorder(btn1, AlliedColor, 1f);
                if (GUI.Button(btn1, isActiveWingman ? "Wingman Active" : "Call Wingman", _smallBtnStyle))
                {
                    HandleCallWingman(npc);
                }
                DrawHoverFrame(btn1, hover1, AlliedColor);
            }
            else
            {
                DrawRect(btn1, hover1 ? new Color(0.26f, 0.38f, 0.24f, 0.98f) : new Color(0.18f, 0.26f, 0.17f, 0.95f));
                DrawBorder(btn1, new Color(0.45f, 0.78f, 0.48f, 0.80f), 1f);
                if (GUI.Button(btn1, "Ally Pact", _smallBtnStyle))
                {
                    HandleAllyPact(gm, npc, st);
                }
                DrawHoverFrame(btn1, hover1, AlliedColor);
            }

            // Button 2: Gift $100
            Rect btn2 = new Rect(btn1.xMax + btnGap, btnY, btnW, btnH);
            bool hover2 = IsHovered(btn2);
            DrawRect(btn2, hover2 ? new Color(0.36f, 0.29f, 0.14f, 0.98f) : new Color(0.24f, 0.19f, 0.10f, 0.95f));
            DrawBorder(btn2, GoldAccent, 1f);
            if (GUI.Button(btn2, "Gift $100", _smallBtnStyle))
            {
                HandleGiftCash(gm, npc);
            }
            DrawHoverFrame(btn2, hover2, GoldAccent);

            // Button 3: Declare Turf War
            Rect btn3 = new Rect(btn2.xMax + btnGap, btnY, btnW, btnH);
            bool hover3 = IsHovered(btn3);
            DrawRect(btn3, hover3 ? new Color(0.50f, 0.15f, 0.16f, 0.98f) : new Color(0.34f, 0.11f, 0.12f, 0.95f));
            DrawBorder(btn3, AtWarColor, 1f);
            if (GUI.Button(btn3, "Declare Turf War", _smallBtnStyle))
            {
                HandleDeclareTurfWar(gm, npc, currentCityId);
            }
            DrawHoverFrame(btn3, hover3, AtWarColor);

            // Crisp hover glow on the card border itself
            DrawHoverFrame(card, cardHover, stanceColor);
        }

        private void DrawDistrictSummaryStrip(
            GameManager gm,
            float x,
            float y,
            float w,
            float h,
            string currentCityId,
            string cityLabel)
        {
            Rect strip = new Rect(x, y, w, h);
            DrawRect(strip, PanelBg);
            DrawBorder(strip, new Color(0.42f, 0.34f, 0.22f, 0.85f), 1f);

            List<TurfDistrictStatus> districts = TurfWarRules.GetOrSeedDistricts(currentCityId);
            int ownedByPlayer = TurfWarRules.CountPlayerDistricts(currentCityId);

            GUI.Label(new Rect(x + 12f, y + 10f, w - 24f, 22f),
                cityLabel.ToUpperInvariant() + " · 5 DISTRICTS", _sectionStyle);
            GUI.Label(new Rect(x + 12f, y + 30f, w - 24f, 18f),
                "Syndicate Control: " + ownedByPlayer + " / 5 Districts", _smallStyle);

            TurfDistrictStatus activeWar = TurfWarRules.ActiveWar;
            float listY = y + 54f;
            if (activeWar != null)
            {
                Rect warBanner = new Rect(x + 10f, listY, w - 20f, 38f);
                DrawRect(warBanner, new Color(0.42f, 0.10f, 0.10f, 0.95f));
                DrawBorder(warBanner, AtWarColor, 1.5f);
                GUI.Label(new Rect(warBanner.x + 8f, warBanner.y + 3f, warBanner.width - 16f, 16f),
                    "ACTIVE WAR: " + activeWar.districtName.ToUpperInvariant(), _pillStyle);
                GUI.Label(new Rect(warBanner.x + 8f, warBanner.y + 19f, warBanner.width - 16f, 16f),
                    "Enforcers: " + activeWar.enemiesRemaining + "/" + activeWar.totalEnemies + " · $" + activeWar.wagerCash + " Wager",
                    _pillStyle);
                listY += 46f;
            }

            float listH = (y + h) - listY - 8f;
            float cardH = 110f;
            float gap = 8f;
            float viewW = w - 24f;
            float contentH = Mathf.Max(listH - 4f, districts.Count * (cardH + gap) + 6f);

            _districtScroll = GUI.BeginScrollView(
                new Rect(x + 4f, listY, w - 8f, listH),
                _districtScroll,
                new Rect(0f, 0f, viewW, contentH),
                false,
                true);

            for (int i = 0; i < districts.Count; i++)
            {
                TurfDistrictStatus d = districts[i];
                if (d == null) continue;
                Rect dc = new Rect(6f, i * (cardH + gap), viewW - 12f, cardH);
                DrawDistrictCard(gm, dc, currentCityId, d);
            }

            GUI.EndScrollView();
        }

        private void DrawDistrictCard(
            GameManager gm,
            Rect card,
            string currentCityId,
            TurfDistrictStatus d)
        {
            bool playerOwned = string.Equals(d.ownerId, TurfWarRules.PlayerOwnerId, StringComparison.OrdinalIgnoreCase);
            bool hover = IsHovered(card);
            TurfWarTier tier = TurfWarRules.TierForTension(d.tension);
            var stakes = TurfWarRules.ComputeStakes(d.districtIndex, tier);

            Color accent = d.warActive ? AtWarColor : (playerOwned ? AlliedColor : RivalColor);
            DrawRect(card, hover ? CardHoverBg : CardBg);
            DrawRect(new Rect(card.x, card.y, 4f, card.height), accent);
            DrawBorder(card, new Color(accent.r, accent.g, accent.b, 0.45f), 1f);

            // District name + Tier badge
            GUI.Label(new Rect(card.x + 10f, card.y + 6f, card.width - 104f, 20f),
                d.districtIndex + ". " + d.districtName, _cardNameStyle);

            Rect tierPill = new Rect(card.xMax - 92f, card.y + 7f, 84f, 18f);
            DrawRect(tierPill, new Color(accent.r, accent.g, accent.b, 0.22f));
            DrawBorder(tierPill, accent, 1f);
            GUIStyle tierStyle = new GUIStyle(_pillStyle);
            tierStyle.normal.textColor = accent;
            GUI.Label(tierPill, TierLabel(tier), tierStyle);

            // Owner + Control %
            string ownerText = playerOwned ? "Owner: YOU (Syndicate)" : "Owner: " + d.ownerName;
            GUI.Label(new Rect(card.x + 10f, card.y + 27f, card.width - 20f, 17f),
                ownerText + "  ·  Control " + d.controlPct + "%", _cardSubStyle);

            // Tension bar
            float barX = card.x + 10f;
            float barY = card.y + 48f;
            float barW = card.width - 96f;
            float barH = 10f;
            DrawRect(new Rect(barX, barY, barW, barH), new Color(0.06f, 0.06f, 0.06f, 0.95f));
            float fillW = Mathf.Clamp01(d.tension / 100f) * (barW - 2f);
            if (fillW > 0.5f)
            {
                DrawRect(new Rect(barX + 1f, barY + 1f, fillW, barH - 2f), TensionColor(d.tension));
            }
            DrawBorder(new Rect(barX, barY, barW, barH), new Color(0.35f, 0.32f, 0.26f, 0.85f), 1f);
            GUI.Label(new Rect(barX + barW + 4f, barY - 4f, 76f, 18f),
                "Tension " + d.tension + "%", _rightSmallStyle);

            // Bottom action or status
            Rect actionRect = new Rect(card.x + 10f, card.yMax - 34f, card.width - 20f, 26f);
            if (d.warActive)
            {
                DrawRect(actionRect, new Color(0.45f, 0.11f, 0.11f, 0.95f));
                DrawBorder(actionRect, AtWarColor, 1f);
                GUI.Label(actionRect,
                    "WAR ACTIVE · " + d.enemiesRemaining + "/" + d.totalEnemies + " Enforcers Left",
                    _pillStyle);
            }
            else if (playerOwned)
            {
                DrawRect(actionRect, new Color(0.11f, 0.28f, 0.20f, 0.90f));
                DrawBorder(actionRect, AlliedColor, 1f);
                GUI.Label(actionRect, "SECURED BY YOUR SYNDICATE", _pillStyle);
            }
            else
            {
                bool hoverRaid = IsHovered(actionRect);
                DrawRect(actionRect, hoverRaid ? new Color(0.58f, 0.16f, 0.14f, 0.98f) : new Color(0.40f, 0.12f, 0.11f, 0.95f));
                DrawBorder(actionRect, AtWarColor, 1f);
                if (GUI.Button(actionRect, "Trigger High-Stakes Turf Raid ($" + stakes.wagerCash + ")", _smallBtnStyle))
                {
                    HandleTriggerDistrictRaid(gm, currentCityId, d);
                }
                DrawHoverFrame(actionRect, hoverRaid, GoldAccent);
            }

            DrawHoverFrame(card, hover, accent);
        }

        private void DrawFooterBar(float x, float y, float w, float h)
        {
            DrawRect(new Rect(x, y, w, 1f), new Color(0.35f, 0.30f, 0.22f, 0.70f));
            bool showFeedback = !string.IsNullOrEmpty(_feedback) && Time.unscaledTime <= _feedbackUntilTime;
            if (showFeedback)
            {
                GUIStyle fb = new GUIStyle(_bodyStyle) { fontStyle = FontStyle.Bold };
                fb.normal.textColor = _feedbackColor;
                GUI.Label(new Rect(x + 20f, y + 8f, w - 40f, h - 12f), _feedback, fb);
            }
            else
            {
                GUI.Label(new Rect(x + 20f, y + 10f, w - 40f, h - 14f),
                    "Tip: Raise Trust to 65+ to form an Allied Co-Op Pact & summon a street Wingman · Raid rival districts to claim city turf!",
                    _smallStyle);
            }
        }

        // ------------------------------------------------------------------ Helpers

        private static string FormatCityName(GameManager gm, string cityId)
        {
            if (string.IsNullOrEmpty(cityId)) return "Ashford";
            if (gm != null)
            {
                string resolved = gm.CityName(cityId);
                if (!string.IsNullOrEmpty(resolved)) return resolved;
            }
            return cityId.Replace('_', ' ').ToUpperInvariant();
        }

        private static string StanceLabel(SocialStance stance)
        {
            switch (stance)
            {
                case SocialStance.Allied: return "ALLIED";
                case SocialStance.Rival: return "RIVAL";
                case SocialStance.AtWar: return "AT WAR";
                default: return "NEUTRAL";
            }
        }

        private static Color StanceColor(SocialStance stance)
        {
            switch (stance)
            {
                case SocialStance.Allied: return AlliedColor;
                case SocialStance.Rival: return RivalColor;
                case SocialStance.AtWar: return AtWarColor;
                default: return NeutralColor;
            }
        }

        private static string TierLabel(TurfWarTier tier)
        {
            switch (tier)
            {
                case TurfWarTier.Skirmish: return "SKIRMISH";
                case TurfWarTier.BlockWar: return "BLOCK WAR";
                case TurfWarTier.SyndicateWar: return "SYNDICATE";
                default: return "COLD";
            }
        }

        private static Color TensionColor(int tension)
        {
            if (tension >= 85) return AtWarColor;
            if (tension >= 60) return RivalColor;
            if (tension >= 30) return NeutralColor;
            return AlliedColor;
        }

        private static string QuoteForStance(StoryNpcProfile npc, SocialStance stance)
        {
            if (npc == null) return "";
            switch (stance)
            {
                case SocialStance.Allied:
                    return !string.IsNullOrEmpty(npc.allyLine) ? npc.allyLine : npc.greetingLine;
                case SocialStance.Rival:
                    return !string.IsNullOrEmpty(npc.rivalLine) ? npc.rivalLine : npc.greetingLine;
                case SocialStance.AtWar:
                    return !string.IsNullOrEmpty(npc.warTauntLine) ? npc.warTauntLine : npc.rivalLine;
                default:
                    return npc.greetingLine ?? "";
            }
        }

        private static Color ParseHexOrDefault(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            Color parsed;
            if (ColorUtility.TryParseHtmlString(hex, out parsed)) return parsed;
            return fallback;
        }
    }
}
