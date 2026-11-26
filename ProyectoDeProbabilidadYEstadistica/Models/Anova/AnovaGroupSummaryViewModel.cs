namespace ProyectoDeProbabilidadYEstadistica.Models;

// Fila del resumen por grupo del ANOVA: n, media y s muestral (ddof = 1).
public class AnovaGroupSummaryViewModel
{
    public int Number { get; init; }
    public int Size { get; init; }
    public double Mean { get; init; }
    public double StandardDeviation { get; init; }
}
