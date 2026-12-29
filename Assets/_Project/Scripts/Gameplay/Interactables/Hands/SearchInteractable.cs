using System;
using Underlord.Core;
using Underlord.Gameplay.WorldUI;
using Underlord.UI;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// System 8 (law enforcement runtime) — the search prompt on a roadside checkpoint
    /// (CheckpointSpawner creates one on a child of the Checkpoint_&lt;n&gt; root; also usable on a
    /// hand-placed prop). Core owns every rule (InvestigationRules / FriskResult); this component
    /// only reads the contraband preview and calls the GameManager verbs:
    ///
    ///   GetPromptText()  LawPromptFormat.FriskPrompt(kind, ContrabandUnits) — "Face the search"
    ///                    (body) / "Search the vehicle" (vehicle), plus " — 6 units" when the
    ///                    carried hotbar + trunks hold contraband (ContrabandUnits comes from the
    ///                    read-only InvestigationRules.ScanContraband). promptOverride replaces it.
    ///                    "" while MinigameDirector.IsActive, while IsAvailable is off (the spawner
    ///                    disables the prompt while the player is outside searchRange) or without
    ///                    a game.
    ///   Interact()       cooperate = GameManager.ResolveFrisk(false): Core scans hotbar + trunks;
    ///                    contraband -> confiscation, fine (friskFinePercent of dirty cash, capped),
    ///                    jail + state under_arrest ("caught"); clean -> "passed" (a standing
    ///                    warrant stays; otherwise clear / investigating by Heat &amp; suspicion).
    ///   Resist()         GameManager.ResolveFrisk(true) (flee / refuse: Heat + assaultShoveHeat,
    ///                    state wanted / wanted_dead_or_alive when the resist escalates), then
    ///                    GameManager.ReportSuspicion(resistedSuspicion) — the small suspicion bump
    ///                    for refusing a lawful stop.
    ///   Assault(false)   GameManager.TryAssaultOfficer(false) — shove: Heat + assaultShoveHeat,
    ///                    state wanted (or stays wanted_dead_or_alive).
    ///   Assault(true)    GameManager.TryAssaultOfficer(true) — lethal: Heat + assaultLethalHeatGain,
    ///                    state wanted_dead_or_alive.
    ///
    /// Interact() is the cooperate action so the player's `[E]` (PlayerInteractor) works unchanged;
    /// the checkpoint spawner binds [R] / [F] / [G] to Resist / Assault(false) / Assault(true)
    /// while IsAvailable is on (LawPromptFormat.AltKeysLine shows the keys).
    ///
    /// Alt hint (IInteractAltHint, rendered by WorldLabelWidget under the "[E] ..." pill):
    ///   AltHintLine      LawPromptFormat.AltKeysLine — "[E] Cooperate · [R] Run · [F] Shove ·
    ///                    [G] Strike" — while the prompt is live (IsAvailable, no minigame, active
    ///                    game), "" otherwise. Same gate as GetPromptText(); promptOverride does not
    ///                    replace it (the [R]/[F]/[G] keys stay live while IsAvailable is on).
    ///   HasAltHint       AltHintLine.Length > 0.
    ///
    /// Outcome surface: LastFrisk (FriskResult of the last search, null before the first),
    /// LastAssaultAccepted / LastAssaultLethal (last Assault call), LastResult (CoreResult: Ok when
    /// the verb succeeded), LastError ("" / Core error / "no active game" / "search unavailable"),
    /// LastLine (LawPromptFormat outcome row: "Frisk: clean — on your way.",
    /// "Frisk: 6 units seized · fined $100 · 8h", "You ran — WANTED.",
    /// "You shoved a trooper — WANTED.", "Lethal force authorised — WANTED DEAD OR ALIVE."),
    /// StatusLine (LastLine, or the HUD state line LawPromptFormat.StateLine(gm.InvestigationState)
    /// before the first action). Events: Resolved(FriskResult), Assaulted(bool lethal, bool accepted).
    ///
    /// Never writes WorldState/CityState directly; no dice, no wall clock. Null-safe: without a
    /// game the prompt is "" and every action fails with "no active game". While a minigame runs
    /// (MinigameDirector.IsActive) or IsAvailable is false all actions are quiet no-ops.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class SearchInteractable : MonoBehaviour, IInteractable, IInteractAltHint
    {
        public const string BodyKind = "body";
        public const string VehicleKind = "vehicle";

        [Tooltip("Search kind: \"body\" (bags) or \"vehicle\" (trunk). Decides the prompt copy (Face the search / Search the vehicle).")]
        [SerializeField] private string kind = BodyKind;
        [Tooltip("Id of the checkpoint this search belongs to (e.g. checkpoint_1), for HUD/tests.")]
        [SerializeField] private string checkpointId = "";
        [Tooltip("Optional prompt override. Empty = LawPromptFormat.FriskPrompt(kind, contraband units).")]
        [SerializeField] private string promptOverride = "";
        [Tooltip("Suspicion added (GameManager.ReportSuspicion) when the player runs / refuses the search (Resist).")]
        [SerializeField] private int resistedSuspicion = 2;

        /// <summary>Raised after a cooperate / resist search resolved (FriskResult from Core).</summary>
        public event Action<FriskResult> Resolved;

        /// <summary>Raised after an Assault call (lethal, accepted).</summary>
        public event Action<bool, bool> Assaulted;

        /// <summary>True while the prompt may show and the actions may run. The checkpoint spawner toggles it from the flow's searchRange gate; defaults to true for hand-placed props / tests.</summary>
        public bool IsAvailable { get; set; } = true;

        /// <summary>Normalised search kind: "vehicle" or "body".</summary>
        public string Kind { get { return LawPromptFormat.IsVehicleKind(kind) ? VehicleKind : BodyKind; } }

        /// <summary>Id of the owning checkpoint (may be "").</summary>
        public string CheckpointId { get { return checkpointId ?? ""; } }

        /// <summary>Contraband units Core would find right now (hotbar + trunk containers; read-only InvestigationRules.ScanContraband); 0 without a game.</summary>
        public int ContrabandUnits
        {
            get
            {
                GameManager gm = ActiveGame();
                if (gm == null) return 0;
                ContrabandScan scan = InvestigationRules.ScanContraband(gm.State);
                return scan != null ? scan.TotalUnits : 0;
            }
        }

        /// <summary>FriskResult of the last cooperate / resist search (null before the first).</summary>
        public FriskResult LastFrisk { get; private set; }

        /// <summary>Ok when the last verb succeeded; Fail(error) otherwise ("no active game", "search unavailable", Core error).</summary>
        public CoreResult LastResult { get; private set; }

        /// <summary>"" after a successful verb, otherwise the refusal / Core error.</summary>
        public string LastError { get; private set; } = "";

        /// <summary>LawPromptFormat outcome row of the last action ("" before the first action).</summary>
        public string LastLine { get; private set; } = "";

        /// <summary>True when the last Assault call was accepted by Core.</summary>
        public bool LastAssaultAccepted { get; private set; }

        /// <summary>True when the last Assault call asked for lethal force.</summary>
        public bool LastAssaultLethal { get; private set; }

        /// <summary>Last outcome id ("passed" / "caught" / "resisted_wanted"; "" before the first search).</summary>
        public string LastOutcome { get { return LastFrisk != null ? (LastFrisk.outcome ?? "") : ""; } }

        /// <summary>HUD row: the last outcome line, else the state line LawPromptFormat.StateLine(InvestigationState); "" without a game.</summary>
        public string StatusLine
        {
            get
            {
                if (!string.IsNullOrEmpty(LastLine)) return LastLine;
                GameManager gm = ActiveGame();
                return gm == null ? "" : LawPromptFormat.StateLine(gm.InvestigationState);
            }
        }

        /// <summary>Programmatic wiring (CheckpointSpawner creates the component at runtime).</summary>
        public void Configure(string searchKind, string checkpoint, string overrideText = null)
        {
            kind = string.IsNullOrEmpty(searchKind) ? BodyKind : searchKind;
            checkpointId = checkpoint ?? "";
            if (overrideText != null) promptOverride = overrideText;
        }

        /// <summary>Prompt: LawPromptFormat.FriskPrompt(kind, ContrabandUnits) or promptOverride; "" without a game, while unavailable or during a minigame.</summary>
        public string GetPromptText()
        {
            if (!IsAvailable || MinigameDirector.IsActive) return "";
            GameManager gm = ActiveGame();
            if (gm == null) return "";
            if (!string.IsNullOrEmpty(promptOverride)) return promptOverride;
            return LawPromptFormat.FriskPrompt(Kind, ContrabandUnits);
        }

        /// <summary>
        /// True while the alternative-keys line is shown with the prompt (same gate as GetPromptText()).
        /// </summary>
        public bool HasAltHint { get { return AltHintLine.Length > 0; } }

        /// <summary>
        /// Alternative keys line rendered under the "[E] ..." pill: LawPromptFormat.AltKeysLine
        /// ("[E] Cooperate · [R] Run · [F] Shove · [G] Strike"). "" while IsAvailable is off, while a
        /// minigame is active or without an active game — the same gate as GetPromptText(), because
        /// CheckpointSpawner.PollAlternativeKeys only listens while IsAvailable is on. promptOverride
        /// replaces the pill text only; the [R]/[F]/[G] keys stay live, so this line is unchanged.
        /// </summary>
        public string AltHintLine
        {
            get
            {
                if (!IsAvailable || MinigameDirector.IsActive) return "";
                if (ActiveGame() == null) return "";
                return LawPromptFormat.AltKeysLine;
            }
        }

        /// <summary>Cooperate: GameManager.ResolveFrisk(false). Same as the `[E]` Interact action.</summary>
        public void Interact()
        {
            Cooperate();
        }

        /// <summary>Cooperate with the search: GameManager.ResolveFrisk(false); records LastFrisk / LastResult / LastLine and raises Resolved.</summary>
        public FriskResult Cooperate()
        {
            return RunFrisk(false);
        }

        /// <summary>Run the checkpoint / refuse the search: GameManager.ResolveFrisk(true) and, when it succeed, GameManager.ReportSuspicion(resistedSuspicion).</summary>
        public FriskResult Resist()
        {
            return RunFrisk(true);
        }

        /// <summary>Cash required to bribe the checkpoint trooper ($50 base + city Heat, clamped $50..$150).</summary>
        public int BribeCost
        {
            get
            {
                GameManager gm = ActiveGame();
                int heat = 0;
                if (gm != null && gm.State != null && gm.State.player != null)
                {
                    CityState city = gm.State.FindCity(gm.State.player.currentCityId);
                    if (city != null && city.heat > 0) heat = city.heat;
                }
                int cost = 50 + heat;
                return cost > 150 ? 150 : cost;
            }
        }

        /// <summary>Bribe the officer ([V]): pay BribeCost to avoid the search cleanly and wave through the checkpoint.</summary>
        public bool Bribe()
        {
            LastResult = default(CoreResult);
            if (!IsAvailable || MinigameDirector.IsActive)
            {
                LastError = MinigameDirector.IsActive ? "minigame active" : "search unavailable";
                LastResult = CoreResult.Fail(LastError);
                return false;
            }
            GameManager gm = ActiveGame();
            if (gm == null)
            {
                LastError = "no active game";
                LastResult = CoreResult.Fail(LastError);
                return false;
            }
            int cost = BribeCost;
            string msg;
            if (!gm.TryBribeOfficer(cost, out msg))
            {
                LastError = msg;
                LastLine = msg;
                LastResult = CoreResult.Fail(msg);
                GameEvents.RaiseInteractionPrompt(msg);
                return false;
            }
            LastError = "";
            LastLine = msg;
            LastResult = CoreResult.Ok();
            LastFrisk = new FriskResult
            {
                success = true,
                outcome = LawPromptFormat.OutcomePassed,
                newState = gm.InvestigationState
            };
            GameEvents.RaiseInteractionPrompt(msg);
            Action<FriskResult> handler = Resolved;
            if (handler != null) handler(LastFrisk);
            return true;
        }

        /// <summary>Assault the officer: lethal false = shove (wanted), true = lethal (wanted_dead_or_alive) through GameManager.TryAssaultOfficer.</summary>
        public bool Assault(bool lethal)
        {
            LastAssaultAccepted = false;
            LastAssaultLethal = lethal;
            LastResult = default(CoreResult);
            if (!IsAvailable || MinigameDirector.IsActive)
            {
                LastError = MinigameDirector.IsActive ? "minigame active" : "search unavailable";
                LastResult = CoreResult.Fail(LastError);
                return false;
            }
            GameManager gm = ActiveGame();
            if (gm == null)
            {
                LastError = "no active game";
                LastResult = CoreResult.Fail(LastError);
                return false;
            }
            bool accepted = gm.TryAssaultOfficer(lethal);
            LastAssaultAccepted = accepted;
            if (!accepted)
            {
                LastError = "assault refused";
                LastResult = CoreResult.Fail(LastError);
                return false;
            }
            LastError = "";
            LastResult = CoreResult.Ok();
            LastLine = LawPromptFormat.AssaultOutcomeLine(lethal, gm.InvestigationState);
            Action<bool, bool> handler = Assaulted;
            if (handler != null) handler(lethal, true);
            return true;
        }

        private FriskResult RunFrisk(bool resisted)
        {
            LastResult = default(CoreResult);
            if (!IsAvailable || MinigameDirector.IsActive)
            {
                LastError = MinigameDirector.IsActive ? "minigame active" : "search unavailable";
                LastResult = CoreResult.Fail(LastError);
                return null;
            }
            GameManager gm = ActiveGame();
            if (gm == null)
            {
                LastError = "no active game";
                LastResult = CoreResult.Fail(LastError);
                return null;
            }

            FriskResult result = gm.ResolveFrisk(resisted);
            LastFrisk = result;
            LastAssaultAccepted = false;
            if (result == null || !result.success)
            {
                LastError = result != null && !string.IsNullOrEmpty(result.error) ? result.error : "frisk failed";
                LastResult = CoreResult.Fail(LastError);
                return result;
            }
            if (resisted && resistedSuspicion > 0)
            {
                int bump = resistedSuspicion;
                gm.ReportSuspicion(bump);
            }
            LastError = "";
            LastResult = CoreResult.Ok();
            int seized = result.confiscatedHotbarUnits + result.confiscatedTrunkUnits;
            LastLine = LawPromptFormat.FriskOutcomeLine(result.outcome, seized, result.fine, result.jailTicks, result.newState);
            Action<FriskResult> handler = Resolved;
            if (handler != null) handler(result);
            return result;
        }

        /// <summary>The GameManager when it has an active game (State + player + Config), else null.</summary>
        private static GameManager ActiveGame()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == null || gm.State.player == null || gm.Config == null) return null;
            return gm;
        }
    }
}
