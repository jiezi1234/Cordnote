# 绳笺 Cordnote

**把截图像晾衣服一样，挂在屏幕顶部。**

截了几张图，又复制了一段文字，等到要发的时候还得切回窗口找？绳笺把这些内容挂在 Windows 桌面顶部。用的时候随手拿，闲时自动收起。

**Windows 11 x64 · 公开测试版** · [下载 Cordnote](https://github.com/jiezi1234/Cordnote/releases) · [查看操作演示](#操作演示)

![绳笺控制面板，展示当前晾衣绳、卡片列表和设置](docs/images/dashboard-single-panel.png)

## 下载与安装

打开 [GitHub Releases](https://github.com/jiezi1234/Cordnote/releases)，在最上方的公开测试版里展开 **Assets**，选择一种安装方式。

- **安装版**。下载文件名以 `-win-x64-Setup.msi` 结尾的安装包，双击按提示安装。装好后从开始菜单打开 **Cordnote**。
- **便携版**。下载文件名以 `-win-x64.zip` 结尾的压缩包，完整解压后运行 `Cordnote.exe`。

升级前先保存正在编辑的内容，再从系统托盘菜单选择「退出」。

## 第一次使用

1. **挂一个内容**。打开绳笺后，按 `Win + Shift + S` 截张图，或用微信截图并确认。你也可以按 `Ctrl + C` 复制一段文字，它会变成便签。
2. **展开晾衣绳**。把鼠标移到屏幕顶部中央，或按 `Ctrl + ↓`。要随时收起，按 `Ctrl + ↑`。
3. **取用卡片**。单击截图或便签即可复制，再到聊天框或文档按 `Ctrl + V`。将鼠标停在卡片上，可以预览并编辑图片或文字。

从系统托盘可以打开控制面板、暂停收集或退出绳笺。关闭控制面板后，绳笺会继续在托盘运行。

## 主要功能

- **收集截图、便签和录像**。截到剪贴板的图片和复制的文字可以自动上绳，本地图片也能从资源管理器拖上去。可以指定目录自动收集截图和 MP4 录像，或从控制面板手动导入。录像支持预览。[图片格式](docs/STAGE3_IMAGE_FORMATS.md) · [录像支持](docs/VIDEO_SCOPE.md)
- **悬停编辑并自动保存**。图片可裁剪，支持画笔、箭头、矩形、文字标注和马赛克。文字便签可以直接修改。[图片编辑](docs/IMAGE_HOVER_EDIT.md) · [文字编辑](docs/TEXT_HOVER_EDIT.md)
- **拖动排序和发送**。沿着晾衣绳拖动卡片即可重新排序。截图可以拖进微信聊天框，也能拖到支持文件拖放的网页上传区。[拖放说明](docs/DRAG_AND_DROP.md)
- **批量取下与找回**。按 `Ctrl + Alt + K` 取下整绳卡片，再按一次挂回这一批。也可以在控制面板的「本地历史」里搜索并重新挂上需要的卡片。
- **按习惯调整**。在控制面板可修改快捷键、卡片大小、晾衣绳容量及全屏时的收起行为，也能设置历史保留期限和存储上限。

## 操作演示

### Windows 截图自动上绳

![用 Windows 截图工具截取图片，截图自动挂到屏幕顶部](docs/images/demos/windows-screenshot.webp)

<details>
<summary>悬停编辑图片和便签</summary>

**给截图打码**

![悬停打开图片编辑器，对示例编号打码后自动保存](docs/images/demos/edit-image.webp)

**修改文字便签**

![悬停把便签里的周五改成周四，修改自动保存](docs/images/demos/edit-text.webp)

</details>

<details>
<summary>把截图拖到微信或网页</summary>

**拖进微信聊天框**

![把晾衣绳上的截图拖进微信文件传输助手的输入框](docs/images/demos/drag-to-wechat.webp)

**拖到网页上传区**

![把截图拖到网页的文件上传区域](docs/images/demos/drag-to-upload.webp)

</details>

<details>
<summary>批量取下和从本地历史找回</summary>

**全部取下，再按一次挂回**

![用 Ctrl + Alt + K 取下所有卡片，再按一次挂回原来的一批](docs/images/demos/clear-and-restore.webp)

**从本地历史重新挂上**

![在控制面板的本地历史中选中一张截图并重新挂上](docs/images/demos/local-history.webp)

</details>

## 本地数据与隐私

无需注册。历史记录、设置以及绳笺管理的文件保存在本机，默认数据目录为 `%LOCALAPPDATA%\ScreenshotClothesline\Library`。首次使用默认开启剪贴板图片和文字收集，可以在控制面板关闭，也可以临时暂停。

部分导入或自动收集的文件会保留对原文件的引用。移动或删除原文件后，对应的历史记录可能无法打开。[文件生命周期](docs/REQUIREMENTS.md#文件生命周期)

## 试用反馈

绳笺还在公开测试，欢迎分享试用感受和功能建议。反馈 Bug 时，可以附上绳笺版本、Windows 版本和复现步骤。[提交 GitHub Issue](https://github.com/jiezi1234/Cordnote/issues)

## 从源码构建

在 Windows 上安装 [global.json](global.json) 指定的 .NET 10 SDK，然后在仓库根目录运行以下命令。

```powershell
./scripts/run.ps1      # 构建并启动
./scripts/test.ps1     # 运行自动检查
./scripts/publish.ps1  # 生成便携 ZIP 和 SHA-256 校验值
```

修改控制面板的 Web 源码后，先在 `src/Cordnote.Web` 运行 `npm ci` 和 `npm run build`，再回到仓库根目录构建应用。[贡献指南](CONTRIBUTING.md) · [发布前验收清单](docs/REMAINING_REQUIREMENTS.md)

## 灵感与许可

绳笺的灵感来自 Alejandro Buján 的 macOS 开源项目 Tendedero。绳笺参考了它的创意和交互，是用 C# 独立实现的非官方 Windows 版本。感谢原作者的创意和开源分享。[原项目 Tendedero](https://github.com/alejandrobujan/tendedero)

绳笺自身源码的发布许可证尚未确定。[第三方来源与许可说明](THIRD_PARTY_NOTICES.md)
