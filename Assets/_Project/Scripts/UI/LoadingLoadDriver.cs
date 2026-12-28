using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.UI
{
    /// <summary>
    /// Drives the shared LoadingPanel from an AsyncOperation (mode A: bar = op.progress, hide on
    /// op.isDone) or from a CityTravelService scene load (mode B: expects SceneManager.sceneLoaded
    /// for the scene key, pseudo-progress to 0.9 over LoadingScreenUI.PseudoProgressSeconds, 20 s
    /// watchdog). Lives on the DontDestroyOnLoad LOADING_Canvas so it outlives the scene load
    /// that destroys the LoadingScreenUI component; destroys itself when finished.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class LoadingLoadDriver : MonoBehaviour
    {
        private UnityEngine.AsyncOperation _op;
        private LoadingPanel _panel;
        private string _expectedScene = "";
        private bool _travelMode;
        private bool _subscribed;
        private bool _done;
        private bool _cancelled;
        private bool _sceneLoaded;
        private float _pseudo;
        private float _watchdog;
        private float _watchdogLimit = LoadingScreenUI.TravelWatchdogSeconds;

        public bool IsTravelMode { get { return _travelMode; } }
        public bool Finished { get { return _done; } }
        public string ExpectedScene { get { return _expectedScene ?? ""; } }

        internal void BeginOp(UnityEngine.AsyncOperation op, LoadingPanel panel)
        {
            _op = op;
            _panel = panel;
            _travelMode = false;
            _done = false;
            _cancelled = false;
            Unsubscribe();
        }

        internal void BeginTravel(string expectedSceneName, LoadingPanel panel, float watchdogSeconds)
        {
            _op = null;
            _panel = panel;
            _travelMode = true;
            _done = false;
            _cancelled = false;
            _sceneLoaded = false;
            _pseudo = 0f;
            _watchdog = 0f;
            _watchdogLimit = watchdogSeconds > 0f ? watchdogSeconds : LoadingScreenUI.TravelWatchdogSeconds;
            _expectedScene = expectedSceneName ?? "";
            if (!_subscribed)
            {
                SceneManager.sceneLoaded += HandleSceneLoaded;
                _subscribed = true;
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_done || _cancelled || !_travelMode) return;
            string name = scene.name ?? "";
            if (name.Length == 0) return;
            if (!string.Equals(name, _expectedScene, StringComparison.OrdinalIgnoreCase)) return;
            _sceneLoaded = true;
        }

        private void Update()
        {
            if (_done || _cancelled) return;
            if (_travelMode)
            {
                UpdateTravel();
                return;
            }
            UnityEngine.AsyncOperation op = _op;
            if (op == null) { Finish(); return; }
            if (op.isDone)
            {
                if (_panel != null) _panel.SetProgress(1f);
                Finish();
                return;
            }
            if (_panel != null) _panel.SetProgress(LoadingScreenFormat.MapAsyncProgress(op.progress));
        }

        private void UpdateTravel()
        {
            float dt = Time.unscaledDeltaTime;
            _watchdog += dt;
            if (_sceneLoaded)
            {
                if (_panel != null) _panel.SetProgress(1f);
                Finish();
                return;
            }
            if (_watchdog >= _watchdogLimit) { Finish(); return; }
            if (_panel != null && _pseudo < 0.9f)
            {
                _pseudo = Mathf.Min(0.9f, _pseudo + dt / Mathf.Max(0.1f, LoadingScreenUI.PseudoProgressSeconds));
                _panel.SetProgress(_pseudo);
            }
        }

        /// <summary>Ends the load now (progress 100%, hide, notify, destroy the driver).</summary>
        public void FinishNow()
        {
            if (_done) return;
            if (_panel != null) _panel.SetProgress(1f);
            Finish();
        }

        /// <summary>Stops driving without touching the panel (replacement / teardown).</summary>
        public void Cancel()
        {
            _cancelled = true;
            _done = true;
            Unsubscribe();
        }

        private void Finish()
        {
            if (_done) return;
            _done = true;
            Unsubscribe();
            if (_panel != null) _panel.SetVisible(false);
            if (LoadingScreenUI.IsActiveDriver(this)) LoadingScreenUI.NotifyDriverFinished(this);
            if (Application.isPlaying) Destroy(this);
            else DestroyImmediate(this);
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            try { SceneManager.sceneLoaded -= HandleSceneLoaded; } catch (Exception) { }
            _subscribed = false;
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }
    }
}
