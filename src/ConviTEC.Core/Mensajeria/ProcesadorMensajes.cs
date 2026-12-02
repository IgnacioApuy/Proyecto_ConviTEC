
using ConviTEC.Core.Contratos;
using ConviTEC.Core.Estructuras;
namespace ConviTEC.Core.Mensajeria;

// Procesa las solicitudes recibidas de otras sedes.
public class ProcesadorMensajes
{
    private readonly IInventario _inventario;
    private readonly IMensajeria _mensajeria;
    private readonly string _codigoSede;
    private readonly RegistroOperaciones _registro =
    new RegistroOperaciones();

private readonly Lista<ReservaRemota> _reservasRemotas =
    new Lista<ReservaRemota>();

private readonly object _candado = new object();

    // Notifica la llegada de una respuesta.
    public event Action<Mensaje>? RespuestaRecibida;

    public ProcesadorMensajes(
        IInventario inventario,
        IMensajeria mensajeria,
        string codigoSede)
    {
        ArgumentNullException.ThrowIfNull(inventario);
        ArgumentNullException.ThrowIfNull(mensajeria);

        if (string.IsNullOrWhiteSpace(codigoSede))
            throw new ArgumentException(
                "El código de sede es obligatorio.",
                nameof(codigoSede));

        _inventario = inventario;
        _mensajeria = mensajeria;
        _codigoSede = codigoSede.Trim().ToUpperInvariant();
    }

private ReservaRemota? BuscarReservaRemota(
    string idPedido,
    string sedeOrigen)
{
    for (int i = 0; i < _reservasRemotas.Cantidad; i++)
    {
        ReservaRemota reserva = _reservasRemotas[i];

        if (reserva.IdPedido == idPedido &&
            reserva.SedeOrigen == sedeOrigen)
        {
            return reserva;
        }
    }

    return null;
}


    // Registra el procesador como receptor de mensajes.
    public void Iniciar()
    {
        _mensajeria.SuscribirRecepcion(Procesar);
    }

    // Determina la operación que debe ejecutarse.
    
public void Procesar(Mensaje mensaje)
{
    ArgumentNullException.ThrowIfNull(mensaje);

    if (mensaje.SedeDestino != _codigoSede)
        throw new InvalidDataException(
            "El mensaje pertenece a otra sede.");

    if (string.IsNullOrWhiteSpace(mensaje.IdMensaje) ||
        string.IsNullOrWhiteSpace(mensaje.SedeOrigen))
    {
        throw new InvalidDataException(
            "El mensaje contiene identificadores inválidos.");
    }

    // Las respuestas no ejecutan operaciones de inventario.
    switch (mensaje.Tipo)
    {
        case TipoMensaje.RespuestaInventario:
        case TipoMensaje.RespuestaReserva:
        case TipoMensaje.RespuestaOperacion:
        case TipoMensaje.RespuestaEstadoReserva:

            RespuestaRecibida?.Invoke(mensaje);
            return;
    }

    lock (_candado)
    {
        // Comprobar si la solicitud ya fue procesada.
        Mensaje? respuestaAnterior =
            _registro.BuscarRespuesta(mensaje);

        if (respuestaAnterior != null)
        {
            _mensajeria.Enviar(
                respuestaAnterior.SedeDestino,
                respuestaAnterior);

            return;
        }

        switch (mensaje.Tipo)
        {
            case TipoMensaje.ConsultarInventario:
                ProcesarConsulta(mensaje);
                break;

            case TipoMensaje.SolicitarReserva:
                ProcesarReserva(mensaje);
                break;

            case TipoMensaje.ConfirmarReserva:
                ProcesarConfirmacion(mensaje);
                break;

            case TipoMensaje.LiberarReserva:
                ProcesarLiberacion(mensaje);
                break;

            case TipoMensaje.ConsultarEstadoReserva:
                ProcesarConsultaEstado(mensaje);
                break;

            default:
                throw new NotSupportedException(
                    $"Mensaje no implementado: {mensaje.Tipo}");
        }
    }
}


    // Consulta la disponibilidad de un producto.
    private void ProcesarConsulta(Mensaje solicitud)
    {
        if (string.IsNullOrWhiteSpace(
            solicitud.CodigoProducto))
        {
            EnviarRespuesta(
                solicitud,
                TipoMensaje.RespuestaInventario,
                false,
                motivo: "Código de producto inválido.");

            return;
        }

        var producto = _inventario.BuscarProducto(
            solicitud.CodigoProducto);

        if (producto == null)
        {
            EnviarRespuesta(
                solicitud,
                TipoMensaje.RespuestaInventario,
                false,
                motivo: "El producto no existe.");

            return;
        }

        int disponible = _inventario.Disponibilidad(
            producto.Codigo);

        EnviarRespuesta(
            solicitud,
            TipoMensaje.RespuestaInventario,
            true,
            cantidad: disponible);
    }

