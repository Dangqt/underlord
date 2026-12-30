using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay.Characters;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Ambient town life on City_Ashford: 20 procedural pedestrians (CharacterAssembler.SpawnCustomer,
    /// seeds 9000..9019) that walk the sidewalks of the level-1 GrandTownPlan streets.
    ///
    /// PLAN SOURCE: GrandTownPlan.Build("ashford", 1234) at Start. Level-1 streets (unlockLevel &lt;= 1,
    /// StreetKind.Alley skipped): Main St West, Main St, Old Town South, Old Town North, Commerce Row,
    /// Downtown Avenue, Founders Spur Ave, Old Town West, East Street. Each street gives two sidewalk
    /// lines: EW street -&gt; z = centerCoord +- (width/2 + 1.0) m, x in [from..to]; NS street -&gt;
    /// x = centerCoord +- (width/2 + 1.0) m, z in [from..to] (the 2 m sidewalk band of the rework spec;
    /// walkers are never on asphalt except when crossing a junction on their own line). Collinear
    /// touching lines are merged (Main St West z=23/37 joins Main St z=23/37 at x=0 into one line).
    ///
    /// ROUTING (deterministic, zero per-frame allocations): each line carries the sorted list of its
    /// event points = both line ends + every intersection with a perpendicular level-1 sidewalk line
    /// (the sidewalk corner of a junction). A walker moves along its line at 1.15..1.75 m/s to the next
    /// event; on arrival an integer hash decides: at a crossing 60% continue straight, else turn onto
    /// the crossing line (direction hashed, always to a side that has a next event); at a line end it
    /// turns onto the crossing line if there is one, otherwise reverses. Every turn happens exactly on
    /// the shared line point, so there are NO teleports. Hash-based pause of 2..5 s at ~12% of arrivals.
    /// Hash from walker index + decision counter only (no UnityEngine.Random), so the walk is the same
    /// on every run.
    ///
    /// MOTION: root y = 0.10 m (sidewalk top) + 0.02 * |sin(phase)| walk bob; yaw = atan2(dir.x, dir.z)
    /// in degrees, smoothed with Mathf.LerpAngle at ~10 rad/s. No Lights are added here (CharacterAssembler
    /// attaches CharacterFillLight itself), no WorldState / CityState access, no timeScale / input.
    ///
    /// SELF-BOOTSTRAP: RuntimeInitializeOnLoadMethod(AfterSceneLoad) subscribes SceneManager.sceneLoaded
    /// and EnsureInActiveScene() creates "TownPedestrians" when the active scene name contains "Ashford"
    /// (case-insensitive) and Instance == null. Same pattern as StoryNpcWorldSpawner / CityIdentityAtmosphere.
    ///
    /// READ-OUTS: Instance, WalkerCount, WalkerPosition(i), WalkerYaw(i), IsBuilt.
    /// UNITY-UNVERIFIED (no Editor on this machine): rendered look, nameplate clutter (CharacterAssembler
    /// attaches a CharacterNameplate child to non-player characters; it shows within 6 m), and the
    /// CharacterWalkAnimator gait reacting to the moved root.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class TownPedestrians : MonoBehaviour
    {
        public const string AshfordSceneToken = "Ashford";
        public const string PlanCityId = "ashford";
        public const int PlanSeed = 1234;
        public const int WalkerTotal = 20;
        public const int SeedBase = 9000;
        public const int MaxUnlockLevel = 1;

        /// <summary>Sidewalk top height (metres). Authoring convention for the reworked town.</summary>
        public const float SidewalkY = 0.10f;
        /// <summary>Sidewalk line distance beyond the asphalt edge: line = width/2 + 1.0 from the centreline.</summary>
        public const float SidewalkInset = 1.0f;
        public const float MinSpeed = 1.15f;
        public const float MaxSpeed = 1.75f;
        public const float TurnRate = 10f;
        public const float BobAmplitude = 0.02f;
        public const float BobRate = 9f;
        public const float ReferenceWalkSpeed = 1.45f;
        public const float MinPause = 2f;
        public const float MaxPause = 5f;
        public const float PauseChance = 0.12f;
        public const float StraightChance = 0.60f;
        public const float StartMargin = 2f;
        public const float Separation = 3f;
        private const float Eps = 0.01f;
        private const float MaxStepDt = 0.05f;

        /// <summary>One sidewalk line of a level-1 street plus its precomputed events (sorted ascending).</summary>
        private struct SidewalkLine
        {
            public string streetName;
            public bool eastWest;
            public float coord;       // z for east-west lines, x for north-south lines
            public float min;         // along-axis extents (x for EW, z for NS)
            public float max;
            public float[] eventPos;  // sorted event coordinates along the running axis (ends + crossings)
            public int[] eventCross;  // crossing line index at that event, or -1 for a plain line end
        }

        private sealed class Walker
        {
            public Transform T;       // spawned character GO (CharacterAssembler root)
            public int Line;
            public int Dir;           // +1 toward line.max, -1 toward line.min
            public float Pos;         // along-axis coordinate on Line
            public int NextEvent;     // index into Line.eventPos in the direction of travel
            public float Speed;
            public float Yaw;         // smoothed yaw, degrees 0..360 (0 = +Z, 90 = +X)
            public float Phase;       // walk bob phase (radians)
            public float Pause;       // remaining pause seconds (0 = walking)
            public int Decisions;     // hash counter for turn / pause decisions
            public float X, Z;        // current planar world position
        }

        public static TownPedestrians Instance { get; private set; }

        private SidewalkLine[] _lines;
        private Walker[] _walkers = new Walker[0];
        private GameObject _root;
        private int _walkerCount;
        private bool _built;

        public bool IsBuilt { get { return _built; } }
        public int WalkerCount { get { return _walkerCount; } }
        public int LineCount { get { return _lines != null ? _lines.Length : 0; } }

        /// <summary>World position of walker <paramref name="i"/> (y = 0.10 sidewalk top; bob is not included).</summary>
        public Vector3 WalkerPosition(int i)
        {
            if (_walkers == null || i < 0 || i >= _walkerCount) return Vector3.zero;
            Walker w = _walkers[i];
            return w != null ? new Vector3(w.X, SidewalkY, w.Z) : Vector3.zero;
        }

        /// <summary>Smoothed facing yaw of walker <paramref name="i"/> in degrees (0 = +Z, 90 = +X, 180 = -Z, 270 = -X).</summary>
        public float WalkerYaw(int i)
        {
            if (_walkers == null || i < 0 || i >= _walkerCount) return 0f;
            Walker w = _walkers[i];
            return w != null ? w.Yaw : 0f;
        }

        // ------------------------------------------------------------------ bootstrap

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureInActiveScene();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureInActiveScene();
        }

        private static void EnsureInActiveScene()
        {
            string sceneName = SceneManager.GetActiveScene().name ?? "";
            if (sceneName.IndexOf(AshfordSceneToken, StringComparison.OrdinalIgnoreCase) < 0) return;
            if (Instance != null) return;
            GameObject go = new GameObject("TownPedestrians");
            go.AddComponent<TownPedestrians>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (_built) return;
            GrandTownLayout layout = GrandTownPlan.Build(PlanCityId, PlanSeed);
            BuildLines(layout);
            if (_lines == null || _lines.Length == 0) return;
            BuildWalkers();
            _built = true;
            Debug.Log("[TownPedestrians] built " + _walkerCount + " walkers on " + (_lines != null ? _lines.Length : 0) + " sidewalk lines");
        }

        private void OnDestroy()
        {
            if (_root != null)
            {
                Destroy(_root);
                _root = null;
            }
            _walkers = new Walker[0];
            _walkerCount = 0;
            _lines = null;
            _built = false;
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ sidewalk lines

        private void BuildLines(GrandTownLayout layout)
        {
            List<SidewalkLine> raw = new List<SidewalkLine>(32);
            if (layout == null || layout.streets == null) { _lines = new SidewalkLine[0]; return; }

            for (int i = 0; i < layout.streets.Count; i++)
            {
                StreetSpec s = layout.streets[i];
                if (s == null) continue;
                if (s.unlockLevel > MaxUnlockLevel) continue;
                if (s.kind == StreetKind.Alley) continue;
                if (s.width <= 0f) continue;

                float offset = s.width * 0.5f + SidewalkInset;
                float a = Mathf.Min(s.from, s.to);
                float b = Mathf.Max(s.from, s.to);
                for (int side = -1; side <= 1; side += 2)
                {
                    SidewalkLine line = new SidewalkLine();
                    line.streetName = s.name ?? "";
                    line.eastWest = s.eastWest;
                    line.coord = s.centerCoord + side * offset;
                    line.min = a;
                    line.max = b;
                    AddOrMerge(raw, line);
                }
            }

            TownRect bounds = layout.worldBounds;
            List<SidewalkLine> kept = new List<SidewalkLine>(raw.Count);
            for (int i = 0; i < raw.Count; i++)
            {
                SidewalkLine line = raw[i];
                if (line.max - line.min < 1f) continue;
                if (!InsideWorldBounds(bounds, line)) continue;
                kept.Add(line);
            }

            SidewalkLine[] lines = kept.ToArray();
            for (int i = 0; i < lines.Length; i++)
            {
                BuildEvents(lines, i);
            }
            _lines = lines;
        }

        private static void AddOrMerge(List<SidewalkLine> list, SidewalkLine line)
        {
            for (int i = 0; i < list.Count; i++)
            {
                SidewalkLine o = list[i];
                if (o.eastWest != line.eastWest) continue;
                if (Mathf.Abs(o.coord - line.coord) > Eps) continue;
                if (line.min > o.max + 0.05f || line.max < o.min - 0.05f) continue;
                if (line.min < o.min) o.min = line.min;
                if (line.max > o.max) o.max = line.max;
                list[i] = o;
                return;
            }
            list.Add(line);
        }

        private static bool InsideWorldBounds(TownRect bounds, SidewalkLine line)
        {
            float x0 = line.eastWest ? line.min : line.coord;
            float x1 = line.eastWest ? line.max : line.coord;
            float z0 = line.eastWest ? line.coord : line.min;
            float z1 = line.eastWest ? line.coord : line.max;
            return x0 >= bounds.minX - Eps && x1 <= bounds.maxX + Eps
                && z0 >= bounds.minZ - Eps && z1 <= bounds.maxZ + Eps;
        }

        /// <summary>Events of line <paramref name="i"/>: both ends + every crossing with a perpendicular line.</summary>
        private static void BuildEvents(SidewalkLine[] lines, int i)
        {
            SidewalkLine a = lines[i];
            List<float> pos = new List<float>(10) { a.min, a.max };
            List<int> cross = new List<int>(10) { -1, -1 };

            for (int j = 0; j < lines.Length; j++)
            {
                if (i == j) continue;
                SidewalkLine b = lines[j];
                if (b.eastWest == a.eastWest) continue;
                // Crossing point is (x = NS line coord, z = EW line coord): along each line's running axis
                // the event sits at the OTHER line's fixed coord.
                float alongA = b.coord;
                float alongB = a.coord;
                if (alongA < a.min - Eps || alongA > a.max + Eps) continue;
                if (alongB < b.min - Eps || alongB > b.max + Eps) continue;
                pos.Add(alongA);
                cross.Add(j);
            }

            // insertion sort (ascending pos), keeping cross parallel
            for (int x = 1; x < pos.Count; x++)
            {
                float p = pos[x];
                int c = cross[x];
                int y = x - 1;
                while (y >= 0 && pos[y] > p)
                {
                    pos[y + 1] = pos[y];
                    cross[y + 1] = cross[y];
                    y--;
                }
                pos[y + 1] = p;
                cross[y + 1] = c;
            }

            // collapse duplicates (keep the crossing entry when there is one)
            List<float> outPos = new List<float>(pos.Count);
            List<int> outCross = new List<int>(pos.Count);
            for (int k = 0; k < pos.Count; k++)
            {
                if (outPos.Count > 0 && Mathf.Abs(outPos[outPos.Count - 1] - pos[k]) <= Eps)
                {
                    if (outCross[outCross.Count - 1] < 0 && cross[k] >= 0) outCross[outCross.Count - 1] = cross[k];
                    continue;
                }
                outPos.Add(pos[k]);
                outCross.Add(cross[k]);
            }

            a.eventPos = outPos.ToArray();
            a.eventCross = outCross.ToArray();
            lines[i] = a;
        }

        // ------------------------------------------------------------------ walkers

        private void BuildWalkers()
        {
            int count = WalkerTotal;
            _walkers = new Walker[count];
            _walkerCount = 0;

            _root = new GameObject("TownPedestrians_Walkers");
            _root.transform.SetParent(transform, false);
            _root.transform.localPosition = Vector3.zero;
            _root.transform.localRotation = Quaternion.identity;

            int lineCount = _lines.Length;
            for (int i = 0; i < count; i++)
            {
                int lineIdx = i % lineCount;
                SidewalkLine line = _lines[lineIdx];
                float span = line.max - line.min;
                float margin = Mathf.Min(StartMargin, span * 0.1f);
                float lo = line.min + margin;
                float hi = line.max - margin;

                float pos = lo + (hi - lo) * Hash01(i, 1, 101);
                int dir = Hash01(i, 2, 202) < 0.5f ? -1 : 1;
                pos = SeparateOnLine(i, lineIdx, pos, lo, hi);

                int next = FindNextEventIndex(line, pos, dir);
                if (next < 0)
                {
                    dir = -dir;
                    next = FindNextEventIndex(line, pos, dir);
                }
                if (next < 0) next = 0;

                float speed = Mathf.Lerp(MinSpeed, MaxSpeed, Hash01(i, 3, 303));
                float x = line.eastWest ? pos : line.coord;
                float z = line.eastWest ? line.coord : pos;
                float dirX = line.eastWest ? dir : 0f;
                float dirZ = line.eastWest ? 0f : dir;
                float yaw = Mathf.Atan2(dirX, dirZ) * Mathf.Rad2Deg;
                if (yaw < 0f) yaw += 360f;

                GameObject go = CharacterAssembler.SpawnCustomer(SeedBase + i, _root.transform, new Vector3(x, SidewalkY, z), yaw);

                Walker w = new Walker();
                w.T = go != null ? go.transform : null;
                w.Line = lineIdx;
                w.Dir = dir;
                w.Pos = pos;
                w.NextEvent = next;
                w.Speed = speed;
                w.Yaw = yaw;
                w.Phase = Hash01(i, 4, 404) * (Mathf.PI * 2f);
                w.X = x;
                w.Z = z;
                _walkers[i] = w;
                _walkerCount = i + 1;
            }
        }

        /// <summary>Deterministic start spacing: keeps walkers sharing a line at least Separation metres apart.</summary>
        private float SeparateOnLine(int walkerIndex, int lineIdx, float pos, float lo, float hi)
        {
            float range = hi - lo;
            if (range <= Separation) return pos;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                bool clash = false;
                for (int j = 0; j < walkerIndex; j++)
                {
                    Walker o = _walkers[j];
                    if (o == null || o.Line != lineIdx) continue;
                    if (Mathf.Abs(o.Pos - pos) < Separation) { clash = true; break; }
                }
                if (!clash) return pos;
                pos += 11f;
                while (pos > hi) pos -= range;
            }
            return pos;
        }

        private static int FindNextEventIndex(SidewalkLine line, float fromPos, int dir)
        {
            float[] ev = line.eventPos;
            if (ev == null || ev.Length == 0) return -1;
            if (dir > 0)
            {
                for (int i = 0; i < ev.Length; i++)
                {
                    if (ev[i] > fromPos + Eps) return i;
                }
            }
            else
            {
                for (int i = ev.Length - 1; i >= 0; i--)
                {
                    if (ev[i] < fromPos - Eps) return i;
                }
            }
            return -1;
        }

        // ------------------------------------------------------------------ per-frame update

        private void Update()
        {
            if (!_built) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (dt > MaxStepDt) dt = MaxStepDt;
            float turnLerp = 1f - Mathf.Exp(-TurnRate * dt);

            for (int i = 0; i < _walkerCount; i++)
            {
                Walker w = _walkers[i];
                if (w == null || w.T == null) continue;

                if (w.Pause > 0f)
                {
                    w.Pause -= dt;
                    if (w.Pause > 0f)
                    {
                        w.T.SetPositionAndRotation(new Vector3(w.X, SidewalkY, w.Z), Quaternion.Euler(0f, w.Yaw, 0f));
                        continue;
                    }
                    w.Pause = 0f;
                }

                SidewalkLine line = _lines[w.Line];
                float target = line.eventPos[w.NextEvent];
                float remaining = Mathf.Abs(target - w.Pos);
                float step = w.Speed * dt;

                if (step >= remaining)
                {
                    w.Pos = target;
                    ArriveAtEvent(w, i);
                    line = _lines[w.Line];
                }
                else
                {
                    w.Pos += w.Dir * step;
                }

                if (line.eastWest) { w.X = w.Pos; w.Z = line.coord; }
                else { w.X = line.coord; w.Z = w.Pos; }

                float dirX = line.eastWest ? w.Dir : 0f;
                float dirZ = line.eastWest ? 0f : w.Dir;
                float targetYaw = Mathf.Atan2(dirX, dirZ) * Mathf.Rad2Deg;
                w.Yaw = Mathf.LerpAngle(w.Yaw, targetYaw, turnLerp);
                if (w.Yaw < 0f) w.Yaw += 360f;
                else if (w.Yaw >= 360f) w.Yaw -= 360f;

                float bob;
                if (w.Pause > 0f)
                {
                    bob = 0f;
                }
                else
                {
                    w.Phase += dt * (BobRate * w.Speed / ReferenceWalkSpeed);
                    if (w.Phase > Mathf.PI * 2f) w.Phase -= Mathf.PI * 2f;
                    bob = BobAmplitude * Mathf.Abs(Mathf.Sin(w.Phase));
                }

                w.T.SetPositionAndRotation(new Vector3(w.X, SidewalkY + bob, w.Z), Quaternion.Euler(0f, w.Yaw, 0f));
            }
        }

        /// <summary>Event arrival: straight / turn onto the crossing line / reverse, plus the occasional hash pause.</summary>
        private void ArriveAtEvent(Walker w, int walkerIndex)
        {
            SidewalkLine line = _lines[w.Line];
            int e = w.NextEvent;
            int decisions = w.Decisions++;
            int cross = line.eventCross[e];
            bool canContinue = e + w.Dir >= 0 && e + w.Dir < line.eventPos.Length;

            if (Hash01(walkerIndex, decisions, 29) < PauseChance)
            {
                w.Pause = MinPause + (MaxPause - MinPause) * Hash01(walkerIndex, decisions, 31);
            }

            if (canContinue)
            {
                if (cross < 0 || Hash01(walkerIndex, decisions, 17) < StraightChance)
                {
                    w.NextEvent = e + w.Dir;
                    return;
                }
                TurnOnto(w, cross, line.coord, walkerIndex, decisions, e);
                return;
            }

            if (cross >= 0)
            {
                TurnOnto(w, cross, line.coord, walkerIndex, decisions, e);
                return;
            }

            // Dead end without a crossing: reverse on the same line.
            w.Dir = -w.Dir;
            w.NextEvent = e + w.Dir;
        }

        private void TurnOnto(Walker w, int crossLine, float onCoord, int walkerIndex, int decisions, int oldEvent)
        {
            SidewalkLine b = _lines[crossLine];
            int dir = Hash01(walkerIndex, decisions, 41) < 0.5f ? -1 : 1;
            int idx = FindNextEventIndex(b, onCoord, dir);
            if (idx < 0)
            {
                dir = -dir;
                idx = FindNextEventIndex(b, onCoord, dir);
            }
            if (idx < 0)
            {
                // Crossing line has no room in either direction: stay on the current line instead.
                SidewalkLine a = _lines[w.Line];
                if (oldEvent + w.Dir < 0 || oldEvent + w.Dir >= a.eventPos.Length) w.Dir = -w.Dir;
                w.NextEvent = oldEvent + w.Dir;
                return;
            }
            w.Line = crossLine;
            w.Pos = onCoord;
            w.Dir = dir;
            w.NextEvent = idx;
        }

        // ------------------------------------------------------------------ deterministic hash

        private static float Hash01(int a, int b, int salt)
        {
            unchecked
            {
                int h = a * 73856093 ^ b * 19349663 ^ salt * 83492791;
                h ^= h >> 13; h *= 1274126177; h ^= h >> 16;
                return (h & 0xffff) / 65535f;
            }
        }
    }
}
