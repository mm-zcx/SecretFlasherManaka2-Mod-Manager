# 示例：插件包 Hello Mod

参考插件，证明按 mod 规范 v1 打包的 BepInEx 插件能在游戏里加载并运行。**已在游戏 1.1.3 + BepInEx 6.0.0-be.793 上验证**（票 #5）：日志出现 `Loading [SFM2 Hello Mod 0.1.0]` 与 `SFM2 Hello Mod is running in scene 'Title'`，且插件目录是通过目录联接（junction）接进游戏的。

## 包的形状

```
plugin-hello/
├─ mod.json
├─ README.md
└─ plugins/
   └─ Sfm2HelloMod/
      └─ Sfm2HelloMod.dll   ← 构建产物，不入库
```

## 怎么构建

源码在 `src/`。它直接引用**已改装副本**里 BepInEx 自带的程序集和 interop（`BepInEx/core/*.dll`、`BepInEx/interop/*.dll`），不需要 NuGet 包；需要 .NET SDK 6 或更高。

```bash
dotnet build src/Sfm2HelloMod.csproj -c Release -p:GameDir="D:/Games/SecretFlasherManaka"
# 产物：src/bin/Release/net6.0/Sfm2HelloMod.dll → 复制到 plugins/Sfm2HelloMod/
```

`GameDir` 是游戏目录（里面要有 `BepInEx/interop`，它是 BepInEx 首次运行时生成的）。

## 部署

启动器把本包的 `plugins/` 目录联接到 `<游戏目录>/BepInEx/plugins/mm-zcx.sfm2-hellomod`，不拷贝。手工验证时等价于：

```
mklink /J "<游戏目录>\BepInEx\plugins\mm-zcx.sfm2-hellomod" "<本包>\plugins"
```
