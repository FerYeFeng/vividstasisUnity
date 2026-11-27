# 内容运行检查

生成时间：2026-10-16T15:27:29
状态：本轮批量检查已结束；存在未通过项目，不能判定为全部正常。

## 范围与限制

- 曲库：202 首、697 个难度谱面。
- 特效谱运行案例：235 个，包含独立玩法房间。
- 展开剧情库中的 196 个 ss_ 调用定义，分别检查英文、简体中文、日文；其中包含游玩对白和辅助函数，按上下文单独分类。另检查独立剧情房间。
- 特效谱以 60 Hz 推进原版脚本时间轴、自动演奏；每 2 秒调用实际 Unity 渲染，检查异常、缺失调用、纹理和房间 shader。已确认同一歌曲房间缺少公共纹理时，其余难度提前记为依赖阻塞，不计作完整游玩通过。
- 剧情模拟确认和快进输入，持久化写入隔离在测试内存中；记录跳转、对白、缺失调用和超时。
- 普通谱面检查文件与解析；不代表逐首进行了实际手动演奏。
- 本轮批量运行使用原生皮肤、正交轨道，没有穷举每套 osu 皮肤与斜轨模式的全部组合。
- 检查不启动原版游戏，不控制前台窗口。音频回调经过隔离，不能据此证明实际视频解码、音画同步、所有交互分支或视觉上完全还原。
- pass 只代表本次路径未发现阻塞；missing/fail/incomplete 均不能计作正常运行。
- ss_en_story1–8、ss_memories 是游玩时间轴对白；ss_map 等是 Soundscan 辅助函数。脱离对应上下文的孤立检查归为 context，不算通过，也不直接判定为剧情故障。
- scene_encore_story、scene_story_ch4_intro、scene_story_supernova 孤立启动时没有继承前一幕的 load_scene，记录了空脚本调用。这 3 个房间归为 context，仍需沿前置剧情串联验证。
- incomplete 中的 ss_c1_e26b_1 有轨道键交互，ss_opn_1 有首次设置和姓名输入；本轮只模拟确认与快进，超时不能直接证明这些交互损坏，也不能证明完整流程通过。
- blocked-destination：脚本发出了跳转，但现有剧情路由没有接入该目标房间，不能算流程通过。
- 发现首个缺失依赖后即记录该案例，不把后续未执行部分视为已检查；三种语言中重复出现的问题可能来自同一底层缺陷。

## 运行统计

| 检查 | pass | missing | fail | incomplete | context | 跳转未接入 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 谱面文件 | 697 | 0 | 0 | 0 | 0 | 0 |
| 特效谱运行 | 214 | 21 | 0 | 0 | 0 | 0 |
| 剧情后台渲染 | 183 | 270 | 84 | 6 | 9 | 15 |
| 剧情离线推进 | 168 | 285 | 75 | 6 | 42 | 12 |

剧情后台渲染按语言：

| 语言 | 已检查 | pass | missing | fail | incomplete | context | 跳转未接入 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 英文 | 189 | 61 | 90 | 28 | 2 | 3 | 5 |
| 简体中文 | 189 | 61 | 90 | 28 | 2 | 3 | 5 |
| 日文 | 189 | 61 | 90 | 28 | 2 | 3 | 5 |

## 特效谱问题

