using ConviTEC.Core.Modelo;
using Xunit;

namespace ConviTEC.Tests;

public class VentaTests
{


    private static DetalleVenta[] Detalles() => new[]
    {
        new DetalleVenta("P1", "Leche", 2, 1000m),   // 2000
        new DetalleVenta("P2", "Pan", 1, 500m)       // 500
    };

    [Fact]
    public void DetalleVenta_CalculaElSubtotal()
    {
        Assert.Equal(3000m, new DetalleVenta("P1", "Leche", 3, 1000m).Subtotal);
    }

    [Fact]
    public void DetalleVenta_CantidadNoPositivaOPrecioNegativo_LanzaArgumentOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DetalleVenta("P1", "Leche", 0, 1000m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DetalleVenta("P1", "Leche", -1, 1000m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DetalleVenta("P1", "Leche", 1, -5m));
    }

    [Fact]
    public void Venta_CalculaMontoTotalYRendimiento()
    {
        var venta = new Venta("PED-1", new DateTime(2026, 11, 27, 10, 0, 0), "ALA", 50, Detalles());

        Assert.Equal(2500m, venta.MontoTotal);
        Assert.Equal(50m, venta.Rendimiento); // 2500 / 50
        Assert.Equal("PED-1", venta.IdPedido);
        Assert.Equal("ALA", venta.CodigoSede);
        Assert.Equal(50, venta.TiempoTrasladoMinutos);
    }

    [Fact]
    public void Venta_ConTrasladoDeCeroMinutos_TieneRendimientoMaximo()
    {
        var venta = new Venta("PED-1", DateTime.Now, "ALA", 0, Detalles());

        Assert.Equal(decimal.MaxValue, venta.Rendimiento);
    }

    [Fact]
    public void Venta_SinDetallesONulos_LanzaExcepcion()
    {
        Assert.Throws<ArgumentException>(() => new Venta("PED-1", DateTime.Now, "ALA", 10, new DetalleVenta[0]));
        Assert.Throws<ArgumentNullException>(() => new Venta("PED-1", DateTime.Now, "ALA", 10, null!));
        Assert.Throws<ArgumentNullException>(() => new Venta("PED-1", DateTime.Now, "ALA", 10, new DetalleVenta[] { null! }));
    }

    [Fact]
    public void Venta_ConDatosInvalidos_LanzaExcepcion()
    {
        Assert.Throws<ArgumentException>(() => new Venta("", DateTime.Now, "ALA", 10, Detalles()));
        Assert.Throws<ArgumentException>(() => new Venta("PED-1", DateTime.Now, " ", 10, Detalles()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Venta("PED-1", DateTime.Now, "ALA", -1, Detalles()));
    }

    [Fact]
    public void Venta_ObtenerDetalles_DevuelveUnaCopia()
    {
        var venta = new Venta("PED-1", DateTime.Now, "ALA", 10, Detalles());

        DetalleVenta[] copia = venta.ObtenerDetalles();
        copia[0] = null!; 

        Assert.Equal(2, venta.ObtenerDetalles().Length);
        Assert.True(venta.ObtenerDetalles()[0] != null);
        Assert.Equal(2500m, venta.MontoTotal);
    }

    [Fact]
    public void Venta_AlterarElArregloOriginal_NoAfectaLaVenta()
    {
        DetalleVenta[] original = Detalles();
        var venta = new Venta("PED-1", DateTime.Now, "ALA", 10, original);

        original[0] = new DetalleVenta("PX", "Otro", 99, 99m);

        Assert.Equal("P1", venta.ObtenerDetalles()[0].CodigoProducto);
        Assert.Equal(2500m, venta.MontoTotal);
    }
}
