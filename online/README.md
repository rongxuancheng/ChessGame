# 棋境 · 网页与联机

网页支持人机对战、双人同屏、Cloudflare 联机和局域网联机。界面适配桌面与触屏，可关闭动效；人机搜索在 Web Worker 中运行。

## 本地使用

安装 Node.js 20.19+ 或 22.12+，进入 `online`：

```powershell
npm install
npm run dev
```

开发模式可直接使用人机与同屏模式。联机需要下面的局域网主机或 Cloudflare Worker。

## 局域网联机

房主在 `online` 运行：

```powershell
npm run lan
```

所有玩家打开终端列出的同一个局域网地址，选择「局域网」。房主创建棋室，对手输入房间码加入。主机进程需要保持运行。局域网房间保存在主机内存中，进程退出后清除。手机需连接同一网络；网络隔离可能影响设备互访。局域网 HTTP 页面可以走棋，但浏览器可能不提供安装或复制链接功能，此时可手动分享地址和房间码。

## Cloudflare 联机

```powershell
npx wrangler login
npm run deploy
```

部署后打开 Wrangler 显示的站点地址，选择「云端联机」。Worker 提供网页与 WebSocket，Durable Object 保存棋室。部署需要自己的 Cloudflare 账户；使用前查看账户的当期额度与计费设置。仓库修改不会自动部署。

## 平台

- Windows、Mac、Android、iPhone/iPad：使用现代浏览器打开部署地址。
- HTTPS 站点支持浏览器提供的安装到主屏幕或桌面功能。首次在线加载完成后，可离线使用人机和同屏模式；联机仍需访问对应主机。
- 现有 Windows WinForms 程序仍在仓库根目录。桌面和移动应用工程见 `native/README.md`，应用商店发行需单独签名。

## 对局与同步

两种联机共用 `src/room.mjs`，由主机裁定合法走法、计时、认输和和棋请求。联机默认双方各 10 分钟。服务端通过完整走棋记录恢复重复局面，并广播版本号和时钟。重连会尝试恢复当前浏览器标签页的座位。联机中不能悔棋；本地对局支持悔棋和复盘。

`src/ai-worker.js` 提供三个难度的限时搜索。`vite.config.js` 在构建时生成应用图标和离线资源清单，产物写入根目录的 `web`。
