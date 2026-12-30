# GensokyoParty · 幻想乡派对

《东方Project》非官方二次创作。包含 Unity 棋盘、共享 C# 规则、手机控制器和服务端源码，以及 AI 辅助生成的美术素材。

## 开发

使用 Unity 6000.3.31f1 打开仓库根目录，等待包还原。保留 Shared 目录与 Packages 的相对位置。可从 Assets/GensokyoPartyMap02/Scenes/PMap02.unity 查看棋盘，网页端场景位于 Assets/GensokyoPartyWeb/Scenes/StageWeb.unity。

使用 .NET 8 SDK 在根目录运行舞台规则测试。

```sh
dotnet run --project tests/Stage/Stage.csproj
```

此版本为源码快照，不含 Unity Runtime、预编译客户端或内部开发记录。部分辅助脚本依赖开发机路径和本地工具，使用前请调整。

## CC0 1.0 Universal

SAGUMEDREAM 将本版本中有权处分的原创代码、文字及素材按 [CC0 1.0](LICENSE) 贡献给公共领域。在法律允许的范围内，使用这些内容无需署名。旧版已授予的许可继续有效。

以下权利由原权利人保留，CC0 不覆盖这些内容。

- 东方Project 原作、角色及设定归上海爱丽丝幻乐团 / ZUN 所有。使用相关衍生素材请遵守[官方二次创作指南](https://touhou-project.news/guideline/)。
- [思源黑体](Assets/GensokyoPartyArt/V06/fonts/LICENSE.txt) 与 [Liberation Sans](Assets/TextMesh%20Pro/Fonts/LiberationSans%20-%20OFL.txt) 适用各自的 SIL Open Font License。
- Unity、TextMesh Pro、示例资源、着色器及依赖包遵循各自条款。参见 [EmojiOne 署名说明](Assets/TextMesh%20Pro/Sprites/EmojiOne%20Attribution.txt)。
- AI 生成内容可能涉及第三方权利，使用者需自行确认具体用途的授权。
