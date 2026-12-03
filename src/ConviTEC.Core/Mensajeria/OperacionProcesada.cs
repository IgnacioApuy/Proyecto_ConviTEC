
namespace ConviTEC.Core.Mensajeria;

// Almacena una solicitud procesada y su respuesta original.
internal class OperacionProcesada
{
    public Mensaje Solicitud { get; }

    public Mensaje Respuesta { get; }

    public OperacionProcesada(
        Mensaje solicitud,
        Mensaje respuesta)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(respuesta);

        Solicitud = solicitud;
        Respuesta = respuesta;
    }
}
