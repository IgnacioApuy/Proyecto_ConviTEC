
namespace ConviTEC.Core.Pedidos;

// Representa el resultado de una operación
// realizada en una sede.
public class ResultadoOperacionSede
{
    public string CodigoSede { get; }

    public bool Exitoso { get; }

    public bool ResultadoDesconocido { get; }

    public string? Motivo { get; }

    public ResultadoOperacionSede(
        string codigoSede,
        bool exitoso,
        bool resultadoDesconocido = false,
        string? motivo = null)
    {
        CodigoSede = codigoSede;
        Exitoso = exitoso;
        ResultadoDesconocido = resultadoDesconocido;
        Motivo = motivo;
    }
}
