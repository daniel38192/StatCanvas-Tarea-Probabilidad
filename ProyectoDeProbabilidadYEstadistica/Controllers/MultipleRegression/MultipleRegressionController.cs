using Microsoft.AspNetCore.Mvc;
using ProyectoDeProbabilidadYEstadistica.Models;
using ProyectoDeProbabilidadYEstadistica.Services.MultipleRegression;

namespace ProyectoDeProbabilidadYEstadistica.Controllers.MultipleRegression;

public class MultipleRegressionController(IMultipleRegressionService multipleRegressionService) : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View(new MultipleRegressionInputViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Calculate(MultipleRegressionInputViewModel input)
    {
        var parsedDatasetResult = multipleRegressionService.TryParseDataset(input.RawDataset);

        if (!parsedDatasetResult.Succeeded)
        {
            AddErrorsToModelState(parsedDatasetResult.Errors);
            return View("Index", input);
        }

        var calculationResult = multipleRegressionService.TryCalculate(new MultipleRegressionCalculationRequest
        {
            Rows = parsedDatasetResult.Value,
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
