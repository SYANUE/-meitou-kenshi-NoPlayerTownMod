# NoPlayerTown（建筑不建镇）· Meitou 代码模组

把 FCS 里 BUILDING 记录的 `creates player town` 一栏，在**运行时**全部当作 `false`。
**不修改任何数据文件、存档或模组配置**；关掉开关就回到原版。

> Download: see the `Releases` page for `NoPlayerTown-v0.1.0.zip` (unzip into `Kenshi\mods\`).
> Requires **MeitouClient ≥ 0.27.1**.

## 它做什么

原版里这一栏有两个作用，本模组两处都覆盖：

1. 放下建筑后，是否生成「你的前哨」（玩家城镇）→ 阻止；
2. 放置校验：带这一栏的建筑必须离城镇足够远 → 允许贴着城镇建造。

实现上不碰数据，而是挂在三个判定点前面（Harmony prefix），只在**这一次调用**里把建筑的 `creates player town` 换成 `false`：

| 补丁 | 作用 |
|---|---|
| `PlacementRules.TownBlock` | 放置校验（拖影预览和实际放置都走它） |
| `PlacementRules.MayBuildIn` | 废墟 / 无主建筑内可建 |
| `ConstructionSystem.TownFor` | 建前哨 |

因此**改设置立即生效**，不需要重载存档；数据、存档、navmesh 缓存都没有任何改动。

## 设置（设置 → 模组 → NoPlayerTown）

| 项 | 说明 |
|---|---|
| No building makes a player town | 开：全部按 `false` 处理；关：游戏原始值（默认开） |
| Excluded building names (; separated) | **排除名单**：名称命中的建筑保持原值（会照旧建镇）。分隔符 `;` `,` `|` 或中文 `；` `，` `｜`；忽略大小写；忽略全角/半角与空格差异；匹配"显示名 / FCS 英文名 / 记录 ID"的**子串** |
| Log placement checks | 每个被放置规则检查的建筑写一行日志（含记录 ID），用来查名字填错没有 |
| Write the building report to the log | 把统计和被排除的 ID 写进 `versions\<版本>\log.txt` |

日志里每次改设置都会写一行，可直接核对命中：

```
noplayertown: settings: switch on, 2 name(s) typed, 3 building(s) excluded: 42167-gamedata.base '炼铁机' | ...
```

## 安装

1. 把 `NoPlayerTown` 文件夹放进 `Kenshi\mods\`（整个文件夹，含 `NoPlayerTown.dll`、`meitou.json`、`NoPlayerTown.mod`、`locale`）。
2. 在 Meitou Launcher 里勾选它；如果用预设，记得把勾选保存进预设（启动器会按预设重写 `data\mods.cfg`）。
3. 进游戏，看日志有 `ready: ... building records` 和三条 `patched` 即可。

卸载：删掉文件夹、在启动器里取消勾选。无任何残留。

## 从源码构建

需要 .NET 11 SDK。引用的是本机安装的 Meitou 程序集（`Private=false`，绝不把游戏 DLL 打包进模组）：

```powershell
dotnet build .\NoPlayerTown.csproj -c Release -p:MeitouDir="<Meitou>\versions\0.27.1-nightly.20261211.2"
```

`build.ps1` 会读 `%LOCALAPPDATA%\Meitou\launcher.json` 自动找版本目录，构建、暂存并安装到 `Kenshi\mods\NoPlayerTown`：

```powershell
.\build.ps1            # 构建 + 安装 + 在 mods.cfg 里启用
.\build.ps1 -NoInstall # 只构建
```

## 已知行为（设计如此）

- 只影响**之后新建**的建筑；存档里已经存在的玩家前哨不会被删除。
- 开启后建筑可以贴着 NPC 城镇建造，也能在废墟里建造——这是这一栏为 `false` 的原版语义。
- 关闭开关后，建造判定立刻恢复；建造菜单/拖影的缓存由游戏每宿主缓存一次，读档后刷新。
- 黑名单是子串匹配：填 `House` 会排掉所有名字含 House 的建筑；用 `Write the building report` 或日志核对命中项。

## 兼容性

- 不改记录、不改存档、不进 navmesh 缓存键；与数据模组和别的代码模组共存，加载顺序无关。
- 目标方法找不到（未来 Meitou 改名/搬家）时记一行 `patch unavailable` 并降级，不会让游戏进不去。

## 版本

- `0.1.0` — 首个发布版，对应 MeitouClient `0.27.1-nightly.20261211.2`（`gameVersion: >=0.27.1`，无上限）。
