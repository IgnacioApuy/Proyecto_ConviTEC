using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;
using Xunit;

namespace ConviTEC.Tests;

public class CatalogoGlobalTests
{
    private static Producto P(string codigo, string nombre = "Producto", decimal precio = 100m) =>
        new Producto(codigo, nombre, "", "General", precio);

    [Fact]
    public void CatalogoVacio_Consultas_DevuelvenCeroONulo()
    {
        var global = new CatalogoGlobal();

        Assert.Equal(0, global.Cantidad);
        Assert.Empty(global.Consultar());
        Assert.Null(global.BuscarProducto("P1"));
        Assert.Equal(0, global.DisponibilidadEn("P1", "ALA"));
        Assert.Equal(0, global.DisponibilidadTotal("P1"));
        Assert.Empty(global.SedesConDisponibilidad("P1"));
    }

    [Fact]
    public void ActualizarDisponibilidad_AgregaElProductoYLaSede()
    {
        var global = new CatalogoGlobal();

        global.ActualizarDisponibilidad("ALA", P("P1", "Leche"), 8);
        global.ActualizarDisponibilidad("SJO", P("P1", "Leche"), 3);

        Assert.Equal(1, global.Cantidad);
        Assert.Equal("Leche", global.BuscarProducto("P1")!.Nombre);
        Assert.Equal(8, global.DisponibilidadEn("P1", "ALA"));
        Assert.Equal(3, global.DisponibilidadEn("P1", "SJO"));
        Assert.Equal(11, global.DisponibilidadTotal("P1"));
        Assert.Equal(0, global.DisponibilidadEn("P1", "LIM")); 
    }

    [Fact]
    public void ActualizarDisponibilidad_DosVeces_ReemplazaLaCantidadSinDuplicarLaSede()
    {
        var global = new CatalogoGlobal();

        global.ActualizarDisponibilidad("ALA", P("P1"), 8);
        global.ActualizarDisponibilidad("ALA", P("P1"), 2);

        Assert.Equal(2, global.DisponibilidadEn("P1", "ALA"));
        Assert.Single(global.Consultar()[0].Sedes);
    }

    [Fact]
    public void ActualizarDisponibilidad_ConDatosInvalidos_LanzaExcepcion()
    {
        var global = new CatalogoGlobal();

        Assert.Throws<ArgumentOutOfRangeException>(() => global.ActualizarDisponibilidad("ALA", P("P1"), -1));
        Assert.Throws<ArgumentException>(() => global.ActualizarDisponibilidad("", P("P1"), 1));
        Assert.Throws<ArgumentNullException>(() => global.ActualizarDisponibilidad("ALA", null!, 1));
        Assert.Equal(0, global.Cantidad);
    }

    [Fact]
    public void ActualizarDisponibilidad_GuardaLosDatosMasRecientesDelProducto()
    {
        var global = new CatalogoGlobal();

        global.ActualizarDisponibilidad("ALA", P("P1", "Viejo", 100m), 1);
        global.ActualizarDisponibilidad("ALA", P("P1", "Nuevo", 150m), 1);

        Assert.Equal("Nuevo", global.BuscarProducto("P1")!.Nombre);
        Assert.Equal(150m, global.BuscarProducto("P1")!.Precio);
        Assert.Equal(1, global.Cantidad);
    }

    [Fact]
    public void AplicarSincronizacion_ConUnInventarioReal_UsaLaCantidadDisponible()
    {
        var inventario = new Inventario(new Sede("ALA", "Alajuela", "Alajuela"));
        inventario.AgregarProducto(P("P1"), 10);
        inventario.AgregarProducto(P("P2"), 5);
        inventario.Reservar("PED-1", "P1", 4); // disponible = 6

        var global = new CatalogoGlobal();
        global.AplicarSincronizacion("ALA", inventario.ObtenerLineas());

        Assert.Equal(2, global.Cantidad);
        Assert.Equal(6, global.DisponibilidadEn("P1", "ALA"));
        Assert.Equal(5, global.DisponibilidadEn("P2", "ALA"));
    }

    [Fact]
    public void AplicarSincronizacion_LoQueLaSedeYaNoInforma_QuedaEnCero_SinTocarOtrasSedes()
    {
        var global = new CatalogoGlobal();
        global.ActualizarDisponibilidad("ALA", P("P1"), 8);
        global.ActualizarDisponibilidad("ALA", P("P2"), 5);
        global.ActualizarDisponibilidad("SJO", P("P2"), 7);

        // Alajuela ahora solo informa P1 (ya no tiene P2).
        global.AplicarSincronizacion("ALA", new[] { new LineaInventario(P("P1"), 3, 0) });

        Assert.Equal(3, global.DisponibilidadEn("P1", "ALA"));
        Assert.Equal(0, global.DisponibilidadEn("P2", "ALA"));
        Assert.Equal(7, global.DisponibilidadEn("P2", "SJO")); 
    }

    [Fact]
    public void AplicarSincronizacion_ConArregloVacioONulo_SeComportaBien()
    {
        var global = new CatalogoGlobal();
        global.ActualizarDisponibilidad("ALA", P("P1"), 8);

        global.AplicarSincronizacion("ALA", new LineaInventario[0]);

        Assert.Equal(0, global.DisponibilidadEn("P1", "ALA"));
        Assert.Throws<ArgumentNullException>(() => global.AplicarSincronizacion("ALA", null!));
    }

