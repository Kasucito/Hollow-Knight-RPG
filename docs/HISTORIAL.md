# Hollow Knight RPG

Prototipo de progresion RPG para Hollow Knight original. Se carga como plugin de **BepInEx 5** y usa Harmony para los hooks; no necesita Scarab ni Hollow Knight Modding API. No reutiliza codigo ni recursos del DLL de SilksongRPG.

## Contenido

- Pestaña **RPG** dentro del inventario del juego, entre Amuletos y Mapa: se llega con LT / RT y se desliza como las demás pestañas. Tiene cuatro tarjetas (Estadísticas, Hitos, Ascensión, Resumen); cada una abre su parte del menú del mod dentro de la propia pestaña, con el marco y el fondo del inventario (LT / RT cambian de parte, cancelar vuelve a las tarjetas). `F6` o L3 (`JoystickButton8`) abren el inventario directamente en la pestaña RPG, y la cierran si ya estás en ella. Mientras el menú está abierto, el inventario de debajo no recibe la entrada. Usa los sonidos de la interfaz del juego y un destello al mejorar estadísticas. Diseño al estilo de las interfaces del juego: separadores finos, punteros ornamentales a ambos lados de la opción seleccionada, barras de cinco segmentos y un rombo con los puntos disponibles. Intentar asignar sin puntos, fuera de un banco o con la estadística al máximo reproduce un golpe sordo de error. El aviso de nuevo nivel usa el estilo de los títulos de zona del juego; los puntos ganados salen aparte en la esquina inferior derecha.
- Las mejoras de estadisticas y ascension solo se pueden asignar sentado en un banco. El menu informa cuando el jugador no esta en un banco y desactiva las opciones.
- El nivel RPG actual aparece en el texto de cada espacio de guardado del selector de partidas. Como el progreso RPG se guarda globalmente en la configuracion de BepInEx, todos los espacios muestran el mismo nivel.
- Cinco estadisticas, con limite de 100 puntos por rama:
  - **Fuerza:** +1% al dano de aguja y +0,5% al retroceso causado por punto; maximos de 100% y 50%.
  - **Agilidad:** +0,4% a la velocidad de ataque por punto, hasta 40%. Reduce tanto la duracion del golpe como el tiempo de espera entre golpes, asi que funciona con y sin Golpe Rapido.
  - **Vitalidad:** regeneracion pasiva desde el primer punto (1 mascara cada 90 s con 1 punto, bajando hasta 35 s con 50), concentracion +1% mas rapida por punto (el doble de rapida con 100) y hasta 50% de resistencia al retroceso. No da mascaras extra.
  - **Alma:** +1,5% al dano de hechizos y -0,5% al coste de alma por punto; maximos de 150% y 50%.
  - **Suerte:** eliminada en la 0.0.57 (el crítico pasó a Fuerza; la EXP y el Geo, al árbol de ascensión). Los puntos que tuvieras en Suerte se devuelven al cargar.
- Debajo del nombre de cada estadística se ve su efecto actual, que se actualiza al asignar puntos.
- Pestaña **RESUMEN** (derecha / RT desde las estadísticas; izquierda o cancelar para volver): los valores del Caballero en el juego original y con el mod (`original → mod`): daño del aguijón, crítico, tiempo entre golpes, retroceso, daño de hechizos y de Espíritu vengativo / Alma sombría, alma por hechizo, alma máxima, máscaras, regeneración, tiempo para curar una máscara, resistencia al retroceso, EXP, Geo, nivel del mundo y resistencia de los enemigos. Tiene en cuenta los amuletos que cambian esos valores de base (Golpe Rápido, Concentración Rápida, Torcedor de Hechizos).
- El nivel maximo es 50. Cada nivel ganado concede 1 punto de estadistica. Ademas, la primera vez:
  - **Jefe principal** derrotado: +2 puntos. **Jefe menor** (Madre Gruz, Rey Vengamosca, Cargador de Musgo Masivo, Mawlek Melancolico, Guardian de Cristal, Oblobbles): +1.
  - **Enemigo de elite** (enemigos unicos del mundo que no reaparecen: Rey Vengamosca, Baldur Anciano, Guerrero de Almas, Guardian de Cristal, Acechador Palido, Grimmkin...): +1. Llevan una **calavera** junto al rombo de nivel de su barra; los jefes menores tambien.
  - **Emboscada** ganada (salas que cierran las salidas hasta vencer a todos los enemigos): +1 por sala. Cuenta solo si la maquina de la pelea (`Battle Control`) pasa de las oleadas (`Wave...`) al final (`End...`) sin recargar la sala y con el Caballero vivo; morir dentro y volver no da el punto. Si el rival de la emboscada es un enemigo de elite (como el Guerrero del Alma) o un jefe, solo cuenta su punto, no el de la emboscada. El log registra cada emboscada vigilada y sus estados.
  - No cuentan el Coliseo, Godhome, los Panteones, el Salon de Dioses ni los sueños. Las partidas anteriores reciben el segundo punto de los jefes principales ya derrotados al cargar esta version.
