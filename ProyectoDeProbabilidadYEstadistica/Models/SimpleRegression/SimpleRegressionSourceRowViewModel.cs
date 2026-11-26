namespace ProyectoDeProbabilidadYEstadistica.Models;

// Fila de la tabla de fuentes de variabilidad de la regresion simple con las
// celdas display ya formateadas por el servicio (InvariantCulture): las celdas
// no aplicables traen "—".
public class SimpleRegressionSourceRowViewModel
{
    public string Source { get; init; } = string.Empty;
    public string SumOfSquares { get; init; } = string.Empty;
    public string DegreesOfFreedom { get; init; } = string.Empty;
    public string MeanSquare { get; init; } = string.Empty;
}
