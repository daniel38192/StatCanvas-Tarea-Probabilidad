using System.Globalization;
using System.Text;
using ProyectoDeProbabilidadYEstadistica.Models;
using ProyectoDeProbabilidadYEstadistica.Services.Shared;

namespace ProyectoDeProbabilidadYEstadistica.Services.Anova;

// ANOVA de un solo factor: k grupos (2 a 8, desbalanceado permitido) con una
// linea de datos por grupo parseada por el SampleTextParser compartido.
// Alpha se enlaza como string (politica anti-cultura) y se parsea aqui:
// invariant-first con fallback a la cultura actual. Los errores se keyean con
// los nombres de propiedad del InputViewModel.
public class AnovaService : IAnovaService
{
    private const string RejectConclusion = "Se rechaza H0: hay diferencias entre las medias de los grupos.";
    private const string NoRejectConclusion = "No se rechaza H0: no hay evidencia de diferencias entre las medias.";
    private const string DegenerateNote = "No hay variabilidad dentro de los grupos: el valor F es infinito y se rechaza H0 sin necesidad de p-value.";
    private const int ChartWidth = 900;
    private const int ChartHeight = 420;
    private const int SampleCount = 281;

    public CalculationResult<IReadOnlyList<IReadOnlyList<double>>> TryParseGroups(string rawGroups)
    {
        return SampleTextParser.TryParseGroups(rawGroups, nameof(AnovaInputViewModel.RawGroups), minPerGroup: 2, maxGroups: 8);
    }

    public CalculationResult<AnovaResultViewModel> TryCalculate(AnovaCalculationRequest request)
    {
        var errors = new Dictionary<string, List<string>>();
        var groups = request.Groups?.ToArray() ?? [];

        if (groups.Length < 2)
        {
            AddError(errors, "RawGroups", "Ingresa al menos 2 grupos de datos.");
        }

        if (!TryParseAlpha(request.Alpha, out var alpha))
        {
            AddError(errors, nameof(request.Alpha), "Ingresa un alpha valido entre 0 y 1.");
        }

        if (errors.Count > 0)
        {
            return CalculationResult<AnovaResultViewModel>.Failure(errors);
        }

        return BuildResult(groups, alpha);
    }

