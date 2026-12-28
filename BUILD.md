# 构建说明

## 环境要求

- Windows 10 / 11 x64
- .NET Framework 4.6 及以上（Windows 自带）
- 无需安装 Visual Studio，使用系统自带的 C# 编译器即可

## 编译命令

在仓库根目录打开命令提示符，执行：

```bat
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /out:CursorRotator.exe /win32icon:app.ico /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll *.cs
```

编译完成后，根目录会生成 `CursorRotator.exe`，直接双击运行即可。

## 运行资源

`CursorRotator.exe` 需要与 `assets` 目录保持在同一级目录，`assets` 中存放赞赏码图片资源。仓库已包含 `assets` 和 `app.ico`。

## 打包便携版

将以下文件放入同一个文件夹并压缩：

- `CursorRotator.exe`
- `app.ico`
- `assets/`

首次运行程序会在同目录自动创建 `CursorRotatorData` 数据文件夹；如果目录不可写则回退到 `%APPDATA%\CursorRotator`。
