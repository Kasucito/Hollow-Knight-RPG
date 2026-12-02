# Hollow Knight RPG

Prototipo de progresion RPG para Hollow Knight original. Se carga como plugin de **BepInEx 5** y usa Harmony para los hooks; no necesita Scarab ni Hollow Knight Modding API. No reutiliza codigo ni recursos del DLL de SilksongRPG.

## Contenido

- Menu independiente de **Estadisticas**, que se abre con `F6` o L3 (`JoystickButton8`) solo durante el juego, no desde el inventario, mapa, amuletos ni otros menus. Pausa la simulacion al abrirse y la reanuda al cerrarlo. La tecla `Z` o `A` en el mando confirma la opcion seleccionada. Usa los sonidos de navegacion, confirmacion y cancelacion de la interfaz del juego, con un destello al mejorar estadisticas. El panel tiene esquinas redondeadas, bordes suavizados y fondo negro, con fuente Georgia para representar bien los simbolos, incluido `%`.
- Las mejoras de estadisticas y ascension solo se pueden asignar sentado en un banco. El menu informa cuando el jugador no esta en un banco y desactiva las opciones.
- El nivel RPG actual aparece en el texto de cada espacio de guardado del selector de partidas. Como el progreso RPG se guarda globalmente en la configuracion de BepInEx, todos los espacios muestran el mismo nivel.
- Cinco estadisticas, con limite de 50 puntos por rama:
  - **Fuerza:** +2,5% al dano de aguja y +1% al retroceso causado por punto; maximos de 125% y 50%.
  - **Agilidad:** +1% a la velocidad de ataque por punto, hasta 50%.
  - **Vitalidad:** +1 mascara cada 10 puntos (maximo 5), +1% a la velocidad de concentracion por punto, regeneracion de una mascara cada 30 a 5 segundos y hasta 50% de resistencia al retroceso.
  - **Alma:** +3% al dano de hechizos y -1% al coste de alma por punto; maximos de 150% y 50%.
  - **Suerte:** +1% de EXP y Geo al derrotar enemigos por punto, hasta 50%.
- El nivel maximo es 50. Cada nivel ganado concede 1 punto de estadistica; cada jefe unico derrotado por primera vez concede otro, hasta 47 jefes. No se conceden EXP ni puntos de jefe en Godhome, los Panteones o el Salon de Dioses.
- Se requieren `100 + 12 * (nivel - 1)` EXP para el siguiente nivel. Al llegar al tope actual (niveles 10, 20, 30 y 40), la EXP adicional queda guardada hasta ascender en un banco. Los ascensos cuestan 200, 400, 600 y 800 Geo, respectivamente, y desbloquean el siguiente tramo hasta el nivel 50.
- El mapa muestra el rango de nivel recomendado de la zona: 1-5 en Bocasucia/Cruces Olvidados; 6-10 en Sendero Verde/Cañon Nublado; 11-16 en Paramos Fungicos, Ciudad oeste y base de Cumbre de Cristal; 17-24 en Canales Reales, Tierras de Reposo, Cuenca Antigua y Ciudad este; 25-32 en Nido Profundo, Limites del Reino, Jardines de la Reina y Acantilados; 33-40 en Colmena, Abismo, Palacio Blanco y Cruces Infectados; 41-50 en Coliseo, Grimm y Godhome.
- La vida de los jefes aumenta 1,5% por nivel asignado (45% a nivel 30). La progresion por zona se limita al rango indicado; las areas finales no hacen que las zonas iniciales escalen sin limite.
- Si **Damage Values** esta instalado, el nivel RPG del enemigo aparece como `NIV n` junto a su vida actual/maxima. La compatibilidad es opcional; Damage Values conserva sus numeros de dano calculados a partir de la perdida real de vida.
- La EXP por enemigo parte de 10 y se multiplica por su nivel (+6% por nivel sobre el nivel 1), su vida maxima (factor de 1x a 3x, con crecimiento de raiz cuadrada), el nivel del mundo y Suerte. Enemigos de nivel 1 con hasta 10 de vida dan 10 EXP antes de los bonos.
- El nivel del mundo sube cada 10 niveles RPG, hasta nivel 5. Cada nivel anade 2% al dano de enemigos, 1% de resistencia de enemigos y 3% a la EXP obtenida.
- El menu incluye un resumen de bonificaciones activas, el nivel del mundo y los puntos disponibles. La opcion **ASCENDER** muestra su costo en Geo, y se habilita al alcanzar el nivel requerido, estar en un banco y tener Geo suficiente.
- Progreso guardado en `BepInEx\config\hollowknight.rpg.cfg`; esta primera version comparte la progresion entre partidas. Si existe el archivo anterior `copilot.hollowknight.rpg.cfg`, se copia automaticamente al nuevo nombre si este aun no existe.

Los efectos crecen con los puntos asignados, con limites para evitar romper el ritmo del juego. La reduccion de alma usa el metodo comun de consumo de alma, por lo que tambien afecta a la concentracion.

## Compilar

Requiere .NET SDK, BepInEx 5 y Hollow Knight. El proyecto usa las DLL de la instalacion indicada en `LocalBuildProperties.props`. Para cambiar la ruta, copia `LocalBuildProperties.props.example` como `LocalBuildProperties.props` y edita `HollowKnightPath`.

```powershell
dotnet build .\HKRPG.csproj
```

El proyecto apunta al juego de Steam en su ruta predeterminada si no se configura otra. El paquete de referencias de .NET Framework 4.7.2 se restaura durante la compilacion. Los archivos fuente C# estan junto al archivo del proyecto, en esta misma carpeta. El ensamblado resultante es `bin\Debug\net472\HollowKnightRPG.dll`; instalalo directamente en `BepInEx\plugins\HollowKnightRPG.dll`.
