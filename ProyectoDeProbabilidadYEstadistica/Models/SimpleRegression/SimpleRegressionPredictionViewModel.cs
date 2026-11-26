namespace ProyectoDeProbabilidadYEstadistica.Models;

// Prediccion puntual en x0 con los dos intervalos de la regresion simple:
// el intervalo de confianza de la media y el intervalo de prediccion de la
// observacion. En el ajuste perfecto s = 0 y ambos colapsan a
// [valor, valor]; los errores estandar quedan en null. La advertencia de
// extrapolacion solo se emite fuera del rango observado (en el ajuste
// perfecto la recta es exacta y no se emite).
public class SimpleRegressionPredictionViewModel
{
    public double XToPredict { get; init; }
    public double FittedValue { get; init; }
    public double StandardErrorMean { get; init; }
    public double StandardErrorObservation { get; init; }
    public double MeanHalfWidth { get; init; }
    public double ObservationHalfWidth { get; init; }
    public double MeanLower { get; init; }
    public double MeanUpper { get; init; }
    public double ObservationLower { get; init; }
    public double ObservationUpper { get; init; }
    public bool IsExtrapolation { get; init; }
    public string ExtrapolationNote { get; init; } = string.Empty;
    public string XToPredictText { get; init; } = string.Empty;
    public string FittedValueText { get; init; } = string.Empty;
    public string MeanIntervalText { get; init; } = string.Empty;
    public string ObservationIntervalText { get; init; } = string.Empty;
    public string MeanHalfWidthText { get; init; } = string.Empty;
    public string ObservationHalfWidthText { get; init; } = string.Empty;
}
