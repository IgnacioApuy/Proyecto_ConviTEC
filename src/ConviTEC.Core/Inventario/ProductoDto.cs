using ConviTEC.Core.Modelo;

namespace ConviTEC.Core.Inventarios;

internal class ProductoDto
{
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Categoria { get; set; } = "";
    public decimal Precio { get; set; }

    public static ProductoDto De(Producto p) => new ProductoDto
    {
        Codigo = p.Codigo,
        Nombre = p.Nombre,
        Descripcion = p.Descripcion,
        Categoria = p.Categoria,
        Precio = p.Precio
    };

    public Producto ConvertirAProducto()
    {
        try
        {
            return new Producto(Codigo, Nombre, Descripcion, Categoria, Precio);
        }
        catch (ArgumentException ex)
        {
            throw new InvalidDataException($"Producto inválido en el JSON (código '{Codigo}'): {ex.Message}", ex);
        }
    }
}
