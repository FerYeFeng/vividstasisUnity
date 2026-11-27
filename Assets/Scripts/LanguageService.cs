using UnityEngine;

namespace VividUnity
{
    public static class LanguageService
    {
        static readonly string[] names = { "English", "简体中文", "日本語" };
        public static int Current => Mathf.Clamp(PlayerPrefs.GetInt("language", 0), 0, names.Length - 1);
        public static string Name => names[Current];
        public static void Cycle() { PlayerPrefs.SetInt("language", (Current + 1) % names.Length); PlayerPrefs.Save(); }
        public static string Translate(string english)
        {
            switch (english) {
                case "osu Skin": return new[] {english, "osu 皮肤", "osu スキン"}[Current];
                case "Skin": return new[] {english, "皮肤", "スキン"}[Current];
                case "Delete selected skin": return new[] {english, "删除当前皮肤", "選択中のスキンを削除"}[Current];
                case "Skin deletion failed": return new[] {english, "皮肤删除失败", "スキンの削除に失敗"}[Current];
                case "Deletes the selected skin and returns to Original.":
                    return new[] {english, "删除当前皮肤并切回原版。", "選択中のスキンを削除して元の表示に戻します。"}[Current];
                case "Original": return new[] {english, "原版", "オリジナル"}[Current];
                case "Import .osk": return new[] {english, "导入 .osk", ".osk をインポート"}[Current];
                case "Skin Track": return new[] {english, "皮肤轨道", "スキンのレーン"}[Current];
                case "Skin Notes": return new[] {english, "皮肤音符", "スキンのノーツ"}[Current];
                case "Skin Judgements": return new[] {english, "皮肤判定", "スキンの判定"}[Current];
                case "Skin Combo": return new[] {english, "皮肤连击数字", "スキンのコンボ"}[Current];
                case "Skin Hit Sounds": return new[] {english, "皮肤打击音效", "スキンのヒット音"}[Current];
                case "Skin Hit Effects": return new[] {english, "皮肤打击特效", "スキンのヒット演出"}[Current];
                case "Skin Sound Bank": return new[] {english, "皮肤音效组", "スキンのサンプルセット"}[Current];
                case "Soft": return new[] {english, "柔和", "ソフト"}[Current];
                case "Drum": return new[] {english, "鼓点", "ドラム"}[Current];
                case "Skin import failed": return new[] {english, "皮肤导入失败", "スキンのインポートに失敗"}[Current];
                case "Replaces skin assets within the original gameplay layout. Missing assets use the original skin.":
                    return new[] {english, "使用原版的位置和大小。\n缺少的资源保留原版。", "元の位置とサイズを維持。\n不足する素材は元のスキンを使用。"}[Current];
                case "Search all songs": return new[] {english, "搜索全部歌曲", "すべての曲を検索"}[Current];
                case "No matching songs": return new[] {english, "没有找到匹配的歌曲", "一致する曲がありません"}[Current];
                case "Lane Layout": return new[] {"Lane Layout", "轨道显示", "レーン表示"}[Current];
                case "Tilted Lane Settings": return new[] {"Tilted Lane Settings", "斜轨设置", "傾斜レーン設定"}[Current];
                case "Lane Mode": return new[] {"Lane Mode", "轨道模式", "レーンモード"}[Current];
                case "Orthogonal": return new[] {"Orthogonal", "正交", "正面"}[Current];
                case "Tilted (Arcaea style)": return new[] {english, "斜轨（Arcaea风格）", "傾斜（Arcaea風）"}[Current];
                case "Orthogonal Speed": return new[] {"Orthogonal Speed", "正交速度", "正面の速度"}[Current];
                case "Tilted Speed": return new[] {"Tilted Speed", "斜轨速度", "傾斜の速度"}[Current];
                case "A wide near edge and a narrow distant edge. Combo and judgement follow the lanes. Opacity: 40%.":
                    return new[] {english, "轨道近宽远窄，向远处延伸，连击和判定随轨道倾斜。\n连击和判定透明度为40%。", "手前が広く奥が狭い遠近表示。コンボと判定はレーンに追従。\n不透明度は40%。"}[Current];
                case "Scroll speed is saved separately for each lane mode.":
                    return new[] {english, "正交与斜轨的速度分别保存。", "正面と傾斜の速度は個別に保存。"}[Current];
            }
            if (Current == 0) return english;
            if (Current == 1)
                return english switch {
                    "STORY" => "故事", "SONG" => "曲目", "Prologue" => "序章",
                    "Controller Settings" => "按键设置", "Lane 1" => "轨道 1", "Lane 2" => "轨道 2",
                    "Lane 3" => "轨道 3", "Lane 4" => "轨道 4", "Restart" => "重新开始",
                    "Confirm / Enter" => "确认", "Back / Cancel" => "返回",
                    "Press any key to assign it." => "按下要绑定的按键",
                    "Press CTRL to reset to default" => "按 CTRL 恢复默认按键",
                    "Gameplay Bindings" => "游玩按键", "Menu Bindings" => "菜单按键",
                    "Video / Performance" => "画面 / 性能", "Audio" => "音频", "Gameplay" => "游玩",
                    "Accessibility" => "辅助功能", "Save Data / Other" => "存档 / 其他",
                    "Press Enter" => "按 Enter", "Windowed" => "窗口", "Fullscreen" => "全屏",
                    "Disabled" => "关闭", "Enabled" => "开启", "Default" => "默认",
                    "None" => "无", "Normal" => "普通", "Reduced" => "减少", "Modern" => "新版",
                    "Classic" => "经典", "Graph" => "图表", "Legacy" => "旧版",
                    "High (Default)" => "高（默认）", "Moderate" => "中等", "Minimal" => "最低",
                    "No Sound" => "无音效", "Type 1" => "类型 1", "Type 2" => "类型 2",
                    "Type 3" => "类型 3", "Type 4" => "类型 4", "No Display" => "不显示",
                    "Combo" => "连击", "EX Score" => "EX 分数", "Acc. Score" => "准确率分数",
                    "Max Score" => "最高可能分数", "Accuracy" => "准确率", "X-Accuracy" => "X 准确率",
                    "CRIT or Below" => "CRIT 及以下", "GREAT or Below" => "GREAT 及以下",
                    "Easier" => "简化", "Bypass" => "跳过", "Story" => "故事", "Alternate" => "替代字体",
                    "Top" => "顶部", "Bottom" => "底部", "High" => "高", "Low" => "低",
                    "Game Scale" => "游戏倍率", "Double Game Scale" => "双倍游戏倍率", "Window Scale" => "窗口倍率",
                    "Custom" => "自定义", "End" => "结局",
                    "Difficulty" => "难度", "Note Sounds" => "打击音效", "Top Display" => "顶部显示",
                    "Scroll Speed" => "音符速度", "Mirror Mode" => "镜像模式",
                    "Boost Type" => "加成类型", "Gauge Type" => "解密类型",
                    "BEGIN SONG" => "开始游玩", "OFF" => "关闭", "ON" => "开启", "COMBO" => "连击",
                    "Single" => "单曲", "Collaboration" => "联动", "Favourites" => "收藏",
                    "Rhythm Play" => "节奏游玩", "Credits" => "制作人员", "System Options" => "系统选项",
                    "SELECT CHAPTER" => "选择章节", "SONG CONFIRMATION" => "曲目确认",
                    "START" => "开始", "BACK" => "返回", "VIDEO / PERFORMANCE" => "画面 / 性能",
                    "AUDIO" => "音频", "GAMEPLAY" => "游玩", "ACCESSIBILITY" => "辅助功能",
                    "SAVE DATA / OTHER" => "存档 / 其他", "NOTE SCROLL SPEED" => "音符速度",
                    "TIMING OFFSET" => "判定偏移", "MUSIC VOLUME" => "音乐音量",
                    "AUTOPLAY" => "自动游玩", "MIRROR" => "镜像",
                    "Main Story" => "主线故事", "Chapter 1" => "第一章", "Chapter 2" => "第二章",
                    "Chapter 3" => "第三章", "Chapter 4" => "第四章", "Chapter 5" => "第五章",
                    "Chapter 6" => "第六章", "Final Chapter" => "最终章",
                    "Chapter A" => "A章", "Chapter Alpha / NEUTRON:HEXIMA" => "Alpha章 / NEUTRON:HEXIMA",
                    "All Songs" => "全部曲目",
                    "Worldcross Play" => "Worldcross 游玩", "Course Mode" => "课程模式",
                    "Song Shop" => "曲目商店", "Profile" => "个人资料", "Rating List" => "评级列表",
                    "TOP 1-10 RATINGS" => "评级前 1-10", "TOP 11-20 RATINGS" => "评级前 11-20",
                    "TOP 21-30 RATINGS" => "评级前 21-30", "TOP 10 EX RATINGS" => "EX 评级前 10",
                    "RATING LEADERBOARD" => "评级排行榜", "GENERATE RATING IMAGE" => "生成评级图片",
                    "Rating Leaderboard" => "评级排行榜", "Friends" => "好友",
                    "Include Chart Constants" => "包含谱面定数", "Include Player Title" => "包含玩家称号",
                    "Background" => "背景", "Save an image of your player rating\nas a Steam screenshot." => "保存玩家评级图片\n为 Steam 截图。",
                    "This will save an image summarizing your player rating as a Steam screenshot." => "将玩家评级汇总图片\n保存为 Steam 截图。",
                    "Achievements" => "成就", "Titles" => "称号", "Completion" => "完成度",
                    "Songs" => "歌曲", "Outfits" => "服装", "Daily" => "每日",
                    "Already unlocked!" => "已解锁！", "Unlocked!" => "已解锁！", "Off!" => "折扣！",
                    "Current Ascension:" => "当前升阶：", "Overall Mult:" => "总倍率：",
                    "Upgrade Cost" => "升级消耗", "Score" => "分数",
                    "Portrait" => "肖像", "Fullbody" => "全身", "Future" => "未来", "Dualized" => "双重",
                    "Trading Card" => "收藏卡",
                    "Guardian" => "守护者", "Witch" => "魔女", "Summer" => "夏日", "Card" => "卡片",
                    "Character Change" => "角色更换",
                    "Host Lobby" => "创建房间", "Paste Code" => "粘贴房间码", "Join Lobby" => "加入房间",
                    "Ready" => "准备", "Unready" => "取消准备", "Copy Code" => "复制房间码",
                    "Leave" => "离开房间", "Choose Song" => "选择曲目", "Options" => "游玩选项",
                    "Start Game" => "开始游戏", "Previous Song" => "上一首曲目", "Next Song" => "下一首曲目",
                    "Previous Winner" => "上局获胜者", "Starting in" => "即将开始",
                    "wins!" => "获胜！", "EX Grade" => "EX 评级", "Max Combo" => "最大连击",
                    "Rating" => "Rating", "EX Rating" => "EX Rating", "Mean" => "平均偏差",
                    "Std Dev" => "标准差", "Extra" => "更多", "Record" => "纪录",
                    "Waiting for results..." => "等待其他玩家结算...",
                    "Connected" => "已连接", "Disconnected" => "未连接",
                    "No Class" => "未评级", "Class" => "段位", "SHIFT: Emotes / Stickers" => "SHIFT：表情 / 贴纸",
                    "Course Life" => "课程生命", "Regen/Song" => "每曲恢复", "Deaths" => "死亡次数",
                    "Blood Gate" => "血之门", "Blood Trial" => "血之试炼", "Overall" => "总成绩",
                    "HIGH" => "最高分", "COURSE CLEAR" => "课程通过", "FAILED" => "失败", "QUIT" => "已退出",
                    "Steam is not running." => "Steam 尚未运行。", "Steam connection failed." => "无法连接 Steam。",
                    "Steam disconnected." => "Steam 连接已断开。", "Steam request timed out." => "Steam 请求超时。",
                    "Steam request failed." => "Steam 请求失败。", "Lobby not found." => "未找到房间。",
                    "Could not find lobby." => "无法查找房间。", "Could not create lobby." => "无法创建房间。",
                    "Could not send lobby message." => "房间消息发送失败。",
                    "Enter a six-character code." => "请输入六位房间码。",
                    "Song" => "曲目", "Artist" => "艺术家", "Chart Designer" => "谱师",
                    "CODE" => "房间码", "Level" => "等级",
                    "You!" => "你！",
                    "TYPE 1" => "类型 1", "TYPE 2" => "类型 2", "TYPE 3" => "类型 3", "TYPE 4" => "类型 4",
                    "EX SCORE" => "EX 分数", "ACC. SCORE" => "准确率分数", "MAX SCORE" => "最高可能分数",
                    "ACCURACY" => "准确率", "X-ACCURACY" => "X 准确率", "POINTS" => "点数", "BATTERY" => "电池",
                    _ => english
                };
            return english switch {
                "STORY" => "ストーリー", "SONG" => "楽曲", "Prologue" => "序章",
                "Video / Performance" => "映像 / パフォーマンス", "Audio" => "オーディオ", "Gameplay" => "ゲームプレイ",
                "Accessibility" => "アクセシビリティ", "Save Data / Other" => "セーブデータ / その他",
                "Press Enter" => "Enter を押す", "Windowed" => "ウィンドウ", "Fullscreen" => "フルスクリーン",
                "Disabled" => "無効", "Enabled" => "有効", "Default" => "標準", "None" => "なし",
                "Normal" => "通常", "Reduced" => "削減", "Modern" => "新版", "Classic" => "クラシック",
                "Graph" => "グラフ", "Legacy" => "旧版", "High (Default)" => "高（標準）",
                "Moderate" => "中", "Minimal" => "最小", "No Sound" => "音なし",
                "Type 1" => "タイプ 1", "Type 2" => "タイプ 2", "Type 3" => "タイプ 3", "Type 4" => "タイプ 4",
                "No Display" => "非表示", "Combo" => "コンボ", "EX Score" => "EXスコア",
                "Acc. Score" => "精度スコア", "Max Score" => "最大スコア", "Accuracy" => "精度",
                "X-Accuracy" => "X精度", "CRIT or Below" => "CRIT以下", "GREAT or Below" => "GREAT以下",
                "Easier" => "緩和", "Bypass" => "無効化", "Story" => "ストーリー", "Alternate" => "代替フォント",
                "Top" => "上部", "Bottom" => "下部", "High" => "高", "Low" => "低",
                "Game Scale" => "ゲーム倍率", "Double Game Scale" => "ゲーム倍率の2倍", "Window Scale" => "ウィンドウ倍率",
                "Custom" => "カスタム", "End" => "エンディング",
                "Difficulty" => "難易度", "Note Sounds" => "打鍵音", "Top Display" => "上部表示",
                "Scroll Speed" => "ノーツ速度", "Mirror Mode" => "ミラー",
                "Boost Type" => "ブースト", "Gauge Type" => "ゲージ",
                "BEGIN SONG" => "開始", "OFF" => "オフ", "ON" => "オン", "COMBO" => "コンボ",
                "Rhythm Play" => "リズムプレイ", "Credits" => "クレジット",
                "System Options" => "システムオプション", "SELECT CHAPTER" => "チャプター選択",
                "SONG CONFIRMATION" => "曲の確認", "START" => "開始", "BACK" => "戻る",
                "VIDEO / PERFORMANCE" => "映像 / パフォーマンス", "AUDIO" => "オーディオ",
                "GAMEPLAY" => "ゲームプレイ", "ACCESSIBILITY" => "アクセシビリティ",
                "SAVE DATA / OTHER" => "セーブデータ / その他", "Main Story" => "メインストーリー",
                "Chapter 1" => "チャプター1", "Chapter 2" => "チャプター2",
                "Chapter 3" => "チャプター3", "Chapter 4" => "チャプター4",
                "Chapter 5" => "チャプター5", "Chapter A" => "チャプターA",
                "Chapter 6" => "チャプター6", "Final Chapter" => "最終章",
                "Chapter Alpha / NEUTRON:HEXIMA" => "チャプターAlpha / NEUTRON:HEXIMA",
                "Controller Settings" => "キー設定", "Lane 1" => "レーン 1", "Lane 2" => "レーン 2",
                "Lane 3" => "レーン 3", "Lane 4" => "レーン 4", "Restart" => "リスタート",
                "Confirm / Enter" => "決定", "Back / Cancel" => "戻る",
                "Press any key to assign it." => "割り当てるキーを押してください",
                "Press CTRL to reset to default" => "CTRL で初期設定に戻す",
                "Gameplay Bindings" => "ゲームプレイのキー", "Menu Bindings" => "メニューのキー",
                "Worldcross Play" => "Worldcross プレイ", "Course Mode" => "コースモード",
                "Song Shop" => "楽曲ショップ", "Profile" => "プロフィール", "Rating List" => "レーティング一覧",
                "TOP 1-10 RATINGS" => "レーティング 1-10", "TOP 11-20 RATINGS" => "レーティング 11-20",
                "TOP 21-30 RATINGS" => "レーティング 21-30", "TOP 10 EX RATINGS" => "EX レーティング TOP 10",
                "RATING LEADERBOARD" => "レーティングランキング", "GENERATE RATING IMAGE" => "レーティング画像を生成",
                "Rating Leaderboard" => "レーティングランキング", "Friends" => "フレンド",
                "Include Chart Constants" => "譜面定数を表示", "Include Player Title" => "称号を表示",
                "Background" => "背景", "Save an image of your player rating\nas a Steam screenshot." => "レーティングの画像を\nSteam スクリーンショットに保存。",
                "This will save an image summarizing your player rating as a Steam screenshot." => "プレイヤーのレーティングをまとめた画像を\nSteam スクリーンショットとして保存します。",
                "Achievements" => "実績", "Titles" => "称号", "Completion" => "達成率",
                "Songs" => "楽曲", "Outfits" => "衣装", "Daily" => "デイリー",
                "Already unlocked!" => "解放済み！", "Unlocked!" => "解放済み！", "Off!" => "割引！",
                "Current Ascension:" => "現在の昇格：", "Overall Mult:" => "総倍率：",
                "Upgrade Cost" => "アップグレード費用", "Score" => "スコア",
                "Portrait" => "ポートレート", "Fullbody" => "全身", "Future" => "未来", "Dualized" => "二重",
                "Trading Card" => "トレーディングカード",
                "Guardian" => "守護者", "Witch" => "魔女", "Summer" => "夏", "Card" => "カード",
                "Character Change" => "キャラクター変更",
                "Host Lobby" => "ロビー作成", "Paste Code" => "コード貼り付け", "Join Lobby" => "ロビー参加",
                "Ready" => "準備完了", "Unready" => "準備解除", "Copy Code" => "コードコピー",
                "Leave" => "退出", "Choose Song" => "楽曲選択", "Options" => "プレイ設定",
                "Start Game" => "ゲーム開始", "Previous Song" => "前の楽曲", "Next Song" => "次の楽曲",
                "Previous Winner" => "前回の勝者", "Starting in" => "開始まで",
                "wins!" => "勝利！", "EX Grade" => "EX 評価", "Max Combo" => "最大コンボ",
                "Rating" => "Rating", "EX Rating" => "EX Rating", "Mean" => "平均偏差",
                "Std Dev" => "標準偏差", "Extra" => "詳細", "Record" => "記録",
                "Waiting for results..." => "他のプレイヤーの結果を待っています...",
                "Connected" => "接続済み", "Disconnected" => "未接続",
                "No Class" => "クラスなし", "Class" => "クラス", "SHIFT: Emotes / Stickers" => "SHIFT：エモート / スタンプ",
                "Course Life" => "コースライフ", "Regen/Song" => "曲ごとの回復", "Deaths" => "死亡回数",
                "Blood Gate" => "血の門", "Blood Trial" => "血の試練", "Overall" => "総合結果",
                "HIGH" => "最高スコア", "COURSE CLEAR" => "コースクリア", "FAILED" => "失敗", "QUIT" => "終了",
                "Steam is not running." => "Steam が起動していません。", "Steam connection failed." => "Steam 接続に失敗しました。",
                "Steam disconnected." => "Steam との接続が切れました。", "Steam request timed out." => "Steam リクエストがタイムアウトしました。",
                "Steam request failed." => "Steam リクエストに失敗しました。", "Lobby not found." => "ロビーが見つかりません。",
                "Could not find lobby." => "ロビーを検索できません。", "Could not create lobby." => "ロビーを作成できません。",
                "Could not send lobby message." => "ロビーメッセージを送信できません。",
                "Enter a six-character code." => "6文字のコードを入力してください。",
                "Song" => "楽曲", "Artist" => "アーティスト", "Chart Designer" => "譜面制作者",
                "CODE" => "部屋コード", "Level" => "レベル",
                "You!" => "あなた！",
                "TYPE 1" => "タイプ 1", "TYPE 2" => "タイプ 2", "TYPE 3" => "タイプ 3", "TYPE 4" => "タイプ 4",
                "EX SCORE" => "EXスコア", "ACC. SCORE" => "精度スコア", "MAX SCORE" => "最大スコア",
                "ACCURACY" => "精度", "X-ACCURACY" => "X精度", "POINTS" => "ポイント", "BATTERY" => "バッテリー",
                "All Songs" => "全曲", _ => english
            };
        }
    }
}
