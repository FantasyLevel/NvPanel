# NV Panel 设计规范与实现说明

本文档记录 NV Panel 的视觉设计、信息架构、技术选型、核心实现、跨显卡兼容策略与扩展方式，方便其他人复用设计或继续开发。

![概览](screenshots/overview.png)

## 1. 目标与约束

- **目标**：在无法安装 NVIDIA App 的机器上，提供一个现代、易用、真正能改设置的 NVIDIA 显卡控制台。
- **目标环境**：64 位 Windows 10 1809+ / Windows 11；任意带可用 NVIDIA 驱动的显卡；目标电脑不需要 .NET SDK、Visual Studio 或 Windows App Runtime。
- **实测环境**：NVIDIA NVS 5400M（Fermi，2 GB）、驱动 389.08、Windows 10 Pro for Workstations Build 26300、1600×900@60Hz。
- **设计约束**：
  - 走 NVIDIA 官方驱动自带的 `nvapi64.dll`，不替换/不修改驱动文件。
  - 不依赖 NVIDIA App 或经典控制面板的私有 UI 自动化。
  - 界面在 1220×800 的默认窗口内完整展示，同时支持缩放与滚动。
  - 所有设置修改都必须可恢复；测试产生的临时数据必须清理。

## 2. 视觉风格

### 2.1 关键词

**克制、硬件感、可定制的强调色点缀**。默认外观是深色 + NVIDIA 绿；从 v1.3.0 起支持 `自动 / 浅色 / 深色` 主题与任意主题色，浅色主题使用白色半透明卡片 + 深色文字 + 浅色 Mica。参考现代 Windows 11 设置类应用与 GeForce Experience 的卡片化布局，不使用臃肿的渐变或游戏化装饰。

### 2.2 颜色 Token

| Token | 值 | 用途 |
|---|---|---|
| `Accent` / `SystemAccentColor` | `#76B900` | NVIDIA 品牌绿：主按钮、选中态、强调数字 |
| `AccentBright` | `#9BE02A` | 深色背景上的高亮绿：关键数值、选中文字、边框 |
| `AccentSoft` | `#1F76B900` | 选中导航背景、浅绿卡片底 |
| `AccentBorder` | `#6076B900` | 选中导航与胶囊边框 |
| `TextPrimary` | `#F7F9F4` | 标题、数值 |
| `TextSecondary` | `#A9B2A3` | 说明文字、未选中导航 |
| `TextTertiary` | `#6F7869` | 辅助说明、脚注 |
| `Card` | `#0DFFFFFF` | 卡片底（约 5% 白，叠在 Mica 上） |
| `CardBorder` | `#17FFFFFF` | 卡片 1px 描边 |
| `Blue` / `Amber` / `Purple` | `#56B1FF` / `#FFBE55` / `#B999FF` | 显存、时钟、DVC 等分类色 |
| `Red` | `#FF7070` | 错误提示 |

- 默认主题为**深色 + NVIDIA 绿 `#76B900`**；`Palette` 中上述画刷与 `App.xaml` 中对应资源均为**可变画刷**，由 `ThemeManager.Apply()` 按当前主题/主题色原地更新 `Color`，并在变更后重建页面以刷新创建时派生的颜色。
- 浅色主题 Token：Card `#B8FFFFFF`、CardBorder `#16000000`、TextPrimary `#182015`、TextSecondary `#4D5949`、TextTertiary `#7B8677`、SidebarSurface `#66FFFFFF`、Toast `#FFFFFF`；Blue/Amber/Purple/Red 换成适合白底的深色版本（`#1D6FE0` / `#B26A00` / `#6D3FD1` / `#D13438`）。
- 派生规则：`AccentBright`（强调文字）在深色主题下把 HSV 的 V 向 1 提亮 55%，在浅色主题下压缩到 `clamp(V×0.64, 0.30, 0.62)` 保证白底可读；`AccentHover = accent + 14% 白`，`AccentPressed = accent + 14% 黑`；`OnAccent` 按黑/白对比度自动选取（NVIDIA 绿、黄色等亮色用深色文字，蓝/紫/深色用白色文字）。
- 同时更新 `SystemAccentColor/Light1-3/Dark1-3` 颜色及 `AccentButtonBackground*`、`AccentFillColor*`、`AccentTextFillColor*`、`ToggleSwitchFillOn*`、`SliderTrackFillSelected*`、`SliderThumbBackground*` 等画刷资源，让 WinUI 内置主按钮、开关、滑块、焦点也跟随主题色。
- 背景：Windows 11 使用 `MicaBackdrop`（随 `RootGrid.RequestedTheme` 切换深浅），根 Grid 透明以透出桌面壁纸；Windows 10（Build < 22000）或 Mica 失败时，回退为深色 `#10160E → #090C09` 或浅色 `#F2F6EE → #E5ECE1` 的斜向渐变。

### 2.3 字体与层级

- 字体：系统默认（中文为 Microsoft YaHei UI，英文为 Segoe UI Variable / Segoe UI），不内嵌字体文件。
- 页面标题 28px SemiBold；卡片组标题 15–16px SemiBold；设置项名称 14px SemiBold；正文/描述 12–13.5px；大数值 24–38px SemiBold；页内小标签 11–12px。
- 中文界面文案统一使用“设置/配置/显卡”等自然表达，避免机器翻译腔。

### 2.4 布局与组件

- **窗口**：1220×800，居中显示。标题栏高 48px，自定义拖拽区域；系统最小化/最大化/关闭按钮保留（`AppWindow.TitleBar` 设为透明底、白字、高标题栏）。
- **侧边栏**（224px，`#26000000` 半透明底 + 右边 1px 分隔线）：
  - 顶部：`控制中心` 标题 + 显卡型号
  - 中部：6 个导航项（概览 / 显示 / 3D 设置 / 风扇 / 驱动程序 / 面板设置），44px 高、圆角 10px；选中时浅绿底 + 绿描边 + 亮绿图标文字；驱动程序和面板设置之间用 1px 分隔线区分。显示、3D 设置、风扇、驱动程序 可在「面板设置」中隐藏，概览与面板设置始终显示
  - 底部：状态卡片——连接状态与驱动版本、实时温度（19px）、GPU 占用与显存、版本号
- **卡片**：圆角 16px、1px 半透明白描边、内边距 16–26px、无重阴影，依靠层次与描边区分区域。
- **气泡徽章（Badge / Chip）**：统一使用圆角 8px 的圆角矩形气泡（不再使用 `CornerRadius=999` 的椭圆/pill）；水平内边距 10px、垂直 3.5–4px，文字不换行，**宽度完全由字体内容自然撑开**，不设固定宽度。标题栏「NVIDIA 显卡控制台」、概览页「实时监控」、按钮与能力标签均复用这一规则；以后切换英语等更长文案时气泡会自动变宽，不会出现文字被椭圆挤住或截断。
- **概览**：
  - Hero 卡片：左侧品牌徽章、GPU 名称（32px）、副标题、三枚胶囊（驱动 / VBIOS / PCI ID）；右侧 150×150 Canvas 绘制的温度仪表（132px 圆环、66px 半径弧线、圆角线帽），弧长按 `(温度-范围下限)/(范围上限-下限)` 计算，≥70°C 变琥珀色、≥85°C 变红。圆环内部只放温度数值与“GPU 温度”标签；传感器范围文本（`范围 30–127°C` / `Range 30–127°C`）放在圆环正下方、环外，避免中英文不同长度文本与圆弧相撞。
  - 四等分统计卡：核心占用、显存占用、核心频率、显存频率；每张卡由彩色字母图标块 + 标签 + 24px 数值 + 进度条/说明构成。
  - 底部双卡：当前显示（1600×900、刷新率/色深/设备名、显示器/适配器/数字振动、管理按钮）与快捷操作（调整 3D、恢复全局默认、Windows 显示设置、经典控制面板）。
