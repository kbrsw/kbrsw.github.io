using migration.Models;

namespace Migration.Services;

public record Statistic(double P5, double P50, double P95);

public record MigrationResult(
    double PoreWaterVelocity,
    Statistic PoreWaterVelocityStats,
    double RetardationFactor,
    Statistic RetardationFactorStats,
    double MigrationVelocity,
    Statistic MigrationVelocityStats,
    double ArrivalTimeDays,
    Statistic ArrivalTimeStats,
    double DispersionCoefficient,
    Statistic DispersionStats,
    double PecletNumber,
    double DecayConstant,
    double ConcentrationAtDistance,
    double[] Distances,
    double[] Concentrations,
    double[] LowerBounds,
    double[] UpperBounds);

public record TimeProfile(double[] TimesDays, double[] Concentrations);

public record ChartData(
    string[] Labels,
    string[] Names,
    double[][] Series,
    string YAxisTitle,
    string ScaleNote,
    bool Negligible);

public class MigrationCalculator
{
    private const int MonteCarloRuns = 15000;
    private const int ProfilePoints = 251;
    private const int ProfileLabelStep = 25;
    private const int TimeLabelStep = 30;

    public MigrationResult Calculate(MigrationInput input)
    {
        Validate(input);

        var poreVelocity = PoreWaterVelocity(
            input.HydraulicConductivity, input.Gradient, input.Porosity);

        var retardation = RetardationFactor(
            input.Kd, input.BulkDensity, input.Porosity);

        var migrationVelocity = poreVelocity / retardation;
        var dispersion = input.LongitudinalDispersion * migrationVelocity;
        var decay = Math.Log(2) / (input.HalfLifeYears * 365.0);
        var peclet = migrationVelocity * input.DistanceM / dispersion;
        var arrivalTime = input.DistanceM / migrationVelocity;

        var vSamples = new List<double>(MonteCarloRuns);
        var rSamples = new List<double>(MonteCarloRuns);
        var vrSamples = new List<double>(MonteCarloRuns);
        var tSamples = new List<double>(MonteCarloRuns);
        var dSamples = new List<double>(MonteCarloRuns);

        for (int i = 0; i < MonteCarloRuns; i++)
        {
            var k = Randomize(input.HydraulicConductivity, input.HydraulicConductivityErrorPercent);
            var grad = Randomize(input.Gradient, input.GradientErrorPercent);
            var n = Math.Max(0.01, Randomize(input.Porosity, input.PorosityErrorPercent));
            var rho = Randomize(input.BulkDensity, input.BulkDensityErrorPercent);
            var alpha = Randomize(input.LongitudinalDispersion, input.DispersionErrorPercent);

            var v = PoreWaterVelocity(k, grad, n);
            var r = RetardationFactor(input.Kd, rho, n);
            var vr = v / r;

            vSamples.Add(v);
            rSamples.Add(r);
            vrSamples.Add(vr);
            tSamples.Add(input.DistanceM / vr);
            dSamples.Add(alpha * vr);
        }

        var vStats = GetStatistic(vSamples);
        var rStats = GetStatistic(rSamples);
        var vrStats = GetStatistic(vrSamples);
        var tStats = GetStatistic(tSamples);
        var dStats = GetStatistic(dSamples);

        var distances = new double[ProfilePoints];
        var concentrations = new double[ProfilePoints];
        var lower = new double[ProfilePoints];
        var upper = new double[ProfilePoints];

        for (int i = 0; i < ProfilePoints; i++)
        {
            var x = i * input.DistanceM * 1.8 / (ProfilePoints - 1);

            var c = Concentration(x, arrivalTime, migrationVelocity, dispersion,
                decay, input.InitialConcentration, input.SourceType, input.SourceDurationDays);

            var c1 = Concentration(x, arrivalTime, vrStats.P5, dStats.P95,
                decay, input.InitialConcentration, input.SourceType, input.SourceDurationDays);

            var c2 = Concentration(x, arrivalTime, vrStats.P95, dStats.P5,
                decay, input.InitialConcentration, input.SourceType, input.SourceDurationDays);

            distances[i] = x;
            concentrations[i] = c;
            lower[i] = Math.Min(c, Math.Min(c1, c2));
            upper[i] = Math.Max(c, Math.Max(c1, c2));
        }

        var cAtDistance = Concentration(input.DistanceM, arrivalTime, migrationVelocity,
            dispersion, decay, input.InitialConcentration,
            input.SourceType, input.SourceDurationDays);

        return new MigrationResult(
            poreVelocity, vStats,
            retardation, rStats,
            migrationVelocity, vrStats,
            arrivalTime, tStats,
            dispersion, dStats,
            peclet,
            decay,
            cAtDistance,
            distances, concentrations, lower, upper);
    }

