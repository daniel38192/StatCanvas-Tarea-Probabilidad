using ProyectoDeProbabilidadYEstadistica.Models;

namespace ProyectoDeProbabilidadYEstadistica.Services.SimpleRegression;

public interface ISimpleRegressionService
{
    CalculationResult<IReadOnlyList<IReadOnlyList<double>>> TryParsePairs(string rawPairs);
    CalculationResult<SimpleRegressionResultViewModel> TryCalculate(SimpleRegressionCalculationRequest request);
}
