namespace ProyectoDeProbabilidadYEstadistica.Models;

// Fila de la tabla de coeficientes de la regresion simple con las celdas
// display ya formateadas por el servicio (InvariantCulture). En el ajuste
// perfecto el error estandar, t y p-value no aplican: se guardan como null y
// los textos traen "—"; el intervalo colapsa a [estimacion, estimacion].
public class SimpleRegressionCoefficientViewModel
{
    public string Name { get; init; } = string.Empty;
    public double Estimate { get; init; }
    public double? StandardError { get; init; }
    public double? TStatistic { get; init; }
    public double? PValue { get; init; }
    public double LowerBound { get; init; }
    public double UpperBound { get; init; }
    public string EstimateText { get; init; } = string.Empty;
    public string StandardErrorText { get; init; } = string.Empty;
    public string TStatisticText { get; init; } = string.Empty;
    public string PValueText { get; init; } = string.Empty;
    public string IntervalText { get; init; } = string.Empty;
}
