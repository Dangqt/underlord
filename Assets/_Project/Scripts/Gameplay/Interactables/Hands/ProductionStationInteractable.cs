using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Core.Minigames;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// What a station would do on the next <see cref="ProductionStationInteractable.Interact"/>
    /// (resolved from the live slot list; see <see cref="ProductionStationInteractable.CurrentAction"/>).
    /// </summary>
    public enum ProductionStationAction
    {
        /// <summary>Nothing this station can do right now: no active game, unknown line, or every line slot sits in a stage this station does not cover / is not ready.</summary>
        None = 0,
        /// <summary>No slot on this line at the site: Interact starts one (GameManager.TryStartSlot(siteId, lineId)).</summary>
        Start = 1,
        /// <summary>Slot growing (progressTicks &lt; productionStageTicks) and a TendKinds value is configured: Interact tends (GameManager.TryTendSlot(siteId, slotIndex, tendKind)).</summary>
        Tend = 2,
        /// <summary>Slot grown: Interact runs the stage minigame (ProductionLines.MinigameIdFor(lineId, stage)) then TryManualStage(siteId, slotIndex, quality01). IsAutoStage = auto stages would also finish it on the next active tick.</summary>
        Stage = 3,
        /// <summary>Slot ready and this station covers stage 3 (ProductionLines.StageCount - 1): Interact harvests (GameManager.TryHarvestSlot(siteId, slotIndex)).</summary>
        Harvest = 4
    }

    /// <summary>
    /// Wave A2 (H-16) tactile production station: one prop per physical station (Grow Tent, Shroom
    /// Chamber, Chem Station, Lab Oven, Shatter Bench, Soak Vat, Brick Press) bound to a production
    /// site (`siteId`) and a production line (`lineId`: bud / shroom / elixir / block). Core owns
    /// every rule; this component only reads BusinessState.productionSlots through
    /// GameManager.ProductionSlots(siteId) (plus the read-only CultivationRules/CookRules.HarvestPreview for
    /// PreviewHarvestUnits / PreviewHarvestQuality) and calls the GameManager slot verbs:
    ///
    ///   no slot on this line  -> prompt "Start the &lt;line&gt; line"          Interact -> TryStartSlot(siteId, lineId)
    ///   slot growing          -> prompt stage prompt (or the tend prompt
    ///                            when `tendKind` is a TendKinds value)      Interact -> tend, or the stage chain
    ///   slot grown            -> prompt stage prompt (or "Auto — lab Lv n"
    ///                            when the stage is auto)                    Interact -> minigame chain -> TryManualStage
    ///   slot ready            -> prompt "Harvest &lt;Product&gt;" (station covers stage 3) Interact -> TryHarvestSlot
    ///
    /// Serialized fields:
    ///   siteId          BusinessState.siteId of the production site (e.g. ashford_grow, ashford_shroom_cellar,
    ///                   ashford_kitchen_lab, ashford_press_room). The site's BusinessData.lineId must equal `lineId`.
    ///   lineId          ProductionLines.Bud / Shroom / Elixir / Block.
    ///   stationName     Optional display name (status line, tend prompt). Empty = ProductionLines.StationName(lineId)
    ///                   ("Grow Tent" / "Shroom Chamber" / "Elixir Bench" / "Block Press"); multi-prop lines set the
    ///                   placed prop's name ("Chem Station", "Lab Oven", "Shatter Bench", "Soak Vat", "Brick Press").
    ///   stageIndex      -1 = any stage 0..3 (default); 0..3 = first stage this station covers.
    ///   stageIndexEnd   With stageIndex &gt;= 0: last covered stage (inclusive). -1 or below stageIndex = a single stage.
    ///                   Ignored when stageIndex &lt; 0. Lets one prop cover a stage range (Shatter Bench stages 2-3,
    ///                   Brick Press stages 1-3).
    ///   tendKind        Optional TendKinds value (water / mist / heat / cool / vent; "" = unbound). When the slot is
    ///                   still growing (progressTicks &lt; productionStageTicks) the station offers the tend action
    ///                   instead of the stage action. An unknown/blank kind counts as unbound: the station still
    ///                   performs the normal stage action, so Core owns the refusal.
    ///   promptOverride  "" = built-in copy from HandsPromptFormat; non-empty replaces the prompt of any available
    ///                   action (Start / Tend / Stage / Auto / Harvest).
    ///
    /// Slot selection (deterministic, list order = Core slot index): Harvest first (only when this station covers
    /// stage 3), then the first line slot that is grown (Stage), then the first line slot still growing (Tend), then
    /// (only when no slot is ready or grown) an unbound station's stage action on a growing slot (Core then refuses
    /// with "stage not ready yet (N/M ticks)"); ties by lowest list index. Slots of other lines are ignored. A
    /// fixed-stage station whose stage range no line slot covers is idle (prompt "", Interact a no-op).
    ///
    /// Stage chain (like SchemeStationInteractable): Interact starts ProductionLines.MinigameIdFor(slot.lineId,
    /// slot.stage) through MinigameDirector.TryBegin(defId, seed = State.tickIndex) and subscribes to
    /// MinigameDirector.Finished in OnEnable (unsubscribes in OnDisable, which also drops a pending chain).
    ///   Cancelled result                  -> abort ("aborted"), no Core call, no event.
    ///   Result for another def id         -> abort ("minigame result mismatch"), no Core call.
    ///   Finished, matching def            -> TryManualStage(siteId, slotIndex, Clamp01(result.Quality)); on success
    ///                                        Completed(quality01) is raised; on failure LastError = Core's message
    ///                                        (e.g. "stage not ready yet (N/8 ticks)", "stage 'shatter' requires a
    ///                                        lab (labLevel 1+)").
    /// The seed is the world tick, so a chain restarted on the same tick is deterministic.
    ///
    /// Auto stages: a slot started on a site with labLevel &gt;= 1 gets autoStages = true and Core's EconomySim tick
    /// completes a grown stage automatically when labLevel reaches max(AutoStageLabRequired(stage),
    /// StageRequiresLab(lineId, stage)). When such a slot is grown and not yet completed, the prompt shows
    /// "Auto — lab Lv &lt;required&gt;" and StatusLine appends " · Auto". Interact still runs the manual minigame:
    /// Core's CultivationRules/CookRules.ApplyManualStage allows a manual step regardless of autoStages and its
    /// quality (clamped 0.85..1.10) multiplies slot.purity, while an automatic step leaves purity unchanged -
    /// manual play is the quality lever. SetAuto(enabled) exposes GameManager.TrySetSlotAuto for a UI toggle.
    ///
    /// Tend actions: Interact tends with the serialized `tendKind` while the slot is growing; Tend() /
    /// Tend(kind) are public direct calls (not bound to Interact) for any TendKinds value. Tending follows Core
    /// exactly (water / mist +moisture, heat +temperature, cool / vent -temperature, by productionTendStep).
    /// Tend(), Tend(kind) and SetAuto() are no-ops while MinigameDirector.IsActive ("minigame active").
    ///
    /// Harvest preview (read-only, HarvestPreview): PreviewHarvestUnits / PreviewHarvestQuality report what the
    /// ready slot would add now (4 units at clamp(purity) by default; the cash value is not computed by Core's
    /// HarvestPreview, so none is invented here).
    ///
    /// Read-only surface for HUD/labels: CurrentAction, CurrentSlotIndex, IsAutoStage, AutoLabRequired,
    /// StationName, StatusLine (e.g. "Grow Tent — Flower · 3/8 ticks · 78% · Lv 1", "Grow Tent — Ready · 8/8
    /// ticks · 104% · Lv 1" or "Grow Tent — no slot"), LastResult / LastError / LastSlotIndex, LastStageQuality,
    /// LastHarvestUnits / LastHarvestQuality, IsWorking / PendingDefId. Events: SlotStarted(slotIndex),
    /// Completed(quality01), Harvested(units, quality), Tended(kind, slotIndex).
    ///
    /// Prompts (GetPromptText) are "" while MinigameDirector.IsActive (prompt + Interact gated like every
    /// other minigame-triggering interactable), without an active game, or when the station is idle. All copy
    /// lives in HandsPromptFormat (pills fit 36 chars with "[E] "). This component never writes WorldState /
    /// CityState: every change goes through a GameManager.Try* verb, and it reads no dice, no wall clock.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class ProductionStationInteractable : MonoBehaviour, IInteractable
    {
        [Header("Station")]
        [Tooltip("BusinessState.siteId of the production site (e.g. ashford_grow, ashford_shroom_cellar, ashford_kitchen_lab, ashford_press_room).")]
        [SerializeField] private string siteId = "";
        [Tooltip("Production line this station belongs to: bud / shroom / elixir / block (ProductionLines). The site's BusinessData.lineId must match.")]
        [SerializeField] private string lineId = "bud";
        [Tooltip("Optional display name (status line, tend prompt). Empty = ProductionLines.StationName(lineId): Grow Tent / Shroom Chamber / Elixir Bench / Block Press.")]
        [SerializeField] private string stationName = "";
        [Tooltip("Stage this station covers: -1 = any stage 0..3; 0..3 = first covered stage (with stageIndexEnd for a range).")]
        [SerializeField] private int stageIndex = -1;
        [Tooltip("Last covered stage (inclusive) when stageIndex >= 0: -1 or below stageIndex = a single stage. Ignored when stageIndex < 0.")]
        [SerializeField] private int stageIndexEnd = -1;
        [Tooltip("Optional TendKinds care action offered while the slot is growing: water / mist / heat / cool / vent. Empty (or unknown) = unbound: the station offers the normal stage action instead.")]
        [SerializeField] private string tendKind = "";
        [Header("Prompts")]
        [Tooltip("Optional copy-table prompt override. Empty = built-in copy from HandsPromptFormat.")]
        [SerializeField] private string promptOverride = "";

        private bool _pending;
        private string _pendingDefId = "";
        private int _pendingSlotIndex = -1;

        /// <summary>Raised after GameManager.TryStartSlot created a new slot: (slot index).</summary>
        public event Action<int> SlotStarted;

        /// <summary>Raised after a minigame chain finished and GameManager.TryManualStage accepted the step: (quality01 handed to Core).</summary>
        public event Action<float> Completed;

        /// <summary>Raised after GameManager.TryHarvestSlot accepted a harvest: (units added, harvest quality).</summary>
        public event Action<int, float> Harvested;

        /// <summary>Raised after GameManager.TryTendSlot accepted a care action: (kind, slot index).</summary>
        public event Action<string, int> Tended;

        /// <summary>CoreResult of the last GameManager slot verb called by this component (default before the first call).</summary>
        public CoreResult LastResult { get; private set; }

        /// <summary>"" after the last call succeeded; Core's error message, a local refusal or "aborted" / "minigame result mismatch" otherwise.</summary>
        public string LastError { get; private set; } = "";

        /// <summary>Slot index the last call / running chain targets (-1 before the first call, after Start it is the new slot, after a failed Start -1).</summary>
        public int LastSlotIndex { get; private set; } = -1;

        /// <summary>Clamped result quality (0..1) handed to TryManualStage by the last completed stage (0 before the first / after harvest the previous value stays).</summary>
        public float LastStageQuality { get; private set; }

        /// <summary>Units added by the last successful harvest (0 before the first).</summary>
        public int LastHarvestUnits { get; private set; }

        /// <summary>Quality handed to Core's AddProductUnits by the last successful harvest: min(preview quality, MixCalculator.MaxQuality(product)) (0 before the first).</summary>
        public float LastHarvestQuality { get; private set; }

        /// <summary>True while a minigame chain started by this station is awaiting its MinigameDirector.Finished result.</summary>
        public bool IsWorking { get { return _pending; } }

        /// <summary>Minigame def id of the running chain ("" unless IsWorking).</summary>
        public string PendingDefId { get { return _pending ? _pendingDefId : ""; } }

        /// <summary>Slot index the running chain targets (-1 unless IsWorking).</summary>
        public int PendingSlotIndex { get { return _pending ? _pendingSlotIndex : -1; } }

        /// <summary>Serialized production site id.</summary>
        public string SiteId { get { return siteId; } }

        /// <summary>Serialized production line id (trimmed).</summary>
        public string LineId { get { return (lineId ?? "").Trim(); } }

        /// <summary>Station display name: serialized `stationName`, else ProductionLines.StationName(lineId), else "Station".</summary>
        public string StationName { get { return ResolvedStationName(); } }

        /// <summary>Serialized first covered stage (-1 = any stage).</summary>
        public int StageIndex { get { return stageIndex; } }

        /// <summary>Serialized last covered stage (inclusive; -1 / below StageIndex = single stage; ignored when StageIndex &lt; 0).</summary>
        public int StageIndexEnd { get { return stageIndexEnd; } }

        /// <summary>Serialized tend kind (trimmed; "" = unbound).</summary>
        public string TendKind { get { return (tendKind ?? "").Trim(); } }

        /// <summary>What Interact() would do right now (resolved against the live slot list).</summary>
        public ProductionStationAction CurrentAction
        {
            get
            {
                GameManager gm = ActiveGame();
                return gm == null ? ProductionStationAction.None : Resolve(gm).action;
            }
        }

        /// <summary>Slot index the current action targets (-1 for Start / None / without a game).</summary>
        public int CurrentSlotIndex
        {
            get
            {
                GameManager gm = ActiveGame();
                if (gm == null) return -1;
                Resolved r = Resolve(gm);
                return r.action == ProductionStationAction.Harvest || r.action == ProductionStationAction.Stage || r.action == ProductionStationAction.Tend ? r.slotIndex : -1;
            }
        }

        /// <summary>True when the current action is a grown stage that auto stages would also complete on the next active tick (prompt "Auto — lab Lv n").</summary>
        public bool IsAutoStage
        {
            get
            {
                GameManager gm = ActiveGame();
                if (gm == null) return false;
                Resolved r = Resolve(gm);
                return r.action == ProductionStationAction.Stage && r.autoStage;
            }
        }

        /// <summary>Lab level the current auto-capable stage needs (0 unless IsAutoStage).</summary>
        public int AutoLabRequired
        {
            get
            {
                GameManager gm = ActiveGame();
                if (gm == null) return 0;
                Resolved r = Resolve(gm);
                return r.action == ProductionStationAction.Stage && r.autoStage ? r.autoLabRequired : 0;
            }
        }

        /// <summary>Units the ready slot would add if harvested now (CultivationRules/CookRules.HarvestPreview; 0 when no harvest is on offer).</summary>
        public int PreviewHarvestUnits
        {
            get
            {
                float quality; int units;
                return TryPreviewHarvest(out quality, out units) ? units : 0;
            }
        }

        /// <summary>Quality HarvestPreview reports for the ready slot (clamped slot purity; 0 when no harvest is on offer).</summary>
        public float PreviewHarvestQuality
        {
            get
            {
                float quality; int units;
                return TryPreviewHarvest(out quality, out units) ? quality : 0f;
            }
        }

        /// <summary>
        /// Secondary HUD/status line for the station's current slot: "Grow Tent — Flower · 3/8 ticks · 78% · Lv 1"
        /// (+ " · Auto" when the slot's stage is auto-capable), "Grow Tent — Ready · 8/8 ticks · 104% · Lv 1" when the
        /// slot is ready, "Grow Tent — no slot" when the line has no slot at the site. "" without an active game.
        /// </summary>
        public string StatusLine
        {
            get
            {
                GameManager gm = ActiveGame();
                if (gm == null) return "";
                string station = ResolvedStationName();
                Resolved r = Resolve(gm);
                IReadOnlyList<ProductionSlot> slots = gm.ProductionSlots(siteId);
                int index = r.slotIndex;
                if (index < 0) index = FirstLineSlot(gm);
                if (index < 0 || index >= slots.Count || slots[index] == null) return HandsPromptFormat.ProductionNoSlot(station);
                ProductionSlot slot = slots[index];
                int stageTicks = StageTicks(gm.Config);
                int progress = slot.progressTicks < 0 ? 0 : (slot.progressTicks > stageTicks ? stageTicks : slot.progressTicks);
                int stage = ClampStage(slot.stage);
                string stageLabel = slot.ready ? HandsPromptFormat.ProductionReadyLabel : HandsPromptFormat.Capitalize(ProductionLines.StageName(slot.lineId, stage));
                float purity = float.IsNaN(slot.purity) || float.IsInfinity(slot.purity) ? 1f : slot.purity;
                int purityPercent = (int)Math.Round((double)purity * 100.0, MidpointRounding.AwayFromZero);
                int labLevel = LabLevelOf(gm);
                int required = RequiredLab(slot.lineId, stage);
                bool auto = slot.autoStages && !slot.ready && labLevel >= required;
                return HandsPromptFormat.ProductionStatus(station, stageLabel, progress, stageTicks, purityPercent, labLevel, auto);
            }
        }

        private void OnEnable()
        {
            MinigameDirector.Finished += OnMinigameFinished;
        }

        private void OnDisable()
        {
            MinigameDirector.Finished -= OnMinigameFinished;
            // Drop a pending chain: a minigame that finishes after the component was disabled is not applied.
            _pending = false;
            _pendingDefId = "";
            _pendingSlotIndex = -1;
        }

        /// <summary>
        /// Prompt for the HUD/world pill: "" while any minigame runs (MinigameDirector.IsActive), without an
        /// active game, for an unknown line or when the station is idle; else the prompt of the resolved action
        /// (or `promptOverride`).
        /// </summary>
        public string GetPromptText()
        {
            if (MinigameDirector.IsActive) return "";
            GameManager gm = ActiveGame();
            if (gm == null) return "";
            string line = LineId;
            if (!ProductionLines.IsKnown(line)) return "";
            Resolved r = Resolve(gm);
            switch (r.action)
            {
                case ProductionStationAction.Start:
                    return OverrideOr(HandsPromptFormat.ProductionStartPrompt(line));
                case ProductionStationAction.Tend:
                    return OverrideOr(HandsPromptFormat.ProductionTendPrompt(TendKind, ResolvedStationName()));
                case ProductionStationAction.Stage:
                    if (r.autoStage) return OverrideOr(HandsPromptFormat.ProductionAutoPrompt(r.autoLabRequired));
                    return OverrideOr(HandsPromptFormat.ProductionStagePrompt(line, SlotStage(gm, r.slotIndex)));
                case ProductionStationAction.Harvest:
                    return OverrideOr(HandsPromptFormat.ProductionHarvestPrompt(ProductName(gm, r.slotIndex)));
                default:
                    return "";
            }
        }

        /// <summary>
        /// Runs the resolved action once. No-op (no state change) while MinigameDirector.IsActive, without an
        /// active game or when the station is idle. Every state change goes through a GameManager.Try* verb;
        /// LastResult / LastError / LastSlotIndex record the outcome.
        /// </summary>
        public void Interact()
        {
            if (MinigameDirector.IsActive) return;
            LastResult = default(CoreResult);
            LastSlotIndex = -1;
            GameManager gm = ActiveGame();
            if (gm == null)
            {
                Fail("no active game");
                return;
            }
            string line = LineId;
            if (!ProductionLines.IsKnown(line))
            {
                // Unknown line: let Core's TryStartSlot produce the authoritative error.
                Record(gm.TryStartSlot(siteId, line), -1);
                return;
            }
            Resolved r = Resolve(gm);
            switch (r.action)
            {
                case ProductionStationAction.Start:
                    StartSlot(gm, line);
                    return;
                case ProductionStationAction.Tend:
                    TendWith(TendKind, r.slotIndex, gm);
                    return;
                case ProductionStationAction.Stage:
                    StartStageChain(gm, r.slotIndex);
                    return;
                case ProductionStationAction.Harvest:
                    HarvestSlot(gm, r.slotIndex);
                    return;
                default:
                    LastError = "";
                    return; // idle station: no-op
            }
        }

        /// <summary>Tends the station's current slot with the serialized `tendKind` (direct API, not bound to Interact).</summary>
        public CoreResult Tend()
        {
            return Tend(TendKind);
        }

        /// <summary>
        /// Tends the station's target slot with an explicit TendKinds value (water / mist / heat / cool / vent)
        /// through GameManager.TryTendSlot (direct API, not bound to Interact - the HUD/a tool/handle can call
        /// it). Target = the resolved Tend slot when the station is offering one, else the first line slot this
        /// station covers, else the first line slot. Updates LastResult / LastError / LastSlotIndex and raises
        /// Tended(kind, slotIndex) on success; Core's error is passed through verbatim.
        /// </summary>
        public CoreResult Tend(string kind)
        {
            LastResult = default(CoreResult);
            LastSlotIndex = -1;
            if (MinigameDirector.IsActive)
            {
                Fail("minigame active");
                return LastResult;
            }
            GameManager gm = ActiveGame();
            if (gm == null)
            {
                Fail("no active game");
                return LastResult;
            }
            int slotIndex = ResolveTendSlot(gm);
            if (slotIndex < 0)
            {
                Fail("no production slot on this line");
                return LastResult;
            }
            return TendWith(kind == null ? "" : kind.Trim(), slotIndex, gm);
        }

        /// <summary>
        /// Turns automatic stage completion on/off for the station's first line slot through
        /// GameManager.TrySetSlotAuto (direct API, not bound to Interact). Turning it on without a lab fails
        /// with Core's "auto stages need a lab (labLevel 1+)".
        /// </summary>
        public CoreResult SetAuto(bool enabled)
        {
            LastResult = default(CoreResult);
            LastSlotIndex = -1;
            if (MinigameDirector.IsActive)
            {
                Fail("minigame active");
                return LastResult;
            }
            GameManager gm = ActiveGame();
            if (gm == null)
            {
                Fail("no active game");
                return LastResult;
            }
            int slotIndex = FirstLineSlot(gm);
            if (slotIndex < 0)
            {
                Fail("no production slot on this line");
                return LastResult;
            }
            CoreResult res = gm.TrySetSlotAuto(siteId, slotIndex, enabled);
            Record(res, slotIndex);
            return res;
        }

        // ------------------------------------------------------------------ actions

        private void StartSlot(GameManager gm, string line)
        {
            int before = gm.ProductionSlots(siteId).Count;
            CoreResult res = gm.TryStartSlot(siteId, line);
            if (!res.success)
            {
                Record(res, -1);
                return;
            }
            int after = gm.ProductionSlots(siteId).Count;
            int index = after > before ? after - 1 : -1;
            Record(res, index);
            Action<int> handler = SlotStarted;
            if (handler != null) handler(index);
        }

        private void StartStageChain(GameManager gm, int slotIndex)
        {
            ProductionSlot slot = SlotAt(gm, slotIndex);
            if (slot == null)
            {
                Fail("unknown production slot " + slotIndex.ToString(System.Globalization.CultureInfo.InvariantCulture) + " on site '" + (siteId ?? "") + "'");
                return;
            }
            string defId = ProductionLines.MinigameIdFor(slot.lineId, slot.stage);
            if (string.IsNullOrEmpty(defId) || MinigameCatalog.Get(defId) == null)
            {
                Fail("no minigame for " + (slot.lineId ?? "") + " stage " + slot.stage.ToString(System.Globalization.CultureInfo.InvariantCulture));
                return;
            }
            _pending = false;
            _pendingDefId = "";
            _pendingSlotIndex = -1;
            if (!MinigameDirector.TryBegin(defId, SeedFor(gm)))
            {
                Fail("could not start minigame '" + defId + "'");
                return;
            }
            _pending = true;
            _pendingDefId = defId;
            _pendingSlotIndex = slotIndex;
            LastResult = CoreResult.Ok();
            LastSlotIndex = slotIndex;
            LastError = "";
        }

        private void OnMinigameFinished(MinigameResult result)
        {
            if (!_pending) return;
            string expected = _pendingDefId ?? "";
            int slotIndex = _pendingSlotIndex;
            _pending = false;
            _pendingDefId = "";
            _pendingSlotIndex = -1;

            if (result.Cancelled)
            {
                LastResult = CoreResult.Fail("aborted");
                LastError = "aborted";
                return;
            }
            if (!string.Equals(result.DefId ?? "", expected, StringComparison.Ordinal))
            {
                LastResult = CoreResult.Fail("minigame result mismatch");
                LastError = "minigame result mismatch";
                return;
            }
            GameManager gm = ActiveGame();
            if (gm == null)
            {
                Fail("no active game");
                return;
            }
            float quality01 = Mathf.Clamp01(result.Quality);
            CoreResult res = gm.TryManualStage(siteId, slotIndex, quality01);
            LastResult = res;
            LastSlotIndex = slotIndex;
            if (!res.success)
            {
                LastError = string.IsNullOrEmpty(res.error) ? "stage failed" : res.error;
                return;
            }
            LastError = "";
            LastStageQuality = quality01;
            Action<float> handler = Completed;
            if (handler != null) handler(quality01);
        }

        private CoreResult TendWith(string kind, int slotIndex, GameManager gm)
        {
            CoreResult res = gm.TryTendSlot(siteId, slotIndex, kind);
            Record(res, slotIndex);
            if (!res.success) return res;
            Action<string, int> handler = Tended;
            if (handler != null) handler(kind, slotIndex);
            return res;
        }

        private void HarvestSlot(GameManager gm, int slotIndex)
        {
            ProductionSlot slot = SlotAt(gm, slotIndex);
            if (slot == null)
            {
                Fail("unknown production slot " + slotIndex.ToString(System.Globalization.CultureInfo.InvariantCulture) + " on site '" + (siteId ?? "") + "'");
                return;
            }
            float previewQuality;
            int units;
            CoreResult preview = ProductionLines.IsCultivation(slot.lineId)
                ? CultivationRules.HarvestPreview(slot, gm.Config, out previewQuality, out units)
                : CookRules.HarvestPreview(slot, gm.Config, out previewQuality, out units);
            if (!preview.success)
            {
                Record(preview, slotIndex);
                return;
            }
            CoreResult res = gm.TryHarvestSlot(siteId, slotIndex);
            Record(res, slotIndex);
            if (!res.success) return;

            float quality = previewQuality;
            ProductData product = gm.Catalog != null ? gm.Catalog.FindProduct(slot.productId) : null;
            if (product != null)
            {
                float max = MixCalculator.MaxQuality(product, gm.Config);
                if (quality > max) quality = max;
            }
            LastHarvestUnits = units;
            LastHarvestQuality = quality;
            Action<int, float> handler = Harvested;
            if (handler != null) handler(units, quality);
        }

        // ------------------------------------------------------------------ resolution

        private struct Resolved
        {
            public ProductionStationAction action;
            public int slotIndex;
            public bool autoStage;
            public int autoLabRequired;
        }

        /// <summary>
        /// Resolves the action for the current state: Harvest (priority 1) > grown Stage (2) > Tend (3) >
        /// unbound growing Stage fallback (4), ties by lowest list index; no slot on the line -> Start;
        /// nothing covered -> None.
        /// </summary>
        private Resolved Resolve(GameManager gm)
        {
            Resolved r = new Resolved();
            r.action = ProductionStationAction.None;
            r.slotIndex = -1;
            if (gm == null) return r;
            string line = LineId;
            if (!ProductionLines.IsKnown(line)) return r;

            IReadOnlyList<ProductionSlot> slots = gm.ProductionSlots(siteId);
            int labLevel = LabLevelOf(gm);
            int stageTicks = StageTicks(gm.Config);
            bool anyLineSlot = false;
            int bestPriority = int.MaxValue;

            for (int i = 0; i < slots.Count; i++)
            {
                ProductionSlot slot = slots[i];
                if (slot == null || !string.Equals(slot.lineId, line, StringComparison.Ordinal)) continue;
                anyLineSlot = true;
                if (slot.ready)
                {
                    if (!CoversStage(line, ProductionLines.StageCount - 1)) continue;
                    if (1 < bestPriority)
                    {
                        bestPriority = 1;
                        r.action = ProductionStationAction.Harvest;
                        r.slotIndex = i;
                        r.autoStage = false;
                        r.autoLabRequired = 0;
                    }
                    continue;
                }
                int stage = ClampStage(slot.stage);
                if (!CoversStage(line, stage)) continue;
                int required = RequiredLab(line, stage);
                bool auto = slot.autoStages && labLevel >= required;
                bool tending = slot.progressTicks < stageTicks && TendKinds.IsKnown(TendKind);
                if (tending)
                {
                    if (3 < bestPriority)
                    {
                        bestPriority = 3;
                        r.action = ProductionStationAction.Tend;
                        r.slotIndex = i;
                        r.autoStage = auto;
                        r.autoLabRequired = required;
                    }
                }
                else
                {
                    // A grown slot can advance now (priority 2); an unbound growing slot only offers
                    // the stage action as a fallback (priority 4) so it never shadows a grown slot.
                    int priority = slot.progressTicks >= stageTicks ? 2 : 4;
                    if (priority < bestPriority)
                    {
                        bestPriority = priority;
                        r.action = ProductionStationAction.Stage;
                        r.slotIndex = i;
                        r.autoStage = auto;
                        r.autoLabRequired = required;
                    }
                }
            }
            if (!anyLineSlot)
            {
                r.action = ProductionStationAction.Start;
                r.slotIndex = -1;
                return r;
            }
            if (bestPriority == int.MaxValue)
            {
                r.action = ProductionStationAction.None;
                r.slotIndex = -1;
            }
            return r;
        }

        /// <summary>True when this station covers `stage` (stageIndex &lt; 0 = any stage 0..3; else stageIndex..stageIndexEnd inclusive).</summary>
        private bool CoversStage(string line, int stage)
        {
            if (!ProductionLines.IsKnown(line)) return false;
            if (stageIndex < 0) return true;
            if (stage < 0 || stage >= ProductionLines.StageCount) return false;
            int last = stageIndexEnd >= stageIndex ? stageIndexEnd : stageIndex;
            if (last >= ProductionLines.StageCount) last = ProductionLines.StageCount - 1;
            return stage >= stageIndex && stage <= last;
        }

        private int ResolveTendSlot(GameManager gm)
        {
            Resolved r = Resolve(gm);
            if (r.action == ProductionStationAction.Tend && r.slotIndex >= 0) return r.slotIndex;
            IReadOnlyList<ProductionSlot> slots = gm.ProductionSlots(siteId);
            string line = LineId;
            int firstAny = -1;
            for (int i = 0; i < slots.Count; i++)
            {
                ProductionSlot slot = slots[i];
                if (slot == null || !string.Equals(slot.lineId, line, StringComparison.Ordinal)) continue;
                if (firstAny < 0) firstAny = i;
                if (CoversStage(line, ClampStage(slot.stage))) return i;
            }
            return firstAny;
        }

        private int FirstLineSlot(GameManager gm)
        {
            IReadOnlyList<ProductionSlot> slots = gm.ProductionSlots(siteId);
            string line = LineId;
            for (int i = 0; i < slots.Count; i++)
            {
                ProductionSlot slot = slots[i];
                if (slot != null && string.Equals(slot.lineId, line, StringComparison.Ordinal)) return i;
            }
            return -1;
        }

        private ProductionSlot SlotAt(GameManager gm, int index)
        {
            if (gm == null || index < 0) return null;
            IReadOnlyList<ProductionSlot> slots = gm.ProductionSlots(siteId);
            return index < slots.Count ? slots[index] : null;
        }

        private int SlotStage(GameManager gm, int slotIndex)
        {
            ProductionSlot slot = SlotAt(gm, slotIndex);
            return slot == null ? 0 : ClampStage(slot.stage);
        }

        private string ProductName(GameManager gm, int slotIndex)
        {
            ProductionSlot slot = SlotAt(gm, slotIndex);
            if (slot == null) return "";
            ProductData product = gm.Catalog != null ? gm.Catalog.FindProduct(slot.productId) : null;
            if (product == null) return slot.productId ?? "";
            return !string.IsNullOrEmpty(product.displayName) ? product.displayName : (product.id ?? "");
        }

        private bool TryPreviewHarvest(out float quality, out int units)
        {
            quality = 0f;
            units = 0;
            GameManager gm = ActiveGame();
            if (gm == null) return false;
            Resolved r = Resolve(gm);
            if (r.action != ProductionStationAction.Harvest) return false;
            ProductionSlot slot = SlotAt(gm, r.slotIndex);
            if (slot == null) return false;
            CoreResult preview = ProductionLines.IsCultivation(slot.lineId)
                ? CultivationRules.HarvestPreview(slot, gm.Config, out quality, out units)
                : CookRules.HarvestPreview(slot, gm.Config, out quality, out units);
            if (!preview.success)
            {
                quality = 0f;
                units = 0;
                return false;
            }
            return true;
        }

        private int LabLevelOf(GameManager gm)
        {
            BusinessState business = gm.State.FindBusiness(siteId, out _);
            return business != null && business.labLevel > 0 ? business.labLevel : 0;
        }

        // ------------------------------------------------------------------ helpers

        private string ResolvedStationName()
        {
            if (!string.IsNullOrEmpty(stationName)) return stationName;
            string fromLine = ProductionLines.StationName(LineId);
            return string.IsNullOrEmpty(fromLine) ? HandsPromptFormat.ProductionDefaultStation : fromLine;
        }

        private string OverrideOr(string prompt)
        {
            return string.IsNullOrEmpty(promptOverride) ? prompt : promptOverride;
        }

        private void Record(CoreResult result, int slotIndex)
        {
            LastResult = result;
            LastSlotIndex = slotIndex;
            LastError = result.success ? "" : (string.IsNullOrEmpty(result.error) ? "failed" : result.error);
        }

        private void Fail(string error)
        {
            LastResult = CoreResult.Fail(error);
            LastError = error ?? "";
        }

        private static int ClampStage(int stage)
        {
            if (stage <= 0) return 0;
            return stage >= ProductionLines.StageCount ? ProductionLines.StageCount - 1 : stage;
        }

        private static int StageTicks(BalanceConfig cfg)
        {
            int ticks = cfg != null ? cfg.productionStageTicks : 8;
            return ticks < 1 ? 1 : ticks;
        }

        private static int RequiredLab(string lineId, int stage)
        {
            int need = ProductionLines.AutoStageLabRequired(stage);
            int lineNeed = ProductionLines.StageRequiresLab(lineId, stage);
            return lineNeed > need ? lineNeed : need;
        }

        /// <summary>The GameManager when it has an active game (State + player + Config), else null.</summary>
        private static GameManager ActiveGame()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null) return null;
            return gm;
        }

        /// <summary>Deterministic seed for the stage minigame: the world tick (like SchemeStationInteractable).</summary>
        private static int SeedFor(GameManager gm)
        {
            return gm != null && gm.State != null ? (int)(gm.State.tickIndex & 0x7fffffff) : 0;
        }
    }
}
