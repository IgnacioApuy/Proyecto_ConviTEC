
namespace ConviTEC.Core.Mensajeria;

// Almacena una solicitud procesada y su respuesta.
internal class OperacionProcesadaDto
{
    public required Mensaje Solicitud { get; set; }

    public required Mensaje Respuesta { get; set; }

    public static OperacionProcesadaDto DesdeOperacion(
        OperacionProcesada operacion)
    {
        ArgumentNullException.ThrowIfNull(operacion);

        return new OperacionProcesadaDto
        {
            Solicitud = operacion.Solicitud,
            Respuesta = operacion.Respuesta
        };
    }

    public OperacionProcesada AOperacion()
    {
        if (Solicitud == null || Respuesta == null)
        {
            throw new InvalidDataException(
                "La operación contiene mensajes nulos.");
        }

        if (string.IsNullOrWhiteSpace(
            Solicitud.IdMensaje))
        {
            throw new InvalidDataException(
                "El identificador de la solicitud es inválido.");
        }

        if (Respuesta.IdCorrelacion !=
            Solicitud.IdMensaje)
        {
            throw new InvalidDataException(
                "La respuesta no corresponde a la solicitud.");
        }

        if (Solicitud.SedeOrigen !=
            Respuesta.SedeDestino ||
            Solicitud.SedeDestino !=
            Respuesta.SedeOrigen)
        {
            throw new InvalidDataException(
                "Las sedes de los mensajes no coinciden.");
        }

        if (Solicitud.IdPedido != Respuesta.IdPedido ||
            Solicitud.CodigoProducto != Respuesta.CodigoProducto)
        {
            throw new InvalidDataException(
                "Los datos de los mensajes no coinciden.");
        }

        return new OperacionProcesada(
            Solicitud,
            Respuesta);
    }
}