| 谱面 | 结果 | 首次检测时间（秒） | 问题 |
| --- | --- | ---: | --- |
| CITY RIDE IN THE JUNGLE / OPENING (`collab_city`) | missing | 143.18 | call:array_map |
| CITY RIDE IN THE JUNGLE / MIDDLE (`collab_city`) | missing | 143.18 | call:array_map |
| CITY RIDE IN THE JUNGLE / FINALE (`collab_city`) | missing | 143.18 | call:array_map |
| Crimson Dance (vivid/stasis Edit) / ENCORE (`crimson`) | missing | 235.58 | texture:sp_angelstar_checker |
| Evaniscentia / OPENING (`eva`) | missing | 192.57 | texture:sp_angelstar_checker |
| Evaniscentia / MIDDLE (`eva`) | missing | 192.57 | texture:sp_angelstar_checker |
| Evaniscentia / FINALE (`eva`) | missing | 192.57 | texture:sp_angelstar_checker |
| Evaniscentia / ENCORE (`eva`) | missing | 192.57 | texture:sp_angelstar_checker |
| Faux Real (VIVID REDUX) / OPENING (`collab_real`) | missing | 0.00 | call:surface_copy |
| Faux Real (VIVID REDUX) / MIDDLE (`collab_real`) | missing | 0.00 | call:surface_copy |
| Faux Real (VIVID REDUX) / FINALE (`collab_real`) | missing | 0.00 | call:surface_copy |
| Options / OPENING (`options`) | missing | 126.00 | texture:sp_opt_endtext1 |
| Options / MIDDLE (`options`) | missing | 126.00 | texture:sp_opt_endtext1 |
| Options / FINALE (`options`) | missing | 0.00 | texture:sp_opt_endtext1 |
| SELF / OPENING (`self`) | missing | 0.00 | texture:sp_self_stargazing, texture:sp_self_stargazing_tsuki |
| SELF / MIDDLE (`self`) | missing | 0.00 | texture:sp_self_stargazing, texture:sp_self_stargazing_tsuki |
| SELF / FINALE (`self`) | missing | 0.00 | texture:sp_self_stargazing, texture:sp_self_stargazing_tsuki |
| STARCRASHERS / OPENING (`starcrashers`) | missing | 0.00 | texture:sp_sc_firework_star, texture:sp_scmask_alli, texture:sp_scmask_buildup, texture:sp_scmask_sat, texture:sp_scmask_town, texture:sp_self_stargazing, texture:sp_self_stargazing_tsuki |
| STARCRASHERS / MIDDLE (`starcrashers`) | missing | 0.00 | texture:sp_sc_firework_star, texture:sp_scmask_alli, texture:sp_scmask_buildup, texture:sp_scmask_sat, texture:sp_scmask_town, texture:sp_self_stargazing, texture:sp_self_stargazing_tsuki |
| STARCRASHERS / FINALE (`starcrashers`) | missing | 0.00 | texture:sp_sc_firework_star, texture:sp_scmask_alli, texture:sp_scmask_buildup, texture:sp_scmask_sat, texture:sp_scmask_town, texture:sp_self_stargazing, texture:sp_self_stargazing_tsuki |
| STARCRASHERS / ENCORE (`starcrashers`) | missing | 0.00 | texture:sp_sc_firework_star, texture:sp_scmask_alli, texture:sp_scmask_buildup, texture:sp_scmask_sat, texture:sp_scmask_town, texture:sp_self_stargazing, texture:sp_self_stargazing_tsuki |

## 剧情问题

### Unity 后台渲染

- **blocked-destination**，语言 英文、简体中文、日文：The narrative room router has no destination: rpg_finallanding
  涉及：scene_ast_u_story/、scene_story/ss_ast_u

- **missing**，语言 英文、简体中文、日文：call:draw_line_width_color, call:merge_color
  涉及：scene_story/ss_c1_e12_1、scene_story/ss_c1_e14a_1、scene_story/ss_c1_e14b_1、scene_story/ss_c1_e15_1、scene_story/ss_c1_e16_2、scene_story/ss_c1_e17_1、scene_story/ss_c1_e21_1、scene_story/ss_c1_e21_3、scene_story/ss_c1_e21_4、scene_story/ss_c1_e21_5、scene_story/ss_c1_e21_6、scene_story/ss_c1_e21_7、scene_story/ss_c1_e22_1、scene_story/ss_c1_e22_3、scene_story/ss_c1_e25_1、scene_story/ss_c1_e7b_1

- **missing**，语言 英文、简体中文、日文：call:draw_surface_part_ext
  涉及：scene_story/ss_c1_e13a_1、scene_story/ss_c1_e13a_2、scene_story/ss_c1_e13a_3、scene_story/ss_c1_e13a_4、scene_story/ss_c1_e13a_5、scene_story/ss_c1_e13a_6、scene_story/ss_c1_e13a_7、scene_story/ss_c1_e13a_8、scene_story/ss_c1_e19_1、scene_story/ss_c1_e19_2、scene_story/ss_c1_e19_3、scene_story/ss_c1_e19_4、scene_story/ss_c1_e42_1、scene_story/ss_c1_ex8a_1、scene_story/ss_c1_ex8a_2、scene_story/ss_c1_ex8a_3

