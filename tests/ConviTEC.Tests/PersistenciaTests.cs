using ConviTEC.Core.Contratos;
using ConviTEC.Core.Persistencia;
using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;

namespace ConviTEC.Tests;

public class PersistenciaTests : IDisposable
{
    private readonly string _carpeta;
    private readonly GestorArchivos _gestor;

    public PersistenciaTests()
    {
        _carpeta = Path.Combine(Path.GetTempPath(), "convitec-tests-" + Guid.NewGuid());
        _gestor = new GestorArchivos(_carpeta);
    }

    public void Dispose()
    {
        if (Directory.Exists(_carpeta))
            Directory.Delete(_carpeta, recursive: true);
    }

    // Módulo falso para probar el gestor sin depender de otros roles.
    private class ModuloFalso : IPersistible
    {
        public string NombreArchivo { get; }
        public string Contenido { get; set; } = "";

        public ModuloFalso(string nombreArchivo = "falso.json") => NombreArchivo = nombreArchivo;

        public string Serializar() => Contenido;

        public void Reconstruir(string json)
        {
            if (json == "invalido") throw new FormatException("JSON inválido");
            Contenido = json;
        }
    }

    [Fact]
    public void Guardar_CreaCarpetaYArchivo()
    {
        var modulo = new ModuloFalso { Contenido = "{\"a\":1}" };

        _gestor.Guardar(modulo);

        Assert.True(File.Exists(Path.Combine(_carpeta, "falso.json")));
    }

    [Fact]
    public void GuardarYCargar_RecuperaElMismoContenido()
    {
        var original = new ModuloFalso { Contenido = "{\"a\":1}" };
        _gestor.Guardar(original);

        var recuperado = new ModuloFalso();
        bool cargado = _gestor.Cargar(recuperado);

        Assert.True(cargado);
        Assert.Equal("{\"a\":1}", recuperado.Contenido);
    }

    [Fact]
    public void Cargar_ArchivoInexistente_DevuelveFalse()
    {
        var modulo = new ModuloFalso { Contenido = "intacto" };

        bool cargado = _gestor.Cargar(modulo);

        Assert.False(cargado);
        Assert.Equal("intacto", modulo.Contenido);
    }

    [Fact]
    public void Cargar_ArchivoVacio_LanzaInvalidDataException()
    {
        Directory.CreateDirectory(_carpeta);
        File.WriteAllText(Path.Combine(_carpeta, "falso.json"), "   ");

        Assert.Throws<InvalidDataException>(() => _gestor.Cargar(new ModuloFalso()));
    }

    [Fact]
    public void Cargar_ContenidoInvalido_LanzaInvalidDataException()
    {
        Directory.CreateDirectory(_carpeta);
        File.WriteAllText(Path.Combine(_carpeta, "falso.json"), "invalido");

        Assert.Throws<InvalidDataException>(() => _gestor.Cargar(new ModuloFalso()));
    }

    [Fact]
    public void Guardar_SobreescribeArchivoExistente()
    {
        var modulo = new ModuloFalso { Contenido = "version1" };
        _gestor.Guardar(modulo);

        modulo.Contenido = "version2";
        _gestor.Guardar(modulo);

        var recuperado = new ModuloFalso();
        _gestor.Cargar(recuperado);
        Assert.Equal("version2", recuperado.Contenido);
    }

    [Fact]
    public void Guardar_NoDejaArchivoTemporal()
    {
        _gestor.Guardar(new ModuloFalso { Contenido = "x" });

        Assert.False(File.Exists(Path.Combine(_carpeta, "falso.json.tmp")));
    }

    [Fact]
    public void ModulosDistintos_UsanArchivosDistintos()
    {
        _gestor.Guardar(new ModuloFalso("inventario.json") { Contenido = "inv" });
        _gestor.Guardar(new ModuloFalso("pedidos.json") { Contenido = "ped" });

        var inv = new ModuloFalso("inventario.json");
        var ped = new ModuloFalso("pedidos.json");
        _gestor.Cargar(inv);
        _gestor.Cargar(ped);

        Assert.Equal("inv", inv.Contenido);
        Assert.Equal("ped", ped.Contenido);
    }

    [Fact]
    public void Guardar_ModuloNulo_LanzaArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => _gestor.Guardar(null!));
    }

    [Fact]
    public void Constructor_CarpetaVacia_LanzaArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new GestorArchivos(""));
    }

    [Fact]
    public void Existe_ReflejaSiElArchivoFueGuardado()
    {
        var modulo = new ModuloFalso { Contenido = "x" };
        Assert.False(_gestor.Existe(modulo));

        _gestor.Guardar(modulo);

        Assert.True(_gestor.Existe(modulo));
    }

    [Fact]
public void GuardarYCargar_ReconstruyeInventarioCatalogoGlobalYVentas()
{
    // Sede 1: se llenan los módulos y se guarda todo.
    var servicio1 = new ServicioPersistencia(_gestor);
    var sede = new Sede("LIB", "Liberia", "Liberia");
    var catalogo1 = new CatalogoGlobal(servicio1);
    var inventario1 = new Inventario(sede, servicio1);
    var ventas1 = new HistorialVentas("LIB", servicio1);
    servicio1.Registrar(catalogo1);
    servicio1.Registrar(inventario1);
    servicio1.Registrar(ventas1);

    var agua = new Producto("P001", "Agua 600 ml", "Agua", "Bebidas", 800);
    var cafe = new Producto("P003", "Café", "Café molido", "Abarrotes", 3500);
    inventario1.AgregarProducto(agua, 30);
    inventario1.AgregarProducto(cafe, 40);
    inventario1.Reservar("PED-001", "P001", 5);
    catalogo1.AplicarSincronizacion("LIB", inventario1.ObtenerLineas());
    ventas1.Registrar(new Venta("PED-002", new DateTime(2026, 11, 20), "LIB", 60,
        new[] { new DetalleVenta("P001", "Agua 600 ml", 2, 800) }));
    servicio1.GuardarTodo();

    // "Reinicio": instancias nuevas que cargan desde los archivos.
    var servicio2 = new ServicioPersistencia(_gestor);
    var catalogo2 = new CatalogoGlobal(servicio2);
    var inventario2 = new Inventario(sede, servicio2);
    var ventas2 = new HistorialVentas("LIB", servicio2);
    servicio2.Registrar(catalogo2);
    servicio2.Registrar(inventario2);
    servicio2.Registrar(ventas2);
    ResultadoCarga[] resultados = servicio2.CargarTodo();

    Assert.All(resultados, r => Assert.Equal(EstadoCarga.Cargado, r.Estado));
    Assert.Equal(2, inventario2.CantidadProductos);
    Assert.Equal(30, inventario2.Existencias("P001"));
    Assert.Equal(5, inventario2.Reservado("P001"));
    Assert.Equal(25, inventario2.Disponibilidad("P001"));
    Assert.Equal(40, inventario2.Existencias("P003"));
    Assert.Equal(30, catalogo2.DisponibilidadEn("P001", "LIB") + 5);
    Assert.Equal(1, ventas2.Cantidad);
    Assert.Equal(1600m, ventas2.BuscarPorPedido("PED-002")!.MontoTotal);
}
}