    // Intenta reservar productos para otra sede.
    
private void ProcesarReserva(Mensaje solicitud)
{
    if (string.IsNullOrWhiteSpace(solicitud.IdPedido) ||
        string.IsNullOrWhiteSpace(solicitud.CodigoProducto) ||
        solicitud.Cantidad <= 0)
    {
        EnviarRespuesta(
            solicitud,
            TipoMensaje.RespuestaReserva,
            false,
            motivo: "Datos de reserva inválidos.");

        return;
    }

    ReservaRemota? reserva = BuscarReservaRemota(
        solicitud.IdPedido,
        solicitud.SedeOrigen);

    // Impedir nuevas reservas de pedidos finalizados.
    if (reserva != null &&
        reserva.Estado != EstadoReservaRemota.Reservada)
    {
        EnviarRespuesta(
            solicitud,
            TipoMensaje.RespuestaReserva,
            false,
            motivo: "Las reservas del pedido ya fueron finalizadas.");

        return;
    }

    bool reservado = _inventario.Reservar(
        solicitud.IdPedido,
        solicitud.CodigoProducto,
        solicitud.Cantidad);

    if (reservado && reserva == null)
    {
        _reservasRemotas.Agregar(
            new ReservaRemota(
                solicitud.IdPedido,
                solicitud.SedeOrigen,
                EstadoReservaRemota.Reservada));
    }

    EnviarRespuesta(
        solicitud,
        TipoMensaje.RespuestaReserva,
        reservado,
        cantidad: reservado ? solicitud.Cantidad : 0,
        motivo: reservado
            ? null
            : "No fue posible realizar la reserva.");
}


    // Confirma las reservas de un pedido.
    
private void ProcesarConfirmacion(Mensaje solicitud)
{
    if (string.IsNullOrWhiteSpace(solicitud.IdPedido))
    {
        EnviarRespuesta(
            solicitud,
            TipoMensaje.RespuestaOperacion,
            false,
            motivo: "Identificador de pedido inválido.");

        return;
    }

    ReservaRemota? reserva = BuscarReservaRemota(
        solicitud.IdPedido,
        solicitud.SedeOrigen);

    if (reserva == null ||
        reserva.Estado == EstadoReservaRemota.Liberada)
    {
        EnviarRespuesta(
            solicitud,
            TipoMensaje.RespuestaOperacion,
            false,
            motivo: "No existen reservas activas.");

        return;
    }

    // Una confirmación repetida no descuenta nuevamente.
    if (reserva.Estado == EstadoReservaRemota.Confirmada)
    {
        EnviarRespuesta(
            solicitud,
            TipoMensaje.RespuestaOperacion,
            true);

        return;
    }

    bool confirmado = _inventario.Confirmar(
        solicitud.IdPedido);

    if (confirmado)
        reserva.Estado = EstadoReservaRemota.Confirmada;

    EnviarRespuesta(
        solicitud,
        TipoMensaje.RespuestaOperacion,
        confirmado,
        motivo: confirmado
            ? null
            : "No fue posible confirmar las reservas.");
}


    // Libera todas las reservas asociadas al pedido.
    
private void ProcesarLiberacion(Mensaje solicitud)
{
    if (string.IsNullOrWhiteSpace(solicitud.IdPedido))
    {
        EnviarRespuesta(
            solicitud,
            TipoMensaje.RespuestaOperacion,
            false,
            motivo: "Identificador de pedido inválido.");

        return;
    }

    ReservaRemota? reserva = BuscarReservaRemota(
        solicitud.IdPedido,
        solicitud.SedeOrigen);

    if (reserva?.Estado == EstadoReservaRemota.Confirmada)
    {
        EnviarRespuesta(
            solicitud,
            TipoMensaje.RespuestaOperacion,
            false,
            motivo: "El pedido ya fue confirmado.");

        return;
    }

    if (reserva?.Estado == EstadoReservaRemota.Liberada)
    {
        EnviarRespuesta(
            solicitud,
            TipoMensaje.RespuestaOperacion,
            true);

        return;
    }

    _inventario.Liberar(solicitud.IdPedido);

    if (reserva == null)
    {
        _reservasRemotas.Agregar(
            new ReservaRemota(
                solicitud.IdPedido,
                solicitud.SedeOrigen,
                EstadoReservaRemota.Liberada));
    }
    else
    {
        reserva.Estado = EstadoReservaRemota.Liberada;
    }

    EnviarRespuesta(
        solicitud,
        TipoMensaje.RespuestaOperacion,
        true);
}

private void ProcesarConsultaEstado(Mensaje solicitud)
{
    if (string.IsNullOrWhiteSpace(solicitud.IdPedido))
    {
        EnviarRespuesta(
            solicitud,
            TipoMensaje.RespuestaEstadoReserva,
            false,
            motivo: "Identificador de pedido inválido.");

        return;
    }

    ReservaRemota? reserva = BuscarReservaRemota(
        solicitud.IdPedido,
        solicitud.SedeOrigen);

    Mensaje respuesta = new Mensaje
    {
        Tipo = TipoMensaje.RespuestaEstadoReserva,
        SedeOrigen = _codigoSede,
        SedeDestino = solicitud.SedeOrigen,

        IdCorrelacion = solicitud.IdMensaje,
        IdPedido = solicitud.IdPedido,

        Exitoso = true,
        Datos = reserva == null
            ? "NoRegistrada"
            : reserva.Estado.ToString()
    };

    _registro.Registrar(solicitud, respuesta);

    _mensajeria.Enviar(
        respuesta.SedeDestino,
        respuesta);
}



    // Construye y envía una respuesta a la sede solicitante.
    private void EnviarRespuesta(
        Mensaje solicitud,
        TipoMensaje tipo,
        bool exitoso,
        int cantidad = 0,
        string? motivo = null)
    {
        Mensaje respuesta = new Mensaje
        {
            Tipo = tipo,
            SedeOrigen = _codigoSede,
            SedeDestino = solicitud.SedeOrigen,

            IdCorrelacion = solicitud.IdMensaje,
            IdPedido = solicitud.IdPedido,
            CodigoProducto = solicitud.CodigoProducto,

            Cantidad = cantidad,
            Exitoso = exitoso,
            Motivo = motivo
        };

        // Registrar antes de intentar enviar la respuesta.
_registro.Registrar(solicitud, respuesta);

_mensajeria.Enviar(
    respuesta.SedeDestino,
    respuesta);
    }
}
