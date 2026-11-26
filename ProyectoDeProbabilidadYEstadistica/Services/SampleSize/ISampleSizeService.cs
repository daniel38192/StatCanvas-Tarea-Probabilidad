using ProyectoDeProbabilidadYEstadistica.Models;

namespace ProyectoDeProbabilidadYEstadistica.Services.SampleSize;

public interface ISampleSizeService
{
    CalculationResult<SampleSizeResultViewModel> TryCalculate(SampleSizeCalculationRequest request);
}