- Se requieren `150 + 35 * (nivel - 1)` EXP para el siguiente nivel. Al llegar al tope actual (niveles 10, 20, 30 y 40), la EXP adicional queda guardada hasta ascender en un banco. Los ascensos cuestan 200, 400, 600 y 800 Geo, respectivamente, y desbloquean el siguiente tramo hasta el nivel 50.
- El mapa muestra el rango de nivel recomendado de la zona: 1-5 en Bocasucia/Cruces Olvidados; 6-10 en Sendero Verde/Cañon Nublado; 11-16 en Paramos Fungicos, Ciudad oeste y base de Cumbre de Cristal; 17-24 en Canales Reales, Tierras de Reposo, Cuenca Antigua y Ciudad este; 25-32 en Nido Profundo, Limites del Reino, Jardines de la Reina y Acantilados; 33-40 en Colmena, Abismo, Palacio Blanco y Cruces Infectados; 41-50 en Coliseo, Grimm y Godhome.
- La vida de **todos los enemigos** aumenta segun el nivel que les da su zona: enemigos normales +20% fijo y +2% por nivel; jefes +100% fijo (el doble) y +2,5% por nivel (Hornet en el Sendero Verde, nivel 7: 225 -> 489; un jefe de nivel 40 tiene x3). El nivel de los enemigos es un **valor fijo por zona** (no depende de tu nivel): cada zona tiene su propio nivel dentro de su tramo, todas las salas de un area general tienen el mismo nivel, incluidas sus subzonas (Lago de Unn y Santuario de Piedra en el Sendero Verde, Montículo Ancestral en los Cruces, Archivos en el Cañón, Aldea Mantis en los Páramos...). Por ejemplo Bocasucia 1, Cruces Olvidados 4 (tambien infectados), Sendero Verde 7, Cañón Nublado 9, Páramos Fúngicos 12, Cumbre de Cristal 16, Ciudad de las Lágrimas 17, Tierras de Reposo 18, Canales 20, Riscos 25, Nido Profundo 28, Jardines 30, Cuenca 34, Palacio Blanco 38, Coliseo 45 y Godhome 50. El mapa muestra ese número en cada zona. La vida real del juego no se toca: el mod reduce el dano que reciben en esa proporcion, asi los jefes cuyas fases dependen de valores fijos de vida cambian de fase en el mismo punto relativo que en el juego original. Ademas, un solo golpe no puede quitar mas del 15% de la vida de un jefe (nunca se matan en dos golpes). Todo se ajusta en la seccion `[Balance]` de `hollowknight.rpg.cfg` (`EnemyHealthBase`, `EnemyHealthPerLevel`, `BossHealthBase`, `BossHealthPerLevel`, `BossMaxHitFraction`).
- **Barras de vida**: con forma de línea, como los deslizadores de volumen del juego (línea fina tenue de fondo, la vida en blanco y un rastro que baja despacio). Sobre cada enemigo aparece al golpearlo, con el rombo de nivel a la izquierda (número centrado) y la vida `actual / total` alineada sobre el extremo derecho de la línea (opcion `EnemyBarsAlwaysVisible` para verla siempre). Los jefes muestran una barra ancha abajo en el centro con su nivel y la vida `actual / maxima`; al derrotarlos la barra tiembla, destella y se rompe en pedazos. El Falso Caballero y el Campeón Fallido tienen **dos barras que se alternan**: con armadura se ve la barra `ARMADURA` y, con la cabeza fuera (aturdido o al caer al vacío), la barra `CUERPO`; cada una muestra la vida de ese momento, sin acumular. La barra se rompe solo con la muerte real del jefe (al terminar la 4.ª reserva de la cabeza). En las peleas de **varios jefes a la vez** (Señores Mantis, Hermanas de Batalla, Caballeros Vigía) la barra grande se adapta: con un solo jefe peleando es toda suya, y con dos o tres se parte en secciones iguales, cada una con la vida `actual / total` de ese jefe (el log anota cada cambio: "Barra de jefe partida en N"). Cada pelea de jefe usa **una sola barra** con la vida total, aunque tenga fases o varios jefes: Falso Caballero y Campeón Fallido (armadura que se rellena en cada fase + cabeza), Maestro y Tirano de Almas (segunda fase con vida nueva), Señores Mantis, Caballeros Vigía, Oro y Mato, Hermanas de Batalla, Domador de Dioses y Oblobbles (varios jefes a la vez, incluidos los que aún no han salido). El máximo se fija al empezar la pelea (todas las partes, incluidas las que aún no han salido, más las fases conocidas) y la barra solo baja con el daño real de tus golpes; solo el Caballero Hueco, al revivir con +250, amplía el máximo. En `BepInEx\LogOutput.log` queda un registro de cada pelea de jefe (partes agrupadas, subidas de vida internas y daño final) para poder ajustar cualquier jefe. La pelea termina con la muerte real del último jefe: la EXP se da una vez según la vida total y cuenta como un solo punto de jefe. Los valores son los del mod (vida original x bono de nivel). El color del rombo indica el peligro: rojizo si el enemigo te supera, dorado si es de tu nivel, gris si es mucho mas debil. Se ocultan en menus, pausa, mapa y escenas. Opciones en la seccion `[HealthBars]`.
- **Numeros de dano**: cada golpe muestra un numero flotante sobre el enemigo con el dano en los valores del mod (los mismos de la barra). Color crema para aguijon y amuletos, azul para hechizos y gris para otras fuentes; los golpes fuertes salen mas grandes y en negrita, y los golpes muy seguidos (espinas, Grito Abisal) se suman en un solo numero. La barra de los jefes muestra ademas el dano acumulado de la racha actual (`-245`), que se reinicia tras 2 segundos sin golpear. Se desactivan con `ShowDamageNumbers`.
- El mapa muestra un rombo con el rango de nivel sobre cada zona (dorado: tu nivel esta dentro del rango; rojizo: la zona es mas fuerte que tu; gris: ya la superaste). Las insignias se colocan sobre los objetos `area...` del mapa del juego; los nombres encontrados quedan en el registro de BepInEx (`Map level badges: ...`).
- Si **Damage Values** esta instalado, el nivel RPG del enemigo aparece como `NIV n` junto a su vida actual/maxima. La compatibilidad es opcional; Damage Values conserva sus numeros de dano calculados a partir de la perdida real de vida.
- **EXP**: todas las especies que se pueden matar dan EXP, las mates como las mates (aguijon, hechizos, amuletos, espinas...), porque se calcula al morir el enemigo. Cada especie tiene una EXP fija segun su vida original en el juego, `min(150, 3 + 2,5 * raiz(vida))`, que se multiplica por el nivel de la zona (+6% por nivel sobre el 1), el nivel del mundo y Suerte. Si tu nivel supera el maximo de la zona, la EXP baja un 15% por cada nivel de mas (minimo 10%), asi no se puede sobrepasar demasiado el ritmo del juego farmeando zonas faciles.
- Balance verificado con `simulacion_balance.py` (recorrido completo hasta Radiance y Absolute Radiance): con un juego normal terminas la historia cerca del nivel 45 y llegas a 50 en el Coliseo; con puntos repartidos los jefes quedan parecidos al juego original o algo mas dificiles (Absolute Radiance x0,96; los primeros jefes como Hornet x1,2), con builds de Alma hasta un ~20% mas faciles, y sin gastar puntos bastante mas dificiles.
- El nivel del mundo sube cada 10 niveles RPG, hasta nivel 5. Cada nivel anade 1% de resistencia de enemigos y 3% a la EXP obtenida. El mod no cambia el dano que hacen los enemigos: cada golpe quita las mismas mascaras que en el juego original.
- El menu incluye un resumen de bonificaciones activas, el nivel del mundo y los puntos disponibles. La opcion **ASCENDER** muestra su costo en Geo, y se habilita al alcanzar el nivel requerido, estar en un banco y tener Geo suficiente.
- Progreso guardado en `BepInEx\config\hollowknight.rpg.cfg`; esta primera version comparte la progresion entre partidas. Si existe el archivo anterior `copilot.hollowknight.rpg.cfg`, se copia automaticamente al nuevo nombre si este aun no existe.

