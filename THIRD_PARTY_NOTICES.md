# 第三方组件与研究边界

- BepInEx 5.4.23.2 Windows x64：MIT，官方来源https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.2。使用包保留该版本许可和源码存档；框架内其他组件权利声明随原发行保留。
- Clipper2 2.0.0：Boost Software License 1.0，https://github.com/AngusJohnson/Clipper2；使用包保留许可和来源。
- Newtonsoft.Json：测试工程通过NuGet引用13.0.3，MIT，https://github.com/JamesNK/Newtonsoft.Json。游戏插件运行时使用游戏已有程序集；测试依赖不作为游戏程序集重新分发。
- Microsoft.NETFramework.ReferenceAssemblies：仅用于构建，通过NuGet恢复。
- Draw & Guess / Unity / Shapes：仅引用用户本机已安装游戏的程序集，不进入源码仓库或使用包。
- 本地参考程序仅用于静态研究与隔离纯方法对照，原程序、研究程序集和反编译源码不上传、不随包分发，没有调用对方在线服务。
- 星光画室插画为本项目生成的装饰资源，来源记录见assets/README.md。

本清单不为原创源码另行授予开源许可。
