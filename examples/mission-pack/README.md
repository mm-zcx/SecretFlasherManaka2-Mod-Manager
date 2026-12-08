# 示例：任务内容包

结构示例，演示「只有内容、没有插件」的包怎么写 `mod.json`。**尚未进游戏验证**——进游戏验证在 skill 原型（票 #19）里做，届时会换成已验证的任务。

## 包的形状

```
mission-pack/
├─ mod.json
├─ README.md
└─ missions/
   └─ park-visit.json      ← Custom Missions 1.x 格式的任务
```

## 要点

- `content` 里一条：类型 `mission`、格式 `custom-missions-v1`、包内路径、名字 `park-visit`。
- 部署 = 启动器把 `missions/park-visit.json` 链接到 `<游戏目录>/CustomMissions/park-visit.json`（单文件内容用文件符号链接；目录内容用目录联接）。
- 声明了 `custom-missions-v1` 就等于硬依赖 Custom Missions 1.x（GUID `SFM_custom_mission`），不必再写进 `depends`；这里显式写版本范围只是为了演示写法。
- `saveRisk: true`：任务包停用后，存档里的任务进度可能对不上。

## 任务文件本身

字段来自插件自带的 `CustomMissions/readme.txt`：`zones`（区域，这里是覆盖整个 Park 舞台的大球）+ `checkpoints`（检查点：在区域内满足条件持续 10 秒）。`HeartRate>=1` 是一个几乎恒成立的条件，用来表达「站够时间即可」。坐标与条件是否合适，以进游戏（F9 调试）为准。示例里的坐标是占位值，校验器会出占位坐标警告（`W_COORD_PLACEHOLDER`）。
