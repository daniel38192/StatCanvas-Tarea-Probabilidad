# Plan de implementacion: ANOVA de un solo factor (modulo Anova)

Documento retrospectivo del sprint v2: describe lo IMPLEMENTADO y verificado (no lo previsto). Referencias: `docs/plan-implementacion-v2.md` (Paso 2), `docs/t-student-plan.md` (estilo).

## Objetivo

Modulo MVC para una prueba ANOVA de un solo factor con k grupos de datos:

- aceptar los grupos como texto (una linea por grupo) con desbalance permitido,
- calcular la tabla completa de variacion (SSB, SSW, SST, df, MSB, MSW, F, p-value, valor critico),
- decidir por comparacion de p-value con alpha,
- graficar la distribucion F con la region de rechazo y las medias por grupo.

## Estructura

Patron MVC del proyecto:

- `Controllers/Anova/AnovaController.cs`
- `Models/Anova/AnovaInputViewModel.cs`
- `Models/Anova/AnovaCalculationRequest.cs`
- `Models/Anova/AnovaResultViewModel.cs`
- `Models/Anova/AnovaTableRowViewModel.cs`
- `Models/Anova/AnovaGroupSummaryViewModel.cs`
- `Services/Anova/IAnovaService.cs`
- `Services/Anova/AnovaService.cs`
- `Views/Anova/Index.cshtml`
- `Views/Anova/Result.cshtml`

Registrado como singleton en `Program.cs`: `builder.Services.AddSingleton<IAnovaService, AnovaService>();`

## Alcance tecnico

### 1. Entrada

- `RawGroups`: una linea por grupo, parseada por el parser compartido `SampleTextParser.TryParseGroups(rawGroups, "RawGroups", minPerGroup: 2, maxGroups: 8)`: tolera comas o espacios como separadores, CRLF, tabs y lineas en blanco; exige al menos 2 observaciones por grupo (desbalanceado permitido); finitud obligatoria; errores con numero de grupo y de linea ("Grupo 2: ingresa al menos 2 observaciones.", "Grupo 2: el valor 'abc' no es un numero.").
- `Alpha` (`<select>` 0.05/0.10/0.15): se enlaza como string (anti-cultura) y se parsea en el servicio (invariant-first con fallback, estrictamente entre 0 y 1: "Ingresa un alpha valido entre 0 y 1."). Un alpha fuera del select pero VALIDO se acepta (por ejemplo 0.5), decision del paso 2.

### 2. Adicion a StatMath (append-only, distribucion F de Fisher-Snedecor)

- `FPdf(x, d1, d2)`: densidad via exp/log con LogGamma para estabilidad (f <= 0 -> 0).
- `FCdf(f, d1, d2) = I_{d1 f / (d1 f + d2)}(d1/2, d2/2)`: CDF con la TRANSFORMACION DE DOMINIO obligatoria hacia la beta incompleta regularizada (compartida con el modulo t).
- `FUpperTail(f, d1, d2) = I_{d2 / (d2 + d1 f)}(d2/2, d1/2)`: cola derecha directa en UNA sola llamada a beta incompleta; JAMAS como `1 - FCdf` (para F grande la cancelacion catastrofica destruye la precision). Es la funcion que usan Anova y la regresion multiple para p-values de F.
- `InverseFCdf(p, d1, d2)`: biseccion en [0, hi] con `hi` expansivo (doble desde 1.0, cap de 40 doblados, hasta `FCdf(hi) > p`) y hasta 200 iteraciones con tolerancia relativa 1e-12; dominio de F en [0, +inf), NO reutiliza el intervalo [-50, 50] de la t.
- NADA de `ChiSquareCdf` (cortado del alcance por falta de consumidor).

### 3. Calculos del ANOVA

Por grupo: n, suma, media, suma de cuadrados interna; aparte, media global y total de observaciones N.

- `SSB = sum_i n_i * (media_i - media_global)^2`
- `SSW = sum_i suma de cuadrados del grupo i`
- `SST = SSB + SSW`
- `dfB = k - 1`, `dfW = N - k`; `MSB = SSB/dfB`, `MSW = SSW/dfW`
- `F = MSB / MSW`; critico `Fcrit = InverseFCdf(1 - alpha, dfB, dfW)`; `p-value = FUpperTail(F, dfB, dfW)`
- Conclusion: `p <= alpha` -> "Se rechaza H0: hay diferencias entre las medias de los grupos."; si no, "No se rechaza H0: no hay evidencia de diferencias entre las medias."
- Resumen por grupo con media y s del grupo (ddof 1, `sqrt(SSG / max(1, n_i - 1))`).

