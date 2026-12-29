using System;
using System.Collections.Generic;
using Underlord.Gameplay;

namespace Underlord.HandsVerifier
{
    /// <summary>
    /// Alive-NPC presence layer: pure decisions in NpcPresenceRules.cs (look-at hysteresis,
    /// greet edge + cooldown, talk-loop cadence + catch-up, sale targeting, planar distance,
    /// acknowledge on look exit / dialogue close, react on a sprint approach) and source guards
    /// for the NpcCharacterPresenter wiring (animator lookup, SalePoint hook, dialogue state,
    /// slow probes, no Core writes, no per-frame scene lookups or allocations).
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
            l.Add(T("NpcPresence_Acknowledge_Rules_LookExit_DialogueClose_Cooldown", NpcPresence_Acknowledge_Rules_LookExit_DialogueClose_Cooldown));
            l.Add(T("NpcPresence_React_Rules_PersonalSpace_Speed_RushEdge_Cooldown", NpcPresence_React_Rules_PersonalSpace_Speed_RushEdge_Cooldown));
            l.Add(T("NpcPresence_Static_SourceGuards_AckReact_Presenter_Wiring", NpcPresence_Static_SourceGuards_AckReact_Presenter_Wiring));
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

        private static void NpcPresence_Acknowledge_Rules_LookExit_DialogueClose_Cooldown()
        {
            Check.Equal("acknowledge", NpcPresenceRules.AcknowledgeGestureKind, "acknowledge gesture kind");
            Check.Near(3.5f, NpcPresenceRules.AckCloseMeters, PEps, "close approach 3.5 m");
            Check.Near(Sq(3.5f), NpcPresenceRules.AckCloseSqr, PEps, "close approach sqr");
            Check.Near(6f, NpcPresenceRules.AcknowledgeCooldownSeconds, PEps, "acknowledge cooldown 6 s");

            // close-approach latch
            Check.True(NpcPresenceRules.IsCloseForAcknowledge(0f), "0 m counts as close");
            Check.True(NpcPresenceRules.IsCloseForAcknowledge(Sq(3.5f)), "3.5 m boundary counts as close");
            Check.False(NpcPresenceRules.IsCloseForAcknowledge(Sq(3.51f)), "3.51 m is not close");
            Check.False(NpcPresenceRules.IsCloseForAcknowledge(Sq(4.4f)), "4.4 m look-at zone entry is not close");
            Check.False(NpcPresenceRules.IsCloseForAcknowledge(float.NaN), "NaN is never close");

            // look-exit edge: was looking at a player who had come within 3.5 m, now beyond 5.5 m
            Check.True(NpcPresenceRules.EndsInteractionByLookExit(true, false, true, true, Sq(5.6f)), "close look, released at 5.6 m -> interaction ended");
            Check.True(NpcPresenceRules.EndsInteractionByLookExit(true, false, true, true, float.PositiveInfinity), "player vanished beyond range (inf) still ended");
            Check.False(NpcPresenceRules.EndsInteractionByLookExit(true, false, true, true, Sq(5.5f)), "5.5 m boundary is not an exit");
            Check.False(NpcPresenceRules.EndsInteractionByLookExit(true, true, true, true, Sq(5.6f)), "still looking -> not ended");
            Check.False(NpcPresenceRules.EndsInteractionByLookExit(false, false, true, true, Sq(5.6f)), "was not looking -> not ended");
            Check.False(NpcPresenceRules.EndsInteractionByLookExit(true, false, false, true, Sq(5.6f)), "player null / disabled -> no farewell");
            Check.False(NpcPresenceRules.EndsInteractionByLookExit(true, false, true, false, Sq(5.6f)), "never came within 3.5 m -> no farewell");
            Check.False(NpcPresenceRules.EndsInteractionByLookExit(true, false, true, true, float.NaN), "NaN distance -> no farewell");

            // play gate: pending cue, no dialogue, no gesture playing, 6 s cooldown
            Check.True(NpcPresenceRules.ShouldAcknowledge(true, false, false, 6f), "pending + idle at 6 s -> play");
            Check.True(NpcPresenceRules.ShouldAcknowledge(true, false, false, 1000f), "pending + idle long after -> play");
            Check.False(NpcPresenceRules.ShouldAcknowledge(false, false, false, 1000f), "no cue -> never");
            Check.False(NpcPresenceRules.ShouldAcknowledge(true, true, false, 1000f), "dialogue open -> wait (never fights talk)");
            Check.False(NpcPresenceRules.ShouldAcknowledge(true, false, true, 1000f), "a gesture is playing -> wait");
            Check.False(NpcPresenceRules.ShouldAcknowledge(true, false, false, 5.99f), "inside the 6 s cooldown -> wait");
            Check.False(NpcPresenceRules.ShouldAcknowledge(true, false, false, float.NaN), "NaN elapsed -> never");
            Check.False(NpcPresenceRules.ShouldAcknowledge(true, false, false, -5f), "negative elapsed -> never");

            // simulated visit: approach to 2.8 m (close), leave to 5.6 m -> acknowledge; return inside cooldown and leave -> blocked;
            // a visit that never comes closer than 4.4 m -> no acknowledge
            bool looking = false, lookedClose = false, pending = false;
            float lastAck = -NpcPresenceRules.AcknowledgeCooldownSeconds;
            int acks = 0;
            float t = 0f;
            float[] walk = { 6f, 4.4f, 3.0f, 2.8f, 3.0f, 4.4f, 5.2f, 5.6f, 5.4f, 4.4f, 2.8f, 3.0f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f, 5.6f };
            for (int i = 0; i < walk.Length; i++)
            {
                float sq = Sq(walk[i]);
                t += 0.25f; // 4 Hz sample
                bool wasLooking = looking;
                looking = NpcPresenceRules.ShouldLookAt(looking, sq);
                if (looking && NpcPresenceRules.IsCloseForAcknowledge(sq)) lookedClose = true;
                if (!looking)
                {
                    if (NpcPresenceRules.EndsInteractionByLookExit(wasLooking, false, true, lookedClose, sq)) pending = true;
                    lookedClose = false;
                }
                if (NpcPresenceRules.ShouldAcknowledge(pending, false, false, t - lastAck))
                {
                    acks++;
                    lastAck = t;
                    pending = false;
                }
            }
            Check.Equal(2, acks, "two qualifying departures (after 6 s cooldown) -> two acknowledges");
            // replay the first departure alone: close approach at 2.8 -> leaves at 5.6 -> acknowledge
            looking = false; lookedClose = false; pending = false; lastAck = -6f; acks = 0; t = 0f;
            float[] walk2 = { 6f, 4.4f, 2.8f, 4.4f, 5.5f, 5.6f };
            for (int i = 0; i < walk2.Length; i++)
            {
                float sq = Sq(walk2[i]);
                t += 0.25f;
                bool wasLooking = looking;
                looking = NpcPresenceRules.ShouldLookAt(looking, sq);
                if (looking && NpcPresenceRules.IsCloseForAcknowledge(sq)) lookedClose = true;
                if (!looking) { if (NpcPresenceRules.EndsInteractionByLookExit(wasLooking, false, true, lookedClose, sq)) pending = true; lookedClose = false; }
                if (NpcPresenceRules.ShouldAcknowledge(pending, false, false, t - lastAck)) { acks++; lastAck = t; pending = false; }
            }
            Check.Equal(1, acks, "single close-then-leave visit -> exactly one acknowledge");
            // never closer than 4.4 m: looks at 4.4, releases at 5.6 -> no acknowledge
            looking = false; lookedClose = false; pending = false; lastAck = -6f; acks = 0; t = 0f;
            float[] walk3 = { 6f, 4.4f, 4.5f, 5.2f, 5.6f, 6.2f };
            for (int i = 0; i < walk3.Length; i++)
            {
                float sq = Sq(walk3[i]);
                t += 0.25f;
                bool wasLooking = looking;
                looking = NpcPresenceRules.ShouldLookAt(looking, sq);
                if (looking && NpcPresenceRules.IsCloseForAcknowledge(sq)) lookedClose = true;
                if (!looking) { if (NpcPresenceRules.EndsInteractionByLookExit(wasLooking, false, true, lookedClose, sq)) pending = true; lookedClose = false; }
                if (NpcPresenceRules.ShouldAcknowledge(pending, false, false, t - lastAck)) { acks++; lastAck = t; pending = false; }
            }
            Check.Equal(0, acks, "looked at from 4.4 m and left without coming close -> no acknowledge");
        }

