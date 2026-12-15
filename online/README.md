# Cloudflare 联机服务原型

此目录提供可部署的浏览器联机原型和房间服务端，基于 Cloudflare Worker + Durable Objects（WebSocket）。网页支持创建/加入棋室、合法走法提示、升变、翻转棋盘、棋谱、邀请链接与断线重连。Windows 桌面端也可连接相同 Worker；服务器校验回合和合法棋步并保存局面。

## 推荐落地步骤

1. **服务端**：一个 Durable Object 对应一个房间；Worker 负责 `/ws?room=房间码` 路由；DO 维护 FEN、棋步历史、玩家座位和连接状态。现有 `ChessEngine` 保留为桌面端引擎，服务端用 `chess.js` 做相同的合法棋步校验。
2. **客户端**：网页和 Windows 桌面端都连接 `/ws?room=房间码`。首位连接者自动占白方，第二位占黑方，后续连接只能观战。桌面端在“联机”窗口输入部署后的 Worker 地址，并创建或加入六位房间码。
3. **后续功能**：超时与重连、认输/和棋、观战、对局回放；增加消息速率限制、过期房间清理与服务端对局结束判定。
4. **免费部署核实**：使用 Cloudflare Workers Free 和 Durable Objects 前，需在自己的账户控制台确认当期额度、DO 是否可在 Free 计划使用及超额处理策略。免费额度与计划条款可能调整；若账户不允许 DO 免费调用，就不能承诺全程零成本。

当前原型保存房间状态，并用随机 token 支持重连回座位；公开状态只包含玩家座位是否已加入，不广播 token。桌面端会将重连 token 和 Worker 地址保存在当前 Windows 用户的本地应用数据目录。服务端尚未包含认输/和棋请求、时钟、账号系统或生产级滥用防护，因此桌面联机局暂不提供棋钟、悔棋和认输。网页客户端使用 `chess.js` 做交互提示，Worker 在服务端再次校验棋步。

## 部署

需要安装 Node.js。进入 `online` 目录：

```powershell
npm install
npx wrangler login
npm run deploy
```

部署脚本先用 Vite 构建网页到 `web`，再由 Worker 同时提供静态资源和 `/ws` WebSocket 端点。开发网页运行 `npm run dev`；开发 Worker 服务运行 `npm run build` 后再运行 `npx wrangler dev`。Worker 需要 Cloudflare 账户；不需要自备服务器。

## WebSocket 协议

连接 `wss://<worker-host>/ws?room=ABC234`。服务端发送 `welcome`（包含 seat、token、state），之后通过 `state` 广播完整局面。断线重连时附加 `token` 查询参数。客户端发棋步：

```json
{"type":"move","from":"e2","to":"e4"}
```

升变可加 `"promotion":"q"`（也可为 `r`、`b`、`n`）。每个房间最多两名玩家，其余连接为观战者。房间码只适合原型，不应被视为身份验证凭据。