Los efectos crecen con los puntos asignados, con limites para evitar romper el ritmo del juego. La reduccion de alma usa el metodo comun de consumo de alma, por lo que tambien afecta a la concentracion.

## Compilar

Requiere .NET SDK, BepInEx 5 y Hollow Knight. El proyecto usa las DLL de la instalacion indicada en `LocalBuildProperties.props`. Para cambiar la ruta, copia `LocalBuildProperties.props.example` como `LocalBuildProperties.props` y edita `HollowKnightPath`.

```powershell
dotnet build .\HKRPG.csproj
```

El proyecto apunta al juego de Steam en su ruta predeterminada si no se configura otra. El paquete de referencias de .NET Framework 4.7.2 se restaura durante la compilacion. Los archivos fuente C# estan junto al archivo del proyecto, en esta misma carpeta. El ensamblado resultante es `bin\Debug\net472\HollowKnightRPG.dll`; instalalo directamente en `BepInEx\plugins\HollowKnightRPG.dll`.

## Efectos (0.0.38 - 0.0.42)
- **Cámara lenta al derrotar** (`[Efectos] CamaraLentaAlDerrotar`): `Importantes` = jefes, enemigos de élite y el último enemigo de cada emboscada; `Jefes`; `Pruebas` = cualquier enemigo; `Desactivado`. Congelado breve, destello, rayos y onda, viñeta, sacudida, golpe sonoro cinemático y la música más grave y lenta durante ~2,6 s.
- **Barra de experiencia** (`[Efectos] BarraDeExperiencia`, experimental): aparece abajo en el centro al ganar EXP, se llena con animación, suma la EXP de los enemigos seguidos y destella al subir de nivel.
- **Jefes:** dan una EXP fija de nivel del área × 10 (Falso Caballero 40, Hornet 70).
- Sonidos generados por el mod: golpe crítico, subida de nivel (soplo grave que se resuelve en un acorde cálido) y golpe final.
- Aviso en el banco: "MENÚ RPG F6 / L3" en la esquina según uses teclado o mando.

## Progreso por partida (0.0.43)
- Cada ranura del juego tiene su propio progreso RPG en `BepInEx\config\hollowknight.rpg.partidaN.cfg` (N = 1-4): nivel, EXP, puntos, estadísticas, ascensión y jefes / élites / emboscadas vencidos.
- **Partida nueva:** empieza desde cero. **Borrar una partida** en el menú del juego borra también su progreso RPG.
- La primera partida que se cargue después de actualizar hereda una sola vez el progreso antiguo del `.cfg` general; después ese archivo queda solo con las opciones del mod.
- El menú de selección de partida muestra el nivel RPG de cada ranura.
- Al arrancar, el log indica cuántos parches se aplicaron (si alguno falla, los demás siguen funcionando) y si falta alguna pieza interna del juego.

## Puntos (0.0.45)
- Tope de **50 puntos por estadística**. Todos los jefes dan **1 punto** (principales y menores); élites y emboscadas, 1.
- Por punto: Fuerza +1,2% daño (máx. 60%) y +1% retroceso; Agilidad +0,5% velocidad (máx. 25%); Vitalidad regeneración 90 s → 35 s con 50, concentración +1,2% y +1% resistencia al retroceso; Alma +1,8% daño de hechizos y -0,6% coste de alma; Suerte +0,2% crítico (x1,75), +0,3% EXP y +0,6% Geo.
- Simulación: Absolute Radiance x0,95 con puntos repartidos (antes 0,94), sin cambios en la curva de niveles.

