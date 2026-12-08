# DLL 夹具

带插件的用例里的 `hello.dll` / `other.dll` / `depends-soft.dll` 是**真实编译**的最小 BepInEx 6 IL2CPP 插件（不是以前的伪造字节），
用本仓库 MIT 源码（examples/plugin-hello/src/）改常量编译而来，仅引用游戏自带程序集，不含任何游戏资产。

- 夹具 A：AssemblyName `hello`，`[BepInPlugin("com.example.hello", "SFM2 Hello", "1.0.0")]`
- 夹具 B：AssemblyName `other`，`[BepInPlugin("com.example.other", "Other", "1.0.0")]`
- 夹具 C：AssemblyName `depends-soft`，`[BepInPlugin("com.example.depends-soft", "SFM2 Depends Soft", "1.0.0")]` +
  `[BepInDependency("com.example.hello", BepInDependency.DependencyFlags.SoftDependency)]`（对夹具 A 的**软依赖**；
  游戏自带的 BepInEx.Core 6.0.0.0 只有 `(guid, flags)` 与 `(guid, minimumVersion)` 两个构造函数、`Flags` 的 setter 不是 public，
  所以软依赖带不了版本下限。只用于 `valid/warn-plugin-dll-dep-undeclared`。）

源码在 `src/`（共用 `Sfm2HelloMod.csproj` + 三份 `Plugin.cs`），`build.ps1` 一条命令重建三个 DLL 并拷贝到各用例目录：

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1 -GameDir "D:/AppPath/sfm2-prototypes/launcher/game/SecretFlasherManaka v1.1.3"
```

构建在临时目录（仓库外）进行，bin/obj 不会入库。csproj 里的 `<AssemblyName>` 只对 hello 是对的，`build.ps1` 在命令行用
`-p:AssemblyName=<名字>` 逐个覆盖（2026-12-08 实跑修正：原脚本按共用 csproj 构建 other，产物是 hello.dll，读不到 other.dll）。

当前 DLL（net6.0 Release；hello / other 于 2026-12-08 构建，depends-soft 于 2026-12-09 重建）：

| 文件 | 大小 | SHA-256 |
|---|---|---|
| hello.dll（14 处拷贝） | 5632 字节 | `b1321ac0f3ce7083e20b2f0c0d6e4d7647de563523783c80d61dd3af9033cd5e` |
| other.dll（2 处拷贝） | 5632 字节 | `ba7386d7683ad713b459347823d1fb586b414a4f95b1d1c266ea16f6a0b12dac` |
| depends-soft.dll（1 处拷贝） | 4608 字节 | `66281c5135827b46e2a3ccbc1d073e8b38f5331f8c77201337b155ed679d1049` |

SHA-256 是入库这份字节的指纹：.NET DLL 的调试目录里嵌着 PDB 路径与 PDB ID，换一个目录重建哈希就会变。
2026-12-09 在同一目录实测：源码未动，重建后哈希不变；只改 Plugin.cs 里一行注释（码改名）再重建，哈希就变——
新旧相差 72 个字节，都落在 PE 时间戳、调试目录（PDB 标识）、元数据 GUID 堆这类由源码推出来的位置；
方法体没有逐字节比对，dllinfo 读出的插件信息与依赖和重建前一致。入库的是重建后的这一份。
depends-soft.dll 在 `D:\AppPath\sfm2-prototypes\fixtures-build\depends-soft\` 构建：

```powershell
dotnet build Sfm2HelloMod.csproj -c Release "-p:GameDir=D:/AppPath/sfm2-prototypes/launcher/game/SecretFlasherManaka v1.1.3" "-p:AssemblyName=depends-soft"
```

## 夹具 C 的实测（2026-12-09 复测重建后的 DLL，启动器原型 dllinfo；首测 2026-12-08）

```text
> D:\AppPath\sfm2-prototypes\launcher\build\sfm2-launcher.exe dllinfo "D:\Code\DSH\SecretFlasherManaka2-Mod-Manager\schemas\mod-json\cases\valid\warn-plugin-dll-dep-undeclared\plugins\depends-soft\depends-soft.dll"
[信息] DLLINFO path=…\plugins\depends-soft\depends-soft.dll assembly=depends-soft asmVersion=0.1.0.0
[信息] ATTR_TYPES count=AssemblyCompanyAttributex1,AssemblyConfigurationAttributex1,AssemblyFileVersionAttributex1,AssemblyInformationalVersionAttributex1,AssemblyProductAttributex1,AssemblyTitleAttributex1,BepInDependencyx1,BepInPluginx1,CompilationRelaxationsAttributex1,DebuggableAttributex1,RuntimeCompatibilityAttributex1,TargetFrameworkAttributex1
[OK] PLUGIN guid=com.example.depends-soft name=SFM2 Depends Soft version=1.0.0 type=Sfm2HelloMod.Plugin
[信息] DEPENDS_ON guid=com.example.hello minVersion=- soft=yes flags=2
RESULT: OK
```

`DEPENDS_ON guid=com.example.hello` 证明依赖属性进了 DLL 元数据；`flags=2` 按 BepInEx 的 `DependencyFlags` 枚举就是 `SoftDependency`
（反射游戏自带 BepInEx.Core.dll 实测：HardDependency = 1，SoftDependency = 2）。
2026-12-08 首测时启动器原型行首打印的是 `soft=no`，与 `flags=2` 矛盾，已报告给启动器一侧；启动器修正后，2026-12-09 复测为 `soft=yes`。
Python 校验器对同一文件只做字节扫描，给出 `ok=true` + `W_PLUGIN_DLL_DEP_UNDECLARED`（见该用例的 cases.json 期望；2026-12-09 对重建后的 DLL 复测，结果相同）。
同一份源码去掉 `[BepInDependency]` 那一行构建出的 DLL（仓库外 `fixtures-build/depends-soft-nodep/`）：dllinfo 没有 DEPENDS_ON 行，
校验器也不发这条警告——先加用例时的红步用的就是它。
