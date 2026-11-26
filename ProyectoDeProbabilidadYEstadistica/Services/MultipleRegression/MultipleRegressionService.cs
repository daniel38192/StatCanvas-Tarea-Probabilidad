using System.Globalization;
using ProyectoDeProbabilidadYEstadistica.Models;
using ProyectoDeProbabilidadYEstadistica.Services.Shared;

namespace ProyectoDeProbabilidadYEstadistica.Services.MultipleRegression;

// Regresion lineal multiple por minimos cuadrados: una fila por observacion
// con columnas x1..xk,y parseada por el SampleTextParser compartido (la
// variable respuesta y siempre es la ultima columna; hasta 4 predictores).
// Alpha y el vector a predecir se enlazan como strings (politica
// anti-cultura) y se parsean aqui: invariant-first con fallback a la cultura
// actual. Los errores se keyean con los nombres de propiedad del
// InputViewModel.
//
// El sistema normal se resuelve por Gauss-Jordan con pivoteo parcial sobre
// el bloque aumentado [X'X | X'y | I]: al terminar, el bloque izquierdo es
// la identidad, el bloque medio es beta-hat y el bloque derecho es la
// inversa completa de X'X, de donde salen las diagonales djj para
// se(bj) = s * sqrt(djj). La singularidad se detecta por un umbral relativo
// a la magnitud original de X'X y permutando SOLO filas (el orden de las
// columnas es el del modelo, no se intercambian).
public class MultipleRegressionService : IMultipleRegressionService
{
    private const string RejectPerfectFitConclusion = "Se rechaza H0: al menos un coeficiente es distinto de cero (ajuste perfecto).";
    private const string RejectConclusion = "Se rechaza H0: al menos un coeficiente es distinto de cero.";
    private const string NoRejectConclusion = "No se rechaza H0.";
    private const string PerfectFitNote = "SSE = 0: el ajuste es exacto y no hay incertidumbre residual; F no tiene sentido y los valores que no aplican se muestran con guion.";
    private const string ExtrapolationNote = "Advertencia: hay predictores fuera del rango observado de datos. Verifica la validez del ajuste fuera de ese rango.";
    private const double PerfectFitRelativeTolerance = 1e-12d;
    private const double ZeroVariationRelativeTolerance = 1e-12d;
    private const double SingularRelativeThreshold = 1e-10d;

    public CalculationResult<IReadOnlyList<IReadOnlyList<double>>> TryParseDataset(string rawDataset)
    {
        return SampleTextParser.TryParseGrid(rawDataset, nameof(MultipleRegressionInputViewModel.RawDataset), minCols: 2, maxCols: 5);
    }

    public CalculationResult<MultipleRegressionResultViewModel> TryCalculate(MultipleRegressionCalculationRequest request)
    {
        var errors = new Dictionary<string, List<string>>();
        var rows = request.Rows ?? [];

        // Sin filas no hay grados de libertad: mismo mensaje del parser.
        if (rows.Count == 0)
        {
            AddError(errors, nameof(MultipleRegressionInputViewModel.RawDataset), "Ingresa las filas de datos, una fila por linea, con y al final.");
            return CalculationResult<MultipleRegressionResultViewModel>.Failure(errors);
        }

        // Todas las filas comparten ancho por contrato del parser; el numero
        // de predictores k es las columnas - 1 (la ultima columna es y).
        var predictorCount = rows[0].Count - 1;

        if (!TryParseAlpha(request.Alpha, out var alpha))
        {
            AddError(errors, nameof(request.Alpha), "Ingresa un alpha valido entre 0 y 1.");
        }

        // Vector a predecir: opcional; con texto no vacio exige exactamente k
        // valores finitos. Los errores del parser propagan la misma clave.
        var rawXToPredict = request.XToPredict?.Trim() ?? string.Empty;
        IReadOnlyList<double> xToPredict = [];
        var hasPrediction = false;

        if (rawXToPredict.Length > 0)
        {
            var parsedVector = SampleTextParser.TryParseList(rawXToPredict, nameof(MultipleRegressionInputViewModel.XToPredict));
            if (!parsedVector.Succeeded)
            {
                foreach (var message in parsedVector.Errors[nameof(MultipleRegressionInputViewModel.XToPredict)])
                {
                    AddError(errors, nameof(MultipleRegressionInputViewModel.XToPredict), message);
                }
            }
            else if (parsedVector.Value!.Any(value => !double.IsFinite(value)))
            {
                AddError(errors, nameof(MultipleRegressionInputViewModel.XToPredict), "Ingresa numeros finitos en los valores de predictores.");
            }
            else if (parsedVector.Value!.Count != predictorCount)
            {
                AddError(errors, nameof(MultipleRegressionInputViewModel.XToPredict), $"Ingresa {predictorCount} valores de predictores separados por coma.");
            }
            else
            {
                hasPrediction = true;
                xToPredict = parsedVector.Value;
            }
        }

        // Grados de libertad del error: n - k - 1 >= 1 equivale a n >= k + 2.
        if (rows.Count < predictorCount + 2)
        {
            AddError(errors, nameof(MultipleRegressionInputViewModel.RawDataset), $"Ingresa al menos {predictorCount + 2} filas para estimar {predictorCount} predictores.");
        }

        if (errors.Count > 0)
        {
            return CalculationResult<MultipleRegressionResultViewModel>.Failure(errors);
        }

        if (HasNoYVariation(errors, rows, predictorCount))
        {
            return CalculationResult<MultipleRegressionResultViewModel>.Failure(errors);
        }

        return Solve(rows, predictorCount, alpha, hasPrediction, xToPredict);
    }

