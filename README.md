# 第四幕：塔冠 · Act IV: The Spire's Crown

[English](#english) · [构建 / Build](BUILD.md) · [问题反馈 / Issues](https://github.com/bayiwei64-dev/STS2-Act4-The-Spire-Crown/issues)

《杀戮尖塔 2》单人和多人标准模式扩展。集齐三把钥匙，击败第三幕 Boss，穿过石门登上塔冠。

**1.0.0** · 适配 `public-beta v0.115.0` · 简体中文 / English · 无需前置模组

## 进入第四幕

| 钥匙 | 取得方式 |
| --- | --- |
| 红 | 在休息处选择「回忆」。 |
| 绿 | 击败地图上带火的精英。 |
| 蓝 | 打开宝箱，用遗物换取钥匙。 |

联机时全队共享钥匙。只有拿红钥匙或蓝钥匙的玩家会消耗自己的休息机会或宝箱遗物。全员启用相同版本的模组即可，游戏语言可以不同。

第四幕依次为 **休息处 → 商店 → 门扉缔造者 → 建筑师**。建筑师会在战斗中切换房间，每一幕的房间都取材于初代对应幕的三位 Boss，共有 27 种组合。六名角色各有专属胜利结算特效。

## 再战

在主菜单选择「再战」，用当前模组存档中通关或第四幕战败的牌组，单人挑战门扉缔造者或建筑师。选择联机战绩时，使用你当时的牌组。

## English

**Act IV: The Spire's Crown** extends Standard runs in *Slay the Spire 2*, solo or co-op. Version 1.0.0 targets `public-beta v0.115.0` and requires no other mods.

Collect three keys before defeating the Act III boss:

- **Ruby:** Choose Recall at a Rest Site.
- **Emerald:** Defeat a burning Elite.
- **Sapphire:** Take the key instead of a relic from a chest.

In co-op the party shares the keys. Only the player who takes the Ruby or Sapphire Key gives up a Rest Site action or a relic. Everyone needs the same mod version. Each player can use their own game language.

Visit a Rest Site and a Merchant, then face **the Doormaker** and **the Architect**. The Architect changes rooms mid-fight. Each of the first three acts of the original game contributes one of three boss traits, for 27 possible combinations. Each of the six characters has a unique victory effect.

Choose **Rematch** on the main menu to face either enemy solo. Pick a win or an Act IV loss from your current modded profile. For co-op runs, you play your own deck.

## 源码与许可 · Source and license

- [构建说明 / Build instructions](BUILD.md)
- [钥匙 / Keys](src/KeyJourney.cs) · [联机 / Co-op](src/PartyKeys.cs) · [门扉 / Doormaker](src/GateTrial.cs) · [建筑师 / Architect](src/TowerKeeper.cs) · [再战 / Rematch](src/Picker.cs)

[MIT](LICENSE) 适用于本项目的原创代码。游戏及第三方的美术、音乐、音效等素材不包含在本仓库和授权范围内。

The [MIT license](LICENSE) covers this project's original code. Game and third-party assets, including artwork, music and sound effects, are not included in this repository or licensed under the MIT license.
