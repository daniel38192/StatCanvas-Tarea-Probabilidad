namespace ProyectoDeProbabilidadYEstadistica.Services.Shared;

// Funciones matematicas compartidas entre modulos estadisticos.
// Los cuerpos provienen exactos de TStudentService y StandardNormalService
// (extraccion por delegacion, sin cambios de comportamiento ni de literales).
public static class StatMath
{
    // Log-Lanczos, serie de 6 coeficientes.
    public static double LogGamma(double value)
    {
        double[] coefficients =
        [
            76.18009172947146d,
            -86.50532032941677d,
            24.01409824083091d,
            -1.231739572450155d,
            0.001208650973866179d,
            -0.000005395239384953d
        ];

        var x = value;
        var y = value;
        var tmp = x + 5.5d;
        tmp -= (x + 0.5d) * Math.Log(tmp);
        var series = 1.000000000190015d;

        foreach (var coefficient in coefficients)
        {
            y += 1d;
            series += coefficient / y;
        }

        return -tmp + Math.Log(2.5066282746310005d * series / x);
    }

    // Beta incompleta regularizada I_x(a, b), resultado en [0, 1].
    public static double RegularizedIncompleteBeta(double x, double a, double b)
    {
        if (x <= 0d)
        {
            return 0d;
        }

        if (x >= 1d)
        {
            return 1d;
        }

        var bt = Math.Exp(LogGamma(a + b) - LogGamma(a) - LogGamma(b) + (a * Math.Log(x)) + (b * Math.Log(1d - x)));

        if (x < (a + 1d) / (a + b + 2d))
        {
            return bt * BetaContinuedFraction(x, a, b) / a;
        }

        return 1d - (bt * BetaContinuedFraction(1d - x, b, a) / b);
    }

    public static double BetaContinuedFraction(double x, double a, double b)
    {
        const int maxIterations = 200;
        const double epsilon = 3e-14;
        const double tiny = 1e-30;

        var qab = a + b;
        var qap = a + 1d;
        var qam = a - 1d;
        var c = 1d;
        var d = 1d - ((qab * x) / qap);

        if (Math.Abs(d) < tiny)
        {
            d = tiny;
        }

        d = 1d / d;
        var h = d;

        for (var m = 1; m <= maxIterations; m++)
        {
            var m2 = 2 * m;
            var aa = (m * (b - m) * x) / ((qam + m2) * (a + m2));
            d = 1d + (aa * d);
            if (Math.Abs(d) < tiny)
            {
                d = tiny;
            }

            c = 1d + (aa / c);
            if (Math.Abs(c) < tiny)
            {
                c = tiny;
            }

            d = 1d / d;
            h *= d * c;

            aa = -((a + m) * (qab + m) * x) / ((a + m2) * (qap + m2));
            d = 1d + (aa * d);
            if (Math.Abs(d) < tiny)
            {
                d = tiny;
            }

            c = 1d + (aa / c);
            if (Math.Abs(c) < tiny)
            {
                c = tiny;
            }

            d = 1d / d;
            var delta = d * c;
            h *= delta;

            if (Math.Abs(delta - 1d) < epsilon)
            {
                break;
            }
        }

        return h;
    }

    public static double StudentTPdf(double x, int degreesOfFreedom)
    {
        var v = degreesOfFreedom;
        var logNumerator = LogGamma((v + 1d) / 2d);
        var logDenominator = 0.5d * Math.Log(v * Math.PI) + LogGamma(v / 2d);
        var logPower = -((v + 1d) / 2d) * Math.Log(1d + ((x * x) / v));
        return Math.Exp(logNumerator - logDenominator + logPower);
    }

    public static double StudentTCdf(double t, int degreesOfFreedom)
    {
        if (t == 0d)
        {
            return 0.5d;
        }

        var v = degreesOfFreedom;
        var x = v / (v + (t * t));
        var beta = RegularizedIncompleteBeta(x, v / 2d, 0.5d);
        return t > 0d ? 1d - (0.5d * beta) : 0.5d * beta;
    }

    // Inversa de la CDF t por biseccion en [-50, 50] con 120 iteraciones.
    public static double InverseStudentTCdf(double probability, int degreesOfFreedom)
    {
        if (probability <= 0d)
        {
            return double.NegativeInfinity;
        }

        if (probability >= 1d)
        {
            return double.PositiveInfinity;
        }

        var lower = -50d;
        var upper = 50d;

        for (var iteration = 0; iteration < 120; iteration++)
        {
            var middle = (lower + upper) / 2d;
            var cdf = StudentTCdf(middle, degreesOfFreedom);

            if (cdf < probability)
            {
                lower = middle;
            }
            else
            {
                upper = middle;
            }
        }

        return (lower + upper) / 2d;
    }

    public static double StandardNormalPdf(double x)
    {
        return Math.Exp(-0.5d * x * x) / Math.Sqrt(2d * Math.PI);
    }

    public static double StandardNormalCdf(double z)
    {
        return 0.5d * (1d + Erf(z / Math.Sqrt(2d)));
    }