    private static CalculationResult<AnovaResultViewModel> BuildResult(IReadOnlyList<IReadOnlyList<double>> groups, double alpha)
    {
        var groupCount = groups.Count;
        var stats = new List<(int Index, int Size, double Mean, double SumOfSquares)>(groupCount);
        var totalObservations = 0;
        var grandSum = 0d;

        for (var index = 0; index < groupCount; index++)
        {
            var group = groups[index];
            var size = group.Count;
            var sum = group.Sum();
            var mean = sum / size;
            var sumOfSquares = group.Sum(value => Math.Pow(value - mean, 2d));
            stats.Add((index + 1, size, mean, sumOfSquares));
            totalObservations += size;
            grandSum += sum;
        }

        var grandMean = grandSum / totalObservations;
        var sumOfSquaresBetween = stats.Sum(stat => stat.Size * Math.Pow(stat.Mean - grandMean, 2d));
        var sumOfSquaresWithin = stats.Sum(stat => stat.SumOfSquares);
        var sumOfSquaresTotal = sumOfSquaresBetween + sumOfSquaresWithin;

        // Todos los valores identicos: no hay variabilidad que descomponer.
        if (NearlyZero(sumOfSquaresBetween, sumOfSquaresTotal) && NearlyZero(sumOfSquaresWithin, sumOfSquaresTotal))
        {
            var identicalDataErrors = new Dictionary<string, List<string>>();
            AddError(identicalDataErrors, "RawGroups", "Todas las observaciones son iguales; no hay variabilidad para ANOVA.");
            return CalculationResult<AnovaResultViewModel>.Failure(identicalDataErrors);
        }

        var degreesOfFreedomBetween = groupCount - 1;
        var degreesOfFreedomWithin = totalObservations - groupCount;
        var meanSquareBetween = sumOfSquaresBetween / degreesOfFreedomBetween;
        var meanSquareWithin = sumOfSquaresWithin / degreesOfFreedomWithin;
        var criticalValue = InverseFCdf(1d - alpha, degreesOfFreedomBetween, degreesOfFreedomWithin);
        var groupSummaries = stats
            .Select(stat => new AnovaGroupSummaryViewModel
            {
                Number = stat.Index,
                Size = stat.Size,
                Mean = stat.Mean,
                StandardDeviation = Math.Sqrt(stat.SumOfSquares / Math.Max(1, stat.Size - 1))
            })
            .ToArray();

        // Variacion nula dentro de los grupos con entre-grupos > 0: F infinita,
        // rechazo directo sin p-value (rama docente, nunca NaN en pantalla).
        if (NearlyZero(sumOfSquaresWithin, sumOfSquaresTotal))
        {
            return CalculationResult<AnovaResultViewModel>.Success(new AnovaResultViewModel
            {
                Alpha = alpha,
                GroupCount = groupCount,
                TotalObservations = totalObservations,
                GrandMean = grandMean,
                Groups = groupSummaries,
                TableRows = BuildTableRows(sumOfSquaresBetween, sumOfSquaresWithin, sumOfSquaresTotal, degreesOfFreedomBetween, degreesOfFreedomWithin, meanSquareBetween, meanSquareWithin, "∞", "—"),
                SumOfSquaresBetween = sumOfSquaresBetween,
                SumOfSquaresWithin = sumOfSquaresWithin,
                SumOfSquaresTotal = sumOfSquaresTotal,
                DegreesOfFreedomBetween = degreesOfFreedomBetween,
                DegreesOfFreedomWithin = degreesOfFreedomWithin,
                MeanSquareBetween = meanSquareBetween,
                MeanSquareWithin = meanSquareWithin,
                FStatistic = double.PositiveInfinity,
                PValue = null,
                CriticalValue = criticalValue,
                IsDegenerate = true,
                DegenerateNote = DegenerateNote,
                FStatisticText = "∞",
                PValueText = "—",
                Conclusion = RejectConclusion,
                CurveSvg = BuildCurveSvg(degreesOfFreedomBetween, degreesOfFreedomWithin, null, criticalValue, alpha),
                MeansSvg = BuildMeansSvg(groupSummaries, grandMean)
            });
        }

        var fStatistic = meanSquareBetween / meanSquareWithin;
        var pValue = FUpperTail(fStatistic, degreesOfFreedomBetween, degreesOfFreedomWithin);
        var fText = fStatistic.ToString("0.###", CultureInfo.InvariantCulture);

        return CalculationResult<AnovaResultViewModel>.Success(new AnovaResultViewModel
        {
            Alpha = alpha,
            GroupCount = groupCount,
            TotalObservations = totalObservations,
            GrandMean = grandMean,
            Groups = groupSummaries,
            TableRows = BuildTableRows(sumOfSquaresBetween, sumOfSquaresWithin, sumOfSquaresTotal, degreesOfFreedomBetween, degreesOfFreedomWithin, meanSquareBetween, meanSquareWithin, fText, FormatPValue(pValue)),
            SumOfSquaresBetween = sumOfSquaresBetween,
            SumOfSquaresWithin = sumOfSquaresWithin,
            SumOfSquaresTotal = sumOfSquaresTotal,
            DegreesOfFreedomBetween = degreesOfFreedomBetween,
            DegreesOfFreedomWithin = degreesOfFreedomWithin,
            MeanSquareBetween = meanSquareBetween,
            MeanSquareWithin = meanSquareWithin,
            FStatistic = fStatistic,
            PValue = pValue,
            CriticalValue = criticalValue,
            IsDegenerate = false,
            DegenerateNote = string.Empty,
            FStatisticText = fText,
            PValueText = FormatPValue(pValue),
            Conclusion = pValue <= alpha ? RejectConclusion : NoRejectConclusion,
            CurveSvg = BuildCurveSvg(degreesOfFreedomBetween, degreesOfFreedomWithin, fStatistic, criticalValue, alpha),
            MeansSvg = BuildMeansSvg(groupSummaries, grandMean)
        });
    }

