namespace ProyectoDeProbabilidadYEstadistica.Models;

// Entradas del modulo de regresion lineal multiple. Alpha y XToPredict se
// enlazan como strings (politica anti-cultura): el servicio parsea
// invariant-first con fallback a la cultura actual. El dataset llega como
// texto crudo (una fila por observacion) y el parser compartido se encarga
// de separarlo; la variable respuesta y siempre es la ultima columna.
public class MultipleRegressionInputViewModel
{
    public string RawDataset { get; set; } = string.Empty;
    public string Alpha { get; set; } = "0.05";
    public string XToPredict { get; set; } = string.Empty;
}
