namespace ProyectoDeProbabilidadYEstadistica.Models;

// Fila de la tabla ANOVA con las celdas display ya formateadas por el
// servicio (InvariantCulture): las celdas no aplicables traen "—".
public class AnovaTableRowViewModel
{
    public string Source { get; init; } = string.Empty;
    public string SumOfSquares { get; init; } = string.Empty;
    public string DegreesOfFreedom { get; init; } = string.Empty;
    public string MeanSquare { get; init; } = string.Empty;
    public string FStatistic { get; init; } = string.Empty;
    public string PValue { get; init; } = string.Empty;
}
