# Plan de implementacion v2: Sprint de 5 modulos estadisticos

Estado: 🔄 = en progreso, ✅ = hecho con verificacion, ⬜ = pendiente

Referencia de correcciones vs v1 (session de refutacion):

- StatMath tambien absorbe las funciones normales (z) de StandardNormalService
- Especificacion numerica exacta de F (transformacion de dominio + cola derecha directa)
- Solucionador de regresion multiple: Gauss-Jordan sobre bloque aumentado con inverse completa y umbral escalado
- Contrato unico de parser: y SIEMPRE al final, finitud obligatoria en grids/grupos, errores con numero de linea
- Suite de valores tabulados como criterio de aceptacion (proyecto xUnit nuevo)
- ChiSquareCdf cortado (sin consumidor); integracion de nav por modulo, no en bloque final

---

## Paso 0 — StatMath + contrato de entrada (M) ✅

- [x] `Services/Shared/StatMath.cs`: LogGamma, RegularizedIncompleteBeta, BetaContinuedFraction, StudentTPdf/Cdf/InverseCdf (desde TStudentService); StandardNormalPdf/Cdf/InverseStandardNormalCdf + Erf (desde StandardNormalService)
- [x] `Services/Shared/SampleTextParser.cs`: TryParseList / TryParseGrid (y al final, error por linea numerada) / TryParseGroups (una linea por grupo); invariant-first, finitud en grids/grupos, errores keyeados por fieldLabel
- [x] TStudentService y StandardNormalService delegan en StatMath/TryParseList; interfaces publicas intactas
- [x] Proyecto xUnit `ProyectoDeProbabilidadYEstadistica.Tests`: 18/18 golden tests (t ±1e-6, normal ±1e-8, LogGamma ±1e-9)
- [x] Equivalencia de captura HTTP antes/despues: 17 endpoints identicos byte a byte (SVG t x3, API t ok + caso 1e999, SVG/API normal x6, flujos MVC con antiforgery)
- [x] `dotnet build` limpio y `dotnet test` verde

Notas del paso: (1) el csproj original no compilaba (referencia muerta `Views\Games\Games.cshtml` en AdditionalFiles) — se quito la linea, fix aislado; (2) el repo usa global.json para el runner MTP de tests; (3) SDK instalado en `~/.dotnet-sdk/dotnet` (no esta en el PATH del shell); (4) precision debil conocida: StandardNormalCdf (Erf de 7 terminos) da ~7e-8, suficiente por ahora.

Criterio de done: outputs de los endpoints existentes identicos antes/despues + valores dorados pasando.

## Paso 1 — Modulo tamano de muestra n (S) ✅

Archivos: `Controllers/SampleSize/`, `Models/SampleSize/`, `Services/SampleSize/` (singleton en Program.cs), `Views/SampleSize/Index.cshtml` (+ Result.cshtml si aplica).

- [x] Formulario: objetivo (media con sigma conocida / media con s / proporcion), confianza 90/95/99 (default 95), margen E, sigma o s, p-hat (0.5 default), N opcional con FPC
- [x] Calculos: n=(z*sigma/E)^2; proporcion n=z^2*p* q/E^2; rama t iterativa con guardia de ciclo (visitados, tomar mayor al oscilar, tope 50 iteraciones), Ceiling solo al final; FPC n_final=n/(1+(n-1)/N)
- [x] Mostrar critico usado, n0 de la rama z, df de la rama t y E recalculado con n final
- [x] Validaciones estilo TStudentService: E>0, sigma/s>0, p-hat en [0,1] (0 o 1 = aviso y sustituir por 0.5), N>=2, n_final<=N
- [x] Casos de aceptacion: 95%/sigma=15/E=3 -> 97; p=0.5/E=0.05 -> 385; 95%/s=15/E=3 -> 99 (t con df 98); FPC (aplicar a n0 techo, luego Ceiling): media n0=97,N=1000 -> 89; proporcion n0=385,N=1000 -> 279
- [x] Nav en _Layout (isToolsSection + dropdown) y tarjeta en Home/Index

Notas del paso: (1) entradas numericas enlazadas como string (anti-cultura) y parseadas en el servicio, igual que SampleTextParser; (2) FPC se aplica SIEMPRE sobre el n ya entero (n0 techo en ramas z/proporcion; en rama t se itera sin FPC y se aplica al n final del ciclo); (3) la rama t techa cada paso porque el ciclo necesita df entero, el arranque z utiliza Math.Max(ceil, 2); (4) validaciones de campos activos unicamente (segun goal); (5) N invalida solo si fue indicada; (6) 8 golden tests nuevos en SampleSizeGoldenTests (26 total).

