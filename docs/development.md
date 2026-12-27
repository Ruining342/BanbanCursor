# 伴伴光标 1.3 开发说明

当前 Windows 和离线网页共用一个工程。Kitten.cs 生成黑猫与橘猫的连续动作和兼容图集。DragContact.cs 在后台通过系统 UI 自动化接口读取拖动开始时的 Shell 图标矩形，按手部锚点放置透明层。art/push.png 是两组独立推行步态，atlas 和 star 对应小猫娘 Cosplay 和小猫娘。使用 src/Motion.cs 调整跟随速度、方向和急停。选择与自定义角色继续使用原 FeilingCursor4 本地存储。

默认角色为金鱼娘，已有配置的用户仍可沿用原来的选择。小猫娘 Cosplay 是按半身参考图生成的全身角色。内置的原照头像是用 Character.Build 照片模式导出的 256 像素头像。src/ExportPortrait.cs 用于从原始照片重新导出头像，编译时与 Character.cs 一起使用，日常构建无需运行。源码和发行包均含肖像，不含原始照片文件。

在 Windows x64 的 PowerShell 进入此目录，执行 `.\build.ps1`，然后运行 `.\test.ps1`。发布目录内有 Windows 程序、单文件网页、使用说明、角色上传规范和绘制底稿。依赖 Windows 自带 .NET Framework 4.x 的 csc.exe 和已登录的桌面环境。测试仅创建本地 HCURSOR，检查中心热点并离屏绘制深浅背景，测试与 --smoke 均不会改动系统指针。

## 快速面板
src/QuickPanel.cs 使用已有 Raw Input 事件按右键抬起计数，结合按下时间、屏幕坐标和其他鼠标按键取消误触。默认 2 次，可设置 3 次或 0 关闭。配置文件第 12 行保存选择。程序不屏蔽鼠标，第三方上下文菜单可能先出现。src/Panel.xaml 为嵌入式 WPF 面板。编译时从角色图集提取静态缩略图以缩短打开时间。网页在体验区提供同样的唤出手势。
test.ps1 覆盖连击、长按与拖动、窗口范围、面板切换、关闭和重新打开。测试时使用模拟输入和屏幕外窗口，不接管真实系统鼠标。

## 角色库
src/Companions.cs 负责九份 art/companions/ 下的 4×4 透明姿势图。编译时按透明通道分格，配准脚底，生成角色库、全身 PNG、可重复导入的 48 格图集，并把同一组手掌坐标和姿势表传给网页。角色编号 pal0 至 pal8 依次对应金鱼娘、豆包、克劳德、GPT、Grok、千问、基米娜、Kimi、豆娃。每位使用 16 个独立绘制姿势，复用和翻转组成已有动作。为兼容旧设置，数据目录、单实例标识与浏览器存储键保留旧值。
构建生成伴伴光标.exe 和伴伴光标.html，无需运行外部服务。宣传片和预览图另行制作，源码包只包含应用。

## 指针样式
src/PointerArt.cs 生成磨砂镜片、小光球和薄光碟。桌面从预乘 BGRA 创建 HCURSOR，网页内嵌相同的 PNG 并交给 CSS cursor，热点为 (16,16)。第四个选项保留系统原样。配置第 11 行保存样式序号，兼容旧配置。正常启动仅临时替换 OCR_NORMAL 和 OCR_HAND，暂停和关闭请求 SPI_SETCURSORS。辅助进程监测主进程退出，必要时可退出程序后单独运行 --restore。

## 自定义角色
- src/Character.cs 负责 Windows 选图、裁切、格式校验和本地图集保存。只在确认后写入。程序内嵌默认小猫娘 Cosplay。
- src/editor.html 和 src/editor.js 在构建时嵌入 src/play.html。包括取景、补充动作、PNG 导出、浏览器本地保存和恢复。无需联网。
- src/Grid.cs 生成参考底稿。绘制好后必须隐藏底稿再导出。
- 两端通过 2048 × 1536 PNG 交换图集。单图和补图模式复用已有姿势，没有外部生成模型。见 src/人物上传规范.txt。
- 自动测试会生成本地的往返保存样本。如果 build 文件夹放有网页导出的「我的光标角色.png」，会额外走 Windows 渲染路径。

## 桌面和动画
- art 下四张图集为小猫娘 Cosplay的 48 个姿势。src/Atlas.cs 生成 256 像素图块、图标和动作表。
- src/Motion.cs 管理走跑切换和手势。src/Overlay.cs 提供 Raw Input、DPI 定位与 Win32 分层窗口。src/Program.cs 负责托盘、单实例和临时系统指针。src/Volume.cs 查询主音量。
- 交互设计参考 https://cat-cursor-xi.vercel.app/ 、https://github.com/SpaceX-Vision/CatCursor 和 https://github.com/Nemo-TuTu/CatCursor-Native 。未打包第三方猫咪程序、图或音频。
