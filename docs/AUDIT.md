# 审计报告：复刻版 vs 原版 RapidDraft 施工图窗口

> 依据：4 个子代理并行对照 `_analysis/ui-src`（原版 113 文件）与 `RapidDraft-Rebuild/src`（我们的实现）。
> 结论分层：**P0 紧急错误**（肉眼可见画错）→ **P1 方法落后**（架构性）→ **P2 功能缺失**。

## P0 — 紧急错误（用户立刻能看到）

| # | 问题 | 原版做法 | 我们现状 |
|---|---|---|---|
| 1 | **线性标注箭头方向反 + 尺寸线未缩短** | 箭头底边 `tip + dir*80`（朝线内），尺寸线两端各退 80 | `FilledArrow` 底边 `tip − dir*size`（朝线外），尺寸线画全长 |
| 2 | **半径/直径标注** | 画圆心十字(±35)、箭头朝圆心、文字放 `Placement+dir*55` 并左右对齐 | 无圆心十字、箭头方向反、文字位置错 |
| 3 | **角度标注** | 弧半径=顶点到摆放点距离（随摆放）、延伸线画到弧端点 | 弧半径固定 `0.5*TextSize`、延伸线固定长、文字错位 |
| 4 | **线性文字位置/朝向** | 文字在尺寸线中点、沿法向偏移、角度归一化到 [-90,90] 吸水平/竖直 | 文字压在尺寸线上、斜向文字会倒置 |
| 5 | **PAT 解析** | UTF-8 BOM 剥离、行内 `;` 注释剥离、非法行 throw+汇总、虚线相位含 origin/rotation、零长度虚线保留为点 | BOM 未剥离→整文件图案丢失；行内注释未剥离；非法行静默跳过；虚线相位/点错 |
| 6 | **数值输入** | 非首点 `x,y` 叠加 origin（相对）；裸 `300`=沿指针延伸 300；极坐标长度>0 | `x,y` 恒绝对；裸长度不支持；极坐标允许 0 |

## P1 — 方法落后（架构性）

| # | 问题 | 影响 |
|---|---|---|
| 1 | **圆弧被「烘焙」成折线**（`arcSpans` 字段在但零消费者） | 编辑丢失弧语义、放大见棱角、导出 DXF 非真圆弧/非原生标注实体 |
| 2 | **填充缺拓扑闭合**（原版 `HatchTopology` 求交→焊接→EvenOdd 面提取→环/孔洞→自动封闭，R-tree + 并行） | 自交/未闭合/带洞轮廓错填漏填 |
| 3 | **文字宽度测量缺失**（原版 `CadTextLayout`：半角128/全角256、基准178，SKFont.Metrics 居中） | CJK 混排文字居中偏、图框标题栏无法自适应 |
| 4 | **顶点吸附缺追踪锚点**（原版 350ms 固化锚点、留 2 个、吸附端点/中点/圆心/象限 + 引导线） | 吸不到中点圆心、无正交延长对齐 |
| 5 | **导出 DTO 契约不齐**（缺 MaterialDrawings/Lines/PatHatches/Images/FrameBounds/Style；Dimension 缺 ArcRadius/ArcStartAngle/ArcEndAngle；Polyline 缺 Layer/Color/PdfFade） | 无法与原版 wire 契约对接，导出信息丢失 |
| 6 | **导出硬编码**（虚线 dasharray 固定、DXF 全部单图层 "0"、无 PdfFade 淡显、无图层颜色） | 导出丢失图层/线型/淡显 |
| 7 | **PipeHost 阻塞语义**（`slot.Done.Wait()` 同步阻塞） | 处理中无法回 PING |
| 8 | **CorelDRAW 自动化大幅简化**（无形状拟合/解锁/COM 重试/消息过滤） | CDR 里是纯折线 |

## P2 — 功能缺失

| # | 缺失 | 说明 |
|---|---|---|
| 1 | **绘图/编辑工具整体缺失（最主要）** | 原版 `DrawingTool` 17 个：Line/Polyline/Rectangle/Circle/Arc/Ellipse/Move/Stretch/Offset/Trim/Extend/Fillet/Chamfer/Mirror/Rotate/Join/Copy。我们只有「看图+加标注」，导入轮廓不可移动/删除/变换 |
| 2 | 复制/粘贴/镜像/编组 | `CopySceneSelection`/`PasteSceneSelectionAtPointer`/`MirrorSceneSelection`/`GroupSelected`/`UngroupSelected` 全缺 |
| 3 | 正交锁轴 | `ConstrainTranslation`/Shift 临时/F8 持久正交全缺 |
| 4 | 图框功能 | 原版有比例/页号/工程名/缩略图缓存/自动排布(行列+间隙)/内容归属；我们只有 `{Id,Bounds,Title}` |
| 5 | 自动封闭填充 | 「边界未闭合→补 N 条连接线」确认+一键填充 |
| 6 | 标注精度/单位/测量比例 | `FormatLength(value,Precision)`、米/英尺、测量比例；我们 `ToString("0")` 恒整数、单位硬编码 mm |
| 7 | 箭头三态 | DimensionStyle.ArrowType(默认/Dot/Architectural) 字段在但未消费 |
| 8 | 引线多锚点 + 文字左右对齐 | 原版 multiLeader 每锚点画线+箭头 |
| 9 | 标注文字双击编辑 | `DimensionLabelHit` 命中 |
| 10 | 桥接未接线（文档与代码矛盾） | `deploy/max/README.md` 说 Main.ms 托管管道，实际 v6 只 dump 网格+`--mesh`，`--pipe` 未传，`APPEND` 端到端断裂 |

## 已对齐（无需改）

- 文档模型 `ContourDocument/ContourPolyline/ContourArcSpan/ColorPlanAsset/DrawingObjectInfo/SpaceBoxInfo` 字段/默认值/`unit="mm"` 精确对齐。
- `AutoCadDwgConverter`（accoreconsole SAVEAS 2018）与原版一致。
- 视图分版/三视图排版已实现（原版也按视图分组）。
- 剪影提取思路已对标原版（C# 提取替代 MAXScript）。

## 建议修复顺序

1. **P0 标注绘制错误**（箭头方向、文字位置、半径/角度）— 用户画标注立刻能看到，最该先修。
2. **P1 圆弧真弧 + 填充拓扑 + 文字测量** — 影响导出质量与缩放观感。
3. **P2 绘图/编辑工具** — 最大的功能缺口，但工作量大，建议作为下一阶段主线。