## Hitos, talentos y reasignación (0.0.46)
- **Por punto:** Fuerza +0,6% daño y +1% retroceso; Agilidad +0,25% velocidad; Vitalidad regeneración 90 s → 35 s con 50, +0,6% concentración y +1% resistencia al retroceso; Alma +0,9% hechizos y -0,3% coste; Suerte +0,1% crítico, +0,3% EXP y +0,6% Geo. La mayor parte del poder ahora viene de los hitos.
- **Hitos (10 / 25 / 50 puntos):**
  - Fuerza: Filo (aguijón +5%) · Tercer golpe (cada 3.er golpe seguido al mismo enemigo +20%) · Rematar (+20% a enemigos con menos del 30% de vida).
  - Agilidad: Paso ligero (dash 15% más rápido) · Contraataque (golpe en los 0,6 s tras un dash +20%) · Viento (dash 30% más rápido, contraataque +35%).
  - Vitalidad: Alma serena (curarte da 8 de alma) · Guardia (+0,25 s de invulnerabilidad) · Sangre vital (10% de curar 1 máscara al matar).
  - Alma: Ahorro (hechizos -3 de alma) · Eco del alma (el aguijón da +3 de alma) · Hechizo crítico (los hechizos pueden ser críticos).
  - Suerte: Fortuna (cada crítico da 6 de alma) · Golpe brutal (críticos x2) · Botín doble (15% de doble EXP).
- **Puntos de ascenso:** solo los dan los jefes principales (1 la primera vez). Ascender pide estar en el tope de nivel, el Geo y 1 punto de ascenso.
- **Talentos:** cada ascensión deja elegir 1 de 3 talentos permanentes (Sed de alma, Furia, Cazador, Codicia, Sabiduría, Concentración serena, Ojo certero, Hechicero, Vigor). Las opciones son fijas para cada elección.
- **Reasignar:** sentado en un banco, R (teclado) o Y / △ (mando) dos veces devuelve todos los puntos asignados por 150 Geo, 300 la segunda vez, 450...
- Simulación: Absolute Radiance x0,94 con puntos repartidos; las builds especializadas que llegan a los hitos altos quedan algo más fáciles (x0,85).
- **Barras de élite (0.0.47):** los enemigos de élite (los que dan punto) usan la barra grande de abajo con la calavera, como los jefes. Si hay varios élites a la vez (los dos Ogros Shrumal de la emboscada de los Páramos), la barra se parte en una sección por cada uno, como con los Señores Mantis. Los enemigos normales de las emboscadas siguen con la barra pequeña.
- **Vida (0.0.51):** el aumento de vida baja un 25%. Enemigos normales: +15% fijo y +1,5% por nivel. Jefes: +75% fijo y +1,875% por nivel (Hornet en el Sendero Verde: 423). Absolute Radiance x0,90 con puntos repartidos.


## Pestañas, árbol de ascensión y adiós a Suerte (0.0.57)
- La página tiene 4 pestañas que se recorren con izquierda / derecha (o LT / RT): **ESTADÍSTICAS · HITOS · ASCENSIÓN · RESUMEN**. Cancelar vuelve a ESTADÍSTICAS.
- **ESTADÍSTICAS:** 4 estadísticas (Fuerza, Agilidad, Vitalidad, Alma). Junto a cada nombre, 3 rombos marcan los hitos conseguidos (10, 25, 50).
- **Por punto:** Fuerza +0,4% daño, +0,1% de **crítico** (x1,75) y +1% retroceso; Agilidad +0,2% velocidad; Vitalidad regeneración 90 s → 35 s con 50, +0,4% concentración y +1% resistencia al retroceso; Alma +0,6% hechizos y -0,2% coste.
- **HITOS:** los 12 hitos con su descripción completa, cuáles están activos y cuántos puntos faltan para el resto.
- **ASCENSIÓN (árbol permanente):** los puntos de ascenso (1 por jefe principal, la primera vez) se gastan cuando quieras sentado en un banco. Ascender (subir el tope de nivel) vuelve a costar solo Geo.
  - Combate: Furia (2 niveles, 1+2 pts: +15% / +30% al aguijón con 2 máscaras o menos) · Cazador (1+2: +6% / +12% a jefes y élites) · Ojo certero (1+2: +3% / +6% de crítico) · Sed de alma (1+1: +2 / +4 de alma por golpe).
  - Magia y vida: Hechicero (1+2: +8% / +16% hechizos) · Concentración serena (1+1: +12% / +25%) · Vigor (1+2: regeneración +12% / +25% más rápida).
  - Fortuna: Codicia (3 niveles de 1 punto: +15% / +30% / +45% de Geo) · Sabiduría (1 nivel, 3 puntos: +25% de EXP).
- Partidas anteriores: se devuelven los puntos de ascenso gastados en ascender y los talentos que tenías se compran a nivel 1 con ellos.
- Hitos de Suerte eliminados. El resto de hitos no cambia.
- Simulación (con el árbol completo al final): Absolute Radiance x0,86 equilibrado, x0,87 Fuerza / Vitalidad, x0,92 Alma; las builds quedan más igualadas que antes (0,81–0,90). Hornet Protectora x1,22. Sin gastar puntos x1,39.

## Vida de jefes según la wiki (0.0.60)
- Tabla con la vida original de los jefes (hollowknight.wiki). Los que el juego ajusta según las mejoras del aguijón (Defensor del Estiércol, Coleccionista, Guardián Enfurecido, Caballeros Vigía, Caballero de la Colmena, Grimm y los 7 Guerreros de los Sueños) usan desde el principio la vida que les corresponde, así la barra no se queda corta aunque el juego se la suba al empezar la pelea.
- El resto de jefes de la tabla solo se comparan: el registro de BepInEx indica en cada pelea si la vida real coincide con la de la wiki.
- En el Coliseo de los Tontos y en el Hogar de los Dioses se usa siempre la vida real (tienen valores propios).

