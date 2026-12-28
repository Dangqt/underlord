using System;
using Underlord.Core;
using Underlord.Core.Minigames;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// First live hook for the template minigame system (T-069): "Copper Still Pressure"
    /// (<see cref="MinigameCatalog"/> id "still_pressure", TimingBar). Looking at the valve shows
    /// "Check the still pressure"; Interact starts the minigame through <see cref="MinigameDirector"/>.
    /// When the run finishes: a success relieves Heat in the player's current city
    /// (<see cref="MinigameRules.HeatRelief"/>, capped by <c>heatRelief</c>); a failed run adds Heat
    /// (<see cref="MinigameRules.HeatPenalty"/>, capped by <c>heatPenaltyMax</c>) when
    /// <c>applyHeatPenaltyOnFail</c> is on; a cancelled run does nothing. All Heat changes go through
    /// GameManager.AddHeat — this component never touches WorldState.
    ///
    /// Cooldown is pure view state (unscaled time, serialized <c>cooldownSeconds</c>): it starts
    /// when a run actually begins and blocks re-triggering until it elapses. A cancelled run still
    /// counts as used (cooldown is not refunded).
    ///
    /// Scene wiring (Mika): child "Interactables/StillValve" under RuntimeRoot near the alley still,
    /// BoxCollider on the Interactable layer, this component with default fields.
    /// </summary>
    public sealed class StillPressureValve : MonoBehaviour, IInteractable
    {
        public const string DefaultMinigameId = "still_pressure";
        public const string DefaultPrompt = "Check the still pressure";

        [Tooltip("MinigameCatalog def id started on Interact (default: the Copper Still Pressure TimingBar).")]
        [SerializeField] private string minigameId = DefaultMinigameId;

        [Tooltip("Maximum Heat relieved by a successful run (MinigameRules.HeatRelief scales it by quality).")]
        [SerializeField] private int heatRelief = 4;

        [Tooltip("Maximum Heat added by a failed run (MinigameRules.HeatPenalty is clamped to this).")]
        [SerializeField] private int heatPenaltyMax = 2;

        [Tooltip("Seconds (unscaled time) before the valve can be used again after a run starts.")]
        [SerializeField] private float cooldownSeconds = 20f;

        [Tooltip("When off, a failed run adds no Heat (success relief still applies).")]
        [SerializeField] private bool applyHeatPenaltyOnFail = true;

        private float _cooldownUntil;

        /// <summary>Heat relieved by the last non-cancelled finished run (0 after a failure or before any run).</summary>
        public int LastRelief { get; private set; }

        /// <summary>Heat added by the last non-cancelled finished run (0 after a success or before any run).</summary>
        public int LastPenalty { get; private set; }

        /// <summary>Catalog id this valve starts.</summary>
        public string MinigameId { get { return minigameId; } }

        /// <summary>True while the post-run cooldown is still running (unscaled time).</summary>
        public bool IsCoolingDown { get { return Time.unscaledTime < _cooldownUntil; } }

        /// <summary>Seconds left on the cooldown (0 when ready or when cooldownSeconds is non-positive).</summary>
        public float CooldownRemaining
        {
            get
            {
                float remaining = _cooldownUntil - Time.unscaledTime;
                return remaining > 0f ? remaining : 0f;
            }
        }

        private void OnEnable()
        {
            MinigameDirector.Finished += OnMinigameFinished;
        }

        private void OnDisable()
        {
            MinigameDirector.Finished -= OnMinigameFinished;
        }

        /// <summary>Prompt while looking at the valve: "" during a minigame, during cooldown, or when the def is missing.</summary>
        public string GetPromptText()
        {
            if (MinigameDirector.IsActive) return "";
            if (IsCoolingDown) return "";
            if (MinigameCatalog.Get(minigameId) == null) return "";
            return DefaultPrompt;
        }

        /// <summary>Starts the minigame with the world tick as its deterministic seed and starts the cooldown.</summary>
        public void Interact()
        {
            if (MinigameDirector.IsActive) return;
            if (IsCoolingDown) return;

            GameManager gm = GameManager.Instance;
            int seed = (gm != null && gm.State != null) ? (int)(gm.State.tickIndex & 0x7fffffff) : 0;

            if (!MinigameDirector.TryBegin(minigameId, seed)) return;
            _cooldownUntil = Time.unscaledTime + cooldownSeconds;
        }

        private void OnMinigameFinished(MinigameResult result)
        {
            if (!string.Equals(result.DefId, minigameId, StringComparison.Ordinal)) return;
            if (result.Cancelled) return;

            GameManager gm = GameManager.Instance;
            if (result.Success)
            {
                int relief = MinigameRules.HeatRelief(result, heatRelief);
                if (relief > 0) AddHeat(gm, -relief);
                LastRelief = relief;
                LastPenalty = 0;
            }
            else if (applyHeatPenaltyOnFail)
            {
                int pen = Mathf.Min(heatPenaltyMax, Mathf.Max(0, MinigameRules.HeatPenalty(result)));
                if (pen > 0) AddHeat(gm, pen);
                LastPenalty = pen;
                LastRelief = 0;
            }
        }

        /// <summary>Applies a Heat delta to the player's current city through GameManager. Null-safe.</summary>
        private static void AddHeat(GameManager gm, int delta)
        {
            if (gm == null || gm.State == null || gm.State.player == null) return;
            string cityId = gm.State.player.currentCityId;
            if (string.IsNullOrEmpty(cityId)) return;
            if (gm.State.FindCity(cityId) == null) return;
            gm.AddHeat(cityId, delta);
        }
    }
}