    public TimeProfile CalculateTimeProfile(
        MigrationInput input,
        double controlDistanceM,
        double endTimeDays,
        int pointCount = 301)
    {
        Validate(input);

        if (endTimeDays <= 0)
            throw new ArgumentException("Конечное время должно быть больше нуля.");
        if (controlDistanceM < 0)
            throw new ArgumentException("Расстояние до точки не может быть отрицательным.");

        var poreVelocity = PoreWaterVelocity(
            input.HydraulicConductivity, input.Gradient, input.Porosity);

        var retardation = RetardationFactor(
            input.Kd, input.BulkDensity, input.Porosity);

        var migrationVelocity = poreVelocity / retardation;
        var dispersion = input.LongitudinalDispersion * migrationVelocity;
        var decay = Math.Log(2) / (input.HalfLifeYears * 365.0);

        var times = new double[pointCount];
        var concentrations = new double[pointCount];

        for (int i = 0; i < pointCount; i++)
        {
            var t = endTimeDays * i / (pointCount - 1);

            times[i] = t;
            concentrations[i] = Concentration(controlDistanceM, t, migrationVelocity,
                dispersion, decay, input.InitialConcentration,
                input.SourceType, input.SourceDurationDays);
        }

        return new TimeProfile(times, concentrations);
    }

    // ---------- Подготовка данных для графиков ----------

    public ChartData BuildProfileChart(MigrationInput input, MigrationResult result)
    {
        var pulse = input.SourceType == SourceType.Pulse;
        var reference = Reference(input, result.UpperBounds);

        return new ChartData(
            MakeLabels(result.Distances, ProfileLabelStep),
            new[] { "Расчёт", "Нижняя граница P5", "Верхняя граница P95" },
            new[]
            {
                ToPercent(result.Concentrations, reference),
                ToPercent(result.LowerBounds, reference),
                ToPercent(result.UpperBounds, reference)
            },
            pulse ? "Концентрация, % от максимума" : "C / C₀, %",
            pulse ? "% от максимума верхней границы" : "% от C₀",
            result.UpperBounds.Max() / reference * 100.0 < 0.01);
    }

    public ChartData BuildTimeChart(
        MigrationInput input,
        TimeProfile profile,
        double controlDistanceM)
    {
        var pulse = input.SourceType == SourceType.Pulse;
        var reference = Reference(input, profile.Concentrations);

        return new ChartData(
            MakeLabels(profile.TimesDays, TimeLabelStep),
            new[] { $"x = {controlDistanceM:0.##} м" },
            new[] { ToPercent(profile.Concentrations, reference) },
            pulse ? "Концентрация, % от максимума" : "C / C₀, %",
            pulse ? "% от максимума" : "% от C₀",
            profile.Concentrations.Max() / reference * 100.0 < 0.01);
    }

    private static double Reference(MigrationInput input, double[] values)
    {
        if (input.SourceType == SourceType.Pulse)
            return Math.Max(values.Max(), 1e-300);

        return input.InitialConcentration > 0 ? input.InitialConcentration : 1;
    }

    private static double[] ToPercent(double[] values, double reference) =>
        values.Select(v => v / reference * 100.0).ToArray();

    private static string[] MakeLabels(double[] xs, int step)
    {
        var labels = new string[xs.Length];

        for (int i = 0; i < xs.Length; i++)
            labels[i] = i % step == 0 ? xs[i].ToString("0") : "";

        return labels;
    }

    // ---------- Математика ----------

