# 第四幕：塔冠 · Act IV: The Spire's Crown

[English](#english) · [构建 / Build](BUILD.md) · [问题反馈 / Issues](https://github.com/bayiwei64-dev/STS2-Act4-The-Spire-Crown/issues)

《杀戮尖塔 2》单人和多人标准、恐惧模式扩展。集齐三把钥匙，击败第三幕 Boss，穿过石门登上塔冠。

**1.0.13** · 适配 `public-beta v0.115.0` · 简体中文 / English · 无需前置模组

## 安装

**[下载安装包 / Download SpireCrown-1.0.13.zip](https://github.com/bayiwei64-dev/STS2-Act4-The-Spire-Crown/releases/download/v1.0.13/SpireCrown-1.0.13.zip)**

1. 退出游戏。在 Steam 库中右键《杀戮尖塔 2》，选择 **管理 → 浏览本地文件**。
2. 将压缩包里的 `mods` 文件夹解压到游戏根目录，与已有的 `mods` 合并。正确路径是 `Slay the Spire 2/mods/HeartLab/HeartLab.dll`，同一目录下还有 `HeartLab.json`。
3. 启动游戏，在模组菜单启用「第四幕：塔冠」并重启。主菜单出现「再战」即安装成功。

联机时每位玩家都要安装相同版本。改用创意工坊订阅前，先结束正在进行的塔冠对局，退出游戏并移走手动安装的 `mods/HeartLab` 文件夹。

## 进入第四幕

在主菜单「再战」旁开启「开局三钥匙」，新局就会直接集齐三把钥匙。默认关闭。联机以房主设置为准，修改设置不影响续局。

| 钥匙 | 取得方式 |
| --- | --- |
| 红 | 在休息处选择「回忆」。 |
| 绿 | 击败地图上带火的精英。 |
| 蓝 | 打开宝箱，用遗物换取钥匙。 |

如果事件替换了带火精英，火焰会移到前方仍可到达的另一名精英身上。主动绕路不会触发转移。

启用「遗物奖励改为三选一」的个人宝箱模式时，可在奖励列表中用整组遗物换取蓝钥匙，金币可单独领取。

联机时全队共享钥匙。只有拿红钥匙或蓝钥匙的玩家会消耗自己的休息机会或宝箱遗物。全员启用相同版本的模组即可，游戏语言可以不同。

第四幕依次为 **休息处 → 商店 → 门扉缔造者 → 建筑师**。建筑师的前三管血各有三种房间，分别取材于初代对应幕的三位 Boss。每次攻击后，建筑师都会换一间；强化和眩晕时不换。六名角色各有专属胜利结算特效。

建筑师每次回满下一管生命时，身上的负面效果层数减半，向上取整。例如，201 层灾厄变为 101 层，−5 点力量变为 −3 点。锁血期间追加的层数也算在内。同一管血内换房不减半。

启用 Act Like It 2 后，集齐三把钥匙才会在第三幕结束时看到「塔冠」。你也可以选择其他可用的第四幕或直接胜利。联机时由全队投票。

## 恐惧模式

恐惧模式下，带火精英只受本幕原有支配，不再额外强化。进入塔冠时，每名玩家再获得一张进阶之灾。每次破门，每名存活的玩家各将一张晕眩放入弃牌堆。进入塔冠后，只有击败建筑师才算通关。战败会中断恐惧连胜。

## 再战

在主菜单选择「再战」，用当前模组存档中通关或第四幕战败的牌组，单人挑战门扉缔造者或建筑师。选择联机战绩时，使用你当时的牌组。

## 自愿分享战报
想帮忙调整难度？安装 RitsuLib 后，可在其遥测设置中为「第四幕：塔冠」开启战报分享。默认关闭，随时可撤销。联机时每人单独决定。

开启后，门扉和建筑师的战报会发往 PostHog（美国），包括你的角色、牌组、遗物、药水、模式、进阶、人数、钥匙设置、血量、胜负和各阶段数据，以及匿名安装与会话标识、版本、系统和语言。不含 Steam ID、昵称、队友牌组或「再战」记录。

## English

**Act IV: The Spire's Crown** extends Standard and Dread runs in *Slay the Spire 2*, solo or co-op. Version 1.0.13 targets `public-beta v0.115.0` and requires no other mods.

### Installation

**[Download SpireCrown-1.0.13.zip](https://github.com/bayiwei64-dev/STS2-Act4-The-Spire-Crown/releases/download/v1.0.13/SpireCrown-1.0.13.zip)** · [Release notes](https://github.com/bayiwei64-dev/STS2-Act4-The-Spire-Crown/releases/tag/v1.0.13)

1. Close the game. In your Steam Library, right-click *Slay the Spire 2* and select **Manage → Browse local files**.
2. Extract the `mods` folder into the game root, merging it with any existing `mods` folder. Check that `Slay the Spire 2/mods/HeartLab/HeartLab.dll` and `HeartLab.json` are in the same folder.
3. Launch the game, enable **Act IV: The Spire's Crown** (第四幕：塔冠) in the Mods menu, then restart. Look for **Rematch** on the main menu.

For co-op, everyone needs the same version. Before switching to a Workshop subscription, finish your active Crown run, close the game and move the manually installed `mods/HeartLab` folder out of `mods`.

### Reaching Act IV

To start with all three keys, turn on Start with keys next to Rematch on the main menu. It’s off by default. The host decides in co-op. Changing the setting won’t affect a run in progress.

By default, collect three keys before defeating the Act III boss:

- **Ruby:** Choose Recall at a Rest Site.
- **Emerald:** Defeat a burning Elite.
- **Sapphire:** Take the key instead of a relic from a chest.

If an event replaces a burning Elite, the flame moves to another reachable Elite ahead, if one remains. Taking a different path does not move the flame.

With Relic Reward Choices in personal chest mode, you can take the Sapphire Key instead of choosing a relic. Gold is separate.

In co-op the party shares the keys. Only the player who takes the Ruby or Sapphire Key gives up a Rest Site action or a relic. Everyone needs the same mod version. Each player can use their own game language.

Visit a Rest Site and a Merchant, then face **the Doormaker** and **the Architect**. During each of his first three health bars, the Architect cycles through rooms inspired by the three bosses of the corresponding act in the original Slay the Spire. He changes rooms after attacking, but stays put when buffing or stunned. Each of the six characters has a unique victory effect.

When the Architect refills a new health bar, he keeps half of each Debuff, rounded up. For example, 201 Doom becomes 101, and −5 Strength becomes −3. This includes stacks applied while the Force Field is up. Room changes within the same bar do not halve Debuffs.

With Act Like It 2 enabled, collecting all three keys adds the Spire's Crown to the choices after Act III. You can also choose another available fourth act or go straight to victory. In co-op, the party votes.

In Dread, burning Elites keep the act's Dominion without an extra modifier. Each player gains an Ascender's Bane upon entering Act IV. Whenever the door breaks, each living player adds a Dazed to their discard pile. Once you enter the Spire's Crown, you must defeat the Architect to win. A loss there ends your Dread streak.

Choose **Rematch** on the main menu to face either enemy solo. Pick a win or an Act IV loss from your current modded profile. For co-op runs, you play your own deck.

### Optional battle reports
Want to help balance Act IV? If you have RitsuLib, you can opt in to battle reports for Act IV: The Spire's Crown in its telemetry settings. Sharing is off by default. You can opt out at any time. Each co-op player decides separately.

Reports go to PostHog (US) after Doormaker and Architect fights. They include your character, deck, relics, potions, mode, Ascension, party size, starting keys setting, HP, outcome and phase stats, plus anonymous installation and session IDs, versions, OS and language. They exclude Steam IDs, names, teammates’ decks and Rematches.

## 源码与许可 · Source and license

- [构建说明 / Build instructions](BUILD.md)
- [钥匙 / Keys](src/KeyJourney.cs) · [联机 / Co-op](src/PartyKeys.cs) · [门扉 / Doormaker](src/GateTrial.cs) · [建筑师 / Architect](src/TowerKeeper.cs) · [再战 / Rematch](src/Picker.cs)

[MIT](LICENSE) 适用于本项目的原创代码。游戏及第三方的美术、音乐、音效等素材不包含在源码中，也不属于 MIT 授权范围。

The [MIT license](LICENSE) covers this project's original code. Game and third-party assets, including artwork, music and sound effects, are excluded from the source tree and the MIT license.
