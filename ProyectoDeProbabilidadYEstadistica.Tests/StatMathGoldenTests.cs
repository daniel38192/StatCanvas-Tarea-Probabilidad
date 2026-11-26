using ProyectoDeProbabilidadYEstadistica.Services.Shared;
using Xunit;

namespace ProyectoDeProbabilidadYEstadistica.Tests;

// Valores dorados teoricos de tablas estadisticas (NO copiados del codigo).
// Tolerancias ajustadas a la precision de las aproximaciones usadas
// (Lanczos 6 coeficientes, Erf 7 terminos, biseccion t).
public class StatMathGoldenTests
{
    private const double LogGammaTolerance = 1e-9;
    private const double NormalTolerance = 1e-8;
    private const double NormalCdfTolerance = 1e-7; // limitado por la precision de Erf (7 terminos, error ~7e-8)
    private const double StudentTInverseTolerance = 1e-6;
    private const double StudentTCdfTolerance = 1e-6;
    private const double StudentTPdfTolerance = 1e-9;

    public static IEnumerable<object[]> LogGammaCases()
    {
        yield return new object[] { 5d, 3.1780538303479458 };
        yield return new object[] { 10d, 12.801827480081469 };
        yield return new object[] { 0.5d, 0.5723649429247001 };
    }

    [Theory]
    [MemberData(nameof(LogGammaCases))]
    public void LogGammaMatchTabla(double value, double expected)
    {
        var actual = StatMath.LogGamma(value);

        Assert.InRange(actual - expected, -LogGammaTolerance, LogGammaTolerance);
    }

    // Cuantiles t de tablas (bilateral y unilateral); la inversa usa biseccion
    // en [-50, 50] con 120 iteraciones, la precision real ronda 1e-10.
    public static IEnumerable<object[]> InverseStudentTCases()
    {
        yield return new object[] { 0.975, 9, 2.2621571627409915 };  // t alpha=0.05 bilateral, df=9
        yield return new object[] { 0.95, 6, 1.9431802757792080 };   // t alpha=0.10 bilateral, df=6
        yield return new object[] { 0.975, 29, 2.0452296421327029 }; // t alpha=0.05 bilateral, df=29
    }

    [Theory]
    [MemberData(nameof(InverseStudentTCases))]
    public void InverseStudentTCdfMatchTabla(double probability, int degreesOfFreedom, double expected)
    {
        var actual = StatMath.InverseStudentTCdf(probability, degreesOfFreedom);

        Assert.InRange(actual - expected, -StudentTInverseTolerance, StudentTInverseTolerance);
    }

    [Fact]
    public void StudentTCdfIdaYVueltaSobreCuantil975()
    {
        var cuantil = StatMath.InverseStudentTCdf(0.975, 9);
        var cdf = StatMath.StudentTCdf(cuantil, 9);

        Assert.InRange(cdf - 0.975, -StudentTCdfTolerance, StudentTCdfTolerance);
    }

    [Fact]
    public void StudentTCdfCero()
    {
        Assert.Equal(0.5d, StatMath.StudentTCdf(0d, 9));
    }

    public static IEnumerable<object[]> StudentTPdfCases()
    {
        // Valores teoricos exactos (formula cerrada de la densidad t), no del codigo.
        // pdf(0, 1) = 1/pi (t de 1 g.l. = Cauchy); pdf(4, 1) = 1/(17*pi) (Cauchy).
        // pdf(0, 9) = Gamma(5)/(sqrt(9*pi)*Gamma(4.5)) = 24/(19.6875*pi).
        yield return new object[] { 0d, 1, 0.3183098861837907 };
        yield return new object[] { 4d, 1, 0.0187241109519877 };
        yield return new object[] { 0d, 9, 0.3880349088716686 };
    }

    [Theory]
    [MemberData(nameof(StudentTPdfCases))]
    public void StudentTPdfMatchReferencia(double x, int degreesOfFreedom, double expected)
    {
        var actual = StatMath.StudentTPdf(x, degreesOfFreedom);

        Assert.InRange(actual - expected, -StudentTPdfTolerance, StudentTPdfTolerance);
    }

    [Fact]
    public void StandardNormalPdfCero()
    {
        var actual = StatMath.StandardNormalPdf(0d);

        Assert.InRange(actual - 0.3989422804014327, -NormalTolerance, NormalTolerance);
    }

    [Fact]
    public void StandardNormalCdfCuantil975()
    {
        var actual = StatMath.StandardNormalCdf(1.959963984540054);

        Assert.InRange(actual - 0.975, -NormalCdfTolerance, NormalCdfTolerance);
    }

    [Theory]
    [InlineData(0.975, 1.9599639845400540)]
    [InlineData(0.99, 2.3263478740408408)]
    public void InverseStandardNormalCdfMatchTabla(double probability, double expected)
    {
        var actual = StatMath.InverseStandardNormalCdf(probability);

        Assert.InRange(actual - expected, -NormalTolerance, NormalTolerance);
    }

    [Fact]
    public void StandardNormalPdfSimetrica()
    {
        var positivo = StatMath.StandardNormalPdf(1.5d);
        var negativo = StatMath.StandardNormalPdf(-1.5d);

        Assert.Equal(positivo, negativo);
    }

    [Fact]
    public void StandardNormalCdfSimetrica()
    {
        var actual = StatMath.StandardNormalCdf(1.5d);

        Assert.InRange(actual - (1d - StatMath.StandardNormalCdf(-1.5d)), -NormalTolerance, NormalTolerance);
    }

    [Fact]
    public void InverseStudentTCdfExtremos()
    {
        Assert.Equal(double.NegativeInfinity, StatMath.InverseStudentTCdf(0d, 9));
        Assert.Equal(double.PositiveInfinity, StatMath.InverseStudentTCdf(1d, 9));
    }
}