## Emboscadas más estrictas (0.0.61 / 0.0.62)
- Los jefes cargados en una escena aparte ("Waterways_05_boss") ya se reconocen como jefe de la sala: su pelea no cuenta como emboscada.
- Una emboscada solo da punto si en la sala cayó al menos 1 enemigo normal (no jefe ni élite; 0.0.69: antes 3, la del Caballero de Musgo del Sendero Verde es de un solo enemigo). Así una pelea de jefe que use el sistema de puertas de las emboscadas no da el punto extra aunque no esté en ninguna lista. El registro de BepInEx indica cuándo se descarta una por este motivo.

## Árbol de ascensión de 5 niveles (0.0.66)
- Cada habilidad tiene 5 niveles de 1 punto que se desbloquean con el nivel del Caballero (10, 20, 30, 40 y 50). En la pestaña ASCENSIÓN los rombos van de izquierda a derecha: dorados (comprados), contorno (disponibles) y apagados (bloqueados por nivel).
- Por nivel: Furia +8% (aguijón con 2 máscaras o menos) · Cazador +4% a jefes y élites · Ojo certero +2% de crítico · Sed de alma +1 de alma por golpe · Hechicero +5% hechizos · Concentración serena +8% · Vigor regeneración +6% más rápida · Codicia +10% de Geo.
- Sabiduría: 3 niveles de 2 puntos (+10% de EXP cada uno), desbloqueados a los niveles 15, 30 y 45.
- El árbol completo cuesta 46 puntos y el juego da 29 (uno por jefe principal): hay que elegir.
- Partidas anteriores: se devuelven todos los puntos de ascenso gastados para repartirlos de nuevo.
- Simulación: Absolute Radiance x0,87 equilibrado (antes 0,86), Alma x0,93, Hornet x1,22.

## Orbes de experiencia (0.0.67)
- Al derrotar un enemigo salen orbes blancos (como los de Minecraft) que se dispersan un instante y vuelan hacia el Caballero, donde se absorben con un pequeño destello. Más EXP, más orbes (3 a 10; hasta 18 en jefes).
- Es solo visual: la EXP se suma igual que antes. Van con el tiempo del juego, así que en la cámara lenta también van lentos.
- Se pueden desactivar en `[Efectos] OrbesDeExperiencia`.

## Ogros Shrumal (0.0.70)
- Ya no son élites con punto propio. Dentro de su emboscada (Fungus2_05) se siguen viendo como élites: barra grande partida, calavera y cámara lenta al derrotar a cada uno. La sala da 1 punto, el de la emboscada.
- El ogro que vuelve a aparecer en la sala después de ganar la emboscada es un enemigo normal.
- Partidas anteriores: los puntos de élite que dieron los ogros se cambian por el único punto de la emboscada.

## 5 hitos por estadística (0.0.76)
- Un hito cada 10 puntos (10, 20, 30, 40, 50). Los rombos están sobre la barra de progreso de cada estadística, al final de cada segmento.
- Fuerza: Filo (aguijón +5%) · Tercer golpe (+20%) · Golpe brutal (críticos x2) · Rematar (+20% a enemigos con menos del 30%) · Precisión (+5% de crítico).
- Agilidad: Paso ligero (dash 15%) · Contraataque (+20% tras dash) · Reflejos (contraataque durante 1 s) · Viento (dash 30%, contraataque +35%) · Ritmo (golpes 5% más rápidos).
- Vitalidad: Alma serena (curarte da 8 de alma) · Guardia (+0,25 s invulnerable) · Recuperación (regeneración 10% más rápida) · Segundo aliento (a 1 máscara recuperas otra, cada 90 s) · Sangre vital (10% de curar al matar).
- Alma: Ahorro (-3 de alma) · Eco del alma (+3 de alma por golpe) · Poder arcano (hechizos +10%) · Hechizo crítico · Torrente (matar con hechizo da 15 de alma).
- Simulación: Absolute Radiance x0,86 equilibrado, x0,84 Fuerza / Vitalidad, x0,90 Alma; Hornet x1,22.

## Orden de zonas corregido (0.0.81)
- Cuenca Antigua 30 (antes 34), Jardines de la Reina 32 (antes 30), Límites del Reino 33 (antes 30): las Alas de Monarca de la Cuenca hacen falta para llegar a Hornet Centinela.
- Mapa: los rombos de nivel van debajo del nombre de cada zona en la vista general del inventario.

## Coliseo de los Necios (0.0.85)
- Cada prueba con su nivel: Guerrero 30, Conquistador 40, Necio 50 (antes todo el Coliseo era 45).
- Ganar cada prueba por primera vez da +1 punto de estadística; la del Necio además +1 de ascenso. Los jefes de dentro (Zote, Oblobbles, Domador de Dioses) ya no dan puntos por separado; si en una partida anterior ya los dieron, la prueba no repite el punto.
- Cámara lenta asegurada con el último enemigo de cada prueba (Zote el Poderoso, los Oblobbles, el Domador de Dioses y su bestia). Si la prueba acaba con otro enemigo, sale al darse por ganada.

## Hitos con candado (0.0.97)
- En la pestaña HITOS cada hito sin alcanzar está tapado por un cuadro oscuro con candado: solo se ve su umbral y cuántos puntos faltan.
- Al alcanzar uno, la página salta sola a HITOS y el candado tiembla, se agrieta y se rompe en trozos, con destello y sonido; luego aparece el hito en dorado. Si se alcanzan varios a la vez, se rompen uno detrás de otro.
- Si al reasignar pierdes un hito, se vuelve a tapar y se romperá otra vez al recuperarlo. Los hitos que ya tenías antes de esta versión quedan abiertos sin animación.

