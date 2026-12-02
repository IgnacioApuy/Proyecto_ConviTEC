
using ConviTEC.Core.Estructuras;

namespace ConviTEC.Core.Pedidos;

// Representa una transacción distribuida.
public class TransaccionPedido
{
    private readonly Lista<string> _sedesPendientes =
        new Lista<string>();

    public string IdPedido => Pedido.Id;

    public Pedido Pedido { get; }

    public PlanReservas Plan { get; }

    public EstadoTransaccion Estado { get; private set; }

    public DateTime FechaCreacion { get; private set; }

    public DateTime UltimaActualizacion { get; private set; }

    public string? MotivoCancelacion { get; private set; }

    public string[] SedesPendientes =>
        _sedesPendientes.ToArray();

    public bool EsTerminal =>
        Estado == EstadoTransaccion.Confirmada ||
        Estado == EstadoTransaccion.Cancelada;

    public TransaccionPedido(
        Pedido pedido,
        PlanReservas plan)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(plan);

        if (pedido.Id != plan.IdPedido)
            throw new ArgumentException(
                "El plan no pertenece al pedido.");

        if (pedido.Estado != EstadoPedido.Pendiente)
            throw new InvalidOperationException(
                "El pedido ya fue procesado.");

        Pedido = pedido;
        Plan = plan;

        Estado = EstadoTransaccion.Preparando;

        FechaCreacion = DateTime.UtcNow;
        UltimaActualizacion = FechaCreacion;
    }


public static TransaccionPedido Reconstruir(
    Pedido pedido,
    PlanReservas plan,
    EstadoTransaccion estado,
    DateTime fechaCreacion,
    DateTime ultimaActualizacion,
    string? motivoCancelacion,
    string[] sedesPendientes)
{
    ArgumentNullException.ThrowIfNull(pedido);
    ArgumentNullException.ThrowIfNull(plan);
    ArgumentNullException.ThrowIfNull(sedesPendientes);

    if (fechaCreacion == default ||
        ultimaActualizacion < fechaCreacion)
    {
        throw new InvalidDataException(
            "Las fechas de la transacción son inválidas.");
    }

    TransaccionPedido transaccion =
        new TransaccionPedido(pedido, plan);

    switch (estado)
    {
        case EstadoTransaccion.Preparando:

            if (sedesPendientes.Length != 0)
                throw new InvalidDataException(
                    "Una transacción en preparación " +
                    "no puede tener operaciones finales pendientes.");

            break;

        case EstadoTransaccion.Confirmando:
        case EstadoTransaccion.Confirmada:

            transaccion.IniciarConfirmacion();
            break;

        case EstadoTransaccion.Cancelando:
        case EstadoTransaccion.Cancelada:

            if (string.IsNullOrWhiteSpace(motivoCancelacion))
                throw new InvalidDataException(
                    "Falta el motivo de cancelación.");

            transaccion.IniciarCancelacion(
                motivoCancelacion);

            break;

        default:

            throw new InvalidDataException(
                "Estado de transacción desconocido.");
    }

    // Validar que las sedes pendientes sean válidas.
    for (int i = 0; i < sedesPendientes.Length; i++)
    {
        if (!transaccion._sedesPendientes.Contiene(
                sedesPendientes[i]))
        {
            throw new InvalidDataException(
                "La sede pendiente no pertenece " +
                "a la transacción.");
        }

        for (int j = 0; j < i; j++)
        {
            if (sedesPendientes[j] == sedesPendientes[i])
                throw new InvalidDataException(
                    "Existen sedes pendientes duplicadas.");
        }
    }

    transaccion.CargarSedesPendientes(sedesPendientes);

    if (estado == EstadoTransaccion.Confirmada ||
        estado == EstadoTransaccion.Cancelada)
    {
        transaccion.Finalizar();
    }

    if (estado != EstadoTransaccion.Cancelando &&
        estado != EstadoTransaccion.Cancelada &&
        motivoCancelacion != null)
    {
        throw new InvalidDataException(
            "Motivo de cancelación inesperado.");
    }

    transaccion.FechaCreacion = fechaCreacion;

    transaccion.UltimaActualizacion =
        ultimaActualizacion;

    return transaccion;
}


    // Establece la decisión de confirmar.
    public void IniciarConfirmacion()
    {
        if (Estado != EstadoTransaccion.Preparando)
            throw new InvalidOperationException(
                "La transacción no está en preparación.");

        if (!Plan.EstaCompleto(Pedido.Detalles))
            throw new InvalidOperationException(
                "El plan de reservas está incompleto.");

        string[] sedes =
            Plan.ObtenerSedesParticipantes();

        if (sedes.Length == 0)
            throw new InvalidOperationException(
                "No existen sedes participantes.");

        CargarSedesPendientes(sedes);

        Estado = EstadoTransaccion.Confirmando;

        ActualizarFecha();
    }

    // Establece la decisión de cancelar.
    public void IniciarCancelacion(string motivo)
    {
        if (Estado != EstadoTransaccion.Preparando)
            throw new InvalidOperationException(
                "La transacción no puede cancelarse.");

        if (string.IsNullOrWhiteSpace(motivo))
            throw new ArgumentException(
                "El motivo es obligatorio.",
                nameof(motivo));

        MotivoCancelacion = motivo.Trim();

        CargarSedesPendientes(
            Plan.SedesContactadas);

        Estado = EstadoTransaccion.Cancelando;

        ActualizarFecha();
    }

    // Registra que una sede completó su operación.
    public void RegistrarSedeCompletada(
        string codigoSede)
    {
        if (Estado != EstadoTransaccion.Confirmando &&
            Estado != EstadoTransaccion.Cancelando)
        {
            throw new InvalidOperationException(
                "No existe una operación en curso.");
        }

        if (_sedesPendientes.Eliminar(codigoSede))
            ActualizarFecha();
    }

    // Finaliza la transacción cuando no quedan
    // operaciones pendientes.
    public void Finalizar()
    {
        if (!_sedesPendientes.EstaVacia)
            throw new InvalidOperationException(
                "Todavía existen sedes pendientes.");

        switch (Estado)
        {
            case EstadoTransaccion.Confirmando:

                Estado = EstadoTransaccion.Confirmada;
                break;

            case EstadoTransaccion.Cancelando:

                Estado = EstadoTransaccion.Cancelada;
                break;

            default:

                throw new InvalidOperationException(
                    "La transacción no puede finalizar.");
        }

        ActualizarFecha();
    }

    private void CargarSedesPendientes(string[] sedes)
    {
        _sedesPendientes.Limpiar();

        for (int i = 0; i < sedes.Length; i++)
        {
            if (!_sedesPendientes.Contiene(sedes[i]))
                _sedesPendientes.Agregar(sedes[i]);
        }
    }

    private void ActualizarFecha()
    {
        UltimaActualizacion = DateTime.UtcNow;
    }
}
