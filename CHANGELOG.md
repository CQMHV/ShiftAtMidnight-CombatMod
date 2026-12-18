# Changelog

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

## [1.2.0] - 2026-12-18

### Added

- Transformed impostors are now a distinct monster type called **Mutant**. Optional integrations such as VRMAvatarMod 1.4.0 can distinguish them from Forest Rakes on hosts and guests.

### Changed

- The host setting for transformation chance is now `MutantChance`. If you customized `TurnChance`, set your preferred value again after updating. The default is 66%.

### Fixed

- Mutants now play their running animation at 40% speed to match their movement. Attack timing and native Forest Rakes are unchanged.

## [1.1.0] - 2026-12-18

**Update everyone in the lobby to 1.1.0 before playing.** The hit and room state messages have changed. Existing host configurations retain their saved values. Check pet damage and transformation chance if you want the new defaults.

### Added

- Synchronized pet attack motion and added downed, rescue and death animations.

### Fixed

- Switched pet health labels to the game's text rendering system to prevent garbled names when changing models.

### Changed

- Increased default pet attack damage from 15 to 50 without changing attack timing.
- Set the default impostor transformation chance to 66%. Converted enemies patrol when idle.
- Pets ignore retreating threats and Forest Rakes still in the forest.
- Matched weapon range, melee timing, shotgun spread and downed hit cooldowns to the game.
- Limited the wait for Forest Rake identification and reduced combat logging.
- Hosts can choose the original fixed 30, custom fixed damage or a percentage of base damage (default 50%). Shotguns and thrown objects retain their dedicated player damage.
- Pets now take damage from remote explosions, thrown objects and fire. Active stun fields slow pets without letting them trigger traps.
- All players must use the same build for guest hits on pets and downed players. Hit messages now include the weapon's base damage.

## [1.0.0] - 2026-12-18

### Added

- Downed players and pets have a second health bar. Bleeding pauses during rescue. Those who bleed out return next shift if the team survives.
- Pets fight threats near themselves and their owners. They can take damage, recover by eating and share their owner's healing.
- Hold the interact key for three seconds to rescue a pet. Your pet's health stays above your own. Nearby pets appear on the left.
- Slain impostors can turn into slower Forest Rakes that hunt players and retaliate against attacking pets.
- Hosts can adjust combat rules in Mod Settings. The interface supports all nine game languages.

### Installation

All players need the same version. Install BepInEx IL2CPP, ModSettingsMenu and ShiftAtMidnightLocalizationAPI first. Follow the [installation guide](https://github.com/CQMHV/ShiftAtMidnight-CombatMod/blob/v1.0.0/README.md) and keep the localization file next to the DLL.

Local playtesting used game version 1.0.3. Guest hit confirmation passed simulated tests and still needs a live multiplayer retest.

[Unreleased]: https://github.com/CQMHV/ShiftAtMidnight-CombatMod/compare/v1.2.0...HEAD
[1.2.0]: https://github.com/CQMHV/ShiftAtMidnight-CombatMod/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/CQMHV/ShiftAtMidnight-CombatMod/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/CQMHV/ShiftAtMidnight-CombatMod/releases/tag/v1.0.0
