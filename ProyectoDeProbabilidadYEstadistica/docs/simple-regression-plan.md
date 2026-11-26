# Plan de implementacion: Regresion lineal simple (modulo SimpleRegression)

Documento retrospectivo del sprint v2: describe lo IMPLEMENTADO y verificado (no lo previsto). Referencias: `docs/plan-implementacion-v2.md` (Paso 3), `docs/t-student-plan.md` (estilo).

## Objetivo

Modulo MVC para una regresion lineal simple por minimos cuadrados con una coleccion de pares (x, y):

- estimar b0, b1, r, R^2 y descomponer la variacion (SSTO/SSE/SSR),
- probar la pendiente con t (bilateral, alpha del select) y dar su intervalo de confianza,
- dar DOS intervalos de prediccion para un x0 opcional: IC de la media y IP de una observacion, con advertencia de extrapolacion,
- graficar la dispersion con la recta y los residuos frente a los ajustados.

## Estructura

Patron MVC del proyecto:

- `Controllers/SimpleRegression/SimpleRegressionController.cs`
- `Models/SimpleRegression/SimpleRegressionInputViewModel.cs`
- `Models/SimpleRegression/SimpleRegressionCalculationRequest.cs`
- `Models/SimpleRegression/SimpleRegressionResultViewModel.cs`
- `Models/SimpleRegression/SimpleRegressionCoefficientViewModel.cs`
- `Models/SimpleRegression/SimpleRegressionSourceRowViewModel.cs`
- `Models/SimpleRegression/SimpleRegressionPredictionViewModel.cs`
- `Services/SimpleRegression/ISimpleRegressionService.cs`
- `Services/SimpleRegression/SimpleRegressionService.cs`
- `Views/SimpleRegression/Index.cshtml`
- `Views/SimpleRegression/Result.cshtml`

Registrado como singleton en `Program.cs`: `builder.Services.AddSingleton<ISimpleRegressionService, SimpleRegressionService>();`

## Alcance tecnico

### 1. Entrada (contrato del parser compartido)

- `RawPairs`: una linea por par, `SampleTextParser.TryParseGrid(rawPairs, "RawPairs", minCols: 2, maxCols: 2)`. Por el contrato unico del parser, la variable respuesta y SIEMPRE es la ULTIMA columna: columna 0 = x, columna 1 = y. Errores con numero de linea ("Linea 2: el valor 'abc' no es un numero.", "Linea 2: se esperaban 2 columnas, hay 3.", y en entrada vacia "Ingresa las filas de datos, una fila por linea, con y al final.").
- `Alpha` (`<select>` 0.05/0.10/0.15): string con `TryParseAlpha` propio (invariant-first con fallback, estrictamente entre 0 y 1). Error: "Ingresa un alpha valido entre 0 y 1."
- `XToPredict` (x0): OPCIONAL, string; solo se valida cuando llega con texto: "Ingresa un valor de x valido para predecir." (exige valor finito).

### 2. Validaciones de los datos

- Al menos 3 pares: "Ingresa al menos 3 pares de valores."
- Variacion minima en x y en y con umbral relativo a la escala (1e-12): `Sxx <= 1e-12 * max(1, sum x^2)` -> "Los valores de x necesitan variacion para calcular la regresion." e identico para y. Detecta tanto Sxx/Syy exactamente cero como el polvo numerico que queda cuando todas las x (o y) fueran iguales en punto flotante.

### 3. Calculos

Con medias x-barra, y-barra, `Sxx`, `Sxy`, `SSTO` (suma de desviaciones de y):

- `b1 = Sxy / Sxx`
- `b0 = y-barra - b1 * x-barra`
- `SSR = b1 * Sxy`
- `SSE = max(SSTO - SSR, 0)`
- `s^2 = SSE / (n - 2)`, `s = sqrt(s^2)`
- `se(b1) = s / sqrt(Sxx)`
- `se(b0) = s * sqrt(1/n + x-barra^2 / Sxx)` (incluido desde el paso 3, no previsto en la spec v1)
- `t = bj / se(bj)`; p-value bilateral `2 * min(FCdf(t), 1 - FCdf(t))` con `StudentTCdf` de StatMath
- critico `t = InverseStudentTCdf(1 - alpha/2, n - 2)`; `IC de bj = bj ± t_critico * se(bj)`
- `r = b1 * sx / sy` (con desviaciones de MUESTRA, ddof = 1), clamped a [-1, 1]
- `R^2 = SSR / SSTO`
- Tabla de fuentes: Regresion (df 1, MS = SSR), Error (df n-2, MS = s^2), Total (df n-1).

### 4. Ajuste perfecto (rama docente)