- **missing**，语言 英文、简体中文、日文：call:video_close, call:video_enable_loop, call:video_get_status, call:video_open, call:video_set_volume
  涉及：scene_story/ss_c1_e14a_2、scene_story/ss_c1_e3_1、scene_story/ss_c1_e3_2、scene_story/ss_c1_e6a_1、scene_story/ss_c1_ea3_5、scene_story/ss_tvo_e22_2

- **fail**，语言 英文、简体中文、日文：System.IO.FileNotFoundException: Could not find file "E:\Documents\Codex\2026-10-12\ban\work\UnityAudit\Assets\StreamingAssets\Story\node.vsd"
  涉及：scene_story/ss_c1_e15_2、scene_story/ss_c1_e16_1、scene_story/ss_c1_e21_2、scene_story/ss_c1_e22_2、scene_story/ss_c1_e23_2、scene_story/ss_c1_e26c_1、scene_story/ss_c1_e26c_2、scene_story/ss_c1_e26e、scene_story/ss_c1_e26g_1、scene_story/ss_c1_e26g_2、scene_story/ss_c1_ex11c_0、scene_story/ss_c1_ex1_2、scene_story/ss_c1_ex1_3、scene_story/ss_c1_ex1_4、scene_story/ss_c1_ex6_3、scene_story/ss_c1_ex7_4、scene_story/ss_c1_ex7_5、scene_story/ss_c1_ex7_6、scene_story/ss_c1_ex8a_4、scene_story/ss_c1_ex8a_5、scene_story/ss_c1_ex9_2、scene_story/ss_c1_ex9_3、scene_story/ss_c1_ex9_4、scene_story/ss_c1_ex9_5、scene_story/ss_c1_ex9_6、scene_story/ss_nh_opening、scene_story/ss_tvo_e22_4

- **missing**，语言 英文、简体中文、日文：call:string_count, call:string_delete
  涉及：scene_story/ss_c1_e16_3、scene_story/ss_c1_e18_1、scene_story/ss_c1_e18_2、scene_story/ss_c1_e18_3、scene_story/ss_c1_e18_4、scene_story/ss_c1_e18_5、scene_story/ss_c1_e18_6、scene_story/ss_c1_e1_2、scene_story/ss_c1_e1_3、scene_story/ss_c1_e20_1、scene_story/ss_c1_e20_2、scene_story/ss_c1_e40_1、scene_story/ss_c1_e7a_1、scene_story/ss_c1_ea2_1、scene_story/ss_c1_ea2_2、scene_story/ss_c1_ea2_3、scene_story/ss_c1_ea2_4、scene_story/ss_c1_ea3_1、scene_story/ss_c1_ex10a_1、scene_story/ss_c1_ex10a_2、scene_story/ss_c1_ex10b_1、scene_story/ss_c1_ex10b_2、scene_story/ss_c1_ex10b_3、scene_story/ss_c1_ex10c_1、scene_story/ss_c1_ex11_1、scene_story/ss_c1_ex3_1、scene_story/ss_c1_ex3_2、scene_story/ss_c1_ex8a_6、scene_story/ss_c1_ex8b_1、scene_story/ss_c1_ex8b_2、scene_story/ss_c1_ex8b_3

- **missing**，语言 英文、简体中文、日文：call:weak_ref_create
  涉及：scene_story/ss_c1_e16_4、scene_story/ss_c1_e16_5、scene_story/ss_c1_e1_1、scene_story/ss_c1_e23_1、scene_story/ss_c1_e46_1、scene_story/ss_c1_e50_10、scene_story/ss_c1_e8_1、scene_story/ss_c1_ea1_1、scene_story/ss_c1_ea3_2、scene_story/ss_c1_ea3_3、scene_story/ss_c1_ea3_4、scene_story/ss_c1_ea3_6、scene_story/ss_c1_ea4_1、scene_story/ss_c1_ea4_4、scene_story/ss_c1_ex12_1、scene_story/ss_c1_ex1_1

- **fail**，语言 英文、简体中文、日文：System.IO.InvalidDataException: Unknown original narrative texture group: tg_scene_e26
  涉及：scene_story/ss_c1_e26a

