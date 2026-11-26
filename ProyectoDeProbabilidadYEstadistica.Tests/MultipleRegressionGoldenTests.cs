using ProyectoDeProbabilidadYEstadistica.Models;
using ProyectoDeProbabilidadYEstadistica.Services.MultipleRegression;
using ProyectoDeProbabilidadYEstadistica.Services.Shared;
using Xunit;

namespace ProyectoDeProbabilidadYEstadistica.Tests;

// Casos dorados del modulo de regresion lineal multiple: dataset con
// solucion analitica exacta (columnas ortogonales al intercepto y entre si),
// la rama de ajuste perfecto, la colinealidad detectada por Gauss-Jordan y
// las ramas de error del parser compartido. Los valores esperados de los
// estadisticos derivados (s, se(bj), t, F) se recomputan con las formulas
// escritas aqui, no con el resultado del servicio.
public class MultipleRegressionGoldenTests
{
    private const double Tolerance = 1e-6;
    private const double ExactTolerance = 1e-9;

    private static MultipleRegressionService CreateService() => new();

    // Dataset A: x1, x2 con sumas nulas y ortogonales entre si; y = 4 + 3x1 - 2x2 + ruido.
    private const string DatasetOrtogonalRaw = "-2, -1, 0.2\n-1, 1, -1.2\n0, 1, 2.1\n1, -1, 8.9\n2, 0, 10.4";

    // Dataset B: y = 3 + 2x1 - x2 exacto en las 6 observaciones.
    private const string DatasetPerfectoRaw = "1, 2, 3\n2, 1, 6\n3, 4, 5\n4, 3, 8\n5, 6, 7\n6, 5, 10";

    // Dataset C: x3 = x1 + x2 (dependencia lineal exacta).
    private const string DatasetColinealRaw = "-2, -1, -3, 0.2\n-1, 1, 0, -1.2\n0, 1, 1, 2.1\n1, -1, 0, 8.9\n2, 0, 2, 10.4";

    private static CalculationResult<MultipleRegressionResultViewModel> Calculate(
        string rawDataset,
        string alpha = "0.05",
        string xToPredict = "")
    {
        var service = CreateService();
        var parsed = service.TryParseDataset(rawDataset);
        Assert.True(parsed.Succeeded);

        return service.TryCalculate(new MultipleRegressionCalculationRequest
        {
            Rows = parsed.Value,
            Alpha = alpha,
            XToPredict = xToPredict
        });
    }

