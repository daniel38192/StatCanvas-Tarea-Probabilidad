using System.Globalization;
using ProyectoDeProbabilidadYEstadistica.Models;
using ProyectoDeProbabilidadYEstadistica.Services.Shared;

namespace ProyectoDeProbabilidadYEstadistica.Services.SampleSize;

// Tamano de muestra n para estimar una media (sigma conocida o s muestral) o
// una proporcion. Los numeros llegan como strings (politica anti-cultura) y
// se parsean aqui: invariant-first con fallback a la cultura actual.
// Los errores se keyean con los nombres de propiedad del InputViewModel.
public class SampleSizeService : ISampleSizeService
{
    private static readonly string[] AllowedGoals = ["media-sigma", "media-t", "proporcion"];
    private const int MaxIterations = 50;
    private const double FallbackProportion = 0.5d;

    public CalculationResult<SampleSizeResultViewModel> TryCalculate(SampleSizeCalculationRequest request)
    {
        var errors = new Dictionary<string, List<string>>();
        var goal = NormalizeGoal(request.Goal);

        if (!AllowedGoals.Contains(goal))
        {
            AddError(errors, nameof(request.Goal), "Selecciona un objetivo de muestreo valido.");
        }

        if (!TryMapConfidenceLevel(request.ConfidenceLevel, out var alpha))
        {
            AddError(errors, nameof(request.ConfidenceLevel), "Selecciona un nivel de confianza valido.");
        }

        if (!TryParsePositive(request.MarginOfError, out var marginOfError))
        {
            AddError(errors, nameof(request.MarginOfError), "Ingresa un margen de error valido mayor que cero.");
        }

        double? populationSigma = null;
        double? sampleStdDev = null;

        // Solo se validan los campos del objetivo elegido.
        if (goal == "media-sigma")
        {
            if (!TryParsePositive(request.PopulationSigma, out var sigma))
            {
                AddError(errors, nameof(request.PopulationSigma), "Ingresa una desviacion estandar valida mayor que cero.");
            }
            else
            {
                populationSigma = sigma;
            }
        }
        else if (goal == "media-t")
        {
            if (!TryParsePositive(request.SampleStdDev, out var stdDev))
            {
                AddError(errors, nameof(request.SampleStdDev), "Ingresa una desviacion estandar valida mayor que cero.");
            }
            else
            {
                sampleStdDev = stdDev;
            }
        }

        var requestedProportion = 0d;
        var proportionUsed = FallbackProportion;
        var proportionSubstituted = false;

        // p = 0 o p = 1 no es error: aviso docente y sustitucion por 0.5 (regla de curso).
        if (goal == "proporcion")
        {
            if (!TryParse(request.EstimatedProportion, out var proportion)
                || !double.IsFinite(proportion)
                || proportion < 0d
                || proportion > 1d)
            {
                AddError(errors, nameof(request.EstimatedProportion), "Ingresa una proporcion estimada entre 0 y 1.");
            }
            else
            {
                requestedProportion = proportion;
                proportionSubstituted = proportion == 0d || proportion == 1d;
                proportionUsed = proportionSubstituted ? FallbackProportion : proportion;
            }
        }

        var hasPopulationSize = false;
        var populationSize = 0d;
        var rawPopulationSize = request.PopulationSize?.Trim() ?? string.Empty;

        if (rawPopulationSize.Length > 0)
        {
            hasPopulationSize = TryParse(rawPopulationSize, out populationSize)
                && double.IsFinite(populationSize)
                && NearlyInteger(populationSize)
                && populationSize >= 2d
                && populationSize <= int.MaxValue;

            if (!hasPopulationSize)
            {
                AddError(errors, nameof(request.PopulationSize), "Ingresa un tamano poblacional valido: entero mayor o igual a 2.");
            }
        }

        if (errors.Count > 0)
        {
            return CalculationResult<SampleSizeResultViewModel>.Failure(errors);
        }

        return CalculateCore(
            goal,
            alpha,
            marginOfError,
            populationSigma,
            sampleStdDev,
            requestedProportion,
            proportionUsed,
            proportionSubstituted,
            hasPopulationSize ? populationSize : null);
    }