- **incomplete**，语言 英文、简体中文、日文：未在测试上限内产生场景/歌曲跳转，需人工确认交互或等待条件
  涉及：scene_story/ss_c1_e26b_1、scene_story/ss_opn_1

- **blocked-destination**，语言 英文、简体中文、日文：The narrative room router has no destination: rpg_unitynexus
  涉及：scene_story/ss_c1_e41_1

- **missing**，语言 英文、简体中文、日文：call:video_enable_loop, call:video_open, call:video_set_volume
  涉及：scene_story/ss_c1_e43_1

- **missing**，语言 英文、简体中文、日文：call:show_error
  涉及：scene_story/ss_c1_e4_1

- **missing**，语言 英文、简体中文、日文：call:variable_global_set, call:weak_ref_create
  涉及：scene_story/ss_c1_ea4_1a

- **blocked-destination**，语言 英文、简体中文、日文：The narrative room router has no destination: scene_self_unlock
  涉及：scene_story/ss_c1_ex13_1、scene_story/ss_c1_ex13_2

- **missing**，语言 英文、简体中文、日文：call:shader_set_uniform_f_array, texture:surface:3
  涉及：scene_nh_opening_story/、scene_opening_story/

### 离线脚本推进

- **blocked-destination**，语言 英文、简体中文、日文：The narrative room router has no destination: rpg_finallanding
  涉及：ss_ast_u

- **missing**，语言 英文、简体中文、日文：call:draw_line_width_color, call:merge_color
  涉及：ss_c1_e12_1、ss_c1_e14a_1、ss_c1_e14b_1、ss_c1_e15_1、ss_c1_e16_2、ss_c1_e17_1、ss_c1_e21_1、ss_c1_e21_2、ss_c1_e21_3、ss_c1_e21_4、ss_c1_e21_5、ss_c1_e21_6、ss_c1_e21_7、ss_c1_e22_1、ss_c1_e22_2、ss_c1_e22_3、ss_c1_e25_1、ss_c1_e7b_1

- **missing**，语言 英文、简体中文、日文：call:draw_surface_part_ext
  涉及：ss_c1_e13a_1、ss_c1_e13a_2、ss_c1_e13a_3、ss_c1_e13a_4、ss_c1_e13a_5、ss_c1_e13a_6、ss_c1_e13a_7、ss_c1_e13a_8、ss_c1_e19_1、ss_c1_e19_2、ss_c1_e19_3、ss_c1_e19_4、ss_c1_e26g_1、ss_c1_e42_1、ss_c1_ex8a_1、ss_c1_ex8a_2、ss_c1_ex8a_3

- **missing**，语言 英文、简体中文、日文：call:video_close, call:video_enable_loop, call:video_get_status, call:video_open, call:video_set_volume
  涉及：ss_c1_e14a_2、ss_c1_e3_1、ss_c1_e3_2、ss_c1_e6a_1、ss_c1_ea3_5、ss_tvo_e22_2

- **fail**，语言 英文、简体中文、日文：System.IO.FileNotFoundException: Could not find file "E:\UnityDLProject\vividstasisUnity\Assets\StreamingAssets\Story\node.vsd"
  涉及：ss_c1_e15_2、ss_c1_e16_1、ss_c1_e23_2、ss_c1_e26c_1、ss_c1_e26c_2、ss_c1_e26e、ss_c1_e26g_2、ss_c1_ex11c_0、ss_c1_ex1_2、ss_c1_ex1_3、ss_c1_ex1_4、ss_c1_ex6_3、ss_c1_ex7_4、ss_c1_ex7_5、ss_c1_ex7_6、ss_c1_ex8a_4、ss_c1_ex8a_5、ss_c1_ex9_2、ss_c1_ex9_3、ss_c1_ex9_4、ss_c1_ex9_5、ss_c1_ex9_6、ss_nh_opening、ss_tvo_e22_4

