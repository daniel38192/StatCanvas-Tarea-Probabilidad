using ProyectoDeProbabilidadYEstadistica.Models;
using ProyectoDeProbabilidadYEstadistica.Services.Shared;
using ProyectoDeProbabilidadYEstadistica.Services.SimpleRegression;
using Xunit;

namespace ProyectoDeProbabilidadYEstadistica.Tests;

// Casos dorados del modulo de regresion lineal simple (servicio + StatMath t)
// contra datasets calculados a mano, la rama de ajuste perfecto y las ramas
// degeneradas del parser compartido. Los valores esperados de los intervalos
// de prediccion se recomputan con la formula escrita aqui (con tcrit de
// StatMath), no con el resultado del servicio.
public class SimpleRegressionGoldenTests
{
    private const double Tolerance = 1e-6;
    private const double ExactTolerance = 1e-9;

    private static SimpleRegressionService CreateService() => new();

    private const string DatasetPerfectoRaw = "1, 3\n2, 5\n3, 7\n4, 9\n5, 11";
    private const string DatasetConRuidoRaw = "1, 2\n2, 3.9\n3, 6.1\n4, 7.9\n5, 10.2";

    private static CalculationResult<SimpleRegressionResultViewModel> Calculate(
        string rawPairs,
        string alpha = "0.05",
        string xToPredict = "")
    {
        var service = CreateService();
        var parsed = service.TryParsePairs(rawPairs);
        Assert.True(parsed.Succeeded);

        return service.TryCalculate(new SimpleRegressionCalculationRequest
        {
            Pairs = parsed.Value,
            Alpha = alpha,
            XToPredict = xToPredict
        });
    }

    [Fact]
    public void DatasetAjustePerfectoY2XMas1()
    {
        var result = Calculate(DatasetPerfectoRaw);

        Assert.True(result.Succeeded);
        var value = result.Value!;

        Assert.InRange(value.Intercept - 1d, -ExactTolerance, ExactTolerance);      // b0 = 1
        Assert.InRange(value.Slope - 2d, -ExactTolerance, ExactTolerance);          // b1 = 2
        Assert.InRange(value.Correlation - 1d, -ExactTolerance, ExactTolerance);    // r = 1
        Assert.InRange(value.CoefficientOfDetermination - 1d, -ExactTolerance, ExactTolerance); // R2 = 1
        Assert.InRange(value.SumOfSquaresTotal - 40d, -ExactTolerance, ExactTolerance);         // SSTO = Syy
        Assert.InRange(value.SumOfSquaresRegression - 40d, -ExactTolerance, ExactTolerance);
        Assert.InRange(value.SumOfSquaresError, -ExactTolerance, ExactTolerance);   // SSE = 0
        Assert.Equal(5, value.PairCount);
        Assert.Equal(3, value.DegreesOfFreedom);
        Assert.True(value.IsPerfectFit);
        Assert.Null(value.StandardErrorSlope);
        Assert.Null(value.TStatisticSlope);
        Assert.Null(value.PValueSlope);
        Assert.Null(value.StandardErrorIntercept);
        Assert.Null(value.TStatisticIntercept);
        Assert.Null(value.PValueIntercept);
        Assert.Null(value.CriticalValue);
        Assert.InRange(value.ResidualStandardDeviation, -ExactTolerance, ExactTolerance); // s = 0
        Assert.Equal("Se rechaza H0: la pendiente es distinta de cero (ajuste perfecto).", value.Conclusion);
        Assert.Equal("y-hat = 1 + 2 x", value.Equation);

        // Coeficientes de la tabla: se/t/p "—" y el IC de b1 con ancho 0.
        Assert.Equal(2, value.Coefficients.Count);
        Assert.Equal("—", value.Coefficients[1].StandardErrorText);
        Assert.Equal("—", value.Coefficients[1].TStatisticText);
        Assert.Equal("—", value.Coefficients[1].PValueText);
        Assert.InRange(value.Coefficients[1].LowerBound - 2d, -ExactTolerance, ExactTolerance);
        Assert.InRange(value.Coefficients[1].UpperBound - 2d, -ExactTolerance, ExactTolerance);
        Assert.Equal("[2, 2]", value.Coefficients[1].IntervalText);

        Assert.NotEmpty(value.ScatterSvg);
        Assert.Contains("<circle", value.ScatterSvg);
        Assert.Contains("y-hat = 1 + 2 x", value.ScatterSvg);
        Assert.NotEmpty(value.ResidualsSvg);
        Assert.Contains("stroke-dasharray", value.ResidualsSvg);
    }