    private static CalculationResult<SampleSizeResultViewModel> CalculateCore(
        string goal,
        double alpha,
        double marginOfError,
        double? populationSigma,
        double? sampleStdDev,
        double requestedProportion,
        double proportionUsed,
        bool proportionSubstituted,
        double? populationSize)
    {
        var z = InverseStandardNormalCdf(1d - (alpha / 2d));

        // n0 continuo de la rama z (en la rama t es el arranque).
        var continuous = goal switch
        {
            "media-sigma" => z * z * populationSigma!.Value * populationSigma.Value / (marginOfError * marginOfError),
            "media-t" => z * z * sampleStdDev!.Value * sampleStdDev.Value / (marginOfError * marginOfError),
            _ => z * z * proportionUsed * (1d - proportionUsed) / (marginOfError * marginOfError)
        };

        if (!double.IsFinite(continuous) || continuous > int.MaxValue)
        {
            var overflowErrors = new Dictionary<string, List<string>>();
            AddError(overflowErrors, "MarginOfError", "Los valores ingresados producen un tamano de muestra demasiado grande. Revisa la escala de la desviacion frente al margen de error.");
            return CalculationResult<SampleSizeResultViewModel>.Failure(overflowErrors);
        }

        return CalculationResult<SampleSizeResultViewModel>.Success(
            goal switch
            {
                "media-sigma" => BuildKnownSigmaResult(alpha, marginOfError, populationSigma!.Value, continuous, z, populationSize),
                "media-t" => BuildStdDevResult(alpha, marginOfError, sampleStdDev!.Value, continuous, z, populationSize),
                _ => BuildProportionResult(alpha, marginOfError, requestedProportion, proportionUsed, proportionSubstituted, continuous, z, populationSize)
            });
    }

    // Media con sigma conocida: n0 = (z * sigma / E)^2, techo al final,
    // FPC (si N fue indicada) aplicado sobre el n0 ya ceiling-eados.
    private static SampleSizeResultViewModel BuildKnownSigmaResult(
        double alpha,
        double marginOfError,
        double sigma,
        double continuous,
        double z,
        double? populationSize)
    {
        var final = CeilingToSampleSize(continuous);
        var withFpc = ApplyFpc(final, populationSize);
        var adopted = withFpc ?? final;

        return new SampleSizeResultViewModel
        {
            Goal = "media-sigma",
            GoalText = "Media con desviacion estandar poblacional conocida",
            FormulaText = BuildFormulaText("n = (z * sigma / E)^2", populationSize),
            Alpha = alpha,
            ConfidenceLevelText = GetConfidenceLevelText(alpha),
            CriticalType = "z",
            CriticalValue = z,
            MarginOfError = marginOfError,
            ContinuousSampleSize = continuous,
            CeiledSampleSize = final,
            FinalSampleSize = final,
            PopulationSizeN = populationSize is { } size ? (int)size : null,
            FinalSampleSizeWithFpc = withFpc,
            CheckedMarginOfError = z * sigma / Math.Sqrt(adopted),
            SigmaUsed = sigma
        };
    }

    // Media con s muestral: arranque con z y luego iteracion sobre la inversa t
    // con df del n visitado. Cada paso adopta su techo (el punto de parada es
    // entero, no se necesita un techo adicional al final). FPC (si N) se aplica
    // sobre el n final del ciclo, no durante la iteracion.
    private static SampleSizeResultViewModel BuildStdDevResult(
        double alpha,
        double marginOfError,
        double sampleStdDev,
        double continuous,
        double z,
        double? populationSize)
    {
        var start = Math.Max(CeilingToSampleSize(continuous), 2);
        var visited = new HashSet<int> { start };
        var current = start;
        var iterations = 0;

        while (iterations < MaxIterations)
        {
            iterations++;
            var t = InverseStudentTCdf(1d - (alpha / 2d), current - 1);
            var continuousNext = t * t * sampleStdDev * sampleStdDev / (marginOfError * marginOfError);
            var next = double.IsFinite(continuousNext) && continuousNext <= int.MaxValue
                ? Math.Max(CeilingToSampleSize(continuousNext), 2)
                : int.MaxValue;

            if (next == current)
            {
                break;
            }

            if (visited.Contains(next))
            {
                // Ciclo de dos puntos: se conserva el mayor de los visitados.
                current = Math.Max(current, next);
                break;
            }

            visited.Add(next);
            current = next;
        }

        var final = current;
        var degreesOfFreedom = final - 1;
        var finalCritical = InverseStudentTCdf(1d - (alpha / 2d), degreesOfFreedom);
        var withFpc = ApplyFpc(final, populationSize);
        var adopted = withFpc ?? final;

        return new SampleSizeResultViewModel
        {
            Goal = "media-t",
            GoalText = "Media con desviacion estandar muestral",
            FormulaText = BuildFormulaText("n = (t * s / E)^2 con arranque z e iteracion sobre grados de libertad", populationSize),
            Alpha = alpha,
            ConfidenceLevelText = GetConfidenceLevelText(alpha),
            CriticalType = "t",
            CriticalValue = finalCritical,
            DegreesOfFreedom = degreesOfFreedom,
            Iterations = iterations,
            MarginOfError = marginOfError,
            ContinuousSampleSize = continuous,
            CeiledSampleSize = start,
            FinalSampleSize = final,
            PopulationSizeN = populationSize is { } size ? (int)size : null,
            FinalSampleSizeWithFpc = withFpc,
            CheckedMarginOfError = finalCritical * sampleStdDev / Math.Sqrt(adopted),
            SigmaUsed = sampleStdDev
        };
    }

