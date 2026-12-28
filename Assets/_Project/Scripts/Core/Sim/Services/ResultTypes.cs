using System;

namespace Underlord.Core
{
    /// <summary>Simple success/error result for GameManager operations that move no money data.</summary>
    public struct CoreResult
    {
        public bool success;
        public string error;

        public static CoreResult Ok()
        {
            CoreResult r = new CoreResult();
            r.success = true;
            r.error = "";
            return r;
        }

        public static CoreResult Fail(string error)
        {
            CoreResult r = new CoreResult();
            r.success = false;
            r.error = error ?? "failed";
            return r;
        }
    }

    /// <summary>Outcome of GameManager.TryDrive (System 9, T-01).</summary>
    public sealed class DriveResult
    {
        public bool success;
        public string error = "";
        public string vehicleId = "";
        public string fromCityId = "";
        public string toCityId = "";
        public int travelTicks;            // the walking Travel() ticks for the hop
        public int ticksAdvanced;          // auto-drive ticks actually advanced (÷ divisor, min 1)
        public int fuelUsed;
        public int fuelLeft;
        /// <summary>True when VehicleRules.CheckpointInterrupt rolled true — the runtime may interrupt the drive with a vehicle search.</summary>
        public bool checkpointInterrupt;
    }

    /// <summary>Outcome of GameManager.Sell.</summary>
    public sealed class SaleResult
    {
        public bool success;
        public string error = "";
        public int price;              // price computed by MixCalculator for this bottle
        public int paid;               // dirty dollars actually added (after the dirty cap)
        public int dirtyCash;
        public int cleanCash;
        public int xpAwarded;
        public int level;
        public bool firstSaleOfRecipe;
        public float quality;
        public string dominantIngredientId = "";
        public string dominantEffectId = "";
        /// <summary>MixCalculator price before the market modifier and connector bonus (L6).</summary>
        public int basePrice;
        /// <summary>The city's market demand modifier applied to this sale (1.0 neutral; L6).</summary>
        public float marketModifier = 1f;
        /// <summary>L6: the product is legendCapable and the batch quality reached legendThreshold (+25% value).</summary>
        public bool isLegend;
        /// <summary>L6: crazeWeight of the mutation that fired (0 when none).</summary>
        public float crazeWeight;
        /// <summary>L6: effect the bottle carries after mutation resolution (mutationEffectId when mutated, else dominantEffectId).</summary>
        public string resolvedEffectId = "";
    }

    /// <summary>Outcome of GameManager.ApplyDialogueOption.</summary>
    public sealed class DialogueResult
    {
        public bool success;
        public string error = "";
        public DialogueAction action;
        public string nextId = "";
        public int cashDelta;
        public int respectDelta;
        public int heatDelta;
        /// <summary>True when the option's action ran (RecruitWorker, BuyBusiness, End) or was None.</summary>
        public bool actionExecuted;
    }
}
