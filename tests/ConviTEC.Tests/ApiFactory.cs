using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ConviTEC.Tests;

/// <summary>
/// Levanta la API de una sede en memoria. La sede se elige con la variable de entorno
/// CONVITEC_SEDE, que Program.cs lee al arrancar.
/// </summary>
public abstract class ApiFactory : WebApplicationFactory<Program>
{
    // La variable de entorno es global al proceso: se serializa para que
    // dos fábricas creadas en paralelo no se pisen.
    private static readonly object Candado = new();

    private readonly string _carpetaDatos =
    Path.Combine(Path.GetTempPath(), "convitec-tests-" + Guid.NewGuid().ToString("N"));

protected ApiFactory(string sede)
{
    lock (Candado)
    {
        string? anterior = Environment.GetEnvironmentVariable("CONVITEC_SEDE");
        string? anteriorDatos = Environment.GetEnvironmentVariable("CONVITEC_DATOS");
        Environment.SetEnvironmentVariable("CONVITEC_SEDE", sede);
        Environment.SetEnvironmentVariable("CONVITEC_DATOS", _carpetaDatos);
        try
        {
            _ = Server; // Fuerza a construir la aplicación ahora, mientras las variables están fijadas.
        }
        finally
        {
            Environment.SetEnvironmentVariable("CONVITEC_SEDE", anterior);
            Environment.SetEnvironmentVariable("CONVITEC_DATOS", anteriorDatos);
        }
    }
}

protected override void Dispose(bool disposing)
{
    base.Dispose(disposing);
    if (disposing && Directory.Exists(_carpetaDatos))
    {
        try { Directory.Delete(_carpetaDatos, true); }
        catch (IOException) { }
    }
}
}

public class ApiAlajuela : ApiFactory
{
    public ApiAlajuela() : base("alajuela") { }
}

public class ApiLiberia : ApiFactory
{
    public ApiLiberia() : base("liberia") { }
}

public static class ClienteExtensiones
{
    public static Task<HttpResponseMessage> PostJson(this HttpClient cliente, string ruta, string json) =>
        cliente.PostAsync(ruta, new StringContent(json, Encoding.UTF8, "application/json"));
}