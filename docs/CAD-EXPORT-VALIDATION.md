# CAD 导出验收（PR #1）

本次仅修改 CAD 导出及验证，不改已通过实机测试的窗口、鼠标坐标、捕捉和自动标注交互。

- DXF 采用 netDxf 2023.11.10（MIT）序列化 AC1024（AutoCAD 2010）。原有图元映射不改变，毫米模型空间不缩放。
- Autodesk 官方 TEXT DXF 规范确实包含两个 AcDbText 标记，第二个标记位于垂直对齐组码 73 前。交由序列化库处理。
- DXF 写入使用同目录暂存，失败保留旧目标文件。
- DWG 转换先在诊断目录内生成 output.dwg，再复制至目标目录暂存并安全替换；脚本中不再嵌入用户选择的中文绝对路径。
- CI 增加真实 DXF 文件回读和独立 ezdxf 解析/几何检查，保留生成的测试文件。未使用 Python 作为运行时依赖。

## Windows 实机测试

1. 重新构建并安装当前 PR 分支，确认使用新 App。
2. 导出仅含一个 12000×5000 mm 矩形的 DXF，在 AutoCAD 直接 OPEN，执行 ZOOM E、DIST、AUDIT。
3. 导出包含中文、手工标注、隐藏线、图层及图框的 DXF，检查实体、尺寸、图层及文字。中文文字样式引用 simhei.ttf，字体缺失需安装或在 CAD 中替换。
4. 同一图纸导出 DWG，测试中文及纯 ASCII 目标路径，打开检查 1:1。
5. 若 DWG 仍失败，保留弹窗、AutoCAD 版本及诊断目录内 input.dxf、convert.scr、stdout.log、stderr.log、error.txt、command.txt。先手动打开 input.dxf 区分输入问题与外部转换环境问题。
6. 复核转换失败时目标 DWG 和 DXF 原文件仍可打开。

仍未实现：原生 DIMENSION、精确 ARC/HATCH、完整 HLR；AutoCAD Core Console 实机转换仍需验证。