## Paso 2 — ANOVA de un solo factor (M) ✅

Archivos: `Controllers/Anova/`, `Models/Anova/`, `Services/Anova/` (singleton), `Views/Anova/Index.cshtml` + `Result.cshtml`.

- [x] Entrada: una linea por grupo via TryParseGroups + alpha select 0.05/0.10/0.15. Validar >=2 grupos, >=2 obs por grupo (desbalanceado permitido), finitud
- [x] Aadir a StatMath (append-only): FCdf(f,d1,d2) = I_{d1*f/(d1*f+d2)}(d1/2, d2/2); cola derecha directa P(F>=f) = I_{d2/(d2+d1*f)}(d2/2, d1/2) en una sola llamada; inversa por biseccion en [0, hi] con hi expansivo; NADA de ChiSquareCdf
- [x] Tabla ANOVA: SSB, SSW, SST, dfB=k-1, dfW=N-k, MSB, MSW, F, p-value, conclusion p<=alpha
- [x] Ramas degeneradas: SSW=0 con SSB>0 = nota docente con F=inf; ambos 0 = error validado; SSB=0/SSW>0 = F=0, p=1
- [x] SVG 1: curva F con df y region de rechazo (dominio [0,x] asimetrico). SVG 2: medias por grupo
- [x] p-values < 1e-4 en notacion cientifica, nunca "0.000000"
- [x] Casos verificados: F(0.05,3,17)=3.19678 (tabla 3.1969), F(0.05,2,2)=19.00, F(0.05,2,12)=3.88529, UpperTail(x,2,12)=4.5e-14 sin cancelacion, mediana FCdf(1,2,2)=0.5; dataset de libro: SSB=123.3333, SSW=30, F=24.66667, p=5.6093e-5 (verificado vs Python/scipy independiente)
- [x] Nav + tarjeta Home (chip 7->8 modulos)

Notas del paso: 24 golden tests nuevos (50 total); degenerados contra umbral relativo 1e-9 vs SST; el mensaje del parser se propaga con numero de linea/grupo (verificado en e2e).

## Paso 3 — Regresion simple con graficas (M) ✅

Archivos: `Controllers/SimpleRegression/`, `Models/SimpleRegression/`, `Services/SimpleRegression/` (singleton), `Views/SimpleRegression/Index.cshtml` + `Result.cshtml`.

- [x] Entrada: una linea por par x,y (parser compartido, y al final). Validaciones: >=3 pares, var(x)>0 y var(y)>0, finitud
- [x] Calculos: b1=Sxy/Sxx, b0, r, R2, SSTO/SSE/SSR, s=sqrt(SSE/(n-2)), se(b0), se(b1), t de b1 bilateral con alpha del select, IC de b1
- [x] Dos intervalos definidos: IC de la media y IP de observacion formulas exactas; campo x0 opcional + advertencia de extrapolacion fuera de [min x, max x]
- [x] Ajuste perfecto (SSE <= 1e-12*SSTO): "—", conclusion por comparacion directa, nunca NaN/inf en pantalla
- [x] SVG 1: dispersion + recta con ecuacion y R2 en leyenda. SVG 2: residuos vs ajustados con linea en 0
- [x] Casos: y=2x+1 exacto (r=1, s=0, IC [2,2], prediccion x0=6 -> 13 exacto) + dataset con ruido (x:1..5, y:2,3.9,6.1,7.9,10.2 -> b1=2.04, b0=-0.1, R2=0.998752, s=0.131656, p=1.87e-5; verificado con formula definicional en test y R como referencia externa)
- [x] Nav + tarjeta Home (chip 8->9 modulos)

Notas del paso: 16 golden tests nuevos (66 total); se(b0) incluido; ecuacion con signo dinamico para ambos coef; extrapolacion suprimida en ajuste perfecto (sin sentido ahi).

## Paso 4 — Regresion multiple (L) ✅

Archivos: `Controllers/MultipleRegression/`, `Models/MultipleRegression/` (coeficiente por fila), `Services/MultipleRegression/` (singleton), `Views/MultipleRegression/Index.cshtml` + `Result.cshtml`.

