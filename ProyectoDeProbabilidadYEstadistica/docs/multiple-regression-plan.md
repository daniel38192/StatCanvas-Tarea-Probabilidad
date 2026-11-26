# Plan de implementacion: Regresion lineal multiple (modulo MultipleRegression)

Documento retrospectivo del sprint v2: describe lo IMPLEMENTADO y verificado (no lo previsto). Referencias: `docs/plan-implementacion-v2.md` (Paso 4), `docs/t-student-plan.md` (estilo).

## Objetivo

Modulo MVC para una regresion lineal multiple por minimos cuadrados con hasta 4 predictores:

- resolver el sistema normal (X'X) beta = X'y con un solucionador propio que entrega beta-hat Y la inversa completa de (X'X) en un unico recorrido,
- dar el diagnostico completo: se(bj), t y p-value por coeficiente con IC, F global de los predictores, R^2, R^2 ajustado, s, tabla de fuentes,
- detectar colinealidad con un mensaje concreto (que columna es combinacion lineal de las otras),
- prediccion puntual y-hat(x0) con advertencia de extrapolacion.

Sin SVG por decision del paso 4 (scatter y-hat vs y quedo aplazado; los resultados son tabla + texto).

## Estructura

Patron MVC del proyecto:

- `Controllers/MultipleRegression/MultipleRegressionController.cs`
- `Models/MultipleRegression/MultipleRegressionInputViewModel.cs`
- `Models/MultipleRegression/MultipleRegressionCalculationRequest.cs`
- `Models/MultipleRegression/MultipleRegressionResultViewModel.cs`
- `Models/MultipleRegression/MultipleRegressionCoefficientViewModel.cs`
- `Models/MultipleRegression/MultipleRegressionPredictionViewModel.cs`
- `Services/MultipleRegression/IMultipleRegressionService.cs`
- `Services/MultipleRegression/MultipleRegressionService.cs`
- `Services/MultipleRegression/NormalEquationSolution.cs`
- `Views/MultipleRegression/Index.cshtml`
- `Views/MultipleRegression/Result.cshtml`

Registrado como singleton en `Program.cs`: `builder.Services.AddSingleton<IMultipleRegressionService, MultipleRegressionService>();`

## Alcance tecnico

### 1. Entrada (contrato del parser compartido)

- `RawDataset`: una fila por observacion, `SampleTextParser.TryParseGrid(rawDataset, "RawDataset", minCols: 2, maxCols: 5)` -> k = columnas - 1 <= 4 predictores; la variable respuesta y SIEMPRE es la ULTIMA columna. errores con numero de linea ("Linea 2: se esperaban 2 columnas, hay 3.", "Linea 2: el valor 'abc' no es un numero.", "Linea 1: se esperaban entre 2 y 5 columnas, hay 6.").
- `Alpha` (`<select>` 0.05/0.10/0.15): string con `TryParseAlpha` propio (invariant-first con fallback, estricto en (0,1)): "Ingresa un alpha valido entre 0 y 1."
- `XToPredict`: vector opcional via `TryParseList`; si llega texto NO vacio exige exactamente k valores finitos ("Ingresa numeros finitos en los valores de predictores." / "Ingresa {k} valores de predictores separados por coma.").

### 2. Validaciones de los datos

- Sin filas: "Ingresa las filas de datos, una fila por linea, con y al final."
- Filas suficientes: el error dfE = n - k - 1 >= 1 equivale a `n >= k + 2`; si no: "Ingresa al menos {k+2} filas para estimar {k} predictores."
- Variacion en y con umbral relativo 1e-12 (igual criterio que regresion simple): "Los valores de y necesitan variacion para calcular la regresion."

### 3. Solucionador (corazon del modulo)

`MultipleRegressionService.TrySolveNormalEquations(A, b, out solution, out singularColumn)`, publico para que los tests lo ejerciten directo:

- Matriz de diseno `X` (n x (k+1)): columna de unos + x1..xk; `A = X'X` simetrica ((k+1)x(k+1)) y `b = X'y`.
- Gauss-Jordan con PIVOTEO PARCIAL sobre el bloque aumentado `[A | b | I]` de ancho `p + 1 + p`: al terminar, el bloque izquierdo es la identidad, el bloque medio es `beta-hat = (X'X)^-1 X'y` y el bloque derecho es la INVERSA COMPLETA de (X'X), sin recorrido adicional. De la inversa salen las diagonales `djj`.
- Solo se permutan FILAS (el orden de columnas es el del modelo).
- Singularidad por umbral RELATIVO: pivote absoluto menor que `1e-10 * max|A|` (con A identicamente nula reporta singularidad desde el arranque). La columna responsable se nombra "el intercepto" (j = 0) o `x{j}` (j >= 1) y llega al mensaje del servicio.
- Devolucion tipada: record `NormalEquationSolution(double[] Beta, double[,] Inverse)` con beta-hat y la inversa.

Colinealidad -> failure limpia (no excepcion en pantalla): "Se detecto colinealidad: {columna} es una combinacion lineal de otros predictores." (ej. "Se detecto colinealidad: x3 es una combinacion lineal de otros predictores.").

### 4. Diagnostico

- Residuos `e_i = y_i - y-hat_i` sobre la misma matriz de diseno; `SSE = sum e^2`; `SSTO`; `SSR = max(SSTO - SSE, 0)`.
- `dfE = n - k - 1`; `s^2 = SSE/dfE`; `s = sqrt(s^2)`.
- `R^2 = SSR/SSTO`; `R^2 aj = 1 - (1 - R^2)(n - 1)/dfE`.
- Por coeficiente (`b0 (Intercepto)`, `b1`, ...): `se(bj) = s * sqrt(djj)` con djj del bloque derecho; `t = bj/se(bj)`; p bilateral `2 * min(F, 1-F)` con `StudentTCdf`; IC `bj ± tcrit * se(bj)` con `tcrit = InverseStudentTCdf(1 - alpha/2, dfE)`; conclusion "Se rechaza H0 para {nombre}" / "No se rechaza H0 para {nombre}".
- `F global = (SSR/k) / (SSE/dfE)`; `p_F = FUpperTail(F, k, dfE)` — cola derecha DIRECTA de StatMath (la del ANOVA), nunca `1 - FCdf`.
- Conclusion global por `p_F <= alpha`: "Se rechaza H0: al menos un coeficiente es distinto de cero." / "No se rechaza H0." (en el ajuste perfecto se usa la variante con sufijo).
- Ecuacion con signo dinamico por termino: "y-hat = b0 + b1 x1 - b2 x2" con valor absoluto en los negativos.
- Tabla de fuentes estilo ANOVA del modulo hermano: Regresion (df k), Error (df n-k-1), Total (df n-1).

### 5. Ajuste perfecto (rama docente)

Umbral relativo `SSE <= 1e-12 * SSTO` (SSE se Normaliza a 0):

- `se/t/p-value/critico` null y con guion; intervalos colapsados a la estimacion ("[3, 3]" etc.).
- `F = +inf` con texto "∞" y `p_F` null con texto "—"; la nota explica "SSE = 0: el ajuste es exacto y no hay incertidumbre residual; F no tiene sentido y los valores que no aplican se muestran con guion."
- Conclusion: "Se rechaza H0: al menos un coeficiente es distinto de cero (ajuste perfecto)."
- En la prediccion no se emite la advertencia de extrapolacion (la superficie es exacta).

### 6. Prediccion puntual

- `y-hat(x0) = b0 + sum bj * xj` PUNTO (sin intervalos: aplazado en el plan v2, ver notas).
- Advertencia de extrapolacion si ALGUN predictor cae fuera de su rango observado: "Advertencia: hay predictores fuera del rango observado de datos. Verifica la validez del ajuste fuera de ese rango."

### 7. Integracion

- `_Layout.cshtml`: entrada "Regresion multiple"; `isToolsSection` incluye `MultipleRegression`.
- `Views/Home/Index.cshtml`: tarjeta "Regresion multiple"; chip queda "10 modulos" (todas las herramientas en el dropdown).

## Cambios por archivo

### Nuevos

- `Controllers/MultipleRegression/MultipleRegressionController.cs`: `Index`/`Calculate` (POST con antiforgery), parseo y calculo en fases separadas con errores a `ModelState`.
- `Models/MultipleRegression/*.cs` (5 archivos): input (RawDataset/Alpha/XToPredict strings), request, resultado (X'X analitica oculta, `IsPerfectFit`, textos de pantalla), filas de coeficientes y vista de prediccion.
- `Services/MultipleRegression/IMultipleRegressionService.cs`
- `Services/MultipleRegression/MultipleRegressionService.cs` (validaciones, armado de X'X/X'y, solucionador y diagnostico).
- `Services/MultipleRegression/NormalEquationSolution.cs`: record con beta-hat y la inversa completa.
- `Views/MultipleRegression/Index.cshtml` y `Views/MultipleRegression/Result.cshtml` (tabla de coeficientes con IC y conclusion por fila, tabla de fuentes, ecuacion, F global con p, prediccion puntual).
- `ProyectoDeProbabilidadYEstadistica.Tests/MultipleRegressionGoldenTests.cs` (20 tests).

### Existentes modificados

- `Program.cs` (singleton), `Views/Shared/_Layout.cshtml` (nav), `Views/Home/Index.cshtml` (tarjeta; chip 9 -> 10).

## Casos de prueba verificados (goldens)

Suite: `ProyectoDeProbabilidadYEstadistica.Tests/MultipleRegressionGoldenTests.cs`, 20 tests. Tolerancias: general ±1e-6, exacta ±1e-9. Los estadisticos derivados (s, se(bj), t, F) se RECOMPUTAN con las formulas escritas en el test.

Dataset A ortogonal "-2, -1, 0.2 / -1, 1, -1.2 / 0, 1, 2.1 / 1, -1, 8.9 / 2, 0, 10.4" (columnas con suma nula y ortogonales entre si, anchors analiticos EXACTOS):

1. `DatasetOrtogonalAnchorsExactos`: b0=4.08 (media de y), b1=3.05, b2=-2.05 ±1e-9; SSTO=110.028, SSE=0.193, SSR=109.835 ±1e-6; R^2 y R^2 aj recomputados con formula; s^2 = 0.193/2 exacto y s = sqrt; se(b0)=s*sqrt(1/5), se(b1)=s*sqrt(1/10), se(b2)=s*0.5 (diagonales analiticas 1/n, 1/sum x1^2, 1/sum x2^2 ±1e-9); t por coeficiente recomputado; tcrit(0.975, 2)=4.3026527 ±1e-6 (tabla t: 4.303); TODOS los p <= 0.05 con conclusiones "Se rechaza H0 para b0 (Intercepto)" / "...b1" / "...b2"; `PValueText` sin "0.000000"; F = 109.835/0.193 con `p_F = FUpperTail(F, 2, 2)` y forma cerrada de F(2,2): `p_F = 1/(1+F) = 0.0017541` ±1e-9 (correction vs spec: la p NO es < 1e-4, ver notas); conclusion de rechazo; ecuacion "y-hat = 4.08 + 3.05 x1 - 2.05 x2"; 3 coeficientes, 3 filas de fuentes; sin vector no hay `Prediction`.
2. `DatasetOrtogonalPrediccionPuntual`: vector "1, 1" -> y-hat = 5.08 ±1e-9, textos "1, 1" y "5.08", sin extrapolacion.
3. `DatasetOrtogonalPrediccionFueraDeRangoAdvierte`: "4, 1" -> y-hat = 14.23 ±1e-9 y advertencia exacta de predictores fuera de rango (x1 = 4 sale de [-2, 2]).

Dataset B perfecto "1, 2, 3 / 2, 1, 6 / 3, 4, 5 / 4, 3, 8 / 5, 6, 7 / 6, 5, 10" (y = 3 + 2x1 - x2):

4. `DatasetAjustePerfectoDosPredictores`: b0=3, b1=2, b2=-1 ±1e-9; SSE=0, R^2=1, R^2 aj=1, s=0; `IsPerfectFit`; se/t/p null con "—" en las 3 filas; intervalos "[3, 3]", "[2, 2]", "[-1, -1]"; F=+inf con texto "∞", `PValue` null con "—", critico null; conclusion con sufijo "(ajuste perfecto)"; ecuacion "y-hat = 3 + 2 x1 - 1 x2".
5. `DatasetAjustePerfectoPrediccionPuntual`: "6, 5" -> 10 ±1e-9 sin advertencia.

Colinealidad y errores:

6. `DatasetColinealSeDetectaConMensajeExacto`: x3 = x1 + x2 -> failure con UN unico mensaje "Se detecto colinealidad: x3 es una combinacion lineal de otros predictores." en `RawDataset`.
7. `FilasInsuficientesSeRechazan`: 3 filas con k=2 -> "Ingresa al menos 4 filas para estimar 2 predictores."
8. `FilaConAnchoInconsistenteReportaElParser` / `TokenNoNumericoReportaElParser` / `CincoPredictoresExcedenElMaximoDelGrid`: mensajes del parser con numero de linea y tope de columnas.
9. `VectorAPredecirConConteoIncorrectoFalla`: vector de 2 valores con k=3 -> "Ingresa 3 valores de predictores separados por coma."
10. `VectorAPredecirConTokenMaloReportaLaClave`: "1, abc" -> clave `XToPredict`.
11. `ValoresYIgualesFalla`: y constante (n y k validos) -> "Los valores de y necesitan variacion para calcular la regresion."
12. `TryCalculateSinFilasFalla`: sin filas -> mensaje del parser.
13. `AlphaInvalidoReportaLaClave` (3 casos: "0", "1.5", "abc").

Roundtrip del solucionador (usando `TrySolveNormalEquations` con el sistema normal reconstruido en el test):

14. `SolucionadorRoundtripConDatasetOrtogonal`: `Inv(X'X) * X'X = I` ±1e-9 celda a celda; `A * beta = b` por fila con resto 0 ±1e-9; beta repite los anchors (4.08, 3.05, -2.05).
15. `SolucionadorRoundtripConHilbertTres`: Hilbert 3x3 con vector b entero -> beta analitica (27, -192, 210) e inversa analitica entera [[9,-36,30], [-36,192,-180], [30,-180,180]] ±1e-6, mas roundtrip a identidad.
16. `SolucionadorDetectaMatrizSingular`: sistema con columna 4 = columnas 2 + 3 -> false, solution null y `singularColumn` = "x3".

## Notas de precision y decisiones

- Decision del paso 4 (especificacion v2): un SOLO recorrido de Gauss-Jordan sobre `[X'X | X'y | I]` entrega beta-hat y la inversa completa; separar solucion e inversion (dos algoritmos) duplicaba codigo y riesgo.
- Decision del paso 4: pivotear SOLO filas para que los nombres de columnas (b0, b1, ...) sigan siendo los del modelo; el nombre de la columna singular sale del indice de pivoteo, no de la fila.
- Decision del paso 4: umbral de singularidad RELATIVO a `max|A|` (1e-10) y no absoluto, para que funcione igual con escalas chicas y grandes; caso extremo (matriz nula) reporta "el intercepto".
- Correccion del plan (registrada en el maestro): la p del Dataset A es 0.00175 (forma cerrada de F(2,2) 1/(1+F)), NO < 1e-4 como decia la spec original; el test fija esa forma cerrada para validar la cola directa.
- Decision del paso 4: SIN SVG (scatter y-hat vs y aplazado); la vista trabaja con tabla y textos. Los tests de roundtrip prueban el solucionador al desnudo (`TrySolveNormalEquations` es publico para los tests).
- Decision del paso 4: la F global y su p-value reutilizan `FUpperTail` del ANOVA (cola directa), mismas garantias numericas.
- Los intervalos de prediccion (media y observacion) de la regresion multiple quedaron APLAZADOS con trigger (plan v2); la prediccion entregada es puntual con advertencia de extrapolacion.
- Formato compartido: "0.####" para valores, p < 1e-4 en notacion cientifica, "—" para no aplicables y "∞" solo en ajuste perfecto.