    private static List<AnovaTableRowViewModel> BuildTableRows(
        double sumOfSquaresBetween,
        double sumOfSquaresWithin,
        double sumOfSquaresTotal,
        int degreesOfFreedomBetween,
        int degreesOfFreedomWithin,
        double meanSquareBetween,
        double meanSquareWithin,
        string fText,
        string pText)
    {
        return
        [
            new AnovaTableRowViewModel
            {
                Source = "Entre grupos",
                SumOfSquares = FormatValue(sumOfSquaresBetween),
                DegreesOfFreedom = degreesOfFreedomBetween.ToString(CultureInfo.InvariantCulture),
                MeanSquare = FormatValue(meanSquareBetween),
                FStatistic = fText,
                PValue = pText
            },
            new AnovaTableRowViewModel
            {
                Source = "Dentro de grupos",
                SumOfSquares = FormatValue(sumOfSquaresWithin),
                DegreesOfFreedom = degreesOfFreedomWithin.ToString(CultureInfo.InvariantCulture),
                MeanSquare = FormatValue(meanSquareWithin),
                FStatistic = "—",
                PValue = "—"
            },
            new AnovaTableRowViewModel
            {
                Source = "Total",
                SumOfSquares = FormatValue(sumOfSquaresTotal),
                DegreesOfFreedom = (degreesOfFreedomBetween + degreesOfFreedomWithin).ToString(CultureInfo.InvariantCulture),
                MeanSquare = "—",
                FStatistic = "—",
                PValue = "—"
            }
        ];
    }