    // SSTO = 0 (todas las y iguales en punto flotante): sin variacion que
    // explicar y por tanto sin SSTO para el R2. Umbral relativo a la escala
    // de los datos, igual que el modulo de regresion simple.
    private static bool HasNoYVariation(
        Dictionary<string, List<string>> errors,
        IReadOnlyList<IReadOnlyList<double>> rows,
        int predictorCount)
    {
        var ys = ExtractYs(rows, predictorCount);
        var meanY = ys.Average();
        var sumOfSquaresY = 0d;
        var squaredSumY = 0d;

        foreach (var y in ys)
        {
            sumOfSquaresY += (y - meanY) * (y - meanY);
            squaredSumY += y * y;
        }

        if (sumOfSquaresY <= ZeroVariationRelativeTolerance * Math.Max(1d, squaredSumY))
        {
            AddError(errors, nameof(MultipleRegressionInputViewModel.RawDataset), "Los valores de y necesitan variacion para calcular la regresion.");
            return true;
        }

        return false;
    }

    private static CalculationResult<MultipleRegressionResultViewModel> Solve(
        IReadOnlyList<IReadOnlyList<double>> rows,
        int predictorCount,
        double alpha,
        bool hasPrediction,
        IReadOnlyList<double> xToPredict)
    {
        var rowCount = rows.Count;
        var ys = ExtractYs(rows, predictorCount);

        // Matriz de diseno X (n x (k+1)): columna de unos para el intercepto
        // mas las columnas x1..xk de la izquierda de las filas parseadas.
        var design = new double[rowCount, predictorCount + 1];

        for (var row = 0; row < rowCount; row++)
        {
            design[row, 0] = 1d;

            for (var column = 1; column <= predictorCount; column++)
            {
                design[row, column] = rows[row][column - 1];
            }
        }

        // Sistema normal: A = X'X ((k+1)x(k+1)) simetrica, b = X'y.
        var parameterCount = predictorCount + 1;
        var crossProduct = new double[parameterCount, parameterCount];
        var crossVector = new double[parameterCount];

        for (var row = 0; row < rowCount; row++)
        {
            for (var i = 0; i < parameterCount; i++)
            {
                crossVector[i] += design[row, i] * ys[row];

                for (var j = 0; j < parameterCount; j++)
                {
                    crossProduct[i, j] += design[row, i] * design[row, j];
                }
            }
        }

        if (!TrySolveNormalEquations(crossProduct, crossVector, out var solution, out var singularColumn))
        {
            var singularErrors = new Dictionary<string, List<string>>();
            AddError(singularErrors, nameof(MultipleRegressionInputViewModel.RawDataset), $"Se detecto colinealidad: {singularColumn} es una combinacion lineal de otros predictores.");
            return CalculationResult<MultipleRegressionResultViewModel>.Failure(singularErrors);
        }

        var beta = solution!.Beta;
        var inverse = solution.Inverse;

        // Residuales e_i = y_i - y-hat_i sobre la misma matriz de diseno.
        var residuals = new double[rowCount];
        var sumOfSquaresTotal = 0d;
        var meanY = ys.Average();

        for (var row = 0; row < rowCount; row++)
        {
            var fitted = beta[0];

            for (var j = 1; j <= predictorCount; j++)
            {
                fitted += beta[j] * design[row, j];
            }

            residuals[row] = ys[row] - fitted;
            sumOfSquaresTotal += (ys[row] - meanY) * (ys[row] - meanY);
        }

        var sumOfSquaresError = 0d;

        foreach (var residual in residuals)
        {
            sumOfSquaresError += residual * residual;
        }

        // Ajuste perfecto por umbral relativo a SSTO: sin incertidumbre
        // residual, se/t/p-value no aplican y F es infinito (rama docente).
        var isPerfectFit = sumOfSquaresError <= PerfectFitRelativeTolerance * sumOfSquaresTotal;

        if (isPerfectFit)
        {
            sumOfSquaresError = 0d;
        }

        var sumOfSquaresRegression = Math.Max(sumOfSquaresTotal - sumOfSquaresError, 0d);   // SSR = SSTO - SSE
        var degreesOfFreedomError = rowCount - predictorCount - 1;                          // n - k - 1
        var meanSquareError = sumOfSquaresError / degreesOfFreedomError;                    // s^2 = SSE / (n - k - 1)
        var residualStandardDeviation = Math.Sqrt(meanSquareError);                         // s
        var coefficientOfDetermination = sumOfSquaresRegression / sumOfSquaresTotal;        // R2 = SSR / SSTO
        var adjustedCoefficientOfDetermination =
            1d - ((1d - coefficientOfDetermination) * (rowCount - 1) / degreesOfFreedomError);   // R2aj

        var coefficients = BuildCoefficientRows(beta, inverse, residualStandardDeviation, alpha, degreesOfFreedomError, isPerfectFit);

        double fStatistic;
        double? pValue;
        string fText;
        string pValueText;
        string conclusion;

        if (isPerfectFit)
        {
            fStatistic = double.PositiveInfinity;
            pValue = null;
            fText = "∞";
            pValueText = NotApplicableText;
            conclusion = RejectPerfectFitConclusion;
        }
        else
        {
            fStatistic = (sumOfSquaresRegression / predictorCount) / meanSquareError;   // F = (SSR/k) / (SSE/(n-k-1))
            pValue = FUpperTail(fStatistic, predictorCount, degreesOfFreedomError);     // cola derecha directa, nunca 1 - FCdf
            fText = fStatistic.ToString("0.###", CultureInfo.InvariantCulture);
            pValueText = FormatPValue(pValue.Value);
            conclusion = pValue.Value <= alpha ? RejectConclusion : NoRejectConclusion;
        }

        var equation = BuildEquation(beta);

        return CalculationResult<MultipleRegressionResultViewModel>.Success(new MultipleRegressionResultViewModel
        {
            Alpha = alpha,
            ConfidenceText = BuildConfidenceText(alpha),
            RowCount = rowCount,
            PredictorCount = predictorCount,
            DegreesOfFreedomError = degreesOfFreedomError,
            MeanY = meanY,
            SumOfSquaresRegression = sumOfSquaresRegression,
            SumOfSquaresError = sumOfSquaresError,
            SumOfSquaresTotal = sumOfSquaresTotal,
            CoefficientOfDetermination = coefficientOfDetermination,
            AdjustedCoefficientOfDetermination = adjustedCoefficientOfDetermination,
            MeanSquareError = meanSquareError,
            ResidualStandardDeviation = residualStandardDeviation,
            FStatistic = fStatistic,
            FStatisticText = fText,
            PValue = pValue,
            PValueText = pValueText,
            CriticalValue = isPerfectFit ? null : StatMath.InverseStudentTCdf(1d - (alpha / 2d), degreesOfFreedomError),
            IsPerfectFit = isPerfectFit,
            PerfectFitNote = isPerfectFit ? PerfectFitNote : string.Empty,
            Conclusion = conclusion,
            Equation = equation,
            Coefficients = coefficients,
            SourceRows = BuildSourceRows(sumOfSquaresRegression, sumOfSquaresError, sumOfSquaresTotal, meanSquareError, predictorCount, degreesOfFreedomError, rowCount),
            Prediction = BuildPrediction(hasPrediction, xToPredict, beta, rows, predictorCount, isPerfectFit)
        });
    }

