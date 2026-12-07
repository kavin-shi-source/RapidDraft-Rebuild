# RapidDraft 复刻版 — 3ds Max 侧部署说明

本目录是 3ds Max 侧的插件外壳与场景提取脚本。**尚未在 3ds Max 中实测**，首次使用请按下面步骤验证。

## 组成

| 文件 | 作用 |
|---|---|
| `RapidDraft.Main.ms` | 场景提取（投影轮廓）→ 写 `ContourDocument` JSON → 启动 `RapidDraft.App.exe` → 托管命名管道 |
| `RapidDraft-RapidDraft.mcr` | 宏脚本：注册「RapidDraft」工具栏按钮，点击后 `fileIn Main.ms` |
| （需随安装部署）`RapidDraft.Bridge.dll` | 最小 .NET 8 程序集（`PipeHost`），由 Main.ms 用 `dotNet.loadAssembly` 加载 |
| （需随安装部署）`RapidDraft.App.exe` + 依赖 | WPF 宿主（本项目构建产物） |

## 部署布局（与安装器一致）

```
{3ds Max 根目录}\scripts\RapidDraft\
    RapidDraft.Main.ms
    RapidDraft.App.exe（+ Core/Bridge/SkiaSharp 等依赖）
    RapidDraft.Bridge.dll
    rapididdraft-scene.json   ← 运行时生成

%LocalAppData%\Autodesk\3dsMax\{年份} - 64bit\{CHS|ENU}\usermacros\
    RapidDraft-RapidDraft.mcr
```

## 首次验证步骤（在 3ds Max 中）

1. 把 `RapidDraft.Main.ms`、`RapidDraft.Bridge.dll`、`RapidDraft.App.exe`（及其依赖）放到
   `{Max 根目录}\scripts\RapidDraft\`。
2. 把 `RapidDraft-RapidDraft.mcr` 放到 `usermacros\`。
3. 启动 3ds Max → 自定义 → 自定义用户界面 → 工具栏 → 类别 `RapidDraft` → 把「RapidDraft」拖到工具栏。
4. 在场景中选择若干对象 → 点「RapidDraft」按钮。
5. 预期：弹出 WPF 窗口，显示选中对象在 顶/前/左 三个视图的投影轮廓（当前为包围盒矩形）。
6. 在 WPF 里点「追加选择」→ 应通过命名管道让 Max 重新提取当前选择并刷新。

## 已知限制（v1）

- **轮廓质量**：当前是「包围盒矩形」，不是真实 mesh 剪影。真实剪影/隐藏线提取需后续用
  C++ 3ds Max SDK（`.dlu`，对应原版 `RapidDraftOnlineCore.dlu`）或更精细的 MAXScript 实现。
- **单位**：JSON 里 `unit` 固定 `"mm"`，未按 Max 系统单位换算。
- **管道**：仅支持单个连接、`APPEND` 命令；`EXPORT_DWG` 未实现。

## 构建 Bridge.dll

```powershell
cd src/RapidDraft.Bridge
dotnet publish -c Release -o publish
# 把 publish/RapidDraft.Bridge.dll 复制到 Max 的 scripts\RapidDraft\
```
