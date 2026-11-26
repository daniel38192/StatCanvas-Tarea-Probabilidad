using ProyectoDeProbabilidadYEstadistica.Models;
using ProyectoDeProbabilidadYEstadistica.Services.SampleSize;
using Xunit;

namespace ProyectoDeProbabilidadYEstadistica.Tests;

// Casos dorados del modulo tamano de muestra, contra el servicio directamente
// (entradas como strings, igual que el binding del formulario).
// Tolerancias alineadas con la precision de StatMath: el z de la aproximacion
// (~2e-8) se amplifica al elevarlo al cuadrado y multiplicarlo por 25 en n0.
public class SampleSizeGoldenTests
{
    private const double ZCriticalTolerance = 1e-8;   // igual que NormalTolerance en StatMathGoldenTests
    private const double TCriticalTolerance = 1e-6;
    private const double ContinuousTolerance = 1e-4;  // 25 * z^2 amplifica el error del z (~2e-8) hasta ~5e-6

    private static SampleSizeService CreateService() => new();

    [Fact]
    public void MediaConSigmaCasos95()
    {
        var result = CreateService().TryCalculate(new SampleSizeCalculationRequest
        {
            Goal = "media-sigma",
            ConfidenceLevel = "95",
            MarginOfError = "3",
            PopulationSigma = "15"
        });

        Assert.True(result.Succeeded);
        Assert.Equal(97, result.Value!.FinalSampleSize); // n0 = 96.03647 -> 97
        Assert.Equal(97, result.Value!.AdoptedSampleSize);
        Assert.Equal("z", result.Value!.CriticalType);
        Assert.InRange(result.Value!.ContinuousSampleSize - 96.0364707, -ContinuousTolerance, ContinuousTolerance);
        Assert.InRange(result.Value!.CriticalValue - 1.959963984540054, -ZCriticalTolerance, ZCriticalTolerance);
        Assert.Null(result.Value!.DegreesOfFreedom);
        Assert.Null(result.Value!.Iterations);
        Assert.Null(result.Value!.FinalSampleSizeWithFpc);
    }

    [Fact]
    public void Proporcion50Casos95()
    {
        var result = CreateService().TryCalculate(new SampleSizeCalculationRequest
        {
            Goal = "proporcion",
            ConfidenceLevel = "95",
            MarginOfError = "0.05",
            EstimatedProportion = "0.5"
        });

        Assert.True(result.Succeeded);
        Assert.Equal(385, result.Value!.FinalSampleSize); // n0 = 384.1459 -> 385
        Assert.Equal(385, result.Value!.AdoptedSampleSize);
        Assert.Equal(0.5d, result.Value!.ProportionUsed);
        Assert.False(result.Value!.ProportionSubstituted);
    }

    [Fact]
    public void MediaConSRamaTIterativa95()
    {
        var result = CreateService().TryCalculate(new SampleSizeCalculationRequest
        {
            Goal = "media-t",
            ConfidenceLevel = "95",
            MarginOfError = "3",
            SampleStdDev = "15"
        });

        Assert.True(result.Succeeded);
        Assert.Equal(99, result.Value!.FinalSampleSize); // 97 -> df 96 -> 99 -> df 98 estable
        Assert.Equal(98, result.Value!.DegreesOfFreedom);
        Assert.Equal("t", result.Value!.CriticalType);
        Assert.InRange(result.Value!.CriticalValue - 1.984467, -1e-6, 1e-6); // t(0.975, 98)
        Assert.True(result.Value!.Iterations is >= 1 and <= 50);
        Assert.Equal(97, result.Value!.CeiledSampleSize); // arranque z
    }

    [Fact]
    public void MediaConSigmaConFpc()
    {
        var result = CreateService().TryCalculate(new SampleSizeCalculationRequest
        {
            Goal = "media-sigma",
            ConfidenceLevel = "95",
            MarginOfError = "3",
            PopulationSigma = "15",
            PopulationSize = "1000"
        });

        Assert.True(result.Succeeded);
        Assert.Equal(97, result.Value!.FinalSampleSize);      // sin FPC
        Assert.Equal(89, result.Value!.FinalSampleSizeWithFpc); // 97 / (1 + 96/1000) = 88.5036 -> 89
        Assert.Equal(89, result.Value!.AdoptedSampleSize);
        Assert.Equal(1000, result.Value!.PopulationSizeN);
    }

