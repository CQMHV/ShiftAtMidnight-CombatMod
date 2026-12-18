# CombatMod for Shift At Midnight

[Simplified Chinese](https://github.com/CQMHV/ShiftAtMidnight-CombatMod/blob/main/README.zh-CN.md) · [Changelog](https://github.com/CQMHV/ShiftAtMidnight-CombatMod/blob/main/CHANGELOG.md)

Fight alongside your pet, rescue bleeding teammates and prepare for a second fight when an impostor dies.

**Install the same version on every player's PC.** The host sets the rules. CombatMod works independently of Overtime, VRMAvatarMod and ShopRefresh.

## Install on Windows x64

- **Mod manager** — Install CombatMod by HopeWriteDream in your Shift At Midnight profile with its dependencies.
- **Manual** — Close the game. Install [BepInEx IL2CPP 6.0.788](https://thunderstore.io/c/shift-at-midnight/p/BepInEx/BepInExPack_IL2CPP/), [ShiftAtMidnightLocalizationAPI 1.0.0](https://thunderstore.io/c/shift-at-midnight/p/Ice_Box_Studio_SAM/ShiftAtMidnightLocalizationAPI/) and [ModSettingsMenu 1.1.0](https://thunderstore.io/c/shift-at-midnight/p/Ice_Box_Studio_SAM/ModSettingsMenu/). Download the Windows ZIP from [Releases](https://github.com/CQMHV/ShiftAtMidnight-CombatMod/releases/latest) or use the Thunderstore ZIP. Merge its `BepInEx` folder into the folder containing `ShiftAtMidnight.exe`.

Keep `CombatMod.dll` and `CombatMod.Localization.json` together in `BepInEx/plugins/CombatMod/`. Check `BepInEx/LogOutput.log` for `CombatMod 1.1.0 ready` after launching.

## During a shift

- **Friendly fire** from pistols, revolvers, SMGs and melee strikes defaults to half the weapon's base damage in place of the game's fixed 30 damage. Shotguns, thrown objects, fire and explosions keep their own player damage values. Solo damage reduction still applies.
- **Traps and hazards** affect pets when triggered by others. Pets do not set off traps. Active stun fields slow pets to 10% speed. Pets also take damage from remote explosives, thrown objects and lingering fire.
- **Downed players** lose 1 HP per second by default and can still take damage. Rescue pauses bleeding. If the second health bar runs out, the player stays out until the next shift. Solo deaths and team wipes still end the run.
- **Pets** seek threats within 12 metres of themselves or their identified owner. They can take friendly fire and blast damage. Each meal restores 5% of maximum HP. Healing yourself also heals your pet. Give pets distinct names to help identify their owners.
- **Rescue a pet** by moving within 2.5 metres with a clear path and holding your interact key for three seconds. Aim away from other interactable objects. Your pet's health appears above your own. Other pets appear on the left within 8 metres. A pet that bleeds out drops one torso and returns next shift.
- **Slain impostors** can become Mutants. They prioritize visible players and remember pets that attack them until those pets go down. They leave customers alone.

## Host settings

Open **Mod Settings → CombatMod**. Each setting has a reset button. Labels follow the game language.

| Setting | Default | Set to 0 |
| --- | --- | --- |
| Downed health (% of maximum HP) | 100 | Use the game's downing rules |
| HP lost per second | 1 | Stop bleeding |
| Pet combat | 1 | Disable pet combat |
| Pet attack damage | 50 | Stop pet attacks |
| Mutant chance (%) | 66 | Disable transformations |
| Friendly fire balance | 2 (percentage) | Original fixed 30. Use 1 for custom fixed damage. |
| Fixed damage | 30 | No damage in mode 1 |
| Damage (%) | 50 | No damage in mode 2 |

The host controls friendly fire. Mutants patrol when idle. Their running animation plays at 40% speed, with normal attack timing. Pets ignore retreating enemies and Forest Rakes that have yet to enter the play area.

## Verification

Local playtesting used game version 1.0.3. Guest hit confirmation passed simulated tests. Live confirmation of the latest guest hit fix and support for other game builds remain unverified.

[Build instructions](https://github.com/CQMHV/ShiftAtMidnight-CombatMod/blob/main/BUILD.md) · [AGPL-3.0-only](https://github.com/CQMHV/ShiftAtMidnight-CombatMod/blob/main/LICENSE)
