using System;
using System.Collections.Generic;
using System.Linq;

namespace TableTennis
{
    public static class Chance
    {
        /// <summary>Random numbers from a seed: the same seed always gives the same ones, and the same as src/random.js.</summary>
        public static Func<double> Seeded(uint seed)
        {
            int a = unchecked((int)seed);
            return () =>
            {
                unchecked
                {
                    a += 0x6d2b79f5;
                    int t = (a ^ (int)((uint)a >> 15)) * (1 | a);
                    t = (t + (t ^ (int)((uint)t >> 7)) * (61 | t)) ^ t;
                    return (uint)(t ^ (int)((uint)t >> 14)) / 4294967296.0;
                }
            };
        }

        public static int Below(this Func<double> random, int n) => (int)Math.Floor(random() * n);

        public static List<T> Shuffle<T>(IEnumerable<T> list, Func<double> random)
        {
            var a = new List<T>(list);
            for (int n = a.Count - 1; n > 0; n--)
            {
                int k = random.Below(n + 1);
                (a[n], a[k]) = (a[k], a[n]);
            }
            return a;
        }

        /// <summary>Sorted so that equal ones keep their order, which List.Sort does not promise.</summary>
        public static List<T> Sorted<T>(IEnumerable<T> list, Comparison<T> compare) where T : class =>
            list.OrderBy(x => x, Comparer<T>.Create(compare)).ToList();

        public static double Round(double v) => Math.Floor(v + .5);
        public static double Clamp(double v, double lo, double hi) => Math.Min(hi, Math.Max(lo, v));
        public static double Between(double from, double to, double share) => from + (to - from) * share;
    }
}
