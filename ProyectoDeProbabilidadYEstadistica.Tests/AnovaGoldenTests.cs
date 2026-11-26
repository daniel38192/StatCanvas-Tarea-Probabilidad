using ProyectoDeProbabilidadYEstadistica.Models;
using ProyectoDeProbabilidadYEstadistica.Services.Anova;
using ProyectoDeProbabilidadYEstadistica.Services.Shared;
using Xunit;

namespace ProyectoDeProbabilidadYEstadistica.Tests;

// Casos dorados del modulo ANOVA de un solo factor (servicio + funciones F
// de StatMath) contra valores de libro y tablas F, mas las ramas degeneradas
// y el parser compartido de grupos.
public class AnovaGoldenTests
{
    private const double TableTolerance = 6e-3;      // precision de tabla F (4 cifras)
    private const double AnovaTolerance = 1e-6;
    private const double UpperTailTolerance = 1e-4;
    private const double MedianTolerance = 1e-9;

    private static AnovaService CreateService() => new();

    // Dataset de libro: 3 grupos con medias 6/9/13 y 5 obs por grupo con s^2 = 2.5.
    private static IReadOnlyList<IReadOnlyList<double>> DatasetDelLibro() => new IReadOnlyList<double>[]
    {
        new double[] { 5d, 7d, 4d, 6d, 8d },
        new double[] { 8d, 10d, 7d, 9d, 11d },
        new double[] { 12d, 14d, 11d, 13d, 15d }
    };

    [Fact]
    public void DatasetDelLibroTablaAnova()
    {
        var result = CreateService().TryCalculate(new AnovaCalculationRequest
        {
            Groups = DatasetDelLibro(),
            Alpha = "0.05"
        });

        Assert.True(result.Succeeded);
        var value = result.Value!;

        Assert.InRange(value.SumOfSquaresBetween - 123.3333333333333d, -AnovaTolerance, AnovaTolerance);   // 1110/9
        Assert.InRange(value.SumOfSquaresWithin - 30d, -AnovaTolerance, AnovaTolerance);                   // 10 + 10 + 10
        Assert.InRange(value.SumOfSquaresTotal - 153.3333333333333d, -AnovaTolerance, AnovaTolerance);
        Assert.Equal(2, value.DegreesOfFreedomBetween);   // k - 1
        Assert.Equal(12, value.DegreesOfFreedomWithin);   // N - k
        Assert.InRange(value.MeanSquareBetween - 61.66666666666667d, -AnovaTolerance, AnovaTolerance);
        Assert.Equal(2.5d, value.MeanSquareWithin);
        Assert.InRange(value.FStatistic - 24.666666666666668d, -AnovaTolerance, AnovaTolerance);           // MSB/MSW = 74/3
        Assert.InRange(value.CriticalValue - 3.8853d, -TableTolerance, TableTolerance);                    // F(0.95, 2, 12)
        Assert.True(value.PValue is > 0d and < 1e-4);
        Assert.InRange(value.PValue!.Value - 5.6093e-05, -1e-8, 1e-8);                                     // (9/46)^6, cola superior directa
        Assert.Contains("E", value.PValueText);                                                            // p < 1e-4 -> notacion cientifica
        Assert.Equal("Se rechaza H0: hay diferencias entre las medias de los grupos.", value.Conclusion);
        Assert.Equal(3, value.GroupCount);
        Assert.Equal(15, value.TotalObservations);
        Assert.InRange(value.GrandMean - 9.333333333333334d, -AnovaTolerance, AnovaTolerance);             // 140/15
        Assert.False(value.IsDegenerate);
        Assert.Equal(3, value.Groups.Count);

        Assert.InRange(value.Groups[0].Mean - 6d, -1e-9, 1e-9);
        Assert.InRange(value.Groups[1].Mean - 9d, -1e-9, 1e-9);
        Assert.InRange(value.Groups[2].Mean - 13d, -1e-9, 1e-9);
        Assert.All(value.Groups, group => Assert.Equal(5, group.Size));
        Assert.All(value.Groups, group => Assert.InRange(group.StandardDeviation - 1.5811388300841898d, -AnovaTolerance, AnovaTolerance)); // sqrt(2.5)

        Assert.NotEmpty(value.CurveSvg);
        Assert.NotEmpty(value.MeansSvg);
        Assert.Equal(3, value.TableRows.Count);
    }

