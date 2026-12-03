using ConviTEC.Api;
using ConviTEC.Core.Configuracion;
using ConviTEC.Core.Persistencia;
using Microsoft.Extensions.FileProviders;
using ConviTEC.Api.Endpoints;
using ConviTEC.Api.Simulacion;
using ConviTEC.Core.Contratos;
using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;
using ConviTEC.Core.Pedidos;
using ConviTEC.Core.Mensajeria;
using ConviTEC.Core.Rutas;
using ConviTEC.Core.Entregas;

string raiz;
ConfigSede config;

try
{
    raiz = BuscarRaiz();
    string nombreSede = ObtenerNombreSede(args);
    config = ConfigSede.Cargar(Path.Combine(raiz, "config", $"sede-{nombreSede}.json"));
    ConfigLocal.Aplicar(raiz, config);
}
catch (Exception ex) when (ex is ArgumentException or IOException or InvalidDataException)
{
    Console.Error.WriteLine($"Error de configuración: {ex.Message}");
    return 1;
}

string carpetaDatos = Environment.GetEnvironmentVariable("CONVITEC_DATOS")
    ?? Path.GetFullPath(Path.Combine(raiz, config.CarpetaDatos));
Directory.CreateDirectory(carpetaDatos);

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls($"http://0.0.0.0:{config.Puerto}");
builder.Services.AddSingleton(config);
IGestorRutas gestorRutas = GestorRutas.Cargar(Path.Combine(raiz, "data", "rutas.json"));
builder.Services.AddSingleton(gestorRutas);
var gestorArchivos = new GestorArchivos(carpetaDatos);
var persistencia = new ServicioPersistencia(gestorArchivos);
builder.Services.AddSingleton(gestorArchivos);
builder.Services.AddSingleton(persistencia);

var sedeLocal = new Sede(config.Codigo, config.Nombre, config.Nombre);
var catalogoGlobal = new CatalogoGlobal(persistencia);
var inventario = new Inventario(sedeLocal, persistencia);
var historialVentas = new HistorialVentas(config.Codigo, persistencia);

bool habilitarMensajeria = string.Equals(
    Environment.GetEnvironmentVariable(
        "CONVITEC_RABBITMQ"),
    "true",
    StringComparison.OrdinalIgnoreCase);

// Componentes de mensajería distribuida.
await using var mensajeria = habilitarMensajeria
    ? new MensajeriaRabbitMq(
        config.RabbitMq,
        config.Codigo)
    : null;

SincronizadorInventario? sincronizador = null;

ProcesadorMensajes? procesador = null;

GestorSolicitudes? gestorSolicitudes = null;

if (mensajeria != null)
{
    sincronizador = new SincronizadorInventario(
        inventario,
        catalogoGlobal,
        mensajeria,
        config.Codigo);

    procesador = new ProcesadorMensajes(
        inventario,
        mensajeria,
        config.Codigo,
        sincronizador,
        persistencia);

    gestorSolicitudes = new GestorSolicitudes(
        mensajeria,
        procesador,
        config.Codigo);
}

// Administrador de transacciones persistentes.
var gestorTransacciones =
    new GestorTransacciones(persistencia);

// Administrador principal de pedidos.
var gestorPedidos = new GestorPedidos(
    inventario,
    config.Codigo,
    persistencia: persistencia,
    catalogoGlobal: catalogoGlobal,
    gestorSolicitudes: gestorSolicitudes,
    gestorTransacciones: gestorTransacciones,
    validarRuta: gestorRutas.EsAlcanzable,
    sincronizador: sincronizador);



builder.Services.AddSingleton(catalogoGlobal);
builder.Services.AddSingleton(inventario);
builder.Services.AddSingleton(historialVentas);

// Servicios de pedidos y transacciones.
builder.Services.AddSingleton(gestorTransacciones);

builder.Services.AddSingleton(gestorPedidos);

builder.Services.AddSingleton<IGestorPedidos>(
    gestorPedidos);

builder.Services.AddSingleton<IInventario>(
    inventario);

var servicioEntregas = new ServicioEntregas(
gestorPedidos,
gestorRutas,
historialVentas,
config.Codigo,
config.Nombre,
persistencia,
codigo => EndpointsPedidos.NombreProducto(catalogoGlobal, codigo));
builder.Services.AddSingleton(servicioEntregas);

// Servicios de mensajería distribuida.
if (mensajeria != null &&
    sincronizador != null &&
    procesador != null &&
    gestorSolicitudes != null)
{
    builder.Services.AddSingleton<IMensajeria>(
        mensajeria);

    builder.Services.AddSingleton(sincronizador);

    builder.Services.AddSingleton(procesador);

    builder.Services.AddSingleton(gestorSolicitudes);
}