### 4. Ramas degeneradas (umbral relativo a SST)

`NearlyZero(valor, SST)`: `|valor| <= 1e-9 * max(1, |SST|)`.

- SSW ~ 0 con SSB > 0: rama docente con F = infinito. La tabla muestra "∞" en F y "—" en p, `PValue` es null, la nota dice "No hay variabilidad dentro de los grupos: el valor F es infinito y se rechaza H0 sin necesidad de p-value.", la conclusion es rechazo y las dos graficas se renderizan igual (sin linea de F). Nunca NaN ni "Infinity" en pantalla.
- Todos los valores identicos (SSB ~ 0 y SSW ~ 0): error validado en `RawGroups`: "Todas las observaciones son iguales; no hay variabilidad para ANOVA."
- SSB ~ 0 con SSW > 0: F = 0 y p = 1, conclusion de no rechazo (caso normal, no degenerado).

### 5. Graficas SVG (900x420)

- Curva F: 281 muestras de `FPdf` sobre un dominio [0, xMax] ASIMETRICO porque F >= 0, con `xMax = clamp(max(F*1.3, Fcrit*1.6, 4), 4, 200)` (techo defensivo para F gigantes). Region de rechazo sombreada desde el critico hacia la derecha (poligono verde-teal 0.32), linea azul discontinua en el critico y, si F es finito, linea roja discontinua con etiqueta "F = ..." arriba. Notas en la esquina: `df1 = k-1, df2 = N-k` y `alpha`. Etiquetas del eje x con paso 1 (o 5 si xMax > 30).
- Medias por grupo: punto y etiqueta por grupo en slots centrados, escala y dinamica min/max de las medias con margen del 10% (con guardia `span <= 0 -> 1`, inalcanzable porque los datos degenerados se rechazan antes), linea discontinua de la media global con texto "media global = ...", rejilla de 3 ticks y nombre de grupo en el eje.

### 6. Formato

- Tabla de 3 filas (Entre grupos / Dentro de grupos / Total) con "—" donde el concepto no aplica.
- `FormatValue` "0.####"; F con "0.###"; y `FormatPValue`: p < 1e-4 en notacion cientifica "0.####E0" (el texto contiene "E", nunca "0.000000").

### 7. Integracion

- `_Layout.cshtml`: entrada "Anova" en el dropdown; `isToolsSection` incluye `Anova`.
- `Views/Home/Index.cshtml`: tarjeta "ANOVA"; chip de modulos actualizado (8 a la fecha del paso, 10 al cierre).

## Cambios por archivo

### Nuevos

- `Controllers/Anova/AnovaController.cs`: `Index` (GET) y `Calculate` (POST con antiforgery) con FASES de falla separadas: primero `TryParseGroups` (errores del parser) y luego `TryCalculate` (errores de negocio); ambos caminos devuelven `Index` con ModelState poblado.
- `Models/Anova/*.cs`: input (RawGroups + Alpha strings), request, resultado (tabla de filas, resumen por grupo, graficas como string, bandera `IsDegenerate`, textos listos para pantalla) y view models de filas.
- `Services/Anova/IAnovaService.cs` y `Services/Anova/AnovaService.cs` (todo el calculo; delega FPdf/FUpperTail/InverseFCdf en StatMath).
- `Views/Anova/Index.cshtml` y `Views/Anova/Result.cshtml` (tabla ANOVA, resumen por grupo, nota degenerada, dos SVG).
- `ProyectoDeProbabilidadYEstadistica.Tests/AnovaGoldenTests.cs` (24 tests).

### Existentes modificados

- `Services/Shared/StatMath.cs`: seccion F (FPdf, FCdf, FUpperTail, InverseFCdf) agregada al final, sin tocar lo existente.
- `Program.cs`, `Views/Shared/_Layout.cshtml`, `Views/Home/Index.cshtml`: registro singleton, nav y tarjeta.

## Casos de prueba verificados (goldens)

Suite: `ProyectoDeProbabilidadYEstadistica.Tests/AnovaGoldenTests.cs`, 24 tests. Tolerancias: tabla F ±6e-3 (4 cifras), magnitudes ANOVA ±1e-6, cola superior ±1e-4, mediana ±1e-9.

Dataset de libro (3 grupos de 5 obs con s^2 = 2.5 y medias 6/9/13), verificado tambien fuera del repo (scipy):

