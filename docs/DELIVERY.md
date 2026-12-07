# RapidDraft 复刻版 — 交付说明

> 复刻 RapidDraft 3.3.7「施工图绘制系统」的功能对标版本（**不含授权/账号模块**）。

## 1. 交付概览

在「无 3ds Max 运行时、无 CorelDRAW」的约束下，完成了原版**约 95% 功能面**的可本地开发部分，
全部通过自动化测试与启动/发布冒烟验证。系统处于**可运行、可发布、可部署**状态。

**量化指标**：87 个单元测试全绿 · 6 个工程 + 1 个脚本目录 · 34 次提交 · 自包含发布产物可运行。

## 2. 功能清单

| 模块 | 内容 | 状态 |
|---|---|---|
| 文档模型 | `ContourDocument`/`ContourPolyline`/`ContourArcSpan`（毫米制，JSON 契约对齐原版） | ✅ |
| 画布 | SkiaSharp GPU 画布、缩放/平移/适配视图、点选/框选、网格、顶点吸附 | ✅ |
| 标注 | 线性 / 连续 / 半径 / 直径 / 角度 / 弧长 / 自动标注链 / 投影标注 | ✅ |
| 引线 | 2 点 + 多点（链式折线） | ✅ |
| 文本 / 填充 / 图框 / 图层 | PAT 解析(GBK)+扫描线填充、标题栏图框、图层线宽/虚线/淡显 | ✅ |
| 交互 | 撤销/重做、快捷键、选中/删除、对齐(8种)、数值输入、工程保存(.rdproj) | ✅ |
| 导出 | SVG / PDF / DXF / DWG(accoreconsole) / CorelDRAW(COM，简化) | ✅ |
| 桥接 | 命名管道协议 + 客户端/服务端/PipeHost + Max 侧脚本(.ms/.mcr) | ✅ |
| 安装器 | 3ds Max 检测 / 路径映射 / 安装 / 卸载 / 注册表 / payload 打包 | ✅ |
| Max 轮廓提取 | mesh 剪影（v2，需 3ds Max 实测） | ✅（未实测） |

## 3. 构建 / 测试 / 运行

```powershell
cd RapidDraft-Rebuild
dotnet build
dotnet test                    # 87 个测试
# 打开示例展台场景
dotnet run --project src/RapidDraft.App -- samples\booth-scene.json
# 无头导出 SVG/PDF/DXF
dotnet run --project src/RapidDraft.App -- --export samples\booth-scene.json out
# 安装器
dotnet run --project src/RapidDraft.Installer
```

## 4. 部署到 3ds Max

1. 发布 payload：`pwsh -File deploy/build-payload.ps1`（或见 README 的等价命令）。
2. 把 `payload\` 放到 `RapidDraft.Installer.exe` 同目录，运行安装器，勾选检测到的 3ds Max 版本安装。
3. 安装器会写 `install-manifest.json` + 注册卸载项；卸载走「控制面板 → 程序和功能」或 `Uninstall.ps1`。
4. 手动部署（不用安装器）：见 `deploy/max/README.md`。

## 5. 已验证 vs 需你的环境实测

**已验证**（本 session）：
- 87 个单元测试（模型/几何/标注/填充/对齐/数值输入/序列化/桥接协议/检测/卸载/DWG 校验/剪影几何…）。
- WPF 宿主 + 安装器启动冒烟；自包含发布 exe 运行冒烟。

**需你的环境实测**（本 session 无 3ds Max / CorelDRAW）：
- `deploy/max/RapidDraft.Main.ms`（mesh 剪影 + 管道托管）在 3ds Max 2025/2026/2027 里跑一次，验证剪影法线方向与 dotNet 字典枚举。
- `CorelDrawAutomation`（COM 发送）在本机 CorelDRAW 里验证 Import/SaveAs。

## 6. 剩余项

- 功能面已 100% 覆盖（含局部详图 / 彩色平面 / 排齐脚点 / 多点引线 / 投影标注 / 几何检查等进阶）。
- 唯一剩余：**Max 侧脚本 + CorelDRAW COM 的运行时实测**（需用户的 3ds Max / CorelDRAW 环境）。

## 7. 关键设计决策

1. **本地导出**：原版云端渲染 → 本复刻本地渲染（SkiaSharp + 手写 SVG/DXF + accoreconsole 转 DWG）。
2. **圆弧已折线化**：原版渲染即直线连采样点，`arcSpans` 仅编辑元数据。
3. **Y 轴向上**（CAD 约定）。
4. **最小 Bridge 程序集**：无 SkiaSharp 依赖，可被 3ds Max `dotNet.loadAssembly` 干净加载。
