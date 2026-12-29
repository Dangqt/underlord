using System;
using System.Collections.Generic;
using Underlord.Gameplay;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Alive-NPC presence layer: pure decisions in NpcPresenceRules.cs (look-at hysteresis,
    /// greet edge + cooldown, talk-loop cadence + catch-up, sale targeting, planar distance) and
    /// source guards for the NpcCharacterPresenter wiring (animator lookup, SalePoint hook,
    /// dialogue state, slow probes, no Core writes, no per-frame scene lookups).
    /// </summary>
    public static partial class Tests
    {
        public static IEnumerable<KeyValuePair<string, Action>> NpcPresenceTests()
        {
            List<KeyValuePair<string, Action>> l = new List<KeyValuePair<string, Action>>();
            l.Add(T("NpcPresence_Planar_DistanceSqr_And_Root", NpcPresence_Planar_DistanceSqr_And_Root));
            l.Add(T("NpcPresence_LookAt_Enter_Exit_Hysteresis_NaN", NpcPresence_LookAt_Enter_Exit_Hysteresis_NaN));
            l.Add(T("NpcPresence_Greet_Latch_Hysteresis_Edge_Cooldown", NpcPresence_Greet_Latch_Hysteresis_Edge_Cooldown));
            l.Add(T("NpcPresence_Talk_Stagger_Schedule_ShouldTalk_NextTime", NpcPresence_Talk_Stagger_Schedule_ShouldTalk_NextTime));
            l.Add(T("NpcPresence_Sale_Range_ShopkeeperPriority_Nearest_TieStable", NpcPresence_Sale_Range_ShopkeeperPriority_Nearest_TieStable));
            l.Add(T("NpcPresence_TalkLoop_Simulation_Staggered_NoBurst", NpcPresence_TalkLoop_Simulation_Staggered_NoBurst));
            l.Add(T("NpcPresence_Static_SourceGuards_Rules_Pure_Presenter_Wiring", NpcPresence_Static_SourceGuards_Rules_Pure_Presenter_Wiring));
            return l;
        }

        private const float PEps = 1e-4f;

        private static float Sq(float metres) { return metres * metres; }

        private static void NpcPresence_Planar_DistanceSqr_And_Root()
        {
            Check.Near(25f, NpcPresenceRules.PlanarDistanceSqr(0f, 0f, 3f, 4f), PEps, "3-4-5 sqr");
            Check.Near(5f, NpcPresenceRules.PlanarDistance(0f, 0f, 3f, 4f), PEps, "3-4-5 root");
            Check.Near(0f, NpcPresenceRules.PlanarDistance(1.5f, -2f, 1.5f, -2f), PEps, "same point");
            Check.True(float.IsNaN(NpcPresenceRules.PlanarDistance(float.NaN, 0f, 1f, 1f)), "NaN in -> NaN");
            Check.True(float.IsNaN(NpcPresenceRules.PlanarDistance(float.NaN, 0f, 1f, 1f)), "NaN distance -> NaN (not 0)");
            Check.True(float.IsInfinity(NpcPresenceRules.PlanarDistance(0f, 0f, float.PositiveInfinity, 0f)), "infinite separation stays infinite");
        }

        private static void NpcPresence_LookAt_Enter_Exit_Hysteresis_NaN()
        {
            Check.Near(4.5f, NpcPresenceRules.LookAtEnterMeters, PEps, "enter 4.5");
            Check.Near(5.5f, NpcPresenceRules.LookAtExitMeters, PEps, "exit 5.5");

            // idle: starts looking only inside 4.5 m
            Check.True(NpcPresenceRules.ShouldLookAt(false, 0f), "idle at 0 -> look");
            Check.True(NpcPresenceRules.ShouldLookAt(false, Sq(4.49f)), "idle at 4.49 -> look");
            Check.True(NpcPresenceRules.ShouldLookAt(false, Sq(4.5f)), "idle at 4.5 boundary -> look");
            Check.False(NpcPresenceRules.ShouldLookAt(false, Sq(4.51f)), "idle at 4.51 -> no look");
            Check.False(NpcPresenceRules.ShouldLookAt(false, Sq(5.0f)), "idle at 5.0 (inside exit band) -> no look");
            Check.False(NpcPresenceRules.ShouldLookAt(false, Sq(5.5f)), "idle at 5.5 -> no look (band only latches after looking)");

            // looking: keeps looking until past 5.5 m
            Check.True(NpcPresenceRules.ShouldLookAt(true, Sq(4.5f)), "looking at 4.5 -> keep");
            Check.True(NpcPresenceRules.ShouldLookAt(true, Sq(5.0f)), "looking at 5.0 -> keep");
            Check.True(NpcPresenceRules.ShouldLookAt(true, Sq(5.5f)), "looking at 5.5 boundary -> keep");
            Check.False(NpcPresenceRules.ShouldLookAt(true, Sq(5.51f)), "looking at 5.51 -> release");
            Check.False(NpcPresenceRules.ShouldLookAt(true, float.PositiveInfinity), "no player (inf) -> release");

            // NaN never looks / releases
            Check.False(NpcPresenceRules.ShouldLookAt(false, float.NaN), "NaN idle -> false");
            Check.False(NpcPresenceRules.ShouldLookAt(true, float.NaN), "NaN looking -> false");

            // hysteresis walk: approach to 5.0 (no look) -> step in to 4.4 (look) -> drift out to 5.2 (keep) -> 5.6 (release) -> 5.2 (no relock) -> 4.4 (relock)
            bool looking = false;
            looking = NpcPresenceRules.ShouldLookAt(looking, Sq(5.0f)); Check.False(looking, "walk 5.0");
            looking = NpcPresenceRules.ShouldLookAt(looking, Sq(4.4f)); Check.True(looking, "walk 4.4");
            looking = NpcPresenceRules.ShouldLookAt(looking, Sq(5.2f)); Check.True(looking, "walk 5.2 keeps look");
            looking = NpcPresenceRules.ShouldLookAt(looking, Sq(5.6f)); Check.False(looking, "walk 5.6 releases");
            looking = NpcPresenceRules.ShouldLookAt(looking, Sq(5.2f)); Check.False(looking, "walk 5.2 does not relock");
            looking = NpcPresenceRules.ShouldLookAt(looking, Sq(4.4f)); Check.True(looking, "walk 4.4 relocks");
        }

        private static void NpcPresence_Greet_Latch_Hysteresis_Edge_Cooldown()
        {
            Check.Near(3f, NpcPresenceRules.GreetEnterMeters, PEps, "greet enter 3.0");
            Check.True(NpcPresenceRules.GreetExitMeters > NpcPresenceRules.GreetEnterMeters, "exit band wider than enter");
            Check.Near(20f, NpcPresenceRules.GreetCooldownSeconds, PEps, "cooldown 20 s");

            // latch with hysteresis: enters at 3.0, holds until 3.4
            Check.True(NpcPresenceRules.IsNearForGreet(false, Sq(3.0f)), "latch enters at 3.0");
            Check.False(NpcPresenceRules.IsNearForGreet(false, Sq(3.01f)), "latch does not enter at 3.01");
            Check.False(NpcPresenceRules.IsNearForGreet(false, Sq(3.2f)), "latch does not enter inside the band");
            Check.True(NpcPresenceRules.IsNearForGreet(true, Sq(3.2f)), "latch holds inside the band");
            Check.True(NpcPresenceRules.IsNearForGreet(true, Sq(3.4f)), "latch holds at 3.4");
            Check.False(NpcPresenceRules.IsNearForGreet(true, Sq(3.41f)), "latch drops past 3.4");
            Check.False(NpcPresenceRules.IsNearForGreet(false, float.NaN), "NaN latch false");
            Check.False(NpcPresenceRules.IsNearForGreet(true, float.NaN), "NaN latch false (was near)");

            // rising edge inside 3 m, cooldown elapsed, not in dialogue, no gesture playing
            Check.True(NpcPresenceRules.ShouldGreet(false, false, false, Sq(3.0f), 20f), "first arrival at 3.0 -> wave");
            Check.True(NpcPresenceRules.ShouldGreet(false, false, false, 0f, 1000f), "first arrival at 0 -> wave");
            Check.False(NpcPresenceRules.ShouldGreet(true, false, false, Sq(2.5f), 1000f), "was near -> no repeat");
            Check.False(NpcPresenceRules.ShouldGreet(false, false, false, Sq(3.01f), 1000f), "outside 3.0 -> no wave");
            Check.False(NpcPresenceRules.ShouldGreet(false, false, false, Sq(2.0f), 19.99f), "inside 20 s cooldown -> no wave");
            Check.True(NpcPresenceRules.ShouldGreet(false, false, false, Sq(2.0f), 20f), "cooldown exactly elapsed -> wave");
            Check.False(NpcPresenceRules.ShouldGreet(false, true, false, Sq(2.0f), 1000f), "dialogue open -> no wave");
            Check.False(NpcPresenceRules.ShouldGreet(false, false, true, Sq(2.0f), 1000f), "gesture playing -> no wave");
            Check.False(NpcPresenceRules.ShouldGreet(false, false, false, float.NaN, 1000f), "NaN distance -> no wave");
            Check.False(NpcPresenceRules.ShouldGreet(false, false, false, Sq(2f), float.NaN), "NaN elapsed -> no wave");
            Check.False(NpcPresenceRules.ShouldGreet(false, false, false, Sq(2f), -5f), "negative elapsed -> no wave");

            // simulated approach/depart/return: waves once, no re-wave inside band, waves again after 20 s + leaving 3.4 m
            bool wasNear = false;
            float last = -NpcPresenceRules.GreetCooldownSeconds;
            int waves = 0;
            float[] distances = { 5f, 3.2f, 3.0f, 2.8f, 2.9f, 3.2f, 3.3f, 3.5f, 3.2f, 2.9f, 2.5f, 2.5f };
            float t = 0f;
            int firstWaveAt = -1;
            int secondWaveAt = -1;
            for (int i = 0; i < distances.Length; i++)
            {
                float d = distances[i];
                bool near = NpcPresenceRules.IsNearForGreet(wasNear, Sq(d));
                if (NpcPresenceRules.ShouldGreet(wasNear, false, false, Sq(d), t - last))
                {
                    waves++;
                    last = t;
                    if (firstWaveAt < 0) firstWaveAt = i; else if (secondWaveAt < 0) secondWaveAt = i;
                }
                wasNear = near;
                t += 3f;
            }
            // wave at index 2 (first step to 3.0 m, t = 6 s); the 3.2 m dip (index 8) stays latched after 3.3 m (index 6),
            // the latch only drops at 3.5 m (index 7) and the next approach (index 9, t = 27 s) is 21 s after the first -> waves again;
            // the second wave itself never repeats while the player stays near, and the 20 s cooldown blocks an earlier second wave (t = 18 s).
            Check.Equal(2, waves, "two approaches -> two waves");
            Check.Equal(2, firstWaveAt, "first wave on the 3.0 m rising edge");
            Check.Equal(9, secondWaveAt, "second wave after the latch dropped at 3.5 m and 20 s elapsed");
        }

        private static void NpcPresence_Talk_Stagger_Schedule_ShouldTalk_NextTime()
        {
            Check.Near(1.4f, NpcPresenceRules.TalkGesturePeriodSeconds, PEps, "talk period 1.4 s");

            // deterministic, in range [0, period), distinct keys spread out
            float a1 = NpcPresenceRules.TalkStaggerSeconds(1, 1.4f);
            float a2 = NpcPresenceRules.TalkStaggerSeconds(1, 1.4f);
            Check.Near(a1, a2, 0f, "stagger deterministic for the same key");
            bool sawDifferent = false;
            for (int key = 1; key <= 32; key++)
            {
                float s = NpcPresenceRules.TalkStaggerSeconds(key, 1.4f);
                Check.True(s >= 0f && s < 1.4f, "stagger in [0, period) for key " + key);
                if (key > 1 && Math.Abs(s - a1) > 1e-4f) sawDifferent = true;
            }
            Check.True(sawDifferent, "different keys get different phases");
            Check.Near(0f, NpcPresenceRules.TalkStaggerSeconds(7, 0f), 0f, "zero period -> 0");
            Check.Near(0f, NpcPresenceRules.TalkStaggerSeconds(7, -1f), 0f, "negative period -> 0");
            Check.Near(0f, NpcPresenceRules.TalkStaggerSeconds(7, float.NaN), 0f, "NaN period -> 0");
            Check.Near(0f, NpcPresenceRules.TalkStaggerSeconds(7, float.PositiveInfinity), 0f, "Inf period -> 0");

            // opening schedule
            Check.Near(10.5f, NpcPresenceRules.OpenTalkSchedule(10f, 0.5f, 1.4f), PEps, "now + stagger");
            Check.Near(10f, NpcPresenceRules.OpenTalkSchedule(10f, 0f, 1.4f), PEps, "zero stagger -> now");
            Check.Near(10f, NpcPresenceRules.OpenTalkSchedule(10f, -3f, 1.4f), PEps, "negative stagger -> now");
            Check.Near(10f, NpcPresenceRules.OpenTalkSchedule(10f, float.NaN, 1.4f), PEps, "NaN stagger -> now");
            Check.Near(11.4f, NpcPresenceRules.OpenTalkSchedule(10f, 99f, 1.4f), PEps, "huge stagger clamps to period");
            Check.Near(10f, NpcPresenceRules.OpenTalkSchedule(10f, 0.5f, 0f), PEps, "invalid period -> now");

            // due test
            Check.False(NpcPresenceRules.ShouldTalk(false, 100f, 0f), "closed dialogue never talks");
            Check.False(NpcPresenceRules.ShouldTalk(true, 0.9f, 1f), "not due yet");
            Check.True(NpcPresenceRules.ShouldTalk(true, 1f, 1f), "due exactly at next");
            Check.True(NpcPresenceRules.ShouldTalk(true, 1.5f, 1f), "due past next");
            Check.False(NpcPresenceRules.ShouldTalk(true, float.NaN, 1f), "NaN now");
            Check.False(NpcPresenceRules.ShouldTalk(true, 5f, float.NaN), "NaN next");

            // grid keeping + catch-up clamp
            Check.Near(2.8f, NpcPresenceRules.NextTalkTime(1.4f, 1.4f, 1.4f), PEps, "exact grid step");
            Check.Near(2.8f, NpcPresenceRules.NextTalkTime(1.5f, 1.4f, 1.4f), PEps, "slightly late keeps grid");
            Check.Near(11.4f, NpcPresenceRules.NextTalkTime(10f, 1.4f, 1.4f), PEps, "way late (pause) -> now + period, no burst");
            Check.Near(11.4f, NpcPresenceRules.NextTalkTime(10f, 9.0f, 1.4f), PEps, "late by 1.0 s (> half period) -> now + period");
            Check.Near(11.4f, NpcPresenceRules.NextTalkTime(10f, 8.7f, 1.4f), PEps, "late by 1.3 s -> now + period");
            Check.Near(11.4f, NpcPresenceRules.NextTalkTime(10f, 9.3f, 1.4f), PEps, "late by 0.7 s (half period / float boundary) -> now + period, never right away");
            Check.Near(10.8f, NpcPresenceRules.NextTalkTime(10f, 9.4f, 1.4f), PEps, "late by 0.6 s keeps the grid (next slot 0.8 s away)");
            Check.Near(11.4f, NpcPresenceRules.NextTalkTime(10f, 10f, 1.4f), PEps, "scheduled == now -> now + period");
            Check.Near(11.4f, NpcPresenceRules.NextTalkTime(10f, float.NaN, 1.4f), PEps, "NaN scheduled -> now + period");
        }

        private static void NpcPresence_Sale_Range_ShopkeeperPriority_Nearest_TieStable()
        {
            Check.Near(8f, NpcPresenceRules.SaleGestureRangeMeters, PEps, "sale range 8 m");
            Check.True(NpcPresenceRules.InSaleRange(0f), "0 in range");
            Check.True(NpcPresenceRules.InSaleRange(Sq(8f)), "8.0 boundary in range");
            Check.False(NpcPresenceRules.InSaleRange(Sq(8.01f)), "8.01 out of range");
            Check.False(NpcPresenceRules.InSaleRange(float.NaN), "NaN out of range");

            // no incumbent yet
            Check.True(NpcPresenceRules.IsBetterSaleTarget(false, Sq(7f), false, false, 0f), "first in-range candidate wins");
            Check.False(NpcPresenceRules.IsBetterSaleTarget(true, Sq(9f), false, false, 0f), "shopkeeper outside range never wins");
            Check.False(NpcPresenceRules.IsBetterSaleTarget(false, float.NaN, false, false, 0f), "NaN candidate never wins");

            // nearest non-shopkeeper wins; ties keep the incumbent (order-stable)
            Check.True(NpcPresenceRules.IsBetterSaleTarget(false, Sq(3f), true, false, Sq(5f)), "closer non-shop wins");
            Check.False(NpcPresenceRules.IsBetterSaleTarget(false, Sq(5f), true, false, Sq(3f)), "farther non-shop loses");
            Check.False(NpcPresenceRules.IsBetterSaleTarget(false, Sq(3f), true, false, Sq(3f)), "tie keeps incumbent");

            // shopkeeper beats any non-shopkeeper inside the range; a shopkeeper incumbent beats any non-shopkeeper
            Check.True(NpcPresenceRules.IsBetterSaleTarget(true, Sq(6f), true, false, Sq(1f)), "shopkeeper beats nearer non-shop");
            Check.False(NpcPresenceRules.IsBetterSaleTarget(false, Sq(0.5f), true, true, Sq(6f)), "non-shop never beats shopkeeper");
            Check.True(NpcPresenceRules.IsBetterSaleTarget(true, Sq(1f), true, true, Sq(4f)), "closer shopkeeper wins");
            Check.False(NpcPresenceRules.IsBetterSaleTarget(true, Sq(4f), true, true, Sq(1f)), "farther shopkeeper loses");
            Check.False(NpcPresenceRules.IsBetterSaleTarget(true, Sq(2f), true, true, Sq(2f)), "shopkeeper tie keeps incumbent");
            Check.True(NpcPresenceRules.IsBetterSaleTarget(false, Sq(2f), true, false, float.NaN), "NaN incumbent replaced by any in-range candidate");

            // simulated candidate scan in arbitrary orders -> same winner (nearest non-shop, shopkeeper overrides inside range, out-of-range ignored)
            float[] xs = { 5f, 2f, 9f, 7f };       // distances from origin
            bool[] shop = { false, false, true, false };
            for (int start = 0; start < xs.Length; start++)
            {
                int best = -1;
                bool bestShop = false;
                float bestSq = 0f;
                for (int k = 0; k < xs.Length; k++)
                {
                    int i = (start + k) % xs.Length;
                    float sq = Sq(xs[i]);
                    if (NpcPresenceRules.IsBetterSaleTarget(shop[i], sq, best >= 0, bestShop, bestSq))
                    {
                        best = i;
                        bestShop = shop[i];
                        bestSq = sq;
                    }
                }
                Check.Equal(1, best, "shopkeeper at 9 m is out of range -> nearest in-range (2 m, index 1) wins, scan start " + start);
            }
            // shopkeeper inside the range (6.5 m) beats the 2 m non-shopkeeper regardless of scan order
            float[] xs2 = { 5f, 2f, 6.5f, 7f };
            bool[] shop2 = { false, false, true, false };
            for (int start = 0; start < xs2.Length; start++)
            {
                int best = -1;
                bool bestShop = false;
                float bestSq = 0f;
                for (int k = 0; k < xs2.Length; k++)
                {
                    int i = (start + k) % xs2.Length;
                    float sq = Sq(xs2[i]);
                    if (NpcPresenceRules.IsBetterSaleTarget(shop2[i], sq, best >= 0, bestShop, bestSq))
                    {
                        best = i;
                        bestShop = shop2[i];
                        bestSq = sq;
                    }
                }
                Check.Equal(2, best, "in-range shopkeeper wins from any scan start " + start);
            }
            // no shopkeeper / all out of range -> null winner
            {
                float[] xs3 = { 8.5f, 12f, 9f };
                int best = -1; bool bestShop = false; float bestSq = 0f;
                for (int i = 0; i < xs3.Length; i++)
                {
                    float sq = Sq(xs3[i]);
                    if (NpcPresenceRules.IsBetterSaleTarget(false, sq, best >= 0, bestShop, bestSq)) { best = i; bestShop = false; bestSq = sq; }
                }
                Check.Equal(-1, best, "all candidates out of range -> nobody gestures");
            }

            // shopkeeper preset predicate (preset == Shopkeeper folded into the bool by the presenter)
            Check.True(NpcPresenceRules.IsShopkeeperPreset(true, false, false), "plain Shopkeeper preset");
            Check.False(NpcPresenceRules.IsShopkeeperPreset(true, true, false), "custom recipe is not the shopkeeper preset");
            Check.False(NpcPresenceRules.IsShopkeeperPreset(true, false, true), "fixed model is not the shopkeeper preset");
            Check.False(NpcPresenceRules.IsShopkeeperPreset(false, false, false), "non-shopkeeper preset (Darlene / Randy / Botanist / custom) not shopkeeper");

            // gesture kind strings
            Check.Equal("sale", NpcPresenceRules.SaleGestureKind, "sale kind");
            Check.Equal("talk", NpcPresenceRules.TalkGestureKind, "talk kind");
            Check.Equal("wave", NpcPresenceRules.GreetGestureKind, "greet kind");
        }

        private static void NpcPresence_TalkLoop_Simulation_Staggered_NoBurst()
        {
            // two instances keyed 1 and 2 open a dialogue at t = 0, 60 fps for 4.2 s
            const float period = NpcPresenceRules.TalkGesturePeriodSeconds;
            float[] nextAt = new float[2];
            int[] plays = new int[2];
            int[] firstFrame = { -1, -1 };
            int frame = 0;
            for (int n = 0; n < 2; n++)
            {
                float stagger = NpcPresenceRules.TalkStaggerSeconds(n + 1, period);
                nextAt[n] = NpcPresenceRules.OpenTalkSchedule(0f, stagger, period);
                Check.True(nextAt[n] >= 0f && nextAt[n] <= period + PEps, "first talk inside one period");
            }
            bool gesturesOverlap = false;
            for (frame = 0; frame <= 252; frame++)
            {
                float now = frame / 60f;
                bool anyPlayed = false;
                for (int n = 0; n < 2; n++)
                {
                    if (NpcPresenceRules.ShouldTalk(true, now, nextAt[n]))
                    {
                        if (firstFrame[n] < 0) firstFrame[n] = frame;
                        plays[n]++;
                        anyPlayed = true;
                        nextAt[n] = NpcPresenceRules.NextTalkTime(now, nextAt[n], period);
                    }
                }
                if (anyPlayed) gesturesOverlap = true; // not used as a failure: overlap is allowed visually, phases just differ
            }
            Check.True(plays[0] >= 2 && plays[0] <= 4, "instance 1 played 2-4 talks in 4.2 s (got " + plays[0] + ")");
            Check.True(plays[1] >= 2 && plays[1] <= 4, "instance 2 played 2-4 talks in 4.2 s (got " + plays[1] + ")");
            float s1 = NpcPresenceRules.TalkStaggerSeconds(1, period);
            float s2 = NpcPresenceRules.TalkStaggerSeconds(2, period);
            Check.True(Math.Abs(s1 - s2) > 1e-4f, "two instances are phase-staggered");
            Check.True(gesturesOverlap, "at least one talk tick fired");

            // long frame (1.0 s) must not fire a burst: one play advances to now + period
            float scheduled = 5.0f;
            float lateNow = 6.0f;
            Check.True(NpcPresenceRules.ShouldTalk(true, lateNow, scheduled), "late tick is due");
            float next = NpcPresenceRules.NextTalkTime(lateNow, scheduled, period);
            Check.Near(lateNow + period, next, PEps, "late tick reschedules from now");
            float slightlyLate = NpcPresenceRules.NextTalkTime(5.3f, 5.0f, period);
            Check.Near(6.4f, slightlyLate, PEps, "slightly late tick keeps the grid");
            Check.False(NpcPresenceRules.ShouldTalk(true, lateNow + 0.5f, next), "no immediate second talk");
            Check.True(NpcPresenceRules.ShouldTalk(true, lateNow + period, next), "next talk one period later");
        }

        private static void NpcPresence_Static_SourceGuards_Rules_Pure_Presenter_Wiring()
        {
            string rules = ReadSource("Gameplay/AI/NpcPresenceRules.cs");
            string rulesCode = StripLineComments(rules);
            Check.False(rulesCode.Contains("UnityEngine"), "NpcPresenceRules has no UnityEngine");
            Check.False(rulesCode.Contains("Underlord.Core"), "NpcPresenceRules has no Core dependency");
            Check.False(rulesCode.Contains("MonoBehaviour"), "NpcPresenceRules is not a MonoBehaviour");
            foreach (string bad in new[] { "WorldState", "CityState", "System.Random", "new Random", "Random.", "DateTime", "Guid", "PlayerPrefs", "Physics.IgnoreCollision", "GameManager" })
                Check.False(rulesCode.Contains(bad), "NpcPresenceRules code must not contain '" + bad + "'");
            Check.True(rules.Contains("public const float LookAtEnterMeters = 4.5f;") && rules.Contains("public const float LookAtExitMeters = 5.5f;"), "look-at band constants 4.5 / 5.5");
            Check.True(rules.Contains("public const float GreetCooldownSeconds = 20f;") && rules.Contains("public const float TalkGesturePeriodSeconds = 1.4f;") && rules.Contains("public const float SaleGestureRangeMeters = 8f;"), "greet 20 s / talk 1.4 s / sale 8 m constants");

            string presenter = ReadSource("Gameplay/AI/NpcCharacterPresenter.cs");
            string code = StripLineComments(presenter);
            // animator resolution (lazy get-or-add through Juno's ProceduralCharacter.EnsureWalkAnimator, re-resolve, null-safe)
            Check.True(code.Contains("ch.EnsureWalkAnimator()"), "presenter resolves the body animator lazily through ProceduralCharacter.EnsureWalkAnimator (gets or adds+configures)");
            Check.False(code.Contains("AddComponent<CharacterWalkAnimator>()"), "presenter never adds a bare unconfigured animator itself");
            Check.True(code.Contains("_animatorOwner == ch"), "animator re-resolves when the character body changes");
            Check.True(code.Contains("_animator != null") && code.Contains("anim == null"), "animator calls are null-guarded");
            // animator presence API
            Check.True(code.Contains("anim.SetLookAtTarget(player)") && code.Contains("_animator.ClearLookAtTarget()"), "look-at uses SetLookAtTarget / ClearLookAtTarget");
            Check.True(code.Contains("anim.PlayGesture(NpcPresenceRules.TalkGestureKind)") && code.Contains("anim.PlayGesture(NpcPresenceRules.GreetGestureKind)") && code.Contains("anim.PlayGesture(NpcPresenceRules.SaleGestureKind)"), "talk / greet / sale gestures through PlayGesture");
            Check.True(code.Contains("anim.IsPlayingGesture"), "talk and greet wait for a playing gesture to finish");
            // player probe + dialogue
            Check.True(code.Contains("NpcPlayerProbe.Player"), "player transform from the cached NpcPlayerProbe");
            Check.True(code.Contains("GetComponent<DialogueRunner>()") && code.Contains("runner.IsOpen"), "dialogue state from this object's DialogueRunner.IsOpen");
            Check.True(code.Contains("NpcPresenceRules.RetrySeconds"), "slow probe cadence from the rules");
            // sale hook
            Check.True(code.Contains("FindObjectsByType<SalePoint>(FindObjectsInactive.Exclude)"), "SalePoints found once per scan (inactive excluded, non-obsolete Unity 6000.7 overload)");
            Check.False(code.Contains("FindObjectsSortMode"), "no obsolete FindObjectsByType(inactive, sortMode) overload (CS0618)");
            Check.True(code.Contains("captured.Sold += handler") && code.Contains("sp.Sold -= SalePointHandlers[i]"), "SalePoint.Sold subscribed and unsubscribed");
            Check.True(code.Contains("UnhookAllSalePoints()"), "last presenter disable unhooks every SalePoint");
            Check.True(code.Contains("private static void HandleSale(SalePoint point, SaleResult result)"), "sale handler is event-driven");
            // Update body has no scene lookups (one assignment of distSq, delegates to helpers)
            int upd = code.IndexOf("private void Update()", StringComparison.Ordinal);
            Check.True(upd >= 0, "Update exists");
            int updEnd = code.IndexOf("private void UpdateFacePlayer", upd, StringComparison.Ordinal);
            Check.True(updEnd > upd, "Update ends before UpdateFacePlayer");
            string updBody = code.Substring(upd, updEnd - upd);
            Check.False(updBody.Contains("FindObjectsByType") || updBody.Contains("GetComponent") || updBody.Contains("GetComponentInParent"), "Update body does no GetComponent / FindObjectsByType");
            Check.False(updBody.Contains("\"talk\"") || updBody.Contains("\"sale\"") || updBody.Contains("\"wave\""), "Update body has no string literals (rules constants only)");
            // lifecycle
            Check.True(presenter.Contains("private bool presenceAnimation = true;") && presenter.Contains("private bool greetPlayer = true;"), "presence toggles default on, serialized");
            Check.True(code.Contains("private void OnEnable()") && code.Contains("private void OnDisable()"), "OnEnable / OnDisable present");
            Check.True(code.Contains("ActivePresenters.Remove(this)") && code.Contains("ClearLookAt();"), "disable unregisters and clears the look-at");
            Check.False(code.Contains("UnityEngine.Random") || code.Contains("System.Random"), "no Random");
            // unchanged legacy face-player presence
            Check.True(presenter.Contains("private bool facePlayerInRange = true;") && presenter.Contains("NpcMovementRules.TurnStep(") && presenter.Contains("GetComponent<NpcBrain>()"), "legacy face-player turn kept");
        }
    }
}
