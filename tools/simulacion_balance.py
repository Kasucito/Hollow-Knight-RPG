#!/usr/bin/env python3
"""
Simulacion de balance de HollowKnightRPG 0.0.57: desde el inicio hasta Radiance y Absolute Radiance.

FORMULAS DEL MOD: portadas literalmente de ProgressionData.cs, ZoneLevels.cs y RpgMod.cs
  - EXP por nivel 150 + 50*(nivel-1); tope 10/20/30/40/50 segun ascension (200/400/600/800 Geo)
  - EXP por enemigo min(150, 3+2.5*sqrt(vidaOriginal)) * (1+0.06*(nivelZona-1)) * penalizacion(-15%/nivel sobre el max de zona, min 10%) * mundo * Suerte
  - nivel enemigo = valor fijo de cada zona GENERAL (tabla FIXED; Ciudad 17 entera, Cruces 4 tambien infectados); el tramo solo define la penalizacion de EXP
  - vida efectiva enemigo x(1.2+nivel*0.02), jefe x(2+nivel*0.025) (se aplica dividiendo el dano); tope 15% de vida por golpe a jefes
  - +1 punto por subir de nivel; jefe principal nuevo +2, jefe menor +1, elite +1, emboscada +1 (fuera de Coliseo/Godhome/sueños)
  - Tope 100 por estadistica. Fuerza +1%/pt (max 100%) | Alma +1,5% hechizos/pt (max 150%) y -0,5% coste/pt (max 50%)
  - Vitalidad: regenera 1 mascara cada 90 s (1 pt) a 35 s (50 pt); concentracion +1%/pt (max x2 con 100). Sin mascaras extra
  - Agilidad 0,4%/pt mas rapido (duracion y enfriamiento del golpe, max 40%)
  - Mundo (1 + (nivel-1)//10): enemigos pegan x(1+0.02*(W-1)), tu dano x(1-0.01*(W-1))
DATOS DEL JUEGO: estimaciones (vida de jefes segun la wiki aprox., muertes por zona, mejoras).
"""
import math, random, statistics, json, sys

# ------------------------------------------------------------------ constantes del juego (vanilla)
ATTACK_COOLDOWN = 0.41    # ATTACK_COOLDOWN_TIME
ATTACK_DURATION = 0.35    # ATTACK_DURATION
QS_COOLDOWN = 0.25        # con Golpe Rapido
QS_DURATION = 0.28
UPTIME = 0.40             # fraccion del combate en la que realmente golpeas al jefe
SOUL_PER_HIT = 11
SPELL_COST = 33
SPELL_SHARE = 0.5         # mitad del alma a hechizos, mitad a curarse

