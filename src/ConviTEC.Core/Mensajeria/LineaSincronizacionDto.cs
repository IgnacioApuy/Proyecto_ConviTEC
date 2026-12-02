
using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;

namespace ConviTEC.Core.Mensajeria;

// Representación de una línea de inventario
// para su transmisión mediante JSON.
internal class LineaSincronizacionDto
{
    public required string Codigo { get; set; }

    public required string Nombre { get; set; }

    public required string Descripcion { get; set; }

    public required string Categoria { get; set; }

    public decimal Precio { get; set; }

    public int Existencias { get; set; }

    public int Reservado { get; set; }

    public static LineaSincronizacionDto DesdeLinea(
        LineaInventario linea)
    {
        ArgumentNullException.ThrowIfNull(linea);

        return new LineaSincronizacionDto
        {
            Codigo = linea.Producto.Codigo,
            Nombre = linea.Producto.Nombre,
            Descripcion = linea.Producto.Descripcion,
            Categoria = linea.Producto.Categoria,
            Precio = linea.Producto.Precio,
            Existencias = linea.Existencias,
            Reservado = linea.Reservado
        };
    }

    public LineaInventario ALinea()
    {
        if (Existencias < 0 ||
            Reservado < 0 ||
            Reservado > Existencias)
        {
            throw new InvalidDataException(
                "Las cantidades de inventario son inválidas.");
        }

        Producto producto = new Producto(
            Codigo,
            Nombre,
            Descripcion,
            Categoria,
            Precio);

        return new LineaInventario(
            producto,
            Existencias,
            Reservado);
    }
}
