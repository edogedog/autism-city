using System;
using System.Collections.Generic;

namespace SundownCounty
{
    /// <summary>
    /// Bit-exact port of CPython 3.12's <c>random.Random</c> (MT19937 seeded by init_by_array). The original game seeds its
    /// city, palms, props and characters with fixed integers, so the same seeds rebuild the same county here.
    /// </summary>
    public sealed class PyRandom
    {
        const int N = 624, M = 397;
        const uint MatrixA = 0x9908b0dfU, Upper = 0x80000000U, Lower = 0x7fffffffU;
        readonly uint[] mt = new uint[N];
        int index;
        double? gaussNext;

        public PyRandom(long seed) { Seed(seed); }
        public PyRandom() : this(DateTime.Now.Ticks ^ Environment.TickCount) { }

        public void Seed(long seed)
        {
            ulong n = (ulong)Math.Abs(seed);
            var key = new List<uint>();
            if (n == 0) key.Add(0);
            while (n > 0) { key.Add((uint)(n & 0xffffffffUL)); n >>= 32; }
            InitByArray(key.ToArray());
            gaussNext = null;
        }

        void InitGenrand(uint s)
        {
            mt[0] = s;
            for (int i = 1; i < N; i++) mt[i] = 1812433253U * (mt[i - 1] ^ (mt[i - 1] >> 30)) + (uint)i;
            index = N;
        }

        void InitByArray(uint[] key)
        {
            InitGenrand(19650218U);
            int i = 1, j = 0;
            int k = N > key.Length ? N : key.Length;
            for (; k > 0; k--)
            {
                mt[i] = (mt[i] ^ ((mt[i - 1] ^ (mt[i - 1] >> 30)) * 1664525U)) + key[j] + (uint)j;
                i++; j++;
                if (i >= N) { mt[0] = mt[N - 1]; i = 1; }
                if (j >= key.Length) j = 0;
            }
            for (k = N - 1; k > 0; k--)
            {
                mt[i] = (mt[i] ^ ((mt[i - 1] ^ (mt[i - 1] >> 30)) * 1566083941U)) - (uint)i;
                i++;
                if (i >= N) { mt[0] = mt[N - 1]; i = 1; }
            }
            mt[0] = 0x80000000U;
        }

        public uint GenrandUInt32()
        {
            uint y;
            if (index >= N)
            {
                int kk;
                for (kk = 0; kk < N - M; kk++)
                {
                    y = (mt[kk] & Upper) | (mt[kk + 1] & Lower);
                    mt[kk] = mt[kk + M] ^ (y >> 1) ^ ((y & 1U) != 0 ? MatrixA : 0U);
                }
                for (; kk < N - 1; kk++)
                {
                    y = (mt[kk] & Upper) | (mt[kk + 1] & Lower);
                    mt[kk] = mt[kk + (M - N)] ^ (y >> 1) ^ ((y & 1U) != 0 ? MatrixA : 0U);
                }
                y = (mt[N - 1] & Upper) | (mt[0] & Lower);
                mt[N - 1] = mt[M - 1] ^ (y >> 1) ^ ((y & 1U) != 0 ? MatrixA : 0U);
                index = 0;
            }
            y = mt[index++];
            y ^= y >> 11;
            y ^= (y << 7) & 0x9d2c5680U;
            y ^= (y << 15) & 0xefc60000U;
            y ^= y >> 18;
            return y;
        }

        /// <summary>random.random(): 53-bit float in [0, 1).</summary>
        public double Random()
        {
            uint a = GenrandUInt32() >> 5, b = GenrandUInt32() >> 6;
            return (a * 67108864.0 + b) * (1.0 / 9007199254740992.0);
        }

        public ulong GetRandBits(int k)
        {
            if (k <= 0) return 0;
            if (k <= 32) return GenrandUInt32() >> (32 - k);
            ulong result = 0; int shift = 0;
            while (k > 0)
            {
                uint r = GenrandUInt32();
                if (k < 32) r >>= 32 - k;
                result |= (ulong)r << shift;
                shift += 32; k -= 32;
            }
            return result;
        }

        static int BitLength(long n) { int k = 0; ulong u = (ulong)n; while (u != 0) { k++; u >>= 1; } return k; }

