
namespace ConviTEC.Core.Mensajeria;

// Representa un mensaje intercambiado entre sedes.
public class Mensaje
{
    public string IdMensaje { get; init; } =
        Guid.NewGuid().ToString("N");

    public string? IdCorrelacion { get; init; }

    public required TipoMensaje Tipo { get; init; }

    public required string SedeOrigen { get; init; }

    public required string SedeDestino { get; init; }

    public DateTime FechaCreacion { get; init; } =
        DateTime.UtcNow;

    public string? IdPedido { get; init; }

    public string? CodigoProducto { get; init; }

    public int Cantidad { get; init; }

    public bool? Exitoso { get; init; }

    public string? Motivo { get; init; }

    public string? Datos { get; init; }
}