    [Fact]
    public void SedesConDisponibilidad_FiltraPorLaCantidadMinima()
    {
        var global = new CatalogoGlobal();
        global.ActualizarDisponibilidad("ALA", P("P1"), 8);
        global.ActualizarDisponibilidad("SJO", P("P1"), 3);
        global.ActualizarDisponibilidad("LIM", P("P1"), 0);

        Assert.Equal(2, global.SedesConDisponibilidad("P1").Length);          
        Assert.Single(global.SedesConDisponibilidad("P1", 5));
        Assert.Equal("ALA", global.SedesConDisponibilidad("P1", 5)[0].CodigoSede);
        Assert.Empty(global.SedesConDisponibilidad("P1", 50));
        Assert.Empty(global.SedesConDisponibilidad("P9"));
        Assert.Empty(global.SedesConDisponibilidad("P1", 0));
    }

    [Fact]
    public void Consultar_DevuelveLosProductosOrdenadosPorCodigoConSuTotal()
    {
        var global = new CatalogoGlobal();
        global.ActualizarDisponibilidad("ALA", P("P2"), 4);
        global.ActualizarDisponibilidad("ALA", P("P1"), 8);
        global.ActualizarDisponibilidad("SJO", P("P1"), 2);

        EntradaCatalogoGlobal[] entradas = global.Consultar();

        Assert.Equal(2, entradas.Length);
        Assert.Equal("P1", entradas[0].Producto.Codigo);
        Assert.Equal(10, entradas[0].Total);
        Assert.Equal(2, entradas[0].Sedes.Length);
        Assert.Equal("P2", entradas[1].Producto.Codigo);
        Assert.Equal(4, entradas[1].Total);
    }

    [Fact]
    public void BuscarYDisponibilidad_ConCodigosVacios_NoFallan()
    {
        var global = new CatalogoGlobal();
        global.ActualizarDisponibilidad("ALA", P("P1"), 8);

        Assert.Null(global.BuscarProducto(""));
        Assert.Null(global.BuscarProducto(null!));
        Assert.Equal(0, global.DisponibilidadEn("", "ALA"));
        Assert.Equal(0, global.DisponibilidadEn("P1", ""));
        Assert.Equal(0, global.DisponibilidadTotal(" "));
    }

    //Persistencia

    [Fact]
    public void SerializarYReconstruir_ConservaProductosYDisponibilidades()
    {
        var original = new CatalogoGlobal();
        original.ActualizarDisponibilidad("ALA", P("P1", "Leche", 1000m), 8);
        original.ActualizarDisponibilidad("SJO", P("P1", "Leche", 1000m), 3);
        original.ActualizarDisponibilidad("ALA", P("P2", "Pan", 500m), 0);
        string json = original.Serializar();

        var copia = new CatalogoGlobal();
        copia.Reconstruir(json);

        Assert.Equal(2, copia.Cantidad);
        Assert.Equal(1000m, copia.BuscarProducto("P1")!.Precio);
        Assert.Equal(8, copia.DisponibilidadEn("P1", "ALA"));
        Assert.Equal(3, copia.DisponibilidadEn("P1", "SJO"));
        Assert.Equal(0, copia.DisponibilidadEn("P2", "ALA"));
    }

    [Fact]
    public void Reconstruir_JsonInvalido_Lanza_YNoCambiaElEstado()
    {
        var global = new CatalogoGlobal();
        global.ActualizarDisponibilidad("ALA", P("P1"), 8);

        Assert.Throws<InvalidDataException>(() => global.Reconstruir("[[[no es json"));
        Assert.Throws<InvalidDataException>(() => global.Reconstruir("null"));
        Assert.Throws<ArgumentException>(() => global.Reconstruir(" "));

        Assert.Equal(8, global.DisponibilidadEn("P1", "ALA"));
    }

    [Fact]
    public void Reconstruir_DatosInconsistentes_SeRechazan()
    {
        string sedeRepetida = """
        { "Productos": [ { "Producto": { "Codigo": "P1", "Nombre": "A", "Descripcion": "", "Categoria": "C", "Precio": 1 },
            "Sedes": [ { "CodigoSede": "ALA", "Cantidad": 1 }, { "CodigoSede": "ALA", "Cantidad": 2 } ] } ] }
        """;
        string cantidadNegativa = """
        { "Productos": [ { "Producto": { "Codigo": "P1", "Nombre": "A", "Descripcion": "", "Categoria": "C", "Precio": 1 },
            "Sedes": [ { "CodigoSede": "ALA", "Cantidad": -1 } ] } ] }
        """;
        string productoDuplicado = """
        { "Productos": [
            { "Producto": { "Codigo": "P1", "Nombre": "A", "Descripcion": "", "Categoria": "C", "Precio": 1 }, "Sedes": [] },
            { "Producto": { "Codigo": "P1", "Nombre": "B", "Descripcion": "", "Categoria": "C", "Precio": 1 }, "Sedes": [] } ] }
        """;

        var global = new CatalogoGlobal();

        Assert.Throws<InvalidDataException>(() => global.Reconstruir(sedeRepetida));
        Assert.Throws<InvalidDataException>(() => global.Reconstruir(cantidadNegativa));
        Assert.Throws<InvalidDataException>(() => global.Reconstruir(productoDuplicado));
        Assert.Equal(0, global.Cantidad);
    }
}
