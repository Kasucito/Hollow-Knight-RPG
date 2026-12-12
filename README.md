# Hollow Knight RPG — v1.1.0

Mod RPG para **Hollow Knight original** (no Silksong). Se carga con **BepInEx 5** y Harmony; no necesita la Modding API
ni Scarab. Traducido a los 11 idiomas del juego: sale en el idioma elegido en las opciones.

*RPG mod for the original Hollow Knight. Loads with BepInEx 5 + Harmony (no Modding API). Translated into all 11 of
the game's languages and follows the language chosen in the options. English summary below.*

![Pestaña RPG](docs/images/rpg-tab.png)

| Estadísticas | Hitos |
| --- | --- |
| ![Stats](docs/images/stats.png) | ![Milestones](docs/images/milestones.png) |
| **Ascensión** | **Resumen** |
| ![Ascension](docs/images/ascension.png) | ![Summary](docs/images/summary.png) |

## Descarga

Descarga `HollowKnightRPG-1.1.0.zip` desde la página de **Releases** de este repositorio (o desde Nexus Mods).

## Instalación

1. Instala **BepInEx 5** (x64) en la carpeta del juego (`...\steamapps\common\Hollow Knight`).
2. Abre el juego una vez con BepInEx para que cree sus carpetas.
3. Descomprime `HollowKnightRPG-1.1.0.zip` en la carpeta del juego. Queda
   `Hollow Knight\BepInEx\plugins\HollowKnightRPG.dll`.

Para desinstalar, borra ese DLL. El progreso RPG está en `BepInEx\config\hollowknight.rpg.partidaN.cfg`, uno por cada
ranura de guardado. Las opciones están en `BepInEx\config\hollowknight.rpg.cfg`.

## Qué añade

- **Niveles y EXP** (nivel máximo 50). Los enemigos dan EXP según su vida original y el nivel de su zona. Cada 10
  niveles hay que **ascender** sentado en un banco, pagando Geo.
- **Cuatro estadísticas** (Fuerza, Agilidad, Vitalidad, Alma; hasta 50 puntos cada una), con **hitos** cada 10 puntos.
  Se reparten y se reasignan en un banco.
- **Árbol de ascensión**: habilidades que se compran con los puntos de ascenso de los jefes principales.
- **Puntos extra** la primera vez que derrotas un jefe, un enemigo de élite, una emboscada o una prueba del Coliseo.
- **Nivel por zona**: cada zona tiene un nivel fijo (Bocasucia 1 … Hogar de los Dioses 50), visible en el mapa. Los
  enemigos tienen más vida según ese nivel; las fases de los jefes se mantienen.
- **Barras de vida** con el nivel del enemigo. La barra de jefe es una sola para toda la pelea, partida si hay varios
  jefes, y se rompe en el golpe final.
- **Números de daño** de colores (crítico, hechizo, combo), **contador de combo** con bonos de daño y EXP, **orbes de
  EXP** y **cámara lenta** al derrotar jefes, élites y el último enemigo de cada emboscada.
- Pestaña **RPG** en el inventario, justo después del Inventario. Funciona desde el inicio del juego.

## Idiomas

Español, inglés, francés, alemán, italiano, portugués (Brasil), ruso, chino simplificado, chino tradicional, japonés y
coreano. Las traducciones van dentro del DLL (no hay archivos aparte) y el mod cambia de idioma al momento si lo cambias
en las opciones del juego. En ruso, chino, japonés y coreano el menú del mod usa una fuente de Windows con esos
caracteres (Georgia, Microsoft YaHei, Microsoft JhengHei, Yu Gothic, Malgun Gothic).

## Equilibrio

Las estadísticas, hitos y habilidades te hacen mucho más fuerte, así que los enemigos tienen más vida a propósito:

- Enemigos normales: +15% de vida, más +1,5% por nivel de zona.
- Jefes: +75% de vida, más +1,875% por nivel de zona (Hornet en el Sendero Verde: 225 → 423).
- Un golpe no puede quitar más del 15% de la vida de un jefe.
- Las fases de los jefes cambian en el mismo punto que en el juego original y el daño de los enemigos no cambia.
- Todo se ajusta en `hollowknight.rpg.cfg` (`[Balance]`).

## Misceláneo / calidad de vida