- **显示**：左右双卡。左卡为显示模式（大号当前模式、分辨率/刷新率下拉框、提示文字、主按钮+还原按钮、InfoBar 反馈）；右卡为数字振动（38px 百分比、默认徽章、描述、Slider、刻度标签、饱和度色带预览、恢复按钮、状态）。底部通栏显示信息卡（适配器、显示器、设备名、驱动、可用模式数、色深）。
- **3D 设置**：顶部为分段切换（全局设置 / 程序设置）与操作按钮（恢复默认 / 删除配置 / 添加程序）。程序模式包含搜索框与最多显示 40 条结果的列表（自定义配置优先，预设在后）；选中后显示配置摘要条与分组设置卡。每个设置行为“名称 + 已自定义徽章 + 描述”左对齐，“圆角下拉框”右对齐；最后一行无底边线。
- **风扇**：驱动支持控制时显示四张统计卡（当前转速 RPM / 当前档位 / 控制模式 / 风扇数量）、控制卡（38px 目标百分比、30–100% Slider、最低/最高刻度、“应用手动转速”主按钮 + “恢复自动控制”按钮、InfoBar 状态）、风扇明细卡（每个风扇的 RPM、档位与驱动范围）与安全机制说明卡。驱动不支持时只显示一张说明卡：标题、检测结论、能力检测摘要，以及“笔记本风扇通常由主板 EC 管理”的解释。
- **面板设置**：五张卡片——**主题与颜色**（自动/浅色/深色三枚模式按钮 + 8 个 34px 圆形预设色块 + “自定义颜色…”按钮 + 当前主题色文本；自定义颜色打开 ContentDialog：220×220 HSV 色环、所选颜色预览/Hex、明度 Slider、应用/取消）；界面语言（两张 236×62 的语言选择按钮，原生语言名 + 副标题，选中项主题色描边 + 对勾）；显示的页面（4 行 ToggleSwitch）；概览页组件（3 行 ToggleSwitch）；数据与恢复（`settings.json` 路径、说明、恢复默认按钮）。切换立即生效；语言/主题/主题色切换会重建全部页面。
- **驱动程序**：Hero 卡片（名称、驱动/分支/显存、三枚胶囊、GPU 图标块）；左侧“硬件与驱动”键值表，右侧“NVAPI 能力检测”列表（状态点 + 名称 + 实时值 + 可用/不支持徽章）；底部工具卡（经典面板、Windows 显示设置、复制诊断信息、免责声明）。
- **反馈**：3D 设置页底部居中 Toast（2.6 秒自动消失），成功为绿、失败为红；显示页用 InfoBar；删除配置用 `ContentDialog` 确认，默认按钮为“取消”。

### 2.5 关键 XAML/C# 资源

- `App.xaml`：颜色/画刷 Token、`CardStyle`、`NavButtonStyle`、`GhostButtonStyle`、`SettingComboStyle`、`SettingRowStyle`、`XamlControlsResources`。
- `Ui.cs`：提供 `Ui.T`（TextBlock）、`Ui.Card`、`Ui.Badge`、`Ui.IconTile`、`Ui.PrimaryButton`、`Ui.GhostButton`、`Ui.PageHeader`、`Ui.Bar` 等工厂方法，页面全部用 C# 构建，减少 XAML 文件数量与编译期绑定问题。

## 3. 技术架构

### 3.1 选型

| 层 | 技术 | 说明 |
|---|---|---|
| UI | WinUI 3 / Windows App SDK 1.6.250602001 | 原生 Fluent 控件、Mica、自定义标题栏 |
| 运行时 | .NET 8（net8.0-windows10.0.19041.0） | 自包含发布，x64 |
| 打包 | `WindowsPackageType=None` + `WindowsAppSDKSelfContained=true` + `SelfContained=true` | 免安装、免 MSIX、免运行时安装 |
| 硬件接口 | NVAPI（`nvapi64.dll` 的 `nvapi_QueryInterface`） | 无编译期依赖，全部通过函数 ID 动态取指针 |
| 驱动设置 | DRS（Driver Settings，NVAPI 子接口） | 读写 NVIDIA 驱动配置数据库 |
| 显示模式 | Win32 `EnumDisplaySettingsW` / `ChangeDisplaySettingsExW` | 与系统显示设置同源，兼容性最好 |

> 机器上没有可用的 Visual Studio（D 盘 VS 安装被 NTFS 损坏破坏），所以使用独立 .NET 8 SDK + `EnableMsixTooling=true` 让 Windows App SDK 自带的 MSIX/PRI 任务接管资源生成，避免依赖 VS 的 AppxPackage 任务。

### 3.2 分层

```
Views (XAML-less C# UserControl: 概览 / 显示 / 3D 设置 / 驱动程序)
        │  事件、定时刷新、Toast/InfoBar/ContentDialog
        ▼
NvContext（NVAPI 实例、最近一次遥测、Updated 事件）
        │
        ├── Core/NvApi.cs         GPU 信息 / 遥测 / 显示器 / 数字振动
        ├── Core/NvDrs.cs         DRS 会话 / 配置枚举与创建 / 16 项设置 / 可用性
        └── Core/DisplayNative.cs Win32 分辨率与刷新率
```

### 3.3 NVAPI 互操作（Core/NvApi.cs）

- 通过 `[DllImport("nvapi64.dll", EntryPoint="nvapi_QueryInterface")]` 取函数地址，再 `Marshal.GetDelegateForFunctionPointer<T>` 转成委托；所有函数指针保存在数组中防止被回收。
- 结构体使用 `[StructLayout(LayoutKind.Sequential, Pack = 8)]` 与 `Marshal.StructureToPtr` 手动编组（数组字段使用 `ByValArray`）。
- 结构版本字段统一按 `SizeOf(Struct) | (Version << 16)` 计算（与 NVAPI 约定一致）。
- 已使用接口：

| 功能 | 接口 ID | 备注 |
|---|---|---|
| Initialize / Unload | `0x0150E828` / `0xD22BDD7E` | 退出时 Unload |
| EnumPhysicalGPUs | `0xE5AC921F` | 取第一块物理 GPU |
| GPU GetFullName / GetVbiosVersionString / GetPCIIdentifiers | `0xCEEE8E9F` / `0xA561FD7D` / `0x2DDFB66E` | 设备信息；`DeviceId` 低 16 位为厂商 ID，高 16 位为设备 ID |
| SYS GetDriverAndBranchVersion | `0x2926AAAD` | 38908 → `389.08`，分支 `r387_00` |
| GPU GetThermalSettings | `0xE3640A56` | 先试 V2 再试 V1；取 target=1（GPU 核心）传感器 |
| GPU GetMemoryInfo | `0x07F9B368` | 已用 = Dedicated − Available |
| GPU GetDynamicPstatesInfoEx | `0x60DED2ED` | 域 0/1/2/3 = GPU / 帧缓冲 / 视频 / 总线 |
| GPU GetAllClockFrequencies | `0xDCB616C3` | V2/V1 降级；域 0 核心、4 显存、7 处理器、8 视频 |
| GPU GetTachReading | `0x5F608315` | 旧式单一风扇 RPM，不支持时忽略 |
| GPU ClientFanCoolersGetStatus / GetControl / SetControl | `0x35AED5E8` / `0x814B209F` / `0xA58971A5` | 现代逐风扇状态与手动/自动控制（可选接口，缺失时跳过）；结构 1704 / 1452 字节，版本 1 |
| GPU RestoreCoolerSettings | `0x8F6ED0FB` | 恢复驱动默认风扇策略的回退路径（可选接口） |
| EnumNvidiaDisplayHandle / GetAssociatedNvidiaDisplayName | `0x9ABDD40D` / `0x22A78B05` | 枚举 NVIDIA 输出 |
| GetDVCInfoEx / SetDVCLevelEx | `0x0E45002D` / `0x4A82C2B1` | 数字振动（结构 20 字节，版本 1） |
| DRS 各函数 | 见 `NvDrs.cs` | Create/Load/Save/Destroy Session、GetCurrentGlobalProfile、FindProfileByName、EnumProfiles、GetProfileInfo、CreateProfile、DeleteProfile、EnumApplications、CreateApplication、GetSetting、SetSetting、DeleteProfileSetting、EnumAvailableSettingIds |

- 遥测在主窗口的 `DispatcherTimer`（2 秒）里于 UI 线程调用 `NvContext.Refresh()`，结果写入 `NvContext.Telemetry` 并触发 `Updated`；概览、风扇页与侧边栏订阅后刷新。NVS 5400M 上单次读取约数毫秒。
- **可选接口解析**：`ClientFanCoolers*` 与 `RestoreCoolerSettings` 通过单独的 `TryGet<T>` 解析，函数不存在时返回 null 而不是初始化失败——老驱动（如本机 389.08）没有 FanCoolers 接口仍可正常启动。
- **GPU 名称归一化**：`GpuInfo.DisplayName` 在原始名称不以 `NVIDIA` 开头时补 `NVIDIA ` 前缀；UI 与诊断信息统一使用它，避免新驱动返回 `NVIDIA GeForce RTX …` 时出现重复前缀。
- **DVC 可用性**：枚举显示输出时只有 `GetDVCInfoEx` 成功才设置 `DvcAvailable = true`；显示页据此启用/禁用滑块，概览显示“当前输出不可用”。

### 3.4 DRS 实现（Core/NvDrs.cs）

**原生结构（实测驱动 389.08 验证）**

- `DRSProfileV1`：4116 字节；`ProfileName` 为 2048 个 WCHAR（4096 字节）。
- `DRSSettingV1`：12320 字节；两段 4100 字节的 `PredefinedValue` / `CurrentValue` unpadded union；DWORD 直接写前 4 字节。
- `DRSApplicationV1`：12296 字节；三个 2048 WCHAR 字段（appName / friendlyName / launcherName）。

**会话模型**

- 每次读写都在后台线程 `Task.Run` 中打开独立会话：`CreateSession → LoadSettings → 操作 → SaveSettings（仅写操作）→ DestroySession`。会话不跨线程共享，`lock (Sync)` 串行化 DRS 访问；避免句柄失效与脏数据。
- 不保留长期打开的会话；每次修改后立即保存，NVIDIA 控制面板/Profile Inspector 可立即看到。

