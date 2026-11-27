# 背景层级与 Android 构建

2026-10-17

- 游玩场景背景与背景粒子先合成，再绘制轨道。正交与透视模式都不会在 GUI 阶段重复覆盖背景粒子。
- 背景按 320×180 网格像素化，再应用原版背景过滤效果；按过滤图层深度分段，避免对已处理的图像再次像素化。
- 斜轨仍先将轨道平面像素化，再以输出分辨率投影，保留原有清晰反馈文字。
- 游玩内剧情（剧情背景、立绘、CG、遮色和对白）在轨道与游玩 HUD 上方绘制，保留清晰分辨率。普通背景特效留在轨道后。独立剧情房间保留原流程。
- 内部背景过滤表面跨帧复用，避免每帧销毁再创建。
- 实际 GPU 检查覆盖正交和斜轨：故意放在更靠前深度及 GUI 阶段的背景图形仍在轨道后方，背景像素网格一致。截图与结果见 `BackgroundLayers/`。
- 回归通过：结算、Worldcross、Soundscan、游玩对白、Plaudite、SUPERNOVA、歌曲时钟、皮肤布局、按下效果和音符层级。
- Android 使用独立启动场景，通过系统文件选择器导入完整资源 ZIP。运行时文件路径统一指向已导入的资源目录，FMOD 延后到资源可用时初始化。
- Android 加入多点触摸输入、导航按键、暂停入口及系统 osu 皮肤导入。桌面文件路径与键盘输入保留原行为。

完整资源另附 ZIP，包含 9414 个文件、5435082062 字节未压缩数据，已读取整个压缩包并核对清单。没有省略曲目或视频以缩小 APK。

未连接 Android 设备；构建与文件检查不能代替真机启动和演奏测试。

## 构建结果

- APK：`E:/UnityDLProject/Android/vividstasis-arm64.apk`。
- 资源 ZIP：`E:/UnityDLProject/Android/vividstasis-content.zip`，5314967001 字节。
- 包名：`com.local.vividstasisunity`；ARM64；最低 Android API 26，目标 API 35。
- Unity IL2CPP 构建成功，APK v2 签名及 16 KB ZIP 对齐检查通过。
- 已检查 APK 中的 FMOD 原生库、Java 文件选择器、两个启动场景和导入回调。
- Java `ZipInputStream` 已完整读取资源 ZIP 并执行 CRC 校验。
- Android 启动场景、启动字体及对应资源标识已同步回主工程。

## 背景覆盖追加修复

先前检查只覆盖普通背景及 `background-particles`，遗漏原版 GUI CG 和 Draw74/Draw75 全屏效果。它们仍会在轨道上方合成，因此先前“背景不会遮轨道”的结论覆盖不足。

游玩渲染先完成普通背景、背景粒子、房间过滤器与背景后处理，再绘制轨道平面、音符和打击反馈、游玩 HUD，最后绘制游玩内剧情及对白。正交与斜轨执行相同的前后顺序。剧情内容按对象用途和继承关系识别；Plaudite、扩展 SUPERNOVA 的共用 CG 对象在剧情文本框开启时切到剧情层。

追加 GPU 用例故意在 GUI、Draw74、Draw75 各放置覆盖轨道的实色图形，要求正交和斜轨中心轨道像素均保持黑色，而非背景覆盖色。另检查 Aleph、Plaudite、扩展 SUPERNOVA 两种轨道模式的实际渲染启动画面；不代表逐帧验证这些谱面的全部时间线。

## 场景 Z 分层

`EffectDirector` 保存独立的背景、轨道、HUD、对白节点和 Z 设置，场景内可直接选择：

| 节点 | 局部 Z | 独立 Canvas Sorting Order |
| --- | --- | --- |
| 01 Background Effects | 30 | -3000 |
| 02 Track Notes And Hits | 10 | -1000 |
| 03 Gameplay HUD | -10 | 1000 |
| 04 Gameplay Story And Dialogue | -20 | 2000 |

相机朝 +Z，较小的 Z 更靠前。游戏渲染 Canvas 距离设为 100，确保前景节点位于相机裁剪范围内。游玩内剧情使用独立绘制池，剧情背景、立绘、遮色、原版全屏文本框黑底和对白均在轨道前方。普通背景使用第 01 组。透视轨道的投影基准同时考虑轨道节点的 Z。

