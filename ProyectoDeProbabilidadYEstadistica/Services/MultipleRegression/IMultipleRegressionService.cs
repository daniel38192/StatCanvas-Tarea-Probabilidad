using ProyectoDeProbabilidadYEstadistica.Models;

namespace ProyectoDeProbabilidadYEstadistica.Services.MultipleRegression;

public interface IMultipleRegressionService
{
    CalculationResult<IReadOnlyList<IReadOnlyList<double>>> TryParseDataset(string rawDataset);
    CalculationResult<MultipleRegressionResultViewModel> TryCalculate(MultipleRegressionCalculationRequest request);
}