**全局与程序配置语义**

- 全局配置通过 `GetCurrentGlobalProfile` 获取（实测名称为 “Base Profile”）。
- 读取：`GetSetting` 返回 `-160 (SETTING_NOT_FOUND)` 视为“未设置”；同时记录 `settingLocation`，只有 `location == 0 (CURRENT_PROFILE)` 且值不同于默认值时才显示“已自定义”。程序配置继承自全局的值会显示实际生效值，但不会误标为本地自定义。
- 写入全局：选择等于驱动默认值的选项时删除覆盖项；否则写入。
- 写入程序配置：**总是显式写入**所选值（包括等于目录默认值的选项），这样才能覆盖已有的全局设置；重置时逐个删除本程序管理的设置/伴随设置，使程序恢复继承全局/默认。
- 复合设置：`DrsSettingDef` 支持 `CompanionId`、`PrimaryValue`、`CompanionValue`、`ReadValue`。
  - 各向异性过滤：主设置 `ANISO_MODE_SELECTOR (0x10D2BB16)` + 伴随 `ANISO_MODE_LEVEL (0x101E61A9)`；应用控制= selector 0，关闭/2x/4x/8x/16x = selector 1 + level 0/2/4/8/16。
  - 环境光遮蔽：主设置 `AO_MODE (0x00667329)` + 伴随 `AO_MODE_ACTIVE (0x00664339)`；非关闭时同时写 active=1。
- 可用性：`LoadAvailableSettingIdsAsync` 调用 `NvAPI_DRS_EnumAvailableSettingIds (0xF020614A)` 得到驱动支持的设置集合；主/伴随设置任一不在集合中则该行置灰并显示“当前驱动不支持”。

**程序配置管理**

- `LoadProfilesAsync` 枚举全部配置（实测 3706 个 `numApps > 0` 或自定义的配置），读取名称、是否预设、应用数、设置数与每个配置的 exe 列表；排序为自定义优先、再按名称。
- 添加程序：`FileOpenPicker`（`InitializeWithWindow` 绑定主窗口句柄）选择 `.exe`；先按规范化路径（`/`→`\`、忽略大小写）匹配已有配置；找不到则创建唯一名称的新配置（`CreateProfile` gpuSupport=7 + `CreateApplication` 全路径 + 保存）。失败时回滚删除刚建的配置。
- 删除自定义配置：确认后 `DeleteProfile + SaveSettings`；预设配置禁止删除。

### 3.5 显示 Native（Core/DisplayNative.cs）

- `DEVMODEW` 结构（Unicode、220 字节）调用 `EnumDisplaySettingsW(ENUM_CURRENT_SETTINGS)` 读取当前模式，并枚举全部模式，过滤 32 位色、宽度 ≥640、刷新率 ≥30，按面积与刷新率降序去重。
- `Apply(width,height,hz)`：从当前 DEVMODE 出发，设置 `DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY | DM_BITSPERPEL`，先 `CDS_TEST` 验证，成功后 `CDS_UPDATEREGISTRY` 应用；返回可读的中文错误。
- 页面记录上一次模式，支持“还原上次”。实测 1600×900 → 1440×900 → 1600×900。
- 设备名称通过 `EnumDisplayDevicesW` 获取，例如适配器 `NVIDIA NVS 5400M`、显示器 `LCD 1600x900`。

### 3.6 数字振动（DVC）

- 初始化时对每个 NVIDIA 显示输出调用 `GetDVCInfoEx`，记录当前、最小、最大、默认值；`SetDVCLevelEx` 传入相同结构（current=目标值，min/max/default 用该显示器的实际值），调用后回读当前值更新缓存。
- 页面滑块范围/默认/刻度文本由显示器数据动态生成；拖动实时生效；分辨率切换后重新读取并同步滑块（驱动在模式切换后可能重置 DVC 状态显示）。

### 3.7 线程与生命周期

- 所有 UI 更新在 UI 线程；NVAPI 遥测在 `DispatcherTimer.Tick` 中执行；DRS 读写与配置文件枚举在 `Task.Run` 中执行并 `await` 回 UI 线程。
- `SettingsPage` 用递增的 `_activeToken` 丢弃过期的异步读取结果（快速切换配置时不会串数据）；读取期间设置面板半透明并禁用写入。
- 退出时停止定时器、取消订阅、调用 `NvAPI_Unload`。

### 3.8 风扇转速与手动控制

**能力探测顺序（每 2 秒随遥测一起执行）**

1. 若存在 `ClientFanCoolersGetStatus`：调用并解析最多 32 个风扇（`CoolerId / RPM / MinLevel / MaxLevel / Level`）；有风扇即 `HasFan = true`、`FanBackend = "NVIDIA FanCoolers"`。
2. 若同时存在 `GetControl` 与 `SetControl`：调用 `GetControl`，成功且条目数 > 0 时 `CanControlFan = true`，并读取 `ControlMode == 1` 判断当前是否手动；`GetControl` 失败或条目数为 0 则禁用控制。
3. 若第 1 步没有拿到风扇：回退 `GetTachReading`，成功则显示单一 RPM（`FanBackend = "Tachometer"`），但不提供控制。
4. 都没有：`HasFan = false`、`CanControlFan = false`，风扇页显示检测结论，能力页标注“不支持”。

**手动设定（`SetFanManual`）**

- `GetControl` 读出全部控制项 → 每个条目 `Level = clamp(percent, 0, 100)`、`ControlMode = 1 (manual)` → `SetControl` 写回。
- UI 侧最低档位为 `max(30, 驱动 CurrentMinLevel)`，避免把风扇设到停转或危险低转速。
- 仅对 `CanControlFan == true` 的显卡显示控制面板；本机 NVS 5400M 不开放该接口，因此该路径未在实体硬件上执行过，协议与结构参考 Afterglow 的开源实现及 `FanProbe` 结构尺寸校验（Status 1704 字节、Control 1452 字节）。

**恢复自动（`RestoreAutoFan`）**

1. `GetControl` → 所有条目 `ControlMode = 0 (auto)` → `SetControl`；
2. 若接口缺失或失败且存在 `RestoreCoolerSettings`：调用 `NvAPI_GPU_RestoreCoolerSettings(gpu, null, 0)`。

**安全机制（三层）**

- **温度看门狗**：`NvContext.Refresh()` 每次刷新时，若本程序处于手动风扇状态且 GPU 温度 ≥ 85°C，立即调用 `RestoreAutoFan`、清除手动状态、重新读取遥测，并通过 `FanAutoRestored` 事件让风扇页显示警告 InfoBar。
- **正常退出恢复**：`MainWindow.Closed` 先调用 `NvContext.RestoreFanOnExit()`，再卸载 NVAPI。
- **UI 明示**：风扇页始终显示“手动转速仅在本次运行期间生效、退出自动恢复、85°C 自动回退、崩溃/强杀时需手动恢复”的说明；`ControlHint` 与 InfoBar 实时反馈当前是否由本程序接管。
- 无法覆盖的边界：进程被任务管理器强杀、系统断电或蓝屏时不会执行退出恢复；驱动可能保留手动档位，此时重新打开应用点击“恢复自动控制”或重启即可。

### 3.9 面板设置、可见性与中英文本地化

**偏好存储（AppSettings）**

- `%LOCALAPPDATA%\NVPanel\settings.json`（System.Text.Json，缩进格式）；按当前 Windows 用户保存，不污染程序目录与驱动设置。
- 字段：`Language`（`en-US` 默认 / `zh-CN`）、`ThemeMode`（`auto` / `light` / `dark`，默认 `dark`）、`AccentColor`（`#RRGGBB`，默认 `#76B900`）、`ColorfulPalette`（默认 `true` = 彩色配置；`false` = 单色配置）、`MonitoringSpeed`（`slow` 2s / `normal` 1s 默认 / `fast` 0.5s）、`ShowOverviewStats`、`ShowDisplayCard`、`ShowQuickActions`、`ShowDisplayPage`、`Show3DPage`、`ShowFanPage`、`ShowDriverPage`，可见性默认全部 `true`。
- 文件缺失/损坏/不可读时静默回到默认值；非法语言/主题/颜色会被修正；每次修改立即 `Save()`。
- 事件：`LanguageChanged`（重建壳文本与全部页面）、`VisibilityChanged`（立即应用可见性并保存）、`ThemeChanged`（重新应用主题并重建页面）。`ResetToDefaults()` 重建默认对象并依次触发三个事件。

**可见性**

- `MainWindow.ApplyVisibilitySettings()`：隐藏侧边栏中对应 `Nav*` 按钮，并调用 `_overview.ApplyVisibilitySettings(cfg)`。
- 若当前页面被隐藏，自动切回概览；`SelectPage` / `IsPageAvailable` 双重兜底。
- `OverviewPage.ApplyVisibilitySettings`：控制统计卡片行、当前显示卡片、快捷操作卡片；只剩一张底部卡片时把该卡片移到第 0 列并让第 0 列占满宽度；同时隐藏卡片内指向已隐藏页面的“管理显示设置”“调整 3D 设置”按钮。

