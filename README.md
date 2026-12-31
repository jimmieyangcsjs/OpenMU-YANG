# OpenMU-YANG

基于上游 [MUnique/OpenMU](https://github.com/MUnique/OpenMU) 维护的 **简体中文友好 & 长周期 Buff 持久化增强版** 服务端分支，设计上严格遵循**最小入侵 + 独立隔离 + 完整归档**原则，确保后续可持续低成本合并上游更新。

- 上游原始说明：[docs/UPSTREAM_README.md](docs/UPSTREAM_README.md)
- 修改归档与上游合并 SOP：[docs/UPSTREAM_SYNC.md](docs/UPSTREAM_SYNC.md)
- 最新版本更新记录：[docs/CHANGELOG-2026-12-30.md](docs/CHANGELOG-2026-12-30.md)（历史：[2026-12-29](docs/CHANGELOG-2026-12-29.md) · [2026-12-27](docs/CHANGELOG-2026-12-27.md)）
- 配套简体中文客户端与启动器：[mu-client-zh](https://github.com/jimmieyangcsjs/mu-client-zh)（当前 **`v1.0.18`**，已对齐国服 S6 官方汉化标准与 `standard-zh-CN`，启用货币 **`小霸王币`**，停用/独立货币严格区分为 **`游戏点数`/`促销点数`/`奖励点数`**，支持 `C1 70 F3 70` v1 属性快照）
- 配套玩家门户与兑换中心：[openmu-portal](https://github.com/jimmieyangcsjs/openmu-portal)

---

## 核心增强特性

### 1. 解除 Buff 32 位毫秒定时器溢出限制（支持 30 天+）
- 修复 `src/GameLogic/MagicEffect.cs` 直接将 `TimeSpan.TotalMilliseconds` 强转为 `int` 导致超过 **24.85 天**（`int.MaxValue` ms）发生溢出/提前失效或异常的问题。
- 改为**分段定时重装**机制（每段上限 `int.MaxValue` ms，到期后按剩余时间继续重装），支持 30 天、365 天等长周期消耗品 Buff，`TimeLeft`、`DecreaseTimer`、`ResetTimer` 均精确可靠。

### 2. 消耗品 Buff 跨下线 / 换线 / 重启持久化与 X 店 7天/30天直发
- 新增独立聚合根表 `data."CharacterActiveEffect"`（外键关联 `data."Character"`，`ON DELETE CASCADE`，唯一索引 `(CharacterId, MagicEffectNumber)`），**不修改上游 `Character` 表结构**。
- 在进场时恢复未过期效果并清理过期行；在离场及周期存档时同步暂存最新 UTC 过期时间，取消或自然过期的 Buff 自动从库中删除。
- 新增 `src/GameLogic/ForkSupport/ConsumableBuffProductDelivery.cs`，支持 X 店限时消耗品 Buff（印章、卷轴、光环、樱花、南瓜灯等）按商品 `Duration`（如真单次 7 天 / 30 天）直接从商城仓库激活并持久化；同类叠加续期，同 `SubType` 异类替换。
- 严格筛选范围：仅持久化 `StopByDeath = false && SendDuration = true` 的**道具消耗型 Buff**（印章、卷轴、光环、秘药、樱花、南瓜灯、护符等）；普通技能 Buff、异常状态与 GM 标记仍保持纯内存态。

### 3. 17 种常用消耗品 Buff 死亡保留（`StopByDeath = false`）与复活/切图自动重发
- 新初始化数据库直接默认 `StopByDeath = false`：
  - **9 种卷轴**：迅捷 / 防御 / 愤怒 / 魔力 / 生命 / 魔法 / 战斗 / 力量 / 治愈卷轴（`14/72~77, 97, 98, 140`）
  - **3 种樱花道具**：樱花酒 / 樱花糕 / 樱花花瓣（`14/85~87`）
  - **5 种南瓜灯道具**：祝福 / 愤怒 / 呐喊 / 食物 / 饮料（`14/46~50`）
- 提供幂等可选更新插件 `DisableConsumableBuffStopByDeathUpdatePlugIn`，既有数据库可在后台一键生效。
- 新增 `ActiveEffectPersistence.ResendActiveEffectsAsync(Player)`，并在 `PlayerMapTransitions` 的复活与切图就绪点各留 1 行钩子：解决 MuMain 在 `ReceiveRevival` / `ReceiveJoinMapServer` 内调用 `CreateCharacterPointer` → `g_CharacterClearBuff` 清空 `m_BuffMap` 导致客户端印章/卷轴/光环图标消失的问题（无需更新客户端，服务端更新即刻生效）。
- 消耗品 Buff 叠加规则（`ExperienceSealRules` + `SplitConsumableBuffSubTypesUpdatePlugIn`）：21 种 Buff 已拆分独立 `SubType`（`14, 16, 24, 26, 124..140`）；普通经验印章（`13/43, 44, 62`）仅非大师可用且相互叠加，大师经验印章（`13/93, 94`）仅大师可用且相互叠加，普通与大师互斥；**贡献印章（`13/45`，原维持之印）普通与大师均可用且自由叠加**；卷轴、南瓜灯、樱花与五种秘药均自由叠加。

### 4. 全量简体中文（`zh-CN`）服务端汉化（已对齐国服权威资料站 `mu.dvg.cn`）
- 补齐 `PlayerMessage.zh-CN.resx`（游戏内公告、活动提示、命令反馈、决斗/家族/转生/攻城战/狼魂要塞/坎特鲁/冰霜之城等）全部 **355** 条缺失翻译（**417/417**）。
- 同步补齐 `GameLogic`、`GameServer`、`Persistence.Initialization`、`Web.Map`、`Web.Shared`、`Web.AdminPanel`、`DataModel`、`Discord` 等全部 **10 个核心资源文件**的简体中文翻译（**0 缺失**），全部通过占位符与 HTML 标签一致性校验。
- 为全部定期活动与入侵事件默认配置（血色城堡 / 赤色要塞 / 恶魔广场 / 幻影寺院 / 坎特鲁 / 欢乐时光 / 黄金怪入侵 / 火龙王入侵 / 白色魔法师军团入侵 / 通用入侵 / 清空背包命令 / 轮播公告）补充 `||zh-CN=...` 双语默认值。
- 依据 [奇迹MU小册子 `mu.dvg.cn`](https://mu.dvg.cn/)（`cn-s20-20260802`）精细校订 `ItemNames` / `ItemSetNames` / `MonsterNames` / `SkillNames` / `QuestNames` / `WarpNames` / `CharacterClassNames` / `PlayerMessage` / `PlugInResources`，修复多项历史错位/对调（如 `2:15↔2:18`、`4:22..24`、`60↔62`、`305↔307`、`12:7`、`14:66/67`）并统一货币为 `小霸王币`；2026-12-30 起依据国服 S6 官方客户端数据进一步精修并将 `13/45` 与 4 本技能书改为 **`贡献印章` / `羊皮纸` / `法书`**，详见 [docs/CHANGELOG-2026-12-30.md](docs/CHANGELOG-2026-12-30.md)。

### 5. 原生简体中文角色名 / 战盟名与语言解析支持
- 新增 `src/GameLogic/ForkSupport/ChineseLocalizationSupport.cs` 统一管理中文兼容性：
  - 默认 `CharacterNameRegex` 支持**纯英文数字（3~10 字符）**以及**简体中文 / 中英文混排（2~10 字符）**。
  - 在服务端统一校验固定宽度 UTF-8 封包字节上限（**角色名 ≤ 10 字节，最多 3 个汉字；战盟名 ≤ 8 字节，最多 2 个汉字**）并拦截截断产生的 `\uFFFD`，防止乱码脏数据入库。
  - 修复账号存储 `"zh"` 时 `.NET ResourceManager` 无法自动加载 `zh-CN.resx` 的问题，统一解析 `"zh"` / `"zh-CN"` → 具体文化 `zh-CN`（覆盖玩家进场与管理后台补偿邮件）。
  - **新建账号默认 `"zh"`（零 EF 迁移规范）**：为避免修改 `Account.cs` `[DefaultValue("en")]` 触发 EF 模型快照分叉，在 `AccountWriteOperations.CreateAccountAsync`（覆盖门户注册与 API 建号）和 `AccountService.CreateNewInModalDialogAsync`（覆盖后台界面建号）中显式写入 `LanguageIsoCode = "zh"`；现有数据库账号须同步设为 `'zh'`（`varchar(3)`），否则服务端下发的 `PlayerMessage` 与 `||zh-CN=...` 公告会回退英文。
- 提供幂等可选更新插件 `EnableChineseCharacterNamesUpdatePlugIn`，仅升级上游默认纯英文正则，不覆盖管理员自定义规则。

### 6. 管理后台全量简体中文覆盖层与实操说明（零上游 `.resx` 冲突）
- 采用 Fork 独立嵌入式 JSON 覆盖层（`src/AttributeSystem/ForkSupport/AttributeZhCnOverlay.{cs,json}` + `src/DataModel/ForkSupport/AdminZhCnOverlay.{cs,json}`）搭配最小化 `// OpenMU-YANG:` 钩子，**零改动上游 `*.resx` 与 `src/Web/AdminPanel.Operations/`**，确保后续低成本合并上游更新。
- 全面覆盖 **1,370** 条模型标题/实操说明、**352/352** 条 `AttributeDefinition` 展示名与说明（保留管理员自定义描述不覆盖）、**6 类 25 条**纯字符串系统实体展示名（仅展示层中文化，不改数据库原值）、**16+19** 条插件译文纠偏/术语替换，以及 **116+26** 条 `ToastService` 集中报错翻译。
- 在页面 `<h1>` 下方渲染页面级 `TypeDescription`（`EditShell.razor` / `EditConfigGrid.razor`），并在字段旁渲染 `(i)` 简明实操说明弹窗（复用原生 `FieldLabel.razor` 并补齐 `GameRules.razor`）。
- 管理后台默认文化设为 **`zh-CN`**（无 Cookie 时直入简体中文，保留右上角语言切换器）。
- 统一锁定货币术语：**`小霸王币`**（`GoblinPoints`）、**`游戏点数`**（`WCoinC`）、**`促销点数`**（`WCoinP`）、**`奖励点数`**（`Bonus Points`）、**`金币`**（`Zen`）。

---

## 最新调整细节与运维注意事项（2026-12-28 ~ 2026-12-29）

### 1. 消耗品 Buff `SubType` 拆分与经验印章分层规则
- 强制幂等更新插件：`src/Persistence/Initialization/Updates/SplitConsumableBuffSubTypesUpdatePlugIn.cs`（`IsMandatory = true`，GUID `08A5629D-5FC9-4216-ACDF-C5658E3BFF0E`），启动时自动核对 21 种消耗品 Buff 的独立 `SubType`（`14, 16, 24, 26, 124..140`）：
  - **普通经验印章**（`13/43`→`24`, `13/44`→`137`, `13/62`→`139`）：**仅非大师职业可用**，同阶相互叠加，与大师印章互斥。
  - **大师经验印章**（`13/93`→`124`, `13/94`→`140`）：**仅大师职业可用**，同阶相互叠加，与普通印章互斥。
  - **贡献印章**（`13/45`→`138`，原维持之印）：**普通与大师职业均可用**，可与任意印章及 Buff 自由叠加（卡级专用）。
  - **其他消耗品 Buff 全部自由叠加**（同名续期，不顶替异类）：战斗/强化卷轴（`14/97`→`14`, `14/98`→`125`）、南瓜灯 5 种（`14/46~50`→`16, 126..129`）、樱花 3 种（`14/85~87`→`130..132`）、五种秘药（`14/78~82`→`26, 133..136`）。
- 职业校验与跨阶互斥逻辑集中隔离在 `src/GameLogic/ForkSupport/ExperienceSealRules.cs`，并接入 X 店直发（`ConsumableBuffProductDelivery`）、背包使用（`ApplyMagicEffectConsumeHandlerPlugIn`）与进场恢复（`ActiveEffectPersistence.RestoreAsync`）；职业不符时弹蓝字提示且**不扣除物品**。

### 2. 多开限制策略（仅客户端启动器本地管控）
- 已决定**不在服务端启用 IP 多开限制**：`config."PlugInConfiguration"` 中内置的 `MaximumConnectionsPerIpPlugIn`（`2C779F5E-379E-4CE0-BFCC-CA6455D757B3`）**必须保持 `IsActive = false`**（避免 Docker NAT 场景下误锁全服或影响网吧/同网络玩家）。
- 单机仅允许开启 **1 个**启动器实例（`Local\MuLauncher_SingleInstance_v1`），并由启动器实时计算本机运行中的客户端数量（默认上限 **5** 开）。

### 3. 构建、测试与 Portainer 部署注意事项
- **唯一路径**：源码根目录 `/opt/mu`（`origin` 指向 `jimmieyangcsjs/OpenMU-YANG.git`），Docker 构建上下文 `/opt/mu/src`，保留 `/opt/mu/patches` 给 `openmu-portal` 只读挂载。
- **Docker 构建加速规范（`src/Startup/Dockerfile`，`ba3d91cb`）**：
  - 合并为单次 `dotnet publish -c Release -o /app/publish -p:ci=true`（移除废弃的 `dotnet build -o /app/build` 中间层与重复 restore）。
  - 启用 BuildKit 持久化缓存挂载 `--mount=type=cache,id=openmu-nuget,target=/root/.nuget/packages`（**不加 `# syntax=docker/dockerfile:1`**，避免国内拉取前端镜像超时）。
  - 默认 `-p:GeneratePackageOnBuild=false`（跳过无用的 `.nupkg` 打包）与 `-p:RunAnalyzersDuringBuild=false`（跳过 `StyleCop` 等诊断分析器，**Source Generator 仍正常执行**；如需镜像内检查可传 `--build-arg RUN_ANALYZERS=true`），并设置 `DOTNET_CLI_TELEMETRY_OPTOUT=1` / `DOTNET_NOLOGO=1`。
  - **维护要求**：平时**勿随意执行 `docker builder prune`**，否则会清空 `openmu-nuget` 缓存卷导致下次重下依赖。
- **历史构建警告说明**：若显式传入 `--build-arg RUN_ANALYZERS=true` 或本地全量编译时看到 `ValueTable.razor.cs(67,31): warning SA1129`，属于上游自带 StyleCop 风格警告，不影响运行。
- **Portainer 更新堆栈**：点击 **Update the stack** 或对 `openmu-server` 执行 **Recreate** 时，**不要勾选 `Re-pull image`**，否则会拉取失败或覆盖本地镜像。
- **无需重建门户**：仅修改服务端逻辑或客户端补丁时无需重建 `openmu-portal`。

---

## 生产服务器部署与镜像更新

> **生产服务器唯一目录约定（请严格遵守，切勿改用其他目录）：**
> - **服务端 Fork 源码根目录**：`/opt/mu`（`origin` 指向 `jimmieyangcsjs/OpenMU-YANG.git`）
> - **Docker 构建目录（Build Context）**：`/opt/mu/src`
> - **Dockerfile 路径**：`/opt/mu/src/Startup/Dockerfile`
> - **客户端登录器补丁目录**：`/opt/mu/patches`（用于 `openmu-portal` 只读挂载 `/opt/mu/patches:/patches:ro`，**切勿删除或清空**）
> - **玩家门户源码目录**：`/opt/openmu-portal`

```bash
# 1) 服务端拉取并重建镜像（严格使用 /opt/mu/src 作为构建上下文）
cd /opt/mu && git remote -v && git pull origin master && docker build -f /opt/mu/src/Startup/Dockerfile -t openmu-local:latest /opt/mu/src

# 2) 门户拉取并重建镜像（如有门户改动一并执行）
cd /opt/openmu-portal && git pull origin main && docker build -t openmu-portal-local:latest .
```

3) 构建完成后，在 Portainer / Compose 中对 `openmu-server`（及 `openmu-portal`）堆栈执行 **Update / Recreate**（**勿勾选 `Re-pull image`**；平时勿执行 `docker builder prune`），以加载新镜像与强制更新插件。

> 若需首次克隆到 `/opt/mu`（国内网络可按需加代理前缀）：
> ```bash
> git clone https://github.com/jimmieyangcsjs/OpenMU-YANG.git /opt/mu
> ```

---

## 快速使用与验证

```bash
# 查看相对上游的全部修改触点（均有 // OpenMU-YANG: 标记）
git grep "OpenMU-YANG:"

# 运行核心回归测试
dotnet test tests/MUnique.OpenMU.Tests --filter "FullyQualifiedName~MagicEffectTimerTests|FullyQualifiedName~ActiveEffectPersistenceTests|FullyQualifiedName~ConsumableBuffProductDeliveryTests|FullyQualifiedName~ChineseLocalizationSupportTests|FullyQualifiedName~AdminZhCnOverlayTests|FullyQualifiedName~CompiledModelTests|FullyQualifiedName~GameConfigurationLoaderGeneratorTest"
dotnet test tests/MUnique.OpenMU.Persistence.Initialization.Tests --filter "FullyQualifiedName~BuffItemsDataTest"
dotnet test tests/MUnique.OpenMU.Web.Tests --filter "FullyQualifiedName~TranslationCoverageTests|FullyQualifiedName~TranslatedResourcesTests|FullyQualifiedName~AdminZhCnOverlayWebTests"
```

---

## 版本更新记录

- **2026-12-31（管理后台全量中文覆盖层 + 实操说明 + 默认 `zh-CN`）**：新增 Fork 独立嵌入式 JSON 中文覆盖层（`AttributeZhCnOverlay` + `AdminZhCnOverlay`）与最小化 `// OpenMU-YANG:` 钩子，**零改动上游 `*.resx` 与 `src/Web/AdminPanel.Operations/`**：
  - 覆盖 **1,370** 条模型标题/实操说明、**352/352** 条属性定义名与说明、**6 类 25 条**纯字符串系统实体展示名、**16+19** 条插件译文纠偏/术语替换（`摩斯`、`幽冥青龙拳`、锁定货币等）以及 **116+26** 条 `ToastService` 集中报错翻译。
  - 在 `EditShell`/`EditConfigGrid` 标题下渲染页面级 `TypeDescription`，在 `GameRules` 与原生 `FieldLabel` 提供 `(i)` 实操说明弹窗；管理后台默认文化设为 `zh-CN`（无 Cookie 时默认中文，保留语言切换）。
  - 线上 `mudb` 仅增量补齐原生 `LocalizedString` 字段（保留英文原文 + `||zh-CN=...`）：`ConfigurationUpdate` **154** 条、`ItemDropItemGroup` **2** 条、`ItemOptionType` **13** 条；纯字符串表（`AttributeDefinition` 等）保持 0 改动。
  - 新增 `AdminZhCnOverlayTests`（12 项）与 `AdminZhCnOverlayWebTests`（3 项）；配套 `mu-client-zh` 已更新至 **`v1.0.18`**。
- **2026-12-31（底层汉化对齐 + `Kantata` 数值修复）**：依据国服 S6 官方 `Data/Local` 文本基准 + `mu-client-zh` 14 项冲突裁决（`C-01`~`C-14`）及实机核验，完成服务端与线上 `mudb` 全面对齐：
  - **数值修复（`C-12`）**：`AncientSets.cs` 修复 `Kantata`（菲斯特）#6 `ExcellentDamageChance` 从 `10.0f`（1000%）改为 **`0.10f`**（10%）。
  - **幻术园怪物实机核验（`C-11`）**：仅修正 3 个独立键：`PollutedButterfly`（419）→ `疯狂的兔子`、`HideousRabbit`（420）→ `狼人`、`Werewolf421`（421）→ `污染之蝶`（不影响 #313 `Werewolf`）。
  - **Buff/状态栏统一（`C-06`）**：`MagicEffectNames.zh-CN.resx` 25 条状态效果名统一为 `<名称>效果（<核心效果>）` 格式（如 `反射效果（反射伤害的部份）`），并与客户端 `Buffs.json` 完全一致。
  - **NPC / 道具 / 技能 / 套装 / 商城 / 货币全量同步**：`492` 摩斯（清除全部「苔藓/莫斯」）、`14:24` 暗黑之石与任务 3、`13:116` 富饶的印章、`12:70..74` 光之石（1~5阶）、45 个 NPC/帝国要塞/圣诞怪、41 条技能名、38 条套装属性（统一至 49 唯一套装基准并修「帕西→帕希」）、40+ 商城礼包名对齐实际发放道具，货币统一为 `小霸王币` / `游戏点数` / `促销点数`。
- **2026-12-30（补充：`v1.0.15` 货币区分）**：`PlayerMessage.zh-CN.resx` 将 `ShopCurrencyWCoinC` 译为 **`游戏点数`**、`ShopCurrencyWCoinP` 译为 **`促销点数`**（`ShopCurrencyGoblinPoints` 保持 **`小霸王币`**、`ShopCurrencyZen` 保持 **`金币`**），不再混淆不同货币。
- **2026-12-30**：详见 [docs/CHANGELOG-2026-12-30.md](docs/CHANGELOG-2026-12-30.md)——对齐 `mu-client-zh v1.0.14` 国服 S6 汉化标准（`ItemNames` 99、`SkillNames` 54、`MonsterNames` 64、`MagicEffectNames` 1、`QuestNames` 2）：`13/45`→`贡献印章`、4 本技能书→`昏睡羊皮纸`/`魔力强化法书`/`闪电轰顶法书`/`嗜血之龙羊皮纸`、`64`→`致命圣印`、`13/64..65`→`强化恶魔`/`强化天使`、`2/18`→`弹奏权杖`、`12/12`→`雷霆裂闪之石`、`14/21`→`奇迹通宝`、`225`→`污染`；继续保留 `小霸王币`、`13/62..63` 与 `Account.LanguageIsoCode = "zh"`。
- **2026-12-29**：详见 [docs/CHANGELOG-2026-12-29.md](docs/CHANGELOG-2026-12-29.md)——新增双端权威属性快照 `C1 70 F3 70` v1（112B，`be7a9cac` / 编译修复 `0a528723`），依据 `mu.dvg.cn`（`cn-s20-20260802`）完成服务端全量国服精细汉化与双语默认公告，将新建账号默认 `LanguageIsoCode` 设为 `"zh"` 并补齐 `QuestMonsterKillCountPlugIn` 双语默认值（`0ca422a0`），以及 `src/Startup/Dockerfile` 单次发布与 NuGet 缓存优化（`ba3d91cb`）。
- **2026-12-27（`c61042b3..532e90c0`）**：详见 [docs/CHANGELOG-2026-12-27.md](docs/CHANGELOG-2026-12-27.md)——完成全量 `zh-CN` 汉化、解除 Buff 24.85 天定时器溢出、新增 `CharacterActiveEffect` 持久化、17 种 Buff 死亡保留、复活/切图自动重发存活 Buff、原生简体中文角色/战盟名与 `zh` → `zh-CN` 映射、X 店真单次 7天/30天 `ConsumableBuffProductDelivery` 直发。

> **运维提醒**：Season 6 协议角色名字段固定 **10 字节 UTF-8**（最多 3 个汉字），请勿在管理后台直接填入 > 10 字节的角色名，否则会导致对应账号拉取角色列表时抛出 `ArgumentException`。

## 上游同步说明

详细修改清单、EF 迁移与编译模型重建命令、冲突处理策略请参见 [docs/UPSTREAM_SYNC.md](docs/UPSTREAM_SYNC.md)。

## 开源协议与声明

本项目基于 [MUnique/OpenMU](https://github.com/MUnique/OpenMU) 的 MIT License 发布（见 [LICENSE](LICENSE)），仅用于学习交流与内部测试。