    private static void Validate(MigrationInput input)
    {
        if (input.Porosity <= 0)
            throw new ArgumentException("Пористость должна быть больше нуля.");
        if (input.HalfLifeYears <= 0)
            throw new ArgumentException("Период полураспада должен быть больше нуля.");
        if (input.HydraulicConductivity <= 0 || input.Gradient <= 0)
            throw new ArgumentException("Коэффициент фильтрации и градиент должны быть больше нуля.");
        if (input.LongitudinalDispersion <= 0)
            throw new ArgumentException("Продольная дисперсия должна быть больше нуля.");
        if (input.DistanceM <= 0)
            throw new ArgumentException("Расстояние должно быть больше нуля.");
        if (input.Kd < 0)
            throw new ArgumentException("Kd не может быть отрицательным.");
    }

    private static double PoreWaterVelocity(double k, double gradient, double porosity)
        => k * gradient / porosity;

    private static double RetardationFactor(double kd, double bulkDensity, double porosity)
        => 1.0 + kd * bulkDensity / porosity;

    private static double Randomize(double value, double errorPercent)
    {
        if (errorPercent <= 0)
            return value;

        var factor = 1.0 + (Random.Shared.NextDouble() * 2.0 - 1.0) * errorPercent / 100.0;
        return value * factor;
    }

    private static Statistic GetStatistic(List<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();

        return new Statistic(
            Percentile(sorted, 0.05),
            Percentile(sorted, 0.50),
            Percentile(sorted, 0.95));
    }

    private static double Percentile(List<double> sorted, double p)
    {
        if (sorted.Count == 0)
            return double.NaN;

        var index = (sorted.Count - 1) * p;
        var lo = (int)Math.Floor(index);
        var hi = (int)Math.Ceiling(index);

        if (lo == hi)
            return sorted[lo];

        var w = index - lo;
        return sorted[lo] * (1 - w) + sorted[hi] * w;
    }

    private static double Concentration(
        double x,
        double t,
        double v,
        double d,
        double lambda,
        double c0,
        SourceType sourceType,
        double durationDays)
    {
        if (t <= 0 || x < 0 || d <= 0 || v <= 0)
            return 0;

        switch (sourceType)
        {
            case SourceType.Pulse:
            {
                var variance = 2 * d * t;
                var shift = x - v * t;

                return c0 / Math.Sqrt(2 * Math.PI * variance) *
                       Math.Exp(-shift * shift / (2 * variance) - lambda * t);
            }

            case SourceType.Finite:
            {
                var main = ContinuousUnit(x, t, v, d, lambda);
                var tail = t > durationDays
                    ? ContinuousUnit(x, t - durationDays, v, d, lambda)
                    : 0.0;

                return c0 * Math.Max(0.0, main - tail);
            }

            default:
                return c0 * ContinuousUnit(x, t, v, d, lambda);
        }
    }

    private static double ContinuousUnit(double x, double t, double v, double d, double lambda)
    {
        if (t <= 0 || d <= 0)
            return 0;

        var denominator = 2 * Math.Sqrt(d * t);
        var arg1 = (x - v * t) / denominator;
        var arg2 = (x + v * t) / denominator;

        var shift = x - v * t;
        var secondTerm = Math.Exp(-shift * shift / (4 * d * t)) * Erfcx(arg2);

        return 0.5 * Math.Exp(-lambda * t) * (Erfc(arg1) + secondTerm);
    }

    private static double ErfSeries(double z)
    {
        var term = z;
        var sum = z;
        var z2 = z * z;

        for (int n = 1; n < 80; n++)
        {
            term *= -z2 / n;
            sum += term / (2 * n + 1);
        }

        return 2.0 / Math.Sqrt(Math.PI) * sum;
    }

    private static double Erfcx(double z)
    {
        if (z < 0)
            return 2.0 * Math.Exp(z * z) - Erfcx(-z);

        if (z < 2.0)
            return Math.Exp(z * z) * (1.0 - ErfSeries(z));

        var f = z;

        for (int k = 80; k >= 1; k--)
            f = z + (k / 2.0) / f;

        return 1.0 / (Math.Sqrt(Math.PI) * f);
    }

    private static double Erfc(double x)
    {
        if (double.IsNaN(x))
            return double.NaN;
        if (double.IsPositiveInfinity(x))
            return 0;
        if (double.IsNegativeInfinity(x))
            return 2;
        if (x < 0)
            return 2.0 - Erfc(-x);
        if (x < 2.0)
            return 1.0 - ErfSeries(x);

        return Math.Exp(-x * x) * Erfcx(x);
    }
}