    [Fact]
    public void FCdfMonotonaEnDominioPositivo()
    {
        var previous = StatMath.FCdf(0.01d, 3, 17);

        for (var x = 0.5d; x <= 10d; x += 0.5d)
        {
            var current = StatMath.FCdf(x, 3, 17);

            Assert.True(current > previous, $"FCdf no es creciente en x = {x}.");
            previous = current;
        }
    }

    public static IEnumerable<object[]> RoundtripCases()
    {
        yield return new object[] { 1d, 2, 12 };
        yield return new object[] { 3.8853d, 2, 12 };
        yield return new object[] { 10d, 2, 12 };
        yield return new object[] { 5d, 3, 17 };
    }

    [Theory]
    [MemberData(nameof(RoundtripCases))]
    public void InverseFCdfIdaYVuelta(double x, int d1, int d2)
    {
        var roundtrip = StatMath.InverseFCdf(StatMath.FCdf(x, d1, d2), d1, d2);

        Assert.InRange(roundtrip - x, -1e-6, 1e-6);
    }

    public static IEnumerable<object[]> InverseFCdfCases()
    {
        yield return new object[] { 0.95, 3, 17, 3.1969 };
        yield return new object[] { 0.95, 2, 2, 19.00 };
        yield return new object[] { 0.95, 2, 12, 3.8853 };
    }

    [Theory]
    [MemberData(nameof(InverseFCdfCases))]
    public void InverseFCdfMatchTablaF(double probability, int d1, int d2, double expected)
    {
        var actual = StatMath.InverseFCdf(probability, d1, d2);

        Assert.InRange(actual - expected, -TableTolerance, TableTolerance);
    }

    [Theory]
    [InlineData(3.1969, 3, 17)]
    [InlineData(19.00, 2, 2)]
    public void FUpperTailMatchTabla(double f, int d1, int d2)
    {
        var actual = StatMath.FUpperTail(f, d1, d2);

        Assert.InRange(actual - 0.05, -UpperTailTolerance, UpperTailTolerance);
    }

    [Fact]
    public void FUpperTailGrandeSinCancelacion()
    {
        var actual = StatMath.FUpperTail(1000d, 2, 12);

        Assert.InRange(actual, 0d, 1e-6);
    }

    [Fact]
    public void FCdfMedianaDeFduosDos()
    {
        // F(2, 2): FCdf(1) = f/(f+1) = 0.5, propiedad exacta de la mediana.
        Assert.InRange(StatMath.FCdf(1d, 2, 2) - 0.5d, -MedianTolerance, MedianTolerance);
    }

    [Fact]
    public void VariacionNulaDentroDeLosGruposEsDegenerada()
    {
        var result = CreateService().TryCalculate(new AnovaCalculationRequest
        {
            Groups = new IReadOnlyList<double>[] { new double[] { 1d, 1d }, new double[] { 2d, 2d } },
            Alpha = "0.05"
        });

        Assert.True(result.Succeeded);
        var value = result.Value!;

        Assert.True(value.IsDegenerate);
        Assert.Equal(double.PositiveInfinity, value.FStatistic);
        Assert.Null(value.PValue);
        Assert.Equal("∞", value.FStatisticText);
        Assert.Equal("—", value.PValueText);
        Assert.Equal("No hay variabilidad dentro de los grupos: el valor F es infinito y se rechaza H0 sin necesidad de p-value.", value.DegenerateNote);
        Assert.Equal("Se rechaza H0: hay diferencias entre las medias de los grupos.", value.Conclusion);
        Assert.NotEmpty(value.CurveSvg);
        Assert.NotEmpty(value.MeansSvg);
    }