    [Fact]
    public void DatasetOrtogonalAnchorsExactos()
    {
        // Anchors analiticos: con columnas ortogonales y sumas nulas,
        // b0 = media de y, b1 = suma x1 y / suma x1^2, b2 = suma x2 y / suma x2^2.
        var result = Calculate(DatasetOrtogonalRaw);
        Assert.True(result.Succeeded);
        var value = result.Value!;

        Assert.Equal(5, value.RowCount);
        Assert.Equal(2, value.PredictorCount);
        Assert.Equal(2, value.DegreesOfFreedomError);            // n - k - 1
        Assert.InRange(value.MeanY - 4.08d, -ExactTolerance, ExactTolerance);             // 20.4 / 5

        var beta0 = value.Coefficients[0];
        var beta1 = value.Coefficients[1];
        var beta2 = value.Coefficients[2];

        Assert.Equal("b0 (Intercepto)", beta0.Name);
        Assert.Equal("b1", beta1.Name);
        Assert.Equal("b2", beta2.Name);
        Assert.InRange(beta0.Estimate - 4.08d, -ExactTolerance, ExactTolerance);          // suma y / n
        Assert.InRange(beta1.Estimate - 3.05d, -ExactTolerance, ExactTolerance);          // 30.5 / 10
        Assert.InRange(beta2.Estimate - (-2.05d), -ExactTolerance, ExactTolerance);       // -8.2 / 4

        Assert.InRange(value.SumOfSquaresTotal - 110.028d, -Tolerance, Tolerance);        // SSTO
        Assert.InRange(value.SumOfSquaresError - 0.193d, -Tolerance, Tolerance);          // SSE
        Assert.InRange(value.SumOfSquaresRegression - 109.835d, -Tolerance, Tolerance);   // SSTO - SSE

        // R2 y R2 aj recomputados con las formulas del test.
        var r2Expected = (110.028d - 0.193d) / 110.028d;
        var r2AdjustedExpected = 1d - ((1d - r2Expected) * (5d - 1d) / (5d - 2d - 1d));
        Assert.InRange(value.CoefficientOfDetermination - r2Expected, -Tolerance, Tolerance);
        Assert.InRange(value.AdjustedCoefficientOfDetermination - r2AdjustedExpected, -Tolerance, Tolerance);

        // Diagnostico residual recomputado: s^2 = SSE / (n - k - 1).
        var meanSquareExpected = 0.193d / 2d;
        var sExpected = Math.Sqrt(meanSquareExpected);
        Assert.InRange(value.MeanSquareError - meanSquareExpected, -ExactTolerance, ExactTolerance);
        Assert.InRange(value.ResidualStandardDeviation - sExpected, -ExactTolerance, ExactTolerance);

        // Diagonales de (X'X)^-1 con columnas ortogonales sumando cero:
        // d00 = 1/n, d11 = 1/suma x1^2, d22 = 1/suma x2^2.
        Assert.InRange(beta0.StandardError!.Value - sExpected * Math.Sqrt(1d / 5d), -ExactTolerance, ExactTolerance);
        Assert.InRange(beta1.StandardError!.Value - sExpected * Math.Sqrt(1d / 10d), -ExactTolerance, ExactTolerance);
        Assert.InRange(beta2.StandardError!.Value - sExpected * 0.5d, -ExactTolerance, ExactTolerance);

        // Estadisticos t y t critico (df = 2, dos colas).
        Assert.InRange(beta0.TStatistic!.Value - 4.08d / (sExpected * Math.Sqrt(1d / 5d)), -Tolerance, Tolerance);
        Assert.InRange(beta1.TStatistic!.Value - 3.05d / (sExpected * Math.Sqrt(1d / 10d)), -Tolerance, Tolerance);
        Assert.InRange(beta2.TStatistic!.Value - (-2.05d) / (sExpected * 0.5d), -Tolerance, Tolerance);
        var criticalExpected = StatMath.InverseStudentTCdf(1d - 0.025d, 2);
        Assert.InRange(value.CriticalValue!.Value - criticalExpected, -Tolerance, Tolerance);
        Assert.InRange(criticalExpected - 4.3026527d, -Tolerance, Tolerance);             // tabla t: 4.303 a df 2

        // p-values bilaterales: cada coeficiente rechaza a alpha 0.05.
        Assert.All(value.Coefficients, coefficient => Assert.InRange(coefficient.PValue!.Value, 0d, 0.05d));
        Assert.Equal("Se rechaza H0 para b0 (Intercepto)", beta0.ConclusionText);
        Assert.Equal("Se rechaza H0 para b1", beta1.ConclusionText);
        Assert.Equal("Se rechaza H0 para b2", beta2.ConclusionText);

        // Intervalos: bj +- tcrit * se(bj), recomputados con la formula.
        Assert.InRange(beta0.LowerBound - (4.08d - criticalExpected * beta0.StandardError.Value), -Tolerance, Tolerance);
        Assert.InRange(beta1.UpperBound - (3.05d + criticalExpected * beta1.StandardError.Value), -Tolerance, Tolerance);
        Assert.DoesNotContain("0.000000", beta2.PValueText);

        // F global = (SSR/k)/(SSE/df) = SSR/SSE y p-value por cola derecha
        // directa. Para F(2,2) la cola tiene forma cerrada P(F>=f) = 1/(1+f).
        var fExpected = 109.835d / 0.193d;
        Assert.InRange(value.FStatistic!.Value - fExpected, -Tolerance, Tolerance);
        Assert.InRange(value.PValue!.Value - StatMath.FUpperTail(fExpected, 2, 2), -ExactTolerance, ExactTolerance);
        Assert.InRange(value.PValue.Value - (1d / (1d + fExpected)), -ExactTolerance, ExactTolerance);
        Assert.True(value.PValue.Value <= 0.05d);

        Assert.Equal("Se rechaza H0: al menos un coeficiente es distinto de cero.", value.Conclusion);
        Assert.Equal("y-hat = 4.08 + 3.05 x1 - 2.05 x2", value.Equation);
        Assert.Equal(3, value.Coefficients.Count);
        Assert.Equal(3, value.SourceRows.Count);

        // Sin prediccion cuando no llega el vector indicado.
        Assert.Null(value.Prediction);
    }

