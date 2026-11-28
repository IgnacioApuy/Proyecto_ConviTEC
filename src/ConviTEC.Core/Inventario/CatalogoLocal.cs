using ConviTEC.Core.Estructuras;
using ConviTEC.Core.Modelo;

namespace ConviTEC.Core.Inventarios;

// Catálogo de productos de una sede, guardado en un árbol AVL cuya clave es el código del producto.
public class CatalogoLocal
{
    private readonly ArbolAVL<string, Producto> _arbol = new ArbolAVL<string, Producto>();

    public int Cantidad => _arbol.Cantidad;
    public bool EstaVacio => _arbol.EstaVacio;

    //Altura del árbol (útil para demostrar que se mantiene balanceado).
    public int Altura => _arbol.Altura;

    //Inserta un producto. Devuelve false si ya existe uno con ese código (no lo sobrescribe).
    public bool Agregar(Producto producto)
    {
        ArgumentNullException.ThrowIfNull(producto);
        return _arbol.Insertar(producto.Codigo, producto);
    }

    //Busca por código. Devuelve null si no existe (o si el código viene vacío).
    public Producto? BuscarPorCodigo(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            return null;

        return _arbol.Buscar(codigo.Trim(), out Producto? producto) ? producto : null;
    }

    public bool Contiene(string codigo) => BuscarPorCodigo(codigo) != null;

    public bool Actualizar(Producto producto)
    {
        ArgumentNullException.ThrowIfNull(producto);
        return _arbol.Actualizar(producto.Codigo, producto);
    }

    public void Recorrer(Action<Producto> visitar)
    {
        ArgumentNullException.ThrowIfNull(visitar);
        _arbol.RecorrerInOrden((_, producto) => visitar(producto));
    }

    public Producto[] ObtenerProductos() => _arbol.ObtenerValoresInOrden();

    public bool EsValido() => _arbol.EsValido();
}