    // Curva de la densidad F en [0, xMax] con la region de rechazo sombreada
    // desde el valor critico hacia la derecha, linea vertical en F y las notas
    // de df y alpha. Dominio eje x de [0, max(F*1.3, Fcrit*1.6, 4)] no simetrico
    // (F >= 0), con techo defensivo para F gigantes.
    private static string BuildCurveSvg(int degreesOfFreedomBetween, int degreesOfFreedomWithin, double? fStatistic, double criticalValue, double alpha)
    {
        const int left = 64;
        const int right = 24;
        const int top = 24;
        const int bottom = 48;

        var plotWidth = ChartWidth - left - right;
        var plotHeight = ChartHeight - top - bottom;
        var domainF = fStatistic is { } f && double.IsFinite(f) ? f : 0d;
        var rawDomain = Math.Max(Math.Max(domainF * 1.3d, criticalValue * 1.6d), 4d);
        var xMax = Math.Clamp(rawDomain, 4d, 200d);

        var points = BuildCurvePoints(degreesOfFreedomBetween, degreesOfFreedomWithin, xMax);
        var yMax = points.Max(point => point.Y);

        double ScaleX(double x) => left + ((Math.Clamp(x, 0d, xMax) / xMax) * plotWidth);
        double ScaleY(double y) => top + (plotHeight - ((y / yMax) * plotHeight));

        var baselineY = top + plotHeight;
        var curvePoints = string.Join(" ",
            points.Select(point => $"{ScaleX(point.X).ToString("0.##", CultureInfo.InvariantCulture)},{ScaleY(point.Y).ToString("0.##", CultureInfo.InvariantCulture)}"));

        var rejectionPoints = new List<string>
        {
            $"{ScaleX(criticalValue).ToString("0.##", CultureInfo.InvariantCulture)},{baselineY.ToString(CultureInfo.InvariantCulture)}"
        };

        rejectionPoints.AddRange(points
            .Where(point => point.X >= criticalValue)
            .Select(point => $"{ScaleX(point.X).ToString("0.##", CultureInfo.InvariantCulture)},{ScaleY(point.Y).ToString("0.##", CultureInfo.InvariantCulture)}"));

        rejectionPoints.Add($"{(left + plotWidth).ToString(CultureInfo.InvariantCulture)},{baselineY.ToString(CultureInfo.InvariantCulture)}");

        var shadedRegion = $"<polygon points=\"{string.Join(" ", rejectionPoints)}\" fill=\"#0f766e\" fill-opacity=\"0.32\" />";

        var fLineText = string.Empty;
        var fLabelText = string.Empty;

        if (fStatistic is { } fFinite && double.IsFinite(fFinite))
        {
            var fLineX = ScaleX(fFinite).ToString("0.##", CultureInfo.InvariantCulture);
            fLineText = $"<line x1=\"{fLineX}\" y1=\"{top}\" x2=\"{fLineX}\" y2=\"{baselineY}\" stroke=\"#b91c1c\" stroke-width=\"2\" stroke-dasharray=\"6 4\" />";
            fLabelText = $"<text x=\"{fLineX}\" y=\"{top + 18}\" text-anchor=\"middle\" font-family=\"Arial, Helvetica, sans-serif\" font-size=\"13\" fill=\"#991b1b\">F = {fFinite.ToString("0.###", CultureInfo.InvariantCulture)}</text>";
        }

        return $"""
<svg xmlns="http://www.w3.org/2000/svg" width="{ChartWidth}" height="{ChartHeight}" viewBox="0 0 {ChartWidth} {ChartHeight}" role="img" aria-label="Distribucion F con region de rechazo">
  <rect width="100%" height="100%" fill="#f8fafc" rx="18" />
  <rect x="{left}" y="{top}" width="{plotWidth}" height="{plotHeight}" fill="#fff" stroke="#d1d5db" />
  {shadedRegion}
  <polyline fill="none" stroke="#0f172a" stroke-width="3" points="{curvePoints}" />
  <line x1="{left}" y1="{baselineY}" x2="{left + plotWidth}" y2="{baselineY}" stroke="#111827" stroke-width="1.4" />
  {fLineText}
  <line x1="{ScaleX(criticalValue).ToString("0.##", CultureInfo.InvariantCulture)}" y1="{top}" x2="{ScaleX(criticalValue).ToString("0.##", CultureInfo.InvariantCulture)}" y2="{baselineY}" stroke="#1d4ed8" stroke-width="2" stroke-dasharray="4 4" />
  {fLabelText}
  <text x="{ChartWidth - 210}" y="{top + 22}" font-family="Arial, Helvetica, sans-serif" font-size="13" fill="#374151">df1 = {degreesOfFreedomBetween}, df2 = {degreesOfFreedomWithin}</text>
  <text x="{ChartWidth - 210}" y="{top + 40}" font-family="Arial, Helvetica, sans-serif" font-size="13" fill="#374151">alpha = {alpha.ToString("0.##", CultureInfo.InvariantCulture)}</text>
  <text x="{left + (plotWidth / 2)}" y="{ChartHeight - 10}" text-anchor="middle" font-family="Arial, Helvetica, sans-serif" font-size="14" fill="#374151">Valores F</text>
  <text x="18" y="{top + (plotHeight / 2)}" text-anchor="middle" font-family="Arial, Helvetica, sans-serif" font-size="14" fill="#374151" transform="rotate(-90 18 {top + (plotHeight / 2)})">Densidad</text>
  {BuildXAxisLabels(plotWidth, left, baselineY, xMax)}
</svg>
""";
    }

    private static List<(double X, double Y)> BuildCurvePoints(int degreesOfFreedomBetween, int degreesOfFreedomWithin, double xMax)
    {
        var step = xMax / (SampleCount - 1);
        var points = new List<(double X, double Y)>(SampleCount);

        for (var index = 0; index < SampleCount; index++)
        {
            var x = step * index;
            points.Add((x, FPdf(x, degreesOfFreedomBetween, degreesOfFreedomWithin)));
        }

        return points;
    }

    private static string BuildXAxisLabels(int plotWidth, int left, int baselineY, double xMax)
    {
        var builder = new StringBuilder();
        var step = xMax > 30d ? 5 : 1;
        var end = (int)Math.Floor(xMax);

        for (var value = 0; value <= end; value += step)
        {
            var x = left + ((value / xMax) * plotWidth);
            builder.AppendLine(
                $"<text x=\"{x.ToString("0.##", CultureInfo.InvariantCulture)}\" y=\"{(baselineY + 20).ToString(CultureInfo.InvariantCulture)}\" text-anchor=\"middle\" font-family=\"Arial, Helvetica, sans-serif\" font-size=\"12\" fill=\"#4b5563\">{value}</text>");
        }

        return builder.ToString();
    }

    // Medias por grupo: punto + etiqueta en una escala y dinamica del min/max
    // de las medias (con el margen del 10%), linea de media global y nombre de
    // grupo en el eje x.
    private static string BuildMeansSvg(IReadOnlyList<AnovaGroupSummaryViewModel> groups, double grandMean)
    {
        const int left = 64;
        const int right = 24;
        const int top = 24;
        const int bottom = 48;

        var plotWidth = ChartWidth - left - right;
        var plotHeight = ChartHeight - top - bottom;
        var groupCount = groups.Count;
        var dataMin = Math.Min(groups.Min(group => group.Mean), grandMean);
        var dataMax = Math.Max(groups.Max(group => group.Mean), grandMean);
        var span = dataMax - dataMin;

        if (span <= 0d)
        {
            span = 1d; // guardia: los datos degenerados se rechazan antes de llegar aqui.
        }

        var pad = span * 0.1d;
        var yMin = dataMin - pad;
        var yMax = dataMax + pad;

        double ScaleY(double value) => top + (plotHeight - ((value - yMin) / (yMax - yMin) * plotHeight));
        double SlotX(int index) => left + (((index + 0.5) * plotWidth) / groupCount);

        var baselineY = top + plotHeight;
        var ticks = new StringBuilder();

        double[] tickValues = [dataMin, (dataMin + dataMax) / 2d, dataMax];

        foreach (var tickValue in tickValues)
        {
            var tickY = ScaleY(tickValue);
            ticks.AppendLine($"  <line x1=\"{left}\" y1=\"{tickY.ToString("0.##", CultureInfo.InvariantCulture)}\" x2=\"{left + plotWidth}\" y2=\"{tickY.ToString("0.##", CultureInfo.InvariantCulture)}\" stroke=\"#e5e7eb\" stroke-width=\"1\" />");
            ticks.AppendLine($"  <text x=\"{left - 6}\" y=\"{(tickY + 4).ToString("0.##", CultureInfo.InvariantCulture)}\" text-anchor=\"end\" font-family=\"Arial, Helvetica, sans-serif\" font-size=\"11\" fill=\"#4b5563\">{tickValue.ToString("0.###", CultureInfo.InvariantCulture)}</text>");
        }

        var grandMeanY = ScaleY(grandMean);
        var grandMeanLine =
            $"  <line x1=\"{left}\" y1=\"{grandMeanY.ToString("0.##", CultureInfo.InvariantCulture)}\" x2=\"{left + plotWidth}\" y2=\"{grandMeanY.ToString("0.##", CultureInfo.InvariantCulture)}\" stroke=\"#1d4ed8\" stroke-width=\"1.5\" stroke-dasharray=\"4 4\" />\n" +
            $"  <text x=\"{left + plotWidth - 8}\" y=\"{(grandMeanY - 6).ToString("0.##", CultureInfo.InvariantCulture)}\" text-anchor=\"end\" font-family=\"Arial, Helvetica, sans-serif\" font-size=\"12\" fill=\"#1d4ed8\">media global = {grandMean.ToString("0.###", CultureInfo.InvariantCulture)}</text>";

        var groupElements = new StringBuilder();

        for (var index = 0; index < groupCount; index++)
        {
            var group = groups[index];
            var slotX = SlotX(index);
            var meanY = ScaleY(group.Mean);
            var slotText = slotX.ToString("0.##", CultureInfo.InvariantCulture);
            var meanYText = meanY.ToString("0.##", CultureInfo.InvariantCulture);

            groupElements.AppendLine($"  <line x1=\"{slotText}\" y1=\"{baselineY}\" x2=\"{slotText}\" y2=\"{meanYText}\" stroke=\"#cbd5e1\" stroke-width=\"1\" />");
            groupElements.AppendLine($"  <circle cx=\"{slotText}\" cy=\"{meanYText}\" r=\"5\" fill=\"#0f766e\" />");
            groupElements.AppendLine($"  <text x=\"{slotText}\" y=\"{(meanY - 12).ToString("0.##", CultureInfo.InvariantCulture)}\" text-anchor=\"middle\" font-family=\"Arial, Helvetica, sans-serif\" font-size=\"12\" fill=\"#0f766e\">{group.Mean.ToString("0.###", CultureInfo.InvariantCulture)}</text>");
            groupElements.AppendLine($"  <text x=\"{slotText}\" y=\"{(baselineY + 20).ToString(CultureInfo.InvariantCulture)}\" text-anchor=\"middle\" font-family=\"Arial, Helvetica, sans-serif\" font-size=\"12\" fill=\"#4b5563\">Grupo {group.Number}</text>");
        }

        return $"""
<svg xmlns="http://www.w3.org/2000/svg" width="{ChartWidth}" height="{ChartHeight}" viewBox="0 0 {ChartWidth} {ChartHeight}" role="img" aria-label="Medias por grupo">
  <rect width="100%" height="100%" fill="#f8fafc" rx="18" />
  <rect x="{left}" y="{top}" width="{plotWidth}" height="{plotHeight}" fill="#fff" stroke="#d1d5db" />
  {ticks}
  {grandMeanLine}
  {groupElements}
  <line x1="{left}" y1="{baselineY}" x2="{left + plotWidth}" y2="{baselineY}" stroke="#111827" stroke-width="1.4" />
  <text x="{left + 10}" y="{top + 20}" font-family="Arial, Helvetica, sans-serif" font-size="14" fill="#374151">Medias por grupo</text>
  <text x="{left + (plotWidth / 2)}" y="{ChartHeight - 10}" text-anchor="middle" font-family="Arial, Helvetica, sans-serif" font-size="14" fill="#374151">Grupos</text>
</svg>
""";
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

    // Tolerancia relativa a la magnitud de SST para las ramas degeneradas.
    private static bool NearlyZero(double value, double scale)
    {
        return Math.Abs(value) <= 1e-9d * Math.Max(1d, Math.Abs(scale));
    }

    private static string FormatValue(double value)
    {
        return value.ToString("0.####", CultureInfo.InvariantCulture);
    }

    // p < 1e-4 en notacion cientifica; nunca desplegar "0.000000" para un
    // p-value pequeno.
    private static string FormatPValue(double pValue)
    {
        return pValue < 1e-4
            ? pValue.ToString("0.####E0", CultureInfo.InvariantCulture)
            : pValue.ToString("0.####", CultureInfo.InvariantCulture);
    }

    // Delegacion: la implementacion vive en StatMath (material compartido).
    private static double FPdf(double x, int d1, int d2) => StatMath.FPdf(x, d1, d2);

    private static double FUpperTail(double f, int d1, int d2) => StatMath.FUpperTail(f, d1, d2);

    private static double InverseFCdf(double probability, int d1, int d2) => StatMath.InverseFCdf(probability, d1, d2);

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
