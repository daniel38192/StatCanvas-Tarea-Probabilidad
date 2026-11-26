namespace ProyectoDeProbabilidadYEstadistica.Models;

// Entradas del modulo de regresion lineal simple. Alpha y XToPredict se
// enlazan como strings (politica anti-cultura): el servicio parsea
// invariant-first con fallback a la cultura actual. Los pares llegan como
// texto crudo (una linea por par) y el parser compartido se encarga de
// separarlos; la columna 1 (la ultima) es y.
public class SimpleRegressionInputViewModel
{
    public string RawPairs { get; set; } = string.Empty;
    public string Alpha { get; set; } = "0.05";
    public string XToPredict { get; set; } = string.Empty;
}