**语言切换流程**

1. `PanelSettingsPage` 点击语言按钮 → `AppSettings.SetLanguage("en-US" | "zh-CN")` → 保存并触发 `LanguageChanged`。
2. `MainWindow.OnLanguageChanged()`：`ApplyChromeText()` 更新标题、标题栏气泡、侧边栏标题/导航/页脚 → `CreatePages()` 清空并重新构造 6 个页面 → `ApplyVisibilitySettings()` → 恢复原页面（若被隐藏则回概览）→ 更新遥测。
3. 旧页面在移除时通过 `Unloaded` 取消 `NvContext.Updated` / `FanAutoRestored` 订阅；`MainWindow` 的定时器、NVAPI 会话与事件订阅只保留一份。

**字符串本地化（Loc，v1.9.3a 英文优先）**

- 源码中的界面字符串全部为**英文**：`Loc.T("English text")` 在英文模式（默认）下原样返回；切到简体中文时查询 `Loc.cs` 的 `Zh` 字典（英文键 → 中文译文），未命中安全回退为英文。`Loc.F(template, args)` 用于带参数的英文模板（如 `Saved: {0} → {1}`、`Driver {0}`）。
- 第一轮启动向导在设置尚未保存时预览语言，使用 `Loc.T(en, chinese)` / `Loc.T("Step {0} of 5", chinese)` 显式覆盖；向导中的中文字符串也统一放在 `Loc.cs`，代码里不再直接写中文界面文案。
- 自动翻译点：`Ui.T()`、`Ui.Badge()`、`Ui.IconTile()` 在创建时对英文文本调用 `Loc.T`，因此绝大多数静态标签、按钮、分组标题、DRS 设置名称/描述无需在调用处写翻译代码（DRS 选项文本在 `SettingsPage` 构造 ComboBoxItem 时显式 `Loc.T`）。
- 动态文本（遥测刷新、按钮事件、InfoBar、Toast、ContentDialog、异常说明）在赋值处显式使用 `Loc.T` / `Loc.F`；`DrsProfileInfo.Subtitle`、`DisplayNative` 返回消息、`NvApiException` 与风扇控制消息也会本地化。
- XAML 中仅 `MainWindow` 有少量静态英文兜底文案；全部带 `x:Name` 并在 `ApplyChromeText()` 中按当前语言重设。
- 新增语言只需在 `Loc.cs` 增加一个语言字典并在 `PanelSettingsPage` 增加一个语言按钮；布局全部为自适应（气泡宽度随文本、驱动页键值列宽在英文下加宽到 172px）。

### 3.10 主题、主题色与色环取色

**主题解析与切换**

- `ThemeManager.Apply(mode, accentHex)`：`mode == light` → 浅色；`mode == dark` → 深色；`mode == auto` → 读取 `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize\AppsUseLightTheme`。
- 依次计算并写入 `Palette` 的可变画刷（Accent/AccentBright/AccentSoft/AccentBorder/AccentHover/AccentPressed/AccentDisabled/OnAccent、Card/CardBorder/Stroke、Text*、SubtleFill/ControlBorder/RowDivider、SidebarSurface、ToastBackground、分类色），再更新 `Application.Current.Resources` 中的语义画刷、`SystemAccentColor*` 颜色与 WinUI 内置强调色画刷（见 2.2）。
- `MainWindow.OnThemeChanged()`：`ThemeManager.Apply` → `ApplyThemeToShell`（设置 `RootGrid.RequestedTheme` 为 Light/Dark；重建 `MicaBackdrop` 或浅/深渐变回退；更新 Logo 前景 `OnAccent`、标题栏气泡、侧边栏/状态卡/分隔线的主题透明色以及 `AppWindow.TitleBar` 按钮颜色）→ 销毁并重建 6 个页面 → 恢复当前页 → 刷新遥测。
- 自动模式：主窗口既有的 2 秒定时器每次 tick 比较 `ThemeManager.ResolveIsLight("auto")` 与当前 `Palette.IsLight`，不同则 `AppSettings.NotifyThemeChanged()`，从而无需重启即可跟随 Windows 深浅切换。

**配色方案：彩色配置 vs 单色配置**

- **彩色配置**（`ColorfulPalette = true`，默认，保留原外观）：强调色使用 NVIDIA 绿 `#76B900`，同时保留分类色——`Blue`（显存、16:9、LANG/PAGE 等图标块）、`Amber`（CLK、快捷操作、CFG 等）、`Purple`（MEM、DVC、HOME 等）；即“花花绿绿”的默认状态。色块行最左侧有“彩色配置”气泡按钮（四个彩色圆点 + 文字 + 选中对勾，`AutomationId = ColorMode_colorful`），只选中它，8 个单色色块都不选中。
- **单色配置**（`ColorfulPalette = false`）：点击任意色块（包括 NVIDIA 绿）或应用自定义颜色后进入；`ThemeManager.Apply` 把 `Palette.Blue / Amber / Purple` 全部设为该主题色派生出的 `AccentBright`，于是图标块、徽章、选中态、仪表弧、滑块、开关、主按钮等全部统一为该色——选 NVIDIA 绿即“全部都是绿色”。错误提示仍保留红色 `Red` 以确保可辨识。
- 切换入口：点击“彩色配置”按钮 → `SetColorfulPalette()` 恢复 `ColorfulPalette=true` 且 `AccentColor=#76B900`；点击任意色块 / 应用色环 → `SetAccentColor(hex)` 置 `ColorfulPalette=false`。两者都会保存并触发 `ThemeChanged` 重建页面；`ResetToDefaults()` 回到 彩色配置 + NVIDIA 绿 + 深色。

**主题色取色**

- 预设色块：NVIDIA 绿 `#76B900`、蓝 `#3B82F6`、紫 `#8B5CF6`、粉 `#EC4899`、红 `#EF4444`、橙 `#F97316`、青 `#14B8A6`、石板灰 `#64748B`；点击立即 `SetAccentColor` → 保存 → 重建页面。每个色块有 `AutomationId = Accent_<HEX>`，选中时显示按对比度取色的对勾（仅单色模式下高亮当前色）。
- 色环对话框（`ContentDialog`）：
  - 220×220 Canvas，圆心 (110,110)、半径 104；180 个 2° 楔形 `Path` 填 HSV(hue,1,1) 形成色相环；其上叠加 208×208 的 `RadialGradientBrush` 白色椭圆（中心不透明白 → 边缘透明），得到“中心白、边缘纯色”的饱和度分布；
  - 指针在 Canvas 上按下/拖动/释放：计算相对圆心的角度 → H (0..360)，距离/半径 → S (0..1)，超出圆则钳制到圆周；22px 双环标记跟随；
  - 明度 Slider（15–100）调整 V；预览色块与十六进制值实时更新；
  - “应用”后 `Hide()` 对话框并通过 `DispatcherQueue.TryEnqueue` 调用 `SetAccentColor`，避免在弹窗关闭动画期间重建页面；取消不做任何修改。
- 预设/自定义颜色都会在重启后保持；`ResetToDefaults` 恢复 `dark` + `#76B900`。

### 3.11 实时监控采样速度、管理员提权与显示图标（v1.5.0）

**采样速度**

- `AppSettings.MonitoringSpeed`：`slow` → 2000ms、`normal` → 1000ms（默认）、`fast` → 500ms；`GetMonitoringIntervalMs()` 统一换算。
- 面板设置「实时监控与权限」卡片提供三枚选项按钮（慢速 2s/次、正常 1s/次、快速 0.5s/次，`AutomationId = MonitorSpeed_<key>`）；点击后 `SetMonitoringSpeed` 保存并触发 `MonitoringChanged`，页面只刷新三枚按钮的选中样式，不重建页面。
- `MainWindow.OnMonitoringChanged()` 直接修改既有 `DispatcherTimer.Interval`，并调用 `BuildFooterText()` 让侧边栏页脚显示“v1.6.0 · 实时监控（每 1 秒 / 0.5 秒 / 2 秒）”；语言切换/自动主题检测仍复用同一计时器。
- 采样变快只影响遥测读取频率（单次读取为毫秒级 NVAPI 调用），不影响 DRS 读写或显示设置。

**管理员权限**

- 当前权限检测：`Elevation.IsAdministrator()`（`WindowsIdentity.GetCurrent()` + `WindowsPrincipal.IsInRole(WindowsBuiltInRole.Administrator)`）。卡片右侧显示“当前：标准权限 / 管理员权限”徽章。
- 未提权时按钮为 **提权并重启**（`AutomationId = ElevateButton`）：`Elevation.TryStartElevated()` 以 `Verb = "runas"` 启动新实例，然后 `App.ShutdownForRestart()` 关闭当前实例（触发 `Closed`：恢复风扇自动控制、卸载 NVAPI）。已提权时按钮变为 **撤销授权**（见 3.12）。
- UAC 被取消时 `Win32Exception.NativeErrorCode == 1223`，不退出程序，在当前卡片下方用 InfoBar 提示“已取消管理员授权”；其他失败显示“提权失败：…”。

