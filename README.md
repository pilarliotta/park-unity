# Honey Locust Park

纽约东 59 街与第一大道公园改造的可编辑 Unity 工程，包含桥体与街道、花园、高台与楼梯、自行车停车区和户外健身设施。

## 打开场景

1. 将整个仓库克隆到本地。
2. 在 Unity Hub 中选择 **Add → Add project from disk**，选择包含 `Assets`、`Packages` 和 `ProjectSettings` 的仓库根目录。
3. 使用 **Unity 6000.6.12f1** 打开工程。首次打开时等待资源导入，然后在 Project 面板双击 [HoneyLocustPark 场景](Assets/Scenes/HoneyLocustPark.unity)。
4. 点击 **Play** 进入第一人称漫游。角色眼高为 1.6256 米（64 英寸）。

| 操作 | 按键 |
|---|---|
| 行走、环顾 | WASD、鼠标 |
| 快走 | 按住 Shift |
| 返回出生点 | R |
| 释放或重新捕获鼠标 | Esc、点击游戏画面 |

## 编辑与构建

日常编辑直接在场景中进行。`Assets/Park` 存放网格、材质和纹理，`Assets/Scripts` 存放第一人称控制与漫游脚本。`Conversion` 存放编辑器重新导入所用的数据和实走路线。

在 Windows 上可通过 **Honey Locust Park → Build Windows walkthrough** 构建独立漫游程序。输出位于工程目录旁的 `Walkthrough` 文件夹。
