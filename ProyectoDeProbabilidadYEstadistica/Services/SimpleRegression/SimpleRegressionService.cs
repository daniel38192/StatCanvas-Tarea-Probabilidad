using System.Globalization;
using System.Text;
using ProyectoDeProbabilidadYEstadistica.Models;
using ProyectoDeProbabilidadYEstadistica.Services.Shared;

namespace ProyectoDeProbabilidadYEstadistica.Services.SimpleRegression;

// Regresion lineal simple por minimos cuadrados: una linea por par x,y
// parseada por el SampleTextParser compartido (y siempre al final; columna
// 0 = x, columna 1 = y). Alpha y x0 se enlazan como strings (politica
// anti-cultura) y se parsean aqui: invariant-first con fallback a la cultura
// actual. Los errores se keyean con los nombres de propiedad del
// InputViewModel. El ajuste perfecto (SSE = 0 relativo a SSTO) es rama
// docente: sin se/t/p-value (nulls) y con conclusion por comparacion directa.
public class SimpleRegressionService : ISimpleRegressionService
{
    private const string RejectPerfectFitConclusion = "Se rechaza H0: la pendiente es distinta de cero (ajuste perfecto).";
    private const string RejectConclusion = "Se rechaza H0: la pendiente es distinta de cero.";
    private const string NoRejectConclusion = "No se rechaza H0: no hay evidencia de que la pendiente sea distinta de cero.";
    private const string PerfectFitNote = "SSE = 0: el ajuste es exacto y no hay incertidumbre residual; los valores que no aplican se muestran con guion.";
    private const string ExtrapolationNoteTemplate = "Advertencia: x0 esta fuera del rango observado [{0}, {1}]; el ajuste puede no ser valido fuera de ese rango.";
    private const double PerfectFitRelativeTolerance = 1e-12d;
    private const double ZeroVariationRelativeTolerance = 1e-12d;
    private const int ChartWidth = 900;
    private const int ChartHeight = 420;

    public CalculationResult<IReadOnlyList<IReadOnlyList<double>>> TryParsePairs(string rawPairs)
    {
        return SampleTextParser.TryParseGrid(rawPairs, nameof(SimpleRegressionInputViewModel.RawPairs), minCols: 2, maxCols: 2);
    }

    public CalculationResult<SimpleRegressionResultViewModel> TryCalculate(SimpleRegressionCalculationRequest request)
    {
        var errors = new Dictionary<string, List<string>>();
        var pairs = request.Pairs ?? [];

        if (pairs.Count < 3)
        {
            AddError(errors, nameof(SimpleRegressionInputViewModel.RawPairs), "Ingresa al menos 3 pares de valores.");
        }

        if (!TryParseAlpha(request.Alpha, out var alpha))
        {
            AddError(errors, nameof(request.Alpha), "Ingresa un alpha valido entre 0 y 1.");
        }

        var hasXToPredict = false;
        var xToPredict = 0d;
        var rawXToPredict = request.XToPredict?.Trim() ?? string.Empty;

        // x0 es opcional: solo se valida cuando el campo no esta vacio.
        if (rawXToPredict.Length > 0)
        {
            if (TryParseFinite(rawXToPredict, out var parsedX))
            {
                hasXToPredict = true;
                xToPredict = parsedX;
            }
            else
            {
                AddError(errors, nameof(request.XToPredict), "Ingresa un valor de x valido para predecir.");
            }
        }

        if (pairs.Count < 3 || errors.Count > 0)
        {
            return CalculationResult<SimpleRegressionResultViewModel>.Failure(errors);
        }

        var pairsArray = pairs.ToArray();
        var xs = pairsArray.Select(pair => pair[0]).ToArray();
        var ys = pairsArray.Select(pair => pair[1]).ToArray();

        if (HasNoVariation(errors, xs, ys))
        {
            return CalculationResult<SimpleRegressionResultViewModel>.Failure(errors);
        }

        return CalculationResult<SimpleRegressionResultViewModel>.Success(
            BuildResult(pairsArray, xs, ys, alpha, hasXToPredict, xToPredict));
    }

