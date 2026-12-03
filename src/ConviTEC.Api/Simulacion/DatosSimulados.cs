namespace ConviTEC.Api.Simulacion;

public record ProductoSim(string Codigo, string Nombre, string Descripcion, string Categoria, int Precio);

/// <summary>Productos y cantidades usados para inicializar una sede sin inventario guardado.</summary>
public static class DatosSimulados
{
    public static readonly string[] Sedes = { "Liberia", "Alajuela", "San José", "Limón" };

    public static readonly ProductoSim[] Productos =
    {
        new("P001", "Agua 600 ml", "Botella de agua purificada", "Bebidas", 800),
        new("P002", "Galletas de chocolate", "Paquete de galletas con chips de chocolate", "Snacks", 1200),
        new("P003", "Café molido 250 g", "Café tostado y molido", "Abarrotes", 3500),
        new("P004", "Leche entera 1 L", "Leche entera pasteurizada", "Lácteos", 1100),
        new("P005", "Pan de molde", "Pan de molde blanco", "Panadería", 1900),
    };

    // Existencias[producto][sede], con las sedes en el orden del arreglo Sedes.
    public static readonly int[][] Existencias =
    {
        new[] { 30, 50, 40, 20 },
        new[] { 15, 25, 30, 10 },
        new[] { 5, 12, 8, 3 },
        new[] { 20, 40, 35, 15 },
        new[] { 0, 10, 6, 4 },
    };

    public static int IndiceDeSede(string nombre)
    {
        for (int i = 0; i < Sedes.Length; i++)
        {
            if (string.Equals(Sedes[i], nombre, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }
}