    [Fact]
    public void DatasetAjustePerfectoPrediccionXCero6()
    {
        var result = Calculate(DatasetPerfectoRaw, xToPredict: "6");
        Assert.True(result.Succeeded);

        var prediction = result.Value!.Prediction;
        Assert.NotNull(prediction);

        Assert.InRange(prediction!.FittedValue - 13d, -ExactTolerance, ExactTolerance);  // 1 + 2*6
        Assert.InRange(prediction.MeanLower - 13d, -ExactTolerance, ExactTolerance);
        Assert.InRange(prediction.MeanUpper - 13d, -ExactTolerance, ExactTolerance);
        Assert.InRange(prediction.ObservationLower - 13d, -ExactTolerance, ExactTolerance);
        Assert.InRange(prediction.ObservationUpper - 13d, -ExactTolerance, ExactTolerance);
        Assert.InRange(prediction.MeanHalfWidth, -ExactTolerance, ExactTolerance);
        Assert.InRange(prediction.ObservationHalfWidth, -ExactTolerance, ExactTolerance);
        Assert.False(prediction.IsExtrapolation);   // ajuste perfecto: la recta es exacta, sin advertencia
        Assert.Equal(string.Empty, prediction.ExtrapolationNote);
        Assert.Equal("[13, 13]", prediction.MeanIntervalText);
        Assert.Equal("[13, 13]", prediction.ObservationIntervalText);
    }

    [Fact]
    public void DatasetConRuidoEstadisticosCalculadosAMano()
    {
        // x: 1..5, y: 2, 3.9, 6.1, 7.9, 10.2 (verificacion independiente).
        var result = Calculate(DatasetConRuidoRaw);
        Assert.True(result.Succeeded);
        var value = result.Value!;

        Assert.InRange(value.MeanX - 3d, -Tolerance, Tolerance);              // x-barra = 3
        Assert.InRange(value.MeanY - 6.02d, -Tolerance, Tolerance);          // y-barra = 6.02
        Assert.InRange(value.SumOfSquaresX - 10d, -Tolerance, Tolerance);    // Sxx = 10
        Assert.InRange(value.SumOfCrossProducts - 20.4d, -Tolerance, Tolerance);  // Sxy = 20.4
        Assert.InRange(value.SumOfSquaresTotal - 41.668d, -Tolerance, Tolerance); // SSTO = Syy = 41.668
        Assert.InRange(value.Slope - 2.04d, -Tolerance, Tolerance);          // b1 = Sxy/Sxx
        Assert.InRange(value.Intercept - (-0.1d), -Tolerance, Tolerance);    // b0
        Assert.InRange(value.SumOfSquaresRegression - 41.616d, -Tolerance, Tolerance);  // SSR
        Assert.InRange(value.SumOfSquaresError - 0.052d, -Tolerance, Tolerance);        // SSE
        Assert.InRange(value.CoefficientOfDetermination - 0.9987521d, -Tolerance, Tolerance);  // SSR/SSTO

        // Valores esperados recomputados con las formulas cerradas del dataset.
        var sExpected = Math.Sqrt(0.052d / 3d);
        var seSlopeExpected = sExpected / Math.Sqrt(10d);
        var seInterceptExpected = sExpected * Math.Sqrt(1d / 5d + 9d / 10d);
        var rExpected = 2.04d * Math.Sqrt(10d / 4d) / Math.Sqrt(41.668d / 4d);

        Assert.InRange(value.ResidualStandardDeviation - sExpected, -Tolerance, Tolerance);          // s ~ 0.131656
        Assert.InRange(value.MeanSquareError - 0.052d / 3d, -Tolerance, Tolerance);                  // s^2
        Assert.Equal(3, value.DegreesOfFreedom);
        Assert.InRange(value.Correlation - rExpected, -Tolerance, Tolerance);                        // r ~ 0.999376
        Assert.InRange(value.StandardErrorSlope!.Value - seSlopeExpected, -Tolerance, Tolerance);    // se(b1) ~ 0.041633
        Assert.InRange(value.StandardErrorIntercept!.Value - seInterceptExpected, -Tolerance, Tolerance);
        Assert.InRange(value.TStatisticSlope!.Value - 2.04d / seSlopeExpected, -Tolerance, Tolerance);   // t ~ 48.999
        Assert.InRange(value.CriticalValue!.Value - 3.1824463052842630d, -Tolerance, Tolerance);     // tcrit(0.975, 3)
        Assert.True(value.PValueSlope!.Value < 1e-4);
        Assert.True(value.PValueSlope.Value > 0d);
        Assert.Contains("E", value.Coefficients[1].PValueText);                                     // notacion cientifica
        Assert.Equal("Se rechaza H0: la pendiente es distinta de cero.", value.Conclusion);
        Assert.Equal("y-hat = -0.1 + 2.04 x", value.Equation);
        Assert.Null(value.Prediction);   // sin x0 no hay prediccion
    }

