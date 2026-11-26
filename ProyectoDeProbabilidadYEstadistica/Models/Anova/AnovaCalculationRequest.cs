namespace ProyectoDeProbabilidadYEstadistica.Models;

// Solicitud de calculo del ANOVA. Replica los campos enlazados del
// InputViewModel (strings de la vista); los grupos ya vienen parseados por
// TryParseGroups y alpha se parsea en el servicio.
public class AnovaCalculationRequest
{
    public IReadOnlyList<IReadOnlyList<double>>? Groups { get; set; }
    public string Alpha { get; set; } = "0.05";
}
