# 0.1.3 界面重制与无头验证

本轮按用户最新要求，不控制电脑，不打开/操作桌面、浏览器、应用或游戏界面。游戏测试由用户完成。本轮没有安装新插件、结束进程或覆盖游戏目录。0.1.2 的部分历史实测不等于新版前端通过实机验收。

## 界面与交互

- 统一星光画室风格：奶白、浅樱紫、原创画师插画。插画以嵌入资源分发，来源和完整生成提示见发行目录 licenses/插画来源.md；源码见 assets/README.md。
- 七类侧栏导航、卡片式设置、右侧滑动开关、次级说明和可折叠详细设置。常用设置优先，全部已有布尔设置仍可达。
- 搜索针对当前页，自动展开本页细项；无结果时提示清除或缩短关键词。画作页可按名称筛选。
- 偏好设置可调助手界面大小，限制到屏幕内；调整大小或分辨率会钳制浮窗位置。拖动边界仅依据窗框，不再把滚动区内容高度计入。
- 图层窗、随手调色盘和确认框统一样式。主题刷新保留调色盘实际颜色和确认遮罩透明度，兼容深色自定义皮肤。
- 启动器分为开始创作、更新中心、偏好与帮助。目录/状态、主要操作、日志各自清晰；未检查更新前禁用在线安装，更新中阻止安装/启动/重置争用。
- 启动器启用 PerMonitorV2 与 DPI 自动布局，并修复初始化时过早缩放导致的文字裁切。

游戏主菜单、工具栏、调色盘不替换或改样式。沉浸、茶绘全屏及省略颁奖卡片等已有功能仍按各自开关执行，不在本轮自动开启。

## 本轮实际验证

| 检查 | 结果与边界 |
| --- | --- |
| Assistant / Launcher Release 编译 | 两项均0警告0错误 |
| OverlayChecks | 299项，直接编译生产 OverlayPanel/OverlayVisuals，使用惰性 uGUI 布局/事件宿主；含全部布尔设置入口、中文搜索、配置回调、卡片边界、主题/调色盘/遮罩、800×600至2560×1440和0.75–2倍设置、拖动边界 |
| Launcher --render-preview | 真实WinForms控件，在隐藏Form创建句柄后离屏绘制；3种逻辑客户区尺寸×3页，9张预览；包含当前机器150% DPI，检查按钮文字、边界及可用尺寸 |
| CoreChecks | 56项配置、算法、安装策略、快捷键缓冲、更新清单与隔离文件检查 |
| Snapshot validation | 10项生产数据校验 |
| MetadataChecks | 30处生产Hook签名只读反射，不执行游戏代码 |
| 发行目录 | 启动器无GUI自检、文件清单/哈希、版本一致、无游戏程序集和无ZIP |

浮层预览位于源码 artifacts/overlay-checks/overlay-page*.png，由生产构造器生成的控件树离线绘制，**不是游戏截图**。启动器预览位于 artifacts/ui-preview/launcher-*.png，来自真实控件的 DrawToBitmap，不显示窗口。全部报告保留在 artifacts。

惰性宿主不模拟完整 Unity 布局、字体、CanvasScaler、射线和输入系统。表中的布局/回调检查不能替代游戏里对中文字体、滚动、拖动、按键、连续线、填色、压感及多人模式的验收。启动器跨不同显示器的实际DPI切换也仍需用户确认。

## 复现后台检查

```powershell
dotnet build src\Assistant\Assistant.csproj -c Release --nologo -v quiet
dotnet build src\Launcher\Launcher.csproj -c Release --nologo -v quiet
dotnet run --project tests\OverlayChecks\OverlayChecks.csproj -c Release --verbosity quiet -- artifacts/overlay-checks
dotnet run --project tests\CoreChecks\CoreChecks.csproj -c Release --verbosity quiet -- artifacts/core-checks
<绘星主程序目录>\.venv\Scripts\python.exe tools\verify_snapshot_validation.py
```

启动器 `--render-preview <输出目录>` 只生成隐藏控件的离屏预览；不调用 Show/Application.Run、游戏启动或安装，不发送输入。`--self-check <报告路径>` 不创建任何窗体。只读Hook签名检查命令见工程进度的既有记录。

## 用户游戏验收

退出游戏后，从新发行目录运行启动器，检查环境，再点击安装/更新。进入游戏后使用右上入口、右Shift或F6打开助手。

建议依次检查：中文侧栏和搜索“压力响应”、展开/收起细项、拖动与滚动、偏好里的界面大小、三款主题、图层窗选择和显隐；之后按实际需要检查连续手绘、取色、填色和数位板。多人测试由用户自行安排。遇到问题保留截图、当时分辨率/缩放及 BepInEx/LogOutput.log。
