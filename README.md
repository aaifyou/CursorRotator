# 鼠标指针方案轮换器 · C# WinForms 版

一个 Windows 桌面小工具：把下载的多套鼠标指针方案统一管理起来，按设定间隔自动轮换，也可以手动预览、切换和整理方案，让下载过的指针不再吃灰。

- 当前版本：**V1.0.0**
- 作者：**中流砥柱的砥柱（发挥失常！？、发挥超常！？）**
- 界面语言：中文 / English
- 项目语言：C#（WinForms，.NET Framework 4.x）

## 功能特性

- **自动轮换**：自定义轮换间隔（1 秒到 1 小时，也可手动输入秒数），支持开始 / 暂停、立即切换一次。
- **17 项指针完整同步**：正常选择、帮助选择、后台运行、忙、精确选择、文本选择、手写、不可用、垂直调整、水平调整、对角调整 1/2、移动、候选、链接选择、位置选择、个人选择。
- **动态预览**：实时预览每套方案的 17 项指针，支持 `.cur` / `.ani` 动态光标；预览缩略图按原始像素比例放大绘制。
- **方案统一管理**：
  - 全部 / 系统 / 导入 / 本地 分页筛选；
  - 全部、系统、导入、本地页底部都有对应的 刷新 / 导入方案 / 新建方案 按钮；
  - 支持多选、全选 / 反选、卡片式预览。
- **卡片右键菜单**：切换此方案、重命名、导出此指针包、打开本地位置、删除。
- **槽位编辑**：左下角指针槽位左键更换，右键恢复默认（第一次恢复系统默认，第二次恢复该方案默认）。
- **导出与导入**：
  - 单个指针包可导出为 ZIP，解压后带 `AutoSetup.inf`，既可手动安装到 Windows，也可重新导入本工具；
  - 支持多个方案打包导出、导入方案包 / 指针包（ZIP / THEME / INF）。
- **本地与系统方案**：
  - 支持把当前指针保存为本地方案；
  - 支持导入系统方案、删除系统方案、恢复 Windows 默认指针和首次运行前的原始指针。
- **后台与托盘**：开机自启、关闭窗口时可选择隐藏到托盘或彻底退出，首次关闭有提示且只提示一次。
- **深色界面**：暗色标题栏、自定义深色右键菜单、深色弹窗；所有语言下的二级弹窗统一使用 50% 黑色遮罩。
- **设置页**：开机自启、界面语言、关闭行为、数据保存位置（浏览 / 选择）、版本信息、作者信息、赞赏码大图预览。
- **赞赏码内嵌**：两张赞赏码图片已内嵌在 `CursorRotator.exe` 内，不依赖外部 `assets` 文件夹；删除或替换程序旁边的文件不会影响内置赞赏码。

## 下载与运行

从本仓库的 [Releases](../../releases/latest) 页面下载最新便携版：

1. 下载并解压 `CursorRotator_CSharp_Portable.zip`；
2. 直接运行 `CursorRotator.exe`，无需安装。

系统要求：Windows 10 / 11 x64（系统自带 .NET Framework 4.6 及以上）。程序使用当前用户权限即可运行，不需要管理员权限。

## 数据保存位置

- 默认在程序同目录下创建 `CursorRotatorData` 文件夹，并优先使用该目录；
- 如果程序目录不可写，会自动回退到 `%APPDATA%\CursorRotator`；
- 可在「设置 → 数据保存位置」中自定义位置；会先检查路径是否可写，不可用时回退默认位置并给出红色提示；
- 更改保存位置时，只迁移本程序自己的数据，不会移动目标目录中的其他文件。

> 便携版不包含任何个人数据目录，首次运行会自动创建所需的数据文件夹。

## 从源码构建

无需安装 Visual Studio，使用 Windows 自带的 .NET Framework 4.x 编译器即可。在仓库根目录打开命令提示符执行：

```bat
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /out:CursorRotator.exe /win32icon:app.ico /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll *.cs
```

编译后的 `CursorRotator.exe` 为单文件运行，已包含赞赏码图片资源，不需要额外的 `assets` 目录。

## 仓库结构

```text
.
├─ Core.cs                 数据模型、设置与路径管理
├─ CursorService.cs        CUR/ANI 解码、指针应用、方案读取、导入导出
├─ Native.cs               Win32 原生 API 封装
├─ Theme.cs                颜色、字体、圆角绘制等主题工具
├─ DarkUI.cs               深色右键菜单、模态弹窗与 50% 遮罩
├─ EmbeddedAssets.cs       内嵌的赞赏码图片资源（Base64）
├─ MainForm.cs             主界面绘制与交互
├─ MainForm.Settings.cs    设置页、方案管理、右键菜单事件
├─ RewardPreviewForm.cs    赞赏码大图预览
├─ Program.cs              程序入口
├─ app.ico                 应用图标
└─ BUILD.md                源码构建说明
```

## 说明

- 指针设置写入当前用户（HKCU）的 Windows 指针方案，不修改系统全局机器配置；
- 删除系统方案会从当前用户的 Windows 指针方案列表中移除对应项；
- 首次运行时会自动备份原始指针，之后可以在界面中恢复原始指针；
- 本仓库为 C# WinForms 版本的正式发布仓库；Python 版本作为早期对照参考版本，不在本仓库内；
- 赞赏码已编入源码并内嵌进 exe，适合防止发布后被外部文件替换或误删；但作为开源项目，无法阻止他人修改源码后重新编译。

## 赞赏支持

如果这个工具有帮到你，欢迎在「设置 → 关于」中扫码赞赏支持作者。感谢你的鼓励！