    private static double[] ExtractYs(IReadOnlyList<IReadOnlyList<double>> rows, int predictorCount)
    {
        return rows.Select(row => row[predictorCount]).ToArray();
    }

    private static List<MultipleRegressionCoefficientViewModel> BuildCoefficientRows(
        IReadOnlyList<double> beta,
        double[,] inverse,
        double residualStandardDeviation,
        double alpha,
        int degreesOfFreedomError,
        bool isPerfectFit)
    {
        if (isPerfectFit)
        {
            return Enumerable.Range(0, beta.Count)
                .Select(index => new MultipleRegressionCoefficientViewModel
                {
                    Name = BuildCoefficientName(index),
                    Estimate = beta[index],
                    LowerBound = beta[index],
                    UpperBound = beta[index],
                    EstimateText = FormatValue(beta[index]),
                    StandardErrorText = NotApplicableText,
                    TStatisticText = NotApplicableText,
                    PValueText = NotApplicableText,
                    IntervalText = BuildIntervalText(beta[index], beta[index]),
                    ConclusionText = NotApplicableText
                })
                .ToList();
        }

        var criticalValue = StatMath.InverseStudentTCdf(1d - (alpha / 2d), degreesOfFreedomError);
        var coefficients = new List<MultipleRegressionCoefficientViewModel>(beta.Count);

        for (var index = 0; index < beta.Count; index++)
        {
            // se(bj) = s * sqrt([(X'X)^-1]jj): la diagonal sale del bloque
            // identidad del mismo recorrido de Gauss-Jordan.
            var standardError = residualStandardDeviation * Math.Sqrt(inverse[index, index]);
            var tStatistic = beta[index] / standardError;
            var pValue = TwoSidedPValue(tStatistic, degreesOfFreedomError);
            var lowerBound = beta[index] - (criticalValue * standardError);
            var upperBound = beta[index] + (criticalValue * standardError);

            coefficients.Add(new MultipleRegressionCoefficientViewModel
            {
                Name = BuildCoefficientName(index),
                Estimate = beta[index],
                StandardError = standardError,
                TStatistic = tStatistic,
                PValue = pValue,
                LowerBound = lowerBound,
                UpperBound = upperBound,
                EstimateText = FormatValue(beta[index]),
                StandardErrorText = FormatValue(standardError),
                TStatisticText = FormatValue(tStatistic),
                PValueText = FormatPValue(pValue),
                IntervalText = BuildIntervalText(lowerBound, upperBound),
                ConclusionText = pValue <= alpha
                    ? $"Se rechaza H0 para {BuildCoefficientName(index)}"
                    : $"No se rechaza H0 para {BuildCoefficientName(index)}"
            });
        }

        return coefficients;
    }

