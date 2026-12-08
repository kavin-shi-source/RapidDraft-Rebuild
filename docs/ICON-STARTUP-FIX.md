# 3AD 图标启动回归修复

用户 3AD-startup.log 和 Windows CI 47981330909 的 packaged desktop smoke 同时复现 WPF BAML 初始化 FileFormatException / WIC 0x88982F60。原 ICO 为单个 48px 索引色 PNG 封装，与当前 WPF 图标加载不兼容；不是 Max 按钮未启动进程。

- 保留仓库原有图案，ICO 改为 16/24/32/48px 四档标准 32 位 BGRA DIB + AND mask。
- 主窗口及安装器不在 XAML 中直接解码图标。初始化后使用内嵌 PNG，失败则尝试 ICO，两者失败继续运行并记录日志。
- 保留 EXE ApplicationIcon 与 Max 工具栏 PNG/BMP 图标链。
- CI 检查 ICO 文件结构、主程序和安装器打包后实际 WPF 窗口启动、两种图标 WIC 解码及直线命令。安装器 smoke 不执行安装。
- 实机复测需要重新编译及安装完整 payload，不能仅更新 mcr。旧工程和模型坐标不变。
