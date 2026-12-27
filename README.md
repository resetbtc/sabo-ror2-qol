# SABO QoL for Risk of Rain 2

Quality of life fixes for Risk of Rain 2, by [sabo.gg](https://sabo.gg). Free, open source (MIT), client side:
it changes how the game feels, not how it plays. No items, no damage, no balance changes.

[Español abajo](#español)

## What it fixes

| The pain | The fix |
|---|---|
| The camera is too close and the low FOV makes you dizzy | A real FOV slider, 60 to 170 degrees horizontal (we play at 120) |
| Sprinting zooms the camera out and back in all the time | Fixed FOV while sprinting (scopes like Railgunner's still zoom) |
| You hold or toggle sprint the whole run | Always sprint while moving forward, with the game's own rules: skills that cancel sprint still cancel it, nothing gets cut early. Hold your sprint key to walk |
| Mouse sensitivity changes while sprinting and nobody tells you | The hidden game option that does it, in the menu, one click to turn off |
| You can't find chests, barrels, shrines and drones on busy maps | An outline on everything you can use, gone once you use it (yellow, white or cyan) |
| You can't hear where enemies come from | Headphone audio: the game ships mixed for speakers, so on headphones an enemy sounds fully to one side before it gets there. With this, the sound turns with it |
| Restarting means going back to the menu | Hold Ctrl+R for 5 seconds: new run, same character and rules |
| Your allies (Beetle Guards, turrets, drones) eat your bullets | Your bullets pass through your own team, like they already pass through you |

Almost everything is in **Settings > SABO.GG**, with a **Recommended settings** button that sets that tab up in one click.
The restart key and the bullets through allies are on from the start, and you change them in the [settings file](#settings-file).

## Install

### One line (Windows)
Close the game, open PowerShell and paste:

```powershell
irm https://raw.githubusercontent.com/resetbtc/sabo-ror2-qol/main/install.ps1 | iex
```

It finds your Risk of Rain 2 folder in Steam, downloads BepInExPack and RoR2BepInExPack from Thunderstore and this
mod from the latest GitHub release, and puts them in place. Start the game normally.

### By hand
1. Install [BepInExPack](https://thunderstore.io/c/riskofrain2/p/bbepis/BepInExPack/) and
   [RoR2BepInExPack](https://thunderstore.io/c/riskofrain2/p/RiskofThunder/RoR2BepInExPack/) as their pages say.
2. Copy `SaboQoL.dll` from the latest release into `Risk of Rain 2\BepInEx\plugins\SaboQoL\`.

## Uninstall
Delete `BepInEx\plugins\SaboQoL`. To remove all mods, also delete `BepInEx\`, `winhttp.dll`,
`doorstop_config.ini` and `.doorstop_version` from the game folder (Steam's Verify files does not remove them).

## Settings file
`BepInEx\config\gg.sabo.ror2.cfg`, written the first time the game starts, read again while you play.
`fov`, `fov_fijo`, `correr_siempre`, `resaltar`, `color`, `audio_cascos`, `atravesar_aliados`,
`reiniciar_tecla`, `reiniciar_segundos`.

## Build
No SDK needed: the C# compiler that ships with Windows (.NET Framework 4) against the game DLLs and BepInEx.
See `BUILD.md`.

---

## Español

Mejoras de calidad de vida para Risk of Rain 2, de [sabo.gg](https://sabo.gg). Gratis y de código abierto (MIT). Solo
cambia cómo se siente el juego: ni objetos, ni daño, ni equilibrio.

- Campo de visión de verdad, de 60 a 170 grados (nosotros jugamos a 120).
- El FOV no cambia al correr.
- Correr siempre al ir hacia delante, con las reglas del propio juego. Mantener la tecla de correr = caminar.
- La opción escondida que baja la sensibilidad al correr, en el menú, para quitarla en un clic.
- Contorno en todo lo que se puede usar (cofres, barriles, santuarios, drones), que se quita al usarlo.
- Sonido en modo cascos: el juego viene preparado para altavoces y un enemigo suena del todo a un lado antes de llegar
  ahí. Con esto el sonido gira a la vez que él.
- Ctrl+R mantenidas 5 segundos: run nueva sin pasar por el menú.
- Tus balas atraviesan a tus aliados (escarabajos guardianes, torretas, drones).

Casi todo está en **Ajustes > SABO.GG**, con un botón de **Ajustes recomendados**. La tecla de reiniciar y las balas a
través de los aliados vienen puestas, y se cambian en `BepInEx\config\gg.sabo.ror2.cfg`.

Instalar: cierra el juego y pega en PowerShell:

```powershell
irm https://raw.githubusercontent.com/resetbtc/sabo-ror2-qol/main/install.ps1 | iex
```

Quitarlo: borra `BepInEx\plugins\SaboQoL`. Para quitar todos los mods, borra también `BepInEx\`, `winhttp.dll`,
`doorstop_config.ini` y `.doorstop_version` de la carpeta del juego (Verificar archivos de Steam no los quita).
