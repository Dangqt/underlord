using System;
using System.Collections.Generic;
using Underlord.Core;
using Underlord.Gameplay.Characters;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Underlord.Gameplay
{
    /// <summary>
    /// Ambient town life on City_Ashford: 30 procedural pedestrians (CharacterAssembler.SpawnCustomer,
    /// seeds 9000..9029) that walk the sidewalks of the level-1 GrandTownPlan streets (compact layout v5,
    /// docs/team/ashford-compact-v5-lod-nav.md §A).
    ///
    /// PLAN SOURCE: GrandTownPlan.Build("ashford", 1234) at Start. Level-1 streets (unlockLevel &lt;= 1,
    /// StreetKind.Alley skipped) on the v5 grid: Main St West + Main St (merged, z = 30, width 7.0 -&gt; lines
    /// z = 25.75 / 34.25), South Street (z = -20, w 6.0 -&gt; -23.75 / -16.25), North Street (z = 80, w 6.0 -&gt;
    /// 76.25 / 83.75), Commerce Row (z = 110, w 7.5 -&gt; 105.5 / 114.5), Downtown Avenue (x = -100, w 7.5 -&gt;
    /// -104.5 / -95.5), Founders Avenue (x = -28, w 6.0 -&gt; -31.75 / -24.25), Center Street (x = 44, w 6.0 -&gt;
    /// 40.25 / 47.75), East Avenue (x = 116, w 6.0 -&gt; 112.25 / 119.75). Main St East, Motel Strip and every
    /// outer street are unlockLevel &gt; 1 and excluded (if a plan ever opens one, it is clipped 2 m before every
    /// locked-district gate arch).
    /// Each street gives two sidewalk lines: EW street -&gt; z = centerCoord +- (width/2 + SidewalkInset) m,
    /// x in [from..to]; NS street -&gt; x = centerCoord +- (width/2 + SidewalkInset) m, z in [from..to].
    /// Compact v5: SidewalkInset = 0.75 m = the mid-line of the 1.5 m sidewalk band; walkers are never on
    /// asphalt except when crossing a junction on their own line.
    /// Collinear touching lines are merged (Main St West z=25.75/34.25 joins Main St z=25.75/34.25 at x=0
    /// into z=25.75/34.25, x=-100..120): 9 level-1 streets -&gt; 16 merged sidewalk lines.
    ///
    /// SAFETY CLAMPS (build time, deterministic; verified offline against the v5 plan):
    ///   * Rework sites: a line that runs through (or along the boundary of) a layout.reworkSites rect
    ///     is nudged ReworkClearance (0.35 m) off the rect toward the street so no walker touches the
    ///     reserved authored footprints (Main St south line z=25.75 -&gt; 26.35 beside row_a -20..38 x 4..26
    ///     and carwash 53..84 x 9.5..26; north line z=34.25 -&gt; 33.65 beside motel -21..31 x 34..56.5;
    ///     North Street north line z=83.75 -&gt; 83.15 beside shroom 27..34.5 x 83.5..91; the kiosk rect
    ///     (83..109 x 16.5..25.5) is already 0.85 m clear of the nudged south line; Center Street west
    ///     line x=40.25 is 2.25 m clear of row_a (maxX 38); all other lines clear every rect by &gt;= 0.35 m;
    ///     the nudged lines stay inside their 1.5 m sidewalk band and outside the asphalt).
    ///   * Gate barriers: every district with unlockLevel &gt; 1 puts a gate arch on its border; lines
    ///     that run through it are cut GateClearance (2 m) on both sides and the piece that has no
    ///     crossing with the remaining sidewalk network is dropped (no routing past the gate). In v5 no
    ///     level-1 sidewalk line passes through a gate, so all 16 lines survive the clip.
    ///   * World bounds: lines outside layout.worldBounds are dropped (all 16 are in bounds).
    ///   * Line ends: an end that stops inside another street's asphalt is trimmed back to the
    ///     sidewalk corner (kept crossing line, else the cross street's kerb-side sidewalk band), so
    ///     nobody reverses in the middle of a junction (EW lines: x -100 -&gt; -95.5 at Downtown Ave, South /
    ///     North Street max 250 -&gt; 246.0 at Foundry Ave; NS lines: z -60 -&gt; -55.5 at Bayfront Blvd,
    ///     z 110 -&gt; 105.5 at Commerce Row). All 16 lines remain (every level-1 street keeps both lines).
    ///
    /// ROUTING (deterministic, zero per-frame allocations): each line carries the sorted list of its
    /// event points = both line ends + every intersection with a perpendicular level-1 sidewalk line
    /// (the sidewalk corner of a junction). A walker moves along its line at 1.0..1.8 m/s to the next
    /// event; on arrival an integer hash decides: at a crossing 60% continue straight, else turn onto
    /// the crossing line (direction hashed, always to a side that has a next event); at a line end it
    /// turns onto the crossing line if there is one, otherwise reverses. Every turn happens exactly on
    /// the shared line point, so there are NO teleports.
    ///
    /// CROSSINGS: every perpendicular street of the plan (locked streets and alleys included) whose span
    /// covers the line contributes a crossing zone = the interval its asphalt plus the 0.75 m sidewalk inset
    /// covers along the line (zoneLo/zoneHi). Walkers never stop inside a crossing zone (no shop spot is
    /// placed there and pauses only trigger at shop spots) and cross it CrossSpeedBoost (1.18x) faster.
    /// Line ends that would stop inside another street's asphalt (South / North Street on Downtown or
    /// Foundry Avenue, the NS streets on Commerce Row / Bayfront Boulevard, ...) are trimmed back to the
    /// sidewalk corner at build time.
    ///
    /// WINDOW-SHOPPING / RESTING (deterministic via Hash01, no UnityEngine.Random): each line gets
    /// mid-block shop spots (ShopSpacing ~22 m, kept ShopEventClear 4.5 m away from every corner and
    /// out of crossing zones). A walker reaching a spot hashes whether to linger: near a Plaza/Park
    /// rect (layout.places, within RestPlazaRadius = 14 m) the ~40% of walkers with the "linger" trait
    /// take a bench rest pause of 2..6 s; elsewhere a walker may window-shop for 1.4..3.0 s. While
    /// paused the walker turns to face the building side of its sidewalk (line.buildingYaw) and
    /// resumes its route afterwards. Walkers are distributed across all lines proportional to line
    /// length (every line gets at least one, 30 walkers over 16 lines).
    ///
    /// MOTION: root y = 0.10 m (sidewalk top) + 0.02 * |sin(phase)| walk bob; yaw = atan2(dir.x, dir.z)
    /// in degrees, smoothed with Mathf.LerpAngle at ~10 rad/s. No Lights are added here (CharacterAssembler
    /// attaches CharacterFillLight itself), no colliders are added here, no WorldState / CityState access,
    /// no timeScale / input.
    ///
    /// SELF-BOOTSTRAP: RuntimeInitializeOnLoadMethod(AfterSceneLoad) subscribes SceneManager.sceneLoaded
    /// and EnsureInActiveScene() creates "TownPedestrians" when the active scene name contains "Ashford"
    /// (case-insensitive) and Instance == null.
    ///
    /// READ-OUTS: Instance, WalkerCount (30), WalkerPosition(i), WalkerYaw(i), IsBuilt, LineCount.
    /// UNITY-UNVERIFIED (no Editor on this machine): rendered look, nameplate clutter (CharacterAssembler
    /// attaches a CharacterNameplate child to non-player characters; it shows within 6 m), the
    /// CharacterWalkAnimator gait while a walker is paused facing a shop front, and whether shop spots
    /// visually line up with the benches/windows the other town kits place.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class TownPedestrians : MonoBehaviour
    {
        public const string AshfordSceneToken = "Ashford";
        public const string PlanCityId = "ashford";
        public const int PlanSeed = 1234;
        public const int WalkerTotal = 30;
        public const int SeedBase = 9000;
        public const int MaxUnlockLevel = 1;

        /// <summary>Sidewalk top height (metres). Authoring convention for the reworked town.</summary>
        public const float SidewalkY = 0.10f;
        /// <summary>Sidewalk line distance beyond the asphalt edge: line = width/2 + 0.75 from the centreline (mid-line of the 1.5 m sidewalk band, compact layout v5: Main St 25.75 / 34.25).</summary>
        public const float SidewalkInset = 0.75f;
        public const float MinSpeed = 1.0f;
        public const float MaxSpeed = 1.8f;
        public const float TurnRate = 10f;
        public const float BobAmplitude = 0.02f;
        public const float BobRate = 9f;
        public const float ReferenceWalkSpeed = 1.45f;
        /// <summary>Bench / plaza rest pause range (seconds).</summary>
        public const float MinPause = 2f;
        public const float MaxPause = 6f;
        /// <summary>Window-shop pause range (seconds).</summary>
        public const float MinShopPause = 1.4f;
        public const float MaxShopPause = 3.0f;
        public const float LingerTraitChance = 0.40f;
        public const float RestPauseChance = 0.80f;
        public const float ShopPauseChance = 0.45f;
        /// <summary>Small hurry factor while inside a road-mouth crossing zone.</summary>
        public const float CrossSpeedBoost = 1.18f;
        public const float StraightChance = 0.60f;
        public const float StartMargin = 2f;
        public const float Separation = 8f;
        /// <summary>Gap kept between a sidewalk line and any reserved rework-site footprint.</summary>
        public const float ReworkClearance = 0.35f;
        /// <summary>Gap kept between a walker line end and a locked-district gate arch.</summary>
        public const float GateClearance = 2.0f;
        public const float ShopSpacing = 22f;
        public const float ShopEndMargin = 5f;
        public const float ShopEventClear = 4.5f;
        public const float RestPlazaRadius = 14f;
        private const float Eps = 0.01f;
        private const float MaxStepDt = 0.05f;
        private const float MinLineLength = 4f;

        private static readonly float[] NoFloats = new float[0];
        private static readonly bool[] NoBools = new bool[0];

        /// <summary>One sidewalk line of a level-1 street plus its precomputed events (sorted ascending).</summary>
        private struct SidewalkLine
        {
            public string streetName;
            public bool eastWest;
            public float coord;         // z for east-west lines, x for north-south lines
            public float min;           // along-axis extents (x for EW, z for NS)
            public float max;
            public float streetCenter;  // centre axis coordinate of the street
            public float buildingYaw;   // yaw (deg) facing away from the asphalt, toward the buildings
            public bool gatedPiece;     // true when the line was cut at a gate barrier
            public float[] eventPos;    // sorted event coordinates along the running axis (ends + crossings)
            public int[] eventCross;    // crossing line index at that event, or -1 for a plain line end
            public float[] zoneLo;      // road-mouth crossing zone intervals along the running axis (sorted)
            public float[] zoneHi;
            public float[] shopPos;     // sorted mid-block window-shop / bench stop coordinates
            public bool[] shopRest;     // true when the spot is near a Plaza/Park (bench rest 2..6 s)
        }

        private sealed class Walker
        {
            public Transform T;       // spawned character GO (CharacterAssembler root)
            public int Line;
            public int Dir;           // +1 toward line.max, -1 toward line.min
            public float Pos;         // along-axis coordinate on Line
            public int NextEvent;     // index into Line.eventPos in the direction of travel
            public int NextShop;      // index into Line.shopPos of the next stop ahead, or -1
            public float Speed;
            public float Yaw;         // smoothed yaw, degrees 0..360 (0 = +Z, 90 = +X)
            public float Phase;       // walk bob phase (radians)
            public float Pause;       // remaining pause seconds (0 = walking)
            public float ShopYaw;     // facing yaw during a window-shop / rest pause
            public bool Linger;       // hashed trait: takes long bench/plaza rests (2..6 s)
            public int Decisions;     // hash counter for turn decisions
            public int Stops;         // hash counter for shop / rest decisions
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
                    line.streetCenter = s.centerCoord;
                    if (s.eastWest) line.buildingYaw = side > 0 ? 0f : 180f;
                    else line.buildingYaw = side > 0 ? 90f : 270f;
                    AddOrMerge(raw, line);
                }
            }

            // Keep the walkers out of the reserved rework-site footprints (nudge off any overlap/boundary).
            if (layout.reworkSites != null)
            {
                for (int i = 0; i < raw.Count; i++)
                {
                    SidewalkLine line = raw[i];
                    for (int r = 0; r < layout.reworkSites.Count; r++)
                    {
                        TownReworkSite site = layout.reworkSites[r];
                        if (site == null) continue;
                        NudgeAwayFromRework(ref line, site.rect);
                    }
                    raw[i] = line;
                }
            }

            // Clip at locked-district gate barriers and drop pieces cut off from the network.
            List<SidewalkLine> kept = ClipAtGates(raw, layout);

            TownRect bounds = layout.worldBounds;
            List<SidewalkLine> inBounds = new List<SidewalkLine>(kept.Count);
            for (int i = 0; i < kept.Count; i++)
            {
                SidewalkLine line = kept[i];
                if (line.max - line.min < MinLineLength) continue;
                if (!InsideWorldBounds(bounds, line)) continue;
                inBounds.Add(line);
            }

            // Trim line ends that stop inside another street's asphalt back to the sidewalk corner.
            ClampLineEnds(inBounds, layout);

            SidewalkLine[] lines = inBounds.ToArray();
            for (int i = 0; i < lines.Length; i++)
            {
                BuildEvents(lines, i);
            }
            for (int i = 0; i < lines.Length; i++)
            {
                BuildZones(lines, i, layout);
            }
            for (int i = 0; i < lines.Length; i++)
            {
                BuildShopSpots(lines, i, layout);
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

        /// <summary>Pushes a line off a rework-site rect (overlap or boundary touch) by ReworkClearance toward the buildings side of the site edge.</summary>
        private static void NudgeAwayFromRework(ref SidewalkLine line, TownRect r)
        {
            if (line.eastWest)
            {
                if (line.max <= r.minX - 0.5f || line.min >= r.maxX + 0.5f) return;
                if (line.coord < r.minZ - 0.05f || line.coord > r.maxZ + 0.05f) return;
                line.coord = line.coord >= (r.minZ + r.maxZ) * 0.5f ? r.maxZ + ReworkClearance : r.minZ - ReworkClearance;
            }
            else
            {
                if (line.max <= r.minZ - 0.5f || line.min >= r.maxZ + 0.5f) return;
                if (line.coord < r.minX - 0.05f || line.coord > r.maxX + 0.05f) return;
                line.coord = line.coord >= (r.minX + r.maxX) * 0.5f ? r.maxX + ReworkClearance : r.minX - ReworkClearance;
            }
        }

        /// <summary>
        /// Cuts every line that runs through a gate arch (district unlockLevel &gt; 1) GateClearance before and
        /// after the gate, then drops gate-cut pieces that have no crossing with the remaining sidewalk net.
        /// </summary>
        private static List<SidewalkLine> ClipAtGates(List<SidewalkLine> lines, GrandTownLayout layout)
        {
            List<SidewalkLine> current = new List<SidewalkLine>(lines);
            if (layout.districts != null)
            {
                for (int d = 0; d < layout.districts.Count; d++)
                {
                    DistrictSpec g = layout.districts[d];
                    if (g == null || g.unlockLevel <= MaxUnlockLevel || g.gateSpan <= 0f) continue;
                    for (int i = current.Count - 1; i >= 0; i--)
                    {
                        SidewalkLine line = current[i];
                        float perp, along;
                        if (line.eastWest)
                        {
                            if (!g.gateOnEastWestRoad) continue;
                            perp = Mathf.Abs(line.coord - g.gateZ);
                            along = g.gateX;
                        }
                        else
                        {
                            if (g.gateOnEastWestRoad) continue;
                            perp = Mathf.Abs(line.coord - g.gateX);
                            along = g.gateZ;
                        }
                        if (perp > g.gateSpan * 0.5f + 1.5f) continue;
                        if (along <= line.min + GateClearance + 1f || along >= line.max - GateClearance - 1f) continue;

                        SidewalkLine left = line;
                        left.max = along - GateClearance;
                        left.gatedPiece = true;
                        SidewalkLine right = line;
                        right.min = along + GateClearance;
                        right.gatedPiece = true;
                        current.RemoveAt(i);
                        if (left.max - left.min >= MinLineLength) current.Add(left);
                        if (right.max - right.min >= MinLineLength) current.Add(right);
                    }
                }
            }

            List<SidewalkLine> kept = new List<SidewalkLine>(current.Count);
            for (int i = 0; i < current.Count; i++)
            {
                SidewalkLine line = current[i];
                if (!line.gatedPiece || HasCrossing(current, i)) kept.Add(line);
            }
            return kept;
        }

        private static bool HasCrossing(List<SidewalkLine> lines, int idx)
        {
            SidewalkLine a = lines[idx];
            for (int j = 0; j < lines.Count; j++)
            {
                if (j == idx) continue;
                SidewalkLine b = lines[j];
                if (b.eastWest == a.eastWest) continue;
                if (b.coord < a.min - Eps || b.coord > a.max + Eps) continue;
                if (a.coord < b.min - Eps || a.coord > b.max + Eps) continue;
                return true;
            }
            return false;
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

        // ------------------------------------------------------------------ clamps & crossing zones

        /// <summary>
        /// Trims any line end that stops inside another street's asphalt (e.g. Main St ending on East
        /// Avenue, the NS level-1 lines ending on Commerce Row / Bayfront Boulevard) back to the
        /// sidewalk corner: the kept sidewalk line of the cross street
        /// when it lies inside this line's span, otherwise the cross street's kerb-side sidewalk band
        /// (SidewalkInset outside its asphalt). Removes the mid-junction reversals of the raw plan lines.
        /// </summary>
        private static void ClampLineEnds(List<SidewalkLine> lines, GrandTownLayout layout)
        {
            if (layout == null || layout.streets == null) return;
            for (int i = 0; i < lines.Count; i++)
            {
                SidewalkLine line = lines[i];
                line.min = ClampOneEnd(lines, line, line.min, true, layout);
                line.max = ClampOneEnd(lines, line, line.max, false, layout);
                if (line.max - line.min < MinLineLength)
                {
                    lines.RemoveAt(i);
                    i--;
                    continue;
                }
                lines[i] = line;
            }
        }

        private static float ClampOneEnd(List<SidewalkLine> lines, SidewalkLine line, float end, bool isMin, GrandTownLayout layout)
        {
            for (int s = 0; s < layout.streets.Count; s++)
            {
                StreetSpec st = layout.streets[s];
                if (st == null || st.width <= 0f) continue;
                if (st.eastWest == line.eastWest) continue;
                float half = st.width * 0.5f;
                float spanA = Mathf.Min(st.from, st.to);
                float spanB = Mathf.Max(st.from, st.to);
                if (line.coord < spanA - Eps || line.coord > spanB + Eps) continue;
                float crossCoord = st.centerCoord;
                if (Mathf.Abs(end - crossCoord) > half - Eps) continue; // end is not inside the cross street's asphalt

                // 1) Prefer the kept crossing line of that street that lies inside this line's span.
                float best = float.NaN;
                float bestDist = float.MaxValue;
                for (int j = 0; j < lines.Count; j++)
                {
                    SidewalkLine b = lines[j];
                    if (b.eastWest == line.eastWest) continue;
                    if (Mathf.Abs(b.coord - crossCoord) > half + 2f) continue;
                    if (b.coord <= line.min + 1f || b.coord >= line.max - 1f) continue;
                    float d = Mathf.Abs(b.coord - end);
                    if (d < bestDist) { bestDist = d; best = b.coord; }
                }
                if (!float.IsNaN(best)) return best;

                // 2) No kept sidewalk line of that street: stop at its kerb-side sidewalk band.
                return isMin ? crossCoord + half + SidewalkInset : crossCoord - half - SidewalkInset;
            }
            return end;
        }

        /// <summary>
        /// Road-mouth crossing zones of line i, straight from the plan: every perpendicular street whose
        /// span covers this line's fixed coordinate contributes the interval its asphalt (plus the 0.75 m
        /// sidewalk inset on both sides) covers along this line. Includes locked streets and alleys, so a
        /// walker never stops inside any carriageway (even where the cross street has no kept walker line).
        /// </summary>
        private static void BuildZones(SidewalkLine[] lines, int i, GrandTownLayout layout)
        {
            SidewalkLine line = lines[i];
            line.zoneLo = NoFloats;
            line.zoneHi = NoFloats;
            if (layout == null || layout.streets == null) { lines[i] = line; return; }
            List<float> lo = new List<float>(8);
            List<float> hi = new List<float>(8);
            for (int s = 0; s < layout.streets.Count; s++)
            {
                StreetSpec st = layout.streets[s];
                if (st == null || st.width <= 0f) continue;
                if (st.eastWest == line.eastWest) continue;
                float spanA = Mathf.Min(st.from, st.to);
                float spanB = Mathf.Max(st.from, st.to);
                if (line.coord < spanA - Eps || line.coord > spanB + Eps) continue;
                float half = st.width * 0.5f + SidewalkInset;
                float a = Mathf.Max(line.min, st.centerCoord - half);
                float b = Mathf.Min(line.max, st.centerCoord + half);
                if (b - a <= 0.5f) continue;
                lo.Add(a);
                hi.Add(b);
            }
            line.zoneLo = lo.Count > 0 ? lo.ToArray() : NoFloats;
            line.zoneHi = hi.Count > 0 ? hi.ToArray() : NoFloats;
            lines[i] = line;
        }

        private static bool InZone(SidewalkLine line, float pos)
        {
            float[] lo = line.zoneLo;
            if (lo == null) return false;
            float[] hi = line.zoneHi;
            for (int k = 0; k < lo.Length; k++)
            {
                if (pos > lo[k] && pos < hi[k]) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ shop / rest spots

        private static void BuildShopSpots(SidewalkLine[] lines, int i, GrandTownLayout layout)
        {
            SidewalkLine line = lines[i];
            float a = line.min + ShopEndMargin;
            float b = line.max - ShopEndMargin;
            if (b - a < 8f)
            {
                line.shopPos = NoFloats;
                line.shopRest = NoBools;
                lines[i] = line;
                return;
            }
            int n = Mathf.Clamp(Mathf.FloorToInt((b - a) / ShopSpacing), 1, 16);
            float step = (b - a) / n;
            List<float> pos = new List<float>(n);
            List<bool> rest = new List<bool>(n);
            for (int k = 0; k < n; k++)
            {
                float p = a + step * (k + 0.5f) + (Hash01(i, k, 71) - 0.5f) * step * 0.5f;
                if (p < a) p = a;
                if (p > b) p = b;
                if (!IsShopSpotValid(line, p)) continue;
                float x = line.eastWest ? p : line.coord;
                float z = line.eastWest ? line.coord : p;
                pos.Add(p);
                rest.Add(NearPlazaOrPark(layout, x, z));
            }
            line.shopPos = pos.Count > 0 ? pos.ToArray() : NoFloats;
            line.shopRest = rest.Count > 0 ? rest.ToArray() : NoBools;
            lines[i] = line;
        }

        private static bool IsShopSpotValid(SidewalkLine line, float p)
        {
            float[] ev = line.eventPos;
            if (ev == null || ev.Length == 0) return false;
            for (int k = 0; k < ev.Length; k++)
            {
                if (Mathf.Abs(ev[k] - p) < ShopEventClear) return false;
            }
            if (line.zoneLo != null)
            {
                for (int k = 0; k < line.zoneLo.Length; k++)
                {
                    if (p > line.zoneLo[k] - Eps && p < line.zoneHi[k] + Eps) return false;
                }
            }
            return true;
        }

        private static bool NearPlazaOrPark(GrandTownLayout layout, float x, float z)
        {
            if (layout == null || layout.places == null) return false;
            float r2 = RestPlazaRadius * RestPlazaRadius;
            for (int i = 0; i < layout.places.Count; i++)
            {
                TownPlaceSpec p = layout.places[i];
                if (p == null) continue;
                if (p.kind != PlaceKind.Plaza && p.kind != PlaceKind.Park) continue;
                float dx = 0f;
                if (x < p.rect.minX) dx = p.rect.minX - x; else if (x > p.rect.maxX) dx = x - p.rect.maxX;
                float dz = 0f;
                if (z < p.rect.minZ) dz = p.rect.minZ - z; else if (z > p.rect.maxZ) dz = z - p.rect.maxZ;
                if (dx * dx + dz * dz <= r2) return true;
            }
            return false;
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
            int[] assign = AllocateLines(count, lineCount);

            for (int i = 0; i < count; i++)
            {
                int lineIdx = assign[i];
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

                // Staggered seeds 9000..9029: CharacterAssembler.SpawnCustomer draws build / head / hair /
                // palette / outfit from the seed so every walker looks different.
                GameObject go = CharacterAssembler.SpawnCustomer(SeedBase + i, _root.transform, new Vector3(x, SidewalkY, z), yaw);

                Walker w = new Walker();
                w.T = go != null ? go.transform : null;
                w.Line = lineIdx;
                w.Dir = dir;
                w.Pos = pos;
                w.NextEvent = next;
                w.NextShop = FindNextShopIndex(line, pos, dir);
                w.Speed = speed;
                w.Yaw = yaw;
                w.Phase = Hash01(i, 4, 404) * (Mathf.PI * 2f);
                w.Linger = Hash01(i, 8, 808) < LingerTraitChance;
                w.ShopYaw = line.buildingYaw;
                w.X = x;
                w.Z = z;
                _walkers[i] = w;
                _walkerCount = i + 1;
            }
        }

        /// <summary>Gives every line one walker, then hands the rest to the longest per-walker lines (hashed ties).</summary>
        private int[] AllocateLines(int walkers, int lineCount)
        {
            int[] perLine = new int[lineCount];
            for (int l = 0; l < lineCount; l++) perLine[l] = 1;
            int extra = walkers - lineCount;
            for (int r = 0; r < extra; r++)
            {
                int pick = -1;
                float bestScore = -1f;
                float bestTie = 2f;
                for (int l = 0; l < lineCount; l++)
                {
                    float len = _lines[l].max - _lines[l].min;
                    float score = len / perLine[l];
                    float tie = Hash01(l, r, 53);
                    if (score > bestScore + 1e-3f || (Mathf.Abs(score - bestScore) <= 1e-3f && tie < bestTie))
                    {
                        bestScore = score;
                        bestTie = tie;
                        pick = l;
                    }
                }
                if (pick < 0) break;
                perLine[pick]++;
            }

            int[] assign = new int[walkers];
            int n = 0;
            for (int l = 0; l < lineCount && n < walkers; l++)
            {
                for (int k = 0; k < perLine[l] && n < walkers; k++) assign[n++] = l;
            }
            while (n < walkers) assign[n++] = 0;

            // Deterministic Fisher-Yates so the seed (walker index) is spread over the lines.
            for (int i = walkers - 1; i > 0; i--)
            {
                int j = (int)(Hash01(i, 7, 61) * (i + 1));
                if (j > i) j = i;
                if (j < 0) j = 0;
                int t = assign[i];
                assign[i] = assign[j];
                assign[j] = t;
            }
            return assign;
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

        private static int FindNextShopIndex(SidewalkLine line, float fromPos, int dir)
        {
            float[] sp = line.shopPos;
            if (sp == null || sp.Length == 0) return -1;
            if (dir > 0)
            {
                for (int i = 0; i < sp.Length; i++)
                {
                    if (sp[i] > fromPos + Eps) return i;
                }
            }
            else
            {
                for (int i = sp.Length - 1; i >= 0; i--)
                {
                    if (sp[i] < fromPos - Eps) return i;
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
                        // Standing at the shop front / bench: turn toward the building side, no bob.
                        w.Yaw = Mathf.LerpAngle(w.Yaw, w.ShopYaw, turnLerp);
                        if (w.Yaw < 0f) w.Yaw += 360f;
                        else if (w.Yaw >= 360f) w.Yaw -= 360f;
                        w.T.SetPositionAndRotation(new Vector3(w.X, SidewalkY, w.Z), Quaternion.Euler(0f, w.Yaw, 0f));
                        continue;
                    }
                    w.Pause = 0f;
                }

                SidewalkLine line = _lines[w.Line];
                float eventTarget = line.eventPos[w.NextEvent];
                float stopTarget = eventTarget;
                bool stopIsShop = false;
                int shopIdx = w.NextShop;
                if (shopIdx >= 0 && line.shopPos != null && shopIdx < line.shopPos.Length)
                {
                    float sp = line.shopPos[shopIdx];
                    float dShop = (sp - w.Pos) * w.Dir;
                    float dEvent = (eventTarget - w.Pos) * w.Dir;
                    if (dShop > Eps && dShop <= dEvent + Eps)
                    {
                        stopTarget = sp;
                        stopIsShop = true;
                    }
                }

                float remaining = Mathf.Abs(stopTarget - w.Pos);
                float step = w.Speed * dt;
                if (InZone(line, w.Pos)) step *= CrossSpeedBoost;

                if (step >= remaining)
                {
                    w.Pos = stopTarget;
                    if (stopIsShop)
                    {
                        ArriveAtShop(w, i);
                        w.NextShop = FindNextShopIndex(line, w.Pos, w.Dir);
                    }
                    else
                    {
                        ArriveAtEvent(w, i);
                        line = _lines[w.Line];
                        w.NextShop = FindNextShopIndex(line, w.Pos, w.Dir);
                    }
                }
                else
                {
                    w.Pos += w.Dir * step;
                }

                if (line.eastWest) { w.X = w.Pos; w.Z = line.coord; }
                else { w.X = line.coord; w.Z = w.Pos; }

                float targetYaw;
                if (w.Pause > 0f)
                {
                    targetYaw = w.ShopYaw;
                }
                else
                {
                    float dirX = line.eastWest ? w.Dir : 0f;
                    float dirZ = line.eastWest ? 0f : w.Dir;
                    targetYaw = Mathf.Atan2(dirX, dirZ) * Mathf.Rad2Deg;
                }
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

        /// <summary>Shop-spot arrival: hashed window-shop (1.4..3.0 s) or bench/plaza rest (2..6 s), facing the building side.</summary>
        private void ArriveAtShop(Walker w, int walkerIndex)
        {
            SidewalkLine line = _lines[w.Line];
            int idx = w.NextShop;
            if (line.shopPos == null || line.shopRest == null || idx < 0 || idx >= line.shopPos.Length || idx >= line.shopRest.Length) return;
            bool rest = line.shopRest[idx];
            int stop = w.Stops++;
            float roll = Hash01(walkerIndex, stop, 83);
            float roll2 = Hash01(walkerIndex, stop, 89);
            if (rest)
            {
                if (w.Linger)
                {
                    if (roll < RestPauseChance)
                    {
                        w.Pause = MinPause + (MaxPause - MinPause) * roll2;
                        w.ShopYaw = line.buildingYaw;
                    }
                }
                else if (roll < ShopPauseChance)
                {
                    w.Pause = MinShopPause + (MaxShopPause - MinShopPause) * roll2;
                    w.ShopYaw = line.buildingYaw;
                }
            }
            else if (roll < (w.Linger ? ShopPauseChance * 0.8f : ShopPauseChance))
            {
                w.Pause = MinShopPause + (MaxShopPause - MinShopPause) * roll2;
                w.ShopYaw = line.buildingYaw;
            }
        }

        /// <summary>Event arrival: straight / turn onto the crossing line / reverse (never pauses inside a crossing).</summary>
        private void ArriveAtEvent(Walker w, int walkerIndex)
        {
            SidewalkLine line = _lines[w.Line];
            int e = w.NextEvent;
            int decisions = w.Decisions++;
            int cross = line.eventCross[e];
            bool canContinue = e + w.Dir >= 0 && e + w.Dir < line.eventPos.Length;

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
