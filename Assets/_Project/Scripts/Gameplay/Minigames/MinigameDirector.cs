using System;
using Underlord.Core.Minigames;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Static gameplay bridge for the 28 template minigames (T-069): world interactables call
    /// <see cref="TryBegin"/> to start one, the runtime presenter (Underlord.UI.MinigameTemplateHud)
    /// subscribes to <see cref="Started"/>, drives the engine and calls <see cref="SubmitResult"/>
    /// when it finishes (or <see cref="Cancel"/> on ESC). Holds only the in-flight
    /// <see cref="IMinigame"/> instance — no game state, no money, no Heat; effects are applied by
    /// whoever listens to <see cref="Finished"/> (through GameManager).
    ///
    /// At most one minigame is active at a time: TryBegin returns false while one is running.
    /// PlayerInteractor and every minigame-triggering interactable stay inert while
    /// <see cref="IsActive"/> is true.
    ///
    /// Subscriber exceptions: each Started / Finished handler is invoked in its own try/catch and
    /// any exception is logged with Debug.LogException, so one broken listener can never stop the
    /// others or leave the director stuck mid-submit (Active is cleared before Finished fires).
    /// </summary>
    public static class MinigameDirector
    {
        private static IMinigame _active;
        private static bool _defMismatchWarned;
        private static MinigameResult _lastResult;

        /// <summary>True while a minigame run is in flight (started and not yet submitted/cancelled).</summary>
        public static bool IsActive { get { return _active != null; } }

        /// <summary>The in-flight minigame engine, or null when idle.</summary>
        public static IMinigame Active { get { return _active; } }

        /// <summary>Result of the most recently submitted run (default before the first one / after ResetForTests).</summary>
        public static MinigameResult LastResult { get { return _lastResult; } }

        /// <summary>Raised after TryBegin accepted a def, with the begun engine. Not raised for a rejected TryBegin.</summary>
        public static event Action<IMinigame> Started;

        /// <summary>Raised once per run after SubmitResult accepted the result and cleared Active.</summary>
        public static event Action<MinigameResult> Finished;

        /// <summary>
        /// Starts the catalogue minigame <paramref name="defId"/> with a deterministic <paramref name="seed"/>.
        /// Returns false (and raises nothing) when a minigame is already active or the id is not in
        /// <see cref="MinigameCatalog"/>.
        /// </summary>
        public static bool TryBegin(string defId, int seed = 0)
        {
            if (_active != null) return false;

            MinigameDef def = MinigameCatalog.Get(defId);
            if (def == null) return false;

            IMinigame game;
            try
            {
                game = MinigameFactory.Create(def);
                if (game == null) return false;
                game.Begin(def, seed);
            }
            catch (Exception e)
            {
                // Never leave a half-built engine behind as Active.
                Debug.LogException(e);
                return false;
            }

            _active = game;
            _defMismatchWarned = false;
            _lastResult = default(MinigameResult);
            InvokeStarted(game);
            return true;
        }

        /// <summary>
        /// Called by the presenter when the engine finished (or was cancelled: result.Cancelled).
        /// Ignored when nothing is active (so a double submit is a no-op). A result whose DefId
        /// does not match the active def logs one warning per run and is still accepted (the
        /// presenter's engine finished; refusing it would leave the game stuck). Clears Active
        /// before raising <see cref="Finished"/>.
        /// </summary>
        public static void SubmitResult(MinigameResult result)
        {
            IMinigame active = _active;
            if (active == null) return;

            string activeId = active.Def != null ? (active.Def.Id ?? "") : "";
            string resultId = result.DefId ?? "";
            if (!string.Equals(resultId, activeId, StringComparison.Ordinal) && !_defMismatchWarned)
            {
                _defMismatchWarned = true;
                Debug.LogWarning("MinigameDirector: submitted result for '" + resultId + "' while '" + activeId + "' was active; accepting it anyway.");
            }

            _active = null;
            _lastResult = result;
            InvokeFinished(result);
        }

        /// <summary>Cancels the active run (presenter ESC path) and submits its cancelled result. No-op when idle.</summary>
        public static void Cancel()
        {
            IMinigame active = _active;
            if (active == null) return;
            active.Cancel();
            SubmitResult(active.Result);
        }

        /// <summary>Clears Active, LastResult and all subscribers. Tests only (also used between test runs).</summary>
        public static void ResetForTests()
        {
            _active = null;
            _defMismatchWarned = false;
            _lastResult = default(MinigameResult);
            Started = null;
            Finished = null;
        }

        private static void InvokeStarted(IMinigame game)
        {
            Action<IMinigame> handlers = Started;
            if (handlers == null) return;
            Delegate[] list = handlers.GetInvocationList();
            for (int i = 0; i < list.Length; i++)
            {
                try
                {
                    ((Action<IMinigame>)list[i])(game);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }

        private static void InvokeFinished(MinigameResult result)
        {
            Action<MinigameResult> handlers = Finished;
            if (handlers == null) return;
            Delegate[] list = handlers.GetInvocationList();
            for (int i = 0; i < list.Length; i++)
            {
                try
                {
                    ((Action<MinigameResult>)list[i])(result);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }
    }
}
