using System;

namespace Underlord.Core
{
    /// <summary>
    /// Static event bus (plan.html section 07). Engine-free: the Unity-only reset hook lives in
    /// Underlord.Core.CoreRuntimeHooks ([RuntimeInitializeOnLoadMethod(SubsystemRegistration)])
    /// and calls Reset() so stale subscribers never leak between Editor play sessions.
    ///
    /// Signatures (all raised by GameManager only):
    ///   OnCashChanged(int cleanCash, int dirtyCash)
    ///   OnHeatChanged(string cityId, int heat)
    ///   OnRespectChanged(int respect)
    ///   OnTimeChanged(long tickIndex)              // derive day/hour with GameClock
    ///   OnDayRolled(int newDayNumber)             // 1-based day that just began (00:00 tick)
    ///   OnTributeDue(int quota)                    // clean dollars due at this tick
    ///   OnWorldEvent(WorldEvent worldEvent)        // one entry from the event log
    ///   OnXpChanged(int xp, int level)
    ///   OnLevelUp(int newLevel)
    ///   OnStateReplaced()                          // NewGame() or LoadGame(): re-read everything
    ///   OnInteractionPromptChanged(string prompt)  // PlayerInteractor -> HUD prompt text; "" hides it
    ///   OnBottlesChanged(int carriedBottles, int crateBottles)  // player bottle inventory + all crates total
    ///   OnRunEnded(string outcome, string reason)   // "Won" | "Lost" + display reason; raised once when the run ends
    ///   OnIngredientsChanged(string ingredientId, int newCount)  // one ingredient's new count; "" = bulk change (ClearIngredients / state refresh), newCount = total
    ///   OnStoryStepChanged(int stepIndex, string stepId)        // Autonomy Arc step advanced (index into StoryRules.Steps); also raised on NewGame/LoadGame to re-seed the tracker
    ///   OnCrewChanged(string underlingId, int loyalty, int daysUnpaid)  // one crew member's loyalty/unpaid days after a change or a tick; "" = bulk (roster changed by recruit/assign/quit/load — re-read GameManager.Crew)
    ///
    /// UI and Gameplay subscribe in OnEnable and unsubscribe in OnDisable.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<int, int> OnCashChanged;
        public static event Action<string, int> OnHeatChanged;
        public static event Action<int> OnRespectChanged;
        public static event Action<long> OnTimeChanged;
        public static event Action<int> OnDayRolled;
        public static event Action<int> OnTributeDue;
        public static event Action<WorldEvent> OnWorldEvent;
        public static event Action<int, int> OnXpChanged;
        public static event Action<int> OnLevelUp;
        public static event Action OnStateReplaced;
        public static event Action<string> OnInteractionPromptChanged;
        /// <summary>(carriedBottles, crateBottles): player bottle inventory total, and total across every city's back-room crate.</summary>
        public static event Action<int, int> OnBottlesChanged;
        /// <summary>(outcome, reason): outcome is "Won" or "Lost"; reason is PlayerProgress.runOutcomeReason (display text).</summary>
        public static event Action<string, string> OnRunEnded;
        /// <summary>(ingredientId, newCount): new count of one ingredient after an add/consume; ingredientId "" = bulk change, newCount = IngredientTotal.</summary>
        public static event Action<string, int> OnIngredientsChanged;
        /// <summary>(storyStepIndex, stepId): the Autonomy Arc step advanced (StoryRules.Steps[index].Id), raised once per advance and on NewGame/LoadGame to re-seed the tracker. The CH 7 teaser never completes, so index never exceeds StoryRules.MaxStepIndex (12).</summary>
        public static event Action<int, string> OnStoryStepChanged;
        /// <summary>(underlingId, loyalty, daysUnpaid): crew loyalty/unpaid days changed (per member), or underlingId "" = bulk change (recruit, assign, quit, NewGame/LoadGame — re-read GameManager.Crew).</summary>
        public static event Action<string, int, int> OnCrewChanged;
        /// <summary>Phase 3 (v13): the Return track (Charter strips / proofs / heads / leverage) changed — re-read GameManager.ReturnTrack. Raised on changes and once on NewGame/LoadGame.</summary>
        public static event Action OnReturnTrackChanged;
        /// <summary>Phase 3 (v13): the contacts web dossier changed — re-read GameManager.Contacts. Raised on changes and once on NewGame/LoadGame.</summary>
        public static event Action OnContactsChanged;
        /// <summary>Raised when carried boxed furniture stock changes (furnitureId, newCount).</summary>
        public static event Action<string, int> OnFurnitureChanged;
        /// <summary>Raised when furniture is placed on or picked up from a property's interior grid (siteId).</summary>
        public static event Action<string> OnPropertyGridChanged;

