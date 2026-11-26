using Microsoft.AspNetCore.Mvc;
using ProyectoDeProbabilidadYEstadistica.Models;
using ProyectoDeProbabilidadYEstadistica.Services.SimpleRegression;

namespace ProyectoDeProbabilidadYEstadistica.Controllers.SimpleRegression;

public class SimpleRegressionController(ISimpleRegressionService simpleRegressionService) : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View(new SimpleRegressionInputViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Calculate(SimpleRegressionInputViewModel input)
    {
        var parsedPairsResult = simpleRegressionService.TryParsePairs(input.RawPairs);

        if (!parsedPairsResult.Succeeded)
        {
            AddErrorsToModelState(parsedPairsResult.Errors);
            return View("Index", input);
        }

        var calculationResult = simpleRegressionService.TryCalculate(new SimpleRegressionCalculationRequest
        {
            Pairs = parsedPairsResult.Value,
            Alpha = input.Alpha,
            XToPredict = input.XToPredict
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