# ------------------------------------------------------------------ port de ProgressionData
class Prog:
    def __init__(self):
        self.level, self.exp, self.points, self.rank = 1, 0, 0, 0
        self.asc_points = 0   # 0.0.46: solo los jefes principales dan puntos de ascenso
        self.s = dict(F=0, Ag=0, V=0, Al=0)   # 0.0.57: sin Suerte
        self.asc_spent = 0
    @property
    def cap(self): return min(50, (self.rank + 1) * 10)
    @property
    def asc_cost(self): return (self.rank + 1) * 200 if self.rank < 4 else 0
    @property
    def next(self): return 150 + (self.level - 1) * 50   # 0.0.56
    @property
    def world(self): return min(5, 1 + (self.level - 1) // 10)
    power = property(lambda s: min(1.0, s.s['F'] * 0.004))   # 0.0.46: por punto la mitad; el resto lo dan los hitos
    speed = property(lambda s: min(0.4, s.s['Ag'] * 0.002) + (0.05 if (PERKS_ON and s.s['Ag'] >= 50) else 0))
    masks = property(lambda s: 0)   # 0.0.23: Vitalidad ya no da mascaras
    regen = property(lambda s: (90 - 55 * (min(50, s.s['V']) - 1) / 49) * (0.9 if (PERKS_ON and s.s['V'] >= 30) else 1.0) if s.s['V'] > 0 else None)
    focus = property(lambda s: min(1.0, s.s['V'] * 0.004))
    spell = property(lambda s: min(1.5, s.s['Al'] * 0.006) + (0.10 if (PERKS_ON and s.s['Al'] >= 30) else 0))
    soulred = property(lambda s: min(0.5, s.s['Al'] * 0.002))
    # 0.0.57: EXP +25% con Sabiduria (arbol de ascension, 3 puntos) y critico en Fuerza (+0,2%/pt)
    # 0.0.66: arbol de 5 niveles por habilidad (1 punto cada uno) que se desbloquean cada 10 niveles.
    # Se gastan primero COMBAT_SKILL_POINTS en combate y luego Sabiduria (3 niveles de 2 puntos, niveles 15/30/45).
    combat_pts = property(lambda s: min(s.asc_spent, COMBAT_SKILL_POINTS, 7 * (s.level // 10)))
    wisdom = property(lambda s: min(max(0, s.asc_spent - COMBAT_SKILL_POINTS) // 2, sum(1 for t in (15, 30, 45) if s.level >= t)))
    luck = property(lambda s: 0.10 * s.wisdom)
    crit = property(lambda s: min(0.15, s.s['F'] * CRIT_PER_POINT) + (0.05 if (PERKS_ON and s.s['F'] >= 50) else 0))
    enemy_dmg = property(lambda s: 1.0)   # 0.0.32: el mod ya no toca el dano de los enemigos
    my_dmg = property(lambda s: 1 - (s.world - 1) * 0.01)
    world_exp = property(lambda s: (s.world - 1) * 0.03)
    def lvlup(self):
        while self.level < self.cap and self.exp >= self.next:
            self.exp -= self.next; self.level += 1; self.points += 1
    def add_exp(self, a):
        if a > 0 and self.level < 50: self.exp += a; self.lvlup()
    def ascend(self):
        if self.rank < 4 and self.level >= self.cap:   # 0.0.57: ascender ya no gasta puntos de ascenso
            self.rank += 1; self.lvlup(); return True
        return False
    def spend(self, k):
        if self.points > 0 and self.s[k] < 50: self.s[k] += 1; self.points -= 1; return True
        return False

STRATS = {
    'Equilibrado': None,  # rota entre las 5
    'Fuerza': ['F', 'V', 'Al', 'Ag'],
    'Vitalidad': ['V', 'F', 'Al', 'Ag'],
    'Alma': ['Al', 'F', 'V', 'Ag'],
    'Sin gastar': [],
}
def allocate(p, name):
    order = STRATS[name]
    while p.points > 0:
        if order is None:
            k = min(p.s, key=lambda k: p.s[k])
            if not p.spend(k): break
        else:
            if not any(p.spend(k) for k in order): break

# ------------------------------------------------------------------ zonas (ZoneLevels.cs)
R = dict(cruces=(1, 5), verde=(6, 10), fungal=(11, 16), ciudadE=(17, 24), medio=(17, 24),
         tardio=(25, 32), final=(33, 40), maestria=(41, 50))
# 0.0.16: nivel FIJO por zona (ZoneLevels.GetFixedLevel). El tramo (R) solo se usa para la penalizacion de EXP.
FIXED = {
    'Paso del Rey / Cruces': 4, 'Sendero Verde': 7, 'Cañon Niebla / Archivos': 9, 'Paramos Fungicos / Mantis': 12,
    'Ciudad oeste (Ruins1)': 17, 'Riscos Aulladores': 25, 'Cumbre de Cristal': 16, 'Canales Reales': 20,
    'Ciudad este (Ruins2)': 17, 'Tierras de Reposo': 18, 'Nido Profundo': 28, 'Limites del Reino': 33,
    'Jardines de la Reina': 32, 'Cuenca Antigua': 30, 'Colmena': 35, 'Palacio Blanco': 38, 'Jefes de sueño': 38,
    'Cruces infectados': 35, 'Archivos (Uumuu)': 35, 'Guerreros de sueño (nivel 20)': 20, 'Torre del Amor': 35, 'Templo del Huevo Negro': 40, 'Coliseo de los Necios': 50, 'Godhome': 50,
}
CURRENT_SEGMENT = {'name': None}
def elvl(p, z):
    name = CURRENT_SEGMENT['name']
    if name in FIXED:
        return FIXED[name]
    lo, hi = R[z]
    return max(lo, min(hi, p.level))
# 0.0.32: vida = original x (1 + base + nivel*por_nivel). Jefes +100% fijo +2,5%/nivel; enemigos +20% fijo +2%/nivel
EB, EHP, BB, BHP = 0.15, 0.015, 0.75, 0.01875   # 0.0.51: aumento de vida -25%
def scaled(hp, lvl, boss): return max(hp, round(hp * (1 + (BB + lvl * BHP if boss else EB + lvl * EHP))))
def exp_of(p, hp_original, lvl, zone):
    """EXP fija por especie segun su vida ORIGINAL, x nivel de zona, con penalizacion por sobrenivel."""
    base = min(150.0, 3 + 2.5 * math.sqrt(max(1, hp_original)))
    # 0.0.56: sin penalizacion por sobrenivel
    return max(1, round(base * (1 + 0.06 * max(0, lvl - 1)) * (1 + p.world_exp) * (1 + p.luck)))

# ------------------------------------------------------------------ recorrido tipico (estimado)
# (zona del juego, rango, muertes, vida media vanilla, aguja, hechizo, mult. amuletos, golpe rapido,
#  mascaras, [(jefe, vida vanilla, mascaras por golpe)])
ROUTE = [
    ('Paso del Rey / Cruces', 'cruces', 80, 12, 5, 0, 1.0, False, 5, [('Falso Caballero', 355, 1), ('Madre Gruz', 90, 1), ('Mawlek Melancolico', 300, 1)]),
    ('Sendero Verde', 'verde', 90, 18, 5, 15, 1.0, False, 5, [('Hornet Protectora', 225, 1), ('Cargador de Musgo', 225, 1)]),
    ('Cañon Niebla / Archivos', 'verde', 40, 20, 9, 15, 1.0, False, 6, []),
    ('Paramos Fungicos / Mantis', 'fungal', 100, 28, 9, 15, 1.0, False, 6, [('Señores Mantis', 530, 1)]),
    ('Ciudad oeste (Ruins1)', 'fungal', 60, 38, 9, 15, 1.0, False, 6, [('Maestro de Almas', 800, 1)]),
    ('Riscos Aulladores', 'tardio', 25, 30, 9, 15, 1.0, False, 6, [('Gorb', 650, 1)]),
    ('Cumbre de Cristal', 'fungal', 80, 45, 13, 30, 1.0, False, 7, [('Guardian de Cristal', 280, 1)]),
    ('Canales Reales', 'medio', 70, 25, 13, 30, 1.0, False, 7, [('Defensor del Estiercol', 800, 1), ('Flukemarm', 500, 1)]),
    ('Ciudad este (Ruins2)', 'ciudadE', 100, 45, 13, 30, 1.5, False, 7, [('Caballeros Vigia', 2100, 1)]),
    ('Tierras de Reposo', 'medio', 30, 30, 13, 30, 1.5, False, 7, []),
    # 0.1.19: guerreros de los sueños de zonas bajas (Sin Ojos, Anciano Hu, Xero) a nivel 20 (Aguijón Onírico).
    ('Guerreros de sueño (nivel 20)', 'medio', 0, 0, 13, 30, 1.5, False, 7, [('Xero', 416, 1), ('Sin Ojos', 416, 1), ('Anciano Hu', 550, 1)]),
    ('Nido Profundo', 'tardio', 130, 55, 17, 30, 1.5, True, 8, [('Nosk', 680, 2), ('Galien', 650, 1)]),
    ('Cuenca Antigua', 'tardio', 60, 55, 17, 30, 1.5, True, 9, [('Vasija Rota', 525, 1), ('Pariente Perdido', 1200, 1)]),
    # 0.1.2: Uumuu se pelea tras la Capa Sombria (Abismo, nivel 30): su sala va a nivel 35.
    ('Archivos (Uumuu)', 'final', 0, 0, 17, 30, 1.5, True, 9, [('Uumuu', 350, 1)]),
    ('Limites del Reino', 'tardio', 90, 50, 17, 30, 1.5, True, 8, [('Hornet Centinela', 800, 2), ('Hermanos Oro y Mato', 2100, 1), ('Markoth', 650, 1)]),
    ('Jardines de la Reina', 'tardio', 80, 60, 17, 30, 1.5, True, 8, [('Señor Traidor', 800, 2), ('Acechador Palido', 600, 2), ('Marmu', 416, 1)]),
    # 0.1.27: la Torre del Amor (Coleccionista) se abre con la Llave del Amor de los Jardines (32): nivel 35.
    ('Torre del Amor', 'final', 10, 40, 17, 30, 1.5, True, 9, [('Coleccionista', 900, 2)]),
    ('Colmena', 'final', 40, 40, 17, 30, 1.5, True, 9, [('Caballero de la Colmena', 850, 2)]),
    ('Palacio Blanco', 'final', 50, 70, 21, 30, 1.5, True, 9, []),
    ('Jefes de sueño', 'final', 0, 0, 21, 30, 1.5, True, 9, [('Defensor Blanco', 1600, 2), ('Campeon Caido', 1260, 2), ('Tirano de Almas', 1300, 2)]),
    ('Cruces infectados', 'final', 50, 25, 21, 30, 1.5, True, 9, []),
    ('Templo del Huevo Negro', 'final', 0, 0, 21, 30, 1.5, True, 9, [('Caballero Hueco', 1600, 2), ('Radiance', 1700, 2)]),
]
# Postgame antes de Godhome: Coliseo (rango 41-50) + Grimm
POST = [('Coliseo de los Necios', 'maestria', 110, 70, 21, 30, 1.5, True, 9, [('Dios de los Necios', 500, 2), ('Grimm Maestro', 1000, 2), ('Rey de Pesadilla Grimm', 1250, 2)])]
ABS_RADIANCE = ('Absolute Radiance (Godhome)', 'maestria', 2200, 2)  # 0.1.55: 1900 + 300 (registro)

# 0.0.25: jefes principales 2 puntos, jefes menores 1, elites 1, emboscadas 1
MINOR = {'Madre Gruz', 'Mawlek Melancolico', 'Cargador de Musgo', 'Guardian de Cristal', 'Acechador Palido'}
MAIN_BOSS_POINTS = 1   # 0.0.45: todos los jefes dan 1 punto
EXTRA = {  # (elites, emboscadas) estimados por tramo del recorrido
    'Paso del Rey / Cruces': (1, 1), 'Sendero Verde': (2, 2), 'Cañon Niebla / Archivos': (0, 1),
    'Paramos Fungicos / Mantis': (0, 2), 'Ciudad oeste (Ruins1)': (2, 2), 'Riscos Aulladores': (1, 0),
    'Cumbre de Cristal': (0, 1), 'Canales Reales': (0, 1), 'Ciudad este (Ruins2)': (0, 2),
    'Tierras de Reposo': (0, 0), 'Nido Profundo': (3, 3), 'Limites del Reino': (3, 2),
    'Jardines de la Reina': (3, 2), 'Cuenca Antigua': (0, 1), 'Colmena': (0, 1),
}
EXTRA_ON = True
# 0.1.3: Soñadores (Lurien tras los Caballeros Vigia, Herrah en el Nido Profundo, Monomon tras Uumuu)
DREAMERS = {'Ciudad este (Ruins2)': 1, 'Nido Profundo': 1, 'Archivos (Uumuu)': 1}
# ------------------------------------------------------------------ combate
def hit_rate(p, quick):
    cd, dur = (QS_COOLDOWN, QS_DURATION) if quick else (ATTACK_COOLDOWN, ATTACK_DURATION)
    f = 1 / (1 + (p.speed if p else 0))
    return 1 / max(cd * f, dur * f)   # 0.0.7: Agilidad reduce duracion y enfriamiento

PERKS_ON = True   # 0.0.46: hitos 10/25/50 y talentos de ascension (aproximados como multiplicadores medios)
CRIT_PER_POINT = 0.001
COMBAT_SKILL_POINTS = 19   # nodos de combate del arbol (Furia, Cazador, Ojo certero, Sed, Hechicero, Serena, Vigor)
SKILL_VALUE = 0.005        # eficacia media por punto de ascenso gastado en combate

def perk_nail(p):
    if not (p and PERKS_ON): return 1.0
    f = 1.0
    # 0.0.76: 5 hitos por estadistica (10/20/30/40/50)
    if p.s['F'] >= 10: f *= 1.05      # filo +5%
    if p.s['F'] >= 20: f *= 1.05      # tercer golpe +20% (media realista)
    if p.s['F'] >= 40: f *= 1.06      # rematar +20% en el ultimo 30% de vida
    if p.s['Ag'] >= 40: f *= 1.05     # contraataque +35%
    elif p.s['Ag'] >= 30: f *= 1.04   # ventana de contraataque 1 s
    elif p.s['Ag'] >= 20: f *= 1.03   # contraataque tras dash +20%
    return f

def dps(p, nail, spell, charm, quick):
    rate = hit_rate(p, quick) * UPTIME
    pw, sb, sr, md = (p.power, p.spell, p.soulred, p.my_dmg) if p else (0, 0, 0, 1)
    cr = p.crit if p else 0
    cm = 1.0 if (p and PERKS_ON and p.s['F'] >= 30) else 0.75   # 0.0.76: golpe brutal x2
    talents = (1 + SKILL_VALUE * p.combat_pts) if (p and PERKS_ON) else 1.0
    nail_dps = rate * nail * charm * (1 + pw) * md * (1 + cr * cm) * perk_nail(p)
    soul = SOUL_PER_HIT + (3 if (p and PERKS_ON and p.s['Al'] >= 20) else 0) + (2 if (p and PERKS_ON and p.s['Al'] >= 50) else 0)   # 50: alma al matar con hechizo (media)
    cost = SPELL_COST * (1 - sr) - (3 if (p and PERKS_ON and p.s['Al'] >= 10) else 0)
    casts = rate * soul * SPELL_SHARE / cost if spell else 0
    spell_crit = (1 + cr * cm) if (p and PERKS_ON and p.s['Al'] >= 40) else 1.0
    return (nail_dps + casts * spell * (1 + sb) * md * spell_crit) * talents

# 0.1.5: combo. Cada 10 golpes seguidos sin recibir daño suben un tramo (max 5): +COMBO_DMG de daño a jefes por
# tramo y +COMBO_EXP de EXP a enemigos normales por tramo. Racha media en jefes = golpes / (golpes recibidos + 1),
# con golpes recibidos = la mitad de los que aguantas.
COMBO_ON = True
COMBO_DMG = 0.11   # 0.1.85: +10% de daño y +1% de critico (x2) por tramo = +11% (antes +2% y +1% = +3%)
COMBO_EXP = 0.10   # 0.1.85: +10% de EXP por tramo (antes +4%)
COMBO_EXP_AVG_TIER = 1.0   # limpiando salas la racha media ronda los 10-20 golpes
def combo_mean(streak, step):
    n = max(1, int(streak))
    return sum(step * min(5, k // 10) for k in range(1, n + 1)) / n
def boss_fight(p, hp, zone, mpg, nail, spell, charm, quick, masks):
    lvl = elvl(p, zone)
    hp_m = scaled(hp, lvl, True)
    t_v = hp / dps(None, nail, spell, charm, quick)
    t_m = hp_m / dps(p, nail, spell, charm, quick)
    if p and COMBO_ON:
        # dos pasadas: la racha depende de la duracion y la duracion del bono
        for _ in range(2):
            hits = t_m * hit_rate(p, quick) * UPTIME
            surv = (masks + p.masks) / (mpg * p.enemy_dmg)
            bonus = combo_mean(hits / (0.5 * surv + 1), COMBO_DMG)
            t_m = hp_m / (dps(p, nail, spell, charm, quick) * (1 + bonus))
    # golpes que aguantas sin curarte: vanilla vs mod (dano mayor por mundo, mas mascaras, regeneracion)
    # curaciones con concentracion: la mitad del alma va a curarse; concentracion rapida = mas curaciones logradas
    rate_v = hit_rate(None, quick) * UPTIME; rate_m = hit_rate(p, quick) * UPTIME
    heals_v = t_v * rate_v * SOUL_PER_HIT * 0.5 / SPELL_COST
    heals_m = t_m * rate_m * SOUL_PER_HIT * 0.5 / (SPELL_COST * (1 - p.soulred)) * (1 + 0.6 * p.focus)
    if PERKS_ON and p.s['V'] >= 10: heals_m *= 1 + 8 / 33   # curarse devuelve 8 de alma
    hits_v = (masks + heals_v) / mpg
    regen_masks = (t_m / p.regen) if p.regen else 0
    hits_m = (masks + p.masks + regen_masks + heals_m) / (mpg * p.enemy_dmg)
    if PERKS_ON and p.s['V'] >= 20: hits_m *= 1.05   # +0,25 s de invulnerabilidad
    if PERKS_ON and p.s['V'] >= 40: hits_m += t_m / 90.0 / (mpg * p.enemy_dmg)   # segundo aliento: 1 mascara cada 90 s como mucho
    # dificultad relativa: cuanto mas dura el combate y menos golpes aguantas, mas dificil (1.0 = vanilla)
    return dict(lvl=lvl, hpv=hp, hpm=hp_m, tv=t_v, tm=t_m, time_ratio=t_m / t_v,
                surv_ratio=hits_m / hits_v, diff=(t_m / t_v) / (hits_m / hits_v),
                regen_masks=regen_masks)

# ------------------------------------------------------------------ simulacion completa
def run(strat, kill_mult=1.0, geo_ok=True):
    p = Prog(); rows = []; zones = []; boss_pts = 0
    def tick():
        allocate(p, strat)
        while geo_ok and p.ascend(): pass   # el Geo de ascension (2000 total) nunca es un limite real
    def segment(seg):
        nonlocal boss_pts
        name, zone, kills, hp, nail, spell, charm, quick, masks, bosses = seg
        CURRENT_SEGMENT['name'] = name
        arrive = p.level
        for _ in range(int(round(kills * kill_mult))):
            lvl = elvl(p, zone); p.add_exp(round(exp_of(p, hp, lvl, zone) * (1 + (COMBO_EXP * COMBO_EXP_AVG_TIER if COMBO_ON else 0)))); tick()
        for bname, bhp, mpg in bosses:
            tick()
            r = boss_fight(p, bhp, zone, mpg, nail, spell, charm, quick, masks)
            r.update(boss=bname, zone=name, plvl=p.level, stats=dict(p.s))
            rows.append(r)
            p.add_exp(r['lvl'] * 10)   # 0.0.42: los jefes dan EXP fija = nivel de zona x 10
            pts = (1 if bname in MINOR else MAIN_BOSS_POINTS) if EXTRA_ON else 1
            if bname not in MINOR: p.asc_spent += 1   # se gasta enseguida en el arbol
            p.points += pts; boss_pts += pts; tick()
        if EXTRA_ON and name in DREAMERS:
            # 0.1.3: cada Soñador da 1 punto de estadistica y 1 de ascenso (como un jefe principal).
            d = DREAMERS[name]
            p.points += d; boss_pts += d; p.asc_spent += d; tick()
        if EXTRA_ON and name in EXTRA:
            e, a = EXTRA[name]
            p.points += e + a; boss_pts += e + a; tick()
        lo, hi = R[zone]
        zones.append(dict(zone=name, range=f'{lo}-{hi}', arrive=arrive, leave=p.level))
    for seg in ROUTE: segment(seg)
    story_level = p.level; story_stats = dict(p.s)
    for seg in POST: segment(seg)
    tick()
    CURRENT_SEGMENT['name'] = 'Godhome'
    name, zone, hp, mpg = ABS_RADIANCE
    r = boss_fight(p, hp, zone, mpg, 21, 30, 1.5, True, 9)
    r.update(boss=name, zone='Godhome', plvl=p.level, stats=dict(p.s))
    rows.append(r)
    return dict(p=p, rows=rows, zones=zones, story_level=story_level, story_stats=story_stats,
                boss_pts=boss_pts)

if __name__ == '__main__':
    res = {}
    for km in (0.5, 1.0, 1.5, 2.5):
        for s in STRATS:
            res[(s, km)] = run(s, km)
    # 1) curva de nivel por zona (Equilibrado)
    for km in (0.5, 1.0, 2.5):
        print(f'\n== Curva de nivel, muertes x{km} (Equilibrado) ==')
        for z in res[('Equilibrado', km)]['zones']:
            print(f"  {z['zone']:28s} rango {z['range']:6s} llegas {z['arrive']:2d} sales {z['leave']:2d}")
        r = res[('Equilibrado', km)]
        print('  nivel al final de la historia:', r['story_level'], '| final:', r['p'].level)
    # 2) jefes clave
    keys = ['Falso Caballero', 'Hornet Protectora', 'Señores Mantis', 'Maestro de Almas', 'Caballeros Vigia',
            'Gorb', 'Sin Ojos', 'Anciano Hu', 'Xero', 'Uumuu', 'Nosk', 'Hornet Centinela', 'Señor Traidor', 'Caballero Hueco', 'Radiance',
            'Rey de Pesadilla Grimm', 'Absolute Radiance (Godhome)']
    for km in (1.0,):
        for s in STRATS:
            print(f'\n== Jefes, {s}, muertes x{km} ==')
            for r in res[(s, km)]['rows']:
                if r['boss'] in keys:
                    print(f"  {r['boss']:28s} Nv{r['plvl']:2d} enemigo Nv{r['lvl']:2d} vida {r['hpv']:4d}->{r['hpm']:4d} "
                          f"tiempo x{r['time_ratio']:.2f} aguante x{r['surv_ratio']:.2f} DIFICULTAD x{r['diff']:.2f} stats {r['stats']}")
    # 3) resumen de Absolute Radiance en todos los escenarios
    print('\n== Absolute Radiance: dificultad relativa (1.00 = vanilla) ==')
    for (s, km), r in res.items():
        a = r['rows'][-1]
        print(f'  {s:12s} x{km:<4} Nv{a["plvl"]:2d} vida {a["hpm"]} tiempo x{a["time_ratio"]:.2f} aguante x{a["surv_ratio"]:.2f} -> x{a["diff"]:.2f}')
    json.dump({f'{s}|{km}': dict(zones=r['zones'], rows=r['rows'], story_level=r['story_level'],
                                 final_level=r['p'].level, stats=r['p'].s)
               for (s, km), r in res.items()}, open('/home/claude/sim/results.json', 'w'), ensure_ascii=False, indent=1)