        /// <summary>Unsubscribes every listener. Called on SubsystemRegistration (Unity) and in tests.</summary>
        public static void Reset()
        {
            OnCashChanged = null;
            OnHeatChanged = null;
            OnRespectChanged = null;
            OnTimeChanged = null;
            OnDayRolled = null;
            OnTributeDue = null;
            OnWorldEvent = null;
            OnXpChanged = null;
            OnLevelUp = null;
            OnStateReplaced = null;
            OnInteractionPromptChanged = null;
            OnBottlesChanged = null;
            OnRunEnded = null;
            OnIngredientsChanged = null;
            OnStoryStepChanged = null;
            OnFurnitureChanged = null;
            OnPropertyGridChanged = null;
            OnCrewChanged = null;
            OnReturnTrackChanged = null;
            OnContactsChanged = null;
        }

        public static void RaiseCashChanged(int cleanCash, int dirtyCash)
        {
            Action<int, int> handler = OnCashChanged;
            if (handler != null) handler(cleanCash, dirtyCash);
        }

        public static void RaiseHeatChanged(string cityId, int heat)
        {
            Action<string, int> handler = OnHeatChanged;
            if (handler != null) handler(cityId, heat);
        }

        public static void RaiseRespectChanged(int respect)
        {
            Action<int> handler = OnRespectChanged;
            if (handler != null) handler(respect);
        }

        public static void RaiseTimeChanged(long tickIndex)
        {
            Action<long> handler = OnTimeChanged;
            if (handler != null) handler(tickIndex);
        }

        /// <summary>Raises OnReturnTrackChanged (Phase 3: the Charter &amp; Evidence Board changed).</summary>
        public static void RaiseReturnTrackChanged()
        {
            Action handler = OnReturnTrackChanged;
            if (handler != null) handler();
        }

        /// <summary>Raises OnContactsChanged (Phase 3: the contacts web dossier changed).</summary>
        public static void RaiseContactsChanged()
        {
            Action handler = OnContactsChanged;
            if (handler != null) handler();
        }

        public static void RaiseDayRolled(int newDayNumber)
        {
            Action<int> handler = OnDayRolled;
            if (handler != null) handler(newDayNumber);
        }

        public static void RaiseTributeDue(int quota)
        {
            Action<int> handler = OnTributeDue;
            if (handler != null) handler(quota);
        }

        public static void RaiseWorldEvent(WorldEvent worldEvent)
        {
            Action<WorldEvent> handler = OnWorldEvent;
            if (handler != null) handler(worldEvent);
        }

        public static void RaiseXpChanged(int xp, int level)
        {
            Action<int, int> handler = OnXpChanged;
            if (handler != null) handler(xp, level);
        }

        public static void RaiseLevelUp(int newLevel)
        {
            Action<int> handler = OnLevelUp;
            if (handler != null) handler(newLevel);
        }

        public static void RaiseStateReplaced()
        {
            Action handler = OnStateReplaced;
            if (handler != null) handler();
        }

        /// <summary>PlayerInteractor raises the current HUD prompt; pass null or "" to hide the prompt. Does not touch WorldState.</summary>
        public static void RaiseInteractionPrompt(string prompt)
        {
            Action<string> handler = OnInteractionPromptChanged;
            if (handler != null) handler(prompt ?? "");
        }

        /// <summary>Raised when the player's bottle inventory or any city crate total changes (GameManager methods and tick diffs).</summary>
        public static void RaiseBottlesChanged(int carriedBottles, int crateBottles)
        {
            Action<int, int> handler = OnBottlesChanged;
            if (handler != null) handler(carriedBottles, crateBottles);
        }

        /// <summary>Raised once when the run ends ("Won" or "Lost"), and once on load/NewGame refresh if the state is already over.</summary>
        public static void RaiseRunEnded(string outcome, string reason)
        {
            Action<string, string> handler = OnRunEnded;
            if (handler != null) handler(RunOutcomes.Normalise(outcome), reason ?? "");
        }

        /// <summary>Raised when an ingredient is added/consumed (ingredientId, new count), and as a bulk change ("", total) on ClearIngredients / refresh.</summary>
        public static void RaiseIngredientsChanged(string ingredientId, int newCount)
        {
            Action<string, int> handler = OnIngredientsChanged;
            if (handler != null) handler(ingredientId ?? "", newCount);
        }

        /// <summary>Raised when the story step index changes (index into StoryRules.Steps, step id), and on NewGame/LoadGame to re-seed.</summary>
        public static void RaiseStoryStepChanged(int index, string stepId)
        {
            Action<int, string> handler = OnStoryStepChanged;
            if (handler != null) handler(index, stepId ?? "");
        }

        /// <summary>Raised when crew loyalty/unpaid days change (per member), and as a bulk change ("", 0, 0) when the roster changes (recruit/assign/quit/load).</summary>
        public static void RaiseCrewChanged(string underlingId, int loyalty, int daysUnpaid)
        {
            Action<string, int, int> handler = OnCrewChanged;
            if (handler != null) handler(underlingId ?? "", loyalty, daysUnpaid);
        }

        public static void RaiseFurnitureChanged(string furnitureId, int newCount)
        {
            Action<string, int> handler = OnFurnitureChanged;
            if (handler != null) handler(furnitureId ?? "", newCount);
        }

        public static void RaisePropertyGridChanged(string siteId)
        {
            Action<string> handler = OnPropertyGridChanged;
            if (handler != null) handler(siteId ?? "");
        }
    }
}