    private static string BuildCoefficientName(int index)
    {
        return index == 0 ? "b0 (Intercepto)" : $"b{index}";
    }

    // Tabla de fuentes estilo ANOVA del modulo hermano: SSR (df k),
    // SSE (df n-k-1) y SSTO (df n-1). En el ajuste perfecto el promedio del
    // error es 0.
    private static List<SimpleRegressionSourceRowViewModel> BuildSourceRows(
        double sumOfSquaresRegression,
        double sumOfSquaresError,
        double sumOfSquaresTotal,
        double meanSquareError,
        int predictorCount,
        int degreesOfFreedomError,
        int rowCount)
    {
        return
        [
            new SimpleRegressionSourceRowViewModel
            {
                Source = "Regresion",
                SumOfSquares = FormatValue(sumOfSquaresRegression),
                DegreesOfFreedom = predictorCount.ToString(CultureInfo.InvariantCulture),
                MeanSquare = FormatValue(sumOfSquaresRegression / predictorCount)
            },
            new SimpleRegressionSourceRowViewModel
            {
                Source = "Error",
                SumOfSquares = FormatValue(sumOfSquaresError),
                DegreesOfFreedom = degreesOfFreedomError.ToString(CultureInfo.InvariantCulture),
                MeanSquare = FormatValue(meanSquareError)
            },
            new SimpleRegressionSourceRowViewModel
            {
                Source = "Total",
                SumOfSquares = FormatValue(sumOfSquaresTotal),
                DegreesOfFreedom = (rowCount - 1).ToString(CultureInfo.InvariantCulture),
                MeanSquare = NotApplicableText
            }
        ];
    }

