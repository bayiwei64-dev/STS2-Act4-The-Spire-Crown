# 从源码构建 · Build from source

[English](#english)

以下命令在仓库根目录的 PowerShell 中运行。需要 .NET 9 SDK、《杀戮尖塔 2》`public-beta v0.115.0` 和本地已安装的「第四幕：塔冠」1.0.10 或 1.0.11。

1. 将 `$mod` 设为已有发行版的 DLL 路径，`$game` 设为游戏目录。
2. 首次构建或从旧版升级时运行 `PrepareAssets`。它只读取这份模组 DLL 中的 27 项美术和音频资源，暂存在被 Git 忽略的 `obj/HeartLabAssets/`，不会执行该 DLL。删除 `obj/` 后需重新运行。
3. 修改代码后只需重新执行 `dotnet build`。游戏装在其他位置时也可直接通过 `-p:DataDir=...` 指定含三个依赖 DLL 的目录。

```powershell
$game = 'C:\Program Files (x86)\Steam\steamapps\common\Slay the Spire 2'
$mod = Read-Host 'Path to the installed HeartLab.dll'
dotnet run --project tools/PrepareAssets -- "$mod"
dotnet build HeartLab.csproj -c Release "-p:GameDir=$game"
```

本地测试只需将 `bin/Release/net9.0/` 下的 `HeartLab.dll` 和 `HeartLab.json` 放入测试用游戏目录的 `mods/HeartLab/`。同一局只启用一份 HeartLab。不要将生成的资源或编译产物提交到仓库。

默认构建不包含遥测接收配置。`PrepareAssets` 不会提取原项目的配置。若要测试自己的接收端，给构建命令加上 `-p:PostHogConfig=PostHog.local.json`。这个本地文件只应包含 `{"region":"US","projectToken":"phc_…"}`（地区为 `US` 或 `EU`）。整个文件会嵌入 DLL，仅限公开项目标识，切勿填写个人密钥。发送战报仍需玩家在 RitsuLib 中授权。

## English

Run the PowerShell commands above from the repository root. You need the .NET 9 SDK, *Slay the Spire 2* on `public-beta v0.115.0`, and a local copy of the released **HeartLab 1.0.10 or 1.0.11** mod.

1. Set `$game` to your game directory. At the prompt, enter the full path to the installed mod's `HeartLab.dll`, without quotes.
2. Run the preparation step once, and again if you upgrade from an older release or remove `obj/`. It reads the 27 art and audio resources from the local mod without executing it. They stay in the ignored `obj/HeartLabAssets/` directory.
3. After editing code, rerun just the build command. If the game uses a different directory layout, pass `-p:DataDir=...` pointing to the folder containing `sts2.dll`, `GodotSharp.dll` and `0Harmony.dll`.

For local testing, copy only `HeartLab.dll` and `HeartLab.json` from `bin/Release/net9.0/` to `mods/HeartLab/` in your test installation. Enable only one copy of HeartLab at a time. Keep generated resources and build outputs out of the repository.

By default, builds have no telemetry destination. `PrepareAssets` does not extract the original project's configuration. To test your own endpoint, add `-p:PostHogConfig=PostHog.local.json` to the build command. Use a local file containing only `{"region":"US","projectToken":"phc_…"}` (region: `US` or `EU`). The entire file is embedded in the DLL. Use a public project token, never a personal key. Reports still require the player's consent in RitsuLib.
