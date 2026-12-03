using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;
using Xunit;

namespace ConviTEC.Tests;

public class EstadisticasTests
{
    private static Venta V(string id, int tiempo, params DetalleVenta[] detalles) =>
        new Venta(id, new DateTime(2026, 11, 27, 11, 0, 0), "ALA", tiempo, detalles);

    private static DetalleVenta D(string codigo, int cantidad, decimal precio) =>
        new DetalleVenta(codigo, "Producto " + codigo, cantidad, precio);

    private static Venta[] Ejemplo() => new[]
    {
        V("PED-1", 10, D("P1", 2, 1000m), D("P2", 1, 5000m)),
        V("PED-2", 50, D("P1", 5, 1000m)),
        V("PED-3", 4,  D("P3", 1, 2000m))
    };

    [Fact]
    public void SinVentas_TodoVacio()
    {
        Assert.Empty(Estadisticas.RankingProductos(new Venta[0]));
        Assert.Null(Estadisticas.ProductoEstrella(new Venta[0]));
        Assert.Empty(Estadisticas.PeoresPedidos(new Venta[0]));
        Assert.Equal(0m, Estadisticas.IngresosTotales(new Venta[0]));
    }

    [Fact]
    public void ArregloNulo_LanzaArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => Estadisticas.RankingProductos(null!));
        Assert.Throws<ArgumentNullException>(() => Estadisticas.ProductoEstrella(null!));
        Assert.Throws<ArgumentNullException>(() => Estadisticas.PeoresPedidos(null!));
        Assert.Throws<ArgumentNullException>(() => Estadisticas.IngresosTotales(null!));
    }


    [Fact]
    public void ProductoEstrella_EsElQueMasIngresosGenera()
    {
        ResumenProducto? estrella = Estadisticas.ProductoEstrella(Ejemplo());

        Assert.NotNull(estrella);
        Assert.Equal("P1", estrella!.Codigo);
        Assert.Equal(7, estrella.UnidadesVendidas);
        Assert.Equal(7000m, estrella.Ingresos);
    }

    [Fact]
    public void ProductoEstrella_SeMidePorIngresosYNoPorUnidades()
    {
        Venta[] ventas =
        {
            V("PED-1", 10, D("BARATO", 100, 10m)),  
            V("PED-2", 10, D("CARO", 1, 5000m))      
        };

        Assert.Equal("CARO", Estadisticas.ProductoEstrella(ventas)!.Codigo);
    }

    [Fact]
    public void RankingProductos_VaDeMayorAMenorIngreso()
    {
        ResumenProducto[] ranking = Estadisticas.RankingProductos(Ejemplo());

        Assert.Equal(new[] { "P1", "P2", "P3" }, new[] { ranking[0].Codigo, ranking[1].Codigo, ranking[2].Codigo });
        Assert.Equal(5000m, ranking[1].Ingresos);
        Assert.Equal(2000m, ranking[2].Ingresos);
    }

    [Fact]
    public void RankingProductos_ConIngresosIguales_DesempataPorCodigo()
    {
        Venta[] ventas =
        {
            V("PED-1", 10, D("B", 1, 100m)),
            V("PED-2", 10, D("A", 1, 100m))
        };

        ResumenProducto[] ranking = Estadisticas.RankingProductos(ventas);

        Assert.Equal("A", ranking[0].Codigo);
        Assert.Equal("B", ranking[1].Codigo);
    }

    [Fact]
    public void RankingProductos_SumaElMismoProductoEnVariasVentasYAunConPreciosDistintos()
    {
        Venta[] ventas =
        {
            V("PED-1", 10, D("P1", 2, 1000m)),   
            V("PED-2", 10, D("P1", 3, 1200m))    
        };

        ResumenProducto estrella = Estadisticas.ProductoEstrella(ventas)!;

        Assert.Equal(5, estrella.UnidadesVendidas);
        Assert.Equal(5600m, estrella.Ingresos);
    }

    [Fact]
    public void RankingProductos_NoAlteraElArregloOriginal()
    {
        Venta[] ventas = Ejemplo();

        Estadisticas.RankingProductos(ventas);
        Estadisticas.PeoresPedidos(ventas);

        Assert.Equal("PED-1", ventas[0].IdPedido);
        Assert.Equal("PED-2", ventas[1].IdPedido);
        Assert.Equal("PED-3", ventas[2].IdPedido);
    }


    [Fact]
    public void PeoresPedidos_VanDelMenorAlMayorRendimiento()
    {
        RendimientoPedido[] peores = Estadisticas.PeoresPedidos(Ejemplo());

        Assert.Equal(3, peores.Length);
        Assert.Equal("PED-2", peores[0].IdPedido);  
        Assert.Equal("PED-3", peores[1].IdPedido);  
        Assert.Equal("PED-1", peores[2].IdPedido);  
        Assert.Equal(100m, peores[0].Rendimiento);
        Assert.Equal(5000m, peores[0].MontoTotal);
        Assert.Equal(50, peores[0].TiempoTrasladoMinutos);
    }

    [Fact]
    public void PeoresPedidos_LimitaLaCantidadDevuelta()
    {
        RendimientoPedido[] peores = Estadisticas.PeoresPedidos(Ejemplo(), 2);

        Assert.Equal(2, peores.Length);
        Assert.Equal("PED-2", peores[0].IdPedido);
        Assert.Equal("PED-3", peores[1].IdPedido);
    }

    [Fact]
    public void PeoresPedidos_CantidadCero_DevuelveVacio_YNegativa_Lanza()
    {
        Assert.Empty(Estadisticas.PeoresPedidos(Ejemplo(), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Estadisticas.PeoresPedidos(Ejemplo(), -1));
    }

    [Fact]
    public void PeoresPedidos_ConRendimientoIgual_DesempataPorIdPedido()
    {
        Venta[] ventas =
        {
            V("PED-B", 10, D("P1", 1, 1000m)),   
            V("PED-A", 10, D("P1", 1, 1000m))    
        };

        RendimientoPedido[] peores = Estadisticas.PeoresPedidos(ventas);

        Assert.Equal("PED-A", peores[0].IdPedido);
        Assert.Equal("PED-B", peores[1].IdPedido);
    }

    [Fact]
    public void PeoresPedidos_UnTrasladoDeCeroMinutos_NuncaEsElPeor()
    {
        Venta[] ventas =
        {
            V("PED-LOCAL", 0, D("P1", 1, 1m)),    
            V("PED-LEJOS", 100, D("P1", 1, 1000m))
        };

        RendimientoPedido[] peores = Estadisticas.PeoresPedidos(ventas);

        Assert.Equal("PED-LEJOS", peores[0].IdPedido);
        Assert.Equal("PED-LOCAL", peores[1].IdPedido);
    }


    [Fact]
    public void IngresosTotales_SumaTodasLasVentas()
    {
        Assert.Equal(14000m, Estadisticas.IngresosTotales(Ejemplo()));
    }

    [Fact]
    public void ConMilVentas_ElRankingYLosPeoresSalenOrdenados()
    {
        Venta[] ventas = new Venta[1000];
        for (int i = 0; i < ventas.Length; i++)
        {
            ventas[i] = V($"PED-{i:D4}", 1 + (i * 7) % 90, D($"P{i % 25:D2}", 1 + i % 5, 100m + (i * 13) % 900));
        }

        ResumenProducto[] ranking = Estadisticas.RankingProductos(ventas);
        RendimientoPedido[] peores = Estadisticas.PeoresPedidos(ventas, 1000);

        Assert.Equal(25, ranking.Length);
        for (int i = 1; i < ranking.Length; i++)
            Assert.True(ranking[i - 1].Ingresos >= ranking[i].Ingresos, "El ranking no está en orden descendente.");

        Assert.Equal(1000, peores.Length);
        for (int i = 1; i < peores.Length; i++)
            Assert.True(peores[i - 1].Rendimiento <= peores[i].Rendimiento, "Los peores pedidos no están en orden ascendente.");
    }
}
