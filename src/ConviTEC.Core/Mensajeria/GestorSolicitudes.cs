
using ConviTEC.Core.Contratos;
using ConviTEC.Core.Estructuras;

namespace ConviTEC.Core.Mensajeria;

// Administra las solicitudes enviadas a otras sedes.
public class GestorSolicitudes : IDisposable
{
    private readonly IMensajeria _mensajeria;
    private readonly ProcesadorMensajes _procesador;
    private readonly string _codigoSede;

    private readonly Lista<SolicitudPendiente> _pendientes =
        new Lista<SolicitudPendiente>();

    private readonly object _candado = new object();

    private bool _disposed;

    public GestorSolicitudes(
        IMensajeria mensajeria,
        ProcesadorMensajes procesador,
        string codigoSede)
    {
        ArgumentNullException.ThrowIfNull(mensajeria);
        ArgumentNullException.ThrowIfNull(procesador);

        if (string.IsNullOrWhiteSpace(codigoSede))
            throw new ArgumentException(
                "El código de sede es obligatorio.",
                nameof(codigoSede));

        _mensajeria = mensajeria;
        _procesador = procesador;
        _codigoSede = codigoSede.Trim().ToUpperInvariant();

        _procesador.RespuestaRecibida += ProcesarRespuesta;
    }

