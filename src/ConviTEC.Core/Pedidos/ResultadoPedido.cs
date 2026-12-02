
namespace ConviTEC.Core.Pedidos;

// Representa el resultado del procesamiento de un pedido.
public class ResultadoPedido
{
    public bool Aceptado { get; }
    public string? IdPedido { get; }
    public string? Mensaje { get; }
    public string? Motivo { get; }
    public bool PendienteRecuperacion { get; }
    public decimal MontoTotal { get; }


private ResultadoPedido(
    bool aceptado,
    string? idPedido,
    string? mensaje,
    string? motivo,
    decimal montoTotal,
    bool pendienteRecuperacion = false)
{
    Aceptado = aceptado;
    IdPedido = idPedido;
    Mensaje = mensaje;
    Motivo = motivo;
    MontoTotal = montoTotal;

    PendienteRecuperacion =
        pendienteRecuperacion;
}



public static ResultadoPedido EnRecuperacion(
    string idPedido,
    string motivo)
{
    if (string.IsNullOrWhiteSpace(idPedido))
        throw new ArgumentException(
            "El identificador es obligatorio.",
            nameof(idPedido));

    return new ResultadoPedido(
        false,
        idPedido,
        "El pedido está pendiente de recuperación.",
        motivo,
        0m,
        pendienteRecuperacion: true);
}

    // Genera el resultado de un pedido confirmado.
    public static ResultadoPedido Exitoso(Pedido pedido)
    {
        ArgumentNullException.ThrowIfNull(pedido);

        if (pedido.Estado != EstadoPedido.Confirmado)
            throw new InvalidOperationException(
                "El pedido debe estar confirmado.");

        return new ResultadoPedido(
            true,
            pedido.Id,
            "Pedido confirmado correctamente.",
            null,
            pedido.MontoTotal
        );
    }

    // Genera el resultado de un pedido rechazado.
    public static ResultadoPedido Rechazado(string motivo)
    {
        if (string.IsNullOrWhiteSpace(motivo))
            throw new ArgumentException(
                "El motivo es obligatorio.", nameof(motivo));

        return new ResultadoPedido(
            false,
            null,
            null,
            motivo.Trim(),
            0m
        );
    }
}
