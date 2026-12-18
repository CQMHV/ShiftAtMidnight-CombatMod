# Shift At Midnight 战斗模组 CombatMod

[English](README.md) · [更新日志](CHANGELOG.md)

宠物会主动参战。玩家和宠物倒地后可以被救起，伪人死亡后可能变成怪物。

**房主和所有队友都要安装相同版本。** 战斗规则由房主设置。无需安装 Overtime、VRMAvatarMod 或 ShopRefresh。

## Windows 64 位安装

- **模组管理器**　在 Shift At Midnight 配置档中安装 HopeWriteDream 发布的 CombatMod 和依赖。
- **手动安装**　退出游戏，装好 [BepInEx IL2CPP 6.0.788](https://thunderstore.io/c/shift-at-midnight/p/BepInEx/BepInExPack_IL2CPP/)、[ShiftAtMidnightLocalizationAPI 1.0.0](https://thunderstore.io/c/shift-at-midnight/p/Ice_Box_Studio_SAM/ShiftAtMidnightLocalizationAPI/) 和 [ModSettingsMenu 1.1.0](https://thunderstore.io/c/shift-at-midnight/p/Ice_Box_Studio_SAM/ModSettingsMenu/)。从 [GitHub Releases](https://github.com/CQMHV/ShiftAtMidnight-CombatMod/releases/latest) 下载 Windows 压缩包，或使用 Thunderstore 下载的 ZIP。把包内的 `BepInEx` 文件夹合并到 `ShiftAtMidnight.exe` 所在目录。

确保 `BepInEx/plugins/CombatMod/` 里有 `CombatMod.dll` 和 `CombatMod.Localization.json`。启动后在 `BepInEx/LogOutput.log` 搜索 `CombatMod 1.1.0 ready` 即可确认加载。

## 玩法

- **倒地**　玩家倒地后默认每秒失去 1 点生命值，仍会受伤。救援期间暂停流血。倒地血量耗尽后只能等下一班次复活。单人死亡或全队倒地仍会失败。
- **友伤**　手枪、左轮、冲锋枪和手持近战的原版固定 30 点友伤默认改为武器基础伤害的 50%。霰弹枪、投掷物、火焰和爆炸沿用各自的原版玩家伤害，单人减伤照常叠加。
- **陷阱和环境伤害**　宠物不会触发陷阱，但会受到爆炸波及。已激活的电场会让宠物移速降至正常的 10%。遥控炸药、投掷物和持续燃烧也会对宠物造成伤害。
- **宠物参战**　宠物会寻找自己或已识别主人周围 12 米内的威胁，也会受到友伤和爆炸伤害。每次吃肉恢复最大生命值的 5%，主人自我治疗时宠物也会回血。建议队友给宠物取不同的名字，便于识别归属。
- **救援宠物**　靠近倒地宠物至 2.5 米内，确保中间没有遮挡，避开其他可交互物品，按住交互键 3 秒。自己的宠物血条在玩家血条上方，其他宠物进入 8 米范围时显示在左侧。死亡的宠物掉落一块躯干肉，下一班次恢复。
- **变异体**　伪人被击杀后可能变成变异体。变异体优先追逐发现的玩家，记住攻击过它的宠物直到宠物倒地，不攻击顾客。

## 房主设置

打开模组设置中的 **CombatMod**。每项均可单独恢复默认值，界面跟随游戏语言。

| 设置 | 默认值 | 设为 0 的效果 |
| --- | --- | --- |
| 倒地血量占最大生命值的百分比 | 100 | 使用原版倒地规则 |
| 每秒流失生命值 | 1 | 停止自然流血 |
| 宠物战斗 | 1 | 关闭宠物战斗 |
| 宠物攻击伤害 | 50 | 停止宠物攻击 |
| 变异体生成概率（%） | 66 | 关闭转化 |
| 友伤平衡性调整 | 2（比例伤害） | 原版固定 30 点。设为 1 使用自定义固定伤害 |
| 固定友伤 | 30 | 模式 1 下不造成友伤 |
| 友伤比例（%） | 50 | 模式 2 下不造成友伤 |

友伤设置由房主决定。变异体没有目标时会游荡，跑步动画以原速的 40% 播放，攻击节奏不变。宠物忽略已撤退的怪物和还没走出森林的森林怪。

本机试玩使用游戏 1.0.3。访客命中反馈修复已通过模拟测试，最新版的该项修复仍待实际联机复测，其他游戏版本尚未验证。

[编译说明](BUILD.md) · [AGPL-3.0-only](LICENSE)
