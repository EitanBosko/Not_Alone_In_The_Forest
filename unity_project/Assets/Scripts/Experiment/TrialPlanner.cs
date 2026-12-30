using System;
using System.Collections.Generic;

namespace NotAlone
{
    public enum Side { Left, Right }

    /// <summary>One animal encounter. Side and distance are from the participant's point of view.</summary>
    public struct PlannedAnimal
    {
        public int pass;
        public int slot;
        public int animalIndex;
        public Side side;
        /// <summary>Metres from the start of this pass.</summary>
        public float distanceAlong;
    }

    /// <summary>
    /// Builds the animal order, sides and positions. The result depends only on the arguments,
    /// so two participants with the same seed get exactly the same layout.
    /// </summary>
    public static class TrialPlanner
    {
        public const int MaxSameSideInARow = 2;

        public static bool IsForward(int pass) => pass % 2 == 0;

        public static List<PlannedAnimal> Build(int seed, int passes, int animalsPerPass, int animalCount,
            float pathLength, float endMargin)
        {
            var random = new SeededRandom(seed);
            int total = passes * animalsPerPass;

            var order = new List<int>();
            while (order.Count < total)
            {
                var round = new List<int>();
                for (int i = 0; i < animalCount; i++) round.Add(i);
                random.Shuffle(round);
                order.AddRange(round);
            }

            var sides = BuildSides(random, total);

            float min = Math.Min(endMargin, pathLength / 2f);
            float zone = (pathLength - 2f * min) / animalsPerPass;

            var plan = new List<PlannedAnimal>();
            for (int i = 0; i < total; i++)
            {
                int slot = i % animalsPerPass;
                plan.Add(new PlannedAnimal
                {
                    pass = i / animalsPerPass,
                    slot = slot,
                    animalIndex = order[i],
                    side = sides[i],
                    distanceAlong = min + zone * (slot + random.NextFloat())
                });
            }
            return plan;
        }

        static List<Side> BuildSides(SeededRandom random, int total)
        {
            var sides = new List<Side>();
            for (int i = 0; i < total; i++) sides.Add(i % 2 == 0 ? Side.Left : Side.Right);
            // With an odd total, the seed decides which side gets the extra animal
            if (total % 2 == 1 && random.NextFloat() < 0.5f) sides[total - 1] = Side.Right;

            var alternating = new List<Side>(sides);
            for (int attempt = 0; attempt < 10000; attempt++)
            {
                random.Shuffle(sides);
                if (LongestRun(sides) <= MaxSameSideInARow) return sides;
            }
            return alternating;
        }

        public static int LongestRun(IList<Side> sides)
        {
            int longest = 0, run = 0;
            for (int i = 0; i < sides.Count; i++)
            {
                run = i > 0 && sides[i] == sides[i - 1] ? run + 1 : 1;
                longest = Math.Max(longest, run);
            }
            return longest;
        }

        /// <summary>SplitMix64: gives the same sequence in the Editor and on the headset.</summary>
        class SeededRandom
        {
            ulong state;

            public SeededRandom(int seed) => state = unchecked((ulong)seed);

            ulong Next()
            {
                unchecked
                {
                    ulong z = state += 0x9E3779B97F4A7C15UL;
                    z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                    z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                    return z ^ (z >> 31);
                }
            }

            public float NextFloat() => (Next() >> 40) / (float)(1 << 24);

            public void Shuffle<T>(IList<T> list)
            {
                for (int i = list.Count - 1; i > 0; i--)
                {
                    int j = (int)(Next() % (ulong)(i + 1));
                    (list[i], list[j]) = (list[j], list[i]);
                }
            }
        }
    }
}
