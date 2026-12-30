# 更新日志（2026-12-30）

本次更新对齐 **`mu-client-zh v1.0.14 ~ v1.0.15`** 发布的国服 Season 6（`840.2012.011 ~ 840.2014.018`）标准简体中文工程清单（`localization/zh-CN/standard-zh-CN/`）与 **`openmu-portal`**，完成三端术语与编号统一。

## 1. 国服 S6 精细汉化三端同步（零代码/零迁移变更）

| 资源文件 | 变更条数 | 核心修正 |
| --- | ---: | --- |
| `src/Persistence/Initialization/Properties/ItemNames.zh-CN.resx` | 99 | `13/45` `维持之印 → 贡献印章`；`15/24` `昏睡羊皮纸`、`15/28` `魔力强化法书`、`15/29` `闪电轰顶法书`、`15/33` `嗜血之龙羊皮纸`；`12/23` `致命圣印卷轴`；`13/64` `强化恶魔`、`13/65` `强化天使`；`2/18` `弹奏权杖`、`12/12` `雷霆裂闪之石`、`14/21` `奇迹通宝`、`12/130` `小王者披风`、`12/133` `小天使之翼`、`12/70..72` `光之石（一/二/三）`、卷轴/圣水/符咒/护符/幸运兑换券及 13 件防具 `之` 字统一 |
| `src/Persistence/Initialization/Properties/SkillNames.zh-CN.resx` | 54 | `64` 及强化节点 `天辉圣印 → 致命圣印`；`225` `聚灵 → 污染`；`265` `噬血之龙 → 嗜血之龙`；`261/552/555` `斗气爆裂拳`；`573` `斗神-命强化`；`382` `爆炎强化`、`389` `冰封术强化`；`枪类`/`钝器类`/`属性之书` 等统一（保留 `439 CrossbowMastery = 弩类精通` 规避原版重复 typo） |
| `src/Persistence/Initialization/Properties/MonsterNames.zh-CN.resx` | 64 | `CursedKing → 诅咒之王`、`CastleGate → 血色城门`、`StatueOfSaint → 水晶灵柩`、`LifeStone → 复活石`、`ChaosCastle1..12`、`Balram..DarkElf` 训练兵、血色/黑暗怪物与帝国 NPC 等统一（跳过繁体 `死灵巫師`、英文泄漏 `Trap`/`GameMaster` 及原版错位项 `GoldenTitan`/`PetTrainer`/`CanonTower`/`Soldier`/`Tanker`/`GoldenArcher`/`Larva532`） |
| `src/Persistence/Initialization/Properties/MagicEffectNames.zh-CN.resx` | 1 | `Cold` `寒冷 → 严寒` |
| `src/Persistence/Initialization/Properties/QuestNames.zh-CN.resx` | 2 | `IntoTheDarknessZone → 前往'黑暗之地'`、`EvidenceOfStrength → 力量的证明` |
| `src/GameLogic/Properties/PlayerMessage.zh-CN.resx` | 2 | 货币严格区分：`ShopCurrencyWCoinC → 游戏点数`（对齐国服 `#2883`）、`ShopCurrencyWCoinP → 促销点数`（`GoblinPoints` 保持 **`小霸王币`**） |

### 明确保持不变项
- **最高优先级货币**：`小霸王币`（`PlayerMessage` / `PlugInResources`）。
- **S6 印章语义**：`13/62 治愈之印`、`13/63 神圣之印` 保持不变。
- **远古套装名**：`ItemSetNames.zh-CN.resx`（38 套）与 `mu.dvg.cn` 一致，保持不变。
- **数值权威性**：Buff 效果数值（`#29/#40` 150%、`#30/#41` 200%/+50%、`#37` +50、`#45` +30、`#119` +50%）及镶嵌数值（`slot 31` 15/20/25/30/40）均以线上数据库 `mudb` 为准，本次未改动任何游戏逻辑或数值配置。

## 2. 线上生效步骤（管理后台）

1. 在 `/opt/mu` 拉取最新代码并用 `/opt/mu/src` 重建镜像、Portainer 重启容器（**不要勾选 `Re-pull image`**，平时不要执行 `docker builder prune`）：
   ```bash
   cd /opt/mu && git remote -v && git pull origin master && docker build -f /opt/mu/src/Startup/Dockerfile -t openmu-local:latest /opt/mu/src
   ```
2. 登录 OpenMU 管理后台 → **设置与更新 → 标题/文本本地化（`/config-captions`）**：
   - 点击 **重新关联标题** → 筛选 **`中文（中国） (zh-CN)`** → 应用推荐变更。
   - **注意核对**：本次 `ItemNames.zh-CN.resx` 已将 `Demon` 设为 `强化恶魔`、`SpiritOfGuardian` 设为 `强化天使`，不会再提示覆盖自定义文本。
3. 确认所有玩家账号 `data."Account"."LanguageIsoCode"` 均为 `'zh'`（新账号已由 `0ca422a0` 默认写入 `'zh'`），重启一次 `openmu-server` 使游戏内名称全面刷新。
