namespace ProyectoDeProbabilidadYEstadistica.Models;

// Resultado de la regresion lineal simple por minimos cuadrados: sumatorios
// centrados, coeficientes con inferencia t, tabla de fuentes, diagnostico
// r/R2/s/s2, la prediccion opcional en x0 y los dos SVG (dispersion con la
// recta y residuos frente a ajustados). Los doubles quedan crudos para las
// pruebas doradas; los textos display ayudan a la vista (p-value en
// notacion cientifica si p < 1e-4, "—" cuando un valor no aplica).
public class SimpleRegressionResultViewModel
{
    public double Alpha { get; init; }
    public string ConfidenceText { get; init; } = string.Empty;
    public int PairCount { get; init; }
    public int DegreesOfFreedom { get; init; }
    public double MeanX { get; init; }
    public double MeanY { get; init; }
    public double MinX { get; init; }
    public double MaxX { get; init; }

    // Sumatorios centrados.
    public double SumOfSquaresX { get; init; }
    public double SumOfCrossProducts { get; init; }
    public double SumOfSquaresTotal { get; init; }

    // Coeficientes de la recta: y-hat = b0 + b1 * x.
    public double Intercept { get; init; }
    public double Slope { get; init; }

    // Descomposicion de la variabilidad.
    public double SumOfSquaresRegression { get; init; }
    public double SumOfSquaresError { get; init; }
    public double MeanSquareError { get; init; }

    // Diagnostico del ajuste.
    public double Correlation { get; init; }
    public double CoefficientOfDetermination { get; init; }
    public double ResidualStandardDeviation { get; init; }

    // Inferencia de los coeficientes: null en el ajuste perfecto (no aplican).
    public double? StandardErrorIntercept { get; init; }
    public double? StandardErrorSlope { get; init; }
    public double? TStatisticIntercept { get; init; }
    public double? TStatisticSlope { get; init; }
    public double? PValueIntercept { get; init; }
    public double? PValueSlope { get; init; }
    public double? CriticalValue { get; init; }

    public bool IsPerfectFit { get; init; }
    public string PerfectFitNote { get; init; } = string.Empty;
    public string Conclusion { get; init; } = string.Empty;
    public string Equation { get; init; } = string.Empty;
    public IReadOnlyList<SimpleRegressionCoefficientViewModel> Coefficients { get; init; } = [];
    public IReadOnlyList<SimpleRegressionSourceRowViewModel> SourceRows { get; init; } = [];
    public SimpleRegressionPredictionViewModel? Prediction { get; init; }
    public string ScatterSvg { get; init; } = string.Empty;
    public string ResidualsSvg { get; init; } = string.Empty;
}
