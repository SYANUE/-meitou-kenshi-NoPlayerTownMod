# NoPlayerTown（建筑不建镇）

把 FCS 里 BUILDING 记录的 `creates player town` 一栏，在**运行时**全部当作 `false`。
不修改任何数据文件、存档或模组配置；关掉开关就回到原版。

## 它做什么

原版里这一栏有三个作用，本模组覆盖前两个、并在 0.28.0 上重新接好第三个：

1. 放置校验：`true` 的建筑必须离 NPC 城镇足够远；
2. 放下建筑后，是否生成「你的前哨」（玩家城镇）；
3. 废墟/无主建筑里能否建造（`false` 的建筑可以）。

所以开启后：**新建建筑不会生成前哨，也可以贴着城镇建造，还能在废墟里建**。

实现上不碰数据，而是在三个判定点前挂 Harmony 前缀，只在**这一次调用**里把建筑的 `creates player town` 换成 `false`：

| 补丁 | 作用 |
|---|---|
| `PlacementRules.TownBlock` | 放置校验（拖影预览和实际放置都走它） |
| `PlacementRules.MayBuildIn` | 废墟 / 无主建筑内可建 |
| `ConstructionSystem.TownFor` | 建前哨 |

## 设置（设置 → 模组 → NoPlayerTown）

| 项 | 说明 |
|---|---|
| No building makes a player town | 开：全部按 `false` 处理；关：游戏原始值（默认开） |
| Excluded building names (; separated) | 名称命中的建筑保持原样；用 `;` `,` `|` 或中文 `；` `，` `｜` 分隔；大小写不敏感；匹配"游戏显示名 / FCS 英文名 / 记录 ID"的**子串** |
| Write the building report to the log | 把统计写进 `versions\<版本>\log.txt` |
| Log placement checks | 勾上后，每次放置规则检查一个建筑就写一行（含真实记录 ID），用来查黑名单名字有没有覆盖到 |

改动**立即生效**（放置校验、建前哨、拖影预览都读实时设置），不需要重载存档。

## 兼容性

- **Meitou 0.27.x 与 0.28.0 同一个 DLL 通用**：0.28.0 的 `ConstructionSystem.TownFor` 从
  `(World, BuildSite, BuildingBuildData, Vector3)` 变成 `(World, BuildSite, BuildingBuildData, Vector3, Int32, PlayerSeat)`，
  模组不再假设参数个数，而是按「`BuildingBuildData` 是第几个参数」查找，并选对应的前缀（`__0`…`__5`）。
  日志会写出实际接上的位置，例如 `patched ConstructionSystem.TownFor (building argument #2)`。
- 目标方法找不到时只写一行 `patch unavailable: ...` 并降级，不会让游戏进不去。
- **墙**：0.28.0（以及更早版本）另有一遍 `TownForWalls`，把没有城镇的墙并进最近的城镇，没有就**新建前哨**；它不读
  `creates player town`，所以只放墙时仍可能出前哨——这是原版行为，本模组不处理。
- 不吃任何前置、不改记录、不改存档、不碰 navmesh 缓存键。

## 安装

1. 整个 `NoPlayerTown` 文件夹放进 `Kenshi\mods\`（含 `NoPlayerTown.dll`、`meitou.json`、`NoPlayerTown.mod`、`locale`）。
2. 在启动器里勾选；如果用预设，记得把勾选存进预设（启动器会按预设重写 `data\mods.cfg`）。
3. 进游戏后日志里应有：

```
noplayertown: ready: ... building records, ... with 'creates player town' = true, switch on, 0 excluded
noplayertown: patched PlacementRules.TownBlock
noplayertown: patched PlacementRules.MayBuildIn
noplayertown: patched ConstructionSystem.TownFor (building argument #2)
```

卸载：删掉文件夹、在启动器里取消勾选。无任何残留。

## 日志核对

每次改设置都会写一行，可直接核对名字有没有命中：

```
noplayertown: settings: switch on, 2 name(s) typed, 3 building(s) excluded: 42167-gamedata.base '炼铁机' | ...
```

勾上 `Log placement checks` 后，每次判定写一行：

```
noplayertown: placement TownBlock: '4092-TwoStorey.mod' '小棚屋' creates=True -> as-no-town-maker=True
```

## 从源码构建

需要 .NET 11 SDK。引用本机安装的 Meitou 程序集（`Private=false`，不把游戏 DLL 打进模组）：

```powershell
dotnet build .\NoPlayerTown.csproj -c Release -p:MeitouDir="<Meitou>\versions\0.28.0"
```

`build.ps1` 会读 `%LOCALAPPDATA%\Meitou\launcher.json` 自动找版本目录，构建、暂存并安装到 `Kenshi\mods\NoPlayerTown`。

## 版本

- `0.1.1` — 适配 **Meitou 0.28.0**：`ConstructionSystem.TownFor` 多了 `faction` 与 `seat` 参数，改为按参数位置查找并选前缀；三个判定点全部恢复。
- `0.1.0` — 首个发布版，对应 MeitouClient `0.27.1-nightly.20261211.2`。
