# OpenMU-YANG 源码修改归档与上游同步指南

本文件完整归档 `OpenMU-YANG` 相对于上游 [MUnique/OpenMU](https://github.com/MUnique/OpenMU) 的所有增强修改、最小化钩子位置以及未来合并上游更新时的标准作业流程（SOP）。

> 所有对上游既有源码文件的改动均附带 `// OpenMU-YANG:` 注释标记，随时可用以下命令一键审计全部触点：
> ```bash
> git grep "OpenMU-YANG:"
> ```

---

## 一、设计原则（兼容上游持续合并）

1. **新增逻辑集中隔离**：全部自定义逻辑放入独立文件 / 目录（`src/GameLogic/ForkSupport/`、`CharacterActiveEffect`、`Updates/`），不侵入上游实体类（如 `Character.cs`）或核心流程。
2. **上游文件只留 1 行钩子**：`Player.cs`、`PlayerPersistence.cs`、`CharacterInitialization.cs`、`GuildCreateAction.cs`、`EntityDataContext.cs` 等仅保留 1~3 行调用与 `// OpenMU-YANG:` 注释，最大限度避免 rebase/merge 冲突。
3. **数据库增量表解耦**：`CharacterActiveEffect` 作为独立 `[AggregateRoot]` 表（外键级联删除 `data."Character"`），不修改上游 `Character` 表结构。
4. **配置更新幂等可选**：对既有数据库的配置变更（17 种 Buff 的 `StopByDeath = false`、简体中文角色名正则）均封装为 `IsMandatory = false` 的幂等 `UpdatePlugIn`，不强改管理员自定义配置。

---

## 二、新增（Fork 专属）文件清单

| 文件 | 职责 |
|---|---|
| `src/GameLogic/ForkSupport/ChineseLocalizationSupport.cs` | 集中定义中文角色名正则、UTF-8 包长上限（角色名 10 字节 / 战盟名 8 字节）、防截断 `\uFFFD` 校验，以及 `zh` → `zh-CN` 具体区域解析 |
| `src/GameLogic/ForkSupport/ActiveEffectPersistence.cs` | 持久化消耗品 Buff 的暂存（`StageSaveAsync`）、进场恢复（`RestoreAsync`）与死亡复活/切图后重发（`ResendActiveEffectsAsync`），仅持久化 `StopByDeath = false && SendDuration = true` 的道具效果 |
| `src/GameLogic/ForkSupport/ExperienceSealRules.cs` | 经验印章分层规则：普通印章（13/43,44,62）仅非大师可用且相互叠加；大师印章（13/93,94）仅大师可用且相互叠加；普通与大师印章互斥；维持之印（13/45）普通与大师均可用且自由叠加 |
| `src/Persistence/Initialization/Updates/SplitConsumableBuffSubTypesUpdatePlugIn.cs` | 强制幂等更新插件（GUID `08A5629D-5FC9-4216-ACDF-C5658E3BFF0E`）：拆分经验印章、卷轴、南瓜灯、樱花与秘药共 21 种消耗品 Buff 的 `SubType`（`14, 16, 24, 26, 124..140`） |
| `tests/MUnique.OpenMU.Tests/ExperienceSealRulesTests.cs` | 普通/大师经验印章叠加、互斥、职业限制、非印章 Buff 自由叠加与 `SubType` 拆分插件测试 |
| `src/GameLogic/ForkSupport/ConsumableBuffProductDelivery.cs` | X 店限时消耗品 Buff（印章/卷轴/光环/樱花/南瓜灯等）直发机制：按商品 `Duration`（如 7 天 / 30 天）直接激活并经由 `SaveProgressAsync` 持久化，同类叠加时长、同 `SubType` 异类替换，不修改全局 `ItemDefinition` 亦不占背包格 |
| `src/DataModel/Entities/CharacterActiveEffect.cs` | 独立聚合根实体：`Id`、`CharacterId`、`MagicEffectNumber`、`ExpiresAt`（UTC）、`InitialDurationSeconds` |
| `src/Persistence/EntityFramework/Extensions/ModelBuilder/CharacterActiveEffectExtensions.cs` | EF Core 索引（`(CharacterId, MagicEffectNumber)` 唯一索引）与外键级联删除配置 |
| `src/Persistence/EntityFramework/Migrations/20261227040931_AddCharacterActiveEffects.cs` | 新增 `data."CharacterActiveEffect"` 表的 EF 迁移 |
| `src/Persistence/BasicModel/CharacterActiveEffect.Generated.cs` | `SourceGenerator` 自动生成 |
| `src/Persistence/EntityFramework/Model/CharacterActiveEffect.Generated.cs` | `SourceGenerator` 自动生成 |
| `src/Persistence/EntityFramework/CompiledModels/**` | 重新生成的 EF Core 编译模型 |
| `src/Persistence/Initialization/Updates/DisableConsumableBuffStopByDeathUpdatePlugIn.cs` | 幂等更新插件（GUID `3DCB24C9-B3CE-4E9E-812A-3278632F2D9F`）：将 9 种卷轴、3 种樱花、5 种南瓜灯的 `StopByDeath` 设为 `false` |
| `src/Persistence/Initialization/Updates/EnableChineseCharacterNamesUpdatePlugIn.cs` | 幂等更新插件（GUID `FBF49B37-7204-4334-83C1-848F38209135`）：仅在仍为上游默认 `^[a-zA-Z0-9]{3,10}$` 时升级为支持简体中文的正则 |
| `src/Discord/Properties/Resources.zh-CN.resx` | 新增 Discord 模块完整简体中文资源（140/140） |
| `tests/MUnique.OpenMU.Tests/ActiveEffectPersistenceTests.cs` | 30 天 Buff 持久化/恢复、死亡可移除 Buff 过滤、取消删除、过期清理、17 种 Buff 更新插件测试 |
| `tests/MUnique.OpenMU.Tests/ConsumableBuffProductDeliveryTests.cs` | X 店限时消耗品 Buff 准入、7天/30天直发与恢复、同类叠加续时、同 `SubType` 替换测试 |
| `tests/MUnique.OpenMU.Tests/ChineseLocalizationSupportTests.cs` | 中文/混排角色名、战盟名 UTF-8 字节上限与截断保护、`zh`→`zh-CN` 文化映射与公告解析测试 |
| `docs/UPSTREAM_README.md` | 上游原始 README 归档 |
| `docs/UPSTREAM_SYNC.md` | 本文件 |
| `src/AttributeSystem/ForkSupport/AttributeZhCnOverlay.cs` | `zh-CN` 属性名与实操说明覆盖层读取器（在内置回退之后、管理员自定义描述不覆盖的前提下补齐 352 条属性说明与 23 条缺失属性名） |
| `src/AttributeSystem/ForkSupport/AttributeZhCnOverlay.json` | 嵌入式简体中文属性覆盖资源（`EmbeddedResource`） |
| `src/DataModel/ForkSupport/AdminZhCnOverlay.cs` | 管理后台 `zh-CN` 模型标题/实操说明、纯字符串实体展示名、插件译文纠偏与 `Toast` 错误翻译覆盖层 |
| `src/DataModel/ForkSupport/AdminZhCnOverlay.json` | 嵌入式管理后台中文覆盖资源（1,370 条模型标题/说明、25 条纯字符串实体展示名、16+19 条插件纠偏与术语替换、116+26 条操作错误译文） |
| `tests/MUnique.OpenMU.Tests/AdminZhCnOverlayTests.cs` | 覆盖层加载、锁定货币术语、属性/插件/错误翻译与非 `zh-CN` 隔离单元测试（12 项） |
| `tests/MUnique.OpenMU.Web.Tests/Localization/AdminZhCnOverlayWebTests.cs` | `EditShell`/`EditConfigGrid`/`GameRules`/`TextField`/`ToastService` 渲染与弹窗翻译测试（3 项） |

---

## 三、上游既有文件修改清单（`// OpenMU-YANG:`）

| 文件 | 改动摘要 | 合并冲突风险 |
|---|---|---|
| `src/GameLogic/MagicEffect.cs` | 分段定时重装（每段上限 `int.MaxValue` ms ≈ 24.85 天），支持 30 天及以上长周期 Buff；提供 `internal` 构造函数供单测验证分段重装 | 低 |
| `src/GameLogic/Player.cs` | (1) `Account.set` 调用 `ChineseLocalizationSupport.ResolvePlayerCulture`；(2) `RemoveFromGameAsync` 在清理选中角色与 Buff 前调用 `StageSaveAsync`；(3) `OnPlayerEnteredWorldAsync` 调用 `RestoreAsync` | 低 |
| `src/GameLogic/PlayerMapTransitions.cs` | 在 `ClientReadyAfterMapChangeAsync` 与 `FinishGatePlacementAsync`（`IRespawnAfterDeathPlugIn` 分支）各留 1 行调用 `ActiveEffectPersistence.ResendActiveEffectsAsync`，解决 MuMain 在复活/切图时调用 `CreateCharacterPointer` 清空 `m_BuffMap` 导致客户端印章/卷轴图标消失 | 极低 |
| `src/GameLogic/PlayerPersistence.cs` | `SaveProgressAsync` 在 `EnteredWorld` 状态下同步暂存活跃持久化 Buff，防范异常重启/宕机丢失 | 低 |
| `src/GameLogic/PlayerActions/ItemConsumeActions/ApplyMagicEffectConsumeHandlerPlugIn.cs` | 2 处 `// OpenMU-YANG:` 钩子：消耗前校验 `ExperienceSealRules.CanUseSeal`，生效前清理跨阶经验印章 |
| `src/GameLogic/CashShop/CashShopProductDelivery.cs` | 无专属插件策略且为限时消耗品 Buff 时，路由到 `ConsumableBuffProductDelivery` | 低 |
| `src/GameLogic/CashShop/CashShopProductExtensions.cs` | `CanBeDelivered` 放行 `ConsumableBuffProductDelivery.CanHandle(product)` | 低 |
| `src/GameLogic/CharacterInitialization.cs` | `IsValidCharacterName` 增加 UTF-8 ≤ 10 字节及防 `\uFFFD` 截断校验 | 低 |
| `src/GameLogic/PlayerActions/Guild/GuildCreateAction.cs` | 改用 `ChineseLocalizationSupport.IsValidGuildName`（非空、无控制字符、无 `\uFFFD`、UTF-8 ≤ 8 字节） | 低 |
| `src/Web/AdminPanel.Operations/Compensation/CompensationSender.cs` | `GetCulture` 复用 `ResolvePlayerCulture`，确保补偿邮件按 `zh-CN` 解析 | 极低 |
| `src/Persistence/EntityFramework/EntityDataContext.cs` | 注册 `DbSet<CharacterActiveEffect>` 与 `.Apply()`（共 2 行代码） | 低 |
| `src/Persistence/IPlayerContext.cs` | 新增 `GetCharacterActiveEffectsAsync(Guid characterId, CancellationToken)` | 低 |
| `src/Persistence/EntityFramework/PlayerContext.cs` | 实现 `GetCharacterActiveEffectsAsync` | 低 |
| `src/Persistence/InMemory/PlayerInMemoryContext.cs` | 实现内存版 `GetCharacterActiveEffectsAsync` | 低 |
| `src/Persistence/Initialization/GameConfigurationInitializerBase.cs` | 新库默认 `CharacterNameRegex` 改用 `ChineseLocalizationSupport.DefaultCharacterNameRegex` | 极低 |
| `src/Persistence/Initialization/VersionSeasonSix/Items/BuffItems.cs` | 9 种卷轴（`14/72~77, 97, 98, 140`）`stopByDeath` 设为 `false` | 低 |
| `src/Persistence/Initialization/VersionSeasonSix/Items/Potions.cs` | `CreateConsumeEffect`（仅用于 3 种樱花 `14/85~87` 与 5 种南瓜灯 `14/46~50`）`StopByDeath` 设为 `false` | 极低 |
| `src/GameLogic/PlugIns/PeriodicTasks/*StartConfiguration.cs`、`HappyHourConfiguration.cs` | 默认活动公告补充 `\|\|zh-CN=...` 双语文本 | 极低 |
| `src/**/\*.zh-CN.resx`（9 个既有文件） | 补齐全部缺失的简体中文翻译（详见下节） | 中（上游新增 key 时按需补译） |
| `tests/MUnique.OpenMU.Tests/MagicEffectTimerTests.cs` | 增加 30 天无溢出、60 天缩减/重置、短定时过期、分段重装 4 个测试 | 极低 |
| `src/AttributeSystem/AttributeDisplayNames.cs` | `zh-CN` 下接入 `AttributeZhCnOverlay`（保留管理员自定义描述与英文原样） | 极低 |
| `src/AttributeSystem/MUnique.OpenMU.AttributeSystem.csproj` | 嵌入 `ForkSupport\AttributeZhCnOverlay.json` | 极低 |
| `src/DataModel/ModelResourceProvider.cs` | `zh-CN` 下接入 `AdminZhCnOverlay` 模型标题/说明覆写与回退（不改上游 `.resx`） | 极低 |
| `src/DataModel/MUnique.OpenMU.DataModel.csproj` | 嵌入 `ForkSupport\AdminZhCnOverlay.json` | 极低 |
| `src/Persistence/ObjectExtensions.cs` | `GetName` 对纯字符串系统实体（`ItemStatProfile` 等 6 类）在 `zh-CN` 下仅作展示层中文化 | 极低 |
| `src/Web/Shared/Components/Form/TextField.razor` | 纯字符串展示名回退与提示对齐 | 极低 |
| `src/Web/Shared/Services/PlugInController.cs` | `zh-CN` 插件名称/描述纠偏（`摩斯`、`小霸王币`、`游戏点数`/`促销点数`、`幽冥青龙拳` 等） | 极低 |
| `src/Web/Shared/Services/ToastService.cs` | 集中翻译 `AdminPanel.Operations` 等报错消息（零改动 `AdminPanel.Operations`） | 极低 |
| `src/Web/AdminPanel/Components/Layout/EditShell.razor` | 在 `<h1>` 下方渲染页面级 `TypeDescription` 中文实操说明 | 极低 |
| `src/Web/AdminPanel/Pages/EditConfigGrid.razor` | 在配置列表页 `<h1>` 下方渲染 `TypeDescription` 中文实操说明 | 极低 |
| `src/Web/AdminPanel/Pages/GameRules.razor` | 为游戏规则字段渲染 `(i)` 实操说明弹窗 | 极低 |
| `src/Web/AdminPanel/WebApplicationExtensions.cs` | 将管理后台默认文化设为 `zh-CN`（无 Cookie 时默认简体中文，保留语言切换器） | 极低 |
| `tests/MUnique.OpenMU.Web.Tests/Localization/ModelLocalizationTests.cs` | 同步 `Account.LoginName` 字段已有说明后 `<label>` 含 `(i)` 弹窗的断言 | 极低 |

---

## 四、简体中文（`zh-CN`）资源补齐汇总

所有编辑过的 `.zh-CN.resx` 均已通过 XML 解析、占位符多重集（`{0}`, `{player}` 等）及 HTML 标签一致性校验：

| 资源文件 | 补齐前缺失 | 补齐后状态 |
|---|---:|---|
| `src/GameLogic/Properties/PlayerMessage.zh-CN.resx` | 355 | 417 / 417（100%） |
| `src/GameLogic/Properties/ModelResources.zh-CN.resx` | 13 | 141 / 141（100%） |
| `src/GameLogic/Properties/PlugInResources.zh-CN.resx` | 414 | 1142 / 1140（缺失 0） |
| `src/GameServer/Properties/PlugInResources.zh-CN.resx` | 64 | 934 / 934（100%） |
| `src/Persistence/Initialization/Properties/PlugInResources.zh-CN.resx` | 22 | 334 / 334（100%） |
| `src/Interfaces/Properties/ModelResources.zh-CN.resx` | 0 | 147 / 147（100%） |
| `src/Web/Map/Properties/Resources.zh-CN.resx` | 22 | 27 / 27（100%） |
| `src/Web/Shared/Properties/Resources.zh-CN.resx` | 37 | 230 / 230（100%） |
| `src/Web/AdminPanel/Properties/Resources.zh-CN.resx` | 438 | 1385 / 1385（100%） |
| `src/DataModel/Properties/ModelResources.zh-CN.resx` | 208 | 2450 / 2301（缺失 0） |
| `src/Discord/Properties/Resources.zh-CN.resx` | 140（新建） | 140 / 140（100%） |

---

## 五、简体中文名称与 UTF-8 协议说明

OpenMU 与现代客户端（如 `mu-client-zh` / `MuMain`）在网络包中均已使用 UTF-8 编码，但标准 Season 6 固定宽度封包字段字节上限不可随意改动：

- **角色名**：固定 **10 字节** UTF-8
  - 1 个简体汉字占 3 字节，因此最多支持 **3 个汉字**（9 字节），或 **2 个汉字 + 4 位英文/数字**（10 字节），或 **3~10 位纯英文/数字**。
  - 若从客户端输入 4 个汉字（12 字节），封包截断会产生 `\uFFFD`，服务端现已直接拦截并拒绝创建，避免脏数据入库。
- **战盟名**：固定 **8 字节** UTF-8
  - 最多支持 **2 个汉字**（6 字节），或中英文混排 ≤ 8 字节。
- **账号语言代码 (`LanguageIsoCode`)**：
  - 数据库列保持上游 `varchar(3)` 不变（避免 schema 冲突）；
  - 通过 `ChineseLocalizationSupport.ResolvePlayerCulture` 将 `"zh"`（`/language zh-CN` 保存后的两字母代码）与 `"zh-CN"` 均解析为具体的 `CultureInfo("zh-CN")`，彻底解决 `.NET ResourceManager` 无法从 `"zh"` 自动落到 `zh-CN.resx` 的问题。
  - 已有数据库若想将默认账号切换为简体中文，可执行：
    ```sql
    UPDATE data."Account" SET "LanguageIsoCode" = 'zh' WHERE "LanguageIsoCode" = 'en';
    ```

---

## 六、关于 Buff 时长与 X 店 7 天 / 30 天商品

- **已解决**：`MagicEffect` 支持任意超过 24.85 天的持续时间（30 天 / 365 天均可稳定计时）。
- **已解决**：17 种消耗品 Buff（9 卷轴 + 3 樱花 + 5 南瓜灯）默认 `StopByDeath = false`，且所有 `StopByDeath = false && SendDuration = true` 的消耗品 Buff 在下线、换线、重启/周期存档后均可保留 UTC 过期时间并在重登时恢复剩余时长与属性。
- **已解决**：通过 `ConsumableBuffProductDelivery` 支持 X 店同一消耗品 Buff 配置真单次 7 天（`604800s`）/ 30 天（`2592000s`）规格，领取后直接按商品 `Duration` 激活并持久化（同类叠加续期、同 `SubType` 异类替换），无需改动全局 `ItemDefinition` 或占用背包格子。

---

## 七、合并上游更新标准流程（SOP）

### 1. 拉取并变基 / 合并

```bash
git fetch upstream
git checkout master
git checkout -b sync/upstream-YYYYMMDD
git merge upstream/master   # 推荐 merge（若习惯线性历史可用 rebase）
```

> 若出现冲突，优先检查：
> - `src/Persistence/EntityFramework/CompiledModels/**` 与 `Migrations/EntityDataContextModelSnapshot.cs`：**不要手动解冲突**，先按上游保留再重新生成。
> - `src/Persistence/EntityFramework/Model/*.Generated.cs` 与 `BasicModel/*.Generated.cs`：构建时由 `SourceGenerator` 自动覆盖。
> - `.zh-CN.resx`：保留双方新增 key，不要覆盖上游修正过的既有译文。

### 2. 重新生成 EF 迁移（仅当本分支迁移被上游新迁移插入时）与编译模型

```bash
# 1) 确保已安装 dotnet-ef（版本与项目 EF Core 保持一致）
dotnet tool install --global dotnet-ef --version 10.0.2

# 2) 先正常构建以触发 SourceGenerator
dotnet build src/Persistence/EntityFramework.DesignTime -c Release

# 3) （仅在新增或重排迁移后需要）删除旧的 AddCharacterActiveEffects 迁移并用 dotnet ef 重新生成
# cd src/Persistence/EntityFramework
# dotnet ef migrations add AddCharacterActiveEffects --context EntityDataContext --startup-project ../EntityFramework.DesignTime --no-build --configuration Release

# 4) 重新生成 3 个核心编译模型（按 CompiledModels/Readme.md）
cd src/Persistence/EntityFramework
dotnet ef dbcontext optimize --no-build --configuration Release --project . --startup-project ../EntityFramework.DesignTime --context EntityDataContext --output-dir CompiledModels/EntityDataContext --namespace MUnique.OpenMU.Persistence.EntityFramework.CompiledModels.ForEntityDataContext
dotnet ef dbcontext optimize --no-build --configuration Release --project . --startup-project ../EntityFramework.DesignTime --context AccountContext --output-dir CompiledModels/AccountContext --namespace MUnique.OpenMU.Persistence.EntityFramework.CompiledModels.ForAccountContext
dotnet ef dbcontext optimize --no-build --configuration Release --project . --startup-project ../EntityFramework.DesignTime --context TradeContext --output-dir CompiledModels/TradeContext --namespace MUnique.OpenMU.Persistence.EntityFramework.CompiledModels.ForTradeContext
```

### 3. 回归验证

```bash
git grep "OpenMU-YANG:"
dotnet test tests/MUnique.OpenMU.Tests --filter "FullyQualifiedName~MagicEffectTimerTests|FullyQualifiedName~ActiveEffectPersistenceTests|FullyQualifiedName~ConsumableBuffProductDeliveryTests|FullyQualifiedName~ChineseLocalizationSupportTests|FullyQualifiedName~AdminZhCnOverlayTests|FullyQualifiedName~CompiledModelTests|FullyQualifiedName~GameConfigurationLoaderGeneratorTest|FullyQualifiedName~ChangeLanguageChatCommandPlugInTest|FullyQualifiedName~CharacterInitializationTest|FullyQualifiedName~BuffItemConsumptionTest"
dotnet test tests/MUnique.OpenMU.Persistence.Initialization.Tests --filter "FullyQualifiedName~BuffItemsDataTest"
dotnet test tests/MUnique.OpenMU.Web.Tests --filter "FullyQualifiedName~TranslationCoverageTests|FullyQualifiedName~TranslatedResourcesTests|FullyQualifiedName~AdminZhCnOverlayWebTests"
```

### 4. 部署到既有生产数据库时的注意事项

1. **生产服务器唯一路径约定**：服务端源码根目录固定为 **`/opt/mu`**（`origin` 指向 `jimmieyangcsjs/OpenMU-YANG.git`），Docker 构建目录（Build Context）固定为 **`/opt/mu/src`**（保留 `/opt/mu/patches` 给客户端登录器补丁只读挂载，**切勿删除**）：
   ```bash
   cd /opt/mu && git remote -v && git pull origin master && docker build -f /opt/mu/src/Startup/Dockerfile -t openmu-local:latest /opt/mu/src
   ```
2. 备份 PostgreSQL 数据库后再启动/重建新版 `openmu-server` 容器（启动时会自动执行 `AddCharacterActiveEffects` 建表迁移）。
3. 进入管理后台 → **更新（Updates）**，按需勾选并应用：
   - **保留死亡后的卷轴/樱花/南瓜灯 Buff**（`DisableConsumableBuffStopByDeathUpdatePlugIn`）
   - **启用简体中文角色名支持**（`EnableChineseCharacterNamesUpdatePlugIn`）
4. 已有数据库里已落库的定期任务插件（血色城堡 / 赤色要塞 / 恶魔广场 / 幻影寺院 / 坎特鲁 / 欢乐时光）的公告文本在管理后台插件配置中直接改成中文或 `英文||zh-CN=中文` 即可生效。
