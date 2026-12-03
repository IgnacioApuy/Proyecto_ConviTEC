using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;
using Xunit;

namespace ConviTEC.Tests;

public class CatalogoLocalTests
{
    private static Producto P(string codigo, string nombre = "Producto", decimal precio = 100m) =>
        new Producto(codigo, nombre, "", "General", precio);

    [Fact]
    public void CatalogoVacio_BuscarYRecorrer_NoFallan()
    {
        var catalogo = new CatalogoLocal();
        int visitados = 0;

        catalogo.Recorrer(_ => visitados++);

        Assert.True(catalogo.EstaVacio);
        Assert.Equal(0, catalogo.Cantidad);
        Assert.Null(catalogo.BuscarPorCodigo("P1"));
        Assert.False(catalogo.Contiene("P1"));
        Assert.Empty(catalogo.ObtenerProductos());
        Assert.Equal(0, visitados);
    }

    [Fact]
    public void Agregar_YBuscarPorCodigo_DevuelveElProducto()
    {
        var catalogo = new CatalogoLocal();

        Assert.True(catalogo.Agregar(P("P1", "Leche")));

        Producto? encontrado = catalogo.BuscarPorCodigo("P1");
        Assert.NotNull(encontrado);
        Assert.Equal("Leche", encontrado!.Nombre);
        Assert.Equal(1, catalogo.Cantidad);
    }

    [Fact]
    public void Agregar_CodigoDuplicado_SeRechazaYConservaElOriginal()
    {
        var catalogo = new CatalogoLocal();
        catalogo.Agregar(P("P1", "Original"));

        Assert.False(catalogo.Agregar(P("P1", "Duplicado")));

        Assert.Equal(1, catalogo.Cantidad);
        Assert.Equal("Original", catalogo.BuscarPorCodigo("P1")!.Nombre);
    }

    [Fact]
    public void Agregar_Nulo_LanzaArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new CatalogoLocal().Agregar(null!));
    }

    [Fact]
    public void BuscarPorCodigo_Inexistente_OVacio_DevuelveNull()
    {
        var catalogo = new CatalogoLocal();
        catalogo.Agregar(P("P1"));

        Assert.Null(catalogo.BuscarPorCodigo("P9"));
        Assert.Null(catalogo.BuscarPorCodigo(""));
        Assert.Null(catalogo.BuscarPorCodigo("   "));
        Assert.Null(catalogo.BuscarPorCodigo(null!));
    }

    [Fact]
    public void BuscarPorCodigo_IgnoraEspaciosAlrededor()
    {
        var catalogo = new CatalogoLocal();
        catalogo.Agregar(P("P1"));

        Assert.True(catalogo.Contiene("  P1 "));
    }

    [Fact]
    public void Actualizar_ReemplazaLosDatos_YDevuelveFalseSiNoExiste()
    {
        var catalogo = new CatalogoLocal();
        catalogo.Agregar(P("P1", "Viejo", 100m));

        Assert.True(catalogo.Actualizar(P("P1", "Nuevo", 250m)));
        Assert.False(catalogo.Actualizar(P("P9", "Fantasma", 1m)));

        Producto actual = catalogo.BuscarPorCodigo("P1")!;
        Assert.Equal("Nuevo", actual.Nombre);
        Assert.Equal(250m, actual.Precio);
        Assert.Equal(1, catalogo.Cantidad);
    }

    [Fact]
    public void Recorrer_VisitaLosProductosOrdenadosPorCodigo()
    {
        var catalogo = new CatalogoLocal();
        catalogo.Agregar(P("C"));
        catalogo.Agregar(P("A"));
        catalogo.Agregar(P("B"));

        string vistos = "";
        catalogo.Recorrer(p => vistos += p.Codigo);

        Assert.Equal("ABC", vistos);
        Assert.Equal(new[] { "A", "B", "C" }, CodigosDe(catalogo.ObtenerProductos()));
    }

    [Fact]
    public void Insertar1000ProductosEnOrden_ElArbolSigueBalanceado()
    {
        var catalogo = new CatalogoLocal();

        for (int i = 0; i < 1000; i++)
            catalogo.Agregar(P($"P{i:D4}"));

        Assert.Equal(1000, catalogo.Cantidad);
        Assert.True(catalogo.EsValido());
        Assert.True(catalogo.Altura <= 14, $"Altura {catalogo.Altura}: un AVL de 1000 nodos no pasa de 14.");
        Assert.NotNull(catalogo.BuscarPorCodigo("P0999"));
        Assert.Null(catalogo.BuscarPorCodigo("P1000"));
    }

    private static string[] CodigosDe(Producto[] productos)
    {
        string[] codigos = new string[productos.Length];
        for (int i = 0; i < productos.Length; i++)
            codigos[i] = productos[i].Codigo;
        return codigos;
    }
}