Umbral relativo: `SSE <= 1e-12 * SSTO` (entonces SSE se Normaliza a 0 exacto).

- `se/t/p-value/critico` pasan a null: en la tabla se muestran con guion "—" (nunca NaN).
- Los intervalos colapsan al valor estimado exacto: para y = 2x + 1 el IC de b1 es "[2, 2]".
- Conclusion: "Se rechaza H0: la pendiente es distinta de cero (ajuste perfecto)." con nota "SSE = 0: el ajuste es exacto y no hay incertidumbre residual; los valores que no aplican se muestran con guion."
- En la prediccion: s = 0, ambos intervalos miden 0 de ancho y NO se emite la advertencia de extrapolacion (la recta es exacta afuera tambien).

### 5. Prediccion con x0

- `y-hat = b0 + b1 * x0`
- `se(media) = s * sqrt(1/n + (x0 - x-barra)^2 / Sxx)`
- `se(obs) = s * sqrt(1 + 1/n + (x0 - x-barra)^2 / Sxx)`
- IC media = `y-hat ± t_critico * se(media)`, IP observacion = `y-hat ± t_critico * se(obs)` con textos "± ancho".
- Advertencia de extrapolacion si `x0` cae fuera de [min x, max x] y NO hay ajuste perfecto: "Advertencia: x0 esta fuera del rango observado [{min}, {max}]; el ajuste puede no ser valido fuera de ese rango." (suprimida en ajuste perfecto por decision del paso 3).

### 6. Graficas SVG (900x420)

- Dispersion: puntos de los pares y recta de minimos cuadrados evaluada en los extremos de los datos; dominio x [min, max] con margen 8%; dominio y de los puntos y de los extremos de la recta con el mismo margen (guardia span <= 0 -> 1); leyenda con la ecuacion "y-hat = b0 + b1 x" (signo dinamico, tambien con b0/b1 negativos) y "R2 = ..."; 3 lineas horizontales de referencia y 5 ticks equiespaciados (estilo ANOVA).
- Residuos: puntos en (ajustado, residuo) con linea horizontal en 0 discontinua; eje y simetrico alrededor de cero con margen 1.08 * max|e|; si todos los residuos son 0 (ajuste perfecto) el eje cubre [-1, 1] para que la grafica no colapse.

### 7. Integracion

- `_Layout.cshtml`: entrada "Regresion simple"; `isToolsSection` incluye `SimpleRegression`.
- `Views/Home/Index.cshtml`: tarjeta "Regresion simple"; chip "10 modulos" al cierre del sprint.

## Cambios por archivo

### Nuevos

- `Controllers/SimpleRegression/SimpleRegressionController.cs`: `Index`/`Calculate` (POST con antiforgery), fase de parseo y fase de calculo separadas; errores a `ModelState` con clave de propiedad.
- `Models/SimpleRegression/*.cs`: input (RawPairs/Alpha/XToPredict strings), request, resultado completo (incluye `IsPerfectFit`, `PerfectFitNote`, `Prediction` nullable), filas de coeficientes y de fuentes, vista de prediccion.
- `Services/SimpleRegression/ISimpleRegressionService.cs` y `SimpleRegressionService.cs` (delega `StudentTCdf`/`InverseStudentTCdf` en StatMath).
- `Views/SimpleRegression/Index.cshtml` y `Views/SimpleRegression/Result.cshtml` (tabla de coeficientes, tabla de fuentes, predicciones con los dos intervalos, nota de ajuste perfecto y 2 SVG).
- `ProyectoDeProbabilidadYEstadistica.Tests/SimpleRegressionGoldenTests.cs` (16 tests).

### Existentes modificados

- `Program.cs` (singleton), `Views/Shared/_Layout.cshtml` (nav), `Views/Home/Index.cshtml` (tarjeta y chip 9 -> 10 con los siguientes pasos).

## Casos de prueba verificados (goldens)

Suite: `ProyectoDeProbabilidadYEstadistica.Tests/SimpleRegressionGoldenTests.cs`, 16 tests. Tolerancias: general ±1e-6, exacta ±1e-9. Los valores esperados de intervalos y estadisticos derivados se RECOMPUTAN con las formulas escritas en el test (con tcrit de StatMath), no con la salida del servicio.

Dataset perfecto "1, 3 / 2, 5 / 3, 7 / 4, 9 / 5, 11" (y = 2x + 1):

