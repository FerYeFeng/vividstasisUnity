"""Summarize recorded content execution and localization coverage without changing game data."""
import collections
import datetime
import hashlib
import json
import pathlib
import re
import shutil

project = pathlib.Path(__file__).resolve().parents[1]
verification = project / "Verification"
audit = pathlib.Path("E:/Documents/Codex/2026-10-12/ban/work/UnityAudit/Verification/ContentAudit")
report = json.loads((audit / "report.json").read_text(encoding="utf-8-sig"))
offline_path = verification / "all-story-runtime.json"
offline = json.loads(offline_path.read_text(encoding="utf-8-sig")) if offline_path.exists() else []
context_only = {
    "ss_gate", "ss_legacy_map", "ss_map", "ss_reward", "ss_reward_substitute",
    "ss_memories", *(f"ss_en_story{index}" for index in range(1, 9)),
}
supported_rooms = {room["name"] for room in json.loads(
    (project / "Assets/StreamingAssets/Story/room-entries.json").read_text(encoding="utf-8"))["rooms"]}
supported_rooms.update({"scene_eventline", "scene_mainmenu", "scene_mainmenu_finale",
                        "scene_credits", "scene_credits_neutron"})
extra_rooms = sum(name != "scene_story" and ("story" in name or name == "scene_nh_postclear")
                  for name in supported_rooms if name not in {
                      "scene_eventline", "scene_mainmenu", "scene_mainmenu_finale", "scene_credits", "scene_credits_neutron"})
expected_story_runs = (report["storyScripts"] - len(context_only) + extra_rooms) * 3
effect_runs = sum(row["kind"] == "effect-runtime" for row in report["results"])
story_runs = sum(row["kind"] == "story-runtime" for row in report["results"])
finished = effect_runs == report["effects"] and story_runs == expected_story_runs


def classify(rows):
    for row in rows:
        name = row.get("script", row.get("id", "").split("/")[-1])
        inherited_room = row.get("id", "").split("/")[0] in {
            "scene_encore_story", "scene_story_ch4_intro", "scene_story_supernova"}
        if inherited_room and row["status"] == "missing" and row.get("missing") == ["call:"]:
            row["observed_status"] = row["status"]
            row["status"] = "context"
            row["error"] = "Isolated room startup lacks the inherited load_scene script; verify through its predecessor."
        if name in context_only and row["status"] != "pass":
            row["observed_status"] = row["status"]
            row["status"] = "context"
        destination = row.get("destination", "")
        if row["status"] == "pass" and destination and not destination.startswith("song:") and destination not in supported_rooms:
            row["observed_status"] = row["status"]
            row["status"] = "blocked-destination"
            row["error"] = "The narrative room router has no destination: " + destination
    return rows


offline = classify(offline)
classify([row for row in report["results"] if row["kind"] == "story-runtime"])
story = project / "Assets/StreamingAssets/Story"
catalog = {entry["source"]: dict(entry) for entry in json.loads(
    (story / "localization.json").read_text(encoding="utf-8"))["entries"]}
sources = {episode["episode"]: episode for episode in json.loads(
    (story / "translation-source.json").read_text(encoding="utf-8"))["episodes"]}
song_names = {song["id"]: song["title"] for song in json.loads(
    (project / "Assets/StreamingAssets/Library/catalog.json").read_text(encoding="utf-8"))["songs"]}
for path in sorted((story / "Translations").glob("*.json")):
    batch = json.loads(path.read_text(encoding="utf-8"))
    source = sources[batch["episode"]]
    for index, text in enumerate(source["sources"]):
        entry = catalog.setdefault(text, {"source": text})
        for language in ("zh", "ja"):
            if language in batch:
                entry[language] = batch[language][index]