1. `DatasetDelLibroTablaAnova`: SSB=123.3333333333333 (1110/9) ±1e-6, SSW=30, SST=153.3333333333333, df 2/12, MSB=61.66666666666667, MSW=2.5 exacto, F=24.666666666666668 (74/3), critico=3.8853 ±6e-3 (tabla F(0.95,2,12)=3.885), p=5.6093e-05 ±1e-8 con forma cerrada (9/46)^6, `PValueText` contiene "E" (notacion cientifica), conclusion de rechazo, media global 9.333333333333334, medias por grupo 6/9/13 ±1e-9 y s por grupo 1.5811388300841898 (sqrt 2.5); SVGs no vacios y tabla de 3 filas.
2. `FCdfMonotonaEnDominioPositivo`: FCdf(3,17) estrictamente creciente de 0.01 a 10 a pasos de 0.5.
3. `InverseFCdfIdaYVuelta` (4 casos): InverseFCdf(FCdf(x)) devuelve x ±1e-6 para x=1, 3.8853, 10 con (2,12) y x=5 con (3,17).
4. `InverseFCdfMatchTablaF` (3 casos): InverseFCdf(0.95,3,17)=3.1969, InverseFCdf(0.95,2,2)=19.00, InverseFCdf(0.95,2,12)=3.8853, cada uno ±6e-3 contra la tabla.
5. `FUpperTailMatchTabla` (2 casos): FUpperTail(3.1969,3,17) y FUpperTail(19.00,2,2) caen en 0.05 ±1e-4 SIN complemento (`1 - FCdf`).
6. `FUpperTailGrandeSinCancelacion`: FUpperTail(1000,2,12) <= 1e-6 (la rama directa sostiene la cola; 1 - FCdf daria 0 o negativo).
7. `FCdfMedianaDeFduosDos`: FCdf(1,2,2)=0.5 ±1e-9 (mediana exacta de la F(2,2): f/(f+1)).
8. `VariacionNulaDentroDeLosGruposEsDegenerada`: grupos [1,1],[2,2] -> `IsDegenerate`, F=+inf, `PValue` null, textos "∞" y "—", nota y conclusion exactas, SVGs presentes.
9. `TodasLasObservacionesIgualesEsError`: [3,3],[3,3] -> failure con UN unico mensaje "Todas las observaciones son iguales; no hay variabilidad para ANOVA." en `RawGroups`.
10. `MediasIgualesConVariacionInternaNoSeRechaza`: [1,3],[1,3] -> F=0, p=1, conclusion de no rechazo, no degenerado.
11. `UnSoloGrupoSeRechaza`: "Ingresa al menos 2 grupos de datos."
12. `AlphaFueraDelSelectPeroValidoSeAcepta`: alpha "0.5" se acepta (0.5).
13. `AlphaInvalidoReportaLaClave` (3 casos): "0", "1.5", "abc" -> clave `Alpha`.
14. `GrupoConUnaObservacionFalla` / `ValorNoNumericoReportaElGrupo`: mensajes del parser con numero de grupo ("Grupo 2: ...").
15. `TryParseGroupsConCrlfTabsYLineasEnBlanco`: separadores mixtos y lineas vacias toleradas.

## Notas de precision y decisiones

- Decision del paso 2 (especificacion v2): la CDF de F ENTRA por la beta incompleta con transformacion de dominio `x = d1 f / (d1 f + d2)`; evaluar la integracion directa de la densidad era innecesario y menos estable.
- Decision del paso 2: la cola derecha es una llamada directamente a `I_{d2/(d2 + d1 f)}(d2/2, d1/2)`; NUNCA `1 - FCdf`. Esto es lo que sostiene la precision de 5.6093e-5 y de las colas grandes en el modulo de regresion multiple.
- Decision del paso 2: la inversa gasta su hi expansivo en lugar de reusar `[-50, 50]` de la t, porque la F vive en [0, +inf).
- Decision del paso 2: los degenerados se miden con umbral RELATIVO a SST (1e-9), no absoluto, para no clasificar mal datasets con escala muy chica o muy grande.
- Decision del paso 2: p < 1e-4 en notacion cientifica desde el inicio (regla de presentacion compartida despues por las dos regresiones).
- Decision del paso 2: alpha estricto en (0,1) pero sin lista cerrada: el select marca valores de curso y el servicio no rechaza otros validos.
- El parser de grupos vive en `SampleTextParser` (material compartido): el mensaje conserva numero de grupo; el e2e confirmo la propagacion con numero de linea/grupo.
- `ChiSquareCdf` NO existe en StatMath: se corto por falta de consumidor (mismo corte que el plan v2 documenta).