1. `DatasetAjustePerfectoY2XMas1`: b0=1, b1=2, r=1, R^2=1, SSTO=40, SSR=40, SSE=0 ±1e-9; n=5, df=3; s=0; `IsPerfectFit` con se/t/p/critico null; tabla con "—" y "[2, 2]" en la pendiente; conclusion y ecuacion exactas ("Se rechaza H0: la pendiente es distinta de cero (ajuste perfecto).", "y-hat = 1 + 2 x"); SVG de dispersion con `<circle` y la ecuacion, SVG de residuos con `stroke-dasharray`.
2. `DatasetAjustePerfectoPrediccionXCero6`: x0=6 -> 13 exacto; los dos intervalos "[13, 13]" con ancho 0 ±1e-9; `IsExtrapolation` false y nota vacia (decision suprimir la extrapolacion en ajuste perfecto).

Dataset con ruido "1, 2 / 2, 3.9 / 3, 6.1 / 4, 7.9 / 5, 10.2" (referencia externa: R):

3. `DatasetConRuidoEstadisticosCalculadosAMano`: x-barra=3, y-barra=6.02, Sxx=10, Sxy=20.4, SSTO=41.668, b1=2.04, b0=-0.1, SSR=41.616, SSE=0.052, R^2=0.9987521 ±1e-6; s = sqrt(0.052/3) ~ 0.131656; se(b1) = s/sqrt(10) ~ 0.041633; se(b0) recomputada; t de b1 ~ 48.999; critico t(0.975, 3) = 3.1824463052842630 ±1e-6; p de la pendiente en (0, 1e-4) con notacion cientifica ("E"); conclusion de rechazo; ecuacion "y-hat = -0.1 + 2.04 x"; sin x0 no hay `Prediction`.
4. `DatasetConRuidoPrediccionEnXCero6`: y-hat(6)=12.14 exacto ±1e-6; IC media ± `tcrit * s * sqrt(1/5 + 9/10)`; IP obs ± `tcrit * s * sqrt(1 + 1/5 + 9/10)` (9/10 = (6-3)^2/10); `IsExtrapolation` true con el mensaje exacto "Advertencia: x0 esta fuera del rango observado [1, 5]; el ajuste puede no ser valido fuera de ese rango."
5. `DatasetConRuidoExtrapolacionRegistrada`: x0=100 -> y-hat=203.9 y la misma advertencia.

Otros caminos:

6. `PendienteCercanaACeroNoSeRechaza`: "1, 2 / 2, 1 / 3, 3 / 4, 2 / 5, 3.5" -> b1=0.4, b0=1.1, p > 0.05, "No se rechaza H0: no hay evidencia de que la pendiente sea distinta de cero."
7. `ParesInsuficientesSeRechazan`: 2 pares -> "Ingresa al menos 3 pares de valores."
8. `ValoresXIgualesFalla` / `ValoresYIgualesFalla`: mensajes exactos de falta de variacion.
9. `LineaNoNumericaReportaLaLinea`: "Linea 2: el valor 'abc' no es un numero."
10. `XAPredecirInvalidoFalla`: "Ingresa un valor de x valido para predecir."
11. `AlphaInvalidoReportaLaClave` (3 casos: "0", "1.5", "abc") -> clave `Alpha`.
12. `TryParsePairsAnchoInconsistente`: "Linea 2: se esperaban 2 columnas, hay 3."
13. `TryParsePairsVacioReportaElParser`: "Ingresa las filas de datos, una fila por linea, con y al final."

## Notas de precision y decisiones

- Decision del paso 0/contrato: y SIEMPRE al final del parser (columna 1 = y); los mensajes de error conservan numero de linea.
- Decision del paso 3: se completo la TABLA de coeficientes con el intercepto (se(b0), t, p) que la spec v1 solo pedia para la pendiente; el test verifica ambas filas.
- Decision del paso 3: el ajuste perfecto usa umbral RELATIVO (1e-12 de SSTO), no SSE == 0 textual, para tolerar el polvo numerico; en el ajuste perfecto se fuerza SSE = 0 y se bifurca todo el camino (nulls, guion, colapso de intervalos, sin advertencia de extrapolacion) para que nunca aparezcan NaN/inf en pantalla.
- Decision del paso 3: extrapolar en un ajuste perfecto no emite advertencia porque la recta es exacta por construccion; con ruido la advertencia usa el rango [min x, max x].
- Decision del paso 3: r se calcula como `b1 * sx / sy` con ddof = 1 (definicion de muestra) y R^2 como `SSR/SSTO`; con las mismas s el par (r, R^2) es coherente con los manuales de clase.
- p < 1e-4 en notacion cientifica "0.####E0", mismo criterio que ANOVA (nunca "0.000000").
- SSE queda `max(SSTO - SSR, 0)` antes del umbral: nunca negativo por redondeo.
- La vista Result muestra los DOS intervalos de prediccion lado a lado (media y observacion) con sus anchos, sin que el usuario elija uno solo.
