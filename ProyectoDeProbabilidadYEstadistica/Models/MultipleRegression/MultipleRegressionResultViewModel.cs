namespace ProyectoDeProbabilidadYEstadistica.Models;

// Resultado de la regresion lineal multiple por minimos cuadrados: matriz
// de diseno con intercepto, coeficientes con inferencia t diagnosticada con
// la diagonal de la inversa de X'X, F global, diagnostico R2/s/s2, la descomposicion
// SSTO/SSE/SSR y la prediccion puntual opcional. Los doubles quedan crudos
// para las pruebas doradas; los textos display ayudan a la vista (p-value
// en notacion cientifica si p < 1e-4, "—" y "∞" cuando un valor no aplica).
public class MultipleRegressionResultViewModel
{
    public double Alpha { get; init; }
    public string ConfidenceText { get; init; } = string.Empty;
    public int RowCount { get; init; }
    public int PredictorCount { get; init; }
    public int DegreesOfFreedomError { get; init; }
    public double MeanY { get; init; }

    // Descomposicion de la variabilidad.
    public double SumOfSquaresRegression { get; init; }
    public double SumOfSquaresError { get; init; }
    public double SumOfSquaresTotal { get; init; }

    // Diagnostico del ajuste: R2 ajustado corrige por el numero de predictores.
    public double CoefficientOfDetermination { get; init; }
    public double AdjustedCoefficientOfDetermination { get; init; }
    public double MeanSquareError { get; init; }
    public double ResidualStandardDeviation { get; init; }

    // F global de los predictores (df1 = k, df2 = n - k - 1): null y "∞" en
    // el ajuste perfecto, donde no hay variabilidad residual.
    public double? FStatistic { get; init; }
    public string FStatisticText { get; init; } = string.Empty;
    public double? PValue { get; init; }
    public string PValueText { get; init; } = string.Empty;
    public double? CriticalValue { get; init; }

    public bool IsPerfectFit { get; init; }
    public string PerfectFitNote { get; init; } = string.Empty;
    public string Conclusion { get; init; } = string.Empty;
    public string Equation { get; init; } = string.Empty;
    public IReadOnlyList<MultipleRegressionCoefficientViewModel> Coefficients { get; init; } = [];
    public IReadOnlyList<SimpleRegressionSourceRowViewModel> SourceRows { get; init; } = [];
    public MultipleRegressionPredictionViewModel? Prediction { get; init; }
}