    [Fact]
    public void TodasLasObservacionesIgualesEsError()
    {
        var result = CreateService().TryCalculate(new AnovaCalculationRequest
        {
            Groups = new IReadOnlyList<double>[] { new double[] { 3d, 3d }, new double[] { 3d, 3d } },
            Alpha = "0.05"
        });

        Assert.False(result.Succeeded);
        Assert.True(result.Errors.TryGetValue("RawGroups", out var messages));
        Assert.Contains("Todas las observaciones son iguales; no hay variabilidad para ANOVA.", Assert.Single(messages!));
    }

    [Fact]
    public void MediasIgualesConVariacionInternaNoSeRechaza()
    {
        var result = CreateService().TryCalculate(new AnovaCalculationRequest
        {
            Groups = new IReadOnlyList<double>[] { new double[] { 1d, 3d }, new double[] { 1d, 3d } },
            Alpha = "0.05"
        });

        Assert.True(result.Succeeded);
        var value = result.Value!;

        Assert.False(value.IsDegenerate);
        Assert.Equal(0d, value.FStatistic);
        Assert.Equal(1d, value.PValue);
        Assert.Equal("No se rechaza H0: no hay evidencia de diferencias entre las medias.", value.Conclusion);
        Assert.NotEmpty(value.CurveSvg);
        Assert.NotEmpty(value.MeansSvg);
    }

    [Fact]
    public void UnSoloGrupoSeRechaza()
    {
        var result = CreateService().TryCalculate(new AnovaCalculationRequest
        {
            Groups = new IReadOnlyList<double>[] { new double[] { 5d, 7d } },
            Alpha = "0.05"
        });

        Assert.False(result.Succeeded);
        Assert.True(result.Errors.TryGetValue("RawGroups", out var messages));
        Assert.Contains("Ingresa al menos 2 grupos de datos.", Assert.Single(messages!));
    }

    [Fact]
    public void AlphaFueraDelSelectPeroValidoSeAcepta()
    {
        var result = CreateService().TryCalculate(new AnovaCalculationRequest
        {
            Groups = DatasetDelLibro(),
            Alpha = "0.5"
        });

        Assert.True(result.Succeeded);
        Assert.Equal(0.5d, result.Value!.Alpha);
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
        var result = CreateService().TryCalculate(new AnovaCalculationRequest
        {
            Groups = DatasetDelLibro(),
            Alpha = alpha
        });

        Assert.False(result.Succeeded);
        Assert.True(result.Errors.ContainsKey("Alpha"));
    }

    [Fact]
    public void GrupoConUnaObservacionFalla()
    {
        var parsed = SampleTextParser.TryParseGroups("5, 7\n8", "RawGroups", minPerGroup: 2, maxGroups: 8);

        Assert.False(parsed.Succeeded);
        Assert.True(parsed.Errors.TryGetValue("RawGroups", out var messages));
        Assert.Contains("Grupo 2: ingresa al menos 2 observaciones.", Assert.Single(messages!));
    }

    [Fact]
    public void ValorNoNumericoReportaElGrupo()
    {
        var parsed = SampleTextParser.TryParseGroups("5, 7\nabc, 2", "RawGroups", minPerGroup: 2, maxGroups: 8);

        Assert.False(parsed.Succeeded);
        Assert.True(parsed.Errors.TryGetValue("RawGroups", out var messages));
        Assert.Contains("Grupo 2: el valor 'abc' no es un numero.", Assert.Single(messages!));
    }

    [Fact]
    public void TryParseGroupsConCrlfTabsYLineasEnBlanco()
    {
        var parsed = SampleTextParser.TryParseGroups("5 7\r\n8\t10\r\n\r\n", "RawGroups", minPerGroup: 2, maxGroups: 8);

        Assert.True(parsed.Succeeded);
        Assert.Equal(2, parsed.Value!.Count);
        Assert.Equal(new double[] { 5d, 7d }, parsed.Value[0]);
        Assert.Equal(new double[] { 8d, 10d }, parsed.Value[1]);
    }
}
