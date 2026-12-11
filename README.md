# Sistema de Gestión Logística y Ruteo Dinámico de Envíos

Proyecto Integrador · Tecnológico Nacional de México · Campus Monclova · Informática, III semestre

| Asignatura | Clave |
|---|---|
| Estructura de Datos | AED-1026 |
| Fundamentos de Sistemas de Información | IFE-1015 |

Aplicación de escritorio (WinForms, .NET 10) para registrar envíos con destino en la red logística, asignarlos por prioridad a un vehículo, sacar el vehículo a ruta con su hoja de ruta, entregar o cancelar pedidos, revertir operaciones, indexar paquetes por número de guía y calcular rutas óptimas de distribución. Las estructuras de datos, los algoritmos y la lógica de negocio están implementados desde cero, sin `System.Collections.Generic` ni `System.Linq`. La capa de interfaz gráfica sí usa listas nativas de .NET para sus propios controles (por ejemplo, la lista de botones de navegación), sin relación con las estructuras del proyecto.

## Integrantes

| Integrante | Rol | Responsabilidades en el código |
|---|---|---|
| **Daniela Vianey García Padilla** ([@vianidgarcia](https://github.com/vianidgarcia)) | A · Arquitectura, ruteo y gestión | Dominio y TDAs de la red y la flota, grafo ponderado y cierre de tramos, Dijkstra, salida del vehículo y hoja de ruta, carga de viajes y gestión de la flota (reubicación y reparación), alta de vértices de la red, búsqueda secuencial, QuickSort de paquetes, banco de pruebas, interfaz gráfica de Rutas y Rendimiento, refactorización en servicios |
| **Heladio Gutiérrez Alemán** ([@GreatGalu](https://github.com/GreatGalu)) | B · Gestión de datos, despacho y calidad | Clientes, paquetes y pedidos con su máquina de estados, buffers de recepción, cola de prioridad estable, pila de auditoría, índice AVL, reconstrucción recursiva de rutas, ordenamiento y filtro del catálogo, servicio de orquestación, Undo, importación JSON, interfaz de Despacho y Estructuras, pruebas de estrés |

**Docentes:** Rubén Miguel Riojas Rodríguez y Mayela del Carmen Valadez Zamarrón · **Periodo:** Agosto–Diciembre 2026

## Requerimientos

### Funcionales (16)
| ID | Requerimiento |
|---|---|
| RF-01 | Registrar un pedido con cliente, dirección, **centro de origen**, **punto de entrega** (un nodo de la red, del que se toma el código postal), guía, descripción, peso y prioridad (Express o Estándar). |
| RF-02 | Rechazar guías duplicadas, pesos menores o iguales a cero y destinos que no sean puntos de entrega; avisar si el destino no tiene camino. |
| RF-03 | Recibir los pedidos en un buffer FIFO estático o dinámico y permitir cambiar entre ambos. |
| RF-04 | Cargar un viaje en el **vehículo que elige el operador**: de la cola de su centro suben, por prioridad (Express antes que Estándar; a igual prioridad, la carga especial de 30 kg o más, marcada con ★; FIFO entre iguales), los pedidos cuyo destino está en el **camino mínimo (Dijkstra)** hacia el más urgente y que caben por peso y cupo. Cada centro de distribución tiene su propio buffer y su propia cola. |
| RF-05 | Mostrar el turno de cada pedido pendiente y cuál es el siguiente en salir. |
| RF-06 | Dar salida a un vehículo con sus pedidos asignados y generar su hoja de ruta (por el camino mínimo, con km y tiempo estimado a 40 km/h). |
| RF-07 | Confirmar la entrega de un pedido en ruta. |
| RF-08 | Cancelar un pedido Pendiente o Asignado. |
| RF-09 | Deshacer la última operación (registro, asignación, salida, entrega o cancelación) con una pila de auditoría. |
| RF-10 | Buscar un paquete por guía en el AVL y mostrar la traza de nodos visitados, comparada con la búsqueda secuencial. |
| RF-11 | Consultar el catálogo con filtros por estado y prioridad y ordenamiento por columna. |
| RF-12 | Calcular la ruta óptima entre dos nodos y mostrar la traza de Dijkstra. |
| RF-13 | Cerrar y reabrir tramos de la red, agregar y quitar tramos, y recalcular la ruta mostrada. Hay un punto de entrega sin ningún tramo (Punto H) para demostrar el grafo no conexo. |
| RF-14 | Importar y exportar pedidos en JSON, con los vértices agregados a la red cuando los haya (hay un archivo de ejemplo con 50 renglones, 2 de ellos inválidos a propósito). |
| RF-15 | Ejecutar el banco de pruebas con 10,000, 50,000 y 100,000 registros y exportar los resultados a CSV. |
| RF-16 | **Agregar vértices a la red** (centro de distribución o punto de entrega) con nombre único de hasta 30 caracteres y posición en el mapa; máximo 30 vértices. Un vértice nuevo nace aislado hasta conectarlo con un tramo; un centro nuevo tiene su propio buffer y cola y puede recibir vehículos. |

### No funcionales (7)
| ID | Requerimiento |
|---|---|
| RNF-01 | Las estructuras de datos y los algoritmos se implementan desde cero, sin `System.Collections.Generic` ni `System.Linq`. La interfaz gráfica queda fuera de esta restricción. |
| RNF-02 | Las referencias huérfanas se nulifican al extraer o eliminar elementos. |
| RNF-03 | La interfaz no contiene lógica de negocio; toda operación pasa por la fachada `LogisticsService`, que delega en servicios de una sola responsabilidad. |
| RNF-04 | Las estructuras soportan 100,000 elementos sin desbordamiento ni pérdida de datos (pruebas de estrés). |
| RNF-05 | Toda entrada inválida produce un mensaje claro que indica cómo continuar; los botones solo se habilitan cuando la acción es válida. |
| RNF-06 | El código se valida con pruebas automatizadas de casos límite antes de integrarse. |
| RNF-07 | El sistema se ejecuta en Windows 10/11 con .NET 10. |

## Requisitos para compilar

- Windows 10 u 11
- [SDK de .NET 10](https://dotnet.microsoft.com/download)
- Opcional: Visual Studio 2026, o Visual Studio Code con la extensión C# Dev Kit

## Compilación y ejecución

```bash
git clone https://github.com/vianidgarcia/Logistics_Management_System.git
cd Logistics_Management_System

dotnet build
dotnet run --project Logistics_Management_System
```

En Visual Studio: abrir `Logistics_Management_System.slnx` y presionar **F5**.

### Datos de ejemplo

En **Despacho > Importar…** se abre el selector de archivos ya posicionado en la carpeta `Data`: elija `pedidos_ejemplo.json`. Cada renglón trae su `originNode` (centro de origen) y su `destinationNode` (un punto de entrega alcanzable; el Punto H, inalcanzable, no se usa en el archivo). Se registran 48 pedidos de los dos centros (entre ellos guías consecutivas `GU-2001…GU-2020`, el caso que degeneraría un árbol sin balancear, y pedidos con pesos altos que llenan la flota) y se informa de los 2 renglones omitidos a propósito (guía repetida y peso inválido). Cada pedido pasa por `RegisterOrder`, así que entra al AVL, al buffer de recepción, a la cola y a la pila de auditoría, y se puede revertir uno por uno. **Exportar…** guarda el catálogo en el mismo formato; si se agregaron vértices a la red, el archivo es un objeto con `nodes` y `orders`, y al importarlo los vértices se crean antes que los pedidos (importar dos veces no los duplica). Un archivo antiguo, que es solo un arreglo de pedidos, sigue funcionando.

`System.Text.Json` solo convierte el texto del archivo en objetos planos; no sustituye a ninguna estructura de datos del sistema.

### Atajos

`Ctrl+1` Despacho · `Ctrl+2` Rutas · `Ctrl+3` Rendimiento · `Ctrl+4` Estructuras.

### Pruebas

La solución tiene **400 casos de prueba** (372 `[Fact]` y 28 `[Theory]`: 153 unitarias, 242 de integración y 5 de estrés) que generan **464 ejecuciones** (las pruebas parametrizadas corren varias veces): 459 sin las de estrés y 5 de estrés. Las 464 pasan y el proyecto compila sin advertencias.

```bash
dotnet test                                    # todas las pruebas
dotnet test --filter "Category!=Stress"        # sin las pruebas de estrés
dotnet test --filter "Category=Stress"         # solo estrés (100,000 elementos)
```

## Arquitectura

El sistema está organizado en capas. Cada capa solo depende de las que están debajo de ella:

```
UI (MainForm)                     Interfaz WinForms, sin lógica de negocio
        │
Services (LogisticsService)       Fachada: coordina registro, entrega y cancelación; delega lo demás
   ├─ OrderRegistry · DispatchCoordinator · RoutePlanner · FleetMonitor · AuditTrail
        │
Algorithms  ·  DataStructures     Dijkstra, QuickSort, búsquedas · Pila, Heap, AVL, Grafo
        │
Domain                            Entidades, enumeraciones e interfaces (TDAs)
```

```
Logistics_Management_System/
├── Domain/
│   ├── Entities/        AuditRecord, Customer, DeliveryRoute, DispatchOrderKey, Fleet, LogisticsNode, Order, OrderStatusRules, Package, RoadEdge, RoadSegment, Vehicle, VehicleStatusRules
│   ├── Enums/           AuditAction, LogisticsNodeType, OrderStatus, ShipmentPriority
│   └── Interfaces/      IGraph, IPackageIndex, IPriorityQueue, IReceivingBuffer, IStack
├── DataStructures/      LinkedAuditStack, MinHeapPriorityQueue, CircularArrayBuffer, LinkedQueueBuffer, PackageBinarySearchTree (AVL), WeightedGraph
├── Algorithms/          DijkstraRouter, RecursivePathReconstructor, PackageQuickSorter, OrderQuickSorter, OrderFilter, LinearPackageSearcher
├── Benchmarks/          RandomPackageGenerator, PerformanceBenchmarkRunner, CsvBenchmarkExporter
├── Services/            LogisticsService (fachada), OrderRegistry, DispatchCoordinator, RoutePlanner, FleetMonitor, AuditTrail, TripResult, BatchResult, VehicleSituation, DepartureResult, OrderDataFile (importar/exportar JSON)
├── Data/                pedidos_ejemplo.json (50 renglones: 48 válidos y 2 inválidos; se copia junto al ejecutable)
├── UI/                  MainForm (partial por página; Despacho en cuatro archivos: construcción, acciones, tabla y mensajes), Theme, Controls (NavButton, Card, RouteMapPanel, BenchmarkChart, LoadBar)
└── Program.cs
Logistics_Management_System.Tests/
├── DataStructures/      Pruebas unitarias de pila, heap, buffers, AVL y grafo
├── Algorithms/          Pruebas unitarias de Dijkstra, reconstrucción, QuickSort y búsqueda lineal
├── Domain/              Pruebas de entidades (paquete, pedido, vehículo)
├── Integration/         Pruebas de integración: servicio, asignación, salida, entrega, cancelación, cierre de tramos, ciclo de vida completo, importación JSON e instantáneas
└── Stress/              Pruebas de estrés con 100,000 elementos
```

### Servicios internos (principios SOLID)

`LogisticsService` creció hasta mezclar cinco responsabilidades en 1,312 líneas. Se separó en servicios internos (`internal`) de una sola responsabilidad; `LogisticsService` conserva exactamente la misma API pública y sigue siendo lo único que usa la interfaz. Cada servicio recibe las interfaces del dominio (`IGraph`, `IPriorityQueue`, `IReceivingBuffer`, `IStack`, `IPackageIndex`) y no las implementaciones concretas, así que se puede sustituir una estructura sin tocar la lógica (inversión de dependencias).

| Clase | Responsabilidad única |
|---|---|
| `OrderRegistry` | Historial de pedidos, búsqueda por número (binaria), índice AVL de guías y búsquedas con traza |
| `DispatchCoordinator` | Buffer de recepción (y su cambio estático ↔ dinámico), cola de prioridad, borrado perezoso, turnos, `PeekNextPending`, `GetDispatchOrder` y `LoadTrip` (carga de un viaje en el vehículo elegido). Hay un buffer y una cola por centro de distribución |
| `RoutePlanner` | Red de ejemplo, Dijkstra y reconstrucción, alcanzabilidad, cierre, reapertura, alta y baja de tramos, alta de vértices, `DepartVehicle` (camino mínimo), hoja de ruta y tiempo estimado |
| `FleetMonitor` | Situación de la flota, vehículo listo para salir y entregas que faltan |
| `AuditTrail` | Pila de auditoría, `UndoLastAction` y la reversión de cada tipo de acción |

Las operaciones que tocan varias partes a la vez (registrar, entregar y cancelar) se quedan en `LogisticsService`, que las coordina. Los métodos largos (`DepartVehicle`, `LoadTrip`) se dividen en pasos privados con nombre propio: elección del destino de referencia, camino mínimo y clasificación de pedidos (en el camino, fuera de él, sin cupo o sin camino).

## Estructuras de datos y algoritmos

| Componente | Implementación | Uso en el sistema | Complejidad temporal | Espacio |
|---|---|---|---|---|
| `LinkedAuditStack<T>` | Pila con nodos enlazados | Historial de auditoría y Undo | Push / Pop / Peek: O(1) | O(n) |
| `CircularArrayBuffer<T>` | Buffer de recepción **estático**: cola circular sobre arreglo de tamaño fijo con aritmética modular | Recepción de pedidos (64 por omisión); al llenarse se vacía hacia la cola de prioridad | Enqueue / Dequeue: O(1) | O(c), reservado desde el inicio (c = capacidad) |
| `LinkedQueueBuffer<T>` | Buffer de recepción **dinámico**: cola FIFO con nodos enlazados y referencias a cabeza y cola | Alternativa sin tope de capacidad (se inyecta en `LogisticsService`) | Enqueue / Dequeue: O(1) | O(n), crece con el contenido |
| `MinHeapPriorityQueue<T>` | Montículo binario mínimo sobre arreglo dinámico, **estable**: compara la prioridad y, en empate, un número de secuencia (FIFO); `Enqueue(item, prioridad, secuencia)` reencola con la posición original | Cola de asignación por prioridad y cola de Dijkstra | Enqueue / Dequeue: O(log n) | O(n) |
| `PackageBinarySearchTree` | Árbol AVL (árbol binario de búsqueda auto-balanceado con rotaciones simples y dobles) por número de guía | Indexación y búsqueda de paquetes; evita que guías consecutivas degeneren el árbol en lista | Insert / Search / Delete: O(log n) en el peor caso (altura ≤ ~1.44·log₂ n) | O(n) |
| `WeightedGraph` | Grafo ponderado no dirigido por omisión (cada tramo de doble sentido ocupa 2 entradas; una calle de un sentido, 1, aunque la red de ejemplo ya no tiene ninguna) con listas de adyacencia enlazadas | Red logística: 11 nodos de ejemplo, ampliable hasta 30 vértices | AddEdge: O(1) · RemoveEdge / HasEdge: O(grado) | O(V + E): cada tramo bidireccional guarda 2 aristas, así que el espacio sigue siendo lineal |
| `DijkstraRouter` | Dijkstra con min-heap propio; puede devolver la traza paso a paso | Ruta óptima, su demostración y cada tramo de la hoja de ruta de un vehículo | O((V + E) log V) | O(V) |
| `RecursivePathReconstructor` | Reconstrucción recursiva por predecesores | Hoja de ruta del transportista | O(V) | O(V) |
| `PackageQuickSorter` | QuickSort in-place, partición de 3 vías y pivote mediana de tres | Ordenar paquetes por peso, código postal o prioridad | O(n log n) promedio | O(log n) pila de recursión |
| `OrderQuickSorter` | Mismo QuickSort aplicado a pedidos; desempata por número de pedido | Ordenar el catálogo por columna | O(n log n) promedio | O(log n) pila de recursión |
| `OrderFilter` | Recorrido lineal sobre arreglos | Filtrar el catálogo por estado y prioridad | O(n) | O(n) |
| `LinearPackageSearcher` | Búsqueda secuencial | Comparación contra el AVL | O(n) | O(1) |

**Buffer de recepción: estático contra dinámico.** El estático reserva `capacidad × tamaño de referencia` desde el inicio (memoria contigua, sin asignaciones por pedido), pero la paga aunque esté vacío y rechaza elementos al llenarse (`BufferOverflowException`). El dinámico ocupa memoria proporcional a los pedidos que contiene (cada nodo cuesta encabezado + valor + enlace, unos 32 bytes en 64 bits) y no tiene tope, pero genera una asignación por pedido y nodos dispersos en el heap. Ambos exponen `EstimatedMemoryBytes` para compararlos. `LogisticsService` usa el estático por omisión: cuando se llena, lo vacía hacia la cola de prioridad; también lo vacía antes de cada asignación.

**Flujo de un pedido:** registro (con centro de origen y destino en un punto de entrega) → AVL (índice) + buffer de recepción **del centro** → cola de prioridad del centro (Express primero, luego carga especial de 30 kg o más, FIFO entre iguales) → **carga de un viaje** en el vehículo que elige el operador (`LoadTrip`: suben, por prioridad y mientras quepan, los pedidos del centro cuyo destino está en el camino mínimo de Dijkstra hacia el más urgente; opcionalmente solo los seleccionados en la tabla) → **salida del vehículo** con su hoja de ruta por ese camino → **entrega** (descarga el pedido; al entregar el último en ruta, el vehículo regresa de inmediato al nodo de origen y queda Disponible, sin simular el recorrido; la **reubicación** a otro centro sigue disponible). Flota: VEH-001 500 kg / 50 pedidos (empieza en Centro Norte), VEH-002 300 kg / 30 (Centro Sur), VEH-003 150 kg / 15 (Centro Norte); estados Disponible, En ruta y En reparación. Los pedidos que no caben, no están en el camino o no tienen camino conservan su lugar en la cola. Cada paso (registro, carga de viaje, salida, entrega, cancelación, reubicación, reparación) se apila en la auditoría y se puede revertir: el Undo de una carga reencola los pedidos con su secuencia original (el número de pedido), así que recuperan su lugar. No hay asignación automática por «mejor ajuste» ni recorrido por «vecino más cercano».

Ciclo de vida de un pedido (regla única en `OrderStatusRules`; `Order.ChangeStatus` valida la transición y `RestoreStatus` es de uso exclusivo del Undo):

```mermaid
stateDiagram-v2
    [*] --> Pending : registrar
    Pending --> Assigned : asignar a un vehículo
    Assigned --> InTransit : salida del vehículo
    InTransit --> Delivered : entregar
    Pending --> Cancelled : cancelar
    Assigned --> Cancelled : cancelar
    Delivered --> [*]
    Cancelled --> [*]
```

Estados en la interfaz: Pendiente, Asignado, En ruta, Entregado, Cancelado.

**Borrado perezoso:** al revertir un registro o cancelar un pedido pendiente, el pedido se marca como `Cancelled` y se descarta cuando sale del buffer de recepción o del heap. Así se evita una eliminación arbitraria en O(n) dentro del montículo. El Undo de una cancelación quita la marca si la entrada sigue en la estructura, o reencola el pedido con su secuencia original si ya se había descartado.

## Banco de pruebas de rendimiento

Desde la página **Rendimiento** de la aplicación se mide el tiempo real y el tiempo de CPU con 10,000, 50,000 y 100,000 registros aleatorios:

- **QuickSort** por peso, código postal y prioridad sobre los mismos datos. Una gráfica compara los tres criterios y otra contrasta el tiempo por peso con la curva teórica O(n log n).
- **Búsqueda de 500 guías** en el AVL (O(log n)) contra la búsqueda secuencial (O(n)), cada una con su curva teórica.
- **Comparaciones:** `PackageQuickSorter.Comparisons`, `PackageBinarySearchTree.SearchComparisons` y `LinearPackageSearcher.Comparisons` cuentan cada comparación entre elementos. La gráfica las enfrenta a n·log₂n (QuickSort), log₂n (AVL) y n (secuencial) en escala logarítmica; la secuencial toca la curva n y el AVL queda pegado a log₂n, lo que confirma la complejidad sin depender del reloj.
- **Memoria:** cada prueba mide los bytes asignados con `GC.GetAllocatedBytesForCurrentThread()` (mediana de las repeticiones). QuickSort ordena in-place y no asigna; las búsquedas tampoco; el AVL asigna un nodo por paquete al insertar.

Cada medición se repite 3 veces y se reporta la mediana, porque el tiempo de CPU del proceso avanza en pasos de unos 15 ms y suma el recolector de basura y el JIT. Las curvas teóricas se ajustan por mínimos cuadrados a lo medido, de modo que se compara la forma de la curva y no la velocidad del equipo. Los resultados se muestran en tabla y en gráficas y se exportan a un archivo CSV en el Escritorio.

El CSV tiene las columnas `Prueba, Registros, Tiempo Real (ms), Tiempo CPU (ms), Comparaciones, Bytes Asignados, Fecha`. `Comparaciones` queda vacía en la prueba combinada de inserción y búsqueda del AVL, que no las cuenta.

## Ruteo y traza de Dijkstra

La página **Rutas** dibuja la red logística (11 nodos en capas de izquierda a derecha: 2 centros de distribución, 2 almacenes y 7 puntos de entrega) y traza la ruta óptima sobre ella (y permite **agregar puntos nuevos**, como se explica abajo), con las paradas numeradas y una hoja de ruta que muestra el km de cada tramo y el acumulado.

**Red de ejemplo.** Es un grafo **no dirigido**: `AddEdge(from, to, peso, bidirectional = true)` guarda el tramo en los dos sentidos y `RoadEdge.IsBidirectional` le dice al mapa si debe dibujar línea simple (doble sentido) o flecha. Tiene 16 tramos, **todos de doble sentido** (32 aristas en las listas de adyacencia); Punto F — Almacén Oeste mide 13 km. El grafo sigue admitiendo calles de un sentido (`bidirectional = false`). El **Punto H no tiene ningún tramo**: es un nodo aislado y su distancia es infinita desde cualquier origen. Todos los demás puntos de entrega se alcanzan por al menos dos caminos desde el Centro Norte, así que cerrar un tramo cambia la ruta en vez de dejar el destino aislado.

**Alta de vértices.** En la página Rutas, *Agregar punto* crea un centro de distribución o un punto de entrega con nombre (único sin importar mayúsculas, de hasta 30 caracteres), tipo y posición (escrita o elegida en el mapa); la red admite como máximo 30 vértices. El vértice nace **aislado** (distancia infinita desde cualquier origen) hasta que se conecta con *Agregar arista*; un centro nuevo obtiene su propio buffer de recepción y su propia cola y puede recibir vehículos (*Reubicar a*), mientras que un punto de entrega solo es destino. Los vértices agregados viajan en el respaldo JSON (`nodes` + `orders`). El alta no se registra en la auditoría. Cubierto por `AddVertexTests`.

**Cerrar y reabrir tramos.** Un combo lista todos los tramos abiertos («Almacén Este — Punto A · 5 km») y el botón *Cerrar tramo* lo cierra **en ambos sentidos** si es de doble sentido. `LogisticsService` guarda la distancia y el sentido originales en un arreglo propio de tramos cerrados; cada uno aparece en la lista *Tramos cerrados* con su botón *Reabrir*, que lo restaura tal como estaba. Al cerrar o reabrir se recalcula la ruta mostrada. Si no hay camino, el panel dice «Sin camino» y explica el motivo (nodo aislado o tramos cerrados). Los cierres no se revierten con Undo. El combo *Resaltar ruta activa* solo lista los vehículos que ya salieron (y se deshabilita si ninguno tiene ruta). La vista **Traza de Dijkstra** muestra, paso a paso, qué nodo queda fijado, cuáles distancias mejoran en ese paso y cómo evoluciona el vector de distancias hasta el resultado final.

## Página de Despacho

El formulario *Nuevo envío* empieza plegado (botón **+ Nuevo envío**) y sigue abierto después de registrar para capturar otro envío. Sobre la tabla hay una **franja de flujo** (`Pendiente → Asignado → En ruta → Entregado · Cancelado`, con el conteo de cada estado; un clic filtra por ese estado) y una sola **barra de acciones** en el orden del flujo: `Vehículo [combo] (n asignados) [Asignar viaje] [Salida] | [Confirmar entrega] [Cancelar pedido] | [Deshacer]`. Cada botón se habilita solo cuando tiene efecto y, si está deshabilitado, su ToolTip dice por qué; el de *Deshacer* muestra la acción que revertiría. La tabla incluye las columnas *Destino* y *Vehículo*. La barra lateral muestra *En cola*, *Registrados*, *En vehículos*, *En ruta*, *Entregados* y *En historial*. La ventana mide al menos 1280×720.

## Flujo de trabajo en Git

- La rama `main` contiene el código entregado. El historial se reconstruyó el 7 y 8 de diciembre de 2026 a partir del repositorio de desarrollo, con cada commit hecho por el integrante responsable de esa parte.
- Los mensajes de commit siguen la convención `tipo(alcance): descripción` (`feat`, `fix`, `test`, `docs`, `refactor`).

## Entregables

- Documento técnico: [`docs/DocumentacionTecnicaLogistica.pdf`](docs/DocumentacionTecnicaLogistica.pdf) (también en `.docx`); diagramas en [`docs/diagramas`](docs/diagramas)
- Video demostrativo (YouTube): [\[enlace\]](https://youtu.be/GZ2-LwufcrE?si=Pc8LJYPJJXzT1HOw)
