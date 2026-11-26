namespace ProyectoDeProbabilidadYEstadistica.Models;

// Resultado del ANOVA de un solo factor: tabla completa, resumen por grupo,
// decision sobre H0 y los dos SVG (curva F con region de rechazo y medias
// por grupo). Los doubles quedan crudos para las pruebas doradas; los textos
// display ayudan a la vista (p-value en notacion cientifica si p < 1e-4).
public class AnovaResultViewModel
{
    public double Alpha { get; init; }
    public int GroupCount { get; init; }
    public int TotalObservations { get; init; }
    public double GrandMean { get; init; }
    public IReadOnlyList<AnovaGroupSummaryViewModel> Groups { get; init; } = [];
    public IReadOnlyList<AnovaTableRowViewModel> TableRows { get; init; } = [];

    // Descomposicion de la variabilidad.
    public double SumOfSquaresBetween { get; init; }
    public double SumOfSquaresWithin { get; init; }
    public double SumOfSquaresTotal { get; init; }
    public int DegreesOfFreedomBetween { get; init; }
    public int DegreesOfFreedomWithin { get; init; }
    public double MeanSquareBetween { get; init; }
    public double MeanSquareWithin { get; init; }

    // F +infinito en la rama degenerada (SSW = 0 con SSB > 0); PValue queda
    // null y la vista pinta "∞" con la nota docente.
    public double FStatistic { get; init; }
    public double? PValue { get; init; }
    public double CriticalValue { get; init; }
    public bool IsDegenerate { get; init; }
    public string DegenerateNote { get; init; } = string.Empty;
    public string FStatisticText { get; init; } = string.Empty;
    public string PValueText { get; init; } = string.Empty;
    public string Conclusion { get; init; } = string.Empty;
    public string CurveSvg { get; init; } = string.Empty;
    public string MeansSvg { get; init; } = string.Empty;
}
