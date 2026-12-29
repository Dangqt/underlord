using System.Globalization;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// The Rusty Spur back-room crate (anchor `Spur_BackRoomCrate`; put it on
    /// `Spur_Crate_Prop` with the collider on the Interactable layer). Darlene's 4 bottles/day
    /// land in this city's crate (CityState.crate, Core production at day rollover) once she is
    /// recruited AND assigned to this city - so this interactable also owns the assignment step
    /// (T-047; previously nothing ever called GameManager.TryAssignUnderling).
    ///
    /// Serialized `workerId` (empty = first catalog underlink that produces bottles:
    /// bottlesPerDay &gt; 0 and a productionProductId, which is Darlene in the slice) and `cityId`
    /// (empty = the player's current city).
    ///
    /// Prompt / Interact() per worker state (worker = resolved underling, assignment =
    /// GameManager.FindAssignment(workerId)):
    ///   not recruited (no assignment)  -> crate prompts below; nothing to assign.
    ///   recruited, unassigned ("")     -> "Put &lt;Name&gt; to work in the back room";
    ///                                     Interact() -> TryAssignUnderling(workerId, city).
    ///   assigned to another city       -> "Move &lt;Name&gt; to this back room";
    ///                                     Interact() -> TryAssignUnderling(workerId, city) (Core
    ///                                     moves an underling between cities; e.g. fails with
    ///                                     "city '...' already has underling '...'" when taken).
    ///   assigned to this city          -> "Collect N bottles" / "Collect 1 bottle" /
    ///                                     "Crate empty"; Interact() -> CollectCrate(city) moves
    ///                                     min(crate count, BottleCapacity - BottleCount) bottles
    ///                                     into the carried inventory (front of the crate first,
    ///                                     recipe kept).
    /// A successful assignment sets LastAssigned = true and clears LastError; a refused one sets
    /// LastError to Core's message and leaves the assignment untouched. LastMoved reports the
    /// bottles moved by the last collect. No WorldState field is written here.
    /// </summary>
    public sealed class BackRoomCrateInteractable : MonoBehaviour, IInteractable
    {
        [Tooltip("City whose back-room crate this is. Empty = the player's current city.")]
        [SerializeField] private string cityId = "";

        [Tooltip("Underling id that stocks this crate (e.g. darlene). Empty = the first WorldCatalog underlink that produces bottles (bottlesPerDay > 0 with a productionProductId).")]
        [SerializeField] private string workerId = "";

        /// <summary>Bottles moved into the carried inventory by the last Interact (0 otherwise).</summary>
        public int LastMoved { get; private set; }

        /// <summary>True when the last Interact assigned (or moved) the worker to this city.</summary>
        public bool LastAssigned { get; private set; }

        /// <summary>Why the last Interact did nothing ("" after a successful collect or assignment).</summary>
        public string LastError { get; private set; } = "";

        public string GetPromptText()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null || manager.Catalog == null) return "";

            string city = ResolveCity(manager.State);
            string worker;
            UnderlinkData def;
            UnderlingAssignment assignment;
            if (NeedsAssignment(manager, city, out worker, out def, out assignment))
            {
                string name = WorkerName(worker, def);
                return string.IsNullOrEmpty(assignment.cityId)
                    ? "Put " + name + " to work in the back room"
                    : "Move " + name + " to this back room";
            }

            int count = manager.CrateBottleCount(city);
            if (count <= 0) return "Crate empty";
            if (count == 1) return "Collect 1 bottle";
            return "Collect " + count.ToString(CultureInfo.InvariantCulture) + " bottles";
        }

        public void Interact()
        {
            LastMoved = 0;
            LastAssigned = false;
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.State == null || manager.State.player == null || manager.Catalog == null)
            {
                LastError = "no active game";
                return;
            }

            string city = ResolveCity(manager.State);
            string worker;
            UnderlinkData def;
            UnderlingAssignment assignment;
            if (NeedsAssignment(manager, city, out worker, out def, out assignment))
            {
                CoreResult assigned = manager.TryAssignUnderling(worker, city);
                if (!assigned.success)
                {
                    LastError = string.IsNullOrEmpty(assigned.error) ? "could not assign worker" : assigned.error;
                    return;
                }
                LastAssigned = true;
                LastError = "";
                return;
            }

            if (manager.CrateBottleCount(city) <= 0)
            {
                LastError = "crate is empty";
                return;
            }

            int capacity = manager.BottleCapacity;
            if (manager.BottleCount >= capacity)
            {
                LastError = "bottle capacity reached (" + capacity.ToString(CultureInfo.InvariantCulture) + ")";
                return;
            }

            int moved = manager.CollectCrate(city);
            LastMoved = moved;
            if (moved <= 0)
            {
                LastError = "nothing collected";
                return;
            }
            LastError = "";
            GameEvents.RaiseInteractionPrompt("Stocked up: collected " + moved.ToString(CultureInfo.InvariantCulture) + (moved == 1 ? " bottle" : " bottles") + "!");
        }

        /// <summary>
        /// True when the resolved worker is recruited but not assigned to this city (unassigned
        /// "" or assigned elsewhere), i.e. the next Interact should (re)assign the worker here.
        /// </summary>
        private bool NeedsAssignment(GameManager manager, string city, out string worker, out UnderlinkData def, out UnderlingAssignment assignment)
        {
            worker = ResolveWorkerId(manager.Catalog);
            def = null;
            assignment = null;
            if (string.IsNullOrEmpty(worker)) return false;
            def = manager.Catalog.FindUnderlink(worker);
            assignment = manager.FindAssignment(worker);
            return assignment != null && assignment.cityId != city;
        }

        private string ResolveWorkerId(WorldCatalog catalog)
        {
            if (catalog == null) return "";
            if (!string.IsNullOrEmpty(workerId))
            {
                return catalog.FindUnderlink(workerId) != null ? workerId : "";
            }
            if (catalog.underlinks == null) return "";
            for (int i = 0; i < catalog.underlinks.Count; i++)
            {
                UnderlinkData underlink = catalog.underlinks[i];
                if (underlink != null && !string.IsNullOrEmpty(underlink.id) && underlink.bottlesPerDay > 0 && !string.IsNullOrEmpty(underlink.productionProductId))
                {
                    return underlink.id;
                }
            }
            return "";
        }

        private static string WorkerName(string worker, UnderlinkData def)
        {
            if (def != null && !string.IsNullOrEmpty(def.displayName)) return def.displayName;
            return string.IsNullOrEmpty(worker) ? "worker" : worker;
        }

        private string ResolveCity(WorldState state)
        {
            if (!string.IsNullOrEmpty(cityId)) return cityId;
            return state != null && state.player != null && state.player.currentCityId != null ? state.player.currentCityId : "";
        }
    }
}
