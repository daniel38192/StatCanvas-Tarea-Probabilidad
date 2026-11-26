using Microsoft.AspNetCore.Mvc;
using ProyectoDeProbabilidadYEstadistica.Models;
using ProyectoDeProbabilidadYEstadistica.Services.SampleSize;

namespace ProyectoDeProbabilidadYEstadistica.Controllers.SampleSize;

public class SampleSizeController(ISampleSizeService sampleSizeService) : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View(new SampleSizeInputViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Calculate(SampleSizeInputViewModel input)
    {
        var calculationResult = sampleSizeService.TryCalculate(new SampleSizeCalculationRequest
        {
            Goal = input.Goal,
            ConfidenceLevel = input.ConfidenceLevel,
            MarginOfError = input.MarginOfError,
            PopulationSigma = input.PopulationSigma,
            SampleStdDev = input.SampleStdDev,
            EstimatedProportion = input.EstimatedProportion,
            PopulationSize = input.PopulationSize
        });

        if (!calculationResult.Succeeded)
        {
            AddErrorsToModelState(calculationResult.Errors);
            return View("Index", input);
        }

        return View("Result", calculationResult.Value);
    }

    private void AddErrorsToModelState(IReadOnlyDictionary<string, IReadOnlyList<string>> errors)
    {
        foreach (var pair in errors)
        {
            foreach (var message in pair.Value)
            {
                ModelState.AddModelError(pair.Key, message);
            }
        }
    }
}
