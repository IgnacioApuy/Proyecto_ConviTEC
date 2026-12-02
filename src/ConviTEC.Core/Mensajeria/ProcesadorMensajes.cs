
using ConviTEC.Core.Contratos;
using ConviTEC.Core.Estructuras;
using System.Text.Json;
using System.Text.Json.Serialization;
using ConviTEC.Core.Persistencia;
namespace ConviTEC.Core.Mensajeria;

// Procesa las solicitudes recibidas de otras sedes.
public class ProcesadorMensajes
{
    private readonly IInventario _inventario;

private readonly ServicioPersistencia? _persistencia;

public PersistenciaOperacionesRemotas PersistenciaRemota
{
    get;
}

private static readonly JsonSerializerOptions _opcionesJson =
    new JsonSerializerOptions
    {
        WriteIndented = true,

        PropertyNamingPolicy =
            JsonNamingPolicy.CamelCase,

        Converters =
        {
            new JsonStringEnumConverter(
                allowIntegerValues: false)
        }
    };

    private readonly SincronizadorInventario? _sincronizador;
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
    string codigoSede,
    SincronizadorInventario? sincronizador = null,
    ServicioPersistencia? persistencia = null)
{
    ArgumentNullException.ThrowIfNull(inventario);
    ArgumentNullException.ThrowIfNull(mensajeria);

    if (string.IsNullOrWhiteSpace(codigoSede))
    {
        throw new ArgumentException(
            "El código de sede es obligatorio.",
            nameof(codigoSede));
    }

    _inventario = inventario;
    _mensajeria = mensajeria;
    _codigoSede = codigoSede.Trim().ToUpperInvariant();

    _sincronizador = sincronizador;
    _persistencia = persistencia;

    PersistenciaRemota =
        new PersistenciaOperacionesRemotas(this);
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


internal string SerializarOperaciones()
{
    lock (_candado)
    {
        OperacionProcesada[] operaciones =
            _registro.ObtenerTodas();

        OperacionProcesadaDto[] operacionesDto =
            new OperacionProcesadaDto[operaciones.Length];

        for (int i = 0; i < operaciones.Length; i++)
        {
            operacionesDto[i] =
                OperacionProcesadaDto.DesdeOperacion(
                    operaciones[i]);
        }

        ReservaRemotaDto[] reservasDto =
            new ReservaRemotaDto[
                _reservasRemotas.Cantidad];

        for (int i = 0; i < _reservasRemotas.Cantidad; i++)
        {
            reservasDto[i] =
                ReservaRemotaDto.DesdeReserva(
                    _reservasRemotas[i]);
        }

        OperacionesRemotasDto datos =
            new OperacionesRemotasDto
            {
                Operaciones = operacionesDto,
                Reservas = reservasDto
            };

        return JsonSerializer.Serialize(
            datos,
            _opcionesJson);
    }
}


internal void ReconstruirOperaciones(string json)
{
    if (string.IsNullOrWhiteSpace(json))
    {
        throw new InvalidDataException(
            "El archivo de operaciones remotas está vacío.");
    }

    OperacionesRemotasDto datos =
        JsonSerializer.Deserialize<OperacionesRemotasDto>(
            json,
            _opcionesJson)
        ?? throw new InvalidDataException(
            "No se pudieron reconstruir las operaciones.");

    if (datos.Operaciones == null ||
        datos.Reservas == null)
    {
        throw new InvalidDataException(
            "El archivo contiene listas inválidas.");
    }

    OperacionProcesada[] operaciones =
        new OperacionProcesada[datos.Operaciones.Length];

    for (int i = 0; i < datos.Operaciones.Length; i++)
    {
        if (datos.Operaciones[i] == null)
        {
            throw new InvalidDataException(
                "Se encontró una operación nula.");
        }

        operaciones[i] =
            datos.Operaciones[i].AOperacion();

        if (operaciones[i].Solicitud.SedeDestino
            != _codigoSede)
        {
            throw new InvalidDataException(
                "La operación pertenece a otra sede.");
        }
    }

    Lista<ReservaRemota> nuevasReservas =
        new Lista<ReservaRemota>();

    for (int i = 0; i < datos.Reservas.Length; i++)
    {
        if (datos.Reservas[i] == null)
        {
            throw new InvalidDataException(
                "Se encontró una reserva nula.");
        }

        ReservaRemota reserva =
            datos.Reservas[i].AReserva();

        if (reserva.SedeOrigen == _codigoSede)
        {
            throw new InvalidDataException(
                "Una reserva remota no puede pertenecer " +
                "a la propia sede.");
        }

        for (int j = 0; j < nuevasReservas.Cantidad; j++)
        {
            if (nuevasReservas[j].IdPedido ==
                reserva.IdPedido &&
                nuevasReservas[j].SedeOrigen ==
                reserva.SedeOrigen)
            {
                throw new InvalidDataException(
                    "Existen reservas remotas duplicadas.");
            }
        }

        nuevasReservas.Agregar(reserva);
    }

    lock (_candado)
    {
        _registro.Reconstruir(operaciones);

        _reservasRemotas.Limpiar();

        for (int i = 0; i < nuevasReservas.Cantidad; i++)
        {
            _reservasRemotas.Agregar(
                nuevasReservas[i]);
        }
    }
}

private void GuardarOperaciones()
{
    _persistencia?.Guardar(PersistenciaRemota);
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

// Las sincronizaciones actualizan únicamente
// el catálogo global.

if (mensaje.Tipo ==
    TipoMensaje.SolicitarSincronizacion)
{
    if (_sincronizador == null)
    {
        throw new InvalidOperationException(
            "El sincronizador no está configurado.");
    }

    _sincronizador.ProcesarSolicitud(mensaje);

    return;
}

if (mensaje.Tipo == TipoMensaje.ActualizarInventario)
{
    if (_sincronizador == null)
    {
        throw new InvalidOperationException(
            "El sincronizador no está configurado.");
    }

    _sincronizador.ProcesarActualizacion(mensaje);

    return;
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
    // Garantizar que el registro se guarde antes
    // de reenviar una respuesta almacenada.
    GuardarOperaciones();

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


private void NotificarCambioInventario()
{
    if (_sincronizador == null)
        return;

    try
    {
        _sincronizador.DifundirInventario();
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(
            $"Error notificando cambio de inventario: " +
            $"{ex.Message}");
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
    if (reservado)
{
    NotificarCambioInventario();
}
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
    if (confirmado)
{
    NotificarCambioInventario();
}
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
        NotificarCambioInventario();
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

GuardarOperaciones();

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

// Registrar el resultado de la operación.
_registro.Registrar(solicitud, respuesta);

// Persistir antes de responder.
GuardarOperaciones();

// Enviar el resultado a la sede coordinadora.
_mensajeria.Enviar(
    respuesta.SedeDestino,
    respuesta);

    }
}
