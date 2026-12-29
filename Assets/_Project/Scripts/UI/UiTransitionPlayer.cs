using UnityEngine;

namespace Underlord.UI
{
    /// <summary>
    /// Per-panel transition ticker (added lazily by UiTransition.Show). Runs only while the 0.16 s
    /// open transition plays (Update disables itself at the finish; OnDisable while playing resets
    /// alpha 1 / base scale).
    /// </summary>
    public sealed class UiTransitionPlayer : MonoBehaviour
    {
        private CanvasGroup _group;
        private Transform _card;
        private Vector3 _cardBaseScale = Vector3.one;
        private bool _baseCaptured;
        private float _elapsed;
        private bool _playing;

        /// <summary>True while the open transition is running.</summary>
        public bool Playing { get { return _playing; } }

        /// <summary>Unscaled seconds elapsed in the current transition.</summary>
        public float Elapsed { get { return _elapsed; } }

        /// <summary>Starts (or restarts) the open transition on `group` (alpha) and `card` (scale, optional).</summary>
        public void Begin(CanvasGroup group, Transform card)
        {
            _group = group;
            if (!ReferenceEquals(_card, card) || !_baseCaptured)
            {
                _card = card;
                _cardBaseScale = card != null ? card.localScale : Vector3.one;
                _baseCaptured = true;
            }
            _elapsed = 0f;
            _playing = true;
            enabled = true;
            Apply();
        }

        /// <summary>Stops the transition and restores alpha 1, the card's base scale and raycast / interactable on.</summary>
        public void Stop()
        {
            _playing = false;
            _elapsed = 0f;
            enabled = false;
            if (_group != null)
            {
                _group.alpha = UiTransitionFormat.AlphaTo;
                _group.blocksRaycasts = true;
                _group.interactable = true;
            }
            if (_card != null) _card.localScale = _cardBaseScale;
        }

        private void OnDisable()
        {
            if (_playing) Stop();
        }

        private void Update()
        {
            if (!_playing)
            {
                enabled = false;
                return;
            }
            _elapsed += Time.unscaledDeltaTime;
            if (UiTransitionFormat.Finished(_elapsed, UiTransitionFormat.FadeSeconds))
            {
                _elapsed = UiTransitionFormat.FadeSeconds;
                _playing = false;
                enabled = false;
                if (_group != null)
                {
                    _group.alpha = UiTransitionFormat.AlphaTo;
                    _group.blocksRaycasts = true;
                    _group.interactable = true;
                }
                if (_card != null) _card.localScale = _cardBaseScale;
                return;
            }
            Apply();
        }

        private void Apply()
        {
            if (_group != null)
            {
                _group.alpha = UiTransitionFormat.AlphaAt(_elapsed, UiTransitionFormat.FadeSeconds);
                _group.blocksRaycasts = true;
                _group.interactable = true;
            }
            if (_card != null)
            {
                float s = UiTransitionFormat.ScaleAt(_elapsed, UiTransitionFormat.FadeSeconds);
                _card.localScale = new Vector3(_cardBaseScale.x * s, _cardBaseScale.y * s, _cardBaseScale.z);
            }
        }
    }
}
