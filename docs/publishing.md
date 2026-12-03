# GitHub发布与本地保留

仓库：https://github.com/minele-AFk/huixing-artist-assistant

下载：https://github.com/minele-AFk/huixing-artist-assistant/releases/latest

已获用户授权：后续版本检查完成后自动同步此仓库和Release，并清理本地旧发行。这里是开发发布流程，软件内在线升级仍不启用。

## 统一发布

1. 完成修改，同步软件版本，并在docs/releases/v版本号.md写本版说明。
2. 配好Local.Build.props或HUIXING_GAME_ROOT，GitHub CLI已登录并有此仓库写权限。
3. 运行：

    ./tools/publish_release.ps1

脚本核对origin，运行完整本机无头检查，生成说明/使用包并验证，更新release/latest.json，检查拟上传文件，提交并推送当前分支，创建版本Release、上传ZIP和SHA256SUMS.txt，发布为Latest，再下载核对哈希，最后清理本地旧版。任一步失败都停止后续步骤，不会假称已发布。

可先加-PlanOnly查看版本与路径。候选目录完整且已核验时，-ReuseCandidate可在提交前复用工件；已正式发布的版本不覆盖附件，修改后升新版本。中断在草稿阶段时先检查草稿附件；不强制改写标签或历史。

GitHub Actions在推送后执行不依赖游戏的无头检查；不会把游戏程序集或本地研究上传到CI。完整游戏接口构建和元数据验证在持有游戏的本机运行。

## 清理

仅保留dist中最新版好友文件夹和ZIP。旧发行、旧验证缓存、可再生bin/obj、已取消功能的遗留源码/示例送Windows回收站。源码、正式素材、当前验证记录、本机配置和作品保留；不清理其他项目，不清空回收站。

    ./tools/cleanup_latest.ps1 -PlanOnly
    ./tools/cleanup_latest.ps1

本机私有路径写Local.Build.props，令牌留在GitHub CLI系统凭据中，不放进源码或日志。
