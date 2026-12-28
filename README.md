<img src="FolderShare.png" width="80" alt="网络盘助手">

# 网络盘助手 · FolderShare Helper

Windows 10 / 11 局域网文件夹共享与网络驱动器映射工具。分享方选择文件夹，使用方粘贴分享码，不用手输电脑名或 IP。支持 Windows SMB、登录重连、网络发现修复和只读共享。

## 下载 1.0.4

**[从 CNB 下载 Windows 版](https://cnb.cool/huangshaoxia/foldershare-helper/-/git/raw/main/updates/FolderShare-1.0.4.zip)**　·　**[从 GitHub 下载 Windows 版](https://raw.githubusercontent.com/huangsaoxia-source/foldershare-helper/main/updates/FolderShare-1.0.4.zip)**

文件名 `FolderShare-1.0.4.zip`，解压后双击 **网络盘助手.exe**。源码下载按钮只供开发者使用。请保留同目录的使用教程和 update.ini。

**从 1.0.3 升级**　打开软件，点右下角「检查更新」，选择「立即更新」。新版已将网络发现和重连入口集中到「设置」。

**从 1.0.2 及更早版本迁移**　旧客户端可能提示已是最新版。请先关闭程序并备份原目录，再将三个新文件解压覆盖到原位置。只需手动迁移这一次，之后直接点窗口底部「检查更新」。

## 三步使用

1. 两台电脑接入同一可信网络。分享方在「我要分享」里选择文件夹，核实本机专用账号密码，点「开启共享」。
2. 选中共享并复制分享码。默认不含密码，请分开发送。含密码的分享码任何人都能解码，禁止公开粘贴或放进问题反馈。
3. 接收方打开「我要使用」，粘贴分享码，按需输入密码，点「映射并打开」。也可在资源管理器里直接粘贴分享方复制的网络路径。

![使用方操作示例](assets/client.png)

![分享方操作示例](assets/share.png)

## 常见问题

- **重启出现红叉**　确认主机在线，选择对应盘符再点「网络诊断」。需要自动恢复时，在本机固定目录运行，点「设置」→「登录重试设置」。
- **网络里找不到电脑**　仅在可信的专用网络上，分别检查两台电脑的网络发现。请勿关闭防火墙、启用来宾访问或在公共 Wi-Fi 上开放共享。
- **需要反馈**　附上「网络诊断」里的脱敏报告。不要上传账号密码、分享码、私钥或未遮挡的图片。
- **改名**　原来的访问路径会失效，先通知使用者断开，再发新码。

## 校验与开发

SHA-256　`cae3b9e7d3093c2141bd27f8214deec9d8e0a4a413d40cc4c65c4842766c821d`

Windows 上使用 .NET Framework 4.8，运行 build.cmd 生成本地程序。使用教程在压缩包内可离线打开。当前更新清单位于 updates/stable.txt，由原发布者签名。旧清单保留给历史客户端。注册表和旧分享码中的历史标识保留兼容，与产品版本无关。

[CNB 项目首页](https://cnb.cool/huangshaoxia/foldershare-helper) · [GitHub 项目首页](https://github.com/huangsaoxia-source/foldershare-helper)
