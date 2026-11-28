namespace ConviTEC.Core.Modelo;

public class DetalleVenta
{
    public string CodigoProducto { get; }
    public string NombreProducto { get; }
    public int Cantidad { get; }
    public decimal PrecioUnitario { get; }

    public decimal Subtotal => Cantidad * PrecioUnitario;

    public DetalleVenta(string codigoProducto, string nombreProducto, int cantidad, decimal precioUnitario)
    {
        CodigoProducto = Producto.Requerido(codigoProducto, nameof(codigoProducto));
        NombreProducto = Producto.Requerido(nombreProducto, nameof(nombreProducto));

        if (cantidad <= 0)
            throw new ArgumentOutOfRangeException(nameof(cantidad), "La cantidad vendida debe ser mayor que cero.");
        if (precioUnitario < 0)
            throw new ArgumentOutOfRangeException(nameof(precioUnitario), "El precio unitario no puede ser negativo.");

        Cantidad = cantidad;
        PrecioUnitario = precioUnitario;
    }
}

public class Venta
{
    private readonly DetalleVenta[] _detalles;

    public string IdPedido { get; }
    public DateTime Fecha { get; }
    public string CodigoSede { get; }

    public int TiempoTrasladoMinutos { get; }

    public decimal MontoTotal { get; }

    public decimal Rendimiento => TiempoTrasladoMinutos == 0 ? decimal.MaxValue : MontoTotal / TiempoTrasladoMinutos;

    public Venta(string idPedido, DateTime fecha, string codigoSede, int tiempoTrasladoMinutos, DetalleVenta[] detalles)
    {
        IdPedido = Producto.Requerido(idPedido, nameof(idPedido));
        CodigoSede = Producto.Requerido(codigoSede, nameof(codigoSede));

        if (tiempoTrasladoMinutos < 0)
            throw new ArgumentOutOfRangeException(nameof(tiempoTrasladoMinutos), "El tiempo de traslado no puede ser negativo.");

        ArgumentNullException.ThrowIfNull(detalles);
        if (detalles.Length == 0)
            throw new ArgumentException("Una venta necesita al menos un producto.", nameof(detalles));

        _detalles = new DetalleVenta[detalles.Length];
        decimal monto = 0;

        for (int i = 0; i < detalles.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(detalles[i], nameof(detalles));
            _detalles[i] = detalles[i];
            monto += detalles[i].Subtotal;
        }

        Fecha = fecha;
        TiempoTrasladoMinutos = tiempoTrasladoMinutos;
        MontoTotal = monto;
    }

    public DetalleVenta[] ObtenerDetalles()
    {
        DetalleVenta[] copia = new DetalleVenta[_detalles.Length];
        for (int i = 0; i < copia.Length; i++)
            copia[i] = _detalles[i];
        return copia;
    }
}
