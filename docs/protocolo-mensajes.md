# Protocolo de mensajes entre sedes

Las sedes intercambian solicitudes y actualizaciones exclusivamente por
RabbitMQ. Cada instancia administra su inventario y sus archivos locales; no
lee ni modifica los archivos de otra sede. El protocolo soporta reservas
distribuidas, consultas de disponibilidad y sincronización del catálogo global.

## Transporte y enrutamiento

- Exchange directo durable: `convitec.exchange`.
- Cola durable por sede: `convitec.lib`, `convitec.ala`, `convitec.sjo` y
  `convitec.lim`.
- Las colas se enlazan al exchange usando como clave de enrutamiento el código
  de sede (`LIB`, `ALA`, `SJO` o `LIM`).
- Los mensajes se publican como JSON UTF-8 persistente, con
  `Content-Type: application/json`, `MessageId` y `CorrelationId`.
- El consumidor procesa un mensaje a la vez por canal. Confirma la entrega
  (`ACK`) después de procesarla; si el mensaje no se puede deserializar o
  procesar, lo rechaza (`NACK`) sin reencolarlo.
- Las confirmaciones de publicación del broker están habilitadas. RabbitMQ
  conserva las colas y mensajes persistentes mientras una sede está desconectada.

## Formato común

Los nombres de propiedades JSON son camelCase. `tipo` se serializa como el
nombre del valor de `TipoMensaje`. Los campos opcionales se envían como `null`
cuando no aplican.

```json
{
  "idMensaje": "identificador-unico",
  "idCorrelacion": null,
  "tipo": "SolicitarReserva",
  "sedeOrigen": "ALA",
  "sedeDestino": "SJO",
  "fechaCreacion": "2026-01-15T17:30:00Z",
  "idPedido": "PED-007",
  "codigoProducto": "P001",
  "cantidad": 2,
  "exitoso": null,
  "motivo": null,
  "datos": null
}
```

| Campo | Uso |
|---|---|
| `idMensaje` | Identificador único de la solicitud o respuesta. Se genera al crear el mensaje. |
| `idCorrelacion` | En una respuesta, contiene el `idMensaje` de la solicitud correspondiente. |
| `tipo` | Operación o respuesta, según `TipoMensaje`. |
| `sedeOrigen`, `sedeDestino` | Códigos de las sedes que envían y reciben el mensaje. |
| `fechaCreacion` | Fecha y hora UTC de creación. |
| `idPedido` | Pedido afectado por una reserva, confirmación, liberación o consulta de estado. |
| `codigoProducto`, `cantidad` | Producto y unidades consultadas o solicitadas. |
| `exitoso` | Resultado de una respuesta; es `null` en solicitudes. |
| `motivo` | Explicación de un resultado fallido. |
| `datos` | Contenido JSON adicional; se usa para la sincronización y el estado de reservas. |

Las respuestas conservan los identificadores del pedido y producto de la
solicitud cuando correspondan. Una respuesta se acepta solo si coinciden su
`idCorrelacion`, tipo, sedes de origen y destino, pedido y producto con una
solicitud pendiente.

## Tipos de mensaje

| Solicitud / aviso | Respuesta | Campos y resultado |
|---|---|---|
| `ConsultarInventario` | `RespuestaInventario` | Solicitud: `codigoProducto`. Respuesta exitosa: `cantidad` disponible (existencias menos reservas); si el producto no existe, `exitoso: false` y `motivo`. |
| `SolicitarReserva` | `RespuestaReserva` | Solicitud: `idPedido`, `codigoProducto`, `cantidad`. Respuesta: `exitoso`; si se reserva, `cantidad` contiene las unidades reservadas. |
| `ConfirmarReserva` | `RespuestaOperacion` | Solicitud: `idPedido`. Confirma las reservas de ese pedido en la sede proveedora y descuenta las existencias una sola vez. |
| `LiberarReserva` | `RespuestaOperacion` | Solicitud: `idPedido`. Libera todas las reservas aún no confirmadas de ese pedido en la sede proveedora. |
| `ConsultarEstadoReserva` | `RespuestaEstadoReserva` | Solicitud: `idPedido`. La respuesta exitosa indica en `datos` `NoRegistrada`, `Reservada`, `Confirmada` o `Liberada`. |
| `ActualizarInventario` | — | Aviso unidireccional; `datos` contiene el inventario completo de la sede de origen. Actualiza la copia del catálogo global. |
| `SolicitarSincronizacion` | — | Aviso unidireccional para pedir a la sede destino que envíe su inventario actual a la sede de origen. |

Las respuestas fallidas incluyen `exitoso: false` y, cuando hay una explicación
disponible, `motivo`. Los avisos de sincronización no generan una respuesta de
protocolo.

### Contenido de `ActualizarInventario`

`datos` es una cadena que contiene un arreglo JSON con una entrada por producto.
Los nombres internos también son camelCase:

```json
[
  {
    "codigo": "P001",
    "nombre": "Agua 600 ml",
    "descripcion": "Botella de agua purificada",
    "categoria": "Bebidas",
    "precio": 800,
    "existencias": 30,
    "reservado": 2
  }
]
```

El catálogo calcula la disponibilidad como `existencias - reservado`. La
sincronización solo actualiza la copia local del catálogo global; no cambia el
inventario de la sede receptora.

## Reintentos, duplicados y recuperación

- `GestorSolicitudes` espera hasta 5 segundos por respuesta y reintenta hasta
  tres veces de forma predeterminada. Los reintentos conservan el mismo
  `idMensaje`, por lo que la operación no se ejecuta dos veces.
- El procesador registra cada solicitud atendida y su respuesta antes de
  publicarla. Si recibe de nuevo la misma solicitud, reenvía la respuesta
  registrada sin volver a ejecutar la operación. Reutilizar un identificador
  con contenido distinto es un error.
- Las operaciones procesadas y el estado de las reservas remotas se guardan en
  `operaciones-remotas.json` para mantener la idempotencia tras un reinicio.
- Si una sede no responde, la solicitud termina por tiempo de espera. Las
  transacciones distribuidas incompletas quedan persistidas en la sede
  coordinadora y se reconcilian al iniciar de nuevo.
- Las sedes notifican los cambios de inventario después de reservar, confirmar
  o liberar existencias. Al iniciar, cada sede difunde su inventario y solicita
  la sincronización de las otras sedes.

## Alcance

Este canal comunica inventario y reservas entre sedes. Las rutas de entrega se
calculan localmente con el grafo de `data/rutas.json`; no se envían por RabbitMQ
ni se modela el traslado de productos entre sedes antes del despacho.
