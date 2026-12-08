# 3AD 点击无响应专项修复

- 保持原 macroScript RapidDraft / category RapidDraft 身份和图标，不重建用户工具栏。
- 按安装器的 Max 根目录寻找脚本，再回退到 Max 配置的 scripts；主脚本从自己的实际文件目录寻找 EXE。
- 检查 EXE 后才提取网格，缺失、启动异常、早期非零退出明确报错。F11 Listener 输出宏入口、网格路径和进程 ID。主脚本使用 UTF-8 BOM。
- App 启动及网格加载异常写入 %TEMP%\3AD-startup.log，恢复最小化窗口，取消导入显示状态。启动异常弹窗不再只有 Windows 进程退出。
- 不满足编辑命令条件时显示中文提示，不再只有状态栏反馈。
- CI 新增打包 EXE 实际启动 WPF 窗口、触发直线按钮、提交两点、验证线条的 smoke test。不是 Max 实机测试。
- 安装完整 payload 后重启 Max，选一个 Box，点击原按钮。如果没有反应，F11 执行 macros.run "RapidDraft" "RapidDraft"，然后查看 Listener。若宏未触发，使用 fileIn ((getDir #maxRoot) + "\\scripts\\RapidDraft\\RapidDraft.Main.ms") 区分宏注册与主脚本。若 EXE 已启动，提供 %TEMP%\3AD-startup.log。
- 用户未明确点击的是 Max 工具栏还是 App 内工具按钮，优先处理启动链，同时改进 App 命令反馈。没有实机证据确认唯一根因。
