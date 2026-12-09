# 绳笺 Cordnote

绳笺是 Windows 11 的桌面晾衣绳。把截图、剪贴板文字和录像挂在屏幕顶部，随手预览、复制或找回。内容和历史保存在本机，无需注册账号。

![Cordnote 控制面板](docs/images/dashboard-single-panel.png)

## 安装与首次使用

1. 在 **Windows 11 x64** 上双击收到的 `.msi` 安装包，按提示安装，从开始菜单打开 **Cordnote**。如果拿到的是便携 ZIP，解压整个包后运行 `Cordnote.exe`。
2. 微信运行时，按 **Alt + A** 截图并确认。如果改过微信截图快捷键，继续用自己设置的按键。也可以按 **Win + Shift + S** 使用 Windows 截图，或选中文字按 **Ctrl + C**。新配置默认收集剪贴板图片和文字。
3. 把鼠标移到屏幕顶部中央，或按 **Ctrl + ↓** 展开晾衣绳。单击卡片复制，再到聊天框或文档按 **Ctrl + V** 粘贴。按 **Ctrl + ↑** 收起晾衣绳。

## 日常使用

- **预览与编辑**。将鼠标停在卡片上，可以预览、编辑图片或文字。[图片编辑](docs/IMAGE_HOVER_EDIT.md) · [文字编辑](docs/TEXT_HOVER_EDIT.md)
- **整理与找回**。沿绳拖动可以排序。取下的卡片可以在控制面板的「本地历史」里搜索并重新挂上。[拖放说明](docs/DRAG_AND_DROP.md)
- **导入文件**。在控制面板点「导入」添加已有的图片或录像，也可以设置截图和录像的自动收集目录。[图片格式](docs/STAGE3_IMAGE_FORMATS.md) · [录像支持](docs/VIDEO_SCOPE.md)
- **设置与退出**。从系统托盘打开控制面板，可以调整收集范围、快捷键、登录启动和界面语言。关闭面板后应用会继续运行。需要退出时，在托盘菜单选择「退出」。

## 本地数据与升级

历史和设置保存在 `%LOCALAPPDATA%\ScreenshotClothesline\Library`。部分导入或自动收集的文件存为外部引用，移动源文件后，相关记录可能无法打开。升级前保存正在编辑的内容，并从托盘退出旧版。[文件生命周期](docs/REQUIREMENTS.md)

## 从源码构建

在 Windows 安装 `global.json` 指定的 .NET 10 SDK，然后在仓库根目录运行：

```powershell
./scripts/run.ps1      # 构建并启动
./scripts/test.ps1     # 运行自动检查
./scripts/publish.ps1  # 生成便携 ZIP 和 SHA-256 校验值
```

修改控制面板的 Web 源码后，在 `src/Cordnote.Web` 运行 `npm ci` 和 `npm run build`，更新随后由 .NET 构建嵌入的资源。[贡献指南](CONTRIBUTING.md) · [发布前验收清单](docs/REMAINING_REQUIREMENTS.md)

Cordnote 受 Tendedero 启发，为 Windows 独立实现。仓库自身代码的发布许可证待确定。[Tendedero](https://github.com/alejandrobujan/tendedero) · [第三方来源与许可说明](THIRD_PARTY_NOTICES.md)
