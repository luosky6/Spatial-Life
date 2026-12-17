# 设备验证队列

> 状态：滚动更新 · 更新：2026-12-17 · 关联：全部真机相关的 AC 与验证项 · 用法见 [agent-collaboration.md](../architecture/agent-collaboration.md) §3.5

Agent 不能操作头显，需要真机执行的步骤都排在这里，由用户执行。新条目按 [device-test.md](../templates/device-test.md) 模板填写；完成后把结果写入对应的实验记录或切片，再从“待执行”移到“已完成”，只保留一行摘要。编号不复用，下一条从 DT-003 开始。

## 待执行

### DT-001 安装 Unity 6 LTS、建立 `unity/` 工程并跑通首个 APK

- 来源：SP00 · 新增：2026-12-17 · 新增者：sp00-mr-baseline
- 构建：`main` 上含 `unity/Assets/Spikes/SP00/` 的提交；用 Unity Editor 构建，无 `make` 命令、无配置档。
- 前置：
  - Arch Linux，已有 `adb`；Meta 账号、Unity 账号；Quest 3、USB-C 数据线、手机上的 Meta Horizon App；磁盘空间预留数十 GB。
  - **批准引入依赖**（执行本单即视为批准，不同意请先说）：Meta XR MR Utility Kit（`com.meta.xr.mrutilitykit`，连带 Meta XR Core SDK）、Unity OpenXR Plugin、XR Plugin Management、URP。清单见 [THIRD_PARTY.md](../../THIRD_PARTY.md) “待引入”；许可协议在安装时由你本人阅读和接受。
  - **已知风险**：查到的 [Meta 官方教程](https://developers.meta.com/horizon/documentation/unity/unity-passthrough-tutorial/) 只把 Windows 10+ 和 macOS 列为开发机，没有 Linux。Linux 上能否导入 SDK 并打出可用 APK **未经验证**，第 7 步就是为此设的关卡。Editor 内 Play 模式和 Meta Horizon Link 调试不要指望可用。
- 步骤（标“待确认”的是没有官方出处的经验做法，以实际为准）：
  1. 安装 Unity Hub（AUR 包 [unityhub](https://aur.archlinux.org/packages/unityhub)；AUR 是社区维护的，先看一眼 `PKGBUILD`）：
     ```bash
     git clone https://aur.archlinux.org/unityhub.git ~/aur/unityhub && cd ~/aur/unityhub && less PKGBUILD
     ```
     ```bash
     makepkg -si
     ```
  2. 打开 Unity Hub，登录并激活个人许可证。在 Installs 中安装 **Unity 6.3 LTS（6000.3.x）的最新补丁版**（Meta 要求 6000.0.66f2 或更高，推荐 6.1 或更高），同时勾选 Android Build Support、Android SDK & NDK Tools、OpenJDK（选项名称待确认）。
  3. 开启开发者模式（[官方步骤](https://developers.meta.com/horizon/documentation/native/android/mobile-device-setup/)）：
     - 在开发者后台创建或加入开发者组织，完成账号验证（短信或支付方式）。
     - 手机 Meta Horizon App：头显图标 → 已配对头显 → Headset Settings → Developer Mode 打开。
     - 用 USB 线连接电脑，头显内弹出 USB 调试授权时选 “Always allow from this computer”。
  4. Linux 侧的 USB 权限（待确认）。执行后注销重新登录：
     ```bash
     sudo pacman -S --needed android-udev
     ```
     ```bash
     sudo usermod -aG adbusers "$USER"
     ```
     ```bash
     adb devices
     ```
     期望看到一台状态为 `device` 的设备（`unauthorized` 表示头显内还没点允许）。
  5. 建工程。`unity/` 里已有文件，Hub 不能直接在上面新建，所以先在仓库外建临时工程：Hub → New project → **Universal 3D** 模板，位置 `~/tmp`，名称 `sl-unity`。打开成功后关闭 Editor，在仓库根目录执行：
     ```bash
     cp -rn ~/tmp/sl-unity/Assets ~/tmp/sl-unity/Packages ~/tmp/sl-unity/ProjectSettings unity/
     ```
     然后 Hub → Add → Add project from disk → 选仓库的 `unity/`。
  6. 引入包与配置：
     - Window → Package Manager → + → Install package from disk → 选 `core/src/package.json`；确认 `unity/Packages/manifest.json` 里是 `"com.spatiallife.core": "file:../../core/src"`，不是绝对路径。
     - + → Install package by name → `com.meta.xr.mrutilitykit`（查到的最新版是 210.0，2026-12-02）。按名称装不上时改用 [Unity Asset Store](https://developers.meta.com/horizon/documentation/unity/unity-package-manager/)（Add to My Assets 后在 My Assets 安装）。出现更新 OVRPlugin、重启 Editor 的提示时照做。
     - File → Build Profiles → Android → Switch Platform。
     - Project Settings → XR Plug-in Management：安装后在 Android 页启用 **OpenXR**，并启用 **Meta XR** 功能组。不要用已弃用的 Oculus XR Plugin。
     - Meta → Tools → Project Setup Tool（菜单也可能在 Window → Meta 下）：Android 页 Fix All，直到没有 Outstanding 项。
     - Player Settings 确认 Scripting Backend = IL2CPP、架构 = ARM64。
  7. **关卡：最小 APK**。用模板自带场景，在 Build Profiles 里选中头显，Build And Run。头显里能看到画面即通过。
     - 导入 SDK 时出现原生库或编译错误、或 Project Setup Tool 无法使用：**停下**，把 Console 完整错误和 `Editor.log`（默认在 `~/.config/unity3d/Editor.log`）发给任意会话。可选降级方案（换 Windows 机器构建等）由你决定，不要自己改 SDK 文件。
  8. 不要自己提交。把结果告诉任意会话，由它提交 `unity/Packages/`、`unity/ProjectSettings/`、`unity/Assets/`（含 `.meta`）和 `core/src/` 下 Unity 生成的 `.meta`，并补执行记录。
- 记录：Unity 完整版本号；MRUK / Core SDK / OpenXR / URP 版本号；Horizon OS 版本（头显设置里的系统版本）；首次构建和二次构建的耗时；APK 大小；遇到的错误和解决办法。
- 通过条件：`adb devices` 识别头显；脚本无编译错误；最小 APK 在 Quest 3 上启动并显示画面。
- 结果（执行后填写）：

### DT-002 运行 SP00 场景：彩透、房间数据、地面立方体、72Hz

- 来源：SP00 · 新增：2026-12-17 · 新增者：sp00-mr-baseline
- 构建：DT-001 通过后的 `main`；Android，IL2CPP / ARM64，**不勾** Development Build。无配置档，实验参数在脚本的 Inspector 上。
- 前置：DT-001 通过；头显内已对当前房间做过 Space Setup（设置里的 Environment Setup / Physical Space → Space Setup），房间里至少有一张桌子或沙发并已标注；正常室内照明；头显电量充足。
- 步骤：
  1. 新建场景 `Assets/Spikes/SP00/Sp00Empty.unity`：删掉 Main Camera，拖入 `OVRCameraRig` 预制体；新建空物体挂 `Sp00FrameStats`。构建运行 1 分钟，这是**空场景帧时间**基线（此时背景是黑色或天空盒，正常）。
  2. 复制为 `Sp00Mr.unity`，按 [彩透教程](https://developers.meta.com/horizon/documentation/unity/unity-passthrough-tutorial/) 设置：
     - OVRManager：Tracking Origin Type = Stage；Passthrough Support = Required；Enable Passthrough 打勾；Scene Support = Required。
     - 新建空物体挂 `OVR Passthrough Layer`。
     - Lighting → Environment → Skybox Material = None；CenterEyeAnchor 相机 Background Type = Solid Color，颜色 (0,0,0,0)。
  3. 把 MRUK 预制体拖入场景，**关闭** Load Scene On Startup；OVRManager 的 Permission Requests On Startup **不要**勾 Scene（权限和加载由脚本负责，避免重复请求）。
  4. 新建一个 URP/Lit 材质。在名为 `SP00` 的物体上挂 `Sp00RoomReport`、`Sp00FloorCube`、`Sp00FrameStats`；`Sp00FloorCube` 的 Room Report 指向同一物体上的组件，Cube Material 指向该材质。
  5. Meta → Tools → Update AndroidManifest.xml，再确认 Project Setup Tool 无遗留项。
  6. Build Profiles 的场景列表只留 `Sp00Mr`。开始抓日志（`recordings/` 不进 git），然后 Build And Run：
     ```bash
     mkdir -p recordings/sp00 && adb logcat -c && adb logcat -v time -s Unity VrApi | tee recordings/sp00/logcat.txt
     ```
  7. 头显内允许空间数据权限。确认能看到真实房间（彩透），立方体落在地面上（不悬空、不陷入、不在家具里）。
  8. 戴着连续运行 5 分钟：正常转头、在房间里走动。中途用头显的截图功能拍 2 张（立方体与地面接触处、含家具的房间一角）。
  9. 停止抓日志（Ctrl+C）。
- 记录：
  - `recordings/sp00/logcat.txt`（其中 `[SP00]` 行是房间数据和帧统计，`VrApi` 行含 `FPS=x/72`、`Stale`、`App`，含义见 [官方说明](https://developers.meta.com/horizon/documentation/unity/ts-logcat-stats/)）。
  - 房间数量、当前房间平面数和家具包围盒数（日志 `[SP00] room summary` 行），与实际房间是否一致，有无漏掉或错标的家具。
  - 立方体与真实地面的高度误差（目测，厘米级）；走动后是否漂移。
  - 空场景与 MR 场景的帧时间；Unity、SDK、Horizon OS 版本；构建耗时。
  - 截图放在 `recordings/sp00/`。截图和日志包含你家的布局，**不要提交进仓库**。
- 通过条件（阈值是本单的默认建议，可调整）：
  - 预热 10 秒后的 5 分钟内，`VrApi` 行至少 99% 为 `FPS=71/72` 或 `72/72`，没有连续多秒掉帧；`[SP00] frames` 行的 `refresh=72`。
  - 日志列出了地面、墙面等平面，以及至少一个家具包围盒，尺寸与实物大致相符。
  - 彩透正常，立方体稳定地放在地面上。
- 结果（执行后填写）：

## 已完成

暂无。
