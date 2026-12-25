# 仿生石 · Simulant

## .11-online.8-preview.3 · 绝龙诗 P6 十字火走位

[下载预览版 DLL 和绝龙诗 P1～P7 战黑白学全阶段表](https://github.com/Leoar15/Simulant/releases/tag/v0.5.0.0-tea-practice.11-online.8-preview.3) · 联机全队请使用同一份 DLL。

把黑龙放在画面上方。进入安全角后，横向靠场中、纵向靠场边起跑。**前三下都在这个角内**，沿斜线走到另一边。第一批十字炸完再出角，第四下分摊后回中。原版和莫古力共用这条路线，末段各自的分散、分摊分工保持不变。

## .11-online.8-preview.2 · 三绝全程单人练习与绝龙诗 P6 修复

- **绝巴哈、绝神兵、绝亚**新增 25 个连练起点。选择岗位后，七名模拟队友按分工移动。可整本连练或只练一段，失误标叉后继续。详见[三绝全程练习](三绝全程练习.md)。
- **绝龙诗 P6 邪念之炎**修复了地火跟着点名者移动的问题。地火按死亡轮回命中时的位置落下，保留 0.97 秒的显现延迟。最新走位见上方 preview.3。

以上更新已包含在 main 分支源码中。下方 .7 正式版下载不含这些改动。绝龙诗联机请确保全队使用同一份 DLL。

## 绝龙诗联机 · .11-online.7 房主首次激活

**公网联机全员须向管理员私下领取 Simulant.Relay.txt，放在 DLL 旁后重启 ACT。** 只有房主首次建房需要 32 位激活码，队员仍用六位房间码加入。[更新说明与首次激活指南](房主首次激活说明.md) · [自建中转授权管理](Relay/房主授权管理.md)

[下载 Simulant.dll](https://github.com/Leoar15/Simulant/releases/download/v0.5.0.0-tea-practice.11-online.7/Simulant.dll) · [下载战黑白学练习表](https://github.com/Leoar15/Simulant/releases/download/v0.5.0.0-tea-practice.11-online.7/DSR-P1-P7-WAR-DRK-WHM-SCH.xlsx) · [更新说明与全程联机指南](绝龙诗全阶段联机减伤说明.md) · [全阶段单人练习](绝龙诗全阶段减伤说明.md)

**2～8 人在同一间房里从任意阶段练到 P7 狂暴。** 全员更新 DLL，打开 **P1 → 绝龙诗 P1～P7 全程减伤与奶轴**，每人选不同的「本人位置」。房主选一次全阶段 Excel，设置起点和冷却模式，点「绝龙诗联机」开房。队员无需导表。真人自行放技能，AI 补齐空位。每段结束后全队自动转场，分阶段和全程都有成绩。

「跨阶段技能冷却」默认保留。**第一次用附件建议选「重置」**，只在 P 数变化时刷新冷却。战黑白学表按独立阶段编排，共 301 项，可沿用 .11-online.5 的文件。只练一 P 时选对应的「减伤与奶轴（单人 / 联机）」。

## 绝龙诗联机

[直接下载 Simulant.dll](https://github.com/Leoar15/Simulant/releases/download/v0.5.0.0-tea-practice.11-online.7/Simulant.dll) · [公网联机与排错指南](绝龙诗联机说明.md)

**上海中转支持 2～8 人，无需安装 Tailscale。** 全员加载同一份 DLL，选择相同预设和攻略、不同职能。点击「绝龙诗联机」，保持「使用 Tailscale」未勾选。房主创建房间并私发六位码，队友填码加入。房主先点「测试走位」，通过后点「开始练习」。原有 Tailscale 模式仍可用。

单练走位时可选各阶段的完整练习。P2 雷枪接圣杖，P4 龙眼接回溯，P5 一运接死刻，三项按莫古力攻略连续练习，到本阶段结束为止。连练沿用已有机制，段间有五秒准备时间。单人无需组网。多人请参阅[联机说明](绝龙诗联机说明.md)，使用同一份 DLL。旧版 .11 Release 不含联机功能。

本版基于 [akitokunnn/Simulant 的 74e1c06](https://github.com/akitokunnn/Simulant/tree/74e1c0673f74f8877e0c4bacdf9e4bab0db54c58)，保留单人绝伊甸，新增以下走位练习。产品版本为 `0.5.0.0-tea-practice.11-online.7`。

| 副本 | 区域 ID | 练习内容 |
| --- | --- | --- |
| 绝亚历山大 | 887 | P1.5 一运麻将（1256 分组）、P3 二运麻将（次元断绝阵列，09STOP） |
| 绝龙诗 | 968 | 减伤与奶轴可分阶段或 P1～P7 连练。纯走位可选 P1～P6 重点机制连练或各阶段独立练习 |
| M12S 本体 | 1327 | 4A1 标点，一运传统式，四运盗火改。可选全程或分段练习 |

上述练习中，走位失误时会显示红叉，时间轴继续推进。绝龙诗连练按练习时间轴运行，省略部分机制和过场。

### 编译联机版

玩家可直接下载本仓库 Release 的 DLL。自行编译默认不包含公网中转地址，启用六位房间码可使用私发配置或[配置自己的中转服务器](构建说明.md)。下文链接的上游发布包不含这些新增练习。在 Windows 上安装 Git、.NET SDK 和 .NET Framework 4.8 开发包后，运行以下命令。

```powershell
git clone --recurse-submodules https://github.com/Leoar15/Simulant.git
cd Simulant
dotnet build Simulant/Simulant.csproj -c Release -p:Platform=AnyCPU
```

在 ACT 中加载编译生成的 `Simulant.dll`。如需替换旧版，请先退出 ACT。

## 上游单人绝伊甸版

这个 fork 基于 MnFeN 开发的仿生石，新增了「单人绝本」预设。你可以带七名模拟队友从绝伊甸 P1 一路打到 P5，体验阶段转场、BGM 和团灭重开，也能用 ACT 时间轴辅助练习。它是纯 ACT 插件，无需卫月。感谢原作者和上游贡献者。[上游项目 MnFeN/Simulant](https://github.com/MnFeN/Simulant)

- 从 [单人版 Releases](https://github.com/akitokunnn/Simulant/releases) 下载 `Simulant.dll`，也可下载 ZIP 后解压。使用 64 位 ACT 和 FFXIV 解析插件，在 ACT 的插件列表加载该 DLL。如果已安装仿生石，退出 ACT 后替换旧 DLL，再启动 ACT。单人版通过这个 fork 的发布页手动更新。
- 等待插件连接游戏，进旅馆后开启防火墙，选择绝伊甸的「单人绝本」预设，加载区域后点击「开始模拟」。
- P5 后半段和过本演出沿用上游脚本，这段没有回放，原版已经做完整了。P1 乐园绝技在回放里每次都随到火属性，所以雷属性那一套（罪雷和雷属性二、三人塔）的范围数据是参考 BossMod 补的。
- 本 fork 沿用 GPL-3.0 许可证。完整条款与第三方内容说明见 [LICENSE](LICENSE) 和 [COPYING.md](COPYING.md)。

- 基于 ACT、使用游戏内原生画面的 FFXIV 本地副本模拟插件。    
An ACT plugin for local FFXIV raid simulation using native in-game rendering.

- 在游戏内本地创建模拟队友和敌方，利用游戏原生的技能释放、动作和特效播放，由插件内的时间轴脚本驱动副本流程演出。  
Spawns simulated party members and enemies locally in the game client.   
Its timeline scripts drive the encounter using the game's built-in abilities, animations, and visual effects.

- 运行原理类似 Hyperborea、Brio 等卫月插件，副本演出均在客户端本地运行，无需搭建或连接私服。  
It works in a similar way to Dalamud plugins such as Hyperborea and Brio.   
Encounters run entirely on the client, with no need to set up or connect to a private server.

## 功能 · Features

- 本地副本模拟  
  Local duty simulation

- 本地生成假队友与敌人  
  Spawn local party members and enemies

- 原生动画与特效控制  
  Native animation and visual effect control

- 机制时间轴脚本  
  Timeline scripting for mechanics

- 玩家行为判定  
  Player behavior validation

## 状态 · Status

开发于 2026 年 2 月，仍处于开发阶段，欢迎合作。  

<img width="2222" height="1170" alt="image" src="https://github.com/user-attachments/assets/87dc9104-2b5c-417f-8415-e783bc945b87" />


## 使用说明 · Instruction

项目仍处于开发阶段，可能出现报错、闪退等现象，请严格遵循下述步骤使用。

> [!TIP]
> 如需使用本仓库的 .11 练习版，请按上文的编译步骤生成 `Simulant.dll`。

- 需要 64 位 ACT 和 FFXIV 解析插件（不再需要 Triggernometry、PostNamazu 等插件）。

- 将此插件 dll 加载至 ACT 的插件列表即可完成加载，可置于列表中比较靠后的位置。

  <img width="800" alt="image" src="https://github.com/user-attachments/assets/957070e3-1255-4859-8cc0-6a21c782e84b" />

- 插件启动后会准备已配置的客户端文件。当 FFXIV 解析插件绑定游戏进程时，仿生石会自动连接。连接失败时可点击“重试连接”。

> [!WARNING]
> 此插件与卫月平台的一些插件存在兼容性问题。
> 
> 如果遇到开启防火墙或进入副本时游戏崩溃、初始化出错等情况（如扫描不到某 Ptr），请尝试纯净启动，或仅开启卫月框架。

- 初始化完成后，进入任意旅馆地图，勾选“启用防火墙”。此功能与卫月插件 [Hyperborea](https://github.com/kawaii/Hyperborea) 类似。

  这会拦截除了心跳包以外的通用收发包，进入本地模式。

- 在左侧选择地图，或输入地图 ID；如果此地图有阶段/模拟的话可以在下拉列表中选择。

  如果要筛选目前已经定义的模拟，可在地图选择窗口界面中勾选 “仅显示含预设区域” 查看。

  <img width="800" alt="image" src="https://github.com/user-attachments/assets/042e777e-ca15-42cc-8b17-47abe33355c7" />

- 点击“加载区域”，等待地图加载结束后在右侧预设界面点击“开始模拟”。可在模拟中途点击“停止模拟”；停止会取消后续时间轴节点，等待当前动作返回后清理模拟实体。

- 结束后，取消勾选“启用防火墙”，即可返回旅馆中的原位置。

  若关闭失败，请根据日志处理后再次取消勾选以重试；仍有勾选表示清理尚未完成，不一定表示网络仍被完整拦截。重新初始化前需完成清理。

  加载区域中途失败时也会保留进入前的地图与位置；再次加载不会覆盖返回点，关闭防火墙前会尝试恢复。

- 如果此过程中有任何一步导致游戏崩溃，请记录问题并重启 ACT。

## 开发须知 · Development Notes

- **自定义机制**
  
  可以先做成插件内置的 C# 示例预设（demo），放在 [`Simulant/Content`](Simulant/Content) 下单独提 PR。
  
  项目还在补齐不同类型的机制。后续计划采用 C# 脚本，公开脚本 API 会在实际预设中逐步确定，但不是目前的主要方向。

- **使用 AI 辅助开发**：

  用 AI 生成模拟只是最简单的一步，AI 一晚上就可以写出七绝的草稿。
  
  请在提交 PR 前通读并复核改动，精简写法到人类可参与维护的程度。

  需要能解释关键设计取舍；确保每一处新增内容都是必须的，而非防御性编程；代码应遵循已有同类代码的规范。

- **复现已有高难副本**：

  首先请确保已理解整个机制的原理、时间轴、几何参数、判定标准。
  
  项目包含回放提取工具，可以生成 JSON 时间轴及 C# 代码草稿。
  
  请在此基础上完善代码，对照游戏回放、ACT 日志或实战记录，在游戏内核对时序和演出、不同职能玩家的路径、模拟队友的行为。

## 致谢 · Acknowledgements

此插件的开发借鉴了大量 Dalamud 仓库，建立在前人在 FFXIV 客户端、游戏数据和模拟工具方面研究的基础之上。

特别感谢以下 Dalamud 及 ACT 项目的作者与贡献者：

- [FFXIVClientStructs](https://github.com/aers/FFXIVClientStructs)提供了客户端结构与原生函数定义。
- [Lumina](https://github.com/NotAdam/Lumina) 和 [EXDSchema](https://github.com/xivdev/EXDSchema) 支撑了游戏资源读取与数据表解析。
- 网络包结构与字段语义参考了 [Sapphire](https://github.com/SapphireServer/Sapphire)、[Machina](https://github.com/ravahn/machina) 和 [BossMod](https://github.com/awgil/ffxiv_bossmod)，部分技能范围判定也参考了 BossMod。
- [Kodakku Assist](https://github.com/Karlin-Z/KodakkuAssistScriptLibrary) 、[NyaDraw](https://github.com/NiGuangOwO/DalamudPlugins/tree/main/plugins/NyaDraw)、[Daily Routines](https://github.com/Dalamud-DailyRoutines/DailyRoutines) 为游戏原生 VFX 绘制与其他游戏资源的调用提供了重要参考。 
- 卫月端模拟器 [AnoMech](https://github.com/anomek/AnoMech) 的实现帮助完善了小队更新等底层逻辑。 
- 在客户端本地进入副本的实现参考了 [Hyperborea](https://github.com/kawaii/Hyperborea)。
- 项目早期的本地实体生成参考了 [Brio](https://github.com/Valentine-Tools/Brio)。
- [Advanced Combat Tracker](https://advancedcombattracker.com/) 及国服维护者 [萌新科技研究所](https://act.diemoe.net/) 提供了插件宿主的支持。
- [PostNamazu](https://github.com/Natsukage/PostNamazu) 为通过 ACT 与游戏进程交互提供了重要的早期参考。
- 回放读取参考了 [Hypostasis](https://github.com/UnknownX7/Hypostasis) 和 [ARealmRecorded 的读取代码](https://github.com/UnknownX7/ARealmRecorded)。

## 开源许可

Simulant 的原创代码使用 GPLv3（`GPL-3.0-only`）开源协议。使用者可自由使用、修改此项目。

再次分发时，需同样遵从 GPLv3 开源协议，提供对应版本的完整源码；如有修改，需注明修改。

第三方内容说明见 [COPYING.md](COPYING.md)，完整条款见 [LICENSE](LICENSE)。

