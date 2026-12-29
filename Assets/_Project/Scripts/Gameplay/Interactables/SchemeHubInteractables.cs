using System;
using System.Reflection;
using Underlord.Core;
using UnityEngine;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Storefront Supply &amp; Sale Counter placed inside each scheme's dedicated shop
    /// (Grow Op, Pack Shop, Vape Lounge, Chop Shop, Shroom Cellar, Kitchen Lab, Press Room).
    /// Pressing [E] opens SchemeStoreUI for that scheme's supplies and direct product sales.
    /// </summary>
    public sealed class SchemeStoreCounterInteractable : MonoBehaviour, IInteractable
    {
        private string _shopTitle = "Scheme Store";
        private string _productId = "herb";
        private string _siteId = "";

        public void Configure(string shopTitle, string productId, string siteId)
        {
            _shopTitle = string.IsNullOrEmpty(shopTitle) ? "Scheme Store" : shopTitle;
            _productId = string.IsNullOrEmpty(productId) ? "herb" : productId;
            _siteId = siteId ?? "";
        }

        public string GetPromptText()
        {
            if (MinigameDirector.IsActive) return "";
            return _shopTitle + " — Buy & Sell";
        }

        public void Interact()
        {
            if (MinigameDirector.IsActive) return;
            try
            {
                MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
                if (all == null) return;
                for (int i = 0; i < all.Length; i++)
                {
                    MonoBehaviour mb = all[i];
                    if (mb == null || mb.GetType().FullName != "Underlord.UI.SchemeStoreUI") continue;
                    MethodInfo open = mb.GetType().GetMethod("OpenForScheme", BindingFlags.Instance | BindingFlags.Public,
                        null, new[] { typeof(string), typeof(string), typeof(string) }, null);
                    if (open != null)
                    {
                        open.Invoke(mb, new object[] { _shopTitle, _productId, _siteId });
                        return;
                    }
                }
            }
            catch (Exception)
            {
            }
        }
    }

    /// <summary>
    /// Dedicated Process Bench placed inside each scheme's shop so every scheme has its own
    /// Schedule I Prepare -&gt; Make -&gt; Mix crafting station pre-selected to that scheme's product.
    /// </summary>
    public sealed class SchemeProcessBenchInteractable : MonoBehaviour, IInteractable
    {
        private string _benchTitle = "Process Bench";
        private string _productId = "herb";

        public void Configure(string benchTitle, string productId)
        {
            _benchTitle = string.IsNullOrEmpty(benchTitle) ? "Process Bench" : benchTitle;
            _productId = string.IsNullOrEmpty(productId) ? "herb" : productId;
        }

        public string GetPromptText()
        {
            if (MinigameDirector.IsActive) return "";
            return _benchTitle + " (Prepare → Make → Mix)";
        }

        public void Interact()
        {
            if (MinigameDirector.IsActive) return;
            try
            {
                MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
                if (all == null) return;
                for (int i = 0; i < all.Length; i++)
                {
                    MonoBehaviour mb = all[i];
                    if (mb == null || mb.GetType().FullName != "Underlord.UI.ScheduleCraftingWorkbench") continue;
                    MethodInfo open = mb.GetType().GetMethod("OpenForProduct", BindingFlags.Instance | BindingFlags.Public,
                        null, new[] { typeof(string) }, null);
                    if (open != null)
                    {
                        open.Invoke(mb, new object[] { _productId });
                        return;
                    }
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