    // Prediccion puntual y-hat(x0) = b0 + sum bj * xj; solo el valor ajustado
    // (los intervalos quedan aplazados en el plan v2). La advertencia de
    // extrapolacion se emite cuando algun predictor cae fuera de su rango
    // observado; en el ajuste perfecto la superficie es exacta y no se emite.
    private static MultipleRegressionPredictionViewModel? BuildPrediction(
        bool hasPrediction,
        IReadOnlyList<double> xToPredict,
        IReadOnlyList<double> beta,
        IReadOnlyList<IReadOnlyList<double>> rows,
        int predictorCount,
        bool isPerfectFit)
    {
        if (!hasPrediction)
        {
            return null;
        }

        var fittedValue = beta[0];

        for (var index = 0; index < predictorCount; index++)
        {
            fittedValue += beta[index + 1] * xToPredict[index];
        }

        var isExtrapolation = false;

        if (!isPerfectFit)
        {
            for (var index = 0; index < predictorCount && !isExtrapolation; index++)
            {
                var observed = rows.Select(row => row[index]).ToArray();
                isExtrapolation = xToPredict[index] < observed.Min() || xToPredict[index] > observed.Max();
            }
        }

        return new MultipleRegressionPredictionViewModel
        {
            XToPredictText = string.Join(", ", xToPredict.Select(value => FormatValue(value))),
            FittedValue = fittedValue,
            FittedValueText = FormatValue(fittedValue),
            IsExtrapolation = isExtrapolation,
            ExtrapolationNote = isExtrapolation ? ExtrapolationNote : string.Empty
        };
    }

    // Ecuacion con signos dinamicos por termino: b0 en linea y luego
    // "+ bj xj" / "- |bj| xj" segun el signo de cada coeficiente.
    private static string BuildEquation(IReadOnlyList<double> beta)
    {
        var equation = $"y-hat = {FormatValue(beta[0])}";

        for (var index = 1; index < beta.Count; index++)
        {
            equation += beta[index] < 0d
                ? $" - {FormatValue(Math.Abs(beta[index]))} x{index}"
                : $" + {FormatValue(beta[index])} x{index}";
        }

        return equation;
    }

    // p-value bilateral con la t de Student compartida: 2 * min(F(t), 1 - F(t)).
    private static double TwoSidedPValue(double tStatistic, int degreesOfFreedom)
    {
        var cumulative = StudentTCdf(tStatistic, degreesOfFreedom);
        return 2d * Math.Min(cumulative, 1d - cumulative);
    }

    // En el sistema normal el orden de las columnas es el del modelo: solo
    // se permutan filas (pivoteo parcial), nunca columnas.
    // Nombre de la columna responsable de la singularidad: j = 0 es la
    // columna de unos (intercepto); j >= 1 es el predictor xj.
    private static string NameForColumn(int column)
    {
        return column == 0 ? "el intercepto" : $"x{column}";
    }

    // Parseo de alpha con politica anti-cultura (invariant-first con fallback
    // a la cultura actual); requiere un valor estrictamente entre 0 y 1.
    private static bool TryParseAlpha(string? raw, out double value)
    {
        value = 0d;
        var token = raw?.Trim() ?? string.Empty;

        if (token.Length == 0)
        {
            return false;
        }

        if (!double.TryParse(token, NumberStyles.Float | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var invariantValue)
            && !double.TryParse(token, NumberStyles.Float | NumberStyles.AllowLeadingSign, CultureInfo.CurrentCulture, out invariantValue))
        {
            return false;
        }

        if (!double.IsFinite(invariantValue) || invariantValue <= 0d || invariantValue >= 1d)
        {
            return false;
        }

        value = invariantValue;
        return true;
    }

