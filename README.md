# DarkSharp: Dark Seed en C#

Port de *Dark Seed* (1992) a C# con raylib. No es una emulación: es una
réplica lógica del motor original (misma lógica, física, sprites, textos y
coordenadas), reimplementada desde la decompilación del ejecutable y sin
depender de DOSBox ni de ningún emulador. Requiere tu propia copia de
*Dark Seed*; este repositorio no incluye los datos del juego (gráficos,
música, voces ni ejecutable original).

El port lee los datos del CD en inglés o en español (el lector de
`TOS.EXE` es universal y detecta el idioma de la copia que uses).

## Primer inicio

1. Ejecuta `darkseed.exe` (doble clic). No necesita argumentos.
2. Si no encuentra la copia del juego en su carpeta, mostrará este aviso:

   > No se encuentra la copia del juego.
   >
   > Copie su contenido en una carpeta nueva dentro de esta ruta:
   >
   > `C:\...\Juego\`
   >
   > Al arrancar, el port localizará esa carpeta automáticamente.

3. Copia el contenido completo de tu copia original (la carpeta que contiene
   `TOS.EXE`, `ROOMS`/`ROOM`, `PICTURE`, `SOUND`, `SPEECH`...) dentro de una
   carpeta nueva junto al ejecutable y vuelve a iniciarlo.

También puedes indicar la ruta de los datos como primer argumento:

```
darkseed.exe C:\Juegos\DarkSeed\cd\DARKSEED
```

## Controles

Aventura gráfica clásica de ratón:

| Acción | Función |
| --- | --- |
| Mover el ratón | Mover el cursor (puntero, mano y lupa según el contexto) |
| Clic izquierdo | Caminar / interactuar con lo que hay bajo el cursor |
| Iconos del inventario | Cambiar de modo: puntero, mano (usar), ojo (mirar) y objetos |
| Icono 4 del inventario | Menú guardar/cargar (sonido, reanudar y salir) |
| Tecla o clic nuevo | Pasar de página en los textos largos |
| `Y`/`N` ( `S`/`N` en español) | Confirmar en los diálogos del original |
| `F11` | Pantalla completa / ventana |

El cursor camina hasta la posición pulsada y después ejecuta la acción,
igual que en el original. El destino y la dirección al usar objetos siguen
la tabla y las reglas del ejecutable `TOS.EXE`.

## Configuración (`config.cfg`)

Junto al ejecutable, si no existe se usan los valores por defecto. Cada
clave lleva un comentario encima en el propio archivo.

| Clave | Valores | Descripción |
| --- | --- | --- |
| `Fullscreen` | `T` / `F` | Arranca en pantalla completa (por defecto `F`, ventana) |
| `DebugRoom` | `T` / `F` | Muestra el rótulo `ROOMxx` de la sala en pantalla |
| `Aspect` | `4:3` / `640:350` | Relación de aspecto en pantalla completa (por defecto `4:3`) |
| `NewSaveGameStyle` | `T` / `F` | `T`: menú guardar/cargar alternativo por ranuras. `F`: menú clásico del original (por defecto) |

La ventana de juego es siempre de 640×350 (1 píxel de juego = 1 píxel de
pantalla, sin escalado) para que las coordenadas del ratón coincidan con
las del original. Los cambios en `config.cfg` se aplican al reiniciar.

## Compilar

Requiere el SDK de .NET 10. La primera compilación descarga el paquete
NuGet Raylib-cs 8.1.0 (los paquetes se restauran en `TMP\nuget\` dentro del
proyecto, gracias a `Directory.Build.props`).

```
dotnet build SRC\Darkseed.slnx
```

Para generar la carpeta distribuible (framework-dependent: el equipo que
ejecuta necesita el runtime de .NET 10, no va embebido):

```
dotnet publish SRC\Darkseed.Game\Darkseed.Game.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=false -o Juego
```

Esto deja en `Juego\` el `darkseed.exe` (apphost) junto a sus `.dll`, la
`raylib.dll` nativa y el `config.cfg`. Para jugar solo tienes que copiar
junto a ellos tu carpeta con los datos del juego original.

## Estructura del proyecto

| Proyecto | Qué es |
| --- | --- |
| `SRC\Darkseed.Core` | El motor portado: formatos (`.PIC`, `.PAL`, `.NSP`, `.ROM`, `.OBT`, `.ANM`), salas 0–68, hotspots, camino y reglas de `TOS.EXE`, jugador, animaciones, cutscenas, guardado `*.SAV`, sonido y textos. Sin dependencias externas; las tablas `data\*.tsv` van incrustadas |
| `SRC\Darkseed.Game` | La ventana jugable con raylib (640×350), cursor 1:1, inventario, menús y `config.cfg` |
| `SRC\Darkseed.Cli` | Herramienta de análisis en consola usada para verificar el port contra el original: `render`/`renderall`, `scene`, `hotspots`, `walk`, `probe`, `travel`, `usecode`, `rules`, `doors`, `texts`, `sav`, etc. |

Ejemplo de uso de la CLI:

```
darkseed-cli render C:\Juegos\DarkSeed\cd\DARKSEED 12 salida.ppm
darkseed-cli hotspots C:\Juegos\DarkSeed\cd\DARKSEED 12 --explain
```

## Registro de errores

Si el juego no encuentra un fichero o falla, escribe `LogError.txt` junto al
ejecutable (con la excepción, la sala y el estado en ese momento) y sale
con código 2 si falta un fichero del juego, o 1 ante un error inesperado.
Sin argumentos, además, muestra un diálogo con el problema. Si no localiza
los datos del juego, el diálogo te indica dónde copiarlos (ver
«Primer inicio»).

## Créditos y fuentes

- **Dark Seed** (1992, Cyberdreams): el juego original. Sus datos no se
  incluyen en este repositorio; se requiere una copia propia.
- **ScummVM** (motor Darkseed): referencia empleada para contrastar
  formatos y comportamiento durante el desarrollo.
- **raylib 6.0** y **Raylib-cs 8.1.0**: ventana, entrada y render (zlib).
- **.NET 10** (MIT): compilación y runtime.
- Herramientas de análisis propias del proyecto (decompilación del
  ejecutable con Ghidra, volcado de salas y verificación sala a sala
  1:1 contra el original).

## Diferencias con el juego original

### Jugabilidad

- **Objetivo 1:1**: lógica de salas, hotspots,áreas, puertas, destinos de caminata,
  textos, música, voces y temporización reproducen el ejecutable original sala a sala.
- **Instancia única**: si ya hay un Dark Seed en marcha, el segundo proceso
  trae su ventana al frente en vez de abrir otra (se puede saltar con
  `--multi`, pensado para pruebas).

### Presentación

- **Ventana**: 640×350 sin escala. Pantalla completa con aspecto 4:3
  opcional y arranque sin destello (la ventana no se muestra hasta el
  primer frame real).
- **Idioma**: los datos en inglés o español se detectan automáticamente al
  leer `TOS.EXE`; textos, voces y nombres de objetos salen en el idioma de
  la copia que uses.

### Sonido y datos

- **Guardado**: las partidas son compatibles byte a byte con el formato
  nativo `*.SAV` del original (verificable con `darkseed-cli sav`), más una
  extensión propia `DSX1` que conserva el estado extra del port.
- **Menú guardar/cargar**: el clásico del icono 4, fiel al original
  (lista de partidas, nombre A–Z de 8 caracteres y confirmación `Y/N` o
  `S/N`). Con `NewSaveGameStyle=T` se usa en su lugar un menú alternativo
  por ranuras.

### Errores

- Si el juego se cierra por un error, escribe `Log_error.txt` junto al
  ejecutable (en este port: `LogError.txt`).

## Desarrollo propio

- Decompilación del motor y reimplementación
  en C# a partir de ella: salas, conectores, reglas de guion, animaciones de jugador
  y de sala, cutscenas (incluida `runDrekethSequence`) e intro/créditos.
- Lector universal de `TOS.EXE` para EN/ES sin tablas embebidas: detecta
  el ancho de los nombres y desplaza las tablas posteriores en
  consecuencia.
- Autodetección de la carpeta del juego desde la del ejecutable (sin
  rutas fijas en el código).
- CLI de análisis (`Darkseed.Cli`) para contrastar cada sala contra el
  original: renders, hotspots por modo, caminatas, viajes entre salas y
  verificación del guardado nativo.
- Auditoría 1:1 de las 69 salas (lógica, áreas caminables, ítems,
  acciones, uniones, puertas, coordenadas y animaciones), con
  checkpoint por punto y corrección de las desviaciones encontradas.

## Estado

- Motor y formatos: cerrados. Ventana verificada en las 69 salas y ciclo
  de días 1→4 jugable de principio a fin.