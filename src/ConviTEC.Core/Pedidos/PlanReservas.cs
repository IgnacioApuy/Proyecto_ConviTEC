
using ConviTEC.Core.Estructuras;

namespace ConviTEC.Core.Pedidos;

// Administra las asignaciones de inventario de un pedido.
public class PlanReservas
{
    private readonly Lista<AsignacionReserva> _asignaciones =
        new Lista<AsignacionReserva>();

    // Incluye sedes contactadas cuyo resultado
    // podría ser desconocido.
    private readonly Lista<string> _sedesContactadas =
        new Lista<string>();

    public string IdPedido { get; }

    public AsignacionReserva[] Asignaciones =>
        _asignaciones.ToArray();

    public string[] SedesContactadas =>
        _sedesContactadas.ToArray();

    public PlanReservas(string idPedido)
    {
        if (string.IsNullOrWhiteSpace(idPedido))
            throw new ArgumentException(
                "El identificador del pedido es obligatorio.",
                nameof(idPedido));

        IdPedido = idPedido.Trim();
    }

    // Registra una sede antes de solicitar una reserva.
    public void RegistrarSedeContactada(string codigoSede)
    {
        if (string.IsNullOrWhiteSpace(codigoSede))
            throw new ArgumentException(
                "El código de sede es obligatorio.",
                nameof(codigoSede));

        codigoSede =
            codigoSede.Trim().ToUpperInvariant();

        if (!_sedesContactadas.Contiene(codigoSede))
            _sedesContactadas.Agregar(codigoSede);
    }

    // Registra una reserva exitosa.
    public void AgregarAsignacion(
        string codigoSede,
        string codigoProducto,
        int cantidad)
    {
        AsignacionReserva asignacion =
            new AsignacionReserva(
                codigoSede,
                codigoProducto,
                cantidad);

        for (int i = 0; i < _asignaciones.Cantidad; i++)
        {
            AsignacionReserva actual = _asignaciones[i];

            if (actual.CodigoSede == asignacion.CodigoSede &&
                actual.CodigoProducto == asignacion.CodigoProducto)
            {
                throw new InvalidOperationException(
                    "Ya existe una asignación para " +
                    "ese producto y sede.");
            }
        }

        RegistrarSedeContactada(asignacion.CodigoSede);

        _asignaciones.Agregar(asignacion);
    }

    // Calcula cuánto se ha reservado de un producto.
    public int CantidadReservada(string codigoProducto)
    {
        int total = 0;

        for (int i = 0; i < _asignaciones.Cantidad; i++)
        {
            AsignacionReserva asignacion = _asignaciones[i];

            if (asignacion.CodigoProducto == codigoProducto)
            {
                total = checked(
                    total + asignacion.Cantidad);
            }
        }

        return total;
    }

    // Obtiene las sedes que reservaron productos.
    public string[] ObtenerSedesParticipantes()
    {
        Lista<string> sedes = new Lista<string>();

        for (int i = 0; i < _asignaciones.Cantidad; i++)
        {
            string codigoSede =
                _asignaciones[i].CodigoSede;

            if (!sedes.Contiene(codigoSede))
                sedes.Agregar(codigoSede);
        }

        return sedes.ToArray();
    }

    // Comprueba que todos los productos estén cubiertos.
    public bool EstaCompleto(DetallePedido[] detalles)
    {
        ArgumentNullException.ThrowIfNull(detalles);

        if (detalles.Length == 0)
            return false;

        for (int i = 0; i < detalles.Length; i++)
        {
            DetallePedido detalle = detalles[i];

            int reservado =
                CantidadReservada(detalle.Codigo);

            if (reservado != detalle.Cantidad)
                return false;
        }

        // Impedir asignaciones de productos no solicitados.
        for (int i = 0; i < _asignaciones.Cantidad; i++)
        {
            bool encontrado = false;

            for (int j = 0; j < detalles.Length; j++)
            {
                if (_asignaciones[i].CodigoProducto ==
                    detalles[j].Codigo)
                {
                    encontrado = true;
                    break;
                }
            }

            if (!encontrado)
                return false;
        }

        return true;
    }
}
