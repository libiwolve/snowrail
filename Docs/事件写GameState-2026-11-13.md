# 事件写 GameState：char.* 数值（公开版，2026-11-13）

> 本文是仓库内可推送的摘要；更细的本地草稿在 `Docs/CleverXiaobai/`（不随仓库）。
> 实现已提交：`c33aa58 事件改为写角色数值：默认玩家 + char.* 效果通道`。

## 1. 能写什么

事件只能通过 effect 写**玩家当前操控角色**的 5 个数值：

| 目标 key | 字段 | 区间 |
|---|---|---|
| `char.health` | 生命 | 0–100 |
| `char.satiety` | 饱食度 | 0–100 |
| `char.hydration` | 水分 | 0–100 |
| `char.bodyTemperature` | 体温（℃） | 0–40 |
| `char.spirit` | 精神 | 0–100 |

- 作用对象固定是 `GameState.ControlledCharacter`，不能指定别人；
- `op` 只支持 `set`（默认）和 `add`，不支持 `mul` / `clamp`；
- `value` 必须是整数（体温也是整数）；写入后按区间夹取；
- 写入完统一发 `GameEvents.CharacterChanged`；生命/体温归零发 `CharacterDied`。

## 2. 不能写什么

- `world.*`（时刻 / 天数 / 室外温度 / 天气）——由时钟与天气系统自己推进；
- `char.coldResistance`——装备/体质层面，等有需求再加；
- 任意其它 `char.*` 字段——校验器会报错。

## 3. JSON 写法

```json
{
  "onEnter": [
    { "set": "char.satiety", "op": "add", "value": -10 },
    { "set": "char.bodyTemperature", "op": "add", "value": -2,
      "when": "char.bodyTemperature > 30" }
  ],
  "onResolve": [
    { "set": "char.spirit", "value": 60 }
  ],
  "exits": [
    { "to": 3, "onTake": [{ "set": "char.health", "op": "add", "value": -5 }] }
  ]
}
```

- `when` 省略 = 无条件；
- 多个 effect 按数组顺序执行，后写覆盖前写；
- `onEnter` / `onResolve` / `onTake` 三个执行点保持不变。

## 4. 校验与错误

`EventStoryValidator` 会拦：

- 不认识的 key / op；
- `char.*` 的 value 不是整数；
- `world.*` 或未支持字段；
- effect 结构缺失。

运行期 `EventSystem.ApplyToGameState` 还会再兜一层：字段 / op / value 不合法时打 Warning 并跳过，不中断整条事件。

## 5. 实现位置

| 文件 | 作用 |
|---|---|
| `Project/snowrail/Assets/Scripts/Events/Rules/EventStateTargets.cs` | `char.*` 白名单、op/value 解析、字段描述 |
| `Project/snowrail/Assets/Scripts/Events/Model/EventEffect.cs` | `Key` / `Op` / `Value` / `Condition` |
| `Project/snowrail/Assets/Scripts/Events/Loading/EventStoryLoader.cs` | 读取 effect（含 `op`） |
| `Project/snowrail/Assets/Scripts/Events/Loading/EventStoryValidator.cs` | 载入期校验 |
| `Project/snowrail/Assets/Scripts/Events/EventSystem.cs` | `ApplyToGameState` / `NotifyCharacterChanged` |
| `Project/snowrail/Assets/Scripts/Core/GameState.cs` | 数值上下界（`MaxStatValue` / `MaxBodyTemperature` 等） |
| `Project/snowrail/Assets/Scripts/Utils/StatGuard.cs` | `Clamp` 等边界工具 |

## 6. 边界

- 事件不负责“死之后怎么办”：只写数值、发死亡事件，后续由其它系统处理；
- `story.*` / `module.*` 的 `set` **不会自动创建变量**：必须先在 `varsInt` / `varsStr` 声明；未声明载入 Error，运行期 Warn + 跳过；
- 事件不直接改时间和天气；事件耗时走普通 buffer（`module.*` / `story.*` 的 int）+ `applyTime`（见 `Docs/时间推进双模式-2026-11-13.md`），不要写 `world.*`。
