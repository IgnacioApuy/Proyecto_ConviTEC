
using ConviTEC.Core.Estructuras;

namespace ConviTEC.Core.Pedidos;

// Representa un pedido realizado por un cliente.
public class Pedido
{
    private readonly Lista<DetallePedido> _detalles;
    private readonly Lista<string> _sedesParticipantes;

    public string Id { get; }
    public DateTime FechaCreacion { get; private set; }
    public string Destino { get; }
    public EstadoPedido Estado { get; private set; }

    public int TiempoTrasladoMin { get; private set; }
    public string? MotivoCancelacion { get; private set; }

    public DetallePedido[] Detalles => _detalles.ToArray();

    public string[] SedesParticipantes =>
        _sedesParticipantes.ToArray();

    
// Reconstruye un pedido previamente almacenado.
public static Pedido Reconstruir(
    string id,
    DateTime fechaCreacion,
    string destino,
    EstadoPedido estado,
    DetallePedido[] detalles,
    string[] sedesParticipantes,
    int tiempoTrasladoMin,
    string? motivoCancelacion)
{
    // Validar los datos recuperados.
    if (fechaCreacion == default)
        throw new ArgumentException(
            "La fecha de creación es inválida.");

    ArgumentNullException.ThrowIfNull(sedesParticipantes);

    if (tiempoTrasladoMin < 0)
        throw new ArgumentException(
            "El tiempo de traslado no puede ser negativo.");

    if (estado != EstadoPedido.Entregado &&
        tiempoTrasladoMin != 0)
        throw new ArgumentException(
            "Solo los pedidos entregados tienen tiempo de traslado.");

    if (estado != EstadoPedido.Cancelado &&
        motivoCancelacion != null)
        throw new ArgumentException(
            "El pedido no debería tener motivo de cancelación.");

    // Crear el pedido utilizando el constructor existente.
    Pedido pedido = new Pedido(id, destino, detalles);

    // Recuperar la fecha original.
    pedido.FechaCreacion = fechaCreacion;

    // Recuperar las sedes participantes.
    for (int i = 0; i < sedesParticipantes.Length; i++)
    {
        pedido.AgregarSedeParticipante(
            sedesParticipantes[i]);
    }

    // Recuperar el estado original.
    switch (estado)
    {
        case EstadoPedido.Pendiente:
            break;

        case EstadoPedido.Confirmado:
            pedido.Confirmar();
            break;

        case EstadoPedido.Entregado:
            pedido.Confirmar();
            pedido.MarcarEntregado(tiempoTrasladoMin);
            break;

        case EstadoPedido.Cancelado:
            if (string.IsNullOrWhiteSpace(motivoCancelacion))
                throw new ArgumentException(
                    "El pedido cancelado necesita un motivo.");

            pedido.Cancelar(motivoCancelacion);
            break;

        default:
            throw new ArgumentException(
                "El estado del pedido es inválido.");
    }

    return pedido;
}


    // Calcula el monto total del pedido.
    public decimal MontoTotal
    {
        get
        {
            decimal total = 0;

            for (int i = 0; i < _detalles.Cantidad; i++)
            {
                total += _detalles[i].Subtotal;
            }

            return total;
        }
    }

    public Pedido(string id, string destino,
                  DetallePedido[] detalles)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException(
                "El identificador es obligatorio.", nameof(id));

        if (string.IsNullOrWhiteSpace(destino))
            throw new ArgumentException(
                "El destino es obligatorio.", nameof(destino));

        ArgumentNullException.ThrowIfNull(detalles);

        if (detalles.Length == 0)
            throw new ArgumentException(
                "El pedido debe contener productos.",
                nameof(detalles));

        Id = id.Trim();
        Destino = destino.Trim();
        FechaCreacion = DateTime.UtcNow;
        Estado = EstadoPedido.Pendiente;
        TiempoTrasladoMin = 0;

        _detalles = new Lista<DetallePedido>();
        _sedesParticipantes = new Lista<string>();

        for (int i = 0; i < detalles.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(detalles[i]);
            _detalles.Agregar(detalles[i]);
        }
    }

    // Registra una sede que aporta productos al pedido.
    public void AgregarSedeParticipante(string codigoSede)
    {
        if (Estado != EstadoPedido.Pendiente)
            throw new InvalidOperationException(
                "El pedido ya fue procesado.");

        if (string.IsNullOrWhiteSpace(codigoSede))
            throw new ArgumentException(
                "El código de sede es obligatorio.",
                nameof(codigoSede));

        codigoSede = codigoSede.Trim();

        if (!_sedesParticipantes.Contiene(codigoSede))
        {
            _sedesParticipantes.Agregar(codigoSede);
        }
    }

    // Confirma un pedido después de completar las reservas.
    public void Confirmar()
    {
        if (Estado != EstadoPedido.Pendiente)
            throw new InvalidOperationException(
                "Solo se pueden confirmar pedidos pendientes.");

        if (_sedesParticipantes.EstaVacia)
            throw new InvalidOperationException(
                "El pedido necesita al menos una sede proveedora.");

        Estado = EstadoPedido.Confirmado;
    }

    // Cancela un pedido que no pudo completarse.
    public void Cancelar(string motivo)
    {
        if (Estado != EstadoPedido.Pendiente)
            throw new InvalidOperationException(
                "Solo se pueden cancelar pedidos pendientes.");

        if (string.IsNullOrWhiteSpace(motivo))
            throw new ArgumentException(
                "El motivo de cancelación es obligatorio.",
                nameof(motivo));

        MotivoCancelacion = motivo.Trim();
        Estado = EstadoPedido.Cancelado;
    }

    // Registra la entrega del pedido.
    public void MarcarEntregado(int tiempoTrasladoMin)
    {
        if (Estado != EstadoPedido.Confirmado)
            throw new InvalidOperationException(
                "Solo se pueden entregar pedidos confirmados.");

        if (tiempoTrasladoMin < 0)
            throw new ArgumentOutOfRangeException(
                nameof(tiempoTrasladoMin));

        TiempoTrasladoMin = tiempoTrasladoMin;
        Estado = EstadoPedido.Entregado;
    }
}