    private static bool HasNoVariation(
        Dictionary<string, List<string>> errors,
        IReadOnlyList<double> xs,
        IReadOnlyList<double> ys)
    {
        var meanX = xs.Average();
        var meanY = ys.Average();
        var sumOfSquaresX = 0d;
        var sumOfCrossProducts = 0d;
        var sumOfSquaresY = 0d;
        var squaredSumX = 0d;
        var squaredSumY = 0d;

        for (var index = 0; index < xs.Count; index++)
        {
            var deviationX = xs[index] - meanX;
            var deviationY = ys[index] - meanY;
            sumOfSquaresX += deviationX * deviationX;
            sumOfCrossProducts += deviationX * deviationY;
            sumOfSquaresY += deviationY * deviationY;
            squaredSumX += xs[index] * xs[index];
            squaredSumY += ys[index] * ys[index];
        }

        var foundNoVariation = false;

        // Umbral relativo a la escala de los datos: detecta tanto Sxx/Syy
        // exactamente cero como el polvo numerico que queda cuando todas las
        // x todas las y fueran iguales en punto flotante.
        if (sumOfSquaresX <= ZeroVariationRelativeTolerance * Math.Max(1d, squaredSumX))
        {
            AddError(errors, nameof(SimpleRegressionInputViewModel.RawPairs), "Los valores de x necesitan variacion para calcular la regresion.");
            foundNoVariation = true;
        }

        if (sumOfSquaresY <= ZeroVariationRelativeTolerance * Math.Max(1d, squaredSumY))
        {
            AddError(errors, nameof(SimpleRegressionInputViewModel.RawPairs), "Los valores de y necesitan variacion para calcular la regresion.");
            foundNoVariation = true;
        }

        return foundNoVariation;
    }

