using System.Text.Json;

namespace ConviTEC.Core.Rutas;

public sealed record ResultadoRuta(string Origen, string Destino, int TiempoMinutos, string[] Camino);

/// <summary>Grafo no dirigido ponderado, representado con matriz de adyacencia.</summary>
public sealed class Grafo
{
    private readonly string[] _vertices;
    private readonly int[,] _matriz;

    public Grafo(string[] vertices, int[,] matrizAdyacencia)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(matrizAdyacencia);

        if (matrizAdyacencia.GetLength(0) != vertices.Length ||
            matrizAdyacencia.GetLength(1) != vertices.Length)
            throw new ArgumentException("La matriz debe tener una fila y una columna por cada vértice.",
                nameof(matrizAdyacencia));

        _vertices = new string[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(vertices[i]))
                throw new ArgumentException($"El vértice #{i + 1} no tiene nombre.", nameof(vertices));

            string nombre = vertices[i].Trim();
            for (int j = 0; j < i; j++)
            {
                if (string.Equals(nombre, _vertices[j], StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException($"El vértice '{nombre}' está duplicado.", nameof(vertices));
            }

            _vertices[i] = nombre;
        }

        _matriz = new int[vertices.Length, vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            if (matrizAdyacencia[i, i] != 0)
                throw new ArgumentException("La diagonal de la matriz debe ser cero.", nameof(matrizAdyacencia));

            for (int j = 0; j < vertices.Length; j++)
            {
                int tiempo = matrizAdyacencia[i, j];
                if (tiempo < 0)
                    throw new ArgumentException("Los tiempos de las rutas no pueden ser negativos.",
                        nameof(matrizAdyacencia));
                if (tiempo != matrizAdyacencia[j, i])
                    throw new ArgumentException("La matriz debe ser simétrica.", nameof(matrizAdyacencia));

                _matriz[i, j] = tiempo;
            }
        }
    }

    public int CantidadVertices => _vertices.Length;

    public string[] ObtenerVertices()
    {
        var copia = new string[_vertices.Length];
        Array.Copy(_vertices, copia, _vertices.Length);
        return copia;
    }

