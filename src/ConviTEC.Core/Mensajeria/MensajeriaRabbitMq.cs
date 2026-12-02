
using RabbitMQ.Client;
using ConviTEC.Core.Configuracion;
using ConviTEC.Core.Contratos;
using System.Text.Json;
using System.Text.Json.Serialization;
using RabbitMQ.Client.Events;

namespace ConviTEC.Core.Mensajeria;

// Administra la comunicación entre sedes mediante RabbitMQ.
public class MensajeriaRabbitMq : IMensajeria, IAsyncDisposable
{
    private const string NombreExchange = "convitec.exchange";

// Canal independiente para recibir mensajes.
private IChannel? _canalRecepcion;

// Controla las publicaciones concurrentes.
private readonly SemaphoreSlim _candadoEnvio =
    new SemaphoreSlim(1, 1);

// Identificador del consumidor registrado.
private string? _etiquetaConsumidor;

// Configuración de serialización de mensajes.
private static readonly JsonSerializerOptions _opcionesJson =
    new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,

        Converters =
        {
            new JsonStringEnumConverter(
                namingPolicy: null,
                allowIntegerValues: false)
        }
    };

    private readonly ConfigRabbitMq _config;
    private readonly string _codigoSede;

    private IConnection? _conexion;
    private IChannel? _canal;

    private static readonly string[] _sedes =
    {
        "LIB", "ALA", "SJO", "LIM"
    };

    public MensajeriaRabbitMq(
        ConfigRabbitMq config,
        string codigoSede)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (string.IsNullOrWhiteSpace(codigoSede))
            throw new ArgumentException(
                "El código de sede es obligatorio.",
                nameof(codigoSede));

        _config = config;
        _codigoSede = codigoSede.Trim().ToUpperInvariant();

        if (!EsSedeValida(_codigoSede))
            throw new ArgumentException(
                "El código de sede no es válido.",
                nameof(codigoSede));
    }

    // Comprueba si una sede pertenece al sistema.
    private static bool EsSedeValida(string codigo)
    {
        for (int i = 0; i < _sedes.Length; i++)
        {
            if (_sedes[i] == codigo)
                return true;
        }

        return false;
    }

    // Genera el nombre de la cola de una sede.
    private static string NombreCola(string codigo)
    {
        return $"convitec.{codigo.ToLowerInvariant()}";
    }

    // Establece la conexión y prepara la infraestructura.
    public async Task ConectarAsync()
    {
        if (_conexion != null)
            throw new InvalidOperationException(
                "La conexión ya fue inicializada.");

        ConnectionFactory factory = new ConnectionFactory
        {
            HostName = _config.Host,
            Port = _config.Puerto,
            UserName = _config.Usuario,
            Password = _config.Contrasena,

            AutomaticRecoveryEnabled = true,
            TopologyRecoveryEnabled = true
        };

        try
        {
            _conexion = await factory.CreateConnectionAsync();

            
// Canal de publicación con confirmaciones del servidor.
_canal = await _conexion.CreateChannelAsync(
    new CreateChannelOptions(
        publisherConfirmationsEnabled: true,
        publisherConfirmationTrackingEnabled: true)
);

// Crear el exchange y las colas.
await ConfigurarInfraestructuraAsync();

// Canal independiente de recepción.
_canalRecepcion =
    await _conexion.CreateChannelAsync();

// Procesar un mensaje pendiente de confirmación a la vez.
await _canalRecepcion.BasicQosAsync(
    prefetchSize: 0,
    prefetchCount: 1,
    global: false
);

        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    // Crea el exchange y las colas de las cuatro sedes.
    private async Task ConfigurarInfraestructuraAsync()
    {
        if (_canal == null)
            throw new InvalidOperationException(
                "El canal no está disponible.");

        await _canal.ExchangeDeclareAsync(
            exchange: NombreExchange,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false
        );

        for (int i = 0; i < _sedes.Length; i++)
        {
            string codigo = _sedes[i];
            string cola = NombreCola(codigo);

            await _canal.QueueDeclareAsync(
                queue: cola,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null
            );

            await _canal.QueueBindAsync(
                queue: cola,
                exchange: NombreExchange,
                routingKey: codigo
            );
        }
    }

    // Se implementará en el siguiente paso.
    
// Implementación del contrato IMensajeria.
public void Enviar(string sedeDestino, Mensaje mensaje)
{
    EnviarAsync(sedeDestino, mensaje)
        .GetAwaiter()
        .GetResult();
}

// Publica un mensaje en RabbitMQ.
public async Task EnviarAsync(
    string sedeDestino,
    Mensaje mensaje)
{
    ArgumentNullException.ThrowIfNull(mensaje);

    if (string.IsNullOrWhiteSpace(sedeDestino))
        throw new ArgumentException(
            "La sede destino es obligatoria.",
            nameof(sedeDestino));

    string destino =
        sedeDestino.Trim().ToUpperInvariant();

    if (!EsSedeValida(destino))
        throw new ArgumentException(
            "La sede destino no es válida.",
            nameof(sedeDestino));

    if (mensaje.SedeOrigen != _codigoSede)
        throw new ArgumentException(
            "La sede origen del mensaje es incorrecta.");

    if (mensaje.SedeDestino != destino)
        throw new ArgumentException(
            "El destino del mensaje no coincide.");

    if (string.IsNullOrWhiteSpace(mensaje.IdMensaje))
        throw new ArgumentException(
            "El identificador del mensaje es obligatorio.");

    // Convertir el mensaje directamente a bytes UTF-8.
    byte[] cuerpo =
        JsonSerializer.SerializeToUtf8Bytes(
            mensaje, _opcionesJson);

    BasicProperties propiedades = new BasicProperties
    {
        ContentType = "application/json",
        MessageId = mensaje.IdMensaje,
        CorrelationId = mensaje.IdCorrelacion,
        Persistent = true
    };

    await _candadoEnvio.WaitAsync();

    try
    {
        if (_canal == null || !_canal.IsOpen)
            throw new InvalidOperationException(
                "El canal de publicación no está disponible.");

        await _canal.BasicPublishAsync(
            exchange: NombreExchange,
            routingKey: destino,
            mandatory: true,
            basicProperties: propiedades,
            body: cuerpo
        );
    }
    finally
    {
        _candadoEnvio.Release();
    }
}


    // Se implementará en el siguiente paso.
    
// Implementación del contrato IMensajeria.
public void SuscribirRecepcion(
    Action<Mensaje> alRecibir)
{
    SuscribirRecepcionAsync(alRecibir)
        .GetAwaiter()
        .GetResult();
}

// Registra el consumidor de la sede local.
public async Task SuscribirRecepcionAsync(
    Action<Mensaje> alRecibir)
{
    ArgumentNullException.ThrowIfNull(alRecibir);

    IChannel canal = _canalRecepcion
        ?? throw new InvalidOperationException(
            "El canal de recepción no está disponible.");

    if (!canal.IsOpen)
        throw new InvalidOperationException(
            "El canal de recepción está cerrado.");

    if (_etiquetaConsumidor != null)
        throw new InvalidOperationException(
            "Ya existe un consumidor registrado.");

    AsyncEventingBasicConsumer consumidor =
        new AsyncEventingBasicConsumer(canal);

    consumidor.ReceivedAsync += async (sender, evento) =>
    {
        try
        {
            Mensaje? mensaje =
                JsonSerializer.Deserialize<Mensaje>(
                    evento.Body.Span,
                    _opcionesJson);

            if (mensaje == null)
                throw new InvalidDataException(
                    "El mensaje recibido es nulo.");

            if (mensaje.SedeDestino != _codigoSede)
                throw new InvalidDataException(
                    "El mensaje pertenece a otra sede.");

            if (!EsSedeValida(mensaje.SedeOrigen))
                throw new InvalidDataException(
                    "La sede origen no es válida.");

            if (string.IsNullOrWhiteSpace(
                mensaje.IdMensaje))
                throw new InvalidDataException(
                    "El mensaje no tiene identificador.");

            // Ejecutar la lógica del negocio.
            alRecibir(mensaje);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(
                $"Error procesando mensaje: {ex.Message}");

            // Rechazar el mensaje sin repetirlo.
            await canal.BasicNackAsync(
                deliveryTag: evento.DeliveryTag,
                multiple: false,
                requeue: false
            );

            return;
        }

        // Confirmar que se procesó correctamente.
        await canal.BasicAckAsync(
            deliveryTag: evento.DeliveryTag,
            multiple: false
        );
    };

    _etiquetaConsumidor =
        await canal.BasicConsumeAsync(
            queue: NombreCola(_codigoSede),
            autoAck: false,
            consumer: consumidor
        );
}

    // Libera los recursos de RabbitMQ.

// Libera los recursos de comunicación.
public async ValueTask DisposeAsync()
{
    try
    {
        if (_canalRecepcion != null)
        {
            try
            {
                if (_canalRecepcion.IsOpen &&
                    _etiquetaConsumidor != null)
                {
                    await _canalRecepcion.BasicCancelAsync(
                        _etiquetaConsumidor);
                }
            }
            finally
            {
                await _canalRecepcion.DisposeAsync();
            }
        }
    }
    finally
    {
        _canalRecepcion = null;
        _etiquetaConsumidor = null;

        try
        {
            if (_canal != null)
                await _canal.DisposeAsync();
        }
        finally
        {
            _canal = null;

            try
            {
                if (_conexion != null)
                    await _conexion.DisposeAsync();
            }
            finally
            {
                _conexion = null;
            }
        }
    }
}

}
