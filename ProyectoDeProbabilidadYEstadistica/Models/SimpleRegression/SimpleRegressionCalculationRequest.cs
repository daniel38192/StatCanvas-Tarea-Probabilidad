namespace ProyectoDeProbabilidadYEstadistica.Models;

// Solicitud de calculo de la regresion lineal simple. Replica los campos
// enlazados del InputViewModel (strings de la vista); los pares ya vienen
// parseados por el parser compartido (columna 0 = x, columna 1 = y) y alpha
// y x0 se parsean en el servicio.
public class SimpleRegressionCalculationRequest
{
    public IReadOnlyList<IReadOnlyList<double>>? Pairs { get; set; }
    public string Alpha { get; set; } = "0.05";
    public string XToPredict { get; set; } = string.Empty;
}
