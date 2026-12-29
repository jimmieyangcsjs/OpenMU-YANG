# 2026-12-29 更新归档（属性快照 `C1 70 F3 70` v1 & 国服权威精细汉化）

> 上一轮归档：[docs/CHANGELOG-2026-12-27.md](CHANGELOG-2026-12-27.md) ｜ 上游同步说明：[docs/UPSTREAM_SYNC.md](UPSTREAM_SYNC.md)

---

## 一、双端权威派生属性快照 `C1 70 F3 70`（v1，112 字节）

- 初始提交：`2341382903e65221ddbd12138ae711478a2c3e55`（88B 快照包与插件挂载）
- 扩展提交：`be7a9cac017969ec29a57949be813e71f434db5e`（v1，112B，小端）
  - 新增 `src/GameServer/RemoteView/Character/DerivedStatsSnapshotSender.cs`
  - 更新 `UpdateCharacterStatsExtendedPlugIn.cs` 与 `UpdateStatsExtendedPlugIn.cs`
  - 覆盖五维总值、物/法/诅咒伤害（含 `BerserkerMin/Max*DmgBonus`）、防御、PvM/PvP 攻防率、幸运/卓越/双倍/无视/减伤/守护之魂减伤（钳制 `[0, 0.9]`）/反伤/三代翅全额反弹与受击回满红蓝、`GreaterDamageBonus`、`FinalDamageBonus`、`SkillDamageBonus`、`AttackDamageIncrease`、`ExperienceRate`、`MasterExperienceRate`、`BonusExperienceRate`、`MoneyAmountRate`、`BonusItemDropRate`。
  - 保留 `ExperienceRate` 与 `MasterExperienceRate` 真实 `0%`（避免屏蔽维持之印 `13/45` 锁经验状态）。

---

## 二、依据 `mu.dvg.cn`（`cn-s20-20260802`）国服权威精细汉化

### 1. 权威来源与 S6 防错原则