    private static SimpleRegressionResultViewModel BuildResult(
        IReadOnlyList<IReadOnlyList<double>> pairs,
        IReadOnlyList<double> xs,
        IReadOnlyList<double> ys,
        double alpha,
        bool hasXToPredict,
        double xToPredict)
    {
        var n = pairs.Count;
        var meanX = xs.Average();
        var meanY = ys.Average();
        var sumOfSquaresX = 0d;
        var sumOfCrossProducts = 0d;
        var sumOfSquaresTotal = 0d;

        for (var index = 0; index < n; index++)
        {
            var deviationX = xs[index] - meanX;
            var deviationY = ys[index] - meanY;
            sumOfSquaresX += deviationX * deviationX;
            sumOfCrossProducts += deviationX * deviationY;
            sumOfSquaresTotal += deviationY * deviationY;
        }

        var slope = sumOfCrossProducts / sumOfSquaresX;                 // b1 = Sxy / Sxx
        var intercept = meanY - (slope * meanX);                        // b0 = y-barra - b1 * x-barra
        var sumOfSquaresRegression = slope * sumOfCrossProducts;        // SSR = b1 * Sxy
        var sumOfSquaresError = Math.Max(sumOfSquaresTotal - sumOfSquaresRegression, 0d); // SSE = SSTO - SSR

        // Ajuste perfecto por umbral relativo: sin incertidumbre residual,
        // se/t/p-value no aplican y los intervalos colapsan al valor exacto.
        var isPerfectFit = sumOfSquaresError <= PerfectFitRelativeTolerance * sumOfSquaresTotal;

        if (isPerfectFit)
        {
            sumOfSquaresError = 0d;
        }

        var degreesOfFreedom = n - 2;
        var meanSquareError = sumOfSquaresError / degreesOfFreedom;     // s^2 = SSE / (n - 2)
        var residualStandardDeviation = Math.Sqrt(meanSquareError);     // s
        var standardDeviationX = Math.Sqrt(sumOfSquaresX / (n - 1));
        var standardDeviationY = Math.Sqrt(sumOfSquaresTotal / (n - 1));

        // r = b1 * sx / sy (con las s de muestra, ddof = 1); R2 = SSR / SSTO.
        var correlation = Math.Clamp(slope * standardDeviationX / standardDeviationY, -1d, 1d);
        var coefficientOfDetermination = sumOfSquaresRegression / sumOfSquaresTotal;

        var criticalValue = InverseStudentTCdf(1d - (alpha / 2d), degreesOfFreedom);
        var standardErrorSlope = residualStandardDeviation / Math.Sqrt(sumOfSquaresX);
        var standardErrorIntercept = residualStandardDeviation * Math.Sqrt((1d / n) + (meanX * meanX / sumOfSquaresX));
        var tSlope = slope / standardErrorSlope;
        var tIntercept = intercept / standardErrorIntercept;
        var pValueSlope = TwoSidedPValue(tSlope, degreesOfFreedom);
        var pValueIntercept = TwoSidedPValue(tIntercept, degreesOfFreedom);

        var conclusion = isPerfectFit
            ? RejectPerfectFitConclusion
            : pValueSlope <= alpha ? RejectConclusion : NoRejectConclusion;

        var coefficients = BuildCoefficientRows(
            intercept,
            slope,
            standardErrorIntercept,
            standardErrorSlope,
            tIntercept,
            tSlope,
            pValueIntercept,
            pValueSlope,
            criticalValue,
            isPerfectFit);

        var sourceRows = BuildSourceRows(
            sumOfSquaresRegression,
            sumOfSquaresError,
            sumOfSquaresTotal,
            meanSquareError,
            degreesOfFreedom,
            n - 1,
            isPerfectFit);

        var prediction = BuildPrediction(hasXToPredict, xToPredict, intercept, slope, meanX, n, sumOfSquaresX, residualStandardDeviation, criticalValue, xs.Min(), xs.Max(), isPerfectFit);

        var equation = BuildEquation(intercept, slope);

        return new SimpleRegressionResultViewModel
        {
            Alpha = alpha,
            ConfidenceText = BuildConfidenceText(alpha),
            PairCount = n,
            DegreesOfFreedom = degreesOfFreedom,
            MeanX = meanX,
            MeanY = meanY,
            MinX = xs.Min(),
            MaxX = xs.Max(),
            SumOfSquaresX = sumOfSquaresX,
            SumOfCrossProducts = sumOfCrossProducts,
            SumOfSquaresTotal = sumOfSquaresTotal,
            Intercept = intercept,
            Slope = slope,
            SumOfSquaresRegression = sumOfSquaresRegression,
            SumOfSquaresError = sumOfSquaresError,
            MeanSquareError = meanSquareError,
            Correlation = correlation,
            CoefficientOfDetermination = coefficientOfDetermination,
            ResidualStandardDeviation = residualStandardDeviation,
            StandardErrorIntercept = isPerfectFit ? null : standardErrorIntercept,
            StandardErrorSlope = isPerfectFit ? null : standardErrorSlope,
            TStatisticIntercept = isPerfectFit ? null : tIntercept,
            TStatisticSlope = isPerfectFit ? null : tSlope,
            PValueIntercept = isPerfectFit ? null : pValueIntercept,
            PValueSlope = isPerfectFit ? null : pValueSlope,
            CriticalValue = isPerfectFit ? null : criticalValue,
            IsPerfectFit = isPerfectFit,
            PerfectFitNote = isPerfectFit ? PerfectFitNote : string.Empty,
            Conclusion = conclusion,
            Equation = equation,
            Coefficients = coefficients,
            SourceRows = sourceRows,
            Prediction = prediction,
            ScatterSvg = BuildScatterSvg(pairs, slope, intercept, coefficientOfDetermination, equation),
            ResidualsSvg = BuildResidualsSvg(xs, ys, slope, intercept)
        };
    }

