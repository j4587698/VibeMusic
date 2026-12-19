# VibeMusic (KuGou Music Avalonia)

VibeMusic 是一款基于 **Avalonia UI** 和 **.NET 11** 构建的现代化、跨平台第三方音乐客户端。
它不仅拥有令人惊艳的现代化用户界面，更提供了极其流畅的音乐播放体验，完美支持 Windows、macOS、Linux，还可以编译到 Android 和 iOS 平台。

## ⚠️ 免责声明

> 1. 本项目仅供学习使用，请尊重版权，请勿利用此项目从事商业行为及非法用途!
> 2. 使用本项目的过程中可能会产生版权数据。对于这些版权数据，本项目不拥有它们的所有权。为了避免侵权，使用者务必在 24 小时内清除使用本项目的过程中所产生的版权数据。
> 3. 由于使用本项目产生的包括由于本协议或由于使用或无法使用本项目而引起的任何性质的任何直接、间接、特殊、偶然或结果性损害（包括但不限于因商誉损失、停工、计算机故障或故障引起的损害赔偿，或任何及所有其他商业损害或损失）由使用者负责。
> 4. **禁止在违反当地法律法规的情况下使用本项目。** 对于使用者在明知或不知当地法律法规不允许的情况下使用本项目所造成的任何违法违规行为由使用者承担，本项目不承担由此造成的任何直接、间接、特殊、偶然或结果性责任。
> 5. 音乐平台不易，请尊重版权，支持正版。
> 6. 本项目仅用于对技术可行性的探索及研究，不接受任何商业（包括但不限于广告等）合作及捐赠。
> 7. 如果官方音乐平台觉得本项目不妥，可联系本项目更改或移除。

## ✨ 核心特性

- **🎨 现代化 UI 设计**：采用精心打造的玻璃态半透明效果（Glassmorphism）、丝滑的过渡动画与微交互，呈现极具高级感的视觉体验。
- **📱 真正的跨平台**：一套 C# 代码，跨越 Desktop (Windows/Mac/Linux)、Android 和 iOS 多个生态。
- **🎵 核心音乐功能**：
  - 完整接入流媒体生态，支持账号登录、歌单同步、云盘/收藏管理，以及本地音频匹配、确认后上传和云盘歌曲删除。
  - 云盘歌曲使用云盘专用播放地址，支持播放个人上传的音频。
  - 正在播放页面可查看歌曲评论并发表评论；歌单和专辑详情页也支持评论浏览与发表评论，并可查看和回复评论楼层。
  - 歌手页支持查看已关注歌手，歌手详情页可关注或取消关注歌手。
  - 歌手详情页可浏览热门专辑并进入专辑曲目页，支持播放、队列和分页加载。
  - 在歌曲列表和播放队列中，可将歌曲添加到自己的歌单。
  - 歌单详情支持编辑自建歌单名称和简介、上传封面、确认后移除歌曲，以及复制分享链接；“我的歌单”支持链接导入及任务状态查询。编辑入口仅在服务端歌单列表确认归属后显示。
  - 强大的本地历史播放记录，无缝回溯你的听歌历程。
  - 支持歌词滚动展示、桌面悬浮歌词、KRC / LRC 双轨歌词智能解析与首选切换，以及高度沉浸式的全屏播放页。
  - 支持 10 段均衡器，可选择预设或调整各频段增益，设置会保存在本地。
- **⚡ 高性能与虚拟化**：针对长列表（如数千首歌曲的历史记录、歌单）深度采用 UI 虚拟化技术，内存占用极小，无论数据多少滚动都丝滑不卡顿。
- **🛠 纯净的 C# 架构**：严格遵循 MVVM 设计模式，将核心业务逻辑、SDK 与 UI 完美解耦。

## 📦 项目结构

本项目主要包含以下核心模块：

- `KuGouLiteSdk`: 纯 C# 编写的基础 API SDK，负责所有的网络请求、数据解析与状态管理。
- `KuGouMusicAvalonia`: Avalonia 跨平台应用主工程，包含所有视图 (Views) 和业务逻辑 (ViewModels)。
  - `KuGouMusicAvalonia.Desktop`: 桌面平台宿主启动项目。
  - `KuGouMusicAvalonia.Android`: 安卓平台宿主启动项目。
  - `KuGouMusicAvalonia.iOS`: iOS 平台宿主启动项目。

> 注：本项目为纯 C# 原生实现，不依赖任何 WebView 或前端（JavaScript/HTML/CSS）技术栈。

Android TV 支持目前处于试验阶段：Android 安装包包含电视启动入口，并启用遥控器方向键焦点导航。页面随焦点自动滚动，歌曲列表用上下键浏览，横向卡片用左右键浏览，确定键打开或播放选中卡片。播放进度条获得焦点时，上下键切换焦点，左右键调整进度，长按左右键快速调整。搜索、播放和其他页面的遥控器体验仍需在电视设备上验证和完善。

## 🚀 编译与运行

### 环境要求
- **.NET 11 SDK**
- (可选) Avalonia UI IDE 插件

### 运行桌面端

直接使用 `dotnet run` 即可在本地启动跨平台桌面版：

```powershell
# 定位到桌面项目目录并启动
cd KuGouMusicAvalonia/KuGouMusicAvalonia.Desktop
dotnet run
```

### 构建与打包

```powershell
# 编译桌面端发布版本
dotnet build KuGouMusicAvalonia/KuGouMusicAvalonia.Desktop/KuGouMusicAvalonia.Desktop.csproj -c Release
```

完整的解决方案配置位于 `KuGouMusic.slnx`。如果需要编译 Android 或 iOS 版本，请确保你已经安装了对应的 .NET 移动端工作负载，以及本地构建所需的底层工具链（如 Xcode / Android SDK）。

macOS 桌面版需要 .NET macOS 工作负载和 Xcode，需在 macOS 上编译和发布。MV 播放需要 macOS 11 或更高版本。

Linux 播放 MV 需要系统安装 `libmpv`，例如 Ubuntu 24.04 可运行 `sudo apt install libmpv2`；应用不会自动安装该依赖。

iOS 项目默认启用 Native AOT。发布真机版本：

```powershell
dotnet publish KuGouMusicAvalonia/KuGouMusicAvalonia.iOS/KuGouMusicAvalonia.iOS.csproj -c Release -r ios-arm64
```

安装到真机需要在 Xcode 中配置有效的 Apple 开发者签名证书和与应用标识匹配的描述文件，并为发布配置相应的签名信息。

## 📸 界面预览

### 🎵 首页推荐
![首页推荐](images/discover.png)

### 📂 我的歌单
![我的歌单](images/playlists.png)

### 🎤 歌手库
![歌手库](images/artists.png)

### 🏆 排行榜
![排行榜](images/rankings.png)

### 🔍 搜索页
![搜索页](images/search.png)

## 📄 声明

本项目仅供学习交流 Avalonia UI 与跨平台 .NET 开发技术使用。