## Candados y calidad visual (0.1.0)
- Calavera de élite, candado y todos los rombos del mod en alta calidad; los rombos tienen las esquinas redondeadas.
- ASCENSIÓN: cada nivel del árbol (10, 20, 30, 40, 50) es una columna tapada con un candado arriba hasta llegar a ese nivel del Caballero; Sabiduría lleva candados pequeños en sus rombos (15, 30, 45).
- Las roturas de candados (hitos y árbol) se ven al entrar en su pestaña; la página ya no salta sola.

## Cruces infectados (0.1.1)
- Cuando los Cruces Olvidados se infectan (al conseguir las Alas de Monarca o matar al primer Soñador), la zona pasa de nivel 4 a nivel 35: enemigos, mapa y panel de niveles.

## Mapa y Uumuu (0.1.2)
- La lista "NIVEL DE ZONA" del mapa reconoce el Cañón Nublado (antes no aparecía) y recalcula los niveles cada vez que se abre, así que refleja cambios como la infección de los Cruces sin reiniciar.
- Uumuu, el protector de la Maestra Monomon, pasa de nivel 9 a nivel 35: se pelea después de la Capa Sombría del Abismo (nivel 30). El resto de los Archivos y del Cañón Nublado siguen a nivel 9.

## Soñadores (0.1.3)
- Lurien, Monomon y Herrah dan cada uno 1 punto de estadística y 1 punto de ascenso la primera vez que se derrotan (si ya estaban derrotados, el punto se da al cargar la partida).
- No tienen cámara lenta ni barra de vida (0.1.4): su cuerpo no es un enemigo normal del juego.
- Balance: Radiancia Absoluta x0,86 (Equilibrado), x0,83 (Fuerza/Vitalidad), x0,85 (Alma).

## Combos (0.1.5)
- Cada golpe tuyo que quita vida a un enemigo (aguijón, hechizos o amuletos) suma 1 al combo. Los enemigos de decoración que no atacan no cuentan.
- La racha se corta al recibir daño o si pasa el margen sin golpear: 2,5 s golpeando a un solo enemigo, +0,5 s por cada enemigo distinto de la racha (hasta 4 s). La pausa y la cámara lenta no gastan el margen.
- Cada 10 golpes sube un tramo (máximo 5, a los 50 golpes): +10% de daño (a jefes y a enemigos normales), +10% de EXP de enemigos normales y +1% de probabilidad de crítico por tramo (hasta +50%, +50% y +5%). (0.1.85; antes +2% a jefes, +1% a enemigos y +4% de EXP por tramo.)
- Se muestra a la derecha de la pantalla, al instante, desde el tercer golpe (con 1 o 2 nunca sale): rombo con el número, "COMBO" al lado, una línea con el margen que queda y cinco rombos pequeños con el tramo (0.1.6: sin texto del bono). El rombo cambia de color con cada tramo, brilla al subir de tramo, tiembla en rojo si te golpean y se desliza al terminar.
- Los números de daño de los golpes potenciados por el combo (aguijón y amuletos) salen del color del tramo del contador, de dorado pálido (10 golpes) a rojo anaranjado (50 golpes); los hechizos siguen en azul, los críticos en amarillo con "!" y el daño sin combo en blanco (0.1.86).
- Se puede desactivar con `[Combo] Activar = false` en el .cfg.
- Balance: Radiancia Absoluta x0,85 (Equilibrado), x0,83 (Fuerza/Vitalidad), x0,85 (Alma); la historia termina un nivel antes como mucho.

## Nombres de hechizos (0.1.7)
- En RESUMEN los hechizos usan los nombres del juego en español y cambian solos al mejorarse: Espíritu vengativo → Alma sombría, Salto desolador → Oscuridad descendente, Espectros aulladores → Chillido del Abismo.

## Jefes de sueño (0.1.9)
- El Tirano de Almas y el Campeón Fallido se reconocen como jefes en el mundo (antes solo en el Hogar de los Dioses): barra grande con sus fases, cámara lenta y su punto de estadística y de ascenso. Si ya se habían vencido (o el Pariente Perdido), el punto se da al cargar la partida.

## Final verdadero (0.1.10)
- Radiance (en su sueño): el juego termina la pelea por script cuando le quedan 1300 de sus 3000 de vida, así que la barra solo cuenta los 1700 que hay que quitarle. El golpe final en lo alto de la subida (no los golpes durante el aturdimiento) cierra la pelea con cámara lenta, EXP y punto (0.1.11).
- Caballero Hueco: con el Corazón del Vacío y el Aguijón Onírico no hay cámara lenta; la pelea se cierra al entrar al sueño con su EXP y punto (0.1.11). En el final 1, o si se ignora a Hornet y se le mata, su muerte tiene cámara lenta; si recupera vida, la barra sube con ella.
- Balance sin cambios: la simulación ya usaba los 1700 de vida reales de la Radiance.
- 0.1.12: la barra del Caballero Hueco cuenta desde el principio su vida de la fase 4 (1000 + 250, según la wiki), así que ya no empieza en 2500 y crece después. Al vaciar la fase 4 se derrumba sin morir: ahí se cierra la pelea, con cámara lenta.
- 0.1.13: al empezar la fase 4 la barra del Caballero Hueco se ajusta a la vida real que le da el juego, así que llega a 0 justo al derrumbarse. El abanico de la cámara lenta de los jefes sale en el centro de su cuerpo en el último golpe.
- 0.1.14: si el golpe final cierra la pelea antes de que la barra se actualice, el número de vida se pone a 0 al romperse la barra.
- 0.1.15: con el Corazón del Vacío, mientras Hornet sujeta al Caballero Hueco su barra se oculta. Si se le ignora y se suelta, la barra vuelve y la pelea sigue normal (cámara lenta al morir); si se le invade con el Aguijón Onírico se pasa a la Radiance.

