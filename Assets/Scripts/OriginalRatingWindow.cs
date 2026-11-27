using System;
using System.Globalization;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace VividUnity
{
    public sealed class OriginalRatingWindow : MonoBehaviour
    {
        public GameObject view, table;
        public RectTransform window;
        public RawImage backing;
        public Texture2D[] backgrounds, exStars;
        public BitmapFont[] ratingFonts;
        public BitmapText previousName, nextName;
        public BitmapText[] ranks, titles, constants, scores, lamps, ratings;
        public RawImage[] stars;
        public Button previous, next, back;
        public GameObject leaderboardView, exportView;
        public BitmapText[] leaderRanks, leaderNames, leaderRatings, exportLabels;
        public RawImage[] leaderArrows;
        public Button[] leaderColumns, leaderScroll, exportButtons;
        public Button backgroundPrevious, backgroundNext;
        public BitmapText exportTitle, exportDescription, globalTitle, friendsTitle;
        public RawImage[] checks;
        public Texture2D[] checkTextures, saveTextures;
        public RawImage saveImage;
        public Func<WorldcrossSteam> Steam;
        public Action<int,bool,bool> Export;
        public Action Back, Closing;
        public Func<RatingSummary> Refresh;
        public bool Interactive;
        static readonly string[] pages = { "TOP 1-10 RATINGS","TOP 11-20 RATINGS","TOP 21-30 RATINGS",
            "TOP 10 EX RATINGS","RATING LEADERBOARD","GENERATE RATING IMAGE" };
        RatingSummary summary;
        int page, openedFrame;
        double began;
        bool closing;
        bool moving;
        int leaderboardColumn, exportCursor, background;
        int requestGeneration;
        readonly int[] offsets = new int[2];
        bool includeConstants = true, includeTitle = true;
        RatingLeaderboard leaderboard;
        UnityWebRequest blacklistRequest;
        static readonly string[] backgroundNames = { "missing/link","turning/point","frosted/memories",
            "last/hours","terminal/journey","plaudite" };
        float fromY;
        public void Initialize()
        {
            OriginalUiBindings.Restore(this, "Rating", view);
            previous.onClick.AddListener(() => Move(-1));
            next.onClick.AddListener(() => Move(1));
            back.onClick.AddListener(Close);
            backgroundPrevious.onClick.AddListener(() => ChangeBackground(-1));
            backgroundNext.onClick.AddListener(() => ChangeBackground(1));
            for (int i = 0; i < leaderColumns.Length; i++) {
                int column=i;
                leaderColumns[i].onClick.AddListener(() => { if (Interactive) { leaderboardColumn=column; PaintLeaderboard(); } });
            }
            for (int i = 0; i < leaderScroll.Length; i++) {
                int button=i;
                leaderScroll[i].onClick.AddListener(() => { leaderboardColumn=button/2; ScrollLeaderboard(button%2 == 0 ? -1 : 1); });
            }
            for (int i = 0; i < exportButtons.Length; i++) {
                int choice=i;
                exportButtons[i].onClick.AddListener(() => {
                    if (!Interactive) return;
                    exportCursor=choice; ActivateExport();
                });
            }
        }
        public void Show()
        {
            summary = Refresh();
            view.SetActive(true);
            page = 0; closing = false; moving = true; Interactive = true;
            leaderboardColumn=0; offsets[0]=offsets[1]=0;
            leaderboard=null;
            includeConstants=includeTitle=true; background=exportCursor=0;
            began = Time.realtimeSinceStartupAsDouble; openedFrame = Time.frameCount; fromY = 180;
            window.anchoredPosition = new Vector2(0,-fromY);
            Paint();
            globalTitle.text=LanguageService.Translate("Rating Leaderboard");
            friendsTitle.text=LanguageService.Translate("Friends");
            exportTitle.text=LanguageService.Translate("GENERATE RATING IMAGE");
            exportDescription.text=WrapDescription(LanguageService.Translate(
                "This will save an image summarizing your player rating as a Steam screenshot."));
            StartCoroutine(RefreshLeaderboard(++requestGeneration));
        }
        string WrapDescription(string value)
        {
            if (value.Contains("\n")) return value;
            string result="",line="";
            foreach (string word in value.Split(' '))
            {
                string next=line.Length == 0 ? word : line+" "+word;
                if (line.Length > 0 && exportDescription.Width(next)>280) {
                    result+=line+"\n"; line=word;
                }
                else line=next;
            }
            return result+line;
        }
        IEnumerator RefreshLeaderboard(int requestId)
        {
            var blacklist = new HashSet<ulong>();
            string path=Path.Combine(Application.persistentDataPath,"blacklist.vsd");
            if (File.Exists(path)) ReadBlacklist(File.ReadAllText(path),blacklist);
            // Use the original blacklist endpoint; never modify remote leaderboard scores.
            using (var request=UnityWebRequest.Get("https://shrinereport.xyz/blacklist.vsd"))
            {
                blacklistRequest=request; request.timeout=10;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success) {
                    blacklist.Clear(); ReadBlacklist(request.downloadHandler.text,blacklist);
                    File.WriteAllText(path,request.downloadHandler.text);
                }
                blacklistRequest=null;
            }
            if (requestId != requestGeneration || !view.activeInHierarchy || closing) yield break;
            leaderboard=new RatingLeaderboard(Steam?.Invoke(),() => Time.realtimeSinceStartupAsDouble,blacklist);
            leaderboard.Changed=PaintLeaderboard;
            leaderboard.Refresh();
        }
        static void ReadBlacklist(string text,HashSet<ulong> destination)
        {
            foreach (string line in text.Split(new[] {'\r','\n'},StringSplitOptions.RemoveEmptyEntries))
                if (ulong.TryParse(line.Trim(),out ulong id)) destination.Add(id);
        }
        void Move(int direction)
        {
            if (!Interactive) return;
            page = (page+direction+pages.Length)%pages.Length;
            Paint();
        }
        void Paint()
        {
            backing.texture = backgrounds[page <= 2 ? 0 : page-2];
            previousName.text = LanguageService.Translate(pages[(page+5)%6]);
            nextName.text = LanguageService.Translate(pages[(page+1)%6]);
            table.SetActive(page < 4);
            leaderboardView.SetActive(page == 4);
            exportView.SetActive(page == 5);
            if (page == 4) PaintLeaderboard();
            if (page == 5) PaintExport();
            if (page >= 4) return;
            var entries = page == 3 ? summary.ex10 : summary.best30;
            for (int i = 0; i < 10; i++)
            {
                int row = page == 3 ? i : page*10+i;
                RatingEntry entry = row < entries.Length ? entries[row] : null;
                var record = entry?.record;
                // Original pads missing records using song zero, whose title is N/A.
                ranks[i].text = (row+1).ToString(CultureInfo.InvariantCulture);
                titles[i].text = record?.title ?? "N/A";
                constants[i].text = (record?.constant ?? 0).ToString("0.0",CultureInfo.InvariantCulture);
                constants[i].color = DifficultyColor(record?.difficultyIndex ?? 0,record?.backstage ?? false);
                scores[i].text = (record == null ? 0 : page == 3 ? record.exScore : record.score).ToString(CultureInfo.InvariantCulture);
                lamps[i].text = page == 3 || record == null ? "" : record.lamp == 2 ? "AC" : record.lamp == 1 ? "FC" : "";
                lamps[i].color = record?.lamp == 2 ? Color.magenta : Color.cyan;
                stars[i].gameObject.SetActive(page == 3);
                if (page == 3) stars[i].texture = exStars[ExGrade(record?.exPercent ?? 0)];
                double value = (entry?.value ?? 0)/1000;
                int font = page == 3 ? 12 : RatingState.IndividualFont(value);
                ratings[i].font = ratingFonts[font];
                ratings[i].text = value.ToString("0.000",CultureInfo.InvariantCulture);
            }
        }
        public static int ExGrade(double percentage) => percentage >= 1 ? 7 : percentage >= .99 ? 6 :
            percentage >= .98 ? 5 : percentage >= .96 ? 4 : percentage >= .93 ? 3 :
            percentage >= .9 ? 2 : percentage >= .8 ? 1 : 0;
        public static Color DifficultyColor(int difficulty,bool backstage) => difficulty == 0 ? new Color(26/255f,1,85/255f) :
            difficulty == 1 ? new Color(26/255f,185/255f,1) : difficulty == 2 ? new Color(1,26/255f,74/255f) :
            backstage ? new Color(1,0,110/255f) : new Color(195/255f,66/255f,1);
        void PaintLeaderboard()
        {
            if (page != 4 || !view.activeInHierarchy) return;
            for (int column=0;column<2;column++)
            {
                var list=column == 0 ? leaderboard?.global : leaderboard?.friends;
                int count=list?.Count ?? 0;
                offsets[column]=Mathf.Clamp(offsets[column],0,Math.Max(0,count-8));
                leaderArrows[column*2].gameObject.SetActive(column == leaderboardColumn && offsets[column]>0);
                leaderArrows[column*2+1].gameObject.SetActive(column == leaderboardColumn && offsets[column]<count-8);
                int previousRank=0;
                for (int row=0;row<8;row++)
                {
                    int index=offsets[column]+row,at=column*8+row;
                    var entry=index<count ? list[index] : null;
                    leaderRanks[at].text=entry == null || entry.rank == previousRank ? "" : entry.rank.ToString();
                    previousRank=entry?.rank ?? 0;
                    string name=entry?.name ?? "";
                    while (leaderNames[at].Width(name)>95 && name.Length>0) name=name.Substring(0,name.Length-1);
                    leaderNames[at].text=name;
                    if (entry == null) leaderRatings[at].text="";
                    else {
                        double rating=entry.score/1000d;
                        leaderRatings[at].font=ratingFonts[OriginalMenuData.Load().ratingClasses.Last(item => rating>=item.threshold).font];
                        leaderRatings[at].text=rating.ToString("0.000",CultureInfo.InvariantCulture);
                    }
                }
            }
        }
        void ScrollLeaderboard(int direction)
        {
            if (!Interactive || page != 4) return;
            offsets[leaderboardColumn]+=direction; PaintLeaderboard();
        }
        void PaintExport()
        {
            checks[0].texture=checkTextures[includeConstants ? 1 : 0];
            checks[1].texture=checkTextures[includeTitle ? 1 : 0];
            string[] names={ "Include Chart Constants","Include Player Title","Background: "+backgroundNames[background] };
            for (int i=0;i<3;i++) {
                exportLabels[i].text=i == 2 ? LanguageService.Translate("Background")+": "+backgroundNames[background] :
                    LanguageService.Translate(names[i]);
                exportLabels[i].color=exportCursor == i ? Color.yellow : Color.white;
            }
            saveImage.texture=saveTextures[exportCursor == 3 ? 1 : 0];
        }
        void ActivateExport()
        {
            if (exportCursor == 0) includeConstants=!includeConstants;
            if (exportCursor == 1) includeTitle=!includeTitle;
            if (exportCursor == 2) background=(background+1)%6;
            if (exportCursor == 3) Export?.Invoke(background,includeTitle,includeConstants);
            PaintExport();
        }
        void ChangeBackground(int direction)
        {
            if (!Interactive || page != 5) return;
            exportCursor=2; background=(background+direction+6)%6; PaintExport();
        }
        void Close()
        {
            if (!Interactive) return;
            Interactive = false; closing = true; moving = true; began = Time.realtimeSinceStartupAsDouble;
            requestGeneration++;
            blacklistRequest?.Abort();
            fromY = -window.anchoredPosition.y;
            Closing?.Invoke();
        }
        void Update()
        {
            if (!view.activeInHierarchy) return;
            float elapsed = (float)(Time.realtimeSinceStartupAsDouble-began);
            if (moving) {
                window.anchoredPosition = new Vector2(0,-Mathf.Lerp(fromY,closing ? 180 : 62,
                    OriginalSongTransition.OutExpo(Mathf.Clamp01(elapsed))));
                if (elapsed >= 1) moving = false;
            }
            if (closing && elapsed >= 1) { closing = false; view.SetActive(false); Back?.Invoke(); return; }
            if (!Interactive || Time.frameCount <= openedFrame) return;
            int horizontal=MobileInput.GetKeyDown(KeyCode.LeftArrow) ? -1 : MobileInput.GetKeyDown(KeyCode.RightArrow) ? 1 : 0;
            if (horizontal != 0) {
                if (page == 5 && exportCursor == 2) { background=(background+horizontal+6)%6; PaintExport(); }
                else Move(horizontal);
            }
            int vertical=MobileInput.GetKeyDown(KeyCode.UpArrow) ? -1 : MobileInput.GetKeyDown(KeyCode.DownArrow) ? 1 : 0;
            if (Input.mouseScrollDelta.y != 0) {
                if (page == 4 || page == 5) vertical=Input.mouseScrollDelta.y > 0 ? -1 : 1;
                else Move(Input.mouseScrollDelta.y > 0 ? -1 : 1);
            }
            if (page == 4) {
                if (MobileInput.GetKeyDown(KeyCode.LeftShift) || MobileInput.GetKeyDown(KeyCode.RightShift)) {
                    leaderboardColumn=1-leaderboardColumn; PaintLeaderboard();
                }
                if (vertical != 0) ScrollLeaderboard(vertical);
            }
            if (page == 5) {
                if (vertical != 0) { exportCursor=(exportCursor+vertical+4)%4; PaintExport(); }
                if (MobileInput.GetKeyDown(RhythmApp.BindingKey(5))) ActivateExport();
            }
            if (MobileInput.GetKeyDown(RhythmApp.BindingKey(6)) || Input.GetMouseButtonDown(1)) Close();
        }
        void OnDestroy() { blacklistRequest?.Abort(); }
    }
}