    [Fact]
    public void DatasetConRuidoPrediccionEnXCero6()
    {
        var result = Calculate(DatasetConRuidoRaw, xToPredict: "6");
        Assert.True(result.Succeeded);

        var prediction = result.Value!.Prediction;
        Assert.NotNull(prediction);

        // Formula escrita en el test; tcrit sale de StatMath (material compartido).
        var tcrit = StatMath.InverseStudentTCdf(1d - 0.025d, 3);
        var sExpected = Math.Sqrt(0.052d / 3d);
        var ciHalfExpected = tcrit * sExpected * Math.Sqrt(1d / 5d + 9d / 10d);
        var piHalfExpected = tcrit * sExpected * Math.Sqrt(1d + 1d / 5d + 9d / 10d);

        Assert.InRange(prediction!.FittedValue - 12.14d, -Tolerance, Tolerance);   // -0.1 + 2.04*6
        Assert.InRange(prediction.MeanHalfWidth - ciHalfExpected, -Tolerance, Tolerance);
        Assert.InRange(prediction.ObservationHalfWidth - piHalfExpected, -Tolerance, Tolerance);
        Assert.InRange(prediction.MeanLower - (12.14d - ciHalfExpected), -Tolerance, Tolerance);
        Assert.InRange(prediction.MeanUpper - (12.14d + ciHalfExpected), -Tolerance, Tolerance);
        Assert.InRange(prediction.ObservationLower - (12.14d - piHalfExpected), -Tolerance, Tolerance);
        Assert.InRange(prediction.ObservationUpper - (12.14d + piHalfExpected), -Tolerance, Tolerance);
        // x0 = 6 cae fuera del rango observado [1, 5]: advertencia presente.
        Assert.True(prediction.IsExtrapolation);
        Assert.Equal("Advertencia: x0 esta fuera del rango observado [1, 5]; el ajuste puede no ser valido fuera de ese rango.", prediction.ExtrapolationNote);
    }