**长方形显示图标**

- `Ui.DisplayIcon(size, stroke)`：Viewbox 内 24×20 Canvas——20×13 圆角 2.5、1.8px 描边的长方形屏幕 + 2×2.6 支架颈 + 8×1.8 圆角底座；`Ui.DisplayIconTile(fg, ...)` 复用原图标块底色/描边。替换了概览“当前显示”、显示页“显示模式”、面板设置“当前显示卡片”三处原 `16:9` 方形文字块，在彩色配置中为蓝色，在单色配置中跟随主题色。

### 3.12 系统托盘与管理员模式持久化（v1.6.0）

**系统托盘**

- `TrayIcon.cs`：独立隐藏 Win32 窗口（自定义类 `NvPanelTray_<guid>`），通过 `Shell_NotifyIconW` 注册 `NIF_MESSAGE | NIF_ICON | NIF_TIP` 图标（图标用 `ExtractIconExW` 从当前 exe 提取），回调消息 `WM_TRAYICON = WM_APP + 0x101`；同时监听 `TaskbarCreated` 以在 Explorer 重启后重建图标。
- 左键 `WM_LBUTTONUP` / 双击 → `OpenFromTray`：`ShowWindow(SW_RESTORE)` + `SW_SHOW` + `SetForegroundWindow` + `Activate()` 恢复主窗口。右键 `WM_RBUTTONUP` / `WM_CONTEXTMENU` → `ShowMenu`：`CreatePopupMenu` + `AppendMenuW` 生成“打开主界面”与“退出”（`Loc.T` 实时按当前语言本地化），`TrackPopupMenuEx(TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_BOTTOMALIGN)` 返回命令后调用对应回调。首次隐藏时用 `NIF_INFO` 弹出一次气泡提示。
- `MainWindow` 通过 `SetWindowLongPtrW(GWLP_WNDPROC)` 子类化主窗口：拦截 `WM_CLOSE`（非退出流程则 `ShowWindow(SW_HIDE)` 并返回 0，不销毁窗口）与 `WM_SIZE(SIZE_MINIMIZED)`（先交原 WndProc 处理再隐藏）。由于窗口和 `DispatcherTimer` 仍然存在，后台遥测、自动主题检测与管理员权限状态都不受影响。
- 托盘“退出”设置 `_exiting = true` 后调用 `Close()`，`WM_CLOSE` 放行，`Closed` 中停止计时器、移除 WndProc 子类、`TrayIcon.Dispose()`（`NIM_DELETE` + 销毁隐藏窗口/图标）、恢复风扇自动控制并释放 NVAPI。`ExitForRestart()` 同样置 `_exiting` 后关闭窗口，供提权/撤销授权重启使用。

**管理员模式持久化**

- `AppSettings.RunAsAdministrator`（默认 `false`）写入 `settings.json`，随 `ResetToDefaults` 回到 `false`。
- “提权并重启”：先 `SetRunAsAdministrator(true)` 保存，再 `Elevation.TryStartElevated()`（`Verb=runas`）；成功后 `App.ShutdownForRestart()`；若用户取消 UAC 则把标志恢复为 `false` 并在卡片内显示警告 InfoBar，失败显示“提权失败：…”。
- 之后每次启动，`App.OnLaunched` 在 `RunAsAdministrator == true && !Elevation.IsAdministrator()` 时调用 `TryStartElevated()`；成功则 `Environment.Exit(0)` 让新提权进程接管（不创建窗口）；若用户在启动时取消 UAC，则保持标志为 true 并在标准权限下继续运行，面板设置卡片显示警告提示，下次启动仍会请求提权。
- 提权后的实例按钮变为 **撤销授权**（`AutomationId = ElevateButton`）：`RevokeAdminAndRestart()` 写入 `RunAsAdministrator=false`，通过 `explorer.exe "<exe>"` 让已登录的标准用户令牌启动新实例（不继承当前提升后的令牌），然后 `App.ShutdownForRestart()`；若启动失败则回滚标志并显示错误。

### 3.13 主题切换渐变过渡（v1.9.3）

- 所有主题切换（`AppSettings.ThemeChanged` → `MainWindow.OnThemeChanged`）都带约 **2 秒**的 ease-in-out（`CubicEase` / easeInOutCubic）过渡；启动与语言切换不触发。
- **浅色 ↔ 深色**：真正的旧界面 → 新界面交叉淡入淡出。`WindowSnapshot.CaptureAsync(hwnd)` 通过 `PrintWindow(hwnd, hdc, PW_RENDERFULLCONTENT)` 将当前窗口（含 Mica/内容/标题栏）绘入 32bpp 顶向下 DIB，强制 alpha=255 后包装为 `SoftwareBitmap(Bgra8, Premultiplied)` → `SoftwareBitmapSource`；随后立即应用新主题并重建页面，把快照赋给覆盖整个窗口的 `ThemeTransitionOverlay`（`Grid.RowSpan="2"`、`IsHitTestVisible="False"`，内含 `ThemeTransitionImage`），透明度从 1 动画到 0（Storyboard `DoubleAnimation`，2 秒，`CubicEase EaseInOut`），完成后隐藏并清空 `Image.Source`。这样过渡期间始终是“旧画面渐隐 + 新画面渐显”，不会出现黑块、空白幕布或新界面发灰。若窗口不可见（托盘/最小化时自动跟随系统主题）或截图失败，则跳过过渡或退化为旧背景渐变渐隐（`ThemeManager.CreateFallbackBackground(oldLight)`）。异步截图期间若有新的主题切换，通过 `_themeApplyVersion` 丢弃过期结果。
- **同明暗模式下切换主题色 / 彩色 ↔ 单色**：使用主题画刷插值，不重建页面直到结束：
  - `Palette.Tint(alpha)`、`Palette.AccentTint(alpha)` 改为按 alpha 缓存的共享 `SolidColorBrush`，`HeroBackground()` / `HeroBorder()` 改为共享可更新画刷；`Palette.SharedBrushes()` 暴露全部共享画刷，`Palette.RefreshDerivedBrushes()` 在 `ThemeManager.Apply` 中刷新它们。
  - `ThemeManager.CaptureSnapshot()` 记录全部共享画刷、Hero 渐变 Stop、`SystemAccentColor*` 颜色资源与 `App.xaml` 语义/内置控件画刷资源的当前颜色；`Apply` 生成目标状态后再 `CaptureSnapshot()`；`BlendSnapshots(from, to, t)` 按 t 插值所有颜色并写回同一批画刷/资源对象，引用这些共享画刷的现有控件实时更新。
  - `MainWindow` 用 15ms `DispatcherTimer` 在 2 秒内以 easeInOutCubic 连续调用 `BlendSnapshots`；结束时重建一次页面以刷新非共享派生对象并更新 telemetry。过渡期间再次切换主题会停止当前动画并从当前中间色继续过渡到新目标。
- 过渡不阻塞交互（overlay `IsHitTestVisible=False`），计时器与 Storyboard 在 `Closed` / `StopThemeTransition()` 中停止。
- **布局稳定（v1.9.3）**：此前主题模式按钮只给选中项添加 12px 对勾并居中内容，导致选中项文字左移 10px、取消项右移 10px（深色 ↔ 浅色切换时“浅色”“深色”标签位置变化）。现在 `ThemeModeButton`、`ColorfulButton`、`UpdateSpeedButtons`、`LanguageButton` 始终创建对勾图标槽位，只用 `Opacity = selected ? 1 : 0` 控制显隐，使按钮尺寸与文字坐标在任意选中状态下保持像素级一致。UIA 对比 49 个文本/按钮元素前后 `BoundingRectangle`，除实时温度/GPU 占用文本外坐标零差异。

### 3.14 单实例、首次配置向导、开机托盘自启与更新推送（v1.9.3）

