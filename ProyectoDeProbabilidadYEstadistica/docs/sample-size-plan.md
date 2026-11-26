# Plan de implementacion: Tamano de muestra n (modulo SampleSize)

Documento retrospectivo del sprint v2: describe lo IMPLEMENTADO y verificado (no lo previsto). Referencias: `docs/plan-implementacion-v2.md` (Paso 1), `docs/t-student-plan.md` (estilo).

## Objetivo

Modulo MVC para calcular el tamano de muestra n necesario para estimar:

- una media poblacional con desviacion estandar conocida (estadistico z),
- una media poblacional con desviacion estandar muestral s (rama t iterativa),
- una proporcion poblacional (estadistico z),

para un nivel de confianza 90/95/99 y un margen de error E, con factor de correccion por poblacion finita (FPC) opcional. El modulo no produce graficas: la vista Result solo despliega valores.

## Estructura

Patron MVC del proyecto (mismo corte que TStudent):

- `Controllers/SampleSize/SampleSizeController.cs` (constructor con `ISampleSizeService`)
- `Models/SampleSize/SampleSizeInputViewModel.cs`
- `Models/SampleSize/SampleSizeCalculationRequest.cs`
- `Models/SampleSize/SampleSizeResultViewModel.cs`
- `Services/SampleSize/ISampleSizeService.cs`
- `Services/SampleSize/SampleSizeService.cs`
- `Views/SampleSize/Index.cshtml`
- `Views/SampleSize/Result.cshtml`

Registrado como singleton en `Program.cs`: `builder.Services.AddSingleton<ISampleSizeService, SampleSizeService>();`

## Alcance tecnico

### 1. Entrada (politica anti-cultura)

Todos los campos numericos se enlazan como `string` y se parsean DENTRO del servicio (invariant-first con fallback a la cultura actual, mismo criterio de `SampleTextParser`). Nunca binding tipado de numeros (evita problemas de coma decimal segun cultura).

- `Goal` (`<select>`): `media-sigma` ("Media con sigma conocida (z)", default), `media-t` ("Media con s muestral (t)"), `proporcion` ("Proporcion (z)"). Se normaliza con trim + lowercase.
- `ConfidenceLevel` (`<select>`): `90` -> alpha 0.10, `95` -> alpha 0.05 (default), `99` -> alpha 0.01.
- `MarginOfError`: E del estimador.
- `PopulationSigma` (solo goal `media-sigma`), `SampleStdDev` (solo goal `media-t`).
- `EstimatedProportion` (solo goal `proporcion`, default "0.5").
- `PopulationSize`: N opcional; si el campo llega vacio no se valida y no hay FPC.

### 2. Calculos

- z critico: `z = StatMath.InverseStandardNormalCdf(1 - alpha/2)`.
- n0 continuo por rama:
  - `media-sigma`: `n0 = z^2 * sigma^2 / E^2`
  - `media-t`: `n0 = z^2 * s^2 / E^2` (solo arranque del ciclo)
  - `proporcion`: `n0 = z^2 * p * q / E^2` con q = 1 - p
- Overflow guardado: n0 no finito o mayor que `int.MaxValue` devuelve error en la clave `MarginOfError`: "Los valores ingresados producen un tamano de muestra demasiado grande. Revisa la escala de la desviacion frente al margen de error."

### 3. Techos y orden de aplicacion

- Ramas z (`media-sigma` y `proporcion`): `n = Ceiling(n0)` y FIN.
- Rama t: techo de cada paso del ciclo (el ciclo necesita df entero); el arranque usa `Math.Max(Ceiling(n0), 2)`.
- Ceiling solo al final de cada rama; NUNCA se aplica FPC al n continuo.

### 4. Rama t iterativa (media con s)

Bucle con tope `MaxIterations = 50`:

1. `t = StatMath.InverseStudentTCdf(1 - alpha/2, current - 1)` (df del n visitado).
2. `continuousNext = t^2 * s^2 / E^2`; `next = Math.Max(Ceiling(continuousNext), 2)` (o `int.MaxValue` si no finito / overflow).
3. `next == current` -> parada estable.
4. `next` ya visitado -> ciclo de dos puntos: se conserva el MAYOR de los dos (`current = Math.Max(current, next)`) y se rompe.
5. En otro caso se agrega a `visited` y se continua.

