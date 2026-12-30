# M0 灰盒样例

此样例为 M0-03 的编辑器生成源码。每次生成使用共享图 fixture 的 24 个节点、24 条主路及 3 条有向捷径，生成 8 区中的 30 个立体简模、6 个透明二维棋子和一台正交斜俯视相机。

## 获批后的人工接入

1. 在当前 Unity 6000.3.29f1 的 Package Manager 中选择 **Install package from disk**，打开仓库 `Shared/com.gensokyo.gamecore/package.json`。核对项目解析到 `com.gensokyo.gamecore` 0.1.0，本地引用预期为 `file:../Shared/com.gensokyo.gamecore`。保留 Unity 创建的 `.meta`，核对依赖锁差异。
2. 在已批准的 manifest 改动中将 `com.gensokyo.gamecore` 加到顶层 `testables`，保留其他项。打开 Test Runner 的 **EditMode**，运行 `GP.GameCore.EditModeTests` 的两条用例并检查 Console。
3. 在 Package Manager 选中该包，从 **Samples** 导入 **M0 Graybox**。运行 **Gensokyo Party > M0 > Generate Graybox Scene**。脚本将目标场景及物料写到新建的 `Assets/GensokyoPartyM0Graybox` 或 Unity 分配的唯一后缀目录，Console 会显示实际路径。
4. 单独打开输出中的 `M0Graybox.unity`。在 Hierarchy 检查 `M0 Graybox/Nodes` 下的 `00`–`23` 节点锚点，`Routes` 下按 edgeId 命名的 27 条路线，`Regions` 下的 8 区共 30 个简模，以及 `2D Seats` 下的 6 个 SpriteRenderer。用 Game 视图检查透底、正交取景、捷径箭头及区域配色。

生成器只保存目标场景和新建资源。场景生成过程中如遇错误，保留该目录供诊断。再次运行会分配新目录。导入多个版本的样例时仅保留一份活动的 `graybox-layout.json`，以保证生成器能唯一定位布局。

## 绑定和来源

节点和路线的对象名对应共享 `nodeId`、`edgeId`，供后续展示绑定。几何位置和颜色保存在编辑器样例中。独立测试中的源图为 `tests/M0Graph/board-v1.json`，会话向量来自 `tests/M0Session/generate_snapshot_vector.py`。从仓库根目录运行 `python tests/M0Prep/check_prep.py --refresh-fixtures` 更新包内镜像，运行 `python tests/M0Prep/check_prep.py` 按 SHA-256 复核。资产登记见同目录 CSV。

节点拾取、骰子和移动演出、同格偏移及异变展示属于后续可玩灰盒验证。
