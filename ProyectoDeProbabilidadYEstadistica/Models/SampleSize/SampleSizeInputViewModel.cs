namespace ProyectoDeProbabilidadYEstadistica.Models;

// Entradas del modulo tamano de muestra. Los numeros se enlazan como string
// (politica anti-cultura): el servicio parsea invariant-first con fallback a
// la cultura actual.
public class SampleSizeInputViewModel
{
    public string Goal { get; set; } = "media-sigma";
    public string ConfidenceLevel { get; set; } = "95";
    public string? MarginOfError { get; set; }
    public string? PopulationSigma { get; set; }
    public string? SampleStdDev { get; set; }
    public string? EstimatedProportion { get; set; } = "0.5";
    public string? PopulationSize { get; set; }
}