    // Proporcion: n0 = z^2 * p * q / E^2, techo al final, FPC (si N) sobre el n0 techo.
    // Si p = 0 o p = 1 se sustituyo por 0.5 y se documenta con una nota.
    private static SampleSizeResultViewModel BuildProportionResult(
        double alpha,
        double marginOfError,
        double requestedProportion,
        double proportionUsed,
        bool proportionSubstituted,
        double continuous,
        double z,
        double? populationSize)
    {
        var final = CeilingToSampleSize(continuous);
        var withFpc = ApplyFpc(final, populationSize);
        var adopted = withFpc ?? final;
        var checkedMargin = z * Math.Sqrt(proportionUsed * (1d - proportionUsed) / adopted);

        return new SampleSizeResultViewModel
        {
            Goal = "proporcion",
            GoalText = "Proporcion poblacional",
            FormulaText = BuildFormulaText("n = z^2 * p * q / E^2", populationSize),
            Alpha = alpha,
            ConfidenceLevelText = GetConfidenceLevelText(alpha),
            CriticalType = "z",
            CriticalValue = z,
            MarginOfError = marginOfError,
            ContinuousSampleSize = continuous,
            CeiledSampleSize = final,
            FinalSampleSize = final,
            PopulationSizeN = populationSize is { } size ? (int)size : null,
            FinalSampleSizeWithFpc = withFpc,
            CheckedMarginOfError = checkedMargin,
            ProportionUsed = proportionUsed,
            ProportionSubstituted = proportionSubstituted,
            ProportionNote = proportionSubstituted
                ? $"La proporcion ingresada (p = {requestedProportion.ToString("0.##", CultureInfo.InvariantCulture)}) es 0 o 1; se sustituyo por 0.5 para el calculo."
                : string.Empty
        };
    }

    // Factor de correccion por poblacion finita sobre un n ya entero:
    // n_ajustado = n / (1 + (n - 1) / N). Devuelve null cuando N no fue indicada.
    private static int? ApplyFpc(int finalSampleSize, double? populationSize)
    {
        if (populationSize is not { } size)
        {
            return null;
        }

        var adjusted = finalSampleSize / (1d + ((finalSampleSize - 1d) / size));
        return CeilingToSampleSize(adjusted);
    }

    private static string BuildFormulaText(string baseFormula, double? populationSize)
    {
        return populationSize is null
            ? baseFormula
            : $"{baseFormula}; N finita: n_ajustado = n / (1 + (n - 1) / N)";
    }

    private static string GetConfidenceLevelText(double alpha)
    {
        return alpha switch
        {
            0.10d => "90",
            0.05d => "95",
            _ => "99"
        };
    }

    private static bool TryMapConfidenceLevel(string? confidenceLevel, out double alpha)
    {
        switch (NormalizeGoal(confidenceLevel))
        {
            case "90":
                alpha = 0.10d;
                return true;
            case "95":
                alpha = 0.05d;
                return true;
            case "99":
                alpha = 0.01d;
                return true;
            default:
                alpha = 0d;
                return false;
        }
    }

    private static string NormalizeGoal(string? raw)
    {
        return raw?.Trim().ToLowerInvariant() ?? string.Empty;
    }

    private static bool TryParsePositive(string? raw, out double value)
    {
        return TryParse(raw, out value) && double.IsFinite(value) && value > 0d;
    }

    // Parseo invariant-first con fallback a la cultura actual, igual que SampleTextParser.
    private static bool TryParse(string? raw, out double value)
    {
        var token = raw?.Trim() ?? string.Empty;

        if (token.Length == 0)
        {
            value = 0d;
            return false;
        }

        if (double.TryParse(token, NumberStyles.Float | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var invariantValue))
        {
            value = invariantValue;
            return true;
        }

        if (double.TryParse(token, NumberStyles.Float | NumberStyles.AllowLeadingSign, CultureInfo.CurrentCulture, out var currentCultureValue))
        {
            value = currentCultureValue;
            return true;
        }

        value = 0d;
        return false;
    }

    private static bool NearlyInteger(double value)
    {
        return Math.Abs(value - Math.Truncate(value)) < 1e-9d;
    }

    private static int CeilingToSampleSize(double continuous)
    {
        return (int)Math.Ceiling(continuous);
    }

    // Delegacion: la implementacion vive en StatMath (material compartido).
    private static double InverseStandardNormalCdf(double probability) => StatMath.InverseStandardNormalCdf(probability);

    private static double InverseStudentTCdf(double probability, int degreesOfFreedom) => StatMath.InverseStudentTCdf(probability, degreesOfFreedom);

    private static void AddError(Dictionary<string, List<string>> errors, string key, string message)
    {
        if (!errors.TryGetValue(key, out var messages))
        {
            messages = [];
            errors[key] = messages;
        }

        messages.Add(message);
    }
}
