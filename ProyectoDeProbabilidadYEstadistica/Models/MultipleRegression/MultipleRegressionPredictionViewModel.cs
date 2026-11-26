namespace ProyectoDeProbabilidadYEstadistica.Models;

// Prediccion puntual en el vector x1..xk indicado. En regresion multiple
// solo se muestra el valor ajustado (los intervalos de media y observacion
// quedan aplazados en el plan v2); la advertencia de extrapolacion se emite
// cuando algun predictor cae fuera de su rango observado.
public class MultipleRegressionPredictionViewModel
{
    public string XToPredictText { get; init; } = string.Empty;
    public double FittedValue { get; init; }
    public string FittedValueText { get; init; } = string.Empty;
    public bool IsExtrapolation { get; init; }
    public string ExtrapolationNote { get; init; } = string.Empty;
}
