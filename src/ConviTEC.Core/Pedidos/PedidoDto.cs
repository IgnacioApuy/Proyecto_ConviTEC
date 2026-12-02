
namespace ConviTEC.Core.Pedidos;

// Representa los datos de un pedido para persistencia.
internal class PedidoDto
{
    public required string Id { get; set; }

    public required DateTime FechaCreacion { get; set; }

    public required string Destino { get; set; }

    public required EstadoPedido Estado { get; set; }

    public required DetallePedidoDto[] Detalles { get; set; }

    public required string[] SedesParticipantes { get; set; }

    public required int TiempoTrasladoMin { get; set; }

    public string? MotivoCancelacion { get; set; }

    // Convierte un pedido a su representación persistible.
    public static PedidoDto DesdePedido(Pedido pedido)
    {
        ArgumentNullException.ThrowIfNull(pedido);

        DetallePedido[] originales = pedido.Detalles;

        DetallePedidoDto[] detalles =
            new DetallePedidoDto[originales.Length];

        for (int i = 0; i < originales.Length; i++)
        {
            detalles[i] = new DetallePedidoDto
            {
                Codigo = originales[i].Codigo,
                Cantidad = originales[i].Cantidad,
                PrecioUnitario = originales[i].PrecioUnitario
            };
        }

        return new PedidoDto
        {
            Id = pedido.Id,
            FechaCreacion = pedido.FechaCreacion,
            Destino = pedido.Destino,
            Estado = pedido.Estado,
            Detalles = detalles,
            SedesParticipantes = pedido.SedesParticipantes,
            TiempoTrasladoMin = pedido.TiempoTrasladoMin,
            MotivoCancelacion = pedido.MotivoCancelacion
        };
    }

    // Convierte los datos almacenados en un pedido funcional.
    public Pedido APedido()
    {
        ArgumentNullException.ThrowIfNull(Detalles);
        ArgumentNullException.ThrowIfNull(SedesParticipantes);

        DetallePedido[] detalles =
            new DetallePedido[Detalles.Length];

        for (int i = 0; i < Detalles.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(Detalles[i]);

            detalles[i] = new DetallePedido(
                Detalles[i].Codigo,
                Detalles[i].Cantidad,
                Detalles[i].PrecioUnitario
            );
        }

        return Pedido.Reconstruir(
            Id,
            FechaCreacion,
            Destino,
            Estado,
            detalles,
            SedesParticipantes,
            TiempoTrasladoMin,
            MotivoCancelacion
        );
    }
}

// Representa los datos persistibles de un detalle.
internal class DetallePedidoDto
{
    public required string Codigo { get; set; }

    public required int Cantidad { get; set; }

    public required decimal PrecioUnitario { get; set; }
}
