# 2026-12-27 版本更新记录（`OpenMU-YANG`）

本文归档自上游 `MUnique/OpenMU`（`c61042b3`）分叉以来的全部 2026-12-27 核心更新与验证结果。详细修改触点与上游同步流程见 [UPSTREAM_SYNC.md](UPSTREAM_SYNC.md)。

---

## 提交时间线（`c61042b3..532e90c0`）

| 提交 | 内容摘要 |
| :--- | :--- |
| `8328b3c8` | 建立 `OpenMU-YANG` README、归档 `docs/UPSTREAM_README.md`、编写 `docs/UPSTREAM_SYNC.md` 上游合并 SOP |
| `85ecab1f` | 补齐服务端 / 管理后台 / DataModel / Discord 全部 **10 个 `.zh-CN.resx`**（共 1,713 条，0 缺失，含新建 `Discord/Properties/Resources.zh-CN.resx`）与 6 个定期活动 `\|\|zh-CN=...` 双语默认公告 |
| `c67acbc9` | 解除 `MagicEffect` 24.85 天（32 位毫秒）定时器上限改为分段重装；新增独立聚合根表 `data."CharacterActiveEffect"` 与 EF 迁移/编译模型实现消耗品 Buff 跨下线/换线/重启持久化；9 种卷轴、3 种樱花、5 种南瓜灯默认 `StopByDeath = false`（附幂等更新插件）；支持简体中文角色/战盟名及 `zh` → `zh-CN` 文化解析（附幂等更新插件） |
| `9dce800f` | 新增 `ConsumableBuffProductDelivery`，支持 X 店限时消耗品 Buff（印章/卷轴/光环/樱花/南瓜灯等）按商品 `Duration`（如真单次 **7 天 / 30 天**）直接激活并经由 `SaveProgressAsync()` 统一持久化（同类叠加续期、同 `SubType` 异类替换） |
| `532e90c0` | 新增 `ActiveEffectPersistence.ResendActiveEffectsAsync`，在 `PlayerMapTransitions` 的复活与切图就绪点重发存活可见 Buff，修复 MuMain `CreateCharacterPointer` 清空 `m_BuffMap` 导致印章/卷轴/光环死亡复活或切图后客户端图标消失 |

---

## 关键验证结果

- `MUnique.OpenMU.Tests`：
  - `MagicEffectTimerTests` / `ActiveEffectPersistenceTests` / `ChineseLocalizationSupportTests` / 既有编译模型与语言命令回归：**102/102 通过**
  - `ConsumableBuffProductDeliveryTests` / `ActiveEffectPersistenceTests` / `MagicEffectTimerTests` / `CashShop*`：**73/73 通过**
  - `532e90c0` 死亡复活/切图重发回归（`ActiveEffectPersistenceTests`、`ConsumableBuffProductDeliveryTests`、`MagicEffectTimerTests`、`MagicEffectsListUpdateTests`、`RespawnCoordinatorTests`、`DuelRoomRespawnTests`、`CashShopProductDeliveryTest`、`DeActivateMagicEffectExtendedPlugInTests`）：**78/78 通过**（常量排序微调后 `ActiveEffectPersistenceTests` **6/6 通过**）
- `MUnique.OpenMU.Persistence.Initialization.Tests`（`BuffItemsDataTest`）：**6/6 通过**
- `MUnique.OpenMU.Web.Tests`（`TranslationCoverageTests` / `TranslatedResourcesTests`）：**17/17 通过**

---

## 配套公益单币制（GP）X 店运维变更说明（数据库侧配置）

搭配客户端 [`mu-client-zh`](https://github.com/jimmieyangcsjs/mu-client-zh) `v1.0.4+`（`v1.0.5` 起界面货币名称统一显示为 `小霸王币`）已同步落地以下数据库配置（不侵入源码默认种子数据）：

- **单币制**：清空/下架所有 W币(C)/(P) 与洗点果实礼包，仅上架 **98 个哥布林点数（GP）礼包 / 130 个价格选项**（`PackageSequence 9001..9098`），全商品 `IsGiftable = true`。
- **真单次 7天/30天 Buff**：26 个消耗品 Buff 提供 `604800s` / `2592000s` 双规格，配合 `ConsumableBuffProductDelivery` 直发持久化。
- **255 瓶精华药水**：`14/70`、`14/71`、`14/94`、`14/133` 的 `Durability` 设为 `255`，按 255 瓶/组上架。
- **卓越全属性掉落**：昆顿 `+1~+5` 与金/银箱共 7 个掉落组设为 `ExcellentOptionsMaximumOptionsPerItem = 6`、`ExcellentOptionsAddChance = 0.70`。
- **挂机送点数**：启用 `GoblinPointsForPlayTimePlugIn`（每小时 `30 GP`，仅真实在线，`IncludeOfflineLeveling = false`）。

---

## 重要运维提醒

- **角色名 10 字节 UTF-8 硬限制**：Season 6 `CharacterListExtended` 封包中角色名固定 **10 字节 UTF-8**（最多 3 个汉字，或 2 个汉字 + 4 位英文/数字）。客户端 `mu-client-zh v1.0.3+` 与服务端创建流程已拦截超长输入，但**请勿在管理后台手动写入 > 10 字节的角色名**，否则该账号拉取角色列表时会抛出 `ArgumentException`。
- **部署上线**：服务端构建目录固定为 `/opt/OpenMU-YANG`（勿在指向官方上游的 `/opt/mu` 执行构建，并保留 `/opt/mu/patches` 给登录器补丁挂载）。每次更新执行：
  ```bash
  cd /opt/OpenMU-YANG && git remote -v && git pull origin master && docker build -f src/Startup/Dockerfile -t openmu-local:latest src
  ```
  并在 Portainer 对 `openmu-server` 执行 `Recreate`（同时会刷新缓存的数据库配置）。