- **Cámara lenta en el golpe final** a jefes, élites y el último enemigo de cada emboscada: tiempo ralentizado, onda
  expansiva, música más grave y la barra del jefe rompiéndose. Funciona en los tres finales, Grimm y el Rey de las
  Pesadillas, los Panteones y la Radiancia Absoluta. En `[Efectos]` se elige cuándo sale (`Importantes` por defecto,
  `Jefes`, `Pruebas` o `Desactivado`) y la onda se puede quitar aparte.
- Orbes y barra de EXP (desactivables), aviso de nuevo nivel y nivel RPG en la pantalla de partidas.

## Controles

| Acción | Teclado | Mando |
| --- | --- | --- |
| Abrir el inventario en la pestaña RPG | `F6` | `L3` |
| Cambiar de pestaña | Teclas de cambio de pestaña del juego o las flechas | LT / RT o la cruceta |
| Abrir una tarjeta / volver | Aceptar / Cancelar del juego | A / B |

## Opciones (`hollowknight.rpg.cfg`)

- `[Balance]`: vida extra de enemigos y jefes por nivel, y tope de daño por golpe a los jefes.
- `[HealthBars]`: barras de enemigos y jefes, y números de daño.
- `[Efectos]`: cámara lenta (`Importantes`, `Jefes`, `Pruebas`, `Desactivado`), onda, barra y orbes de EXP.
- `[Combo]`: activar o desactivar el contador de combo.

## Compatibilidad

- Hecho para la versión actual de Steam (Windows) con BepInEx 5.4.23. No es un mod de Lumafly / Modding API.
- **No es compatible con otros mods de barras de vida** (de enemigos o jefes): este mod ya incluye las suyas y usarlos
  juntos muestra barras duplicadas o en conflicto. *Not compatible with other health bar mods.*

## Créditos / Credits

Algunas ideas se inspiran en [SilksongRPG](https://www.nexusmods.com/hollowknightsilksong/mods/1411), el mod RPG para
Hollow Knight: Silksong. Este es un mod independiente para el Hollow Knight original: no reutiliza código ni recursos de
ese mod. *Some ideas were inspired by SilksongRPG for Hollow Knight: Silksong; no code or assets were reused.*

## Compilar

Requiere .NET SDK. Copia `LocalBuildProperties.props.example` como `LocalBuildProperties.props`, pon en
`HollowKnightPath` la carpeta del juego (con BepInEx instalado) y ejecuta `dotnet build -c Release`. El DLL queda en
`bin\Release\net472\HollowKnightRPG.dll`.

### Estructura

- `src/Mod`: progresión, enemigos, jefes, recompensas, combo y parches del juego.
- `src/Menu`: interfaz (pestaña RPG, páginas del menú, barras, números, cámara lenta, mapa).
- `src/Common`: idioma y traducciones (`Loc.cs`, `LocTable.cs`), etiquetas de texto e iconos.
- `docs/PRUEBAS.md`: registro de pruebas. `docs/HISTORIAL.md`: notas de desarrollo por versión.
- `tools/simulacion_balance.py`: simulación del balance (jefes y ritmo de niveles).

---

## English summary

- **Levels and EXP** (cap 50), with **ascensions** every 10 levels bought at a bench with Geo.
- **Four stats** (Strength, Agility, Vitality, Soul; up to 50 each) with **milestones** every 10 points. Spend or
  respec them at a bench.
- **Ascension tree** bought with points from main bosses.
- **Bonus points** the first time you beat a boss, an elite enemy, an ambush or a Colosseum trial.
- **Zone levels** shown on the map. Enemies get more health by zone level, and boss phases are preserved.
- **Health bars** with levels, one bar per boss fight, **damage numbers**, **combo counter**, **EXP orbs** and
  **slow motion** on important kills.
- **RPG tab** in the inventory, right after the Inventory tab, available from the start of the game. Open it directly
  with `F6` / `L3`.

- **Languages**: English, Spanish, French, German, Italian, Brazilian Portuguese, Russian, Simplified Chinese,
  Traditional Chinese, Japanese and Korean, built into the DLL.

Install: extract the zip into the game folder so you get `BepInEx\plugins\HollowKnightRPG.dll`. Progress is saved per
save slot in `BepInEx\config\hollowknight.rpg.partidaN.cfg`.
