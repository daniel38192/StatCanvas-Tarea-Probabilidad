using ProyectoDeProbabilidadYEstadistica.Models;

namespace ProyectoDeProbabilidadYEstadistica.Services.Anova;

public interface IAnovaService
{
    CalculationResult<IReadOnlyList<IReadOnlyList<double>>> TryParseGroups(string rawGroups);
    CalculationResult<AnovaResultViewModel> TryCalculate(AnovaCalculationRequest request);
}