- **missing**，语言 英文、简体中文、日文：call:string_count, call:string_delete
  涉及：ss_c1_e16_3、ss_c1_e18_1、ss_c1_e18_2、ss_c1_e18_3、ss_c1_e18_4、ss_c1_e18_5、ss_c1_e18_6、ss_c1_e1_2、ss_c1_e1_3、ss_c1_e20_1、ss_c1_e20_2、ss_c1_e40_1、ss_c1_e7a_1、ss_c1_ea2_1、ss_c1_ea2_2、ss_c1_ea2_3、ss_c1_ea2_4、ss_c1_ea3_1、ss_c1_ex10a_1、ss_c1_ex10a_2、ss_c1_ex10b_1、ss_c1_ex10b_2、ss_c1_ex10b_3、ss_c1_ex10c_1、ss_c1_ex11_1、ss_c1_ex3_1、ss_c1_ex3_2、ss_c1_ex8a_6、ss_c1_ex8b_1、ss_c1_ex8b_2、ss_c1_ex8b_3

- **missing**，语言 英文、简体中文、日文：call:weak_ref_create
  涉及：ss_c1_e16_4、ss_c1_e16_5、ss_c1_e1_1、ss_c1_e23_1、ss_c1_e50_10、ss_c1_e8_1、ss_c1_ea1_1、ss_c1_ea3_2、ss_c1_ea3_3、ss_c1_ea3_4、ss_c1_ea3_6、ss_c1_ea4_1、ss_c1_ea4_4、ss_c1_ex12_1、ss_c1_ex1_1

- **fail**，语言 英文、简体中文、日文：System.IO.InvalidDataException: Unknown original narrative texture group: tg_scene_e26
  涉及：ss_c1_e26a

- **incomplete**，语言 英文、简体中文、日文：未在测试上限内产生场景/歌曲跳转，需人工确认交互或等待条件
  涉及：ss_c1_e26b_1、ss_opn_1

- **blocked-destination**，语言 英文、简体中文、日文：The narrative room router has no destination: rpg_unitynexus
  涉及：ss_c1_e41_1

- **missing**，语言 英文、简体中文、日文：call:video_enable_loop, call:video_open, call:video_set_volume
  涉及：ss_c1_e43_1

- **missing**，语言 英文、简体中文、日文：call:
  涉及：ss_c1_e46_1、ss_c1_e47_1、ss_c1_e48_1、ss_c1_e49_1、ss_c1_e50_1

- **missing**，语言 英文、简体中文、日文：call:show_error
  涉及：ss_c1_e4_1

- **missing**，语言 英文、简体中文、日文：call:variable_global_set, call:weak_ref_create
  涉及：ss_c1_ea4_1a

- **blocked-destination**，语言 英文、简体中文、日文：The narrative room router has no destination: scene_self_unlock
  涉及：ss_c1_ex13_1、ss_c1_ex13_2

## 翻译和字库

覆盖按唯一原文字符串统计，包含重复出现的公共标签；不按脚本数量推算。

| 语言 | 有译文 | 回退原文 | 缺失字形 |
| --- | ---: | ---: | ---: |
| 简体中文 | 2848 | 0 | 0 |
| 日文 | 364 | 2484 | 0 |

## 资源完整性

- 与原版逐文件 SHA-256 对比一致的谱面：697/697。
- 剧情图像清单：679 个图像条目、1668 帧，缺失 0 帧。
- 此处只检查已经导出的清单；运行时引用未导出图像的问题仍在前面的特效/剧情结果中列出。

## 原版目录覆盖差异

- 原版目录共有 805 个谱面文件；解析失败 0 个。
- 当前曲库未按原路径纳入 108 个文件，其中 38 个能找到逐字节相同的已导入副本，70 个没有相同内容的已导入对照。
- 未纳入文件包含特殊难度、剧情版本和旧副本。它们通过解析不代表能从 Unity 实际启动；缺少曲库入口或上下文的部分不能算完成移植，需沿原版调用链进一步核对。

