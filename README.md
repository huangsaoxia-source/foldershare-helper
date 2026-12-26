# 网络盘助手 6.1.0

Windows 10/11、.NET Framework 4.8。单窗口局域网共享与网络盘管理工具。先读 HANDOFF.txt，确认仓库可见性和发布权限。

## 构建与发布

在干净的本地 Windows 源码目录中运行 build.cmd。输出 Publisher.exe（发布助手）与 release/FolderShare.exe 和使用教程。发布助手会将包内程序命名为网络盘助手.exe。不要在 release 同时保留中文和英文 EXE。请将正式 release 交给原签名者，保留同一身份。本仓库不含签名私钥。不要在 CI 或他人电脑初始化生产密钥。

发布源固定为 main/updates。可只使用 CNB，或按 CNB → GitHub 依次回退。先验证发布清单，通过时即采用，不比较另一源。包下载或校验失败会按同一签名摘要尝试备用源。即使清单可读，代理缓存仍可能延迟发布。版本由 Version.cs 两个属性控制，前三段比较。更新包大小上限 16 MiB。内置签名用于分发完整性，不能替代可信首包。被手工替换的本地公钥不受保护。密钥与公钥配置说明见 OWNER.txt。

## 检查

check.ps1 需 PowerShell 7.4，针对 release 下唯一 EXE。UiCheck.cs 独立编译为测试窗口驱动，传入主程序路径，会在工作目录输出演示截图。UpdateTests.cs 与 Channel.cs 一起编译，依次传入 6.1.0 主程序路径与独立测试程序集路径（MockVersion.cs、Publisher.cs、Channel.cs 编译成 6.1.1 模拟载荷）。测试中以本地模拟来源和模拟重启回调运行，不向生产仓库推送。相关源文件放在 tests 下，均不进入主程序。