## Muertes por script (0.1.17)
- En el código del juego, un enemigo puede darse por derrotado sin pasar por `HealthManager.Die`: las acciones de PlayMaker `SendDeathEvent` (que llama a `EnemyDeathEffects.RecieveDeathEvent`: efectos de muerte y diario) y `SendHealthManagerDeathEvent` (que llama a `HealthManager.SendDeathEvent`). Las usan los jefes cuyo final es una escena.
- El mod escucha también esas dos llamadas: en ese momento el enemigo cuenta como derrotado aunque le quede vida, con cámara lenta, rotura de la barra, EXP y puntos. Excepción: el Caballero Hueco invadido con el Aguijón Onírico, que cierra su pelea sin cámara lenta.
- 0.1.18: la barra de la Radiance se oculta en cuanto se vacía (aturdimiento y subida final); la cámara lenta sigue saliendo con el golpe final.

## Guerreros de los sueños y mapa (0.1.19)
- Los guerreros de los sueños solo se pueden pelear con el Aguijón Onírico (Tierras de Reposo), así que los de zonas de nivel más bajo suben a nivel 20: Sin Ojos (Sendero Verde, antes 7), Anciano Hu (Páramos Fúngicos, antes 12) y Xero (Tierras de Reposo, antes 18). Gorb (25), Galien (28), Markoth (33) y Marmu (32) siguen con el nivel de su zona.
- Balance: Sin Ojos, Anciano Hu y Xero quedan en x1,13-1,21 (como Gorb, x1,12); Radiancia Absoluta x0,85 (Equilibrado), x0,82 (Fuerza/Vitalidad), x0,85 (Alma).
- La lista "NIVEL DE ZONA" reconoce "Acantilados Aulladores" (el nombre del juego en español) y "La Colmena".

## Rombos de nivel en el mapa (0.1.20)
- En la vista general del mapa, cada zona descubierta lleva un rombo con su nivel justo debajo de su nombre (color según el nivel del jugador). Sustituye a la lista "NIVEL DE ZONA".
- El rombo es un objeto del propio mapa, hijo del texto del nombre (misma cámara, capa, orden de dibujo y escala), así que no se desplaza ni cambia de tamaño, y se desvanece con el nombre.
- 0.1.21: cada nombre de zona aparece en varios textos del juego; los carteles de "zona vecina" del GameMap (`MapNextAreaDisplay`, en los bordes de cada área) tienen el mismo nombre y estaban en otra posición, lo que desplazaba los rombos. Ahora se elige el texto de la vista general.
- 0.1.22-0.1.23: el rombo se coloca con la pieza de cada zona (`Map/World Map/Wide Map/<zona>`), porque la caja del texto del nombre no coincide con lo que se ve. Todos tienen el mismo tamaño y cada uno está en un hueco libre junto al nombre (desplazamiento elegido a mano desde el centro de la pieza).
- 0.1.24: un solo rombo por zona, colgado de la pieza de la zona (en algunas zonas se creaban dos y el borde con el número salía corrido de su fondo), y un poco más grande para que el número quepa dentro.
- 0.1.25: cada rombo va en la posición que eligió el jugador moviéndolos a mano sobre una captura.

## Salas "GG_" del mundo normal (0.1.26)
- El juego nombra con "GG_" algunas salas del mundo normal añadidas con Godmaster: la guarida de la Acechadora Pálida (`GG_Lurker`), el Vertedero (`GG_Waterways`) y la tubería de los Canales Reales (`GG_Pipeway`). El mod las tomaba por el Hogar de los Dioses (nivel 50, sin élites ni puntos). Ahora son salas normales: la Acechadora Pálida es élite (barra grande, calavera, cámara lenta y punto) a nivel 33, y el Vertedero y la tubería usan el nivel de los Canales Reales.

## El Coleccionista (0.1.27)
- La Torre del Amor solo se abre con la Llave del Amor de los Jardines de la Reina (nivel 32), así que la torre y El Coleccionista pasan de nivel 17 (Ciudad de Lágrimas) a nivel 35.
- Balance: El Coleccionista queda en x1,00 (Equilibrado), igual que el Señor Traidor; la Radiancia Absoluta no cambia.
- 0.1.28: si la barra de un jefe queda vacía y ninguna de sus partes tiene vida (hace su animación de muerte sin morir todavía, como El Coleccionista), la pelea se cierra en ese momento con cámara lenta, en vez de esperar unos segundos.

## Muerte especial (0.1.29)
- Algunos enemigos tienen "muerte especial" en el juego (`hasSpecialDeath`): al llegar a 0 de vida, `HealthManager.Die` solo avisa a su máquina de estados ("ZERO HP") y no los marca como muertos. Les pasa a los familiares de Grimm. Ahora cuentan como derrotados en ese momento (cámara lenta, EXP y punto de élite). Los jefes no entran aquí: sus fases se cierran con la barra vacía.