Al salir: `df = final - 1`, critico final `t = InverseStudentTCdf(1 - alpha/2, df)` y el FPC (si N) se aplica sobre el n FINAL del ciclo (no durante la iteracion). El resultado expone `Iterations` y el techo del arranque z en `CeiledSampleSize`.

### 5. FPC (poblacion finita)

`n_ajustado = n / (1 + (n - 1) / N)` aplicado SIEMPRE sobre un n ya entero (`ApplyFpc`), luego `Ceiling`; devuelve null cuando N no fue indicada. El n adoptado por la vista es `AdoptedSampleSize = FinalSampleSizeWithFpc ?? FinalSampleSize`.

### 6. Validaciones (mensajes literales, keyeados por propiedad)

- goal invalido -> `Goal`: "Selecciona un objetivo de muestreo valido."
- confianza fuera de {90,95,99} -> `ConfidenceLevel`: "Selecciona un nivel de confianza valido."
- E <= 0 o no numerico -> `MarginOfError`: "Ingresa un margen de error valido mayor que cero."
- sigma / s (unicamente la del goal elegido) -> `PopulationSigma` o `SampleStdDev`: "Ingresa una desviacion estandar valida mayor que cero."
- proporciones fuera de [0,1] -> `EstimatedProportion`: "Ingresa una proporcion estimada entre 0 y 1."
  - CASO ESPECIAL: p = 0 o p = 1 NO es error: se registra `ProportionSubstituted` y se calcula con p = 0.5 (regla de clase); la vista muestra la nota "La proporcion ingresada (p = {p}) es 0 o 1; se sustituyo por 0.5 para el calculo."
- N indicada invalida -> `PopulationSize`: "Ingresa un tamano poblacional valido: entero mayor o igual a 2." (exige finito, casi entero con tolerancia 1e-9, >= 2 y <= int.MaxValue; N invalida SOLO si fue indicada).

### 7. Resultado mostrado (SampleSizeResultViewModel)

Formula usada (`FormulaText`, menciona la FPC cuando N fue indicada), nivel ("90/95/99"), tipo y valor del critico (`z` o `t`), df e iteraciones (rama t), E, n0 continuo (`ContinuousSampleSize`), techo (`CeiledSampleSize`), n final sin FPC (`FinalSampleSize`), N, n con FPC (`FinalSampleSizeWithFpc`), sigma usada, proporciones/usa sustituida, y el margen RECALCULADO con el n adoptado (`CheckedMarginOfError`):

- `media-sigma`: `z * sigma / sqrt(n_adoptado)`
- `media-t`: `t_final * s / sqrt(n_adoptado)`
- `proporcion`: `z * sqrt(p * q / n_adoptado)`

### 8. Integracion

- `_Layout.cshtml`: entrada "Tamano de muestra" en el dropdown de herramientas; `isToolsSection` incluye `SampleSize`.
- `Views/Home/Index.cshtml`: tarjeta "Tamano de muestra" con la sinopsis del calculo y el FPC; el chip superior queda "10 modulos".

## Cambios por archivo

### Nuevos

- `Controllers/SampleSize/SampleSizeController.cs`: `Index` (GET) y `Calculate` (POST con `[ValidateAntiForgeryToken]`); los errores del servicio van a `ModelState` con su clave de propiedad y re-renderizan `Index`.
- `Models/SampleSize/SampleSizeInputViewModel.cs` (strings, defaults "media-sigma"/"95"/"0.5")
- `Models/SampleSize/SampleSizeCalculationRequest.cs`
- `Models/SampleSize/SampleSizeResultViewModel.cs` (incluye `AdoptedSampleSize` calculado)
- `Services/SampleSize/ISampleSizeService.cs`
- `Services/SampleSize/SampleSizeService.cs` (todo el calculo; delega en `StatMath.InverseStandardNormalCdf` e `InverseStudentTCdf`)
- `Views/SampleSize/Index.cshtml` (form con selects goal/confianza; campos mostrados segun goal)
- `Views/SampleSize/Result.cshtml` (sin SVG: tabla de valores y notas)
- `ProyectoDeProbabilidadYEstadistica.Tests/SampleSizeGoldenTests.cs` (8 tests)