    // Envía una solicitud y espera su respuesta.
    public async Task<Mensaje> SolicitarAsync(
        Mensaje solicitud,
        TimeSpan? tiempoEspera = null,
        int maxIntentos = 3,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        if (solicitud.SedeOrigen != _codigoSede)
            throw new ArgumentException(
                "La sede origen es incorrecta.");

        if (string.IsNullOrWhiteSpace(solicitud.IdMensaje))
            throw new ArgumentException(
                "El identificador del mensaje es obligatorio.");

        if (string.IsNullOrWhiteSpace(solicitud.SedeDestino))
            throw new ArgumentException(
                "La sede destino es obligatoria.");

        if (maxIntentos < 1)
            throw new ArgumentOutOfRangeException(
                nameof(maxIntentos));

        TimeSpan espera =
            tiempoEspera ?? TimeSpan.FromSeconds(5);

        if (espera <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(
                nameof(tiempoEspera));

        TipoMensaje tipoEsperado =
            ObtenerTipoRespuesta(solicitud.Tipo);

        SolicitudPendiente pendiente =
            new SolicitudPendiente(
                solicitud,
                tipoEsperado);

        lock (_candado)
        {
            if (_disposed)
                throw new ObjectDisposedException(
                    nameof(GestorSolicitudes));

            for (int i = 0; i < _pendientes.Cantidad; i++)
            {
                if (_pendientes[i].Solicitud.IdMensaje ==
                    solicitud.IdMensaje)
                {
                    throw new InvalidOperationException(
                        "La solicitud ya está pendiente.");
                }
            }

            _pendientes.Agregar(pendiente);
        }

        try
        {
            for (int intento = 1;
                 intento <= maxIntentos;
                 intento++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (pendiente.Completion.Task.IsCompleted)
                    return await pendiente.Completion.Task;

                // Reutilizar el mensaje original.
                _mensajeria.Enviar(
                    solicitud.SedeDestino,
                    solicitud);

                try
                {
                    return await pendiente.Completion.Task
                        .WaitAsync(
                            espera,
                            cancellationToken);
                }
                catch (TimeoutException)
                    when (intento < maxIntentos)
                {
                    Console.WriteLine(
                        $"Reintentando solicitud " +
                        $"{solicitud.IdMensaje}. " +
                        $"Intento {intento + 1}.");
                }
            }

            throw new TimeoutException(
                "No se recibió respuesta de la sede remota.");
        }
        finally
        {
            lock (_candado)
            {
                _pendientes.Eliminar(pendiente);
            }
        }
    }

    // Correlaciona una respuesta con su solicitud.
    private void ProcesarRespuesta(Mensaje respuesta)
    {
        if (string.IsNullOrWhiteSpace(
            respuesta.IdCorrelacion))
        {
            return;
        }

        lock (_candado)
        {
            if (_disposed)
                return;

            for (int i = 0; i < _pendientes.Cantidad; i++)
            {
                SolicitudPendiente pendiente =
                    _pendientes[i];

                Mensaje solicitud = pendiente.Solicitud;

                if (solicitud.IdMensaje !=
                    respuesta.IdCorrelacion)
                {
                    continue;
                }

                if (respuesta.Tipo !=
                    pendiente.TipoRespuestaEsperada)
                {
                    continue;
                }

                if (respuesta.SedeOrigen !=
                    solicitud.SedeDestino ||
                    respuesta.SedeDestino !=
                    solicitud.SedeOrigen)
                {
                    continue;
                }

                if (respuesta.IdPedido != solicitud.IdPedido ||
                    respuesta.CodigoProducto !=
                    solicitud.CodigoProducto)
                {
                    continue;
                }

                if (!respuesta.Exitoso.HasValue)
                    continue;

                pendiente.Completion.TrySetResult(respuesta);

                return;
            }
        }
    }

    // Determina el tipo de respuesta esperado.
    private static TipoMensaje ObtenerTipoRespuesta(
        TipoMensaje tipo)
    {
        return tipo switch
        {
            TipoMensaje.ConsultarInventario =>
                TipoMensaje.RespuestaInventario,

            TipoMensaje.SolicitarReserva =>
                TipoMensaje.RespuestaReserva,

            TipoMensaje.ConfirmarReserva =>
                TipoMensaje.RespuestaOperacion,

            TipoMensaje.LiberarReserva =>
                TipoMensaje.RespuestaOperacion,

            TipoMensaje.ConsultarEstadoReserva =>
                TipoMensaje.RespuestaEstadoReserva,

            _ => throw new ArgumentException(
                "El tipo de mensaje no representa " +
                "una solicitud válida.")
        };
    }

    // Devuelve la cantidad de solicitudes activas.
    public int CantidadPendientes
    {
        get
        {
            lock (_candado)
            {
                return _pendientes.Cantidad;
            }
        }
    }

    // Libera las solicitudes y elimina la suscripción.
    public void Dispose()
    {
        lock (_candado)
        {
            if (_disposed)
                return;

            _disposed = true;

            _procesador.RespuestaRecibida -= ProcesarRespuesta;

            for (int i = 0; i < _pendientes.Cantidad; i++)
            {
                _pendientes[i].Completion.TrySetCanceled();
            }

            _pendientes.Limpiar();
        }
    }

public Task<Mensaje> ConsultarInventarioAsync(
    string sedeDestino,
    string codigoProducto)
{
    Mensaje solicitud = new Mensaje
    {
        Tipo = TipoMensaje.ConsultarInventario,
        SedeOrigen = _codigoSede,
        SedeDestino = sedeDestino,
        CodigoProducto = codigoProducto
    };

    return SolicitarAsync(solicitud);
}

public Task<Mensaje> ReservarAsync(
    string sedeDestino,
    string idPedido,
    string codigoProducto,
    int cantidad)
{
    Mensaje solicitud = new Mensaje
    {
        Tipo = TipoMensaje.SolicitarReserva,
        SedeOrigen = _codigoSede,
        SedeDestino = sedeDestino,
        IdPedido = idPedido,
        CodigoProducto = codigoProducto,
        Cantidad = cantidad
    };

    return SolicitarAsync(solicitud);
}

public Task<Mensaje> ConfirmarAsync(
    string sedeDestino,
    string idPedido)
{
    Mensaje solicitud = new Mensaje
    {
        Tipo = TipoMensaje.ConfirmarReserva,
        SedeOrigen = _codigoSede,
        SedeDestino = sedeDestino,
        IdPedido = idPedido
    };

    return SolicitarAsync(solicitud);
}

public Task<Mensaje> LiberarAsync(
    string sedeDestino,
    string idPedido)
{
    Mensaje solicitud = new Mensaje
    {
        Tipo = TipoMensaje.LiberarReserva,
        SedeOrigen = _codigoSede,
        SedeDestino = sedeDestino,
        IdPedido = idPedido
    };

    return SolicitarAsync(solicitud);
}

public Task<Mensaje> ConsultarEstadoAsync(
    string sedeDestino,
    string idPedido)
{
    Mensaje solicitud = new Mensaje
    {
        Tipo = TipoMensaje.ConsultarEstadoReserva,
        SedeOrigen = _codigoSede,
        SedeDestino = sedeDestino,
        IdPedido = idPedido
    };

    return SolicitarAsync(solicitud);
}


}