    private static List<SimpleRegressionCoefficientViewModel> BuildCoefficientRows(
        double intercept,
        double slope,
        double standardErrorIntercept,
        double standardErrorSlope,
        double tIntercept,
        double tSlope,
        double pValueIntercept,
        double pValueSlope,
        double criticalValue,
        bool isPerfectFit)
    {
        if (isPerfectFit)
        {
            return
            [
                new SimpleRegressionCoefficientViewModel
                {
                    Name = "Intercepto (b0)",
                    Estimate = intercept,
                    LowerBound = intercept,
                    UpperBound = intercept,
                    EstimateText = FormatValue(intercept),
                    StandardErrorText = NotApplicableText,
                    TStatisticText = NotApplicableText,
                    PValueText = NotApplicableText,
                    IntervalText = BuildIntervalText(intercept, intercept)
                },
                new SimpleRegressionCoefficientViewModel
                {
                    Name = "Pendiente (b1)",
                    Estimate = slope,
                    LowerBound = slope,
                    UpperBound = slope,
                    EstimateText = FormatValue(slope),
                    StandardErrorText = NotApplicableText,
                    TStatisticText = NotApplicableText,
                    PValueText = NotApplicableText,
                    IntervalText = BuildIntervalText(slope, slope)
                }
            ];
        }

        return
        [
            new SimpleRegressionCoefficientViewModel
            {
                Name = "Intercepto (b0)",
                Estimate = intercept,
                StandardError = standardErrorIntercept,
                TStatistic = tIntercept,
                PValue = pValueIntercept,
                LowerBound = intercept - (criticalValue * standardErrorIntercept),
                UpperBound = intercept + (criticalValue * standardErrorIntercept),
                EstimateText = FormatValue(intercept),
                StandardErrorText = FormatValue(standardErrorIntercept),
                TStatisticText = FormatValue(tIntercept),
                PValueText = FormatPValue(pValueIntercept),
                IntervalText = BuildIntervalText(intercept - (criticalValue * standardErrorIntercept), intercept + (criticalValue * standardErrorIntercept))
            },
            new SimpleRegressionCoefficientViewModel
            {
                Name = "Pendiente (b1)",
                Estimate = slope,
                StandardError = standardErrorSlope,
                TStatistic = tSlope,
                PValue = pValueSlope,
                LowerBound = slope - (criticalValue * standardErrorSlope),
                UpperBound = slope + (criticalValue * standardErrorSlope),
                EstimateText = FormatValue(slope),
                StandardErrorText = FormatValue(standardErrorSlope),
                TStatisticText = FormatValue(tSlope),
                PValueText = FormatPValue(pValueSlope),
                IntervalText = BuildIntervalText(slope - (criticalValue * standardErrorSlope), slope + (criticalValue * standardErrorSlope))
            }
        ];
    }

    private static List<SimpleRegressionSourceRowViewModel> BuildSourceRows(
        double sumOfSquaresRegression,
        double sumOfSquaresError,
        double sumOfSquaresTotal,
        double meanSquareError,
        int degreesOfFreedomError,
        int degreesOfFreedomTotal,
        bool isPerfectFit)
    {
        return
        [
            new SimpleRegressionSourceRowViewModel
            {
                Source = "Regresion",
                SumOfSquares = FormatValue(sumOfSquaresRegression),
                DegreesOfFreedom = "1",
                MeanSquare = FormatValue(sumOfSquaresRegression)
            },
            new SimpleRegressionSourceRowViewModel
            {
                Source = "Error",
                SumOfSquares = FormatValue(sumOfSquaresError),
                DegreesOfFreedom = degreesOfFreedomError.ToString(CultureInfo.InvariantCulture),
                MeanSquare = FormatValue(meanSquareError)
            },
            new SimpleRegressionSourceRowViewModel
            {
                Source = "Total",
                SumOfSquares = FormatValue(sumOfSquaresTotal),
                DegreesOfFreedom = degreesOfFreedomTotal.ToString(CultureInfo.InvariantCulture),
                MeanSquare = NotApplicableText
            }
        ];
    }

