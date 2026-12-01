# Hollow Knight RPG

Prototipo de progresión RPG para Hollow Knight original. Se carga como plugin de **BepInEx 5** y usa Harmony para los hooks; no necesita Scarab ni Hollow Knight Modding API. No reutiliza código ni recursos del DLL de SilksongRPG.

## Contenido

- Menú independiente de **Estadísticas**, que se abre con `F6` o L3 (`JoystickButton8`) desde el menú del jugador: Inventario, Mapa o Amuletos. No se puede abrir directamente durante el juego ni desde la pausa general. Mientras está abierto bloquea la navegación del menú de fondo y, al cerrarlo, vuelve a la pantalla anterior. Usa una fuente completa para evitar glifos faltantes.
- Las mejoras de estadísticas y ascensión solo se pueden asignar sentado en un banco. El menú informa cuando el jugador no está en un banco y desactiva las opciones.
- El nivel RPG actual aparece en el texto de cada espacio de guardado del selector de partidas. Como el progreso RPG se guarda globalmente en la configuración de BepInEx, todos los espacios muestran el mismo nivel.
- Cuatro estadísticas, con límite de 999 puntos:
  - **Fuerza:** daño de aguja y retroceso causado.
  - **Ritmo:** reduce la recuperación entre ataques.
  - **Vitalidad:** regeneración pasiva, concentración más rápida y resistencia al retroceso.
  - **Arcano:** daño de hechizos y reducción del alma consumida.
- Derrotar enemigos concede experiencia mostrada sobre el enemigo; las subidas de nivel muestran un aviso breve con la tipografía del juego y los puntos obtenidos.
- Cada 10 niveles se gana un punto de ascensión. Cada ascensión amplía en 100 el límite de todas las estadísticas.
- Progreso guardado en `BepInEx\config\copilot.hollowknight.rpg.cfg`; esta primera versión comparte la progresión entre partidas.

Los efectos crecen con los puntos asignados, con límites para evitar romper el ritmo del juego. La reducción de alma usa el método común de consumo de alma, por lo que también afecta a la concentración.

## Compilar

Requiere .NET SDK, BepInEx 5 y Hollow Knight. El proyecto usa las DLL de la instalación indicada en `LocalBuildProperties.props`. Para cambiar la ruta, copia `LocalBuildProperties.props.example` como `LocalBuildProperties.props` y edita `HollowKnightPath`.

```powershell
dotnet build .\HKRPG.csproj
```

El proyecto apunta al juego de Steam en su ruta predeterminada si no se configura otra. El paquete de referencias de .NET Framework 4.7.2 se restaura durante la compilación. Los archivos fuente C# están junto al archivo del proyecto, en esta misma carpeta. El ensamblado resultante es `bin\Debug\net472\HKRPG.dll`; instálalo en `BepInEx\plugins\HKRPG\HKRPG.dll`.