    [Fact]
    public void DatasetOrtogonalPrediccionPuntual()
    {
        var result = Calculate(DatasetOrtogonalRaw, xToPredict: "1, 1");
        Assert.True(result.Succeeded);

        var prediction = result.Value!.Prediction;
        Assert.NotNull(prediction);

        // y-hat(1, 1) = 4.08 + 3.05 - 2.05 (puntual, sin intervalos).
        Assert.InRange(prediction!.FittedValue - 5.08d, -ExactTolerance, ExactTolerance);
        Assert.Equal("5.08", prediction.FittedValueText);
        Assert.Equal("1, 1", prediction.XToPredictText);
        Assert.False(prediction.IsExtrapolation);   // ambos predictores dentro de su rango
        Assert.Equal(string.Empty, prediction.ExtrapolationNote);
    }

    [Fact]
    public void DatasetOrtogonalPrediccionFueraDeRangoAdvierte()
    {
        // x1 = 4 sale del rango observado [-2, 2].
        var result = Calculate(DatasetOrtogonalRaw, xToPredict: "4, 1");
        Assert.True(result.Succeeded);

        var prediction = result.Value!.Prediction;
        Assert.NotNull(prediction);
        Assert.InRange(prediction!.FittedValue - 14.23d, -ExactTolerance, ExactTolerance);   // 4.08 + 3.05*4 - 2.05
        Assert.True(prediction.IsExtrapolation);
        Assert.Equal("Advertencia: hay predictores fuera del rango observado de datos. Verifica la validez del ajuste fuera de ese rango.", prediction.ExtrapolationNote);
    }

    [Fact]
    public void DatasetAjustePerfectoDosPredictores()
    {
        var result = Calculate(DatasetPerfectoRaw);
        Assert.True(result.Succeeded);
        var value = result.Value!;

        Assert.Equal(6, value.RowCount);
        Assert.Equal(2, value.PredictorCount);
        Assert.Equal(3, value.DegreesOfFreedomError);
        Assert.InRange(value.Coefficients[0].Estimate - 3d, -ExactTolerance, ExactTolerance);      // b0 = 3
        Assert.InRange(value.Coefficients[1].Estimate - 2d, -ExactTolerance, ExactTolerance);      // b1 = 2
        Assert.InRange(value.Coefficients[2].Estimate - (-1d), -ExactTolerance, ExactTolerance);   // b2 = -1
        Assert.InRange(value.SumOfSquaresError, -Tolerance, Tolerance);                            // SSE = 0
        Assert.InRange(value.CoefficientOfDetermination - 1d, -Tolerance, Tolerance);              // R2 = 1
        Assert.InRange(value.AdjustedCoefficientOfDetermination - 1d, -Tolerance, Tolerance);      // R2aj = 1
        Assert.InRange(value.ResidualStandardDeviation, -Tolerance, Tolerance);                    // s = 0
        Assert.True(value.IsPerfectFit);

        // Sin incertidumbre residual: se/t/p nulos con "—" y colapsados a la estimacion.
        Assert.All(value.Coefficients, coefficient => Assert.Null(coefficient.StandardError));
        Assert.All(value.Coefficients, coefficient => Assert.Null(coefficient.TStatistic));
        Assert.All(value.Coefficients, coefficient => Assert.Null(coefficient.PValue));
        Assert.All(value.Coefficients, coefficient => Assert.Equal("—", coefficient.StandardErrorText));
        Assert.All(value.Coefficients, coefficient => Assert.Equal("—", coefficient.PValueText));
        Assert.Equal("[3, 3]", value.Coefficients[0].IntervalText);
        Assert.Equal("[2, 2]", value.Coefficients[1].IntervalText);
        Assert.Equal("[-1, -1]", value.Coefficients[2].IntervalText);

        // F sin sentido en el ajuste perfecto: infinito en texto, p-value nulo.
        Assert.Equal(double.PositiveInfinity, value.FStatistic);
        Assert.Equal("∞", value.FStatisticText);
        Assert.Null(value.PValue);
        Assert.Equal("—", value.PValueText);
        Assert.Null(value.CriticalValue);
        Assert.Equal("Se rechaza H0: al menos un coeficiente es distinto de cero (ajuste perfecto).", value.Conclusion);
        Assert.Equal("y-hat = 3 + 2 x1 - 1 x2", value.Equation);
    }

