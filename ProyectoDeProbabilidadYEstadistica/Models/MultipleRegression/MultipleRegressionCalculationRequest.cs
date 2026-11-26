namespace ProyectoDeProbabilidadYEstadistica.Models;

// Solicitud de calculo de la regresion lineal multiple. Replica los campos
// enlazados del InputViewModel (strings de la vista); las filas ya vienen
// parseadas por el parser compartido (columna 0..k-1 = x1..xk, ultima = y)
// y alpha y el vector a predecir se parsean en el servicio.
public class MultipleRegressionCalculationRequest
{
    public IReadOnlyList<IReadOnlyList<double>>? Rows { get; set; }
    public string Alpha { get; set; } = "0.05";
    public string XToPredict { get; set; } = string.Empty;
}