lines = [
    "# 内容运行检查",
    "",
    "生成时间：" + datetime.datetime.now().isoformat(timespec="seconds"),
    "状态：" + ("本轮批量检查已结束；存在未通过项目，不能判定为全部正常。" if finished else
              f"批量检查进行中：特效 {effect_runs}/{report['effects']}，剧情渲染 {story_runs}/{expected_story_runs}。"),
    "",
    "## 范围与限制",
    "",
    f"- 曲库：{report['songs']} 首、{report['charts']} 个难度谱面。",
    f"- 特效谱运行案例：{report['effects']} 个，包含独立玩法房间。",
    f"- 展开剧情库中的 {report['storyScripts']} 个 ss_ 调用定义，分别检查英文、简体中文、日文；其中包含游玩对白和辅助函数，按上下文单独分类。另检查独立剧情房间。",
    "- 特效谱以 60 Hz 推进原版脚本时间轴、自动演奏；每 2 秒调用实际 Unity 渲染，检查异常、缺失调用、纹理和房间 shader。已确认同一歌曲房间缺少公共纹理时，其余难度提前记为依赖阻塞，不计作完整游玩通过。",
    "- 剧情模拟确认和快进输入，持久化写入隔离在测试内存中；记录跳转、对白、缺失调用和超时。",
    "- 普通谱面检查文件与解析；不代表逐首进行了实际手动演奏。",
    "- 本轮批量运行使用原生皮肤、正交轨道，没有穷举每套 osu 皮肤与斜轨模式的全部组合。",
    "- 检查不启动原版游戏，不控制前台窗口。音频回调经过隔离，不能据此证明实际视频解码、音画同步、所有交互分支或视觉上完全还原。",
    "- pass 只代表本次路径未发现阻塞；missing/fail/incomplete 均不能计作正常运行。",
    "- ss_en_story1–8、ss_memories 是游玩时间轴对白；ss_map 等是 Soundscan 辅助函数。脱离对应上下文的孤立检查归为 context，不算通过，也不直接判定为剧情故障。",
    "- scene_encore_story、scene_story_ch4_intro、scene_story_supernova 孤立启动时没有继承前一幕的 load_scene，记录了空脚本调用。这 3 个房间归为 context，仍需沿前置剧情串联验证。",
    "- incomplete 中的 ss_c1_e26b_1 有轨道键交互，ss_opn_1 有首次设置和姓名输入；本轮只模拟确认与快进，超时不能直接证明这些交互损坏，也不能证明完整流程通过。",
    "- blocked-destination：脚本发出了跳转，但现有剧情路由没有接入该目标房间，不能算流程通过。",
    "- 发现首个缺失依赖后即记录该案例，不把后续未执行部分视为已检查；三种语言中重复出现的问题可能来自同一底层缺陷。",
    "",
    "## 运行统计",
    "",
    "| 检查 | pass | missing | fail | incomplete | context | 跳转未接入 |",
    "| --- | ---: | ---: | ---: | ---: | ---: | ---: |",
]
for kind, label in (("chart-files", "谱面文件"), ("effect-runtime", "特效谱运行"), ("story-runtime", "剧情后台渲染")):
    counts = collections.Counter(row["status"] for row in report["results"] if row["kind"] == kind)
    lines.append("| " + label + " | " + " | ".join(str(counts[key]) for key in
                 ("pass", "missing", "fail", "incomplete", "context", "blocked-destination")) + " |")
if offline:
    counts = collections.Counter(row["status"] for row in offline)
    lines.append("| 剧情离线推进 | " + " | ".join(str(counts[key]) for key in
                 ("pass", "missing", "fail", "incomplete", "context", "blocked-destination")) + " |")

lines += ["", "剧情后台渲染按语言：", "",
          "| 语言 | 已检查 | pass | missing | fail | incomplete | context | 跳转未接入 |",
          "| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |"]
for language, label in enumerate(("英文", "简体中文", "日文")):
    rows = [row for row in report["results"] if row["kind"] == "story-runtime" and row["language"] == language]
    counts = collections.Counter(row["status"] for row in rows)
    lines.append("| " + label + " | " + str(len(rows)) + " | " + " | ".join(str(counts[key]) for key in
                 ("pass", "missing", "fail", "incomplete", "context", "blocked-destination")) + " |")

lines += ["", "## 特效谱问题", "", "| 谱面 | 结果 | 首次检测时间（秒） | 问题 |",
          "| --- | --- | ---: | --- |"]
for row in report["results"]:
    if row["kind"] != "effect-runtime" or row["status"] == "pass":
        continue
    problem = ", ".join(row.get("missing") or []) or (row.get("error") or "").splitlines()[0]
    song_id, difficulty = row["id"].split("/", 1)
    label = song_names.get(song_id, song_id) + " / " + difficulty + " (`" + song_id + "`)"
    lines.append(f"| {label.replace('|', '/')} | {row['status']} | {row['seconds']:.2f} | {problem.replace('|', '/')} |")

lines += ["", "## 剧情问题", ""]
story_rows = [row for row in report["results"] if row["kind"] == "story-runtime"]
for group_name, rows in (("Unity 后台渲染", story_rows), ("离线脚本推进", offline)):
    lines += ["### " + group_name, ""]
    grouped = collections.defaultdict(list)
    for row in rows:
        if row["status"] in ("pass", "context"):
            continue
        missing = ", ".join(row.get("missing") or [])
        error = (row.get("error") or "").splitlines()
        key = missing or (error[0] if error else "未在测试上限内产生场景/歌曲跳转，需人工确认交互或等待条件")
        grouped[(row["status"], key)].append(row)
    for (status, problem), members in grouped.items():
        labels = sorted({row.get("script", row.get("id", "")) for row in members})
        languages = "、".join(("英文", "简体中文", "日文")[value]
                            for value in sorted({row["language"] for row in members}))
        lines += [f"- **{status}**，语言 {languages}：{problem}",
                  "  涉及：" + "、".join(labels), ""]
    if not grouped:
        lines += ["本轮未记录失败。", ""]

lines += ["## 翻译和字库", "",
          "覆盖按唯一原文字符串统计，包含重复出现的公共标签；不按脚本数量推算。", "",
          "| 语言 | 有译文 | 回退原文 | 缺失字形 |", "| --- | ---: | ---: | ---: |"]
