namespace ProyectoDeProbabilidadYEstadistica.Models;

// Resultado del calculo del tamano de muestra n.
// FinalSampleSize es el n adoptado SIN FPC y FinalSampleSizeWithFpc (si la
// poblacion N fue indicada) es el n ajustado por el factor de correccion finita.
public class SampleSizeResultViewModel
{
    public string Goal { get; init; } = "media-sigma";
    public string GoalText { get; init; } = string.Empty;
    public string FormulaText { get; init; } = string.Empty;
    public string ConfidenceLevelText { get; init; } = "95";
    public double Alpha { get; init; }
    // "z" (media con sigma conocida o proporcion) o "t" (media con s).
    public string CriticalType { get; init; } = "z";
    public double CriticalValue { get; init; }
    public int? DegreesOfFreedom { get; init; }
    public int? Iterations { get; init; }
    public double MarginOfError { get; init; }
    // n0 continuo antes de aplicar el techo (arranque z en la rama t).
    public double ContinuousSampleSize { get; init; }
    // Techo del n0 (ramas z/proporcion) valor entero del espacio muestral inicial.
    public double CeiledSampleSize { get; init; }
    // n final sin FPC (techo en rama z/proporcion; resultado del ciclo t en rama t).
    public int FinalSampleSize { get; init; }
    public int? PopulationSizeN { get; init; }
    public int? FinalSampleSizeWithFpc { get; init; }
    // Margen de error recalculado con el n final adoptado.
    public double CheckedMarginOfError { get; init; }
    public double SigmaUsed { get; init; }
    // Proporcion usada en el calculo (igual a la pedida salvo p = 0 o 1, donde se sustituye por 0.5).
    public double ProportionUsed { get; init; }
    public bool ProportionSubstituted { get; init; }
    public string ProportionNote { get; init; } = string.Empty;

    // n adoptado para reportar: con FPC cuando la poblacion N fue indicada.
    public int AdoptedSampleSize => FinalSampleSizeWithFpc ?? FinalSampleSize;
}
