# PatreonArchiver 安装包分发指南

## 📦 产出文件

```
releases/build-portable/
├── PatreonArchiver_Setup_1.1.0_x64.exe   ← 发给朋友的安装包 (~66 MB)
├── installer.iss                          ← Inno Setup 安装脚本
├── publish-portable.ps1                   ← 一键重新构建脚本
└── publish-output/                        ← 编译产物目录（中间文件）
```

## 🚀 如何分享给朋友

1. 把 `PatreonArchiver_Setup_1.1.0_x64.exe` 发给朋友（微信/QQ/网盘/U盘 都行）
2. 朋友双击 exe，点"下一步"几次就装好了
3. 自动创建桌面快捷方式，安装完直接运行

**不需要**：
- ❌ 安装 .NET 运行时
- ❌ 安装证书
- ❌ 管理员权限（默认装到用户目录）

**需要**：
- ✅ Windows 10 (1809+) 或 Windows 11
- ✅ x64 系统

## 🔄 如何重新构建

修改代码后，想重新生成安装包：

```powershell
# 方法1: 右键 publish-portable.ps1 → "使用 PowerShell 运行"

# 方法2: 在终端中
.\releases\build-portable\publish-portable.ps1
```

需要安装 Inno Setup 6：`winget install JRSoftware.InnoSetup`
