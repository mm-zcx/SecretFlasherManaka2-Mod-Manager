# DLL 夹具

带插件的用例里的 `hello.dll` / `other.dll` 是**真实编译**的最小 BepInEx 6 IL2CPP 插件（不是以前的伪造字节），
用本仓库 MIT 源码（examples/plugin-hello/src/）改常量编译而来，仅引用游戏自带程序集，不含任何游戏资产。

- 夹具 A：AssemblyName `hello`，`[BepInPlugin("com.example.hello", "SFM2 Hello", "1.0.0")]`
- 夹具 B：AssemblyName `other`，`[BepInPlugin("com.example.other", "Other", "1.0.0")]`

源码在 `src/`（共用 `Sfm2HelloMod.csproj` + 两份 `Plugin.cs`），`build.ps1` 一条命令重建两个 DLL 并拷贝到各用例目录：

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -GameDir "D:/AppPath/sfm2-prototypes/launcher/game/SecretFlasherManaka v1.1.3"
```

构建在临时目录（仓库外）进行，bin/obj 不会入库。

当前 DLL（2026-12-08，net6.0 Release）：

| 文件 | 大小 | SHA-256 |
|---|---|---|
| hello.dll（12 处拷贝） | 5632 字节 | `b1321ac0f3ce7083e20b2f0c0d6e4d7647de563523783c80d61dd3af9033cd5e` |
| other.dll（2 处拷贝） | 5632 字节 | `ba7386d7683ad713b459347823d1fb586b414a4f95b1d1c266ea16f6a0b12dac` |