    private static SimpleRegressionPredictionViewModel? BuildPrediction(
        bool hasXToPredict,
        double xToPredict,
        double intercept,
        double slope,
        double meanX,
        int n,
        double sumOfSquaresX,
        double residualStandardDeviation,
        double criticalValue,
        double minX,
        double maxX,
        bool isPerfectFit)
    {
        if (!hasXToPredict)
        {
            return null;
        }

        var fittedValue = intercept + (slope * xToPredict);
        var squaredDeviation = (xToPredict - meanX) * (xToPredict - meanX);
        var standardErrorMean = residualStandardDeviation * Math.Sqrt((1d / n) + (squaredDeviation / sumOfSquaresX));
        var standardErrorObservation = residualStandardDeviation * Math.Sqrt(1d + (1d / n) + (squaredDeviation / sumOfSquaresX));

        // Con el ajuste perfecto s = 0: ambos intervalos colapsan al valor
        // exacto (decision: en ese caso no se emite la advertencia de
        // extrapolacion porque la recta es exacta).
        var meanHalfWidth = isPerfectFit ? 0d : criticalValue * standardErrorMean;
        var observationHalfWidth = isPerfectFit ? 0d : criticalValue * standardErrorObservation;
        var isExtrapolation = !isPerfectFit && (xToPredict < minX || xToPredict > maxX);

        return new SimpleRegressionPredictionViewModel
        {
            XToPredict = xToPredict,
            FittedValue = fittedValue,
            StandardErrorMean = isPerfectFit ? 0d : standardErrorMean,
            StandardErrorObservation = isPerfectFit ? 0d : standardErrorObservation,
            MeanHalfWidth = meanHalfWidth,
            ObservationHalfWidth = observationHalfWidth,
            MeanLower = fittedValue - meanHalfWidth,
            MeanUpper = fittedValue + meanHalfWidth,
            ObservationLower = fittedValue - observationHalfWidth,
            ObservationUpper = fittedValue + observationHalfWidth,
            IsExtrapolation = isExtrapolation,
            ExtrapolationNote = isExtrapolation
                ? string.Format(CultureInfo.InvariantCulture, ExtrapolationNoteTemplate, minX, maxX)
                : string.Empty,
            XToPredictText = FormatValue(xToPredict),
            FittedValueText = FormatValue(fittedValue),
            MeanIntervalText = BuildIntervalText(fittedValue - meanHalfWidth, fittedValue + meanHalfWidth),
            ObservationIntervalText = BuildIntervalText(fittedValue - observationHalfWidth, fittedValue + observationHalfWidth),
            MeanHalfWidthText = $"± {FormatValue(meanHalfWidth)}",
            ObservationHalfWidthText = $"± {FormatValue(observationHalfWidth)}"
        };
    }

