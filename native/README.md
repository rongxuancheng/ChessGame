# 跨平台构建

应用复用 `online` 的棋局界面和人机逻辑。离线人机与双人同屏可直接使用；联机时在应用内填写已部署的服务器地址。服务器部署见 `online/README.md`。

## 准备

安装 Node.js 22，分别在 `online` 和 `native` 执行 `npm ci`。以下命令从 `native` 目录运行。

## Android

安装 JDK 和 Android SDK 36，设置 `ANDROID_HOME` 或在 `android/local.properties` 中填写 SDK 路径。

```sh
npm run mobile:sync
cd android
./gradlew assembleDebug
```

Windows 使用 `gradlew.bat assembleDebug`。产物位于 `android/app/build/outputs/apk/debug/`。此命令生成调试签名 APK；商店发行需配置自己的发布签名并构建 release/AAB。

## macOS 和 Linux

在目标系统上运行 `npm run build:mac` 或 `npm run build:linux`。输出位于 `downloads/native`。Mac 正式分发需要 Apple 签名和公证。

Windows 上也可在 `npm run web` 后运行 `node package-mac.cjs arm64` 或 `node package-mac.cjs x64`，从官方 Electron 发行资源组装未签名 ZIP。该包尚未在 Mac 上验证，需在 Mac 上签名后使用。Linux 可用 `electron-builder --linux dir` 生成目录，再用 `node package-linux.cjs <目录> <输出.tar.gz>` 打包。

## iOS

在 Mac 上安装 Xcode，运行 `npm run mobile:sync`，然后用 Xcode 打开 `ios/App/App.xcodeproj`。选择开发团队和设备，使用 Archive 导出签名包。没有 Apple 签名时可生成模拟器或未签名的设备构建，不能直接安装到普通 iPhone。

仓库的 `.github/workflows/native-build.yml` 提供手动触发的 Mac、Linux 和 iOS 构建，产物保存在工作流的 Artifacts 中。iOS 工作流生成模拟器和未签名设备包。
