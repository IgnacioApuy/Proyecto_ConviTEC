
using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;
using ConviTEC.Core.Pedidos;
using ConviTEC.Core.Rutas;
using Xunit;

namespace ConviTEC.Tests;

public class PedidosRutasTests
{
    private static string BuscarArchivoRutas()
    {
        DirectoryInfo? directorio =
            new DirectoryInfo(AppContext.BaseDirectory);

        while (directorio != null)
        {
            string ruta = Path.Combine(
                directorio.FullName,
                "data",
                "rutas.json");

            if (File.Exists(ruta))
                return ruta;

            directorio = directorio.Parent;
        }

        throw new FileNotFoundException(
            "No se encontró el archivo rutas.json.");
    }

    private static Inventario CrearInventario(
        string codigo,
        string nombre)
    {
        Sede sede = new Sede(
            codigo,
            nombre,
            nombre);

        Inventario inventario =
            new Inventario(sede);

        inventario.AgregarProducto(
            new Producto(
                "P1",
                "Leche",
                "",
                "General",
                1000m),
            10);

        return inventario;
    }

    [Theory]
    [InlineData("ALA", "Alajuela", "Cartago", true)]
    [InlineData("ALA", "Alajuela", "Liberia", false)]
    [InlineData("LIB", "Liberia", "Cañas", true)]
    [InlineData("LIB", "Liberia", "San José", false)]
    [InlineData("ALA", "Alajuela", "Alajuela", true)]
    public async Task Pedido_RespetaGrafoReal(
        string codigoSede,
        string nombreSede,
        string destino,
        bool alcanzable)
    {
        GestorRutas rutas =
            GestorRutas.Cargar(BuscarArchivoRutas());

        Inventario inventario =
            CrearInventario(codigoSede, nombreSede);

        GestorPedidos gestor = new GestorPedidos(
            inventario,
            codigoSede,
            validarRuta: rutas.EsAlcanzable);

        DetallePedido[] detalles =
        {
            new DetallePedido("P1", 5)
        };

        ResultadoPedido resultado =
            await gestor.RegistrarPedidoAsync(
                destino,
                detalles);

        Assert.Equal(
            alcanzable,
            resultado.Aceptado);

        Assert.False(
            resultado.PendienteRecuperacion);

        Pedido pedido =
            Assert.Single(gestor.ObtenerHistorial());

        if (alcanzable)
        {
            Assert.Equal(
                EstadoPedido.Confirmado,
                pedido.Estado);

            Assert.Equal(
                5,
                inventario.Disponibilidad("P1"));

            Assert.Single(
                gestor.ObtenerPendientes());

            Assert.Equal(
                5000m,
                resultado.MontoTotal);
        }
        else
        {
            Assert.Equal(
                EstadoPedido.Cancelado,
                pedido.Estado);

            Assert.Equal(
                10,
                inventario.Disponibilidad("P1"));

            Assert.Empty(
                gestor.ObtenerPendientes());
        }
    }
}
