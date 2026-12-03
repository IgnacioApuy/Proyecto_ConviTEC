using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;

namespace ConviTEC.Api.Simulacion;

/// <summary>Agrega inventario de demostración cuando una sede aún no tiene datos guardados.</summary>
public static class Siembra
{
    public static void SembrarInventario(Inventario inventario, string nombreSede)
    {
        int sede = DatosSimulados.IndiceDeSede(nombreSede);
        if (sede < 0) return;

        for (int i = 0; i < DatosSimulados.Productos.Length; i++)
        {
            ProductoSim p = DatosSimulados.Productos[i];
            var producto = new Producto(p.Codigo, p.Nombre, p.Descripcion, p.Categoria, p.Precio);
            inventario.AgregarProducto(producto, DatosSimulados.Existencias[i][sede]);
        }
    }
}