| 未纳入的原版文件 | 包含谱面特效 | 已导入的相同内容 |
| --- | --- | --- |
| 00/FINALE.vsb | 是 | 未找到 |
| 00/MIDDLE.vsb | 是 | 未找到 |
| 00/OPENING.vsb | 是 | 未找到 |
| 00/SHATTER.vsb | 是 | 未找到 |
| 00/SLUMPAGE.vsb | 是 | 未找到 |
| accelerondo/OPENING.vsb | 否 | 未找到 |
| angelstar/SHATTER.vsb | 是 | 未找到 |
| angelstarplus/SHATTER.vsb | 是 | 未找到 |
| avalon/SHATTER.vsb | 否 | 未找到 |
| biet/FINALE.vsb | 否 | Charts/collab_battle/FINALE.vsb |
| biet/MIDDLE.vsb | 否 | Charts/collab_battle/MIDDLE.vsb |
| biet/OPENING.vsb | 否 | Charts/collab_battle/OPENING.vsb |
| calming/MIDDLE.vsb | 否 | 未找到 |
| cd/SHATTER.vsb | 否 | 未找到 |
| cityride/FINALE.vsb | 否 | Charts/collab_city/FINALE.vsb |
| cityride/MIDDLE.vsb | 否 | Charts/collab_city/MIDDLE.vsb |
| cityride/OPENING.vsb | 否 | Charts/collab_city/OPENING.vsb |
| collab_dreams/ENCORE.vsb | 是 | Charts/collab_dreams/FINALE.vsb |
| collab_ign/FINALE - Copy.vsb | 否 | 未找到 |
| convergence/ENCORE_STORY.vsb | 是 | 未找到 |
| convergence/FINALE_STORY.vsb | 是 | 未找到 |
| convergence/MIDDLE_STORY.vsb | 是 | 未找到 |
| convergence/OPENING_STORY.vsb | 是 | 未找到 |
| convergence/PRELUDE.vsb | 是 | 未找到 |
| cookbook/ENCORE.vsb | 否 | 未找到 |
| cookbook/FINALE.vsb | 否 | 未找到 |
| cookbook/MIDDLE.vsb | 否 | 未找到 |
| cookbook/OPENING.vsb | 否 | 未找到 |
| cookbook/timing.vsb | 否 | 未找到 |
| creation/OPENING2.vsb | 否 | Charts/creation/MIDDLE.vsb |
| desparola/SHATTER.vsb | 否 | 未找到 |
| dracula/EVIL.vsb | 是 | 未找到 |
| dracula/FINALE.vsb | 是 | 未找到 |
| dracula/SHATTER.vsb | 是 | 未找到 |
| dual/FINALE.vsb | 是 | 未找到 |
| dual/SHATTER.vsb | 是 | 未找到 |
| execute/ENCORE.vsb | 否 | 未找到 |
| execute/FINALE.vsb | 否 | 未找到 |
| execute/MIDDLE.vsb | 否 | 未找到 |
| execute/OPENING.vsb | 否 | 未找到 |
| fauxreal/FINALE.vsb | 否 | Charts/collab_real/FINALE.vsb |
| fauxreal/MIDDLE.vsb | 否 | Charts/collab_real/MIDDLE.vsb |
| fauxreal/OPENING.vsb | 否 | Charts/collab_real/OPENING.vsb |
| firstbreath/ENCORE_STORY.vsb | 是 | 未找到 |
| firstbreath/FINALE_STORY.vsb | 是 | 未找到 |
| firstbreath/MIDDLE_STORY.vsb | 是 | 未找到 |
| firstbreath/OPENING_STORY.vsb | 是 | 未找到 |
| grodescarer/SHATTER.vsb | 否 | 未找到 |
| itgo/FINALE.vsb | 否 | Charts/collab_gormx/FINALE.vsb |
| itgo/MIDDLE.vsb | 否 | Charts/collab_gormx/MIDDLE.vsb |
| itgo/OPENING.vsb | 否 | Charts/collab_gormx/OPENING.vsb |
| lastwish/PRELUDE.vsb | 是 | 未找到 |
| libertia/ENCORE_STORY.vsb | 是 | 未找到 |
| libertia/FINALE_STORY.vsb | 是 | 未找到 |
| libertia/MIDDLE_STORY.vsb | 是 | 未找到 |
| libertia/OPENING_STORY.vsb | 是 | 未找到 |
| libertia/PRELUDE.vsb | 否 | Charts/libertia/OPENING.vsb |
| lockedout/FINALE.vsb | 否 | 未找到 |
| lockedout/MIDDLE.vsb | 否 | 未找到 |
| lockedout/VANDALIZED.vsb | 否 | 未找到 |
| marenol/FINALE.vsb | 是 | 未找到 |
| marenol/MIDDLE.vsb | 是 | 未找到 |
| marenol/OPENING.vsb | 是 | 未找到 |
| memories/SHATTER.vsb | 是 | 未找到 |
| multigrode/SHATTER.vsb | 是 | 未找到 |
| n7full/SHATTER.vsb | 否 | 未找到 |
| nulctrlex/SHATTER.vsb | 是 | 未找到 |
| nullbreak/SHATTER.vsb | 否 | 未找到 |
| obair/SHATTER.vsb | 否 | 未找到 |
| pictured/ENCORE.vsb | 是 | 未找到 |
| plauditefull/SHATTER.vsb | 否 | 未找到 |
| properrhythm/ENCORE.vsb | 否 | Charts/collab_prp/ENCORE.vsb |
| properrhythm/FINALE.vsb | 否 | Charts/collab_prp/FINALE.vsb |
| properrhythm/MIDDLE.vsb | 否 | Charts/collab_prp/MIDDLE.vsb |
| properrhythm/OPENING.vsb | 否 | Charts/collab_prp/OPENING.vsb |
| pyromania/PRELUDE.vsb | 否 | 未找到 |
| rafflesia/FINALE.vsb | 否 | Charts/collab_garden/FINALE.vsb |
| rafflesia/MIDDLE.vsb | 否 | Charts/collab_garden/MIDDLE.vsb |
| rafflesia/OPENING.vsb | 否 | Charts/collab_garden/OPENING.vsb |
| ram/SHATTER.vsb | 是 | 未找到 |
| septima/MIDDLE (2).vsb | 否 | Charts/septima/MIDDLE.vsb |
| stardream/FINALE.vsb | 否 | Charts/collab_star/FINALE.vsb |
| stardream/MIDDLE.vsb | 否 | Charts/collab_star/MIDDLE.vsb |
| stardream/OPENING.vsb | 否 | Charts/collab_star/OPENING.vsb |
| stopmotion/ENCORE2.vsb | 否 | 未找到 |
| stopmotion/PRELUDE.vsb | 是 | 未找到 |
| supernova/ENCORE_STORY.vsb | 是 | 未找到 |
| supernova/FINALE_STORY.vsb | 是 | 未找到 |
| supernova/MIDDLE_STORY.vsb | 是 | 未找到 |
| supernova/OPENING_STORY.vsb | 是 | 未找到 |
| supernova/PRELUDE.vsb | 是 | 未找到 |
| terabyte/SHATTER.vsb | 否 | 未找到 |
| times/ENCORE.vsb | 是 | Charts/collab_time/ENCORE.vsb |
| times/FINALE.vsb | 是 | Charts/collab_time/FINALE.vsb |
| times/MIDDLE.vsb | 是 | Charts/collab_time/MIDDLE.vsb |
| times/OPENING.vsb | 是 | Charts/collab_time/OPENING.vsb |
| tripcoffee/FINALE.vsb | 否 | Charts/collab_trip/FINALE.vsb |
| tripcoffee/MIDDLE.vsb | 否 | Charts/collab_trip/MIDDLE.vsb |
| tripcoffee/OPENING.vsb | 否 | Charts/collab_trip/OPENING.vsb |
| tutorial2/FINALE.vsb | 是 | 未找到 |
| ultimate/ENCORE.vsb | 否 | Charts/collab_ult/ENCORE.vsb |
| ultimate/FINALE.vsb | 否 | Charts/collab_ult/FINALE.vsb |
| ultimate/MIDDLE.vsb | 否 | Charts/collab_ult/MIDDLE.vsb |
| ultimate/OPENING.vsb | 否 | Charts/collab_ult/OPENING.vsb |
| unraveling/PRELUDE.vsb | 是 | 未找到 |
| unsigned/SHATTER.vsb | 是 | 未找到 |
| untechnical/ENCORE.vsb | 是 | Charts/collab_body/ENCORE.vsb |
| valor/PRELUDE.vsb | 否 | 未找到 |

已将字库不包含的“赝品”改为“仿品”，保持原句含义并避免缺字方块。

## 原始记录

- content-runtime-report.json：Unity 批量运行记录。
- all-story-runtime.json：剧情逐段推进记录。
- ContentAuditProgress.log：按完成顺序保存的检查进度。