    [Fact]
    public void DatasetConRuidoExtrapolacionRegistrada()
    {
        var result = Calculate(DatasetConRuidoRaw, xToPredict: "100");
        Assert.True(result.Succeeded);

        var prediction = result.Value!.Prediction;
        Assert.NotNull(prediction);

        Assert.InRange(prediction!.FittedValue - 203.9d, -Tolerance, Tolerance);   // -0.1 + 2.04*100
        Assert.True(prediction.IsExtrapolation);
        Assert.Equal("Advertencia: x0 esta fuera del rango observado [1, 5]; el ajuste puede no ser valido fuera de ese rango.", prediction.ExtrapolationNote);
    }

    [Fact]
    public void PendienteCercanaACeroNoSeRechaza()
    {
        var result = Calculate("1, 2\n2, 1\n3, 3\n4, 2\n5, 3.5");

        Assert.True(result.Succeeded);
        var value = result.Value!;

        Assert.InRange(value.Slope - 0.4d, -Tolerance, Tolerance);
        Assert.InRange(value.Intercept - 1.1d, -Tolerance, Tolerance);
        Assert.True(value.PValueSlope!.Value > 0.05d);
        Assert.Equal("No se rechaza H0: no hay evidencia de que la pendiente sea distinta de cero.", value.Conclusion);
    }

    [Fact]
    public void ParesInsuficientesSeRechazan()
    {
        var result = Calculate("1, 2\n3, 4");

        Assert.False(result.Succeeded);
        Assert.True(result.Errors.TryGetValue("RawPairs", out var messages));
        Assert.Contains("Ingresa al menos 3 pares de valores.", Assert.Single(messages!));
    }

    [Fact]
    public void ValoresXIgualesFalla()
    {
        var result = Calculate("1, 2\n1, 5\n1, 7\n1, 9\n1, 11");

        Assert.False(result.Succeeded);
        Assert.True(result.Errors.TryGetValue("RawPairs", out var messages));
        Assert.Contains("Los valores de x necesitan variacion para calcular la regresion.", Assert.Single(messages!));
    }

    [Fact]
    public void ValoresYIgualesFalla()
    {
        var result = Calculate("1, 4\n2, 4\n3, 4\n4, 4\n5, 4");

        Assert.False(result.Succeeded);
        Assert.True(result.Errors.TryGetValue("RawPairs", out var messages));
        Assert.Contains("Los valores de y necesitan variacion para calcular la regresion.", Assert.Single(messages!));
    }

    [Fact]
    public void LineaNoNumericaReportaLaLinea()
    {
        var parsed = CreateService().TryParsePairs("1, 3\n2, abc");

        Assert.False(parsed.Succeeded);
        Assert.True(parsed.Errors.TryGetValue("RawPairs", out var messages));
        Assert.Contains("Linea 2: el valor 'abc' no es un numero.", Assert.Single(messages!));
    }

    [Fact]
    public void XAPredecirInvalidoFalla()
    {
        var result = Calculate(DatasetConRuidoRaw, xToPredict: "abc");

        Assert.False(result.Succeeded);
        Assert.True(result.Errors.TryGetValue("XToPredict", out var messages));
        Assert.Contains("Ingresa un valor de x valido para predecir.", Assert.Single(messages!));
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
        var result = Calculate(DatasetConRuidoRaw, alpha: alpha);

        Assert.False(result.Succeeded);
        Assert.True(result.Errors.ContainsKey("Alpha"));
    }

    [Fact]
    public void TryParsePairsAnchoInconsistente()
    {
        var parsed = CreateService().TryParsePairs("1, 3\n2, 5, 7");

        Assert.False(parsed.Succeeded);
        Assert.True(parsed.Errors.TryGetValue("RawPairs", out var messages));
        Assert.Contains("Linea 2: se esperaban 2 columnas, hay 3.", Assert.Single(messages!));
    }

    [Fact]
    public void TryParsePairsVacioReportaElParser()
    {
        var parsed = CreateService().TryParsePairs("   ");

        Assert.False(parsed.Succeeded);
        Assert.True(parsed.Errors.TryGetValue("RawPairs", out var messages));
        Assert.Contains("Ingresa las filas de datos, una fila por linea, con y al final.", Assert.Single(messages!));
    }
}
