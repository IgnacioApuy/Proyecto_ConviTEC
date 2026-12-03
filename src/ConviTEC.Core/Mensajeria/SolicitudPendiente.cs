
namespace ConviTEC.Core.Mensajeria;

// Representa una solicitud que espera una respuesta remota.
internal class SolicitudPendiente
{
    public Mensaje Solicitud { get; }

    public TipoMensaje TipoRespuestaEsperada { get; }

    public TaskCompletionSource<Mensaje> Completion { get; }

    public SolicitudPendiente(
        Mensaje solicitud,
        TipoMensaje tipoRespuestaEsperada)
    {
        Solicitud = solicitud;

        TipoRespuestaEsperada = tipoRespuestaEsperada;

        Completion = new TaskCompletionSource<Mensaje>(
            TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