## Familiares de Grimm y sonido de desbloqueo (0.1.30)
- Los familiares de Grimm solo aparecen con la Linterna de las Pesadillas encendida (necesita el Aguijón Onírico), así que tienen nivel mínimo: aprendiz 20, maestro 25 y de pesadilla 30 (o el de su zona si es mayor).
- El sonido al romperse un hito o un bloqueo de ascensión es un cristal rompiéndose cinemático (0.1.31): impacto grave con cola larga, estallido de cristal, muchos trozos cayendo, grietas, una resonancia metálica grave y reverberación oscura.

## Daño de amuletos (0.1.33)
- Algunos amuletos quitan vida sin pasar por la vía normal de los golpes (`HealthManager.TakeDamage`), sino por `HealthManager.SubtractHealth`: las nubes del Emblema del Defensor y de la Seta de Esporas (`ApplyExtraDamage`), las moscas del Nido de Tremátodos (`SpellFluke.DoDamage`) y la acción de PlayMaker `SubtractHP` cuando la ejecuta un ataque o aliado del jugador (como el Grimmchild). Ahora cuentan como tuyos: daño ajustado a la vida extra del nivel del enemigo, número de daño, barra, combo y EXP.
- Los Ogros Shrumal solo son "élite de emboscada" en la sala de su emboscada (Fungus2_05); en otras salas de los Páramos son enemigos normales.

## Vida quitada por script y Grimmchild (0.1.34)
- Si a un jefe le baja la vida sin un golpe que el mod haya visto (el juego se la quita por script, como al Rey de las Pesadillas Grimm al final), esa vida también se descuenta de su barra, así que llega a 0 cuando cae.
- La bola del Grimmchild no pasa por ninguna vía de daño que el mod pueda interceptar. Con el Grimmchild equipado, si un enemigo cercano pierde poca vida sin un golpe del mod, se cuenta como golpe del Grimmchild: se ajusta al nivel del enemigo (se le devuelve la parte que sobra), con número, barra, combo y EXP. No toca bajadas grandes ni las que dejan al enemigo a 0.
- 0.1.35: si el script del juego deja al jefe a 0 (su muerte), la pelea se cierra en ese mismo instante, sin el cuarto de segundo de margen.
- 0.1.37: el golpe que deja a un jefe a 0 y vacía su barra cierra la pelea en ese mismo golpe (cámara lenta incluida), aunque el juego no lo dé por muerto por la vía normal, como al Rey de las Pesadillas Grimm. No se aplica al Caballero Hueco (su fase 4) ni a los jefes con fases conocidas.

## Radiancia Absoluta (0.1.38)
- En el Hogar de los Dioses y los Panteones, la pelea contra la Radiancia Absoluta suma 2181 de vida según la wiki (400 + 450 + 300 + 750 + 281) y el juego la termina por script. La barra cuenta solo esos 2181 y el golpe que los completa (el último, en lo alto de la subida) cierra la pelea con cámara lenta.
- Se reconocen como jefes por nombre, por si su sala no lo indica: Radiancia Absoluta, Recipiente Puro, Gran Maestro del Aguijón Sly y Maestro Pintor Sheo.

## Hogar de los Dioses (0.1.39)
- En las salas del Hogar de los Dioses y los Panteones, el juego guarda la lista de jefes de la sala (`BossSceneController.bosses`). Todo lo que esté en esa lista cuenta como jefe: el Rey Vengamosca, el Guerrero de Almas y Oro y Mato tienen barra grande (antes salía la barra pequeña de enemigo normal).
- El juego cierra la sala cuando ya no quedan jefes (`BossSceneController.bossesLeft` a 0). Si una pelea del mod sigue abierta en ese momento (jefes que terminan por escena, como el Falso Caballero o los maestros del aguijón al rendirse), se cierra ahí con cámara lenta en el último golpe.
- Balance del combo (0.1.85, +10% por tramo): Radiancia Absoluta x0,83 (Equilibrado), x0,80 (Fuerza/Vitalidad), x0,83 (Alma); los jefes bajan 1-2% de dificultad y se llega a la Radiancia Absoluta un nivel antes (42 en vez de 41).
- 0.1.40: Oro y Mato se reconocen como jefes por su nombre (su sala no los lista a tiempo) y tienen cámara lenta al acabar la primera fase de Oro y al caer cada hermano (su "muerte especial"). El Falso Caballero cierra la pelea en el golpe que deja a 0 la última reserva del cuerpo. Al cerrarse la sala, la cámara lenta va donde está el jefe en ese momento (el Guerrero de Almas se teletransporta). Los jefes del Hogar de los Dioses no llevan la calavera de élite.

## Idioma (0.1.93)
- El mod sigue el idioma de las opciones del juego: en español si el juego está en español y en inglés con cualquier otro idioma. El cambio se aplica al momento.
- Las descripciones del archivo de configuración de BepInEx incluyen el texto en inglés (línea "EN:").

## 1.1.0 (versiones de prueba 1.0.2 a 1.0.6b)

- 1.0.2: traducción embebida (LocTable.cs, clave = texto inglés) a francés, alemán, italiano, portugués, ruso, chino,
  japonés y coreano; fuentes de Windows por idioma; decimales con coma; leyenda del RESUMEN y controles con Localize.
- 1.0.3: chino tradicional (ZH_TW) aparte; los nombres de zona del mapa se reconocen por su pieza ("Wide Map/<pieza>").
- 1.0.4: el número del rombo del mapa usa la fuente por defecto (ChangeFontByLanguage.defaultFont); diagnóstico de rombos.
- 1.0.5: "COMBO" traducido. 1.0.5b: tecla F7 de vista previa de la interfaz (solo pruebas).
- 1.0.6b: barras de EXP con extremos redondos; cápsula de 512x256 con mipmaps; rombo de la barra de EXP más grande.
- 1.1.0: sin la tecla F7.