for language, font_name, label in (("zh", "zh_hans", "简体中文"), ("ja", "ja", "日文")):
    glyphs = {entry["character"] for entry in json.loads(
        (project / f"Assets/StreamingAssets/PixelFonts/{font_name}.json").read_text(encoding="utf-8"))["glyphs"]}
    present = [entry[language] for entry in catalog.values() if entry.get(language)]
    missing = {char for text in present for char in re.sub(r"`[a-z]\{[^}]*\}|`[a-z]", "", text)
               if not char.isspace() and ord(char) not in glyphs}
    lines.append(f"| {label} | {len(present)} | {len(catalog) - len(present)} | {len(missing)} |")
    if missing:
        lines.append("缺字：" + " ".join(f"{char}(U+{ord(char):04X})" for char in sorted(missing)))
original = pathlib.Path("E:/SteamLibrary/steamapps/common/vividstasis")
songs = json.loads((project / "Assets/StreamingAssets/Library/catalog.json").read_text(encoding="utf-8"))["songs"]
identical = 0
changed = []
imported_paths = set()
imported_hashes = collections.defaultdict(list)
for song in songs:
    for chart in song["charts"]:
        imported = project / "Assets/StreamingAssets/Library" / chart["file"]
        source = original / chart["file"]
        digest = hashlib.sha256(imported.read_bytes()).digest()
        imported_paths.add(chart["file"].replace("\\", "/"))
        imported_hashes[digest].append(chart["file"])
        if source.exists() and digest == hashlib.sha256(source.read_bytes()).digest():
            identical += 1
        else:
            changed.append(chart["file"])
art = json.loads((story / "Art/sprites.json").read_text(encoding="utf-8"))["sprites"]
missing_frames = []
frame_count = 0
for sprite in art:
    for frame in range(sprite["count"]):
        frame_count += 1
        path = story / "Art" / f"{sprite['name']}_{frame}.png"
        if not path.is_file():
            missing_frames.append(path.name)
lines += ["", "## 资源完整性", "",
          f"- 与原版逐文件 SHA-256 对比一致的谱面：{identical}/{report['charts']}。",
          f"- 剧情图像清单：{len(art)} 个图像条目、{frame_count} 帧，缺失 {len(missing_frames)} 帧。",
          "- 此处只检查已经导出的清单；运行时引用未导出图像的问题仍在前面的特效/剧情结果中列出。"]
if changed:
    lines.append("- 谱面内容不同或找不到原始对照：" + "、".join(changed))
if missing_frames:
    lines.append("- 缺失图像帧：" + "、".join(missing_frames))
inventory_path = verification / "original-chart-inventory.json"
if inventory_path.exists():
    inventory = json.loads(inventory_path.read_text(encoding="utf-8-sig"))
    unlisted = []
    for item in inventory:
        relative = "Charts/" + item["file"]
        if relative in imported_paths:
            continue
        item = dict(item)
        digest = hashlib.sha256((original / relative).read_bytes()).digest()
        item["identical_imports"] = imported_hashes.get(digest, [])
        unlisted.append(item)
    without_counterpart = [item for item in unlisted if not item["identical_imports"]]
    (verification / "unlisted-original-charts.json").write_text(
        json.dumps(unlisted, ensure_ascii=False, indent=2), encoding="utf-8")
    lines += ["", "## 原版目录覆盖差异", "",
              f"- 原版目录共有 {len(inventory)} 个谱面文件；解析失败 {sum(item['status'] != 'pass' for item in inventory)} 个。",
              f"- 当前曲库未按原路径纳入 {len(unlisted)} 个文件，其中 {len(unlisted) - len(without_counterpart)} 个能找到逐字节相同的已导入副本，{len(without_counterpart)} 个没有相同内容的已导入对照。",
              "- 未纳入文件包含特殊难度、剧情版本和旧副本。它们通过解析不代表能从 Unity 实际启动；缺少曲库入口或上下文的部分不能算完成移植，需沿原版调用链进一步核对。",
              "", "| 未纳入的原版文件 | 包含谱面特效 | 已导入的相同内容 |", "| --- | --- | --- |"]
    for item in unlisted:
        aliases = item["identical_imports"]
        lines.append("| " + item["file"] + " | " + ("是" if item.get("gimmicks") else "否") + " | " +
                     ("、".join(aliases[:3]) if aliases else "未找到") + " |")
lines += ["", "已将字库不包含的“赝品”改为“仿品”，保持原句含义并避免缺字方块。",
          "", "## 原始记录", "", "- content-runtime-report.json：Unity 批量运行记录。",
          "- all-story-runtime.json：剧情逐段推进记录。",
          "- ContentAuditProgress.log：按完成顺序保存的检查进度。", ""]
verification.mkdir(exist_ok=True)
(verification / "ContentAuditSummary.md").write_text("\n".join(lines), encoding="utf-8")
shutil.copyfile(audit / "report.json", verification / "content-runtime-report.json")
shutil.copyfile(audit / "progress.log", verification / "ContentAuditProgress.log")
print(json.dumps({"runtime": collections.Counter(row["status"] for row in report["results"]),
                  "offline_story": collections.Counter(row["status"] for row in offline),
                  "output": str(verification / "ContentAuditSummary.md")}, ensure_ascii=False))