- **单实例**：`SingleInstance.TryAcquire()` 持有命名互斥量 `Local\NvPanelSingleInstance`；第二次启动时在 2.5 秒内重试（覆盖提权/撤销授权/更新重启时新旧进程短暂重叠），仍失败则枚举其他 `NvPanel` 进程的可见顶层窗口并 `ShowWindow(SW_RESTORE/SW_SHOW)` + `SetForegroundWindow` 恢复（含托盘中隐藏的窗口），然后退出。自动提权分支在互斥量获取之前执行，旧进程退出后由新提升的进程获取互斥量。
- **首次启动向导**：`AppSettings.SetupCompleted`（默认 `false`）为 `false` 时，`App.OnLaunched` 在 `Activate()` 前通过 `MainWindow.ShowSetupWizard()` 在 `RootGrid` 顶层添加 `SetupWizard` 覆盖层。5 步依次为语言（English/中文，向导内标签即时切换）→ 主题（Dark/Light）→ 配色（Colorful/Monochrome）→ 开机托盘自启 → 管理员权限（默认跳过）。完成后 `AppSettings.CompleteSetup()` 一次性保存，按选择写入 `StartupManager.SetEnabled()`，立即应用主题/重建页面；若选择管理员且当前非管理员则调用 `Elevation.TryStartElevated()` 并退出旧进程，取消 UAC 则回退为标准权限。`ResetToDefaults()` 保留 `SetupCompleted=true`。
- **开机托盘自启**：`StartupManager` 读写 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 的 `NVPanel` 值，内容为 `"<exe>" --tray`。`App.OnLaunched` 检测到 `--tray` 且非首次启动时不调用 `Activate()`，`MainWindow` 构造后 `ShowWindow(SW_HIDE)`，托盘图标与 `DispatcherTimer` 继续工作（不弹首次隐藏气泡）；左键托盘或再次启动 exe 可恢复窗口。面板设置「更新」卡片也提供同一开关（以注册表实际状态为准）。
- **更新推送**：`UpdateService.GetLatestAsync()` 读取 `https://github.com/FantasyLevel/NvPanel/releases.atom`（Atom 源，避免未认证 GitHub API 每 IP 60 次/小时的限制；若设置 `HTTPS_PROXY`/`HTTP_PROXY` 环境变量则显式使用该代理，否则走系统代理）。解析最新 entry 的 tag、link、content HTML（转为纯文本 Release Notes）；对比 `Assembly` 版本号；用 `HEAD` 请求探测 `NVPanel-<ver>-win-x64-portable.zip` 是否存在。`UpdateUI` 在启动 4 秒后（可见窗口）自动检查，或在面板设置点「立即检查更新」手动检查；跳过 `UpdatesDisabled` 与 `IgnoredVersion`（手动检查不受忽略版本限制）。弹窗提供 Update now（下载到 `%LOCALAPPDATA%\NVPanel\updates\`，由 `UpdateService.StartApplyScript()` 启动隐藏 PowerShell 等待进程退出后用 `Expand-Archive` 解压覆盖并重启，覆盖失败则直接启动解压出的新 exe）、Ignore this version（写 `IgnoredVersion`）、Later，以及 `Don't check for updates anymore` 复选框（写 `UpdatesDisabled`）。无便携包时打开 Release 页面；下载/网络失败只在弹窗内提示，自动检查失败静默。设置页显示已忽略版本，Reset 恢复默认时会清空 `UpdatesDisabled` 与 `IgnoredVersion`。
- 打包脚本 `$rootFiles` 已补齐全部根目录源文件（含 `StartupManager.cs`、`SingleInstance.cs`、`UpdateService.cs`、`UpdateUI.cs`、`SetupWizard.cs`），避免源码包遗漏。

### 3.15 托盘增强、迷你监控条与更新系统增强（v1.9.3）