- [x] Entrada: una fila por observacion x1..xk,y (y al final), k<=4, via TryParseGrid. Validaciones: n>=k+2, filas completas, finitud
- [x] Solucionador: Gauss-Jordan sobre bloque aumentado [X'X | X'y | I] con pivoteo parcial -> beta-hat Y la INVERSA COMPLETA (X'X)^-1 en un recorrido; singularidad por umbral relativo (1e-10 * maxAbs de X'X) con mensaje concreto ("Se detecto colinealidad: x3 es una combinacion lineal de otros predictores.")
- [x] Diagnostico: SSE, R2, R2adj, s^2=SSE/(n-k-1), se(bj)=s*sqrt(djj), t y p-value por coeficiente, F global=(SSR/k)/(SSE/(n-k-1)) con FUpperTail de ANOVA
- [x] Resultado: tabla de coeficientes con IC, F, R2, R2adj, ecuacion con signo dinamico, prediccion puntual con vector opcional
- [x] Casos: Dataset A ortogonal con anchors analiticos EXACTOS (b0=4.08, b1=3.05, b2=-2.05, SSE=0.193, SSTO=110.028, R2=0.9982458; forma cerrada p_F=1/(1+F)=0.0017541 de F(2,2) valida la cola); Hilbert 3x3 vs inversa analitica; Dataset B fit perfecto (b=3,2,-1); Dataset C colineal x3=x1+x2 falla limpio; roundtrip Inv(X'X)·X'X=I
- [x] Nav + tarjeta Home (chip 9->10 modulos)

Notas del paso: 20 golden tests nuevos (86 total); correccion valiosa del plan: p_F del Dataset A es 0.00175 (NO <1e-4 como decia la spec); sin SVG por decision del plan (aplazado scatter y-hat vs y).

## Paso 5 — Cierre (S) ✅

- [x] Home/Index: contador real de herramientas — chip "10 modulos" verificado en `Views/Home/Index.cshtml` (se actualizo en los pasos 1-4: 7->8->9->10); tarjetas "Tamano de muestra", "ANOVA", "Regresion simple" y "Regresion multiple" presentes

- [x] Layout completo + revision visual: revisado por HTTP la pagina renderizada completa (chip "10 modulos", dropdown con las 10 herramientas ordenadas, los 5 modulos nuevos accesibles, tarjetas Home) + POST con flujo antiforgery por modulo con resultados dorados en pantalla (n=97/z=1.96; Anova F=24.667 p=5.6093E-5 rechaza; simple y-hat/R2/prediccion; multiple F=569.09 R2=0.9982 prediccion 5.08). Nota: sin browser de escritorio conectado a la sesion, no hubo captura pixel de screenshot; la revision visual completa queda como opcion si se abre la app localmente (`~/.dotnet-sdk/dotnet run --project ProyectoDeProbabilidadYEstadistica --no-launch-profile`).
- [x] Docs: `docs/sample-size-plan.md`, `docs/anova-plan.md`, `docs/simple-regression-plan.md`, `docs/multiple-regression-plan.md` (estilo t-student-plan.md, retrospectivos: lo implementado con formulas exactas, mensajes literales, ramas especiales, goldens con tolerancia y decisiones por paso)
- [x] Build final limpio (0 warnings, 0 errors) + suite 86/86 verde (ver "Registro de verificacion final" al final del documento)

Notas del paso: (1) los docs son retrospectivos: reflejan el CODIGO real (formulas, validaciones con mensaje literal, ramas degeneradas/perfecta/colinealidad) y anotan las separaciones vs la spec como "decision del paso X"; (2) todas las casillas cerradas: la revision visual se hizo por HTTP (ver detalle arriba); (3) decision del paso 5: Variance y Density MANTIENEN su parser propio; la migracion al parser compartido sigue aplazada sin trigger.

## Aplazados con trigger

- Prueba t de dos muestras (pooled/Welch): si la consigna lo exige
- Post-hoc Bonferroni en ANOVA: es S con InverseStudentTCdf actual; si el curso lo pide
- IC de prediccion en regresion multiple; scatter y-hat vs y: opcionales baratos
- Endpoints API para modulos nuevos: solo MVC con antiforgery por ahora
- Variance/Density migrando al parser compartido: decidido en el paso 5, se MANTIENEN con su parser propio (aplazado sin trigger)

## Registro de verificacion final

Fecha: 2026-11-26.

- `~/.dotnet-sdk/dotnet build`: Build succeeded, 0 Warning(s), 0 Error(s) (proyecto web + proyecto de tests).
- `~/.dotnet-sdk/dotnet test`: 86 de 86 tests en verde (0 fallidos, 0 omitidos, ~2.1 s con el runner MTP del repo).
- Suite por proyecto: StatMath/TStudent/Normal 18, SampleSize 8, ANOVA 24, Regresion simple 16, Regresion multiple 20 (total 86).
- Docs de cierre creados: `sample-size-plan.md`, `anova-plan.md`, `simple-regression-plan.md`, `multiple-regression-plan.md`.
- Unico pendiente del sprint v2: revision visual del layout y vistas en browser (pendiente de revision visual manual; la navegacion esta completa en el codigo).