        private static void NpcPresence_React_Rules_PersonalSpace_Speed_RushEdge_Cooldown()
        {
            Check.Equal("react", NpcPresenceRules.ReactGestureKind, "react gesture kind");
            Check.Near(2.2f, NpcPresenceRules.ReactPersonalSpaceMeters, PEps, "personal space 2.2 m");
            Check.Near(2.6f, NpcPresenceRules.ReactPersonalSpaceExitMeters, PEps, "personal space exit 2.6 m");
            Check.Near(Sq(2.2f), NpcPresenceRules.ReactPersonalSpaceSqr, PEps, "personal space sqr");
            Check.Near(Sq(2.6f), NpcPresenceRules.ReactPersonalSpaceExitSqr, PEps, "personal space exit sqr");
            Check.Near(10f, NpcPresenceRules.ReactCooldownSeconds, PEps, "react cooldown 10 s");
            Check.Near(4.8f, NpcPresenceRules.ReactRushSpeedMetersPerSecond, PEps, "rush threshold 4.8 m/s (walk 3.9, sprint 6.24)");
            Check.Near(12f, NpcPresenceRules.ReactTeleportSpeedMetersPerSecond, PEps, "teleport guard 12 m/s");

            // personal-space latch with hysteresis
            Check.True(NpcPresenceRules.IsInPersonalSpace(false, Sq(2.2f)), "enters at 2.2 m");
            Check.False(NpcPresenceRules.IsInPersonalSpace(false, Sq(2.21f)), "does not enter at 2.21 m");
            Check.False(NpcPresenceRules.IsInPersonalSpace(false, Sq(2.5f)), "does not enter inside the exit band");
            Check.True(NpcPresenceRules.IsInPersonalSpace(true, Sq(2.5f)), "stays inside the exit band");
            Check.True(NpcPresenceRules.IsInPersonalSpace(true, Sq(2.6f)), "holds at 2.6 m");
            Check.False(NpcPresenceRules.IsInPersonalSpace(true, Sq(2.61f)), "drops past 2.6 m");
            Check.False(NpcPresenceRules.IsInPersonalSpace(false, float.NaN), "NaN latch false");
            Check.False(NpcPresenceRules.IsInPersonalSpace(true, float.NaN), "NaN latch false (was in)");

            // planar speed
            Check.Near(6f, NpcPresenceRules.PlanarSpeed(0f, 0f, 0.1f, 0f, 1f / 60f), 1e-3f, "0.1 m per 60 Hz frame = 6 m/s");
            Check.Near(5f, NpcPresenceRules.PlanarSpeed(0f, 0f, 3f, 4f, 1f), 1e-4f, "3-4-5 over 1 s = 5 m/s");
            Check.Near(0f, NpcPresenceRules.PlanarSpeed(2f, 2f, 2f, 2f, 0.5f), 0f, "standing still = 0 m/s");
            Check.True(float.IsNaN(NpcPresenceRules.PlanarSpeed(0f, 0f, 1f, 0f, 0f)), "zero dt -> NaN");
            Check.True(float.IsNaN(NpcPresenceRules.PlanarSpeed(0f, 0f, 1f, 0f, -0.1f)), "negative dt -> NaN");
            Check.True(float.IsNaN(NpcPresenceRules.PlanarSpeed(0f, 0f, 1f, 0f, float.NaN)), "NaN dt -> NaN");
            Check.True(float.IsNaN(NpcPresenceRules.PlanarSpeed(0f, 0f, 1f, 0f, float.PositiveInfinity)), "inf dt -> NaN");
            Check.True(float.IsNaN(NpcPresenceRules.PlanarSpeed(float.NaN, 0f, 1f, 0f, 0.1f)), "NaN coord -> NaN");

            // rush classification
            Check.False(NpcPresenceRules.IsRushing(float.NaN), "NaN speed never rushes");
            Check.False(NpcPresenceRules.IsRushing(-3f), "negative speed never rushes");
            Check.False(NpcPresenceRules.IsRushing(0f), "standing still never rushes");
            Check.False(NpcPresenceRules.IsRushing(3.9f), "walk (3.9 m/s) never rushes");
            Check.False(NpcPresenceRules.IsRushing(4.79f), "just under 4.8 m/s never rushes");
            Check.True(NpcPresenceRules.IsRushing(4.8f), "4.8 m/s boundary rushes");
            Check.True(NpcPresenceRules.IsRushing(6.24f), "sprint (3.9 x 1.6 = 6.24 m/s) rushes");
            Check.True(NpcPresenceRules.IsRushing(12f), "12 m/s boundary rushes");
            Check.False(NpcPresenceRules.IsRushing(12.01f), "faster than 12 m/s is a teleport, not a rush");
            Check.False(NpcPresenceRules.IsRushing(180f), "frame-jump (3 m per frame) is not a rush");
            Check.False(NpcPresenceRules.IsRushing(float.PositiveInfinity), "infinite speed is not a rush");

            // startle gate
            Check.True(NpcPresenceRules.ShouldReact(false, true, false, false, true, 10f), "rushing + inside + edge + cooldown -> react");
            Check.True(NpcPresenceRules.ShouldReact(false, true, false, false, true, 1000f), "long elapsed -> react");
            Check.False(NpcPresenceRules.ShouldReact(true, true, false, false, true, 1000f), "already alert last frame -> edge only, no repeat");
            Check.False(NpcPresenceRules.ShouldReact(false, false, false, false, true, 1000f), "not rushing (walk) -> no startle");
            Check.False(NpcPresenceRules.ShouldReact(false, true, false, false, false, 1000f), "outside personal space -> no startle");
            Check.False(NpcPresenceRules.ShouldReact(false, true, true, false, true, 1000f), "dialogue open -> no startle");
            Check.False(NpcPresenceRules.ShouldReact(false, true, false, true, true, 1000f), "a gesture is playing -> no startle");
            Check.False(NpcPresenceRules.ShouldReact(false, true, false, false, true, 9.99f), "inside the 10 s cooldown -> no startle");
            Check.False(NpcPresenceRules.ShouldReact(false, true, false, false, true, float.NaN), "NaN elapsed -> no startle");
            Check.False(NpcPresenceRules.ShouldReact(false, true, false, false, true, -1f), "negative elapsed -> no startle");

            // simulated sprint-in at 60 fps: 6 m/s from 2.4 m to 1.6 m, then stops, sprints again inside cooldown -> blocked, after 10 s -> react
            bool alert = false, inSpace = false;
            float lastReact = -NpcPresenceRules.ReactCooldownSeconds;
            int reacts = 0;
            float t = 0f, dist = 2.4f;
            System.Func<float, float, bool, bool, bool, bool> step = (speed, sq, dialogue, gesture, playerPresent) =>
            {
                t += 1f / 60f;
                inSpace = NpcPresenceRules.IsInPersonalSpace(inSpace, sq);
                bool rushing = NpcPresenceRules.IsRushing(speed);
                bool wasAlert = alert;
                alert = rushing && inSpace;
                if (playerPresent && NpcPresenceRules.ShouldReact(wasAlert, rushing, dialogue, gesture, inSpace, t - lastReact))
                {
                    reacts++;
                    lastReact = t;
                    return true;
                }
                return false;
            };
            bool played = false;
            for (int i = 0; i < 40 && !played; i++) { dist -= 6f / 60f; played = step(6f, Sq(dist), false, false, true); }
            Check.True(played, "sprint approach into 2.2 m fires exactly on entry");
            Check.Equal(1, reacts, "one react on the sprint entry");
            for (int i = 0; i < 30; i++) step(6f, Sq(1.6f), false, false, true); // keeps sprinting inside
            Check.Equal(1, reacts, "no repeat while the player keeps rushing inside");
            for (int i = 0; i < 30; i++) step(0f, Sq(1.6f), false, false, true); // stops (inside 2.6 latch stays)
            for (int i = 0; i < 30; i++) step(6f, Sq(1.6f), false, false, true); // sprints again ~1 s later
            Check.Equal(1, reacts, "second sprint inside 10 s cooldown blocked");
            for (int i = 0; i < 30; i++) step(0f, Sq(1.6f), false, false, true);
            for (int i = 0; i < 600; i++) step(0f, Sq(1.6f), false, false, true); // stand still inside for 10 s
            Check.True(t - lastReact >= 10f, "10 s cooldown elapsed (" + (t - lastReact) + " s)");
            for (int i = 0; i < 10; i++) step(6f, Sq(1.6f), false, false, true); // sprint again
            Check.Equal(2, reacts, "reacts again after the 10 s cooldown");
            // walking in at 3.9 m/s never reacts; teleport jump (180 m/s) never reacts
            bool walkedIn = false;
            for (int i = 0; i < 40; i++) walkedIn |= step(3.9f, Sq(Math.Max(0.5f, dist - 0.05f)), false, false, true);
            Check.False(walkedIn, "walking close never startles");
            bool jumped = false;
            for (int i = 0; i < 5; i++) jumped |= step(180f, Sq(0.5f), false, false, true);
            Check.False(jumped, "teleport-speed spike inside the space never startles (teleport guard)");
            // running in while a dialogue is open / a gesture plays never startles
            alert = false; inSpace = false; lastReact = -100f; reacts = 0;
            for (int i = 0; i < 10; i++) step(6f, Sq(1.0f), true, false, true);
            Check.Equal(0, reacts, "no startle during an open dialogue");
            alert = false; inSpace = false;
            for (int i = 0; i < 10; i++) step(6f, Sq(1.0f), false, true, true);
            Check.Equal(0, reacts, "no startle while a gesture is playing");
        }