    [Fact]
    public void DatasetAjustePerfectoPrediccionPuntual()
    {
        var result = Calculate(DatasetPerfectoRaw, xToPredict: "6, 5");
        Assert.True(result.Succeeded);

        var prediction = result.Value!.Prediction;
        Assert.NotNull(prediction);
        Assert.InRange(prediction!.FittedValue - 10d, -ExactTolerance, ExactTolerance);   // 3 + 2*6 - 5
        Assert.False(prediction.IsExtrapolation);
        Assert.True(string.IsNullOrEmpty(prediction.ExtrapolationNote));
    }

    [Fact]
    public void DatasetColinealSeDetectaConMensajeExacto()
    {
        // x3 = x1 + x2: la cuarta columna del sistema normal cae bajo el
        // umbral relativo en Gauss-Jordan.
        var result = Calculate(DatasetColinealRaw);

        Assert.False(result.Succeeded);
        Assert.True(result.Errors.TryGetValue("RawDataset", out var messages));
        Assert.Contains("Se detecto colinealidad: x3 es una combinacion lineal de otros predictores.", Assert.Single(messages!));
    }

    [Fact]
    public void FilasInsuficientesSeRechazan()
    {
        // 3 filas con 2 predictores: n < k + 2 = 4.
        var result = Calculate("1, 2, 3\n0, 1, 4\n1, 0, 7");

        Assert.False(result.Succeeded);
        Assert.True(result.Errors.TryGetValue("RawDataset", out var messages));
        Assert.Contains("Ingresa al menos 4 filas para estimar 2 predictores.", Assert.Single(messages!));
    }

    [Fact]
    public void FilaConAnchoInconsistenteReportaElParser()
    {
        var parsed = CreateService().TryParseDataset("1, 2\n2, 3, 4");

        Assert.False(parsed.Succeeded);
        Assert.True(parsed.Errors.TryGetValue("RawDataset", out var messages));
        Assert.Contains("Linea 2: se esperaban 2 columnas, hay 3.", Assert.Single(messages!));
    }

    [Fact]
    public void TokenNoNumericoReportaElParser()
    {
        var parsed = CreateService().TryParseDataset("1, 2\n2, abc");

        Assert.False(parsed.Succeeded);
        Assert.True(parsed.Errors.TryGetValue("RawDataset", out var messages));
        Assert.Contains("Linea 2: el valor 'abc' no es un numero.", Assert.Single(messages!));
    }

    [Fact]
    public void CincoPredictoresExcedenElMaximoDelGrid()
    {
        // 6 columnas: y mas 5 predictores, fuera del tope maxCols = 5.
        var parsed = CreateService().TryParseDataset("1, 2, 3, 4, 5, 6\n2, 3, 4, 5, 6, 7\n3, 4, 5, 6, 7, 8\n4, 5, 6, 7, 8, 9\n5, 6, 7, 8, 9, 10\n6, 7, 8, 9, 10, 11");

        Assert.False(parsed.Succeeded);
        Assert.True(parsed.Errors.TryGetValue("RawDataset", out var messages));
        // El parser valida por linea: sin primera fila valida no hay ancho de
        // referencia y linea 1 ya queda fuera del tope.
        Assert.Contains("Linea 1: se esperaban entre 2 y 5 columnas, hay 6.", messages!);
    }