    [Fact]
    public void ProporcionConFpc()
    {
        var result = CreateService().TryCalculate(new SampleSizeCalculationRequest
        {
            Goal = "proporcion",
            ConfidenceLevel = "95",
            MarginOfError = "0.05",
            EstimatedProportion = "0.5",
            PopulationSize = "1000"
        });

        Assert.True(result.Succeeded);
        Assert.Equal(385, result.Value!.FinalSampleSize);      // sin FPC
        Assert.Equal(279, result.Value!.FinalSampleSizeWithFpc); // 385 / 1.384 = 278.179 -> 279
        Assert.Equal(279, result.Value!.AdoptedSampleSize);
        Assert.Equal(1000, result.Value!.PopulationSizeN);
    }

    [Fact]
    public void Confianza90CasosCriticos()
    {
        var result = CreateService().TryCalculate(new SampleSizeCalculationRequest
        {
            Goal = "media-sigma",
            ConfidenceLevel = "90",
            MarginOfError = "2",
            PopulationSigma = "10"
        });

        Assert.True(result.Succeeded);
        Assert.Equal(68, result.Value!.FinalSampleSize); // (1.6448536 * 5)^2 = 67.63856 -> 68
        Assert.InRange(result.Value!.CriticalValue - 1.6448536269514722, -ZCriticalTolerance, ZCriticalTolerance);
        Assert.Equal("90", result.Value!.ConfidenceLevelText);
    }

    [Fact]
    public void ProporcionUnoSeSustituyePorCeroCinco()
    {
        var result = CreateService().TryCalculate(new SampleSizeCalculationRequest
        {
            Goal = "proporcion",
            ConfidenceLevel = "95",
            MarginOfError = "0.05",
            EstimatedProportion = "1"
        });

        Assert.True(result.Succeeded);
        Assert.Equal(385, result.Value!.FinalSampleSize); // se calcula con p = 0.5
        Assert.Equal(0.5d, result.Value!.ProportionUsed);
        Assert.True(result.Value!.ProportionSubstituted);
        Assert.False(string.IsNullOrWhiteSpace(result.Value!.ProportionNote));
    }

    [Fact]
    public void ErroresDeCampos()
    {
        var service = CreateService();

        // E = 0 -> error de campo MarginOfError.
        var marginError = service.TryCalculate(new SampleSizeCalculationRequest
        {
            Goal = "media-sigma",
            ConfidenceLevel = "95",
            MarginOfError = "0",
            PopulationSigma = "15"
        });
        Assert.False(marginError.Succeeded);
        Assert.True(marginError.Errors.ContainsKey("MarginOfError"));

        // s = 0 -> error de campo SampleStdDev.
        var stdDevError = service.TryCalculate(new SampleSizeCalculationRequest
        {
            Goal = "media-t",
            ConfidenceLevel = "95",
            MarginOfError = "3",
            SampleStdDev = "0"
        });
        Assert.False(stdDevError.Succeeded);
        Assert.True(stdDevError.Errors.ContainsKey("SampleStdDev"));

        // goal invalido -> error de campo Goal.
        var goalError = service.TryCalculate(new SampleSizeCalculationRequest
        {
            Goal = "varianza",
            ConfidenceLevel = "95",
            MarginOfError = "3",
            PopulationSigma = "15"
        });
        Assert.False(goalError.Succeeded);
        Assert.True(goalError.Errors.ContainsKey("Goal"));

        // N = 1 -> error de campo PopulationSize.
        var populationSizeError = service.TryCalculate(new SampleSizeCalculationRequest
        {
            Goal = "media-sigma",
            ConfidenceLevel = "95",
            MarginOfError = "3",
            PopulationSigma = "15",
            PopulationSize = "1"
        });
        Assert.False(populationSizeError.Succeeded);
        Assert.True(populationSizeError.Errors.ContainsKey("PopulationSize"));
    }
}
