# UniVPN 多连接

## 直接下载

在 [Releases](https://github.com/qianlingfeng1/univpn/releases/latest) 的 **Assets** 中下载 [UniVPN-Multi-Windows-x64.exe](https://github.com/qianlingfeng1/univpn/releases/latest/download/UniVPN-Multi-Windows-x64.exe)。只需这个 EXE，不用下载源码或预装原版 UniVPN。下载需要登录有本仓库访问权限的 GitHub 账号。

程序适用于 Windows x64，使用系统自带的 .NET Framework。请将 EXE 放在本机可写的固定目录中，保留文件名并双击启动。首次启动需要管理员确认，服务和网卡会保留在 Windows 中。具体步骤见下方「换电脑」。

## 从源码构建

只有自行构建才需要以下环境。Git 版本历史只保存源码、构建脚本和说明，编译好的 EXE 单独发布在 Releases。发布包不包含个人连接配置或日志。

1. 在 Windows x64 上准备 UniVPN 10781.3.564.0729 原版文件，默认位置为 `C:\Program Files (x86)\UniVPN`。构建脚本会核对相应版本的文件哈希。
2. 准备 Python 3.12 和 .NET Framework 编译器。可使用 `python -m pip install pefile capstone` 安装 Python 依赖。
3. 在仓库根目录运行 `python src/package.py`。生成的 EXE 位于仓库根目录，中间文件位于 `src/build/`。

## 换电脑

1. 将 EXE 复制到新电脑上一个固定、可写的本地文件夹，例如 D:\UniDesk。不要直接在压缩包中运行。
2. 只复制 EXE 会创建空的 config。要带上现有连接，先从系统托盘完全退出，再把整个 config 复制到 EXE 旁边。请保护其中的私人配置和日志。保存的认证信息可能无法跨机器使用。
3. 首次打开时，Windows 会请求管理员确认。程序准备两张专用 TAP 网卡、两个本地服务及其依赖。Windows 可能另外要求确认驱动或重启。无需预装原版 UniVPN、Python、REA 或开发工具。
4. 在 A、B 中分别新建或导入连接，手动登录。不会导入原版已有的连接。A 和 B 各自使用 config\A 与 config\B，分别保留连接列表、连接文件、初始化模板和日志。

请尽量使用简短的英文路径。若目录不符合原生组件的限制，启动器会提示更换位置。同一台电脑只使用一个活动目录。移动文件夹、更换用户、服务停止或系统组件缺失时可能需要再次管理员确认。普通使用无需 PowerShell。

## 窗口和托盘

- A、B 共用一个界面进程和一个托盘图标。点击任一标题栏的 × 会退到后台。点击托盘图标或再次打开启动器可恢复窗口。
- 要断开其中一条连接，在该标签内点击“断开连接”。右键托盘图标选择“退出 UniVPN 多连接”会退出整个客户端。
- 两条隧道与 Windows 共用路由和 DNS。若两个网关下发的路由重叠，访问可能受到影响。

## 系统组件与限制

- 首次部署使用系统目录 Program Files\UniDeskNative，服务名为 UDskA1Service 和 UDskB2Service。界面缓存位于 %LOCALAPPDATA%\UniDeskPortable\ui。新部署的服务配置为自动启动。若电脑重启后服务未运行，首次重新打开可能要求一次管理员确认。
- 从旧版升级时，A 可能复用原版安装时创建的 TAP 网卡。请勿移除正在使用的网卡。全新安装由启动器创建两块适配器。直接删除便携文件不会卸载驱动或服务。
- 这是基于 UniVPN 10781.3.564.0729 的本地修改版，使用原版运行库、驱动与改造后的组件。修改版没有厂商签名。新电脑首次部署、网关登录及双隧道在线状态未做实机验证。

## 提交前检查

Git 只跟踪明确列出的源文件和说明。新增源文件时，需要在 `.gitignore` 中加入对应路径。不要提交配置、构建输出、诊断记录、证书或本机升级信息。