    private static string BuildConfidenceText(double alpha)
    {
        return (100d * (1d - alpha)).ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string BuildIntervalText(double lower, double upper)
    {
        return $"[{FormatValue(lower)}, {FormatValue(upper)}]";
    }

    private const string NotApplicableText = "—";

    private static string FormatValue(double value)
    {
        return value.ToString("0.####", CultureInfo.InvariantCulture);
    }

    // p < 1e-4 en notacion cientifica; nunca desplegar "0.000000" para un
    // p-value pequeno (mismo criterio que ANOVA).
    private static string FormatPValue(double pValue)
    {
        return pValue < 1e-4
            ? pValue.ToString("0.####E0", CultureInfo.InvariantCulture)
            : pValue.ToString("0.####", CultureInfo.InvariantCulture);
    }

    // Delegacion: la implementacion vive en StatMath (material compartido).
    private static double StudentTCdf(double t, int degreesOfFreedom) => StatMath.StudentTCdf(t, degreesOfFreedom);

    private static double FUpperTail(double f, int d1, int d2) => StatMath.FUpperTail(f, d1, d2);

    private static void AddError(Dictionary<string, List<string>> errors, string key, string message)
    {
        if (!errors.TryGetValue(key, out var messages))
        {
            messages = [];
            errors[key] = messages;
        }

        messages.Add(message);
    }

    // Resuelve el sistema normal por Gauss-Jordan con pivoteo parcial sobre
    // el bloque aumentado [A | b | I]. Razonamiento:
    //
    // 1. A es simetrica (X'X). Se arma un arreglo de p filas por
    //    (p + 1 + p) columnas: A | b | identidad de orden p.
    // 2. Para cada columna j (0..p-1) se elige como pivote la fila con mayor
    //    valor absoluto en la columna j entre las filas j..p-1 (pivoteo
    //    parcial; solo se intercambian filas para no alterar el orden de los
    //    predictores). Si el mejor pivote absoluto queda bajo el umbral
    //    relativo 1e-10 * max|A|, esa columna no puede discriminarse de una
    //    combinacion lineal de las otras y el sistema es singular.
    // 3. Se normaliza la fila pivote (divide por el pivote) y se elimina la
    //    columna j de TODAS las demas filas (arriba y abajo).
    // 4. Al terminar: A queda reducida a la identidad; la columna p contiene
    //    beta-hat = A^-1 b y el bloque derecho contiene A^-1 completa, asi no
    //    hace falta ninguna inversion adicional para las diagonales djj.
    //
    // Devuelve false con singularColumn = "el intercepto" o "x{j}" si A es
    // singular; true con la solucion en otro caso.
    public static bool TrySolveNormalEquations(double[,] crossProduct, double[] crossVector, out NormalEquationSolution? solution, out string singularColumn)
    {
        solution = null;
        singularColumn = string.Empty;

        var parameterCount = crossVector.Length;

        if (crossProduct.GetLength(0) != parameterCount || crossProduct.GetLength(1) != parameterCount)
        {
            throw new ArgumentOutOfRangeException(nameof(crossProduct), "The cross-product matrix must be square with the same order as the cross vector.");
        }

        var totalWidth = parameterCount + 1 + parameterCount;
        var work = new double[parameterCount, totalWidth];
        var maxAbsOriginal = 0d;

        for (var row = 0; row < parameterCount; row++)
        {
            for (var column = 0; column < parameterCount; column++)
            {
                work[row, column] = crossProduct[row, column];
                maxAbsOriginal = Math.Max(maxAbsOriginal, Math.Abs(crossProduct[row, column]));
            }

            work[row, parameterCount] = crossVector[row];
            work[row, parameterCount + 1 + row] = 1d;
        }

        // Matriz identicamente nula: no hay pivote posible en ninguna
        // columna y el umbral relativo tambien lo seria.
        if (maxAbsOriginal <= 0d)
        {
            singularColumn = NameForColumn(0);
            return false;
        }

        var pivotThreshold = SingularRelativeThreshold * maxAbsOriginal;

        for (var column = 0; column < parameterCount; column++)
        {
            var pivotRow = column;
            var pivotAbs = Math.Abs(work[column, column]);

            for (var row = column + 1; row < parameterCount; row++)
            {
                var candidateAbs = Math.Abs(work[row, column]);

                if (candidateAbs > pivotAbs)
                {
                    pivotAbs = candidateAbs;
                    pivotRow = row;
                }
            }

            if (pivotAbs < pivotThreshold)
            {
                singularColumn = NameForColumn(column);
                return false;
            }

            if (pivotRow != column)
            {
                SwapRows(work, pivotRow, column);
            }

            var pivotValue = work[column, column];

            for (var c = column; c < totalWidth; c++)
            {
                work[column, c] /= pivotValue;
            }

            for (var row = 0; row < parameterCount; row++)
            {
                if (row == column)
                {
                    continue;
                }

                var factor = work[row, column];

                if (factor == 0d)
                {
                    continue;
                }

                for (var c = column; c < totalWidth; c++)
                {
                    work[row, c] -= factor * work[column, c];
                }
            }
        }

        var beta = new double[parameterCount];
        var inverse = new double[parameterCount, parameterCount];

        for (var row = 0; row < parameterCount; row++)
        {
            beta[row] = work[row, parameterCount];

            for (var column = 0; column < parameterCount; column++)
            {
                inverse[row, column] = work[row, parameterCount + 1 + column];
            }
        }

        solution = new NormalEquationSolution(beta, inverse);
        return true;
    }

    // Permuta dos filas completas del bloque aumentado.
    private static void SwapRows(double[,] matrix, int firstRow, int secondRow)
    {
        var width = matrix.GetLength(1);

        for (var column = 0; column < width; column++)
        {
            (matrix[firstRow, column], matrix[secondRow, column]) = (matrix[secondRow, column], matrix[firstRow, column]);
        }
    }
}
