namespace Pedidos.Domain;

// La API traduce cada una a un código HTTP: 404, 409 o 422.
public class NoEncontradoException(string mensaje) : Exception(mensaje);        // 404
public class EstadoInvalidoException(string mensaje) : Exception(mensaje);      // 409
public class ConcurrenciaException(string mensaje) : Exception(mensaje);        // 409
public class ReglaNegocioException(string mensaje) : Exception(mensaje);        // 422