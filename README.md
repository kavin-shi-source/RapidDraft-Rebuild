# RapidDraft 复刻版（施工图绘制系统）

3ds Max 施工图绘制系统的功能复刻（对标 RapidDraft 3.3.7，**不含授权/账号模块**）。
本仓库产出一套可运行的 WPF 绘图宿主 + 3ds Max 插件外壳 + 命名管道桥 + 安装器。

## 工程结构（7 个项目）

| 项目 | 框架 | 职责 |
|---|---|---|
| `src/RapidDraft.Core` | net8.0 | 文档模型、几何/标注/填充/对齐/数值输入算法、设置、导出（SVG/PDF/DXF/DWG）、序列化 |
| `src/RapidDraft.Bridge` | net8.0（无依赖） | 命名管道协议 + 服务端/客户端/PipeHost（供 3ds Max 用 `dotNet.loadAssembly` 加载） |
| `src/RapidDraft.App` | net8.0-windows | WPF 宿主：SkiaSharp 画布 + 全部绘图工具 + 导出 |
| `src/RapidDraft.Installer.Core` | net8.0 | 3ds Max 检测 / 安装路径映射 / 文件安装 |
| `src/RapidDraft.Installer` | net8.0-windows | 安装器 UI |
| `tests/RapidDraft.Core.Tests` | net8.0 | 78 个单元测试 |
| `deploy/max/` | — | Max 侧脚本（`.ms`/`.mcr`）+ 部署说明 |

## 构建 / 测试 / 运行

```powershell
cd RapidDraft-Rebuild
dotnet build              # 全量构建
dotnet test               # 78 个测试
# 运行绘图宿主（喂一个 ContourDocument JSON）
dotnet run --project src/RapidDraft.App -- tests\RapidDraft.Core.Tests\fixtures\sample-scene.json
# 无头导出 SVG/PDF/DXF（--export <json> <输出目录>）
dotnet run --project src/RapidDraft.App -- --export tests\RapidDraft.Core.Tests\fixtures\sample-scene.json samples
# 安装器（检测本机 3ds Max）
dotnet run --project src/RapidDraft.Installer
```

## 功能状态

**已实现**（对照原版）：

- 文档模型：`ContourDocument`/`ContourPolyline`/`ContourArcSpan`，毫米制，与原版 JSON 契约对齐
- 画布：SkiaSharp（GPU）、缩放/平移/适配视图、点选/框选、网格、顶点吸附
- 标注：线性/连续/半径/直径/角度/弧长 + 自动标注链 + 引线 + 文本
- 填充：PAT 解析（GBK/UTF-8/UTF-16/0x1A 容错）+ 扫描线填充（实线/虚线/点）+ 拓扑闭合基础
- 图框：外框 + 标题栏 + 自动加图框
- 图层：`export-layers.json` 读取 + 选中轮廓分配（线宽/虚线/淡显/层名）
- 交互：撤销/重做、快捷键、选中/删除、对齐（8 种）、数值输入（`x,y`/`@dx,dy`/极坐标）、工程保存/打开（`.rdproj`）
- 导出：SVG / PDF（SkiaSharp）/ DXF（R2010）/ DWG（DXF→accoreconsole）/ CorelDRAW（发现 + COM 发送，简化版）
- 桥接：命名管道（协议/客户端/服务端/PipeHost）+ Max 侧脚本（`.ms`/`.mcr`）
- 安装器：3ds Max 检测（注册表/卸载项/常用目录）+ 路径映射 + 文件安装 + 卸载/注册表

**待补（需外部环境/软件）**：

- Max 侧 mesh 剪影（已写 v2，需在 3ds Max 中实测）
- CorelDRAW COM（已写简化版，需本机 CorelDRAW 实测）
- 投影标注 / 排齐脚点 / 局部详图 / 多点引线 / 彩色平面（低频高级功能）

## 关键设计决策

1. **本地导出**：原版 SVG/PDF/DXF/DWG 在云端渲染（`license.rapiddraft.cn`），本复刻改为本地渲染（SkiaSharp + 手写 SVG/DXF + accoreconsole 转 DWG）。
2. **圆弧已折线化**：原版 `EnsurePath()` 就是把采样点直线相连（`arcSpans` 仅为编辑元数据），故无需三点定圆渲染。
3. **Y 轴向上**（CAD 约定）：屏幕/SVG/PDF 翻转，DXF 原生方向。
4. **最小 Bridge 程序集**：`RapidDraft.Bridge.dll` 无 SkiaSharp 依赖，确保可被 3ds Max `dotNet.loadAssembly` 干净加载。

## 部署到 3ds Max

见 `deploy/max/README.md`。要点：把 `RapidDraft.App.exe`（发布产物）、`RapidDraft.Bridge.dll`、`RapidDraft.Main.ms` 放入 `{Max}\scripts\RapidDraft\`，把 `RapidDraft-RapidDraft.mcr` 放入 `usermacros\`，然后从工具栏拖出「RapidDraft」宏。
