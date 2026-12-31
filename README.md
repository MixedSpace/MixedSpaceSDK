# MixedSpace SDK

MixedSpace SDK 为 Unity 应用提供视觉定位、地图管理和空间对齐能力。开发者可通过设备相机获取图像与追踪位姿，在云端或设备端完成定位，将 AR 内容放置在真实场景中的指定位置。

- Unity 版本要求为 2022.3 或更高，具体平台还需满足对应厂商 SDK 的要求。
- 通用包的标识为 `com.ningfeng.mixedspace`。鸿蒙项目请使用 [MixedSpace Harmony SDK](https://github.com/MixedSpace/MixedSpaceSDK_Harmony)。

Windows 编辑器支持授权验证、地图管理和点云预览。相机取帧和视觉定位请在目标设备上验证。

## 安装 2.0.5

请先备份项目和已修改的示例。已通过 OpenUPM 安装同名包的项目可在 Package Manager 中直接更新。切换包名或安装方式时，请先移除原有依赖，避免程序集名或资源 GUID 冲突。通用包与鸿蒙包请选择其一。

### Git URL

打开 **Window → Package Manager**，单击 **＋ → Add package from git URL…**，粘贴下方地址并单击 **Add**。

```text
https://github.com/MixedSpace/MixedSpaceSDK.git#v2.0.5
```

### OpenUPM

打开 **Edit → Project Settings → Package Manager → Scoped Registries**，新增以下配置并保存。

| 字段 | 值 |
| --- | --- |
| Name | OpenUPM |
| URL | `https://package.openupm.com` |
| Scopes | `com.ningfeng.mixedspace` |

回到 **Package Manager**，单击 **＋ → Add package by name…**，输入包名 `com.ningfeng.mixedspace` 和版本号 `2.0.5`，单击 **Add**。

### 本地安装

如已下载并解压 SDK，请将完整目录保存在固定位置。在 **Package Manager** 中选择 **＋ → Add package from disk…**，打开根目录的 `package.json`。

## 首次定位

1. 等待脚本编译完成，在 **Package Manager → MixedSpace SDK → Samples** 中导入目标平台的适配示例。
2. 按平台要求安装依赖，完成 XR、相机权限和构建设置，打开示例场景。
3. 选中 `MixedSpaceSDK`，填写并验证 **Developer Token**，确认 **Platform Adapter** 与目标设备一致。
4. 选中场景中的地图绑定节点，打开 **Map Workspace** 绑定地图。根据定位方式选择对应的 **Run Plan**。
5. 将示例场景加入构建列表，部署至真机。在地图覆盖区域内授予相机权限，检查定位结果与虚拟内容的位置。

## 平台适配示例

| 目标平台或设备 | 导入的示例 |
| --- | --- |
| Android（ARCore）、iOS（ARKit） | `MobileAdapter` |
| 华为 Android（AR Engine） | `HuaweiAdapter` |
| Rokid | `RokidAdapter` |
| PICO 4 Ultra | `Pico4UAdapter` |
| PICO 4 Ultra Enterprise | `Pico4UEAdapter` |
| PICO 4 Enterprise | `Pico4EAdapter` |
| Meta Quest | `QuestAdapter` |
| XREAL Aura | `XREALAdapter` |
| 元霓（XRany） | `XRanyAdapter` |
| 诠视（XVXR） | `XVXRAdapter` |

第三方 SDK 和设备权限要求因平台而异。升级时请保留已修改的示例副本，更新软件包后再导入新版示例。

## 许可证

除第三方组件另有声明外，本项目采用 [Apache License 2.0](LICENSE)。第三方组件的许可与版权信息见 [Third Party Notices](Third%20Party%20Notices.md)。