    // Aproximacion de Abramowitz y Stegun; lanza excepcion si p esta fuera de (0, 1).
    public static double InverseStandardNormalCdf(double probability)
    {
        if (probability <= 0d || probability >= 1d)
        {
            throw new ArgumentOutOfRangeException(nameof(probability), "The probability must be between 0 and 1.");
        }

        const double a1 = -39.6968302866538d;
        const double a2 = 220.946098424521d;
        const double a3 = -275.928510446969d;
        const double a4 = 138.357751867269d;
        const double a5 = -30.6647980661472d;
        const double a6 = 2.50662827745924d;

        const double b1 = -54.4760987982241d;
        const double b2 = 161.585836858041d;
        const double b3 = -155.698979859887d;
        const double b4 = 66.8013118877197d;
        const double b5 = -13.2806815528857d;

        const double c1 = -0.00778489400243029d;
        const double c2 = -0.322396458041136d;
        const double c3 = -2.40075827716184d;
        const double c4 = -2.54973253934373d;
        const double c5 = 4.37466414146497d;
        const double c6 = 2.93816398269878d;

        const double d1 = 0.00778469570904146d;
        const double d2 = 0.32246712907004d;
        const double d3 = 2.445134137143d;
        const double d4 = 3.75440866190742d;

        const double lowerRegion = 0.02425d;
        const double upperRegion = 1d - lowerRegion;

        if (probability < lowerRegion)
        {
            var q = Math.Sqrt(-2d * Math.Log(probability));
            var numerator = (((((c1 * q) + c2) * q + c3) * q + c4) * q + c5) * q + c6;
            var denominator = ((((d1 * q) + d2) * q + d3) * q + d4) * q + 1d;
            return numerator / denominator;
        }

        if (probability > upperRegion)
        {
            var q = Math.Sqrt(-2d * Math.Log(1d - probability));
            return -((((((c1 * q) + c2) * q + c3) * q + c4) * q + c5) * q + c6) /
                    (((((d1 * q) + d2) * q + d3) * q + d4) * q + 1d);
        }

        var centeredProbability = probability - 0.5d;
        var r = centeredProbability * centeredProbability;
        var centralNumerator = (((((a1 * r) + a2) * r + a3) * r + a4) * r + a5) * r + a6;
        var centralDenominator = (((((b1 * r) + b2) * r + b3) * r + b4) * r + b5) * r + 1d;
        return centeredProbability * (centralNumerator / centralDenominator);
    }

    // Erf con el polinomio de 7 terminos (Abramowitz y Stegun 7.1.26).
    public static double Erf(double value)
    {
        var sign = Math.Sign(value);
        var x = Math.Abs(value);
        var t = 1d / (1d + (0.3275911d * x));
        var polynomial = (((((1.061405429d * t) - 1.453152027d) * t) + 1.421413741d) * t - 0.284496736d) * t + 0.254829592d;
        var approximation = 1d - (polynomial * t * Math.Exp(-x * x));
        return sign * approximation;
    }

    // ----- Distribucion F de Fisher-Snedecor (ANOVA de un solo factor) -----

    // Pdf de la F via exp/log con LogGamma para estabilidad:
    // f(x; d1, d2) = sqrt((d1 x)^d1 * d2^d2 / (d1 x + d2)^(d1 + d2)) / (x * B(d1/2, d2/2)).
    public static double FPdf(double x, int d1, int d2)
    {
        if (x <= 0d)
        {
            return 0d;
        }

        var logNumerator = (d1 * Math.Log(d1 * x)) + (d2 * Math.Log(d2));
        var logDenominator = (0.5d * (d1 + d2) * Math.Log(d1 * x + d2)) + Math.Log(x);
        var logBeta = LogGamma(d1 / 2d) + LogGamma(d2 / 2d) - LogGamma((d1 + d2) / 2d);

        return Math.Exp((0.5d * logNumerator) - logDenominator - logBeta);
    }

    // CDF de la F con la transformacion de dominio obligatoria:
    // FCdf(f; d1, d2) = I_{d1 f / (d1 f + d2)}(d1/2, d2/2).
    public static double FCdf(double f, int d1, int d2)
    {
        if (f <= 0d)
        {
            return 0d;
        }

        var x = (d1 * f) / (d1 * f + d2);

        return RegularizedIncompleteBeta(x, d1 / 2d, d2 / 2d);
    }

    // Cola derecha directa P(F >= f) = I_{d2 / (d2 + d1 f)}(d2/2, d1/2) en UNA
    // sola llamada a beta incompleta. nunca como 1 - FCdf: para F grande la
    // cancelacion catastrofica destruye la precision.
    public static double FUpperTail(double f, int d1, int d2)
    {
        if (f <= 0d)
        {
            return 1d;
        }

        var x = d2 / (d2 + d1 * f);

        return RegularizedIncompleteBeta(x, d2 / 2d, d1 / 2d);
    }

    // Inversa de la CDF F por biseccion en [0, hi]: primero se expande hi
    // doblando desde 1.0 (cap de ~40 doblados) hasta FCdf(hi) > probability,
    // luego ~200 iteraciones con tolerancia relativa 1e-12. F vive en [0, +inf),
    // sin reusar el intervalo [-50, 50] de la t.
    public static double InverseFCdf(double probability, int d1, int d2)
    {
        if (probability <= 0d || probability >= 1d)
        {
            throw new ArgumentOutOfRangeException(nameof(probability), "The probability must be between 0 and 1.");
        }

        if (d1 < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(d1), "d1 must be greater than or equal to 1.");
        }

        if (d2 < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(d2), "d2 must be greater than or equal to 1.");
        }

        var upper = 1d;
        const int MaxDoublings = 40;

        for (var doubling = 0; doubling < MaxDoublings && FCdf(upper, d1, d2) <= probability; doubling++)
        {
            upper *= 2d;
        }

        var lower = 0d;
        const int MaxIterations = 200;

        for (var iteration = 0; iteration < MaxIterations; iteration++)
        {
            var middle = (lower + upper) / 2d;

            if (FCdf(middle, d1, d2) < probability)
            {
                lower = middle;
            }
            else
            {
                upper = middle;
            }

            if (Math.Abs(upper - lower) <= 1e-12d * Math.Max(1d, Math.Abs(upper)))
            {
                break;
            }
        }

        return (lower + upper) / 2d;
    }
}
