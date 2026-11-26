namespace ProyectoDeProbabilidadYEstadistica.Models;

// Solicitud de calculo del tamano de muestra. Replica los campos enlazados
// del InputViewModel (strings de la vista); el parseo ocurre en el servicio.
public class SampleSizeCalculationRequest
{
    public string Goal { get; set; } = "media-sigma";
    public string ConfidenceLevel { get; set; } = "95";
    public string? MarginOfError { get; set; }
    public string? PopulationSigma { get; set; }
    public string? SampleStdDev { get; set; }
    public string? EstimatedProportion { get; set; } = "0.5";
    public string? PopulationSize { get; set; }
}
