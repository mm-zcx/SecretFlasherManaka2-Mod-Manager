# 占位：插件工程模板（本原型期不实现）

- 本原型期**不生成插件 DLL**。用户要"写一个插件 / 新功能"时，说明这超出本 skill 的能力，需要：.NET 6 SDK、已改装游戏副本上的 `BepInEx/interop` 目录、一个参考工程，并且要走"编译 + 进游戏看日志"的回路，另立工作项。
- 工程要点（给接手的人）：`Sfm2Mod.csproj`（目标 net6.0，引用 interop 目录里的 BepInEx.Core / BepInEx.Unity.IL2CPP / UnityEngine.* 等，`Private=false`）+ `Plugin.cs`（`[BepInPlugin(Guid, Name, Version)]`，依赖写 `[BepInDependency]`）。插件装进包里时走 mod.json 的 `plugins` 条目（path / guid / version，校验器会与 DLL 字节核对）。

## 维护者备注（生成时不读）

仓库里的最小参考工程：`examples/plugin-hello/`（README、mod.json、src/Plugin.cs、src/Sfm2HelloMod.csproj）——skill 运行时**不得依赖它**。工作流资料：`docs/research/il2cpp-plugin-workflow.md`、`docs/research/function-plugin-packages.md`；模板清单见 `docs/specs/skill-toolchain-v1.md` §9。
