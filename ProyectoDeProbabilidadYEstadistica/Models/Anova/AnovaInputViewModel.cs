namespace ProyectoDeProbabilidadYEstadistica.Models;

// Entradas del modulo ANOVA de un solo factor. Alpha se enlaza como string
// (politica anti-cultura): el servicio parsea invariant-first con fallback a
// la cultura actual. Los grupos llegan como texto crudo (una linea por grupo)
// y el parser compartido se encarga de separarlos.
public class AnovaInputViewModel
{
    public string RawGroups { get; set; } = string.Empty;
    public string Alpha { get; set; } = "0.05";
}
