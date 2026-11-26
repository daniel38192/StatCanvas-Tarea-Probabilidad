using Microsoft.AspNetCore.Mvc;
using ProyectoDeProbabilidadYEstadistica.Models;
using ProyectoDeProbabilidadYEstadistica.Services.Anova;

namespace ProyectoDeProbabilidadYEstadistica.Controllers.Anova;

public class AnovaController(IAnovaService anovaService) : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View(new AnovaInputViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Calculate(AnovaInputViewModel input)
    {
        var parsedGroupsResult = anovaService.TryParseGroups(input.RawGroups);

        if (!parsedGroupsResult.Succeeded)
        {
            AddErrorsToModelState(parsedGroupsResult.Errors);
            return View("Index", input);
        }

        var calculationResult = anovaService.TryCalculate(new AnovaCalculationRequest
        {
            Groups = parsedGroupsResult.Value,
            Alpha = input.Alpha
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