    // Dispersion de los pares con la recta de minimos cuadrados evaluada en
    // los extremos del rango de datos. Dominio x = [min(x), max(x)] con
    // margen del 8%; dominio y = [min, max] de los puntos y de los extremos
    // de la recta, con el mismo margen.
    private static string BuildScatterSvg(
        IReadOnlyList<IReadOnlyList<double>> pairs,
        double slope,
        double intercept,
        double rSquared,
        string equation)
    {
        const int left = 64;
        const int right = 24;
        const int top = 24;
        const int bottom = 48;

        var plotWidth = ChartWidth - left - right;
        var plotHeight = ChartHeight - top - bottom;

        var xDataMin = pairs.Min(pair => pair[0]);
        var xDataMax = pairs.Max(pair => pair[0]);
        var xPad = (xDataMax - xDataMin) * 0.08d;
        var xMin = xDataMin - xPad;
        var xMax = xDataMax + xPad;

        var lineStartY = intercept + (slope * xDataMin);
        var lineEndY = intercept + (slope * xDataMax);
        var yDataMin = pairs.Min(pair => pair[1]);
        var yDataMax = pairs.Max(pair => pair[1]);
        var yRawMin = Math.Min(yDataMin, Math.Min(lineStartY, lineEndY));
        var yRawMax = Math.Max(yDataMax, Math.Max(lineStartY, lineEndY));
        var ySpan = yRawMax - yRawMin;

        if (ySpan <= 0d)
        {
            ySpan = 1d; // guardia: la validacion garantiza variacion en y.
        }

        var yPad = ySpan * 0.08d;
        var yMin = yRawMin - yPad;
        var yMax = yRawMax + yPad;

        double ScaleX(double value) => left + ((value - xMin) / (xMax - xMin) * plotWidth);
        double ScaleY(double value) => top + (plotHeight - ((value - yMin) / (yMax - yMin) * plotHeight));
        var baselineY = top + plotHeight;

        var gridlines = new StringBuilder();
        var pointElements = new StringBuilder();

        // Tres niveles horizontales estilo medias de ANOVA: minimo, medio y maximo del dominio.
        foreach (var tickValue in new[] { yRawMin, (yRawMin + yRawMax) / 2d, yRawMax })
        {
            var tickY = ScaleY(tickValue);
            gridlines.AppendLine($"  <line x1=\"{left}\" y1=\"{tickY.ToString("0.##", CultureInfo.InvariantCulture)}\" x2=\"{left + plotWidth}\" y2=\"{tickY.ToString("0.##", CultureInfo.InvariantCulture)}\" stroke=\"#e5e7eb\" stroke-width=\"1\" />");
            gridlines.AppendLine($"  <text x=\"{left - 6}\" y=\"{(tickY + 4).ToString("0.##", CultureInfo.InvariantCulture)}\" text-anchor=\"end\" font-family=\"Arial, Helvetica, sans-serif\" font-size=\"11\" fill=\"#4b5563\">{FormatValue(tickValue)}</text>");
        }

        foreach (var pair in pairs)
        {
            var cx = ScaleX(pair[0]).ToString("0.##", CultureInfo.InvariantCulture);
            var cy = ScaleY(pair[1]).ToString("0.##", CultureInfo.InvariantCulture);
            pointElements.AppendLine($"  <circle cx=\"{cx}\" cy=\"{cy}\" r=\"4\" fill=\"#0f766e\" />");
        }

        return $"""
<svg xmlns="http://www.w3.org/2000/svg" width="{ChartWidth}" height="{ChartHeight}" viewBox="0 0 {ChartWidth} {ChartHeight}" role="img" aria-label="Dispersion y recta de regresion">
  <rect width="100%" height="100%" fill="#f8fafc" rx="18" />
  <rect x="{left}" y="{top}" width="{plotWidth}" height="{plotHeight}" fill="#fff" stroke="#d1d5db" />
  {gridlines}
  <line x1="{ScaleX(xDataMin).ToString("0.##", CultureInfo.InvariantCulture)}" y1="{ScaleY(lineStartY).ToString("0.##", CultureInfo.InvariantCulture)}" x2="{ScaleX(xDataMax).ToString("0.##", CultureInfo.InvariantCulture)}" y2="{ScaleY(lineEndY).ToString("0.##", CultureInfo.InvariantCulture)}" stroke="#0f172a" stroke-width="3" />
  {pointElements}
  <line x1="{left}" y1="{baselineY}" x2="{left + plotWidth}" y2="{baselineY}" stroke="#111827" stroke-width="1.4" />
  <text x="{left + 10}" y="{top + 22}" font-family="Arial, Helvetica, sans-serif" font-size="13" fill="#0f172a">{equation}</text>
  <text x="{left + 10}" y="{top + 40}" font-family="Arial, Helvetica, sans-serif" font-size="13" fill="#374151">R2 = {rSquared.ToString("0.####", CultureInfo.InvariantCulture)}</text>
  <text x="{left + (plotWidth / 2)}" y="{ChartHeight - 10}" text-anchor="middle" font-family="Arial, Helvetica, sans-serif" font-size="14" fill="#374151">Variable x</text>
  <text x="18" y="{top + (plotHeight / 2)}" text-anchor="middle" font-family="Arial, Helvetica, sans-serif" font-size="14" fill="#374151" transform="rotate(-90 18 {top + (plotHeight / 2)})">Variable y</text>
  {BuildXTickLabels(xMin, xMax, left, plotWidth, baselineY, value => ScaleX(value))}
</svg>
""";
    }

    // Residuos frente a valores ajustados: puntos en (y-ajustado, e) con la
    // linea horizontal en 0 (dasharray). El eje y es simetrico alrededor de
    // cero con margen sobre max|e|; si todos los residuos son 0 (ajuste
    // perfecto) el eje cubre [-1, 1] para que la grafica no colapse.
    private static string BuildResidualsSvg(
        IReadOnlyList<double> xs,
        IReadOnlyList<double> ys,
        double slope,
        double intercept)
    {
        const int left = 64;
        const int right = 24;
        const int top = 24;
        const int bottom = 48;

        var plotWidth = ChartWidth - left - right;
        var plotHeight = ChartHeight - top - bottom;

        var fittedValues = xs.Select(value => intercept + (slope * value)).ToArray();
        var residuals = xs.Select((_, index) => ys[index] - (intercept + (slope * xs[index]))).ToArray();

        var fittedMin = fittedValues.Min();
        var fittedMax = fittedValues.Max();
        var xPad = (fittedMax - fittedMin) * 0.08d;
        var xMin = fittedMin - xPad;
        var xMax = fittedMax + xPad;

        var maxAbsResidual = residuals.Max(residual => Math.Abs(residual));
        var rawHalf = maxAbsResidual > 0d ? maxAbsResidual * 1.08d : 1d;
        var yMin = -rawHalf;
        var yMax = rawHalf;

        double ScaleX(double value) => left + ((value - xMin) / (xMax - xMin) * plotWidth);
        double ScaleY(double value) => top + (plotHeight - ((value - yMin) / (yMax - yMin) * plotHeight));
        var baselineY = top + plotHeight;

        var gridlines = new StringBuilder();
        var pointElements = new StringBuilder();

        foreach (var tickValue in new[] { -maxAbsResidual, 0d, maxAbsResidual })
        {
            var tickY = ScaleY(tickValue);
            gridlines.AppendLine($"  <line x1=\"{left}\" y1=\"{tickY.ToString("0.##", CultureInfo.InvariantCulture)}\" x2=\"{left + plotWidth}\" y2=\"{tickY.ToString("0.##", CultureInfo.InvariantCulture)}\" stroke=\"#e5e7eb\" stroke-width=\"1\" />");
            gridlines.AppendLine($"  <text x=\"{left - 6}\" y=\"{(tickY + 4).ToString("0.##", CultureInfo.InvariantCulture)}\" text-anchor=\"end\" font-family=\"Arial, Helvetica, sans-serif\" font-size=\"11\" fill=\"#4b5563\">{FormatValue(tickValue)}</text>");
        }

        for (var index = 0; index < xs.Count; index++)
        {
            var cx = ScaleX(fittedValues[index]).ToString("0.##", CultureInfo.InvariantCulture);
            var cy = ScaleY(residuals[index]).ToString("0.##", CultureInfo.InvariantCulture);
            pointElements.AppendLine($"  <circle cx=\"{cx}\" cy=\"{cy}\" r=\"4\" fill=\"#0f766e\" />");
        }

        var zeroY = ScaleY(0d).ToString("0.##", CultureInfo.InvariantCulture);

        return $"""
<svg xmlns="http://www.w3.org/2000/svg" width="{ChartWidth}" height="{ChartHeight}" viewBox="0 0 {ChartWidth} {ChartHeight}" role="img" aria-label="Residuos frente a valores ajustados">
  <rect width="100%" height="100%" fill="#f8fafc" rx="18" />
  <rect x="{left}" y="{top}" width="{plotWidth}" height="{plotHeight}" fill="#fff" stroke="#d1d5db" />
  {gridlines}
  <line x1="{left}" y1="{zeroY}" x2="{left + plotWidth}" y2="{zeroY}" stroke="#1d4ed8" stroke-width="1.5" stroke-dasharray="4 4" />
  {pointElements}
  <line x1="{left}" y1="{baselineY}" x2="{left + plotWidth}" y2="{baselineY}" stroke="#111827" stroke-width="1.4" />
  <text x="{left + 10}" y="{top + 22}" font-family="Arial, Helvetica, sans-serif" font-size="13" fill="#374151">Residuos frente a valores ajustados</text>
  <text x="{left + (plotWidth / 2)}" y="{ChartHeight - 10}" text-anchor="middle" font-family="Arial, Helvetica, sans-serif" font-size="14" fill="#374151">Valores ajustados</text>
  <text x="18" y="{top + (plotHeight / 2)}" text-anchor="middle" font-family="Arial, Helvetica, sans-serif" font-size="14" fill="#374151" transform="rotate(-90 18 {top + (plotHeight / 2)})">Residuos</text>
  {BuildXTickLabels(xMin, xMax, left, plotWidth, baselineY, value => ScaleX(value))}
</svg>
""";
    }

    // Marcas numerales del eje x: 5 valores equiespaciados del dominio,
    // estilo BuildXAxisLabels de ANOVA (texto bajo la linea base, #4b5563).
    private static string BuildXTickLabels(double xMin, double xMax, int left, int plotWidth, int baselineY, Func<double, double> scaleX)
    {
        var builder = new StringBuilder();
        const int segments = 4;

        for (var index = 0; index <= segments; index++)
        {
            var value = xMin + ((xMax - xMin) * index / segments);
            var tickX = scaleX(value).ToString("0.##", CultureInfo.InvariantCulture);
            builder.AppendLine($"  <text x=\"{tickX}\" y=\"{(baselineY + 20).ToString(CultureInfo.InvariantCulture)}\" text-anchor=\"middle\" font-family=\"Arial, Helvetica, sans-serif\" font-size=\"12\" fill=\"#4b5563\">{FormatValue(value)}</text>");
        }

        return builder.ToString();
    }

    // p-value bilateral con la t de Student compartida: 2 * min(F(t), 1 - F(t)).
    private static double TwoSidedPValue(double tStatistic, int degreesOfFreedom)
    {
        var cumulative = StudentTCdf(tStatistic, degreesOfFreedom);
        return 2d * Math.Min(cumulative, 1d - cumulative);
    }

    // Parseo de alpha con politica anti-cultura (invariant-first con fallback
    // a la cultura actual); requiere un valor estrictamente entre 0 y 1.
    private static bool TryParseAlpha(string? raw, out double value)
    {
        value = 0d;
        var token = raw?.Trim() ?? string.Empty;

        if (token.Length == 0)
        {
            return false;
        }

        if (!double.TryParse(token, NumberStyles.Float | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var invariantValue)
            && !double.TryParse(token, NumberStyles.Float | NumberStyles.AllowLeadingSign, CultureInfo.CurrentCulture, out invariantValue))
        {
            return false;
        }

        if (!double.IsFinite(invariantValue) || invariantValue <= 0d || invariantValue >= 1d)
        {
            return false;
        }

        value = invariantValue;
        return true;
    }

    // Parseo de x0 con politica anti-cultura; exige un valor finito.
    private static bool TryParseFinite(string raw, out double value)
    {
        if (double.TryParse(raw, NumberStyles.Float | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var invariantValue)
            || double.TryParse(raw, NumberStyles.Float | NumberStyles.AllowLeadingSign, CultureInfo.CurrentCulture, out invariantValue))
        {
            if (double.IsFinite(invariantValue))
            {
                value = invariantValue;
                return true;
            }
        }

        value = 0d;
        return false;
    }

    // Nivel de confianza porcentual derivado de alpha (0.05 -> "95").
    private static string BuildConfidenceText(double alpha)
    {
        return (100d * (1d - alpha)).ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string BuildEquation(double intercept, double slope)
    {
        return slope < 0d
            ? $"y-hat = {FormatValue(intercept)} - {FormatValue(Math.Abs(slope))} x"
            : $"y-hat = {FormatValue(intercept)} + {FormatValue(slope)} x";
    }

    private static string BuildIntervalText(double lower, double upper)
    {
        return $"[{FormatValue(lower)}, {FormatValue(upper)}]";
    }

    private const string NotApplicableText = "—";

    private static string FormatValue(double value)
    {
        return value.ToString("0.####", CultureInfo.InvariantCulture);
    }

    // p < 1e-4 en notacion cientifica; nunca desplegar "0.000000" para un
    // p-value pequeno (mismo criterio que ANOVA).
    private static string FormatPValue(double pValue)
    {
        return pValue < 1e-4
            ? pValue.ToString("0.####E0", CultureInfo.InvariantCulture)
            : pValue.ToString("0.####", CultureInfo.InvariantCulture);
    }

    // Delegacion: la implementacion vive en StatMath (material compartido).
    private static double StudentTCdf(double t, int degreesOfFreedom) => StatMath.StudentTCdf(t, degreesOfFreedom);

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
