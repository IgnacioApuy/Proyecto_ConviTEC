
namespace ConviTEC.Core.Mensajeria;

// Define las operaciones de comunicación entre sedes.
public enum TipoMensaje
{
    ConsultarInventario,
    RespuestaInventario,

    SolicitarReserva,
    RespuestaReserva,

    ConfirmarReserva,
    LiberarReserva,

    RespuestaOperacion,

    ActualizarInventario,

    ConsultarEstadoReserva,
    RespuestaEstadoReserva
}