背景后处理、轨道像素化和透视投影仍需要离屏合成；最终显示的是 RenderTexture，源场景节点则按上述 Z 分开，不能将最终显示平面误认为所有源内容都在同一平面。

验证分别检查两个条件：普通背景不得盖住轨道；游玩内剧情必须盖在轨道上方。正交为 `*-0.png`，透视为 `*-1.png`。`story-*` 检查剧情遮色及对白；`fullscreen-story-*` 运行原版全屏文本框事件并检查遮色覆盖轨道；`story-visuals-*` 检查剧情背景和立绘在轨道前。这些检查覆盖层级，不等于逐帧遍历所有剧情。

代码和场景变动无需替换资源 ZIP。

## 正交轨道透明通道修复

用户反馈的正交粒子覆盖问题可用黑色轨道复现：修复前轨道中心读回为蓝色 `RGBA(0,0,1,1)`。正交轨道先绘制到清空为透明的离屏纹理，但 `preserveAlpha:true` 禁止写入透明通道，使轨道不透明区域仍为 alpha 0。随后使用预乘透明混合时，黑色轨道无法遮挡背景。此前白色轨道用例因颜色叠加饱和而漏报。

透明轨道中间纹理现允许写入原绘制命令的 alpha，最终已有不透明底色的合成目标仍保留其 alpha。未用全屏黑底掩盖轨道外背景。

回归检查使用不透明黑色轨道，直接读取中间纹理，要求轨道内 alpha 1、轨道外 alpha 0；同时运行原版 `DrawParticles` 生成实际菱形精灵，要求轨道内不漏粒子、轨道外仍可见粒子。`particles-0.png` 对应正交，`particles-1.png` 对应透视，`orthogonal-plane.png` 保存正交透明中间纹理。剧情覆盖轨道的独立检查仍保留。

## SUPERNOVA 开场与 osu 轨道层

SUPERNOVA / extended SUPERNOVA 的 CG 对象从创建时就属于剧情层，不再等待对白文本出现后才切层；开场 CG、立绘、对白始终覆盖轨道。播放开始时预加载对应 CG、对白底图和多语言像素字体，首次进入不再同步解码整组 CG。

osu 皮肤的轨道底板、StageHint 判定线和按键底座单独放入 `02a Track Base And Judgement Line`，位于音符和打击反馈下层；判定线不再继承上层谱面透明度。轨道底层在正交与透视渲染路径都保留。

最新 APK 已重新构建：`E:/UnityDLProject/Android/vividstasis-arm64.apk`。APK v2 签名和 16 KB ZIP 对齐检查通过，SHA256 为 `0E40BA232D31FC78E5A69EA60B68FAAB7E378433F226AB727F21C64CCC175FD0`。

后置 note 特效也纳入皮肤适配：后处理阶段的 `lane-hit-particles` 会使用当前皮肤的 `lightingN/lightingL`，并跟随 `noteoverlayalp`；皮肤按下光、按键按下图和 hold 光同样属于上层，隐藏上层时一起隐藏。

SUPERNOVA 的正交渲染补回 `phase 64` 的轨道后置绘制。原版在 `Draw GUI` 阶段产生的 note 特效现在会在正交像素轨道完成后合成，保持轨道层级并恢复 SUPERNOVA 的 note 后处理。

## Canvas 绘制顺序追加修复

上一次只修改 Transform Z，未设置独立 Canvas 排序。透明 UI Shader 使用 `ZWrite Off`，同一 Canvas 的层级先后仍可使背景覆盖轨道，因此先前 Z 分层的检查不足。

各组现使用 `overrideSorting` 的独立 Canvas，Sorting Order 为 `-Z * 100`，根 Canvas 为 -32000，确保底板先绘制。透视投影继续操作源根 Canvas，避免新增的轨道 Canvas 被误当成透视投影根节点。

新增检查在背景、轨道同时可见时，将背景节点移到层级最后、轨道节点移到最前，再直接渲染源相机并检查轨道中心及背景边角颜色。这与先前依次隐藏图层再合成的检查不同，专门覆盖用户反馈的两个节点同时显示时的排序。

场景保存后重新进入游玩，排序覆盖仍有效；渲染正交和透视画面后标志均未丢失。直接读取保存的场景，五个绘制组的 `m_OverrideSorting` 均为 1。禁用状态的嵌套 Canvas 会被 Unity 临时视作根 Canvas，编辑器配置因此显式保存该标志，避免设置在保存时变回 0。