var app = builder.Build();



// Registrar los módulos persistentes.
persistencia.Registrar(catalogoGlobal);

persistencia.Registrar(inventario);

persistencia.Registrar(gestorPedidos);

persistencia.Registrar(gestorTransacciones);

persistencia.Registrar(historialVentas);

if (procesador != null)
{
    persistencia.Registrar(
        procesador.PersistenciaRemota);
}


try
{
    ResultadoCarga[] resultados = persistencia.CargarTodo();
    Console.WriteLine($"Persistencia: {resultados.Length} módulo(s) registrado(s).");

    foreach (ResultadoCarga r in resultados)
    {
        string detalle = r.Estado == EstadoCarga.Cargado ? "cargado" : "sin archivo (primer arranque)";
        Console.WriteLine($"  {r.Archivo}: {detalle}");
    }
}
catch (InvalidDataException ex)
{
    Console.Error.WriteLine($"Error al recuperar los datos de la sede: {ex.Message}");
    return 1;
}

if (inventario.CantidadProductos == 0)
    Siembra.SembrarInventario(inventario, config.Nombre);

// El catálogo global siempre refleja el inventario propio de la sede.
catalogoGlobal.AplicarSincronizacion(config.Codigo, inventario.ObtenerLineas());

// Iniciar la comunicación distribuida.
if (mensajeria != null &&
    procesador != null &&
    sincronizador != null)
{
    try
    {
        await mensajeria.ConectarAsync();

        procesador.Iniciar();

        Console.WriteLine(
            "RabbitMQ conectado correctamente.");

        sincronizador.SincronizarAlInicio();

        Console.WriteLine(
            "Sincronización inicial solicitada.");

        int recuperadas =
            await gestorPedidos
                .RecuperarTransaccionesPendientesAsync();

        Console.WriteLine(
            $"Transacciones recuperadas: {recuperadas}");

        Console.WriteLine(
            $"Transacciones pendientes: " +
            $"{gestorPedidos.ObtenerTransaccionesPendientes().Length}");
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine(
            $"Error iniciando el backend distribuido: " +
            $"{ex.Message}");

        gestorSolicitudes?.Dispose();

        return 1;
    }
}
else
{
    Console.WriteLine(
        "RabbitMQ deshabilitado. " +
        "Modo local de desarrollo y pruebas.");
}

// Red de seguridad: guarda todo al apagar la sede.
app.Lifetime.ApplicationStopping.Register(() => persistencia.GuardarTodo());

// El frontend (HTML/CSS/JS) vive en la carpeta frontend/ de la raíz del repositorio.
var archivosFrontend = new PhysicalFileProvider(Path.Combine(raiz, "frontend"));
app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = archivosFrontend });
app.UseStaticFiles(new StaticFileOptions { FileProvider = archivosFrontend });

app.MapGet("/api/sede", () => Results.Ok(new
{
    codigo = config.Codigo,
    nombre = config.Nombre,
    puerto = config.Puerto
}));
app.MapEndpointsReales(
    config,
    inventario,
    catalogoGlobal,
    sincronizador);
app.MapEndpointsPedidos(config);

Console.WriteLine($"Sede {config.Nombre} ({config.Codigo}) en http://localhost:{config.Puerto}");
Console.WriteLine($"Datos locales: {carpetaDatos}");


try
{
    await app.RunAsync();
}
finally
{
    gestorSolicitudes?.Dispose();
}

return 0;


// Sube por los directorios hasta encontrar la raíz del repo (tiene config/ y src/).
static string BuscarRaiz()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir != null)
    {
        if (Directory.Exists(Path.Combine(dir.FullName, "config")) &&
            Directory.Exists(Path.Combine(dir.FullName, "src")))
            return dir.FullName;

        dir = dir.Parent;
    }

    throw new DirectoryNotFoundException("No se encontró la raíz del proyecto (carpetas 'config' y 'src').");
}

// La sede se indica con --sede <nombre> o con la variable de entorno CONVITEC_SEDE.
static string ObtenerNombreSede(string[] args)
{
    for (int i = 0; i < args.Length - 1; i++)
    {
        if (args[i] == "--sede")
            return args[i + 1].ToLowerInvariant();
    }

    string? entorno = Environment.GetEnvironmentVariable("CONVITEC_SEDE");
    if (!string.IsNullOrWhiteSpace(entorno))
        return entorno.ToLowerInvariant();

    throw new ArgumentException(
        "Indique la sede: dotnet run --project src\\ConviTEC.Api -- --sede liberia");
}

// Permite que las pruebas de integración levanten la API en memoria.
public partial class Program { }