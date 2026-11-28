using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;
using Xunit;

namespace ConviTEC.Tests;

public class HistorialVentasTests
{
    private static Venta V(string idPedido, int tiempo = 30, string sede = "ALA", decimal precio = 1000m, int cantidad = 2) =>
        new Venta(idPedido, new DateTime(2026, 11, 27, 11, 0, 0), sede, tiempo,
                  new[] { new DetalleVenta("P1", "Leche", cantidad, precio) });

    [Fact]
    public void HistorialVacio_Consultas_NoFallan()
    {
        var historial = new HistorialVentas("ALA");

        Assert.Equal(0, historial.Cantidad);
        Assert.Empty(historial.ObtenerHistorial());
        Assert.Equal(0m, historial.IngresosTotales());
        Assert.Null(historial.BuscarPorPedido("PED-1"));
    }

    [Fact]
    public void Constructor_CodigoDeSedeVacio_LanzaArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new HistorialVentas(""));
    }

    [Fact]
    public void Registrar_GuardaLaVentaYSePuedeBuscarPorPedido()
    {
        var historial = new HistorialVentas("ALA");

        Assert.True(historial.Registrar(V("PED-1")));

        Assert.Equal(1, historial.Cantidad);
        Assert.Equal(2000m, historial.BuscarPorPedido("PED-1")!.MontoTotal);
        Assert.Null(historial.BuscarPorPedido("PED-9"));
    }

    [Fact]
    public void Registrar_MismoPedidoDosVeces_SeRechazaLaSegunda()
    {
        var historial = new HistorialVentas("ALA");

        Assert.True(historial.Registrar(V("PED-1", precio: 1000m)));
        Assert.False(historial.Registrar(V("PED-1", precio: 9999m)));

        Assert.Equal(1, historial.Cantidad);
        Assert.Equal(2000m, historial.IngresosTotales()); // se conservó la primera
    }

    [Fact]
    public void Registrar_VentaDeOtraSede_LanzaArgumentException()
    {
        var historial = new HistorialVentas("ALA");

        Assert.Throws<ArgumentException>(() => historial.Registrar(V("PED-1", sede: "LIM")));
        Assert.Equal(0, historial.Cantidad);
    }

    [Fact]
    public void Registrar_Nulo_LanzaArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new HistorialVentas("ALA").Registrar(null!));
    }

    [Fact]
    public void ObtenerHistorial_ConservaElOrdenDeRegistro()
    {
        var historial = new HistorialVentas("ALA");
        historial.Registrar(V("PED-3"));
        historial.Registrar(V("PED-1"));
        historial.Registrar(V("PED-2"));

        Venta[] ventas = historial.ObtenerHistorial();

        Assert.Equal(new[] { "PED-3", "PED-1", "PED-2" }, new[] { ventas[0].IdPedido, ventas[1].IdPedido, ventas[2].IdPedido });
    }

    [Fact]
    public void IngresosTotales_SumaLosMontosDeTodasLasVentas()
    {
        var historial = new HistorialVentas("ALA");
        historial.Registrar(V("PED-1", precio: 1000m, cantidad: 2)); // 2000
        historial.Registrar(V("PED-2", precio: 500m, cantidad: 3));  // 1500

        Assert.Equal(3500m, historial.IngresosTotales());
    }

    [Fact]
    public void RegistrarEnParalelo_NoPierdeNiDuplicaVentas()
    {
        var historial = new HistorialVentas("ALA");

        Parallel.For(0, 200, i => historial.Registrar(V($"PED-{i % 100}"))); // cada id se intenta dos veces

        Assert.Equal(100, historial.Cantidad);
    }

    // ----------------------------------------------------------- Persistencia

    [Fact]
    public void SerializarYReconstruir_ConservaTodosLosDatosDeLasVentas()
    {
        var original = new HistorialVentas("ALA");
        original.Registrar(new Venta("PED-1", new DateTime(2026, 11, 27, 11, 0, 0), "ALA", 55, new[]
        {
            new DetalleVenta("P1", "Leche", 2, 1000m),
            new DetalleVenta("P2", "Pan", 1, 500m)
        }));
        original.Registrar(V("PED-2"));
        string json = original.Serializar();

        var copia = new HistorialVentas("ALA");
        copia.Reconstruir(json);

        Assert.Equal(2, copia.Cantidad);
        Venta v = copia.BuscarPorPedido("PED-1")!;
        Assert.Equal(new DateTime(2026, 11, 27, 11, 0, 0), v.Fecha);
        Assert.Equal(55, v.TiempoTrasladoMinutos);
        Assert.Equal(2500m, v.MontoTotal);
        Assert.Equal(2, v.ObtenerDetalles().Length);
        Assert.Equal("Pan", v.ObtenerDetalles()[1].NombreProducto);
        Assert.Equal("PED-1", copia.ObtenerHistorial()[0].IdPedido); // mismo orden
        Assert.False(copia.Registrar(V("PED-1")));                   // el índice por pedido también se reconstruyó
    }

    [Fact]
    public void Reconstruir_JsonInvalido_Lanza_YNoCambiaElHistorial()
    {
        var historial = new HistorialVentas("ALA");
        historial.Registrar(V("PED-1"));

        Assert.Throws<InvalidDataException>(() => historial.Reconstruir("{{{"));
        Assert.Throws<InvalidDataException>(() => historial.Reconstruir("null"));
        Assert.Throws<ArgumentException>(() => historial.Reconstruir(""));

        Assert.Equal(1, historial.Cantidad);
    }

    [Fact]
    public void Reconstruir_ArchivoDeOtraSede_OPedidoDuplicado_OVentaInvalida_SeRechaza()
    {
        string otraSede = """{ "CodigoSede": "LIM", "Ventas": [] }""";
        string duplicado = """
        { "CodigoSede": "ALA", "Ventas": [
          { "IdPedido": "PED-1", "Fecha": "2026-11-27T11:00:00", "CodigoSede": "ALA", "TiempoTrasladoMinutos": 10,
            "Detalles": [ { "CodigoProducto": "P1", "NombreProducto": "Leche", "Cantidad": 1, "PrecioUnitario": 100 } ] },
          { "IdPedido": "PED-1", "Fecha": "2026-11-27T11:00:00", "CodigoSede": "ALA", "TiempoTrasladoMinutos": 10,
            "Detalles": [ { "CodigoProducto": "P1", "NombreProducto": "Leche", "Cantidad": 1, "PrecioUnitario": 100 } ] } ] }
        """;
        string sinDetalles = """
        { "CodigoSede": "ALA", "Ventas": [
          { "IdPedido": "PED-1", "Fecha": "2026-11-27T11:00:00", "CodigoSede": "ALA", "TiempoTrasladoMinutos": 10, "Detalles": [] } ] }
        """;
        string cantidadCero = """
        { "CodigoSede": "ALA", "Ventas": [
          { "IdPedido": "PED-1", "Fecha": "2026-11-27T11:00:00", "CodigoSede": "ALA", "TiempoTrasladoMinutos": 10,
            "Detalles": [ { "CodigoProducto": "P1", "NombreProducto": "Leche", "Cantidad": 0, "PrecioUnitario": 100 } ] } ] }
        """;

        var historial = new HistorialVentas("ALA");

        Assert.Throws<InvalidDataException>(() => historial.Reconstruir(otraSede));
        Assert.Throws<InvalidDataException>(() => historial.Reconstruir(duplicado));
        Assert.Throws<InvalidDataException>(() => historial.Reconstruir(sinDetalles));
        Assert.Throws<InvalidDataException>(() => historial.Reconstruir(cantidadCero));
        Assert.Equal(0, historial.Cantidad);
    }
}
