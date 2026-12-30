using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using Underlord.Core;
using Underlord.Gameplay;

namespace Underlord.UI
{
    /// <summary>
    /// Headless / scripted simulation mode for the built player (no window, no Editor, no PlayMode runner).
    ///
    ///   UNDERLORD -batchmode -nographics -ulsim &lt;script.sim&gt; [-ulout &lt;out.txt&gt;] [-ulmute]
    ///   or env UL_SIM=&lt;script.sim&gt; (UL_OUT=&lt;out.txt&gt;, UL_MUTE=1)
    ///
    /// When neither -ulsim/UL_SIM nor -ulmute/UL_MUTE is present the bootstrap does nothing at all and
    /// normal windowed play is untouched.
    ///
    /// With a script: after the start scene (City_Ashford) is loaded, dismiss the title, NewGame(),
    /// freeze the real-time clock drivers (CoreTickDriver, WorldTicker) and MixStationInput so time only
    /// moves on `tick` / `sleep`, mute the session audio, and then play the script command by command.
    /// Every command prints one or more result lines `[n] cmd ... → ...` (or `[n] FAIL ...`) to the output
    /// file (flushed per line) and to the Unity log with a "[ULSIM] " prefix. The `state` command prints a
    /// single machine-readable JSON line. The run ends with `DONE ok commands=N failed=M` (or
    /// `DONE aborted ...`) and Application.Quit(0 / 1).
    ///
    /// The commands drive the REAL wired game: PlayerInteractor's 3 m raycast on the Interactable layer
    /// (teleport to the documented standing anchors + measured yaw/pitch), ShopCounterInteractable →
    /// VendorScreenUI (grid / page / bulk / select / buy / close through its HandleKey / API), MixStation
    /// (SetPourHeld / Interact add ingredient / BeginShake / LockShakeAt(0.5) / Interact collect),
    /// SalePoint.Sold from the real CustomerSpawner cadence + CustomerBrain NavMesh walk, BedInteractable
    /// → GameManager.Sleep → SleepSummaryUI.Close. No Core state is written directly; everything goes
    /// through the real components / GameManager.
    ///
    /// Audio: a sim run is ALWAYS silent (AudioListener.pause = true, AudioListener.volume = 0, every
    /// AudioSource muted, re-applied after scene loads and on every command). `-ulmute` / UL_MUTE=1 mutes
    /// any run (windowed included) for the whole session. Plain UnityEngine audio API only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeadlessSimRunner : MonoBehaviour
    {
        // ------------------------------------------------------------------ command line / env

        private const string SimArg = "-ulsim";
        private const string OutArg = "-ulout";
        private const string MuteArg = "-ulmute";
        private const string SimEnv = "UL_SIM";
        private const string OutEnv = "UL_OUT";
        private const string MuteEnv = "UL_MUTE";

        // ------------------------------------------------------------------ measured standing anchors
        // docs/playtest/agent-run.md (AgentPlaythroughPlayModeTests): stand + look that makes the real
        // PlayerInteractor 3 m raycast hit the station collider on the Interactable layer.

        // ASHFORD COMPACT LAYOUT v5 (2026-12-30, docs/team/ashford-compact-v5-lod-nav.md §A): measured anchors translated
        // by the v5 cluster deltas (translation-only relocation, see BaseTownRework; row_a -25, +3.0; motel -23, -3.0):
        //   row_a (-25, +3.0): HardwareCounter (21, 15.1), Still_Interactable (7.2, 15.0), SaleCounter (old Spur) (-4, 19.3)
        //   motel (-23, -3.0): Bed (motel room) (19.4, 51.6)
        // Yaw / pitch hints are unchanged (pure translation).
        private static readonly Vector3 CounterAnchor = new Vector3(21f, 0.10f, 15.1f);      // row_a (-25,+3.0) · yaw 180.0 pitch +14 → HardwareCounter 1.86 m
        private static readonly Vector3 StillAnchor = new Vector3(7.2f, 0.10f, 15.0f);      // row_a (-25,+3.0) · yaw 92.9  pitch 0   → Still_Interactable 0.55 m
        private static readonly Vector3 TillAnchor = new Vector3(-4f, 0.13f, 19.3f);        // row_a (-25,+3.0) · yaw 180.0 pitch +16 → SaleCounter 1.56 m
        private static readonly Vector3 BedAnchor = new Vector3(19.4f, 0.13f, 51.6f);       // motel (-23,-3.0) · yaw 265.6 pitch +18 → Bed 2.94 m

        private const float CounterYaw = 180.0f, CounterPitch = 14.0f;
        private const float StillYaw = 92.9f, StillPitch = 0.0f;
        private const float TillYaw = 180.0f, TillPitch = 16.0f;
        private const float BedYaw = 265.6f, BedPitch = 18.0f;

        private const float BootTimeoutSec = 15f;
        private const float PourTimeoutSec = 4f;
        private const float DefaultServeTimeoutSec = 60f;
        private const float DefaultWaitScreenTimeoutSec = 10f;
        private const float InteractRayLength = 3f;

        // ------------------------------------------------------------------ static mute session state

        private static bool _keepMuted;
        private static bool _muteHooked;

        // ------------------------------------------------------------------ runner state

        private string _scriptPath = "";
        private string _outputPath = "";
        private bool _muteFlag;
        private StreamWriter _writer;
        private string[] _scriptLines;
        private string _abort;
        private bool _bootFailed;
        private int _cmdIndex;
        private int _failed;
        private bool _cmdFailed;

        private GameManager _gm;
        private PlayerController _player;
        private PlayerInteractor _interactor;
        private CharacterController _controller;
        private Camera _view;
        private VendorScreenUI _vendor;
        private HotbarHudUI _hotbar;
        private ShopCounterInteractable _shop;
        private MixStation _station;
        private SaleCounterInteractable _till;
        private SalePoint _salePoint;
        private CustomerSpawner _spawner;
        private BedInteractable _bed;
        private TitleScreenUI _title;

        private Vector3 _spawnAnchor;
        private float _spawnYaw;
        private float _yaw;
        private float _pitch;

        /// <summary>State captured right before the most recent `interact` (used by `sleep` for before→after).</summary>
        private sealed class PreInteract
        {
            public bool set;
            public bool wasBed;
            public bool wasShop;
            public bool wasTill;
            public long tick;
            public int day;
            public int hour;
            public int clean;
            public int dirty;
            public int bottles;
            public string target;
        }

        private PreInteract _preInteract;

        // =========================================================================================
        // Bootstrap (AfterSceneLoad): do nothing unless -ulsim / UL_SIM or -ulmute / UL_MUTE
        // =========================================================================================

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                string simArg = ArgValue(args, SimArg);
                bool hasSimFlag = simArg != null;
                if (hasSimFlag && string.IsNullOrWhiteSpace(simArg))
                {
                    Debug.LogError("[ULSIM] " + SimArg + " needs a script path (usage: " + SimArg + " <script.sim> [" + OutArg + " <out.txt>])");
                    return;
                }

                string envSim = CleanPath(Environment.GetEnvironmentVariable(SimEnv));
                bool hasEnvSim = !string.IsNullOrEmpty(envSim);
                bool sim = hasSimFlag || hasEnvSim;

                string muteEnv = Environment.GetEnvironmentVariable(MuteEnv);
                bool muteFlag = HasFlag(args, MuteArg) || EnvIsTrue(muteEnv);

                if (!sim && !muteFlag) return; // normal windowed play: untouched

                HookMute();

                if (!sim)
                {
                    // -ulmute / UL_MUTE=1 only: mute this session (windowed runs included), stay out of the way.
                    int muted = MuteNow();
                    Debug.Log("[ULSIM] mute active (" + MuteArg + "/" + MuteEnv + "=" + (muteEnv ?? "") + "): AudioListener.pause=true AudioListener.volume=0 AudioSources muted=" + muted);
                    return;
                }

                string scriptPath = hasSimFlag ? CleanPath(simArg) : envSim;
                string outArg = ArgValue(args, OutArg);
                string outPath = !string.IsNullOrWhiteSpace(outArg) ? CleanPath(outArg) : CleanPath(Environment.GetEnvironmentVariable(OutEnv));

                string scriptFull = Path.GetFullPath(scriptPath);
                string outFull = string.IsNullOrEmpty(outPath) ? Path.GetFullPath(scriptFull + ".out.txt") : Path.GetFullPath(outPath);

                GameObject go = new GameObject("HeadlessSimRunner");
                UnityEngine.Object.DontDestroyOnLoad(go);
                HeadlessSimRunner runner = go.AddComponent<HeadlessSimRunner>();
                runner._scriptPath = scriptFull;
                runner._outputPath = outFull;
                runner._muteFlag = muteFlag;
                runner.StartCoroutine(runner.Run());
            }
            catch (Exception e)
            {
                Debug.LogError("[ULSIM] bootstrap failed: " + e.GetType().Name + " " + e.Message);
            }
        }

        // ------------------------------------------------------------------ arg / env helpers

        private static string CleanPath(string value)
        {
            if (value == null) return null;
            string s = value.Trim();
            if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"') s = s.Substring(1, s.Length - 2).Trim();
            return s;
        }

        private static bool HasFlag(string[] args, string name)
        {
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i] ?? "", name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>Value of `-name value` or `-name=value`; null when the flag is absent, "" when it has no value.</summary>
        private static string ArgValue(string[] args, string name)
        {
            if (args == null) return null;
            string prefix = name + "=";
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i] ?? "";
                if (string.Equals(a, name, StringComparison.OrdinalIgnoreCase))
                {
                    if (i + 1 < args.Length)
                    {
                        string next = args[i + 1] ?? "";
                        if (next.Length > 0 && !(next.Length > 1 && next[0] == '-')) return next;
                    }
                    return "";
                }
                if (a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return a.Substring(prefix.Length);
            }
            return null;
        }

        private static bool EnvIsTrue(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            string v = value.Trim().ToLowerInvariant();
            return v == "1" || v == "true" || v == "yes" || v == "on";
        }

        // ------------------------------------------------------------------ audio mute (plain UnityEngine audio)

        private static void HookMute()
        {
            _keepMuted = true;
            if (_muteHooked) return;
            _muteHooked = true;
            try
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
                SceneManager.sceneLoaded += HandleSceneLoaded;
            }
            catch (Exception)
            {
                // best effort
            }
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!_keepMuted) return;
            try { MuteNow(); } catch (Exception) { }
        }

        /// <summary>AudioListener off + every AudioSource in loaded scenes muted. Returns how many AudioSources were found (and muted). Never throws.</summary>
        private static int MuteNow()
        {
            int muted = 0;
            try { AudioListener.pause = true; } catch (Exception) { }
            try { AudioListener.volume = 0f; } catch (Exception) { }
            try
            {
                AudioSource[] sources = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include);
                if (sources != null)
                {
                    for (int i = 0; i < sources.Length; i++)
                    {
                        AudioSource s = sources[i];
                        if (s == null) continue;
                        try { s.mute = true; muted++; } catch (Exception) { }
                    }
                }
            }
            catch (Exception)
            {
                // audio API unavailable: listener flags above still keep the session silent
            }
            return muted;
        }

        // =========================================================================================
        // Output
        // =========================================================================================

        private string Prefix { get { return "[" + _cmdIndex.ToString(CultureInfo.InvariantCulture) + "] "; } }

        private void WriteLine(string line)
        {
            string text = line ?? "";
            try { Debug.Log("[ULSIM] " + text); } catch (Exception) { }
            if (_writer == null) return;
            try
            {
                _writer.WriteLine(text);
                _writer.Flush();
            }
            catch (Exception)
            {
                // output file problems must never kill the run
            }
        }

        private void Fail(string message)
        {
            _cmdFailed = true;
            WriteLine(Prefix + "FAIL " + OneLine(message));
        }

        private void OpenOutput()
        {
            try
            {
                string dir = Path.GetDirectoryName(_outputPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(_outputPath, ""); // truncate: one run = one fresh output file
                FileStream fs = new FileStream(_outputPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                _writer = new StreamWriter(fs, new UTF8Encoding(false));
                _writer.AutoFlush = true;
            }
            catch (Exception e)
            {
                _writer = null;
                Debug.LogError("[ULSIM] cannot open output file '" + _outputPath + "': " + e.GetType().Name + " " + e.Message);
            }
        }

        private void CloseOutput()
        {
            if (_writer == null) return;
            try { _writer.Flush(); _writer.Dispose(); } catch (Exception) { }
            _writer = null;
        }

        private void Quit(int code)
        {
            CloseOutput();
            try { Debug.Log("[ULSIM] quit code=" + code.ToString(CultureInfo.InvariantCulture)); } catch (Exception) { }
            Application.Quit(code);
        }

        // =========================================================================================
        // Run loop
        // =========================================================================================

        private void LoadScript()
        {
            try
            {
                if (!File.Exists(_scriptPath))
                {
                    _abort = "script file missing: " + _scriptPath;
                    return;
                }
                _scriptLines = File.ReadAllLines(_scriptPath);
            }
            catch (Exception e)
            {
                _abort = "could not read script '" + _scriptPath + "': " + e.GetType().Name + " " + e.Message;
            }
        }

        private IEnumerator Run()
        {
            LoadScript();
            OpenOutput();
            if (_abort != null)
            {
                WriteLine("FAIL " + _abort);
                WriteLine("DONE aborted script");
                Quit(1);
                yield break;
            }

            IEnumerator boot = Boot();
            while (true)
            {
                bool moved;
                try { moved = boot.MoveNext(); }
                catch (Exception ex)
                {
                    _bootFailed = true;
                    WriteLine("FAIL boot exception: " + ex.GetType().Name + " " + OneLine(ex.Message));
                    break;
                }
                if (!moved) break;
                yield return boot.Current;
            }

            if (_bootFailed)
            {
                WriteLine("DONE aborted boot");
                Quit(1);
                yield break;
            }

            string[] lines = _scriptLines ?? new string[0];
            for (int li = 0; li < lines.Length; li++)
            {
                string raw = (lines[li] ?? "").Trim();
                if (raw.Length == 0 || raw[0] == '#') continue;

                string cmd, rest;
                string[] args;
                SplitCommand(raw, out cmd, out rest, out args);

                _cmdIndex++;
                _cmdFailed = false;

                if (cmd == "quit")
                {
                    WriteLine(Prefix + "quit → stop");
                    break;
                }

                IEnumerator step = Execute(cmd, rest, args);
                while (true)
                {
                    bool moved;
                    try { moved = step.MoveNext(); }
                    catch (Exception ex)
                    {
                        Fail(cmd + " exception: " + ex.GetType().Name + " " + OneLine(ex.Message));
                        break;
                    }
                    if (!moved) break;
                    yield return step.Current;
                }

                if (_cmdFailed) _failed++;
                if (_keepMuted) MuteNow(); // keep audio muted for the whole run
            }

            WriteLine("DONE ok commands=" + _cmdIndex.ToString(CultureInfo.InvariantCulture) + " failed=" + _failed.ToString(CultureInfo.InvariantCulture));
            Quit(0);
        }

        private static void SplitCommand(string raw, out string cmd, out string rest, out string[] args)
        {
            int sp = -1;
            for (int i = 0; i < raw.Length; i++)
            {
                if (raw[i] == ' ' || raw[i] == '\t') { sp = i; break; }
            }
            if (sp < 0)
            {
                cmd = raw.ToLowerInvariant();
                rest = "";
                args = new string[0];
                return;
            }
            cmd = raw.Substring(0, sp).ToLowerInvariant();
            rest = raw.Substring(sp + 1).Trim();
            args = rest.Length == 0 ? new string[0] : rest.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        }

        // =========================================================================================
        // Boot
        // =========================================================================================

        private IEnumerator Boot()
        {
            float deadline = Time.realtimeSinceStartup + BootTimeoutSec;
            while (Time.realtimeSinceStartup < deadline)
            {
                _gm = GameManager.Instance;
                _player = FindFirst<PlayerController>();
                if (_gm != null && _gm.Config != null && _gm.Catalog != null && _player != null) break;
                yield return null;
            }
            if (_gm == null || _gm.Config == null || _gm.Catalog == null || _player == null)
            {
                _bootFailed = true;
                WriteLine("FAIL boot timeout after " + F1(BootTimeoutSec) + "s: gm=" + (_gm != null) + " config=" + (_gm != null && _gm.Config != null) + " catalog=" + (_gm != null && _gm.Catalog != null) + " player=" + (_player != null));
                yield break;
            }

            // let Start() run on the scene objects (the title shows there) before we dismiss it
            yield return null;
            yield return null;

            // batch mode already skips the boot splash; skip it defensively BEFORE touching the title
            // (BootSplashUI.Skip() re-shows a hidden title, so the title dismiss must come last)
            bool skipSplash = false;
            try { skipSplash = BootSplashUI.Instance != null && BootSplashUI.Instance.IsVisible; } catch (Exception) { }
            if (skipSplash)
            {
                try { BootSplashUI.Instance.Skip(); } catch (Exception) { }
                yield return null;
                yield return null;
            }

            string titleState = "missing";
            _title = FindFirstIncludingInactive<TitleScreenUI>();
            if (_title != null)
            {
                if (_title.IsVisible)
                {
                    _title.Dismiss();
                    titleState = "dismissed";
                }
                else
                {
                    titleState = "not-visible";
                }
            }

            yield return null;
            yield return null;

            // deterministic clock: no timed ticks, time only moves on `tick` / `sleep`
            int driverCount = 0;
            CoreTickDriver[] drivers = FindAll<CoreTickDriver>();
            for (int i = 0; i < drivers.Length; i++)
            {
                if (drivers[i] == null) continue;
                drivers[i].enabled = false;
                driverCount++;
            }
            int tickerCount = 0;
            WorldTicker[] tickers = FindAll<WorldTicker>();
            for (int i = 0; i < tickers.Length; i++)
            {
                if (tickers[i] == null) continue;
                tickers[i].enabled = false;
                tickerCount++;
            }
            int mixInputCount = 0;
            MixStationInput[] mixInputs = FindAll<MixStationInput>();
            for (int i = 0; i < mixInputs.Length; i++)
            {
                if (mixInputs[i] == null) continue;
                mixInputs[i].enabled = false;
                mixInputCount++;
            }

            // the title was a LiveOverlay screen: time must flow again after Dismiss
            bool fixedTimeScale = false;
            if (Time.timeScale <= 0.001f)
            {
                Time.timeScale = 1f;
                fixedTimeScale = true;
            }

            _gm.NewGame(); // fresh run; the character-select screen is skipped

            _controller = _player.GetComponent<CharacterController>();
            _interactor = _player.GetComponent<PlayerInteractor>();
            _view = _player.GetComponentInChildren<Camera>(true);
            _vendor = FindFirst<VendorScreenUI>();
            _hotbar = FindFirst<HotbarHudUI>();
            _shop = FindNearest<ShopCounterInteractable>(CounterAnchor);
            _station = FindNearest<MixStation>(StillAnchor);
            _till = FindNearest<SaleCounterInteractable>(TillAnchor);
            _bed = FindNearest<BedInteractable>(BedAnchor);
            _salePoint = FindNearest<SalePoint>(TillAnchor);
            _spawner = FindFirst<CustomerSpawner>();

            if (_controller == null || _interactor == null || _view == null)
            {
                _bootFailed = true;
                WriteLine("FAIL boot: player rig incomplete (controller=" + (_controller != null) + " interactor=" + (_interactor != null) + " view=" + (_view != null) + ")");
                yield break;
            }

            _spawnAnchor = _player.transform.position;
            _spawnYaw = NormalizeYaw(_player.transform.eulerAngles.y);
            _yaw = _spawnYaw;
            _pitch = ReadPitch();

            // audio: a sim run is always silent
            int muted = MuteNow();
            yield return null;

            long tick = _gm.State.tickIndex;
            WriteLine("BOOT ok tick=" + tick.ToString(CultureInfo.InvariantCulture)
                + " day=" + GameClock.DayOf(tick, _gm.Config).ToString(CultureInfo.InvariantCulture)
                + " hour=" + GameClock.HourOf(tick, _gm.Config).ToString(CultureInfo.InvariantCulture)
                + " clean=" + _gm.State.player.cleanCash.ToString(CultureInfo.InvariantCulture)
                + " dirty=" + _gm.State.player.dirtyCash.ToString(CultureInfo.InvariantCulture)
                + " bottles=" + _gm.BottleCount.ToString(CultureInfo.InvariantCulture)
                + " ingredients=" + _gm.IngredientTotal.ToString(CultureInfo.InvariantCulture)
                + " muteFlag=" + (_muteFlag ? "true" : "false")
                + " timeScale=" + F1(Time.timeScale)
                + (fixedTimeScale ? " timeScaleFixed=true" : ""));
            float volumeReadback = 1f;
            bool pauseReadback = false;
            try { volumeReadback = AudioListener.volume; pauseReadback = AudioListener.pause; } catch (Exception) { }
            WriteLine("BOOT audio muted sources=" + muted.ToString(CultureInfo.InvariantCulture)
                + " listenerVolume=0"
                + " listenerVolumeReadback=" + volumeReadback.ToString("0.##", CultureInfo.InvariantCulture)
                + " listenerPause=" + (pauseReadback ? "true" : "false")
                + " muteFlag=" + (_muteFlag ? "true" : "false")
                + " mode=sim");
            WriteLine("BOOT ready title=" + titleState
                + " drivers=" + driverCount.ToString(CultureInfo.InvariantCulture)
                + " tickers=" + tickerCount.ToString(CultureInfo.InvariantCulture)
                + " mixInputs=" + mixInputCount.ToString(CultureInfo.InvariantCulture)
                + " scene=\"" + SceneNameSafe() + "\""
                + " counter=" + ComponentName(_shop)
                + " still=" + ComponentName(_station)
                + " till=" + ComponentName(_till)
                + " bed=" + ComponentName(_bed)
                + " salePoint=" + (_salePoint != null ? "ok" : "null")
                + " spawner=" + (_spawner != null ? "ok" : "null")
                + " vendor=" + (_vendor != null ? "ok" : "null")
                + " hotbar=" + (_hotbar != null ? "ok" : "null"));
        }

        // =========================================================================================
        // Commands
        // =========================================================================================

        private IEnumerator Execute(string cmd, string rest, string[] args)
        {
            switch (cmd)
            {
                // ---------------------------------------------------------------- echo
                case "echo":
                    WriteLine(Prefix + "echo " + rest);
                    yield break;

                // ---------------------------------------------------------------- state
                case "state":
                    yield return null;
                    if (_gm == null || _gm.State == null || _gm.State.player == null) { Fail("state: no game state"); yield break; }
                    WriteLine(Prefix + "state " + StateJson());
                    yield break;

                // ---------------------------------------------------------------- goto
                case "goto":
                {
                    if (args.Length < 1) { Fail("goto needs a station (counter|still|till|bed|spawn)"); yield break; }
                    string name = args[0].ToLowerInvariant();
                    if (_player == null || _controller == null || _view == null) { Fail("goto: player rig not ready"); yield break; }

                    Vector3 anchor;
                    float hintYaw;
                    float hintPitch;
                    Component expected = null;
                    bool hasExpected = true;
                    switch (name)
                    {
                        case "counter": anchor = CounterAnchor; hintYaw = CounterYaw; hintPitch = CounterPitch; expected = _shop; break;
                        case "still": anchor = StillAnchor; hintYaw = StillYaw; hintPitch = StillPitch; expected = _station; break;
                        case "till": anchor = TillAnchor; hintYaw = TillYaw; hintPitch = TillPitch; expected = _till; break;
                        case "bed": anchor = BedAnchor; hintYaw = BedYaw; hintPitch = BedPitch; expected = _bed; break;
                        case "spawn": anchor = _spawnAnchor; hintYaw = _spawnYaw; hintPitch = 0f; expected = null; hasExpected = false; break;
                        default: Fail("goto unknown station '" + name + "' (counter|still|till|bed|spawn)"); yield break;
                    }
                    if (hasExpected && expected == null) { Fail("goto " + name + ": station component missing in scene"); yield break; }

                    // teleport (CharacterController off for the move so it does not fight the collider)
                    _controller.enabled = false;
                    _player.transform.position = anchor;
                    _player.transform.rotation = Quaternion.identity;
                    _controller.enabled = true;
                    for (int i = 0; i < 4; i++) yield return null;
                    Vector3 settled = _player.transform.position;

                    // measured look for this station
                    SetLook(hintYaw, hintPitch);
                    yield return null;
                    yield return null;

                    bool hit = !hasExpected || ReferenceEquals(_interactor.CurrentTarget, expected);
                    if (hasExpected && !hit)
                    {
                        // the measured look missed (scene drift?): sweep like the PlayMode agent aim policy
                        Collider col = expected.GetComponent<Collider>();
                        if (col == null) col = expected.GetComponentInChildren<Collider>(true);
                        if (col != null)
                        {
                            Vector3 center = col.bounds.center;
                            Vector3 eye = _view.transform.position;
                            Vector3 flat = center - eye;
                            flat.y = 0f;
                            float yaw = flat.sqrMagnitude > 1e-6f ? NormalizeYaw(Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg) : hintYaw;
                            for (int pass = 0; pass < 2 && !hit; pass++)
                            {
                                float dir = pass == 0 ? 1f : -1f;
                                for (float a = 2f; a <= 20f + 1e-3f && !hit; a += 2f)
                                {
                                    SetLook(yaw, dir * a);
                                    yield return null;
                                    if (ReferenceEquals(_interactor.CurrentTarget, expected)) hit = true;
                                }
                            }
                            if (!hit)
                            {
                                float horiz = new Vector2(flat.x, flat.z).magnitude;
                                float pitchTo = Mathf.Clamp(Mathf.Atan2(-(center.y - eye.y), Mathf.Max(horiz, 1e-4f)) * Mathf.Rad2Deg, -85f, 85f);
                                SetLook(yaw, pitchTo);
                                yield return null;
                                if (ReferenceEquals(_interactor.CurrentTarget, expected)) hit = true;
                            }
                            if (!hit)
                            {
                                float[] yawOffsets = { 0f, -4f, 4f, -10f, 10f, -20f, 20f };
                                for (int yi = 0; yi < yawOffsets.Length && !hit; yi++)
                                {
                                    float tryYaw = NormalizeYaw(yaw + yawOffsets[yi]);
                                    for (float p = -84f; p <= 84f && !hit; p += 4f)
                                    {
                                        SetLook(tryYaw, p);
                                        yield return null;
                                        if (ReferenceEquals(_interactor.CurrentTarget, expected)) hit = true;
                                    }
                                }
                            }
                        }
                        if (hit) yield return null;
                    }

                    if (hasExpected && !hit)
                    {
                        Fail("goto " + name + " → target=" + TargetName() + " prompt=\"" + Clean(_interactor.CurrentPrompt ?? "") + "\" expected=" + ComponentName(expected)
                            + " pos=(" + F2(settled.x) + "," + F2(settled.z) + ") yaw=" + F1(_yaw) + " pitch=" + F1(_pitch));
                        yield break;
                    }

                    float dist = HitDistance(hasExpected ? expected as IInteractable : null);
                    float drift = Vector2.Distance(new Vector2(settled.x, settled.z), new Vector2(anchor.x, anchor.z));
                    WriteLine(Prefix + "goto " + name
                        + " → target=" + TargetName()
                        + " prompt=\"" + Clean(_interactor.CurrentPrompt ?? "") + "\""
                        + " dist=" + (dist >= 0f ? F2(dist) : "-")
                        + " yaw=" + F1(_yaw)
                        + " pitch=" + F1(_pitch)
                        + " pos=(" + F2(settled.x) + "," + F2(settled.z) + ")"
                        + (drift > 0.25f ? " settledDrift=" + F2(drift) : ""));
                    yield break;
                }

                // ---------------------------------------------------------------- look
                case "look":
                {
                    float p;
                    if (args.Length < 1 || !TryParseFloat(args[0], out p)) { Fail("look needs a pitch in degrees"); yield break; }
                    if (_interactor == null || _view == null) { Fail("look: player rig not ready"); yield break; }
                    SetLook(_yaw, p);
                    yield return null;
                    yield return null;
                    WriteLine(Prefix + "look " + F1(_pitch)
                        + " → target=" + TargetName()
                        + " prompt=\"" + Clean(_interactor.CurrentPrompt ?? "") + "\""
                        + " yaw=" + F1(_yaw) + " pitch=" + F1(_pitch));
                    yield break;
                }

                // ---------------------------------------------------------------- interact
                case "interact":
                {
                    if (_interactor == null) { Fail("interact: PlayerInteractor missing"); yield break; }
                    string targetName = TargetName();
                    string targetType = TargetTypeName();
                    string beforePrompt = _interactor.CurrentPrompt ?? "";
                    IInteractable target = _interactor.CurrentTarget;

                    PreInteract pre = new PreInteract();
                    pre.set = true;
                    pre.tick = _gm != null && _gm.State != null ? _gm.State.tickIndex : 0L;
                    pre.day = _gm != null && _gm.Config != null ? GameClock.DayOf(pre.tick, _gm.Config) : 0;
                    pre.hour = _gm != null && _gm.Config != null ? GameClock.HourOf(pre.tick, _gm.Config) : 0;
                    pre.clean = _gm != null && _gm.State != null && _gm.State.player != null ? _gm.State.player.cleanCash : 0;
                    pre.dirty = _gm != null && _gm.State != null && _gm.State.player != null ? _gm.State.player.dirtyCash : 0;
                    pre.bottles = _gm != null ? _gm.BottleCount : 0;
                    pre.target = targetName;
                    pre.wasBed = IsAlive(target) && target is BedInteractable;
                    pre.wasShop = IsAlive(target) && _shop != null && ReferenceEquals(target, _shop);
                    pre.wasTill = IsAlive(target) && _till != null && ReferenceEquals(target, _till);
                    _preInteract = pre;

                    bool called = false;
                    if (IsAlive(target))
                    {
                        _interactor.Interact();
                        called = true;
                    }
                    for (int i = 0; i < 3; i++) yield return null;

                    long tick = _gm.State.tickIndex;
                    StringBuilder sb = new StringBuilder();
                    sb.Append(Prefix).Append("interact → target=").Append(targetName);
                    if (called) sb.Append(" type=").Append(targetType);
                    sb.Append(" beforePrompt=\"").Append(Clean(beforePrompt)).Append("\"");
                    sb.Append(" called=").Append(called ? "true" : "false");
                    sb.Append(" → tick=").Append(tick.ToString(CultureInfo.InvariantCulture));
                    sb.Append(" day=").Append(GameClock.DayOf(tick, _gm.Config).ToString(CultureInfo.InvariantCulture));
                    sb.Append(" hour=").Append(GameClock.HourOf(tick, _gm.Config).ToString(CultureInfo.InvariantCulture));
                    sb.Append(" clean=$").Append(_gm.State.player.cleanCash.ToString(CultureInfo.InvariantCulture));
                    sb.Append(" dirty=$").Append(_gm.State.player.dirtyCash.ToString(CultureInfo.InvariantCulture));
                    sb.Append(" bottles=").Append(_gm.BottleCount.ToString(CultureInfo.InvariantCulture));
                    sb.Append(" ingredients=").Append(_gm.IngredientTotal.ToString(CultureInfo.InvariantCulture));
                    sb.Append(" topScreen=\"").Append(Clean(SafeTopScreen())).Append("\"");
                    sb.Append(" prompt=\"").Append(Clean(_interactor.CurrentPrompt ?? "")).Append("\"");
                    if (_vendor != null && _vendor.IsOpen) sb.Append(" vendorOpen=true");
                    if (pre.wasShop && _shop != null && !string.IsNullOrEmpty(_shop.LastError)) sb.Append(" shopError=\"").Append(Clean(_shop.LastError)).Append("\"");
                    if (pre.wasTill && _till != null && !string.IsNullOrEmpty(_till.LastError)) sb.Append(" tillError=\"").Append(Clean(_till.LastError)).Append("\"");
                    if (_station != null) sb.Append(" still=").Append(_station.State.ToString()).Append("/").Append(_station.Prompt.ToString());
                    if (_bed != null && pre.wasBed)
                    {
                        if (!string.IsNullOrEmpty(_bed.LastError)) sb.Append(" bedError=\"").Append(Clean(_bed.LastError)).Append("\"");
                        if (_bed.LastTicksSlept > 0) sb.Append(" sleptTicks=").Append(_bed.LastTicksSlept.ToString(CultureInfo.InvariantCulture));
                        if (_bed.LastSummaryShown) sb.Append(" summaryShown=true");
                    }
                    WriteLine(sb.ToString());
                    yield break;
                }

                // ---------------------------------------------------------------- store (VendorScreenUI)
                case "page":
                {
                    if (!RequireVendor()) yield break;
                    string arg = args.Length > 0 ? args[0].ToLowerInvariant() : "";
                    if (arg == "next") _vendor.HandleKey(KeyCode.Tab); // E closes the store; Tab is next page (Q prev)
                    else if (arg == "prev") _vendor.HandleKey(KeyCode.Q);
                    else
                    {
                        int n;
                        if (!int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) { Fail("page needs <n|next|prev>"); yield break; }
                        _vendor.GoToPage(n - 1);
                    }
                    yield return null;
                    WriteLine(Prefix + "page " + arg
                        + " → page " + (_vendor.PageIndex + 1).ToString(CultureInfo.InvariantCulture) + "/" + _vendor.PageCount.ToString(CultureInfo.InvariantCulture)
                        + " sel=" + _vendor.SelectedIndex.ToString(CultureInfo.InvariantCulture)
                        + " label=\"" + Clean(_vendor.PageLabel) + "\"");
                    yield break;
                }

                case "grid":
                {
                    if (!RequireVendor()) yield break;
                    string arg = args.Length > 0 ? args[0].ToLowerInvariant() : "";
                    KeyCode key;
                    switch (arg)
                    {
                        case "w": key = KeyCode.W; break;
                        case "a": key = KeyCode.A; break;
                        case "s": key = KeyCode.S; break;
                        case "d": key = KeyCode.D; break;
                        default: Fail("grid needs <w|a|s|d>"); yield break;
                    }
                    _vendor.HandleKey(key);
                    yield return null;
                    int slot = _vendor.SelectedCellSlot();
                    string row = slot >= 0 ? _vendor.VisibleRowText(slot) : "";
                    WriteLine(Prefix + "grid " + arg
                        + " → sel=" + _vendor.SelectedIndex.ToString(CultureInfo.InvariantCulture)
                        + " slot=" + slot.ToString(CultureInfo.InvariantCulture)
                        + " row=\"" + Clean(row) + "\"");
                    yield break;
                }

                case "bulk":
                {
                    if (!RequireVendor()) yield break;
                    string arg = args.Length > 0 ? args[0].ToLowerInvariant() : "";
                    if (arg == "1") _vendor.SelectBulk(0);
                    else if (arg == "5") _vendor.SelectBulk(1);
                    else if (arg == "10") _vendor.SelectBulk(2);
                    else if (arg == "next") _vendor.CycleBulk(1);
                    else if (arg == "prev") _vendor.CycleBulk(-1);
                    else { Fail("bulk needs <1|5|10|next|prev>"); yield break; }
                    yield return null;
                    WriteLine(Prefix + "bulk " + arg
                        + " → x" + _vendor.BulkCount.ToString(CultureInfo.InvariantCulture)
                        + " index=" + _vendor.BulkIndex.ToString(CultureInfo.InvariantCulture)
                        + " sel=" + _vendor.SelectedIndex.ToString(CultureInfo.InvariantCulture));
                    yield break;
                }

                case "select":
                {
                    if (!RequireVendor()) yield break;
                    int idx;
                    if (args.Length < 1 || !int.TryParse(args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out idx)) { Fail("select needs an offer index"); yield break; }
                    _vendor.Select(idx);
                    yield return null;
                    WriteLine(Prefix + "select " + idx.ToString(CultureInfo.InvariantCulture)
                        + " → sel=" + _vendor.SelectedIndex.ToString(CultureInfo.InvariantCulture)
                        + " page=" + (_vendor.PageIndex + 1).ToString(CultureInfo.InvariantCulture) + "/" + _vendor.PageCount.ToString(CultureInfo.InvariantCulture)
                        + " row=\"" + Clean(_vendor.SelectedRowLine ?? "") + "\"");
                    yield break;
                }

                case "buy":
                {
                    if (!RequireVendor()) yield break;
                    int walletBefore = _gm.State.player.cleanCash + _gm.State.player.dirtyCash;
                    int bottlesBefore = _gm.BottleCount;
                    int ingBefore = _gm.IngredientTotal;
                    string row = _vendor.SelectedRowLine ?? "";
                    bool ok = _vendor.BuySelected();
                    yield return null;
                    yield return null;
                    string feedback = _vendor.Feedback ?? "";
                    bool isError = _vendor.FeedbackIsError;
                    int walletAfter = _gm.State.player.cleanCash + _gm.State.player.dirtyCash;
                    WriteLine(Prefix + "buy → ok=" + (ok ? "true" : "false")
                        + " error=" + (isError ? "true" : "false")
                        + " feedback=\"" + Clean(feedback) + "\""
                        + " clean=$" + _gm.State.player.cleanCash.ToString(CultureInfo.InvariantCulture)
                        + " dirty=$" + _gm.State.player.dirtyCash.ToString(CultureInfo.InvariantCulture)
                        + " cashDelta=$" + (walletAfter - walletBefore).ToString(CultureInfo.InvariantCulture)
                        + " bottles=" + _gm.BottleCount.ToString(CultureInfo.InvariantCulture) + " (+" + (_gm.BottleCount - bottlesBefore).ToString(CultureInfo.InvariantCulture) + ")"
                        + " ingredients=" + _gm.IngredientTotal.ToString(CultureInfo.InvariantCulture) + " (+" + (_gm.IngredientTotal - ingBefore).ToString(CultureInfo.InvariantCulture) + ")"
                        + " row=\"" + Clean(row) + "\"");
                    if (!ok) Fail("buy refused: \"" + Clean(feedback) + "\"");
                    yield break;
                }

                case "close":
                {
                    if (_vendor == null) { Fail("close: no VendorScreenUI in scene"); yield break; }
                    _vendor.HandleKey(KeyCode.Escape);
                    yield return null;
                    yield return null;
                    WriteLine(Prefix + "close → open=" + (_vendor.IsOpen ? "true" : "false")
                        + " worldInputBlocked=" + (UIScreenRules.WorldInputBlocked ? "true" : "false")
                        + " topScreen=\"" + Clean(SafeTopScreen()) + "\"");
                    if (_vendor.IsOpen) Fail("close did not close the vendor screen");
                    yield break;
                }

                // ---------------------------------------------------------------- still (MixStation)
                case "pour":
                {
                    if (_station == null) { Fail("pour: no MixStation in scene"); yield break; }
                    if (_station.State != MixStationState.BaseLoaded && _station.State != MixStationState.Adding)
                    {
                        Fail("pour needs a loaded base (state=" + _station.State + " prompt=" + _station.Prompt + "); run goto still + interact first");
                        yield break;
                    }
                    float t0 = Time.realtimeSinceStartup;
                    _station.SetPourHeld(true);
                    float deadline = t0 + PourTimeoutSec;
                    while (_station.State == MixStationState.BaseLoaded && Time.realtimeSinceStartup < deadline) yield return null;
                    _station.SetPourHeld(false);
                    float elapsed = Time.realtimeSinceStartup - t0;
                    bool ok = _station.State != MixStationState.BaseLoaded;
                    WriteLine(Prefix + "pour → " + (ok ? "ok" : "timeout")
                        + " state=" + _station.State
                        + " prompt=" + _station.Prompt
                        + " elapsed=" + F2(elapsed) + "s"
                        + " fill=" + F2(_station.PourFill01)
                        + " nextIngredient=\"" + (_station.NextIngredientId ?? "") + "\""
                        + (string.IsNullOrEmpty(_station.LastError) ? "" : " error=\"" + Clean(_station.LastError) + "\""));
                    if (!ok) Fail("pour timeout after " + F1(PourTimeoutSec) + "s state=" + _station.State + " fill=" + F2(_station.PourFill01));
                    yield break;
                }

                case "shake":
                {
                    if (_station == null) { Fail("shake: no MixStation in scene"); yield break; }
                    bool began = _station.BeginShake();
                    if (!began)
                    {
                        Fail("shake BeginShake failed: " + Clean(_station.LastError ?? "") + " (state=" + _station.State + " prompt=" + _station.Prompt + ")");
                        yield break;
                    }
                    yield return null;
                    bool locked = _station.LockShakeAt(0.5f);
                    if (!locked)
                    {
                        Fail("shake LockShakeAt(0.5) failed: " + Clean(_station.LastError ?? "") + " (state=" + _station.State + ")");
                        yield break;
                    }
                    yield return null;
                    MixedBatch batch = _station.ReadyBatch;
                    string batchText = batch != null ? (batch.productId + "[" + Join(batch.ingredientIds, "+") + "]") : "null";
                    WriteLine(Prefix + "shake → ok=true"
                        + " state=" + _station.State
                        + " result=" + _station.ShakeResult
                        + " quality=" + F2(_station.LockedQuality)
                        + " price=$" + _station.EvaluatedPrice.ToString(CultureInfo.InvariantCulture)
                        + " batch=" + batchText
                        + " prompt=" + _station.Prompt);
                    yield break;
                }

                // ---------------------------------------------------------------- wait
                case "wait":
                {
                    float secs;
                    if (args.Length < 1 || !TryParseFloat(args[0], out secs) || secs < 0f) { Fail("wait needs seconds"); yield break; }
                    float t0 = Time.time;
                    float r0 = Time.realtimeSinceStartup;
                    float cap = r0 + secs + 10f;
                    while (Time.time - t0 < secs && Time.realtimeSinceStartup < cap) yield return null;
                    bool complete = Time.time - t0 >= secs - 1e-4f;
                    WriteLine(Prefix + "wait " + F2(secs) + " → elapsed=" + F2(Time.time - t0) + "s real=" + F2(Time.realtimeSinceStartup - r0) + "s tick=" + _gm.State.tickIndex.ToString(CultureInfo.InvariantCulture) + (complete ? "" : " note=cut-short(timeScale=" + F2(Time.timeScale) + ")"));
                    yield break;
                }

                // ---------------------------------------------------------------- serve (SalePoint.Sold)
                case "serve":
                {
                    float timeout = DefaultServeTimeoutSec;
                    if (args.Length > 0 && !TryParseFloat(args[0], out timeout)) { Fail("serve [timeoutSec] needs a number"); yield break; }
                    if (timeout < 0f) timeout = 0f;
                    if (_salePoint == null) { Fail("serve: no SalePoint in scene"); yield break; }
                    SalePoint[] allPoints = FindAll<SalePoint>();
                    if (allPoints.Length == 0) { Fail("serve: no SalePoint in scene"); yield break; }
                    if (_gm.BottleCount <= 0) { Fail("serve: no carried bottle to sell (bottles=0)"); yield break; }

                    SaleResult sold = null;
                    int soldCount = 0;
                    Action<SaleResult> handler = s =>
                    {
                        if (s != null && s.success)
                        {
                            sold = s;
                            soldCount++;
                        }
                    };
                    int dirtyBefore = _gm.State.player.dirtyCash;
                    int xpBefore = _gm.State.player.xp;
                    int bottlesBefore = _gm.BottleCount;
                    for (int i = 0; i < allPoints.Length; i++)
                    {
                        if (allPoints[i] != null) allPoints[i].Sold += handler;
                    }
                    float t0 = Time.realtimeSinceStartup;
                    float deadline = t0 + timeout;
                    try
                    {
                        while (soldCount == 0 && Time.realtimeSinceStartup < deadline)
                        {
                            // shipped scene has autoServe on (SalePoint.Update sells); if it is off, press the till like a player
                            if (!_salePoint.AutoServe)
                            {
                                CustomerBrain front = _salePoint.FrontCustomer;
                                if (front != null && front.ReadyToServe && _till != null && !UIScreenRules.WorldInputBlocked) _till.Interact();
                            }
                            yield return null;
                        }
                    }
                    finally
                    {
                        for (int i = 0; i < allPoints.Length; i++)
                        {
                            if (allPoints[i] != null) allPoints[i].Sold -= handler;
                        }
                    }
                    float waited = Time.realtimeSinceStartup - t0;

                    if (soldCount > 0 && sold != null)
                    {
                        yield return null;
                        WriteLine(Prefix + "serve → SOLD"
                            + " price=$" + sold.price.ToString(CultureInfo.InvariantCulture)
                            + " paid=$" + sold.paid.ToString(CultureInfo.InvariantCulture)
                            + " base=$" + sold.basePrice.ToString(CultureInfo.InvariantCulture)
                            + " market=x" + F2(sold.marketModifier)
                            + " quality=Q" + F2(sold.quality)
                            + " dominantIngredient=\"" + (sold.dominantIngredientId ?? "") + "\""
                            + " dominantEffect=\"" + (sold.dominantEffectId ?? "") + "\""
                            + " resolvedEffect=\"" + (sold.resolvedEffectId ?? "") + "\""
                            + " xp=+" + sold.xpAwarded.ToString(CultureInfo.InvariantCulture)
                            + (sold.firstSaleOfRecipe ? " firstRecipe=true" : "")
                            + " dirtyDelta=$" + (_gm.State.player.dirtyCash - dirtyBefore).ToString(CultureInfo.InvariantCulture)
                            + " xpDelta=+" + (_gm.State.player.xp - xpBefore).ToString(CultureInfo.InvariantCulture)
                            + " clean=$" + _gm.State.player.cleanCash.ToString(CultureInfo.InvariantCulture)
                            + " dirty=$" + _gm.State.player.dirtyCash.ToString(CultureInfo.InvariantCulture)
                            + " bottles=" + _gm.BottleCount.ToString(CultureInfo.InvariantCulture) + " (-" + (bottlesBefore - _gm.BottleCount).ToString(CultureInfo.InvariantCulture) + ")"
                            + " waited=" + F2(waited) + "s");
                    }
                    else
                    {
                        string tillPrompt = _till != null ? (_till.GetPromptText() ?? "") : "";
                        CustomerBrain front = _salePoint.FrontCustomer;
                        Fail("serve timeout after " + F1(timeout) + "s; tillPrompt=\"" + Clean(tillPrompt) + "\""
                            + ", queue=" + _salePoint.QueueLength.ToString(CultureInfo.InvariantCulture)
                            + " front=" + (front != null ? front.State.ToString() + (front.ReadyToServe ? "/ready" : "") + " budget=$" + front.Budget.ToString(CultureInfo.InvariantCulture) : "none")
                            + " active=" + (_spawner != null ? _spawner.ActiveCount.ToString(CultureInfo.InvariantCulture) : "?")
                            + " pooled=" + (_spawner != null ? _spawner.PooledCount.ToString(CultureInfo.InvariantCulture) : "?")
                            + " sequence=" + (_spawner != null ? _spawner.SpawnSequence.ToString(CultureInfo.InvariantCulture) : "?")
                            + " autoServe=" + (_salePoint.AutoServe ? "true" : "false")
                            + " lastStatus=" + _salePoint.LastStatus
                            + " topScreen=\"" + Clean(SafeTopScreen()) + "\""
                            + " timeScale=" + F2(Time.timeScale)
                            + " bottles=" + _gm.BottleCount.ToString(CultureInfo.InvariantCulture)
                            + " waited=" + F2(waited) + "s");
                    }
                    yield break;
                }

                // ---------------------------------------------------------------- tick
                case "tick":
                {
                    int n;
                    if (args.Length < 1 || !int.TryParse(args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < 0) { Fail("tick needs a non-negative count"); yield break; }
                    int ok = 0;
                    for (int i = 0; i < n; i++)
                    {
                        if (_gm.AdvanceTick()) ok++;
                        else break;
                    }
                    long tick = _gm.State.tickIndex;
                    WriteLine(Prefix + "tick " + n.ToString(CultureInfo.InvariantCulture)
                        + " → tick=" + tick.ToString(CultureInfo.InvariantCulture)
                        + " day=" + GameClock.DayOf(tick, _gm.Config).ToString(CultureInfo.InvariantCulture)
                        + " hour=" + GameClock.HourOf(tick, _gm.Config).ToString(CultureInfo.InvariantCulture)
                        + " shopOpen=" + (_gm.IsShopOpenNow ? "true" : "false")
                        + " ok=" + ok.ToString(CultureInfo.InvariantCulture) + "/" + n.ToString(CultureInfo.InvariantCulture)
                        + " clockLocked=" + (_gm.IsClockLocked ? "true" : "false"));
                    if (ok < n) Fail("tick refused at tick " + tick.ToString(CultureInfo.InvariantCulture) + " (clockLocked=" + (_gm.IsClockLocked ? "true" : "false") + ")");
                    yield break;
                }

                // ---------------------------------------------------------------- sleep
                case "sleep":
                {
                    SleepSummaryUI summary = SleepSummaryUI.Instance;
                    bool wasVisible = summary != null && summary.IsVisible;
                    if (wasVisible)
                    {
                        summary.Close(); // the Wake Up button handler
                        yield return null;
                        yield return null;
                    }
                    long tickAfter = _gm.State.tickIndex;
                    int dayAfter = GameClock.DayOf(tickAfter, _gm.Config);
                    int hourAfter = GameClock.HourOf(tickAfter, _gm.Config);
                    string before;
                    int dayBefore = -1;
                    if (_preInteract != null && _preInteract.set && _preInteract.wasBed)
                    {
                        dayBefore = _preInteract.day;
                        before = "Day " + _preInteract.day.ToString(CultureInfo.InvariantCulture) + " " + Hour2(_preInteract.hour)
                            + " (tick=" + _preInteract.tick.ToString(CultureInfo.InvariantCulture)
                            + ", clean=$" + _preInteract.clean.ToString(CultureInfo.InvariantCulture)
                            + ", dirty=$" + _preInteract.dirty.ToString(CultureInfo.InvariantCulture)
                            + ", bottles=" + _preInteract.bottles.ToString(CultureInfo.InvariantCulture) + ")";
                    }
                    else
                    {
                        before = "unknown (no prior goto bed + interact)";
                    }
                    WriteLine(Prefix + "sleep → " + before
                        + " → Day " + dayAfter.ToString(CultureInfo.InvariantCulture) + " " + Hour2(hourAfter)
                        + " (tick=" + tickAfter.ToString(CultureInfo.InvariantCulture)
                        + (dayBefore >= 0 ? ", dayDelta=" + (dayAfter - dayBefore).ToString(CultureInfo.InvariantCulture) : "")
                        + (dayBefore >= 0 ? ", hourDelta=" + (hourAfter - _preInteract.hour).ToString(CultureInfo.InvariantCulture) : "")
                        + ", sleptTicks=" + (_bed != null ? _bed.LastTicksSlept.ToString(CultureInfo.InvariantCulture) : "?") + ")"
                        + " clean=$" + _gm.State.player.cleanCash.ToString(CultureInfo.InvariantCulture)
                        + " dirty=$" + _gm.State.player.dirtyCash.ToString(CultureInfo.InvariantCulture)
                        + " bottles=" + _gm.BottleCount.ToString(CultureInfo.InvariantCulture)
                        + " summary=" + (wasVisible ? "closed" : "not-open")
                        + " timeScale=" + F1(Time.timeScale)
                        + " worldInputBlocked=" + (UIScreenRules.WorldInputBlocked ? "true" : "false")
                        + " topScreen=\"" + Clean(SafeTopScreen()) + "\"");
                    if (summary != null && summary.IsVisible) Fail("sleep: SleepSummaryUI still visible after Close()");
                    else if (UIScreenRules.WorldInputBlocked) Fail("sleep: world input still blocked after closing the Sleep Summary (top='" + Clean(SafeTopScreen()) + "')");
                    else if (Mathf.Abs(Time.timeScale - 1f) > 0.01f && !UIScreenStack.TimePaused) Fail("sleep: Time.timeScale is " + F2(Time.timeScale) + " after closing the Sleep Summary (expected 1)");
                    yield break;
                }

                // ---------------------------------------------------------------- wait_screen
                case "wait_screen":
                {
                    if (args.Length < 1) { Fail("wait_screen needs a screen id"); yield break; }
                    string name = args[0];
                    float timeout = DefaultWaitScreenTimeoutSec;
                    if (args.Length > 1 && !TryParseFloat(args[1], out timeout)) { Fail("wait_screen <name> [timeoutSec] needs a number"); yield break; }
                    if (timeout < 0f) timeout = 0f;
                    float t0 = Time.realtimeSinceStartup;
                    bool open = false;
                    while (true)
                    {
                        if (UIScreenStack.IsOpen(name) || SafeTopScreen() == name) { open = true; break; }
                        if (Time.realtimeSinceStartup - t0 >= timeout) break;
                        yield return null;
                    }
                    WriteLine(Prefix + "wait_screen " + name
                        + " → open=" + (open ? "true" : "false")
                        + " topScreen=\"" + Clean(SafeTopScreen()) + "\""
                        + " waited=" + F2(Time.realtimeSinceStartup - t0) + "s");
                    if (!open) Fail("wait_screen " + name + " timeout after " + F1(timeout) + "s (topScreen='" + Clean(SafeTopScreen()) + "')");
                    yield break;
                }

                // ---------------------------------------------------------------- unknown
                default:
                    Fail("unknown command '" + cmd + "'");
                    yield break;
            }
        }

        // =========================================================================================
        // Command helpers
        // =========================================================================================

        private bool RequireVendor()
        {
            if (_vendor == null) { Fail("store not open (no VendorScreenUI in scene)"); return false; }
            if (!_vendor.IsOpen) { Fail("store not open"); return false; }
            return true;
        }

        private void SetLook(float yawDeg, float pitchDeg)
        {
            _yaw = NormalizeYaw(yawDeg);
            _pitch = pitchDeg;
            if (_player != null) _player.transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (_view != null) _view.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private float ReadPitch()
        {
            if (_view == null) return 0f;
            float x = _view.transform.localEulerAngles.x;
            if (x > 180f) x -= 360f;
            return x;
        }

        private string TargetName()
        {
            if (_interactor == null) return "null";
            IInteractable t = _interactor.CurrentTarget;
            if (!IsAlive(t)) return "null";
            Component c = t as Component;
            if (c != null) return c.gameObject.name;
            return t.GetType().Name;
        }

        private string TargetTypeName()
        {
            if (_interactor == null) return "null";
            IInteractable t = _interactor.CurrentTarget;
            if (!IsAlive(t)) return "null";
            return t.GetType().Name;
        }

        private float HitDistance(IInteractable expected)
        {
            if (_view == null) return -1f;
            Transform origin = _view.transform;
            float best = -1f;
            RaycastHit[] hits = Physics.RaycastAll(origin.position, origin.forward, InteractRayLength, ~0, QueryTriggerInteraction.Collide);
            if (hits == null) return -1f;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (c == null) continue;
                IInteractable t = c.GetComponentInParent<IInteractable>();
                if (!IsAlive(t)) continue;
                if (expected != null && !ReferenceEquals(t, expected)) continue;
                if (best < 0f || hits[i].distance < best) best = hits[i].distance;
            }
            return best;
        }

        private static string SafeTopScreen()
        {
            try { return UIScreenStack.TopScreenId ?? ""; }
            catch (Exception) { return ""; }
        }

        private static string SceneNameSafe()
        {
            try
            {
                Scene s = SceneManager.GetActiveScene();
                return s.name ?? "";
            }
            catch (Exception) { return ""; }
        }

        // =========================================================================================
        // State JSON
        // =========================================================================================

        private string StateJson()
        {
            PlayerProgress p = _gm.State.player;
            long tick = _gm.State.tickIndex;
            StringBuilder sb = new StringBuilder(768);
            sb.Append('{');
            sb.Append("\"tick\":").Append(tick.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"day\":").Append(GameClock.DayOf(tick, _gm.Config).ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"hour\":").Append(GameClock.HourOf(tick, _gm.Config).ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"clean\":").Append(p.cleanCash.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"dirty\":").Append(p.dirtyCash.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"bottles\":").Append(_gm.BottleCount.ToString(CultureInfo.InvariantCulture));

            sb.Append(",\"bottleStacks\":[");
            bool first = true;
            if (p.bottles != null)
            {
                for (int i = 0; i < p.bottles.Count; i++)
                {
                    BottleStock b = p.bottles[i];
                    if (b == null || b.count <= 0) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append("{\"product\":").Append(JsonStr(b.productId))
                      .Append(",\"q\":").Append(b.qualityPercent.ToString(CultureInfo.InvariantCulture))
                      .Append(",\"count\":").Append(b.count.ToString(CultureInfo.InvariantCulture))
                      .Append('}');
                }
            }
            sb.Append(']');

            sb.Append(",\"ingredients\":{");
            first = true;
            if (p.ingredients != null)
            {
                for (int i = 0; i < p.ingredients.Count; i++)
                {
                    IngredientStock s = p.ingredients[i];
                    if (s == null || s.count <= 0) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append(JsonStr(s.ingredientId)).Append(':').Append(s.count.ToString(CultureInfo.InvariantCulture));
                }
            }
            sb.Append('}');

            sb.Append(",\"storyStep\":").Append(_gm.StoryStepIndex.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"storyTitle\":").Append(JsonStr(_gm.StoryStep != null ? (_gm.StoryStep.Title ?? "") : ""));
            sb.Append(",\"xp\":").Append(p.xp.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"level\":").Append(p.level.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"shopOpen\":").Append(_gm.IsShopOpenNow ? "true" : "false");
            sb.Append(",\"topScreen\":").Append(JsonStr(SafeTopScreen()));
            sb.Append(",\"prompt\":").Append(JsonStr(_interactor != null ? (_interactor.CurrentPrompt ?? "") : ""));

            IInteractable tgt = _interactor != null ? _interactor.CurrentTarget : null;
            sb.Append(",\"target\":").Append(JsonStr(IsAlive(tgt) ? TargetName() : ""));

            Vector3 pos = _player != null ? _player.transform.position : Vector3.zero;
            sb.Append(",\"player\":[").Append(F2(pos.x)).Append(',').Append(F2(pos.z)).Append(',').Append(F2(_yaw)).Append(',').Append(F2(_pitch)).Append(']');

            sb.Append(",\"hotbarIcons\":[");
            int slots = HotbarHudUI.SlotCount;
            for (int i = 0; i < slots; i++)
            {
                if (i > 0) sb.Append(',');
                string id = "";
                if (_hotbar != null)
                {
                    id = _hotbar.CellIconId(i) ?? "";
                    if (string.IsNullOrEmpty(id) && _hotbar.Slots != null && i < _hotbar.Slots.Count)
                    {
                        HotbarSlot slot = _hotbar.Slots[i];
                        if (slot != null && !slot.Empty) id = slot.ProductId ?? "";
                    }
                }
                sb.Append(JsonStr(id));
            }
            sb.Append(']');

            sb.Append(",\"pouchVisible\":").Append(_hotbar != null && _hotbar.PouchVisible ? "true" : "false");
            sb.Append(",\"pouch\":[");
            first = true;
            if (_hotbar != null && _hotbar.Pouch != null && _hotbar.Pouch.Chips != null)
            {
                List<PouchChip> chips = _hotbar.Pouch.Chips;
                for (int i = 0; i < chips.Count; i++)
                {
                    PouchChip chip = chips[i];
                    if (chip == null) continue;
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append(JsonStr((chip.Name ?? chip.IngredientId ?? "") + " x" + chip.Count.ToString(CultureInfo.InvariantCulture)));
                }
            }
            sb.Append(']');
            sb.Append('}');
            return sb.ToString();
        }

        // =========================================================================================
        // Small helpers
        // =========================================================================================

        private static bool IsAlive(IInteractable target)
        {
            if (ReferenceEquals(target, null)) return false;
            UnityEngine.Object o = target as UnityEngine.Object;
            if (!ReferenceEquals(o, null) && o == null) return false;
            return true;
        }

        private static string ComponentName(Component c)
        {
            if (ReferenceEquals(c, null)) return "null";
            return c.gameObject.name + "(" + c.GetType().Name + ")";
        }

        private static string OneLine(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
        }

        /// <summary>Single-line quoted-field safe text: no control chars, double quotes become single quotes.</summary>
        private static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ").Replace("\"", "'");
        }

        private static string JsonStr(string s)
        {
            StringBuilder sb = new StringBuilder((s != null ? s.Length : 0) + 2);
            sb.Append('"');
            if (s != null)
            {
                for (int i = 0; i < s.Length; i++)
                {
                    char ch = s[i];
                    switch (ch)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default:
                            if (ch < 0x20)
                            {
                                sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                            }
                            else
                            {
                                sb.Append(ch);
                            }
                            break;
                    }
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        private static string Join(IList<string> list, string sep)
        {
            if (list == null || list.Count == 0) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(sep);
                sb.Append(list[i]);
            }
            return sb.ToString();
        }

        private static string Hour2(int hour)
        {
            int h = ((hour % 24) + 24) % 24;
            return h.ToString("00", CultureInfo.InvariantCulture) + ":00";
        }

        private static bool TryParseFloat(string s, out float value)
        {
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private static float NormalizeYaw(float yaw)
        {
            yaw %= 360f;
            if (yaw < 0f) yaw += 360f;
            return yaw;
        }

        private static string F1(float v)
        {
            return v.ToString("0.0", CultureInfo.InvariantCulture);
        }

        private static string F2(float v)
        {
            return v.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static T FindFirst<T>() where T : UnityEngine.Object
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Exclude);
            return found != null && found.Length > 0 ? found[0] : null;
        }

        private static T FindFirstIncludingInactive<T>() where T : UnityEngine.Object
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include);
            return found != null && found.Length > 0 ? found[0] : null;
        }

        private static T[] FindAll<T>() where T : UnityEngine.Object
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Exclude);
            return found ?? new T[0];
        }

        private static T FindNearest<T>(Vector3 anchor) where T : Component
        {
            T[] all = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Exclude);
            T best = null;
            float bestDist = float.MaxValue;
            if (all == null) return null;
            for (int i = 0; i < all.Length; i++)
            {
                T c = all[i];
                if (c == null) continue;
                Collider col = c.GetComponent<Collider>();
                if (col == null) col = c.GetComponentInChildren<Collider>(true);
                Vector3 p = col != null ? col.ClosestPoint(anchor) : c.transform.position;
                float d = (p - anchor).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = c;
                }
            }
            return best;
        }
    }
}
