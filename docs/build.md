# 构建与验证

## 无游戏环境

Windows，.NET SDK 10、Python 3.12及以上。运行：

```powershell
./tools/verify_parity.ps1 -HeadlessOnly
```

会构建启动器，运行核心、浮层/输入、几何、取色、渲染生命周期替代API、快照校验及隐藏控件离屏。不会加载Unity引擎、启动游戏或发送系统输入。GitHub Actions执行同一路径。

Newtonsoft.Json由NuGet恢复。研究目录不分发；ReferenceChecks仅为本机可选研究对照，不属于公共CI。

## 完整插件构建

需要受支持的Draw & Guess beta build26790399。复制Local.Build.props.example为Local.Build.props，填写实际游戏目录；该本机配置不会提交。

```powershell
python tools/prepare_vendor.py
dotnet build src/Assistant/Assistant.csproj -c Release
dotnet build src/Launcher/Launcher.csproj -c Release
./tools/verify_parity.ps1
```

也可设置HUIXING_GAME_ROOT代替本机配置。脚本只从官方来源准备固定哈希的BepInEx框架、许可与源码存档，不下载或上传游戏程序集。GameManaged和Deps均可通过MSBuild属性覆盖。游戏目录用于只读引用和元数据核对，不启动游戏。

若本机已有完整研究资料，可以另加-IncludeReference运行隔离的参考纯方法对照；公共克隆中没有研究文件，不应把跳过对照说成运行通过。

## 生成使用包

```powershell
python tools/build_user_guide.py --version 0.2.5
python tools/package_release.py --version 0.2.5
python tools/package_share.py --version 0.2.5 --zip
```

已有同版本目录时停止，保留既有工件。正常新版本应先同步Assistant/Launcher程序集、BepInPlugin、Overlay和启动器显示版本；几何内核没变时可保留其独立版本。

后续发布使用tools/publish_release.ps1统一运行，见publishing.md。

本机三DLL更新可用tools/install_local_preview.ps1；默认使用Release编译目录，也可用-PluginSource指定已核验使用包的payload/BepInEx/plugins/HuixingArtist目录。更新器检查源插件版本、游戏退出和程序集适配，备份后成套替换，不启动游戏。