    [Fact]
    public void VectorAPredecirConConteoIncorrectoFalla()
    {
        // Dataset C tiene k = 3; el vector llega con 2 valores.
        var service = CreateService();
        var parsed = service.TryParseDataset(DatasetColinealRaw);
        Assert.True(parsed.Succeeded);

        var result = service.TryCalculate(new MultipleRegressionCalculationRequest
        {
            Rows = parsed.Value,
            Alpha = "0.05",
            XToPredict = "1, 2"
        });

        Assert.False(result.Succeeded);
        Assert.True(result.Errors.TryGetValue("XToPredict", out var messages));
        Assert.Contains("Ingresa 3 valores de predictores separados por coma.", Assert.Single(messages!));
    }

    [Fact]
    public void VectorAPredecirConTokenMaloReportaLaClave()
    {
        var result = Calculate(DatasetOrtogonalRaw, xToPredict: "1, abc");

        Assert.False(result.Succeeded);
        Assert.True(result.Errors.ContainsKey("XToPredict"));
    }

    [Fact]
    public void ValoresYIgualesFalla()
    {
        // n y k cumplen n >= k + 2, pero sin variacion en y.
        var result = Calculate("-2, -1, 4\n-1, 1, 4\n0, 1, 4\n1, -1, 4\n2, 0, 4");

        Assert.False(result.Succeeded);
        Assert.True(result.Errors.TryGetValue("RawDataset", out var messages));
        Assert.Contains("Los valores de y necesitan variacion para calcular la regresion.", Assert.Single(messages!));
    }

    [Fact]
    public void TryCalculateSinFilasFalla()
    {
        var result = CreateService().TryCalculate(new MultipleRegressionCalculationRequest());

        Assert.False(result.Succeeded);
        Assert.True(result.Errors.TryGetValue("RawDataset", out var messages));
        Assert.Contains("Ingresa las filas de datos, una fila por linea, con y al final.", Assert.Single(messages!));
    }

    public static IEnumerable<object[]> AlphaInvalidos()
    {
        yield return new object[] { "0" };
        yield return new object[] { "1.5" };
        yield return new object[] { "abc" };
    }

    [Theory]
    [MemberData(nameof(AlphaInvalidos))]
    public void AlphaInvalidoReportaLaClave(string alpha)
    {
        var result = Calculate(DatasetOrtogonalRaw, alpha: alpha);

        Assert.False(result.Succeeded);
        Assert.True(result.Errors.ContainsKey("Alpha"));
    }

    // ----- Roundtrip del solucionador de matrices -----

    private static (double[,] CrossProduct, double[] CrossVector) BuildNormalSystem(
        IReadOnlyList<IReadOnlyList<double>> dataset)
    {
        // Sistema normal reconstruido en el test: X = [1, x1, ..., xk].
        var rows = dataset.Count;
        var order = dataset[0].Count;
        var crossProduct = new double[order, order];
        var crossVector = new double[order];

        for (var r = 0; r < rows; r++)
        {
            var xRow = new double[order];
            xRow[0] = 1d;
            for (var c = 1; c < order; c++)
            {
                xRow[c] = dataset[r][c - 1];
            }

            var yValue = dataset[r][order - 1];

            for (var i = 0; i < order; i++)
            {
                crossVector[i] += xRow[i] * yValue;

                for (var j = 0; j < order; j++)
                {
                    crossProduct[i, j] += xRow[i] * xRow[j];
                }
            }
        }

        return (crossProduct, crossVector);
    }

    private static double[] ParseRow(string rawRow)
    {
        return rawRow.Split(',').Select(token => double.Parse(token.Trim(), System.Globalization.CultureInfo.InvariantCulture)).ToArray();
    }

    private static List<IReadOnlyList<double>> ParseDataset(string[] rawRows)
    {
        return rawRows.Select(ParseRow).Cast<IReadOnlyList<double>>().ToList();
    }