        private static int CountNpcSource(string text, string needle)
        {
            int n = 0, i = 0;
            while ((i = text.IndexOf(needle, i, StringComparison.Ordinal)) >= 0) { n++; i += needle.Length; }
            return n;
        }

        private static void NpcPresence_Static_SourceGuards_AckReact_Presenter_Wiring()
        {
            string rules = ReadSource("Gameplay/AI/NpcPresenceRules.cs");
            string rulesCode = StripLineComments(rules);
            Check.False(rulesCode.Contains("UnityEngine"), "rules stay engine-free (ack/react)");
            Check.False(rulesCode.Contains("Underlord.Core") || rulesCode.Contains("MonoBehaviour"), "rules stay BCL-only (ack/react)");
            Check.True(rules.Contains("public const string AcknowledgeGestureKind = \"acknowledge\";"), "AcknowledgeGestureKind == \"acknowledge\"");
            Check.True(rules.Contains("public const string ReactGestureKind = \"react\";"), "ReactGestureKind == \"react\"");
            Check.True(rules.Contains("public const float AcknowledgeCooldownSeconds = 6f;"), "acknowledge cooldown 6 s");
            Check.True(rules.Contains("public const float AckCloseMeters = 3.5f;"), "close approach 3.5 m");
            Check.True(rules.Contains("public const float ReactCooldownSeconds = 10f;"), "react cooldown 10 s");
            Check.True(rules.Contains("public const float ReactPersonalSpaceMeters = 2.2f;") && rules.Contains("public const float ReactPersonalSpaceExitMeters = 2.6f;"), "personal space 2.2 / 2.6 m");
            Check.True(rules.Contains("public const float ReactRushSpeedMetersPerSecond = 4.8f;") && rules.Contains("public const float ReactTeleportSpeedMetersPerSecond = 12f;"), "rush 4.8 m/s, teleport guard 12 m/s");
            foreach (string sig in new[]
            {
                "public static bool IsCloseForAcknowledge(float planarDistSq)",
                "public static bool EndsInteractionByLookExit(bool wasLookingAtPlayer, bool lookingNow, bool playerPresent, bool lookedClose, float planarDistSq)",
                "public static bool ShouldAcknowledge(bool cuePending, bool dialogueOpen, bool gesturePlaying, float secondsSinceLastAcknowledge)",
                "public static bool IsInPersonalSpace(bool wasIn, float planarDistSq)",
                "public static float PlanarSpeed(float fromX, float fromZ, float toX, float toZ, float deltaSeconds)",
                "public static bool IsRushing(float planarSpeedMetersPerSecond)",
                "public static bool ShouldReact(bool wasAlert, bool rushing, bool dialogueOpen, bool gesturePlaying, bool inPersonalSpace, float secondsSinceLastReact)"
            })
                Check.True(rules.Contains(sig), "pure rule present: " + sig);

            string presenter = ReadSource("Gameplay/AI/NpcCharacterPresenter.cs");
            string code = StripLineComments(presenter);
            // presenter plays the two cues through the rule constants (no string literals)
            Check.True(code.Contains("anim.PlayGesture(NpcPresenceRules.AcknowledgeGestureKind)"), "presenter plays the acknowledge gesture (rule constant == \"acknowledge\")");
            Check.True(code.Contains("anim.PlayGesture(NpcPresenceRules.ReactGestureKind)"), "presenter plays the react gesture (rule constant == \"react\")");
            Check.True(code.Contains("now - _lastAckAt") && code.Contains("now - _lastReactAt"), "acknowledge / react cooldowns measured from the last played time");
            Check.True(code.Contains("if (anim.PlayGesture(NpcPresenceRules.AcknowledgeGestureKind)) _lastAckAt = now;"), "acknowledge cooldown starts only when the animator accepted the gesture");
            Check.True(code.Contains("if (anim.PlayGesture(NpcPresenceRules.ReactGestureKind)) _lastReactAt = now;"), "react cooldown starts only when the animator accepted the gesture");
            // decisions come from the pure rules
            Check.True(code.Contains("NpcPresenceRules.ShouldAcknowledge(true, _talking, anim.IsPlayingGesture, now - _lastAckAt)"), "acknowledge waits for talk to stop / no gesture playing");
            Check.True(code.Contains("NpcPresenceRules.ShouldReact(wasAlert, rushing, _talking, anim.IsPlayingGesture, inSpace, now - _lastReactAt)"), "react waits for no dialogue / no gesture playing and uses the alert edge");
            Check.True(code.Contains("NpcPresenceRules.EndsInteractionByLookExit(_lookingAtPlayer, false, player != null, _lookedClose, distSq)"), "acknowledge cue from the look-at release edge");
            Check.True(code.Contains("NpcPresenceRules.IsCloseForAcknowledge(distSq)"), "close approach latched during the look-at");
            Check.True(code.Contains("NpcPresenceRules.IsInPersonalSpace(_playerInPersonalSpace, distSq)"), "personal space latch");
            Check.True(code.Contains("NpcPresenceRules.PlanarSpeed(_prevPlayerX, _prevPlayerZ, pp.x, pp.z, now - _playerSampleAt)"), "player speed sampled from the probe transform between ticks");
            Check.True(code.Contains("NpcPresenceRules.IsRushing(playerSpeed)"), "rush decision from the pure rule");
            Check.True(CountNpcSource(code, "_ackPending = true") >= 2, "acknowledge cue set by both the look-at release and the dialogue close edge");
            Check.True(code.Contains("_ackPending = false; // a reopened dialogue supersedes a pending farewell; never fights talk"), "reopened dialogue drops a pending acknowledge");
            Check.True(code.Contains("ResetReactionState();"), "disable / enable / presence-off reset the reaction latches");
            Check.False(code.Contains("PlayerController"), "presenter has no PlayerController dependency (speed comes from the player probe transform; CharacterVerifier-safe)");
            // Update body: no lookups, no allocations, no gesture literals (one planar distance + Time.time + helper calls)
            int upd = code.IndexOf("private void Update()", StringComparison.Ordinal);
            int updEnd = code.IndexOf("private void UpdateFacePlayer", upd, StringComparison.Ordinal);
            Check.True(upd >= 0 && updEnd > upd, "Update exists and ends before UpdateFacePlayer");
            string updBody = code.Substring(upd, updEnd - upd);
            Check.False(updBody.Contains("FindObjectsByType") || updBody.Contains("GetComponent") || updBody.Contains("GetComponentInParent"), "Update body does no GetComponent / FindObjectsByType");
            Check.False(updBody.Contains("new ") || updBody.Contains("string.Format") || updBody.Contains("ToString("), "Update body allocates nothing (no new / formatting)");
            Check.False(updBody.Contains("\"acknowledge\"") || updBody.Contains("\"react\"") || updBody.Contains("\"talk\"") || updBody.Contains("\"sale\"") || updBody.Contains("\"wave\""), "Update body has no gesture string literals");
            Check.False(updBody.Contains("Camera.main") || updBody.Contains("Random"), "Update body does no camera lookup / random");
            Check.True(updBody.Contains("UpdateReactions(player, distSq, now);"), "Update delegates the reaction cues to the helper");
            // acknowledge / react helper bodies never interrupt talk: both gate on _talking
            int ack = code.IndexOf("private void UpdateAcknowledgement(", StringComparison.Ordinal);
            int react = code.IndexOf("private void UpdateReact(", StringComparison.Ordinal);
            Check.True(ack > updEnd && react > ack, "UpdateAcknowledgement / UpdateReact helpers present after UpdateFacePlayer");
            string ackBody = code.Substring(ack, react - ack);
            Check.True(ackBody.Contains("anim.IsPlayingGesture"), "acknowledge waits for the playing gesture");
            Check.True(ackBody.Contains("ResolveAnimator()") && ackBody.Contains("anim == null"), "acknowledge animator null-safe");
            string reactBody = code.Substring(react, code.IndexOf("private float SamplePlayerSpeed(", react, StringComparison.Ordinal) - react);
            Check.True(reactBody.Contains("anim.IsPlayingGesture") && reactBody.Contains("_talking"), "react is blocked while talking / gesturing");
            Check.True(reactBody.Contains("ResolveAnimator()") && reactBody.Contains("anim == null"), "react animator null-safe");
        }
    }
}
