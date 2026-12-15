# Cloudflare Pages 部署

这是静态网站，可免费托管在 Cloudflare Pages。Windows 桌面游戏通过页面中的 `downloads/ChessGame-Windows.zip` 提供下载。

## 发布

1. 将此项目推送到 GitHub 或 GitLab。
2. 在 Cloudflare 控制台选择 **Workers & Pages → Create → Pages → Connect to Git**，连接仓库。
3. Framework preset 选择 **None**；Build command 留空，Build output directory 填 `/`。
4. 保存并部署。之后推送到默认分支会自动更新网站。

也可以在本地使用 Wrangler 发布：安装 Node.js 后运行 `npx wrangler pages deploy . --project-name chess-game`。

## 下载说明

下载包是 Windows x64 的框架依赖版，需要安装 **.NET 10 Desktop Runtime**。用户解压后运行 `ChessGame.exe`。网站目前使用 Google Fonts 载入字体；网络不可用时会自动使用系统字体。网站托管不运行 C# 桌面程序。
