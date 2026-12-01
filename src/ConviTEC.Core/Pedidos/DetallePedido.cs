
namespace ConviTEC.Core.Pedidos;

// Representa un producto y su cantidad dentro de un pedido.
public class DetallePedido
{
    public string Codigo { get; }
    public int Cantidad { get; }
    public decimal PrecioUnitario { get; }

    // Calcula el monto correspondiente a este producto.
    public decimal Subtotal => Cantidad * PrecioUnitario;

    public DetallePedido(string codigo, int cantidad,
                         decimal precioUnitario = 0)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            throw new ArgumentException(
                "El código del producto es obligatorio.",
                nameof(codigo));

        if (cantidad <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(cantidad),
                "La cantidad debe ser mayor que cero.");

        if (precioUnitario < 0)
            throw new ArgumentOutOfRangeException(
                nameof(precioUnitario),
                "El precio no puede ser negativo.");

        Codigo = codigo.Trim();
        Cantidad = cantidad;
        PrecioUnitario = precioUnitario;
    }
}
