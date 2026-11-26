using System.Globalization;
using ProyectoDeProbabilidadYEstadistica.Models;

namespace ProyectoDeProbabilidadYEstadistica.Services.Shared;

// Parser compartido de texto a numeros para las entradas de los modulos.
// Errores keyeados por el nombre de la propiedad del InputViewModel destino.
// El parseo de tokens es invariant-first con fallback a la cultura actual;
// la finitud de los valores es obligatoria en grids y grupos.
public static class SampleTextParser
{
    // Lista plana separada por comas, espacios, punto y coma, tabs o saltos de linea.
    // Mensajes identicos a los usados por TStudentService; no valida finitud.
    public static CalculationResult<IReadOnlyList<double>> TryParseList(string raw, string fieldLabel)
    {
        var errors = new Dictionary<string, List<string>>();

        if (string.IsNullOrWhiteSpace(raw))
        {
            AddError(errors, fieldLabel, "Ingresa una coleccion de datos observados.");
            return CalculationResult<IReadOnlyList<double>>.Failure(errors);
        }

        var parsedValues = raw
            .Split([',', ';', '\n', '\r', '\t', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(token => double.TryParse(token, NumberStyles.Float | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var invariantValue)
                ? (Success: true, Value: invariantValue)
                : double.TryParse(token, NumberStyles.Float | NumberStyles.AllowLeadingSign, CultureInfo.CurrentCulture, out var currentCultureValue)
                    ? (Success: true, Value: currentCultureValue)
                    : (Success: false, Value: 0d))
            .ToList();

        if (parsedValues.Count == 0 || parsedValues.All(item => !item.Success))
        {
            AddError(errors, fieldLabel, "No fue posible interpretar los valores numericos.");
        }

        if (parsedValues.Any(item => !item.Success))
        {
            AddError(errors, fieldLabel, "Solo se permiten numeros separados por comas, espacios, punto y coma o saltos de linea.");
        }

        if (errors.Count > 0)
        {
            return CalculationResult<IReadOnlyList<double>>.Failure(errors);
        }

        return CalculationResult<IReadOnlyList<double>>.Success(parsedValues.Select(item => item.Value).ToArray());
    }

    // Grid de filas con x1..xk,y: la variable respuesta y siempre es la ultima columna.
    // Separadores de columna: coma, punto y coma, tab o espacio; separadores de fila: saltos de linea.
    // La coma dentro de una fila es separador de columna, nunca decimal.
    public static CalculationResult<IReadOnlyList<IReadOnlyList<double>>> TryParseGrid(
        string raw,
        string fieldLabel,
        int minCols,
        int maxCols)
    {
        var errors = new Dictionary<string, List<string>>();

        if (string.IsNullOrWhiteSpace(raw))
        {
            AddError(errors, fieldLabel, "Ingresa las filas de datos, una fila por linea, con y al final.");
            return CalculationResult<IReadOnlyList<IReadOnlyList<double>>>.Failure(errors);
        }

        var lines = raw
            .Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => line.Length > 0)
            .ToList();

        if (lines.Count == 0)
        {
            AddError(errors, fieldLabel, "Ingresa las filas de datos, una fila por linea, con y al final.");
            return CalculationResult<IReadOnlyList<IReadOnlyList<double>>>.Failure(errors);
        }

        var expectedWidth = 0;
        var rows = new List<IReadOnlyList<double>>(lines.Count);

        foreach (var (line, index) in lines.Select((line, index) => (line, index)))
        {
            var tokens = line
                .Split([',', ';', '\t', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();
            var rowNumber = index + 1;

            if (expectedWidth == 0)
            {
                if (tokens.Count < minCols || tokens.Count > maxCols)
                {
                    AddError(errors, fieldLabel, $"Linea {rowNumber}: se esperaban entre {minCols} y {maxCols} columnas, hay {tokens.Count}.");
                    continue;
                }

                expectedWidth = tokens.Count;
            }
            else if (tokens.Count != expectedWidth)
            {
                AddError(errors, fieldLabel, $"Linea {rowNumber}: se esperaban {expectedWidth} columnas, hay {tokens.Count}.");
                continue;
            }

            var parsedRow = ParseRowTokens(tokens, fieldLabel, $"Linea {rowNumber}:", errors);
            if (parsedRow != null)
            {
                rows.Add(parsedRow);
            }
        }

        if (errors.Count > 0)
        {
            return CalculationResult<IReadOnlyList<IReadOnlyList<double>>>.Failure(errors);
        }

        return CalculationResult<IReadOnlyList<IReadOnlyList<double>>>.Success(rows);
    }

    // Grupos para ANOVA: una linea por grupo; descarta lineas en blanco.
    public static CalculationResult<IReadOnlyList<IReadOnlyList<double>>> TryParseGroups(
        string raw,
        string fieldLabel,
        int minPerGroup = 2,
        int maxGroups = 8)
    {
        var errors = new Dictionary<string, List<string>>();

        if (string.IsNullOrWhiteSpace(raw))
        {
            AddError(errors, fieldLabel, "Ingresa los grupos de datos, una linea por grupo.");
            return CalculationResult<IReadOnlyList<IReadOnlyList<double>>>.Failure(errors);
        }

        var lines = raw
            .Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .ToList();

        if (lines.Count == 0)
        {
            AddError(errors, fieldLabel, "Ingresa los grupos de datos, una linea por grupo.");
            return CalculationResult<IReadOnlyList<IReadOnlyList<double>>>.Failure(errors);
        }

        if (lines.Count > maxGroups)
        {
            AddError(errors, fieldLabel, $"Se permiten hasta {maxGroups} grupos, y hay {lines.Count}.");
            return CalculationResult<IReadOnlyList<IReadOnlyList<double>>>.Failure(errors);
        }

        var groups = new List<IReadOnlyList<double>>(lines.Count);

        foreach (var (line, index) in lines.Select((line, index) => (line, index)))
        {
            var groupNumber = index + 1;
            var tokens = line
                .Split([',', ';', '\t', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();

            if (tokens.Count == 0)
            {
                AddError(errors, fieldLabel, $"Grupo {groupNumber}: la linea esta vacia.");
                continue;
            }

            if (tokens.Count < minPerGroup)
            {
                AddError(errors, fieldLabel, $"Grupo {groupNumber}: ingresa al menos {minPerGroup} observaciones.");
                continue;
            }

            var parsedRow = ParseRowTokens(tokens, fieldLabel, $"Grupo {groupNumber}:", errors);
            if (parsedRow != null)
            {
                groups.Add(parsedRow);
            }
        }

        if (errors.Count > 0)
        {
            return CalculationResult<IReadOnlyList<IReadOnlyList<double>>>.Failure(errors);
        }

        return CalculationResult<IReadOnlyList<IReadOnlyList<double>>>.Success(groups);
    }

    // Parsea los tokens de una fila o grupo con mensajes numerados; null cuando hubo errores.
    private static double[]? ParseRowTokens(
        List<string> tokens,
        string fieldLabel,
        string numberedPrefix,
        Dictionary<string, List<string>> errors)
    {
        var values = new List<double>(tokens.Count);

        foreach (var token in tokens)
        {
            if (!TryParseValue(token, out var value))
            {
                AddError(errors, fieldLabel, $"{numberedPrefix} el valor '{token}' no es un numero.");
                continue;
            }

            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                AddError(errors, fieldLabel, $"{numberedPrefix} el valor '{token}' no es un numero finito.");
                continue;
            }

            values.Add(value);
        }

        return values.Count == tokens.Count ? values.ToArray() : null;
    }

    // Parseo invariant-first con fallback a la cultura actual, igual que TryParseList.
    private static bool TryParseValue(string token, out double value)
    {
        if (double.TryParse(token, NumberStyles.Float | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var invariantValue))
        {
            value = invariantValue;
            return true;
        }

        if (double.TryParse(token, NumberStyles.Float | NumberStyles.AllowLeadingSign, CultureInfo.CurrentCulture, out var currentCultureValue))
        {
            value = currentCultureValue;
            return true;
        }

        value = 0d;
        return false;
    }

    private static void AddError(Dictionary<string, List<string>> errors, string key, string message)
    {
        if (!errors.TryGetValue(key, out var messages))
        {
            messages = [];
            errors[key] = messages;
        }

        messages.Add(message);
    }
}
