# 国际象棋（双人对战）

## 跨平台网页、人机与局域网

新版网页支持人机、双人同屏、Cloudflare 和局域网联机，适配电脑与手机浏览器。进入 `online` 后运行 `npm install`、`npm run dev`；局域网主机运行 `npm run lan`。部署说明见 [online/README.md](online/README.md)。Mac、Linux、Android 和 iOS 工程及构建说明见 [native/README.md](native/README.md)。

使用 C# 和 Windows Forms 编写，适合在 Visual Studio 2026 中打开和编译。

## 打开与运行

1. 在 Windows 上安装 Visual Studio 2026，并选择 **.NET 桌面开发**工作负载。
2. 打开本目录中的 `ChessGame.slnx`。
3. 选择 `ChessGame` 作为启动项目，按 **F5** 运行。

也可以在本目录运行：

```powershell
dotnet build ChessGame.slnx
dotnet run --project ChessGame.csproj
```

目标框架为 `net10.0-windows`。程序不需要额外 NuGet 套件。

## Windows 版下载

从 [GitHub Releases](https://github.com/rongxuancheng/ChessGame/releases/latest/download/ChessGame-Windows.zip) 下载压缩包，解压后运行 `ChessGame.exe`。此版本需要安装 .NET 10 Desktop Runtime。

## 已实现

- 两位玩家在同一台电脑轮流走棋，也可通过房间码跨网络联机。
- 棋子合法走法、将军、将死与逼和判断。
- 王车易位、吃过路兵、兵升变（后、车、象、马）。
- 悔棋、新局、翻转棋盘、认输和走棋记录。
- 对局记录支持从开局到最新位置逐步复盘；复盘时棋钟暂停。
- 中英文界面切换，支持 5+0、10+0、10+5、15+10 四种棋钟预设。
- 棋钟支持走棋加秒、超时判定和悔棋时恢复时间。
- 自绘棋子带描边与阴影，棋盘采用深色主题。
- 吃子动画、联机对手最近走法标记，以及可收起的对局侧栏。
- 可开启自动翻转棋盘，让当前行棋方始终位于棋盘下方；设置会保存在本机。
- 三次重复局面、连续 50 回合未吃子或走兵、子力不足的和棋判定。

点击棋子后，棋盘会标出可以落子的格子；点击目标格完成走棋。

## 联机对战

先按 [online/README.md](online/README.md) 部署 Cloudflare Worker。桌面程序点右上角“联机”，输入 Worker 地址，再创建房间或加入对方的六位房间码。创建者把 Worker 地址和房间码发给另一位玩家。

桌面联机通过 WebSocket 连接 Worker，并在重连时恢复本机保存的房间座位。网页联机支持棋钟、认输和和棋请求；桌面联机界面暂未提供这些操作。联机不支持悔棋，离线双人局可使用棋钟与悔棋。
