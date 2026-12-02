
namespace ConviTEC.Core.Mensajeria;

// Representación persistente de una reserva remota.
internal class ReservaRemotaDto
{
    public required string IdPedido { get; set; }

    public required string SedeOrigen { get; set; }

    public required EstadoReservaRemota Estado { get; set; }

    public static ReservaRemotaDto DesdeReserva(
        ReservaRemota reserva)
    {
        ArgumentNullException.ThrowIfNull(reserva);

        return new ReservaRemotaDto
        {
            IdPedido = reserva.IdPedido,
            SedeOrigen = reserva.SedeOrigen,
            Estado = reserva.Estado
        };
    }

    public ReservaRemota AReserva()
    {
        if (string.IsNullOrWhiteSpace(IdPedido))
        {
            throw new InvalidDataException(
                "El identificador del pedido es inválido.");
        }

        if (string.IsNullOrWhiteSpace(SedeOrigen))
        {
            throw new InvalidDataException(
                "La sede de origen es inválida.");
        }

        if (!Enum.IsDefined(Estado))
        {
            throw new InvalidDataException(
                "El estado de la reserva es inválido.");
        }

        return new ReservaRemota(
            IdPedido,
            SedeOrigen,
            Estado);
    }
}