    [Fact]
    public void SolucionadorRoundtripConDatasetOrtogonal()
    {
        // (X'X)^-1 dado por el solucionador multiplicado por X'X devuelve la
        // identidad; ademas beta = (X'X)^-1 X'y reproduce los anchors.
        var dataset = ParseDataset(DatasetOrtogonalRaw.Split('\n'));
        var (crossProduct, crossVector) = BuildNormalSystem(dataset);

        Assert.True(MultipleRegressionService.TrySolveNormalEquations(crossProduct, crossVector, out var solution, out var singularColumn));
        Assert.Equal(string.Empty, singularColumn);

        var order = crossVector.Length;

        for (var i = 0; i < order; i++)
        {
            for (var j = 0; j < order; j++)
            {
                var identityEntry = 0d;
                for (var r = 0; r < order; r++)
                {
                    identityEntry += solution!.Inverse[i, r] * crossProduct[r, j];
                }

                Assert.InRange(identityEntry - (i == j ? 1d : 0d), -ExactTolerance, ExactTolerance);
            }

            // A beta = b: cada fila del sistema resta cero.
            var rowResidual = 0d;
            for (var j = 0; j < order; j++)
            {
                rowResidual += crossProduct[i, j] * solution!.Beta[j];
            }

            Assert.InRange(rowResidual - crossVector[i], -ExactTolerance, ExactTolerance);
        }

        Assert.InRange(solution!.Beta[0] - 4.08d, -ExactTolerance, ExactTolerance);
        Assert.InRange(solution!.Beta[1] - 3.05d, -ExactTolerance, ExactTolerance);
        Assert.InRange(solution!.Beta[2] - (-2.05d), -ExactTolerance, ExactTolerance);
    }

    [Fact]
    public void SolucionadorRoundtripConHilbertTres()
    {
        // Hilbert 3x3: inversa analitica entera conocida y beta con vector b entero.
        var crossProduct = new double[,]
        {
            { 1d, 0.5d, 1d / 3d },
            { 0.5d, 1d / 3d, 0.25d },
            { 1d / 3d, 0.25d, 0.2d }
        };
        var crossVector = new double[] { 1d, 2d, 3d };

        Assert.True(MultipleRegressionService.TrySolveNormalEquations(crossProduct, crossVector, out var solution, out var singularColumn));
        Assert.Equal(string.Empty, singularColumn);

        var exactInverse = new double[,]
        {
            { 9d, -36d, 30d },
            { -36d, 192d, -180d },
            { 30d, -180d, 180d }
        };
        var exactBeta = new double[] { 27d, -192d, 210d };   // H^-1 (1, 2, 3) = (27, -192, 210)

        for (var i = 0; i < 3; i++)
        {
            Assert.InRange(solution!.Beta[i] - exactBeta[i], -Tolerance, Tolerance);

            for (var j = 0; j < 3; j++)
            {
                Assert.InRange(solution.Inverse[i, j] - exactInverse[i, j], -Tolerance, Tolerance);
            }
        }

        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < 3; j++)
            {
                var identityEntry = 0d;
                for (var r = 0; r < 3; r++)
                {
                    identityEntry += solution!.Inverse[i, r] * crossProduct[r, j];
                }

                Assert.InRange(identityEntry - (i == j ? 1d : 0d), -Tolerance, Tolerance);
            }
        }
    }

    [Fact]
    public void SolucionadorDetectaMatrizSingular()
    {
        // Columna 3 = columnas 1 + 2 (dependencia linear exacta).
        var crossProduct = new double[,]
        {
            { 5d, 0d, 0d, 0d },
            { 0d, 10d, 0d, 10d },
            { 0d, 0d, 4d, 4d },
            { 0d, 10d, 4d, 14d }
        };
        var crossVector = new double[] { 0d, 10d, 4d, 14d };

        var solved = MultipleRegressionService.TrySolveNormalEquations(crossProduct, crossVector, out var solution, out var singularColumn);

        Assert.False(solved);
        Assert.Null(solution);
        Assert.Equal("x3", singularColumn);
    }
}