- **托盘菜单与提示**：`TrayIcon` 改为接收 `TrayMenuActions`，右键菜单动态生成“打开主界面 / 面板设置 / 显示迷你监控条(勾选) / 主题模式子菜单(Auto/Light/Dark 勾选) / 暂停/恢复监控 / 检查更新… / 退出”；`MainWindow.UpdateLiveSurfaces()` 把温度/GPU/显存拼成 tooltip（如 `NV Panel · 52°C · GPU 12% · VRAM 47 MB`）并仅在文本变化时调用 `NIM_MODIFY`。`Pause Monitoring` 停止/恢复遥测 `DispatcherTimer`、侧栏页脚显示“Live monitoring paused”，托盘与迷你条同步显示 Paused；暂停期间主题自动跟随也停止。
- **迷你监控悬浮字（v1.9.3 重做）**：`MiniMonitorWindow` 改为原生 Win32 分层弹窗（`WS_POPUP` + `WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE`，`SetLayeredWindowAttributes(LWA_COLORKEY)` 使用色键 RGB(2,3,4) 实现真正透明背景），置于工作区左上角（约 22px 边距），GDI `DrawTextW` 绘制带偏移阴影的白色/ NVIDIA 绿色文字（Segoe UI 多字号），透明像素点击穿透，文字区域 `WM_NCHITTEST` 返回 `HTCAPTION` 可拖动；`WM_MOUSEACTIVATE` 返回 `MA_NOACTIVATE` 不抢焦点。普通模式显示温度、GPU 占用、显存、核心/显存频率；当 `Elevation.IsAdministrator() && AdvancedMenuEnabled` 时高度扩展到 138px 并显示 3D/帧缓冲/视频/总线引擎占用、处理器频率、视频引擎频率（NVENC/NVDEC）、风扇 RPM 与 `POWER —`（第二阶段接入）。`MainWindow.OnAdvancedMenuChanged` 调用 `_mini.SetAdvancedEnabled(...)` 实时切换；`UpdateLiveSurfaces` 直接把 `NvContext.Telemetry` 传给 `_mini.UpdateTelemetry(t, paused)` 触发 `InvalidateRect` 重绘；`ForceClose` 销毁窗口并释放字体/画刷。设置仍由 `ShowMiniMonitor` 保存，托盘/面板设置开关控制，`--tray` 隐藏启动时不自动显示。
- **更新预下载与 SHA256**：检测到新版本时 `UpdateService.StartPrefetch()` 在后台线程把便携 zip 下到 `%LOCALAPPDATA%\NVPanel\updates\cache\NVPanel-<ver>-win-x64-portable.zip.part`，完成后计算 SHA256、改名并写 `.sha256` 伴随文件；`IsCacheValid()` 每次比对 SHA256 才复用缓存。更新弹窗在后台下载完成或打开时已有缓存的情况下显示可复制的 `SHA256: <hex>`；点击立即更新走 `EnsureCachedAsync()`（等待预下载或自行下载），完成后再算一次 SHA256 并显示，然后才备份/安装。下载失败会删除 `.part`。
- **回滚备份**：`BackupCurrentApp()` 在覆盖前把当前程序目录完整复制到 `%LOCALAPPDATA%\NVPanel\rollback\<当前版本>\`（只保留最近一次），更新脚本/离线安装脚本覆盖并重启；面板设置 Updates 卡片在检测到备份时显示“保留上一版本：vX”与“回滚到 vX”按钮，确认后运行隐藏 PowerShell 等待进程退出、把备份目录覆盖回程序目录并重启，`settings.json` 不受影响。
- **更新通道**：`AppSettings.UpdateChannel` 默认 `stable`，可选 `preview`；`GetLatestAsync(channel)` 从 Atom 条目中筛选：仅带 `-` 后缀的 tag 视为预发布，stable 跳过；字母补丁（如 `1.9.3a`）属于正式版后续补丁，留在 stable 通道。版本比较先比数字版本；同核心版本按后缀排序：`1.9.3-pre` < `1.9.3` < `1.9.3a` < `1.9.3b`，因此本地 `1.9.3a` 不会把旧发布页的 `1.9.3` 误判为更新。`UpdateInfo.Prerelease` 与 `VersionString` 保留后缀。`UpdateChannelChanged` 通过 `UpdatesSettingChanged` 事件让设置页按钮实时刷新。
- **离线更新包**：面板设置“从文件安装更新包…”用 `FileOpenPicker`（`InitializeWithWindow`）选 zip，`PrepareOfflinePackageAsync()` 复制到 updates 目录、检查 zip 内存在 `NvPanel.exe` 与 `resources.pri`、读取 exe 文件版本并计算 SHA256；若找到对应 Release 的 `SHA256SUMS.txt` 则比对，确认弹窗显示版本与 SHA256，确认后备份当前版本并复用 `StartApplyScript()`；原始 zip 不会被删除（脚本只删复制品与伴随 `.sha256`）。
- **GitHub Actions（v1.9.3a 从 clean tag 构建发布）**：`.github/workflows/ci.yml` 在 push/PR 到 `main` 时分别构建 Debug 与 Release（win-x64）；`.github/workflows/release.yml` 仅由 `v*` tag 推送触发，`fetch-depth: 0` 检出 tag，校验工作区干净且 `HEAD == tag` 提交、tag 版本匹配 csproj 的 `Version` / `InformationalVersion`，随后运行 `scripts/build-release.ps1 -Version <tag>` 生成便携/kit/源码 zip，检查产物 `ProductVersion` 含 tag 版本与提交 SHA，生成 `SHA256SUMS.txt` 与 `BUILD-INFO.txt`，用 `softprops/action-gh-release@v2` 发布/更新 Release。仅带 `-` 的 tag 标记为 prerelease；`v1.9.3a` 作为普通补丁发布。

### 3.16 监控页（v1.9.3）

- 侧边栏在“概览”下方新增 `NavMonitor`（Tag=`monitor`，`NavMonitorText`，图标 `E9D9`），始终显示；`MainWindow.CreatePages` / `_nav` / `SelectPage`（`_monitor.SetVisible`、`OnActivated`）已接入。
- `MonitorHistory`：静态滚动缓存 `List<MonitorSample>`，`MainWindow.UpdateTelemetry()` 每次 NVAPI 刷新采样调用 `Record(t)`（暂停时不记录，180ms 内重复调用去重），按时间裁剪到 60 秒；样本包含温度、GPU/帧缓冲/视频/总线占用、显存已用/总量/共享、核心/显存频率及各自可用标志，因此切换主题/语言重建页面不会丢失历史。
- `MonitorPage`（`Views/MonitorPage.cs`）：任务管理器风格卡片布局——整行“GPU 利用率”卡（当前值、60 秒峰值、150px 图 + 四个引擎小指标）；2×2 网格：专用显存（固定上限=总显存，当前值/百分比/共享显存）、GPU 温度（0–100°C）、核心频率与显存频率（自动按观测最大值取整 1000/500/1000 步进放大）；页脚显示刷新间隔并订阅 `AppSettings.MonitoringChanged` 实时更新。
- `HistoryGraph`：纯 WinUI 图形绘制（Canvas + Rectangle 网格 + Polygon 半透明面积 + Polyline 折线 + 最新点圆点 + max/half/now 文本标签），x 轴以最新采样时间为右端、固定 60 秒时间窗按样本时间戳布局，因此 0.5s/1s/2s 采样速率自适应点数；`SizeChanged` 时重绘，区域裁剪 `RectangleGeometry`。
- 采样频率完全复用主窗口遥测 `DispatcherTimer`（`MonitoringSpeed`）；不新增额外 NVAPI 轮询。

### 3.17 高级控制第一阶段（v1.9.3）

- **权限门控**：`AppSettings.AdvancedMenuEnabled`（默认 `false`）与 `AdvancedMenuChanged` 事件；`PanelSettingsPage` 仅在 `Elevation.IsAdministrator()` 时渲染“高级菜单（实验性）”卡片及 `AdvancedMenuToggle`。`MainWindow.IsPageAvailable("advanced")` 要求“当前进程为管理员 && AdvancedMenuEnabled”；`ApplyVisibilitySettings` 控制 `NavAdvanced` 可见性；`OnVisibilityChanged` 在入口不可用时调用 `_advanced.StopAdvancedControls()` 并切回概览。`RevokeAdminAndRestart` 与 `App.OnLaunched`（非管理员启动）将 `AdvancedMenuEnabled` 复位为 false；主窗口 `Closed` 调用 `StopAdvancedControls()`，配合 `NvContext.RestoreFanOnExit()` 兜底恢复风扇自动。
- **侧边栏**：`MainWindow.xaml` 在 `NavAbout`（驱动程序）下方新增 `NavAdvanced`（Tag=`advanced`，图标 `E7EF`，默认 `Collapsed`），文案“高级控制 / Advanced Controls”。
- **AdvancedControlsPage**：权限与能力检测卡片（当前权限、FanCoolers、频率读取、功耗上限状态）；风扇卡片复用 `NvApi.SetFanManual` / `RestoreAutoFan`：手动滑块（按驱动 FanMinLevel/FanMaxLevel 限幅）+ 应用 + 恢复自动；温度曲线 4 节点 40/55/70/85°C（默认 30/45/70/100%，滑块 30–100%），启用后 `DispatcherTimer(2000ms)` 读取最新 `NvContext.Telemetry.TemperatureC` 做分段线性插值并写入手动档位，`NvContext.SetFanManualState(true,target)` 使现有 85°C 看门狗生效；`NvContext.FanAutoRestored` 或温度≥85°C/温度不可读时停止曲线并恢复自动；曲线仅本次运行有效不保存。频率卡片只读展示核心/显存/处理器频率与“视频引擎频率（NVENC/NVDEC）”（驱动未报告该时钟域时显示“驱动未报告”）；功耗卡片明确说明第一阶段尚未接入电源策略接口的读取/写入（“—”不是硬件检测结论），第二阶段再于支持的显卡（如 RTX 5060）实测接入。
- **安全**：页面 `Unloaded` 与 `StopAdvancedControls()` 停止曲线并尝试 `RestoreAutoFan`；不支持 FanCoolers 的显卡（如本机 NVS 5400M）所有风扇控件禁用并显示结论。频率偏移与功耗策略写入未包含在本版本。

### 3.18 1.9.3a 安全与可维护性补丁

- **暂停监控不再绕过看门狗**：`TogglePauseMonitoring()` 在暂停前调用 `_advanced.StopAdvancedControls()`，停止风扇曲线并在已接管风扇时调用 `RestoreAutoFan()`；只有恢复自动后才停止采样定时器。
- **全局异常处理与日志**：新增 `Logger`（`%LOCALAPPDATA%\NVPanel\logs\nvpanel.log`，2MB 轮转）；`App` 订阅 `UnhandledException` / `AppDomain.UnhandledException` / `TaskScheduler.UnobservedTaskException` / `ProcessExit`，记录异常并尽力 `NvContext.RestoreFanOnExit()`；NVAPI 初始化/读取失败写入日志。
- **DRS 惰性容错**：`NvDrs` 改为静态构造函数中用 `TryD<T>()` 获取 17 个接口；缺失接口不再抛 `TypeInitializationException`，而是记录缺失列表，`EnsureAvailable()` 在使用时抛出可读 `NvApiException`，由 3D 设置页原有错误处理展示。
- **核心层风扇安全下限**：`NvApi.SetFanManual()` 内部 `Math.Clamp(level, 30, 100)`，不再只依赖 UI 滑块。
- **更新外部校验**：`UpdateService.FetchPublishedSha256Async()` 读取 Release 附件 `SHA256SUMS.txt`；下载缓存阶段即比对发布页 SHA256，不一致/缺失则取消并删除 `.part`；安装前再次获取发布页哈希比对；离线包若存在对应发布页校验则比对，缺失时明确提示仅显示本地 SHA256（本地哈希不等于发布者签名）。
- **遥测移出 UI 线程**：`NvContext.RefreshAsync()` 在线程池调用 `ReadTelemetry()`（`ApiGate` 串行化 + `_refreshing` 防重入），回 UI 线程应用遥测与 85°C 看门狗并触发 `Updated`；`MainWindow` 定时器改为 `await RefreshAsync()`。手动 `NvContext.Refresh()` 仍可供按钮同步调用。
- **设置原子写入**：`AppSettings.Save()` 先写 `settings.json.tmp` 再 `File.Move(..., overwrite:true)`，崩溃不会留下半截配置。
- **版本集中管理**：新增 `AppVersion`（读取程序集 InformationalVersion，显示 `1.9.3a`，数值版本保持 `1.9.3.0`）；侧边栏页脚、面板设置徽章、About 说明、更新器当前版本均改用它；csproj 保持 NuGet 合法的 `Version=1.9.3`、`AssemblyVersion/FileVersion=1.9.3.0`，`InformationalVersion=1.9.3a`，`DefaultLanguage=en-US`，移除未使用的 `AllowUnsafeBlocks`。
- **术语修正**：NVAPI `GetDynamicPstatesInfoEx` 域 1 是 framebuffer，Monitor 页/悬浮窗/概览副标题标签由“显存控制器 / MC”统一改为“帧缓冲 / FB”。
- **工程可读性**：新增 `.editorconfig`；README 重写为精简版；README 过时的 340×64 右下角描述已移除。

### 3.19 英文优先源码与本地化字典重构（v1.9.3a）

- **单一英文字典**：`Loc.cs` 改为 `Dictionary<string, string> Zh`（英文 key → 简体中文译文）；`Loc.T(string en)` 在英文（默认）下直接返回英文，中文模式下查 `Zh`。所有 .cs / .xaml（`SetupWizard` 除外）不再包含中文界面字面量；向导的翻译项也并入 `Zh`，用 `Loc.T(en, chinese)` 在保存设置前预览。
- **源码/工程全英文**：C# 注释、XAML 兜底文案、`NvPanel.csproj` 的程序集标题/描述、`scripts/build-release.ps1`、`scripts/CreateShortcut.ps1`、打包后的 `Getting Started.txt` 均为英文；`DefaultLanguage` 为 `en-US`，中文仅作为附加 `Zh` 字典。
- **构建脚本**：`build-release.ps1` 的源码包补入 `.editorconfig` 与 `.github`，README / docs 一并打包；`CreateShortcut.ps1` 改为英文提示。
- **CI clean tag**：`release.yml` 从 tag 的干净检出构建并校验 tag/HEAD/产物版本与提交，`ci.yml` 同时构建 Debug 与 Release。`docs/releases/v1.9.3a.md` 为发布说明；发布仍需人工推送 tag（在用户明确要求“发布”后执行）。
- **更新版本语义**：`1.9.3a` 为 `1.9.3` 的后续字母补丁（stable 通道，非 prerelease），仅在带 `-` 的 tag 才标记 prerelease / Preview。

### 3.20 模块化拆分（v1.9.3a 后续本地整理）

- **目标**：不改变行为与版本号，把 800–1000 行的热点文件按职责拆成 partial 文件，新增功能时能按模块定位；模块地图与扩展步骤见 `docs/ARCHITECTURE.md`。
- **MainWindow**：`MainWindow.xaml.cs`（字段/构造/生命周期）、`MainWindow.Tray.cs`（窗口钩子、托盘、悬浮窗、退出）、`MainWindow.Navigation.cs`（页面创建/切换、文案/页脚、可见性、窗口尺寸）、`MainWindow.Theme.cs`（主题过渡与标题栏颜色）、`MainWindow.Monitoring.cs`（暂停监控、遥测、侧栏/托盘/悬浮窗刷新）。
- **PanelSettingsPage**：主文件 + Appearance / Updates / Admin / Monitoring / Controls 五个 partial，字段与卡片逻辑跟随对应模块。
- **SettingsPage**：主文件 + Modes / Rows / Profiles / Actions 四个 partial。
- **Core/NvApi**：Models（异常与数据模型）、Interop（接口 ID/委托/原生结构/Alloc/Ver）、主文件（加载/GPU 信息/Dispose）、Telemetry、Fan、Display。
- **Core/NvDrs**：DrsModels、DrsCatalog（16 项设置纯数据）、NvDrs.Interop（委托/容错初始化/Session/低层读写）、NvDrs（公开异步 API）。
- **UpdateService**：主文件（版本比较/Atom 查询）、Cache（下载/缓存/预取/SHA256/发布页校验）、Installer（应用/回滚/离线包检查）。
- **UI 基础**：`Palette.cs` 与 `Ui.cs` 分开（主题色板 vs 控件工厂）。
- **构建脚本**：`build-release.ps1` 自动收集根目录 `*.cs` / `*.xaml`，不再维护易漏的手工文件清单；新增顶层目录时仍需加入 `$sourceDirs`。

## 4. 跨显卡兼容策略与限制

| 项目 | 策略 |
|---|---|
| 温度 | 尝试结构版本 2 → 1；取 GPU 核心传感器（target=1）；失败则显示“—” |
| 显存/占用/频率 | 均做存在性检查；不支持时不显示伪造数据 |
| 风扇 | 先探测 FanCoolers，再回退 Tach；控制接口必须 GetControl 成功且有风扇才启用；本机不支持时页面给出明确结论 |
| DVC | 枚举 NVIDIA 显示输出；范围/默认动态；`DvcAvailable` 仅在 GetDVCInfoEx 成功时为真，否则禁用滑块并解释原因 |
| GPU 名称 | 自动归一化 `NVIDIA` 前缀，兼容新旧驱动返回格式 |
| DRS 设置 | 驱动可用性列表 + 写入失败捕获并回滚重读 |
| 多 GPU / 多显示器 | 当前固定第一块物理 GPU、第一个 NVIDIA 输出；DRS 的全局/程序配置本身与具体 GPU 无关 |
| 旧系统 | Windows 10 1809+；Build < 22000 不使用 Mica，改用渐变背景 |
| 驱动差异 | 已知设置值与 Profile Inspector 语义一致；无法识别的当前值在下拉框中显示为 `当前值 (0x…)`，不会被覆盖直到用户主动更改 |

## 5. 如何扩展

### 添加一个新的 3D 设置

1. 在 `Core/NvDrs.cs` 的 `DrsCatalog.Build()` 中按现有格式加入 `DrsSettingDef`：Key、Group、Name、Description、NVIDIA 设置 ID、默认值、选项（Label/Value，按显示顺序）。
2. 若是复合设置，提供 `CompanionId`、`PrimaryValue`、`CompanionValue`、`ReadValue`。
3. 无需改 UI：设置页按 `DrsCatalog.Groups` 自动生成分组卡片与行；驱动不支持时自动置灰。
4. 设置 ID 与取值可参考 NVIDIA Profile Inspector 的 `CustomSettingNames.xml` / `Reference.xml` 与 NvAPIWrapper 源码（见第三方声明）。

### 修改视觉

- 颜色：`App.xaml` 中的 color/brush 资源 + `Ui.cs` 的 `Palette`（两处保持一致）。
- 卡片/按钮样式：`App.xaml` 样式或 `Ui.cs` 工厂方法。
- 新页面：在 `Views/` 新建 `UserControl`（参考现有页面），在 `Views` 中公开 `OnActivated()`，然后在 `MainWindow.xaml` 添加导航按钮、`MainWindow.xaml.cs` 注册实例并加入 `PageHost`。

### 添加新的遥测项

1. 在 `GpuTelemetry` 加字段；在 `NvApi.ReadTelemetry` 中调用对应 NVAPI（结构体/版本按 3.3 节方式）。
2. 在 `OverviewPage`/`AboutPage` 中订阅 `NvContext.Updated` 并显示；不支持的字段按现有模式显示“—”。

## 6. 构建、发布与验证

- 构建/打包脚本：`scripts/build-release.ps1`（详见 README）。
- 关键属性：`WindowsPackageType=None`、`WindowsAppSDKSelfContained=true`、`SelfContained=true`、`EnableMsixTooling=true`、`RuntimeIdentifier=win-x64`。
- 手工回归清单（本版本已执行）：
  1. 启动 → 概览实时数据刷新；导航四个页面正常。
  2. 显示：切换 1600×900 → 1440×900 → 还原；DVC 50 → 81 → 50。
  3. 3D 设置：全局修改垂直同步 → 重启后确认持久化 → 恢复默认；程序配置搜索 `007` 并选择 NVIDIA 预设配置 `007 Legends` 只读；添加测试程序新建配置 → 修改/继承显示 → 删除配置确认；测试配置清理。
  4. 风扇页：本机不支持时显示检测结论（Tach/FanCoolers 均不可用）；能力页新增“风扇控制 不支持”；支持控制显卡的手动/自动/看门狗路径需在实体 RTX 显卡上复测。
  5. 驱动程序：能力检测值与实际一致（含 DVC 范围、风扇控制）；复制诊断信息。
  6. 面板设置：默认语言为 English（界面与全部截图均为英文，UIA 检查所有页面与对话框无中文可见文本）；切换到中文再切回 English（界面重建、设置写入 settings.json）→ 重启后保持；隐藏 Display 与 3D Settings 页面（侧边栏隐藏、概览快捷按钮隐藏、自动切回概览）→ 验证 settings.json；恢复默认设置后回到 English 并显示全部组件。
  7. 主题（v1.3.0）：浅色模式、预设紫色主题色、自定义色环（明度滑块 + 应用）均已验证；浅色+紫色下检查全部页面，确认开关、滑块、主按钮、选中态、徽章与文字对比度正常；重启后主题保持。
  8. 配色方案（v1.4.0）：默认进入彩色配置；点击 NVIDIA 绿色块后界面全部图标块/强调色变绿（单色配置），点击“彩色配置”恢复蓝/橙/紫分类色；浅色+紫色单色配置下全部页面已验证。
  9. 采样速度与提权（v1.5.0）：切换“快速（0.5s/次）”验证 `MonitoringSpeed=fast`、页脚“每 0.5 秒”与定时器；验证权限徽章、提权按钮（真实点击会弹出 UAC，未自动化触发）；验证长方形显示图标。
  10. 系统托盘与管理员持久化（v1.6.0）：`WM_CLOSE` 与最小化后窗口隐藏且进程存活；托盘左键回调恢复窗口；右键弹出菜单读取到“打开主界面 / 退出”两项（真实鼠标点击因桌面悬浮窗干扰未自动化回放）；提权/撤销授权按钮与 `RunAsAdministrator` 持久化代码路径已编译验证，为避免弹出 UAC 未实际点击。
  11. 主题过渡（v1.9.3）：浅色→深色与深色→浅色双向逐帧截图确认旧窗口快照与新主题交叉淡入淡出（中段为半透明叠化，无黑块/空白/发灰），约 2 秒完成；浅色下绿色→紫色主题色切换在过渡中段截图确认强调色/选中态/开关平滑插值，约 2 秒后完成并更新文案。
  12. 发布包：从 `dist\win-x64` 运行；从便携 zip 解压到带空格的路径运行；`CreateShortcut.cmd` 创建快捷方式。
  13. 清理：退出测试进程；确认系统分辨率为 1600×900@60、DVC 50%、无遗留测试配置、settings.json 为默认状态（English、深色、彩色配置 + NVIDIA 绿、正常采样 1s、标准权限、全部显示）。

## 7. 截图

| 页面 | 截图 |
|---|---|
| 概览（English，默认） | `screenshots/overview.png` |
| 3D 设置（全局） | `screenshots/3d-global.png` |
| 驱动程序与 NVAPI 能力 | `screenshots/driver.png` |
| 面板设置（English，默认） | `screenshots/panel.png` |
| 概览（浅色主题 + 紫色，主题示例） | `screenshots/overview-light.png` |

> 文档只保留 5 张核心截图（英文界面、按 DWM 可见边界裁剪，无桌面/其他窗口内容）。
