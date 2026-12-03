# Justificación del árbol AVL para el catálogo (DI2, DI3 y DI4)

Texto para pegar en `docs/documento-diseno.md` (secciones 2 a 6). Los identificadores de requerimiento
(RF/RNF) deben ajustarse a los que defina el grupo en la sección 1.

## Requerimiento que origina la decisión
El requerimiento no funcional 7 del enunciado pide una estructura **jerárquica** para el catálogo local de cada sede
que permita **consultas rápidas**, y justificar la elección. El catálogo necesita:
- buscar un producto por código (cada pedido, cada reserva),
- insertar productos nuevos y actualizar sus datos,
- recorrer todos los productos ordenados por código (consulta "Inventario local" y "Catálogo global"),
- detectar códigos duplicados y manejar el catálogo vacío.

## Alternativas (sección 2)
**Alternativa A: árbol AVL.** Árbol binario de búsqueda que se rebalancea con rotaciones después de cada inserción o
eliminación; la altura de los dos subárboles de cualquier nodo difiere como máximo en 1.
```
        P050            Cada nodo guarda: clave (código), valor (Producto),
       /    \           hijo izquierdo, hijo derecho y altura.
   P020      P080       Si el balance de un nodo sale de [-1, 1] se rota.
   /  \      /  \
 P010 P030 P060 P090
```
**Alternativa B: árbol B (orden m).** Árbol multicamino: cada nodo guarda varias claves ordenadas y varios hijos;
crece dividiendo nodos llenos y se mantiene a la misma profundidad en todas las hojas.
```
            [ P050 | P080 ]
           /      |       \
  [P010 P020 P030] [P060 P070] [P090 P100]
```

## Comparación (sección 3)
| Criterio | AVL | Árbol B |
|---|---|---|
| Buscar por código | O(log₂ n), altura ≤ 1.44·log₂(n+2) | O(log_m n) comparaciones dentro de nodos más anchos |
| Insertar / actualizar | O(log n), a lo sumo 1 rotación (simple o doble) por inserción | O(log n), con divisiones de nodo |
| Eliminar | O(log n), puede necesitar varias rotaciones | O(log n), con fusiones o préstamos entre nodos |
| Recorrido ordenado (in-orden) | Directo y simple, O(n) | Directo, un poco más complejo |
| Complejidad de implementación y de probar | Media: 4 casos de rotación | Alta: divisiones, fusiones, nodos de tamaño variable |
| Ventaja principal | Muy buena para datos en memoria | Diseñado para minimizar lecturas de disco |
| Encaja con el proyecto | Los datos viven en memoria; el disco solo guarda JSON completo | La ventaja de disco no se aprovecha: no hay páginas en disco |
| Requisito 6 (estructuras propias) | Se implementa sobre nodos con referencias | Se implementa sobre arreglos de claves e hijos |

Otras opciones consideradas y descartadas: **arreglo ordenado con búsqueda binaria** (buscar es O(log n), pero insertar es O(n)
porque hay que desplazar elementos) y **árbol binario de búsqueda sin balancear** (en el peor caso, claves que llegan en orden,
degenera en una lista de altura n).

## Selección (sección 4)
Se elige el **AVL**. Con los datos del proyecto (catálogo en memoria, consultas por código, recorrido ordenado, persistencia
como JSON completo) cumple el requerimiento de consultas rápidas con garantía de peor caso O(log n) y es mucho más simple de
implementar, probar y explicar en la defensa que un árbol B, cuya ventaja (menos accesos a disco) no se usa aquí.

## Diseño final (sección 5)
- `ArbolAVL<TClave, TValor>` es genérico y propio (sin colecciones nativas). La clave es el **código del producto**; los duplicados se rechazan.
- `CatalogoLocal` usa `ArbolAVL<string, Producto>`: agregar, buscar por código, actualizar y recorrer.
- `Inventario` usa un segundo AVL `<string, int>` para las existencias por código, y una `Lista<Reserva>` para las reservas por pedido.
- `CatalogoGlobal` usa `ArbolAVL<string, Entrada>`: una entrada por producto con la disponibilidad de cada sede.
- `HistorialVentas` usa `ArbolAVL<string, Venta>` como índice por pedido (detecta duplicados en O(log n)); `Estadisticas` lo usa como acumulador por producto y luego ordena con `MergeSort` propio.
- Costos: buscar, insertar y actualizar O(log n); listar ordenado O(n) sin necesidad de ordenar, porque el recorrido in-orden ya entrega las claves en orden.
- Concurrencia: el árbol no es seguro entre hilos por sí solo; `Inventario`, `CatalogoGlobal` e `HistorialVentas` lo protegen con un `lock`.

## Validación (sección 6)
Altura medida insertando claves en orden ascendente (el peor caso para un árbol sin balancear), con el AVL implementado:

| Productos (n) | Altura real del AVL | Máximo teórico de un AVL | Árbol sin balancear |
|---|---|---|---|
| 100 | 7 | 9 | 100 |
| 1 000 | 10 | 14 | 1 000 |
| 10 000 | 14 | 18 | 10 000 |
| 100 000 | 17 | 23 | 100 000 |

Pruebas automáticas (xUnit): catálogo vacío, código duplicado, producto inexistente, actualización de un producto que no existe,
recorrido ordenado, y 1 000 inserciones en orden con `EsValido()` verdadero y altura ≤ 14 (`CatalogoLocalTests`); reservas sin sobreventa con
100 pedidos simultáneos (`InventarioTests`); y rotaciones simples y dobles del árbol (`ArbolAVLTests`).

Limitaciones: el catálogo completo debe caber en memoria. Si creciera a millones de productos o se guardara por páginas en disco, un árbol B sería la opción a reconsiderar.

Aspectos de salud y seguridad pública, carbono neto cero y aspectos culturales o sociales: no aplican de forma directa a esta decisión.
Costo total de vida: no usa licencias ni bibliotecas externas, y el código es corto y probado, lo que reduce el costo de mantenerlo.