        long RandBelow(long n)
        {
            int k = BitLength(n);
            long r = (long)GetRandBits(k);
            while (r >= n) r = (long)GetRandBits(k);
            return r;
        }

        /// <summary>random.randrange(stop).</summary>
        public int RandRange(int stop)
        {
            if (stop <= 0) throw new ArgumentException("empty range for randrange()");
            return (int)RandBelow(stop);
        }

        /// <summary>random.randrange(start, stop).</summary>
        public int RandRange(int start, int stop)
        {
            int width = stop - start;
            if (width <= 0) throw new ArgumentException("empty range for randrange()");
            return start + (int)RandBelow(width);
        }

        /// <summary>random.randrange(start, stop, step).</summary>
        public int RandRange(int start, int stop, int step)
        {
            if (step == 1) return RandRange(start, stop);
            int width = stop - start, n;
            if (step > 0) n = (int)Math.Floor((width + step - 1) / (double)step);
            else n = (int)Math.Floor((width + step + 1) / (double)step);
            if (n <= 0) throw new ArgumentException("empty range for randrange()");
            return start + step * (int)RandBelow(n);
        }

        public int RandInt(int a, int b) => RandRange(a, b + 1);
        public double Uniform(double a, double b) => a + (b - a) * Random();
        public float UniformF(double a, double b) => (float)Uniform(a, b);

        public T Choice<T>(IReadOnlyList<T> seq)
        {
            if (seq.Count == 0) throw new IndexOutOfRangeException("Cannot choose from an empty sequence");
            return seq[(int)RandBelow(seq.Count)];
        }

        public void Shuffle<T>(IList<T> x)
        {
            for (int i = x.Count - 1; i >= 1; i--)
            {
                int j = (int)RandBelow(i + 1);
                (x[i], x[j]) = (x[j], x[i]);
            }
        }

        public List<T> Sample<T>(IReadOnlyList<T> population, int k)
        {
            int n = population.Count;
            var result = new List<T>(k);
            int setsize = 21;
            if (k > 5) setsize += (int)Math.Pow(4, Math.Ceiling(Math.Log(k * 3, 4)));
            if (n <= setsize)
            {
                var pool = new List<T>(population);
                for (int i = 0; i < k; i++)
                {
                    int j = (int)RandBelow(n - i);
                    result.Add(pool[j]);
                    pool[j] = pool[n - i - 1];
                }
            }
            else
            {
                var selected = new HashSet<int>();
                for (int i = 0; i < k; i++)
                {
                    int j = (int)RandBelow(n);
                    while (selected.Contains(j)) j = (int)RandBelow(n);
                    selected.Add(j);
                    result.Add(population[j]);
                }
            }
            return result;
        }

        public double Gauss(double mu, double sigma)
        {
            double? z = gaussNext;
            gaussNext = null;
            if (z == null)
            {
                double x2pi = Random() * (Math.PI * 2);
                double g2rad = Math.Sqrt(-2.0 * Math.Log(1.0 - Random()));
                z = Math.Cos(x2pi) * g2rad;
                gaussNext = Math.Sin(x2pi) * g2rad;
            }
            return mu + z.Value * sigma;
        }

        /// <summary>random.choices(population, weights) for k=1.</summary>
        public T Choices<T>(IReadOnlyList<T> population, IReadOnlyList<double> weights)
        {
            if (weights == null) return population[(int)Math.Floor(Random() * population.Count)];
            var cum = new double[weights.Count];
            double acc = 0;
            for (int i = 0; i < weights.Count; i++) { acc += weights[i]; cum[i] = acc; }
            double total = cum[cum.Length - 1];
            double x = Random() * total;
            int lo = 0, hi = population.Count - 1;
            while (lo < hi) { int mid = (lo + hi) / 2; if (x < cum[mid]) hi = mid; else lo = mid + 1; }
            return population[lo];
        }

        public double Triangular(double low = 0, double high = 1, double? mode = null)
        {
            double u = Random();
            double c = mode == null ? 0.5 : (high == low ? 0.5 : (mode.Value - low) / (high - low));
            if (u > c) { u = 1.0 - u; c = 1.0 - c; (low, high) = (high, low); }
            return low + (high - low) * Math.Sqrt(u * c);
        }
    }
}