- **主参考源**：[奇迹MU小册子 `mu.dvg.cn`](https://mu.dvg.cn/)（页面标记 `cn-s20-20260802`），按 Webzen 真实编号（`group:index`、怪物/NPC ID、技能 `#id`、套装 ID）逐项核对。
- **项目保留约定（不可覆盖）**：
  - 货币名称：`小霸王币`（替代 `哥布林点数` / `Goblin Point`）
  - 召唤术师羊皮卷：`羊皮卷`（替代 `羊皮纸`）
  - `13/45`：`维持之印`（用户指定）
- **S6 vs S20-1 ID 隔离**：跳过 S20-1 复用/移位的 ID（如 `13/62` 治愈之印、`13/63` 神圣之印、`13/121` 赤色要塞自由入场券、`14/99` 圣诞鞭炮、`14/100` 幸运铜币、`235` 五重箭、`323` 钢铁防御等），并修正资料站个别笔误（`恒翼之仗`→`恒翼之杖`、`天菲尼斯`→`天魔菲尼斯`、`星晨一怒`→`星辰一怒`、`罗嗒莎`→`罗塔莎`）。

### 2. 资源文件精修清单

| 文件 | 主要修正内容 |
| :--- | :--- |
| `src/GameLogic/Properties/PlayerMessage.zh-CN.resx` | `哥布林点数`→`小霸王币`、`困顿军团`→`昆顿军团`、`玛雅（左手/右手）`→`玛雅副手（左/右）` |
| `src/GameLogic/Properties/PlugInResources.zh-CN.resx` | `哥布林点数`→`小霸王币`、`幻兽`→`聚灵` |
| `src/Persistence/Initialization/Properties/CharacterClassNames.zh-CN.resx` | `LordEmperor`：`祭祀`→`祭司` |
| `src/Persistence/Initialization/Properties/WarpNames.zh-CN.resx` | `LorenMarket`：`罗兰市集`→`罗兰市场` |
| `src/Persistence/Initialization/Properties/QuestNames.zh-CN.resx` | `SecretOfTheDarkStone`：`“神秘水晶”的秘密` |
| `src/Persistence/Initialization/Properties/ItemSetNames.zh-CN.resx` | 全部 38 套远古套装对齐国服名称（`哈德的`/`瑞恩的`/`赫兰德的`/`海德拉的`/`菲斯特的`/`汉斯的`/`奥维兰的`/`索尔思的`/`安东尼斯的`/`帕希的`/`希尔芙的`/`洛迪丝的`/`罗拉娜的`/`玫菲尔的`/`安吉拉的`/`凯文的`/`阿莱斯的`/`露茜的`/`贝加的`） |
| `src/Persistence/Initialization/Properties/ItemNames.zh-CN.resx` | 修复对调与错位：`ShiningScepter`/`StrikerScepter`（`圣光权杖`/`弹奏权杖`）、`AlbatrossBow`/`StingerBow`（`碧影魔弓`/`神羽之弓`）、`FlameOfDeathBeamKnight`/`FeatherOfDarkPhoenix`（`炽炎魔的火种`/`天魔菲尼斯的羽毛`）、`OrbOfTwistingSlash`（`霹雳回旋斩之石`）、`WizardSRing`/`RingOfMagic`、`SeedSphere*`（`荧光宝石（*）[阶段：1..5]`）、`StormJahad*`（`暴风毁灭*`）、`SealOfAscension`/`Wealth`（`经验印章`/`神圣印章`）、`TalismanOfChaosAssembly`（`合成保护符咒`）等 |
| `src/Persistence/Initialization/Properties/MonsterNames.zh-CN.resx` | 修复对调：`BloodyWolf`↔`Mutant`（`巨齿兽`/`铁脊怪`）、`BlueGolem`↔`ForestOrc`（`丛林生命体`/`丛林残暴者`）；校订 `魔王昆顿`、`巴卡斯司令官`、`玛雅副手`、`火焰巨人`、`塞尔维斯`、`荧之石管理员/研究员`、`宝石商人罗尔`、`佣兵团长特蕾西亚`、`门卫泰徒斯` 等 |
| `src/Persistence/Initialization/Properties/SkillNames.zh-CN.resx` | 对齐 S6 技能国服译名（`毒咒`/`陨石`/`火球`/`火龙`/`半月斩`/`天堂之箭`/`风舞回旋斩`/`天辉圣印`/`炎狼闪电链`/`聚灵`/`致命一击`/`火剑袭`/`噬血之龙`/`神圣气旋`/`蒙眼煞`/`斗气爆裂` 等；保留 `FireSlash=玄月斩`） |

### 3. 双语默认公告补齐（`||zh-CN=...`）

- `InvasionConfigurationDefaults.cs`：黄金怪入侵 / 火龙王入侵 / 白色魔法师军团入侵（开始与结束公告）。
- `PeriodicInvasionConfiguration.cs`：通用入侵默认开始/结束公告。
- `ClearInventoryChatCommandPlugIn.cs`：`/clearinventory` 确认、金币不足、已清空提示。
- `ServerAnnouncementsPlugIn.cs`：默认轮播防骗公告。

---

## 三、既有数据库同步步骤（重要）

1. 按 [README.md](../README.md) 使用 `/opt/mu/src/Startup/Dockerfile` 和构建上下文 `/opt/mu/src` 重建 `openmu-local:latest` 并重启容器（Portainer 更新时勿勾选 `Re-pull image`）。
2. 打开管理后台 **Setup and updates → Captions**（`/config-captions`），点击 *Link captions again* → 筛选 `zh-CN` → 应用推荐变更 → 重启服务端使 `.resx` 新译名同步进数据库。
3. **既有 `config."PlugInConfiguration"` 公告刷新**：旧数据库初始化时保存的纯英文 JSON（血色城堡 / 赤色要塞 / 恶魔广场 / 幻影寺院 / 欢乐时光 / 清空背包 / 轮播公告）不会自动被代码默认值覆盖，可在后台插件配置页面或通过 SQL 写入 `||zh-CN=...` 双语文本后重启容器生效。
