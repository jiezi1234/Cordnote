# 绳笺 Cordnote

Cordnote 是 Windows 11 的桌面晾衣绳，把截图、剪贴板文字和录像暂存在屏幕顶部，随手复制、预览、编辑或找回。内容和历史保存在本机，无需账号。

![Cordnote 控制面板](docs/images/dashboard-single-panel.png)

## 快速开始

1. 在 Windows 11 x64 上解压 `Cordnote-0.22.0-win-x64.zip`，运行 `Cordnote.exe`。便携包自带 .NET，当前为未签名开发版。
2. 在控制面板确认截图和录像目录。新配置默认收集剪贴板图片和文字。已有图片和录像可用「导入」加入。
3. 把鼠标移到屏幕顶部中央，或按 **Ctrl + ↓** 展开晾衣绳，按 **Ctrl + ↑** 收回。托盘也能打开控制面板。

升级前请保存编辑并从托盘退出旧版。 [升级与文件说明](docs/IMAGE_HOVER_EDIT.md#保存和原图)

## 常用操作

- **复制和整理**：单击卡片复制，沿晾衣绳拖动可排序，拖到其他应用可复制文件。取下的项目进入历史，可重新挂上。 [拖放说明](docs/DRAG_AND_DROP.md)
- **编辑图片或文字**：悬停卡片打开编辑浮层。控制面板也可打开图片工作台，进行裁剪、标注和打码。 [图片编辑](docs/IMAGE_HOVER_EDIT.md) · [文字编辑](docs/TEXT_HOVER_EDIT.md)
- **浏览历史和调整设置**：控制面板在一屏展示文件预览、历史搜索和设置。拖动封面或按方向键切换，双击预览。界面支持简体中文和 English。

数据目录为 `%LOCALAPPDATA%\ScreenshotClothesline\Library`。外部文件以引用保存，移动原文件可能使记录失效。 [文件生命周期](docs/REQUIREMENTS.md)

## 从源码运行

在 Windows 上安装 .NET 10 SDK（x64），然后在仓库根目录运行：

```powershell
./scripts/run.ps1      # 构建并启动
./scripts/test.ps1     # 运行自动检查
./scripts/publish.ps1  # 生成便携包到 dist/
```

更多信息见 [贡献指南](CONTRIBUTING.md)、[图片格式](docs/STAGE3_IMAGE_FORMATS.md)、[录像支持](docs/VIDEO_SCOPE.md) 和 [验证记录](docs/evidence/README.md)。

项目受 [Tendedero](https://github.com/alejandrobujan/tendedero) 启发，独立实现 Windows 版本。仓库自身代码的发布许可证待确定。 [来源与授权说明](THIRD_PARTY_NOTICES.md)
