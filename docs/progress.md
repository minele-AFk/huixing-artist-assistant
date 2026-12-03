# 当前进度 · 0.2.3

已修复图层窗收起/隐藏仍占用数字键。按用户最终选择：展开且数字选层生效时，普通1/2/3选层，左Alt+1/2/3换色；收起、关闭显示或沉浸模式隐藏时普通数字恢复换色。Tab保持原版玩家列表，不接管。反引号、可拖动恢复入口及鼠标点选保留。

473项生产浮层/输入检查覆盖窗口状态、左Alt快速松开及原版/助手执行顺序。完整发行前执行tools/verify_parity.ps1，范围见README和docs/live-validation.md；本版机制及示例核对见docs/layer-input-0.2.3.md。没有操作桌面、游戏或浏览器，真实Unity按键和鼠标、数位板、GPU及多人验收仍需用户确认。

继续按已授权流程使用tools/publish_release.ps1同步minele-AFk/huixing-artist-assistant及GitHub Release，分发清单见release/latest.json；下载核验与清理报告分别为本机artifacts/github-download-0.2.3.json、artifacts/cleanup-0.2.3.json。公开包不含游戏程序集、研究源码、个人配置、作品或令牌。

本机游戏退出后才备份并成套更新三DLL，安装源可直接用已核验好友包，记录为artifacts/local-install-0.2.3.json；游戏运行时保留新包等待退出，不结束或启动游戏。旧发行及可再生材料仅通过tools/cleanup_latest.ps1送回收站，不永久删除或清空回收站。

原绘星主程序工程及其未提交修改不动；主程序融合仍是后续任务，见docs/integration-handoff.md。
