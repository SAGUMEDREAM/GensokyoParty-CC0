# P-PROD-02 · 彩绘资源

2026-12-01，制作人授权在本机游戏制作中使用生成美术。由内置 image_gen 工具生成两张图集；工具未暴露底层模型版本，模型登记 UNKNOWN，无法确认 Image 2.6。没有下载商业游戏素材或安装额外工具。

原图保持在 Sources/Surfaces.png（1254×1254）及 Sources/Foliage.png（1456×1088）。前者依次为草地、岩壁、杉木、和纸；后者依次为阔叶、樱花、竹叶、绣球。以 Unity Texture2D 原生切分四象限，得到 Resources/Paper02 下八张实际游戏纹理；保留透明度，植被 Clamp、地表 Repeat、Mipmaps。提示词与 SHA-256 清单在 planning/evidence/P-PROD-02。

PaintedLandscape 为草岩坡度混合与岩壁三向投影。PaintedFoliage 直接执行透明剪裁，不依赖运行时才启用的 URP Lit 关键字，避免 Player 构建中变体剔除导致黑色矩形边缘。两者为自有源码；沿用项目暂定 CC0-1.0，不扩大 Unity Runtime 分发授权。

场景通过 Play01PaintedWorld.cs 在现有 PMap02 中创建，不重建场景 GUID；沿用现有可编辑建筑、角色与音效资源。本批没有新制 Blockbench 建筑模型或角色表情图。AI 生成素材仍需人工美术和发布权利审查，本机试玩通过不代表公开发布获批。
