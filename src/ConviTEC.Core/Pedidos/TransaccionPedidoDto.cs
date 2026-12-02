
namespace ConviTEC.Core.Pedidos;

internal class TransaccionPedidoDto
{
    public required PedidoDto Pedido { get; set; }

    public required EstadoTransaccion Estado { get; set; }

    public required DateTime FechaCreacion { get; set; }

    public required DateTime UltimaActualizacion { get; set; }

    public string? MotivoCancelacion { get; set; }

    public required AsignacionReservaDto[]
        Asignaciones { get; set; }

    public required string[] SedesContactadas { get; set; }

    public required string[] SedesPendientes { get; set; }

    // Convierte una transacción a su representación JSON.
    public static TransaccionPedidoDto DesdeTransaccion(
        TransaccionPedido transaccion)
    {
        AsignacionReserva[] asignaciones =
            transaccion.Plan.Asignaciones;

        AsignacionReservaDto[] datos =
            new AsignacionReservaDto[asignaciones.Length];

        for (int i = 0; i < asignaciones.Length; i++)
        {
            datos[i] =
                AsignacionReservaDto.DesdeAsignacion(
                    asignaciones[i]);
        }

        return new TransaccionPedidoDto
        {
            Pedido = PedidoDto.DesdePedido(
                transaccion.Pedido),

            Estado = transaccion.Estado,

            FechaCreacion = transaccion.FechaCreacion,

            UltimaActualizacion =
                transaccion.UltimaActualizacion,

            MotivoCancelacion =
                transaccion.MotivoCancelacion,

            Asignaciones = datos,

            SedesContactadas =
                transaccion.Plan.SedesContactadas,

            SedesPendientes =
                transaccion.SedesPendientes
        };
    }

    // Reconstruye los objetos utilizados por el sistema.
    public TransaccionPedido ATransaccion()
    {
        if (Pedido == null ||
            Asignaciones == null ||
            SedesContactadas == null ||
            SedesPendientes == null)
        {
            throw new InvalidDataException(
                "La transacción contiene datos incompletos.");
        }

        Pedido pedido = Pedido.APedido();

        // El estado comercial se reconstruye como pendiente.
        // La recuperación posterior reconciliará el historial.
        if (pedido.Estado != EstadoPedido.Pendiente)
        {
            pedido = ConviTEC.Core.Pedidos.Pedido.Reconstruir(
                pedido.Id,
                pedido.FechaCreacion,
                pedido.Destino,
                EstadoPedido.Pendiente,
                pedido.Detalles,
                pedido.SedesParticipantes,
                0,
                null);
        }

        PlanReservas plan = new PlanReservas(pedido.Id);

        for (int i = 0; i < SedesContactadas.Length; i++)
        {
            plan.RegistrarSedeContactada(
                SedesContactadas[i]);
        }

        for (int i = 0; i < Asignaciones.Length; i++)
        {
            AsignacionReservaDto asignacion =
                Asignaciones[i];

            if (asignacion == null)
                throw new InvalidDataException(
                    "Se encontró una asignación nula.");

            bool contactada = false;

            for (int j = 0; j < SedesContactadas.Length; j++)
            {
                if (SedesContactadas[j] ==
                    asignacion.CodigoSede)
                {
                    contactada = true;
                    break;
                }
            }

            if (!contactada)
                throw new InvalidDataException(
                    "La asignación pertenece a una " +
                    "sede no contactada.");

            plan.AgregarAsignacion(
                asignacion.CodigoSede,
                asignacion.CodigoProducto,
                asignacion.Cantidad);
        }

        return TransaccionPedido.Reconstruir(
            pedido,
            plan,
            Estado,
            FechaCreacion,
            UltimaActualizacion,
            MotivoCancelacion,
            SedesPendientes);
    }
}