### Existentes modificados

- `Program.cs`: registro singleton del servicio.
- `Views/Shared/_Layout.cshtml`: nav + `isToolsSection`.
- `Views/Home/Index.cshtml`: tarjeta y chip de modulos (7 -> 8 en su momento; hoy el contador global es 10).

## Casos de prueba verificados (goldens)

Suite: `ProyectoDeProbabilidadYEstadistica.Tests/SampleSizeGoldenTests.cs`, 8 tests, contra el servicio directamente (entradas como strings, igual que el binding del formulario). Tolerancias: z ±1e-8 (igual que NormalTolerance de StatMath), t ±1e-6, n0 continuo ±1e-4 (el cuadrado de z amplifica su error ~2e-8 hasta ~5e-6 al multiplicar por 25).

1. `MediaConSigmaCasos95`: 95%, E=3, sigma=15 -> n=97 (n0=96.0364707 ±1e-4), critico z=1.959963984540054 ±1e-8, sin FPC (`FinalSampleSizeWithFpc` null), sin df/iteraciones (rama z).
2. `Proporcion50Casos95`: 95%, E=0.05, p=0.5 -> n=385 (n0=384.1459), `ProportionUsed`=0.5, sin sustitucion.
3. `MediaConSRamaTIterativa95`: 95%, E=3, s=15 -> n=99 con df=98 y t=1.984467 ±1e-6; arranque z con techo 97 (`CeiledSampleSize`=97) y `Iterations` entre 1 y 50; secuencia real 97 -> df 96 -> 99 -> df 98 estable.
4. `MediaConSigmaConFpc`: 95%, E=3, sigma=15, N=1000 -> n sin FPC 97; n con FPC 89 (97/(1+96/1000)=88.5036 -> 89); adoptado 89.
5. `ProporcionConFpc`: 95%, E=0.05, p=0.5, N=1000 -> 385 sin FPC; 279 con FPC (385/1.384=278.179 -> 279); adoptado 279.
6. `Confianza90CasosCriticos`: 90%, E=2, sigma=10 -> n=68, z=1.6448536269514722 ±1e-8, texto de nivel "90".
7. `ProporcionUnoSeSustituyePorCeroCinco`: 95%, E=0.05, p=1 -> n=385 (calculado con p=0.5), `ProportionSubstituted` true y nota no vacia.
8. `ErroresDeCampos`: E=0 -> clave `MarginOfError`; s=0 -> `SampleStdDev`; goal "varianza" -> `Goal`; N=1 -> `PopulationSize`.

Complemento del parser compartido (mismas garantias del paso 0): entradas invariant-first con fallback a cultura actual.

## Notas de precision y decisiones

- Decision anti-cultura (paso 1): campos numericos como `string` con parseo en el servicio; unica fuente de verdad de formato, igual que el parser de texto compartido.
- Decision FPC sobre n techo (paso 1): el factor correccion se aplica SIEMPRE sobre un n entero (techo en ramas z/proporcion; n final del ciclo en rama t). Aplicarlo al continuo produce n demasiado optimistas y df no enteros.
- Decision ciclo t con techo por paso: el punto de parada debe ser entero para que df sea entero; el arranque z usa `Math.Max(ceil, 2)` para que df >= 1 desde el primer paso.
- Decision ciclo de dos puntos: si la iteracion oscila entre dos valores se publica el mayor (estimacion conservadora) en vez de fallar.
- Decision validacion por goal: solo se validan los campos activos del objetivo elegido; N se valida solo si el usuario la escribio.
- Decision p = 0/1: aviso docente y sustitucion por 0.5, no error (el caso p = 0.5 es el peor escenario de clase).
- E recalculado con el n ADOPTADO (con FPC) para que el usuario vea el margen real que entrega el n final, no el del n sin corregir.
- El modulo no renderiza SVG a proposito: sus resultados son discretos (n y su verificacion), no curvas.
