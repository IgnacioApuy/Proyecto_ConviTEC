using ConviTEC.Core.Configuracion;

namespace ConviTEC.Api;

/// <summary>Sobreescribe la conexión a RabbitMQ con variables de entorno, si existen.</summary>
public static class ConfigLocal
{
    public static void Aplicar(string raiz, ConfigSede config)
    {
        string? host = Leer("CONVITEC_RABBIT_HOST");
        string? usuario = Leer("CONVITEC_RABBIT_USUARIO");
        string? contrasena = Leer("CONVITEC_RABBIT_CONTRASENA");
        string? puerto = Leer("CONVITEC_RABBIT_PUERTO");

        if (host != null) config.RabbitMq.Host = host;
        if (usuario != null) config.RabbitMq.Usuario = usuario;
        if (contrasena != null) config.RabbitMq.Contrasena = contrasena;
        if (puerto != null && int.TryParse(puerto, out int p)) config.RabbitMq.Puerto = p;

        if (host != null)
            Console.WriteLine($"RabbitMQ configurado desde el menu: {config.RabbitMq.Host}:{config.RabbitMq.Puerto}");
    }

    private static string? Leer(string nombre)
    {
        string? valor = Environment.GetEnvironmentVariable(nombre);
        return string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
    }
}