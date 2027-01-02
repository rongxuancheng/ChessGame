# ChessGame v1.2.0

## 跨平台发布

- 新增 macOS ARM64、Intel ZIP，Linux x64 tar.gz 与 Android APK。
- Mac 包尚未签名；Android 为调试签名版。iOS 提供 Xcode 工程，设备安装需要 Apple 签名。
- Cloudflare Pages 提供在线棋盘与客户端下载页。
- 移动端人机计算支持 Web Worker 不可用时的本地回退。

## v1.1.0

## 新增

- 跨平台网页支持人机对战、双人同屏、云端及局域网联机。
- 人机提供三个难度，支持执白、执黑和随机选边。
- 网页适配触屏，支持动效开关和离线本地对局。
- 联机支持双方棋钟、认输、和棋请求及局面版本同步。

## 改进

- 保留完整棋步历史，改善重复局面判定和重连恢复。
- 修正桌面棋谱消歧及吃过路兵相关的重复局面判定。
- 更新部署说明，补充开发计划与 C++ 棋规库评估。

## 使用

网页开发：进入 `online`，运行 `npm install` 和 `npm run dev`。
局域网主机运行 `npm run lan`。云端部署与 Windows 运行说明见 README。
独立 Mac、Android 和 iOS 安装包暂未提供。
