# C++ 开源棋规库评估

## 目的

评估使用开源 C++ 棋规库替换或统一当前项目棋规实现的可行性。本文是后续处理的决策材料，不代表已经开始迁移。

## 项目现状

- Windows 桌面端使用 C# WinForms，棋规在根目录 `ChessEngine.cs`。
- 桌面棋规目前包含合法走法、将军/将死、王车易位、吃过路兵、升变、悔棋、棋谱记法、三次重复、50 回合和棋及子力不足判定。
- `online/src/room.mjs` 提供网页和 Worker 使用的 JavaScript 棋局逻辑；Worker 用它校验联机走棋。
- 网页依赖中也包含 `chess.js`。因此当前已经存在桌面 C# 与网页/服务端 JavaScript 两套棋规实现。
- 桌面 UI、棋钟、复盘、绘制和联机客户端与 C# 类型有直接关联。替换棋规库不等于重写 UI。

## 候选方案

### 方案 A：C++ `chess-library` 替换桌面棋规核心

`Disservin/chess-library` 是 C++17 单头文件库，提供棋局规则相关 API，并包含 PGN 支持。项目仓库标注 MIT 许可证。

- 优点：适合封装成独立 C++ 核心；接入体量相对小；可让桌面端逐步替换现有引擎。
- 代价：C# WinForms 调用 C++ 需要桥接层，例如 C ABI/PInvoke 或 C++/CLI；构建、调试和发布流程会增加一层。
- 限制：网页和 Cloudflare Worker 仍然运行 JavaScript 规则，因此会继续存在两套实现。
- 需要验证：库的历史状态模型能否满足重复局面、悔棋、棋谱以及现有 FEN/走法接口需求。不能只确认它能解析 FEN。

参考：[chess-library 仓库及文档](https://github.com/Disservin/chess-library)

### 方案 B：保留 `chess.js`，桌面端也调用 JavaScript 棋规

`chess.js` 已在项目依赖中，覆盖走法生成/验证、棋子移动、将军、将死和逼和等规则功能，许可证为 BSD-2-Clause。

- 优点：网页和 Worker 侧可继续复用现有库，减少 JS 规则重复；许可证较宽松。
- 代价：桌面端需要承载 JavaScript 运行时或启动独立规则进程，并定义 C# 与 JS 间的数据接口。
- 适用：更看重减少网页端与服务端规则维护，而非必须使用 C++。

参考：[chess.js 仓库](https://github.com/jhlywa/chess.js/)

### 方案 C：C++ 棋规库编译为 WebAssembly，共享给网页和 Worker

将 C++ 棋规实现编译为 Wasm，再让网页和 Worker 调用它，理论上可减少多套棋规实现。

- 优点：可让桌面端与 Web 侧以同一份 C++ 规则核心为基础。
- 代价：增加 Wasm 编译、JS 绑定、Worker 兼容、调试和部署复杂度；需要验证 Cloudflare Worker 的实际运行兼容性与性能。
- 适用：长期明确要统一 C++ 棋规核心，且愿意承担跨平台构建维护成本。

## Stockfish 不适合作为棋规库替代品

Stockfish 是通过 UCI 协议工作的对弈/分析引擎，主要用途是计算局面和选招。它不是适合直接替代应用内部棋局状态 API 的常规棋规库。若将 Stockfish 二进制随应用分发，还需遵守 GPLv3 的源码提供要求。

参考：[Stockfish 官方文档](https://official-stockfish.github.io/docs/stockfish-wiki/Home.html)、[Stockfish 仓库与许可说明](https://github.com/official-stockfish/stockfish)

## 初步建议

若目标是**替换 Windows 桌面端的 C# 棋规核心**，优先评估 `chess-library`，先保留 WinForms UI 和 JavaScript Worker。这样迁移范围可控，但需要接受桌面与 Web 侧仍然各有一套实现。

若目标是**让桌面、网页与联机服务共用一套规则实现**，再评估 C++/Wasm 方案。它的统一性更好，但成本明显高于仅替换桌面引擎。

在开始迁移前，建议先完成下列兼容性验证，并以当前 C# 引擎与 `chess.js` 的行为作为对照：

1. 初始局面、FEN 导入/导出、行棋方及走子计数。
2. 合法走法生成、将军、将死和逼和。
3. 王车易位、吃过路兵和四种升变。
4. 50 回合规则、三次重复及子力不足判定。
5. 悔棋后恢复棋盘、行棋方、易位权、吃过路兵目标和重复历史。
6. 棋谱 SAN 消歧、将军/将死标记及与现有 UI 的数据接口。
7. C++ 库许可证与项目发行方式的兼容性。

## 后续决策记录

- 目标范围：待定（仅桌面核心 / 所有端共享）。
- 候选实现：待定。
- 是否进入原型验证：待定。
- 是否启动迁移：待定。
