namespace DebtLens.Application.Estimation;

public sealed record EstimateDistribution(double P50, double P80, IReadOnlyList<double> Samples);

/// <summary>
/// ROADMAP-post-mvp.md 0.5: "никаких точечных выводов" - every estimate is a simulated distribution,
/// never a single number. Each unit of work in a category draws independently from that category's
/// Beta-PERT(optimistic, mostLikely, pessimistic) distribution; totals across categories and units
/// are summed per simulation run, then P50/P80 are read off the resulting distribution of totals.
/// </summary>
public static class MonteCarloEngine
{
    /// <summary>counts: category -> number of units of that category in this change's scope.</summary>
    public static EstimateDistribution Simulate(
        IReadOnlyDictionary<string, int> counts, IReadOnlyDictionary<string, RateEstimate> rates, int sampleCount, int? seed = null)
    {
        var random = seed is null ? new Random() : new Random(seed.Value);
        var samples = new double[sampleCount];

        for (var i = 0; i < sampleCount; i++)
        {
            var total = 0.0;
            foreach (var (category, count) in counts)
            {
                if (count <= 0 || !rates.TryGetValue(category, out var rate))
                {
                    continue;
                }

                for (var unit = 0; unit < count; unit++)
                {
                    total += SamplePert(rate.Optimistic, rate.MostLikely, rate.Pessimistic, random);
                }
            }

            samples[i] = total;
        }

        Array.Sort(samples);
        return new EstimateDistribution(Percentile(samples, 0.50), Percentile(samples, 0.80), samples);
    }

    /// <summary>Beta-PERT via alpha=1+4(m-o)/(p-o), beta=1+4(p-m)/(p-o), scaled Beta(alpha,beta) draw. Degenerates to a point mass when pessimistic==optimistic (no spread to sample).</summary>
    private static double SamplePert(double optimistic, double mostLikely, double pessimistic, Random random)
    {
        var (o, m, p) = optimistic <= pessimistic ? (optimistic, mostLikely, pessimistic) : (pessimistic, mostLikely, optimistic);
        if (p - o < 1e-9)
        {
            return o;
        }

        var clampedM = Math.Clamp(m, o, p);
        var alpha = 1 + 4 * (clampedM - o) / (p - o);
        var beta = 1 + 4 * (p - clampedM) / (p - o);
        var x = SampleBeta(alpha, beta, random);
        return o + (x * (p - o));
    }

    private static double SampleBeta(double alpha, double beta, Random random)
    {
        var x = SampleGamma(alpha, random);
        var y = SampleGamma(beta, random);
        return x / (x + y);
    }

    /// <summary>Marsaglia-Tsang method (shape&gt;=1; shape&lt;1 boosted via the standard u^(1/shape) trick).</summary>
    private static double SampleGamma(double shape, Random random)
    {
        if (shape < 1)
        {
            var u = random.NextDouble();
            return SampleGamma(shape + 1, random) * Math.Pow(u, 1.0 / shape);
        }

        var d = shape - (1.0 / 3.0);
        var c = 1.0 / Math.Sqrt(9 * d);
        while (true)
        {
            double x, v;
            do
            {
                x = SampleStandardNormal(random);
                v = 1 + (c * x);
            } while (v <= 0);

            v *= v * v;
            var u = random.NextDouble();
            if (u < 1 - (0.0331 * x * x * x * x))
            {
                return d * v;
            }

            if (Math.Log(u) < (0.5 * x * x) + (d * (1 - v + Math.Log(v))))
            {
                return d * v;
            }
        }
    }

    private static double SampleStandardNormal(Random random)
    {
        var u1 = 1.0 - random.NextDouble();
        var u2 = random.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
    }

    private static double Percentile(double[] sortedSamples, double fraction)
    {
        if (sortedSamples.Length == 0)
        {
            return 0;
        }

        var index = (int)Math.Ceiling(fraction * sortedSamples.Length) - 1;
        return sortedSamples[Math.Clamp(index, 0, sortedSamples.Length - 1)];
    }
}