    public static Grafo CargarJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        JsonDocument documento;
        try
        {
            documento = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"El JSON de rutas es inválido: {ex.Message}", ex);
        }

        using (documento)
        {
            JsonElement raiz = documento.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("El JSON de rutas debe ser un objeto.");

            JsonElement verticesJson = ObtenerPropiedad(raiz, "vertices");
            JsonElement rutasJson = ObtenerPropiedad(raiz, "rutas");
            if (verticesJson.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException("'vertices' debe ser un arreglo.");
            if (rutasJson.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException("'rutas' debe ser un arreglo.");

            var vertices = new string[verticesJson.GetArrayLength()];
            int indice = 0;
            foreach (JsonElement verticeJson in verticesJson.EnumerateArray())
            {
                if (verticeJson.ValueKind != JsonValueKind.String)
                    throw new InvalidDataException($"El vértice #{indice + 1} debe ser texto.");

                string? nombre = verticeJson.GetString();
                if (string.IsNullOrWhiteSpace(nombre))
                    throw new InvalidDataException($"El vértice #{indice + 1} no puede estar vacío.");

                vertices[indice++] = nombre.Trim();
            }

            var matriz = new int[vertices.Length, vertices.Length];
            foreach (JsonElement rutaJson in rutasJson.EnumerateArray())
            {
                if (rutaJson.ValueKind != JsonValueKind.Object)
                    throw new InvalidDataException("Cada elemento de 'rutas' debe ser un objeto.");

                string origen = ObtenerTexto(rutaJson, "origen");
                string destino = ObtenerTexto(rutaJson, "destino");
                int tiempo = ObtenerEntero(rutaJson, "tiempoMinutos");
                if (tiempo <= 0)
                    throw new InvalidDataException(
                        $"La ruta de '{origen}' a '{destino}' debe tener un tiempo positivo.");

                int indiceOrigen = BuscarVertice(vertices, origen);
                int indiceDestino = BuscarVertice(vertices, destino);
                if (indiceOrigen < 0)
                    throw new InvalidDataException($"El origen '{origen}' no está definido en 'vertices'.");
                if (indiceDestino < 0)
                    throw new InvalidDataException($"El destino '{destino}' no está definido en 'vertices'.");
                if (indiceOrigen == indiceDestino)
                    throw new InvalidDataException($"La ruta de '{origen}' a sí mismo no es válida.");
                if (matriz[indiceOrigen, indiceDestino] != 0)
                    throw new InvalidDataException($"La ruta entre '{origen}' y '{destino}' está duplicada.");

                matriz[indiceOrigen, indiceDestino] = tiempo;
                matriz[indiceDestino, indiceOrigen] = tiempo;
            }

            try
            {
                return new Grafo(vertices, matriz);
            }
            catch (ArgumentException ex)
            {
                throw new InvalidDataException($"La definición del grafo es inválida: {ex.Message}", ex);
            }
        }
    }

    public ResultadoRuta CalcularRuta(string origen, string destino)
    {
        int indiceOrigen = BuscarVertice(origen);
        int indiceDestino = BuscarVertice(destino);

        var distancias = new long[_vertices.Length];
        var visitados = new bool[_vertices.Length];
        var predecesores = new int[_vertices.Length];
        for (int i = 0; i < distancias.Length; i++)
        {
            distancias[i] = long.MaxValue;
            predecesores[i] = -1;
        }
        distancias[indiceOrigen] = 0;

        for (int paso = 0; paso < _vertices.Length; paso++)
        {
            int actual = -1;
            long menorDistancia = long.MaxValue;
            for (int i = 0; i < _vertices.Length; i++)
            {
                if (!visitados[i] && distancias[i] < menorDistancia)
                {
                    actual = i;
                    menorDistancia = distancias[i];
                }
            }

            if (actual < 0)
                break;
            if (actual == indiceDestino)
                break;

            visitados[actual] = true;
            for (int vecino = 0; vecino < _vertices.Length; vecino++)
            {
                int tiempo = _matriz[actual, vecino];
                if (tiempo == 0 || visitados[vecino])
                    continue;

                long distancia = distancias[actual] + tiempo;
                if (distancia < distancias[vecino])
                {
                    distancias[vecino] = distancia;
                    predecesores[vecino] = actual;
                }
            }
        }

        if (distancias[indiceDestino] == long.MaxValue)
            return new ResultadoRuta(_vertices[indiceOrigen], _vertices[indiceDestino], -1, Array.Empty<string>());
        if (distancias[indiceDestino] > int.MaxValue)
            throw new InvalidOperationException("El tiempo mínimo excede el rango admitido para minutos.");

        int cantidadCamino = 1;
        for (int actual = indiceDestino; actual != indiceOrigen; actual = predecesores[actual])
            cantidadCamino++;

        var camino = new string[cantidadCamino];
        int posicion = cantidadCamino - 1;
        for (int actual = indiceDestino; actual >= 0; actual = predecesores[actual])
        {
            camino[posicion--] = _vertices[actual];
            if (actual == indiceOrigen)
                break;
        }

        return new ResultadoRuta(
            _vertices[indiceOrigen],
            _vertices[indiceDestino],
            (int)distancias[indiceDestino],
            camino);
    }
  
    private int BuscarVertice(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new ArgumentException("Debe indicar un vértice.", nameof(nombre));

        int indice = BuscarVertice(_vertices, nombre.Trim());
        if (indice < 0)
            throw new ArgumentException($"El vértice '{nombre}' no existe en el grafo.", nameof(nombre));
        return indice;
    }

    private static int BuscarVertice(string[] vertices, string nombre)
    {
        for (int i = 0; i < vertices.Length; i++)
        {
            if (string.Equals(vertices[i], nombre, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    private static JsonElement ObtenerPropiedad(JsonElement elemento, string nombre)
    {
        foreach (JsonProperty propiedad in elemento.EnumerateObject())
        {
            if (string.Equals(propiedad.Name, nombre, StringComparison.OrdinalIgnoreCase))
                return propiedad.Value;
        }

        throw new InvalidDataException($"Falta la propiedad '{nombre}'.");
    }

    private static string ObtenerTexto(JsonElement elemento, string nombre)
    {
        JsonElement propiedad = ObtenerPropiedad(elemento, nombre);
        if (propiedad.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(propiedad.GetString()))
            throw new InvalidDataException($"La propiedad '{nombre}' debe ser texto no vacío.");

        return propiedad.GetString()!.Trim();
    }

    private static int ObtenerEntero(JsonElement elemento, string nombre)
    {
        JsonElement propiedad = ObtenerPropiedad(elemento, nombre);
        if (propiedad.ValueKind != JsonValueKind.Number || !propiedad.TryGetInt32(out int valor))
            throw new InvalidDataException($"La propiedad '{nombre}' debe ser un entero.");
        return valor;
    }
}