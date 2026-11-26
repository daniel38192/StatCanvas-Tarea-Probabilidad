namespace ProyectoDeProbabilidadYEstadistica.Services.MultipleRegression;

// Solucion del sistema normal (X'X) beta = X'y: beta-hat y la inversa
// completa de X'X salidas del mismo recorrido de Gauss-Jordan (sin una
// inversion adicional). La inversa se usa despues para la diagonal
// [(X'X)^-1]jj en los errores estandar de los coeficientes.
public sealed record NormalEquationSolution(double[] Beta, double[,] Inverse);
