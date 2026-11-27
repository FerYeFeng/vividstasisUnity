using System;
using UnityEngine;
using UnityEngine.UI;
namespace VividUnity
{
    public sealed class SceneBindings : MonoBehaviour
    {
        public GameObject packSelect, songSelect, gameplay, gameplaySource, results, pause, settings, confirmation, loading;
        public BitmapText selectedTitle, selectedArtist, record, bpm, length, notes, designer,
            score, exScore, combo, judgement, songLabel, difficultyLabel, time,
            resultScore, resultStatus, resultStats, resultTitle, error;
        public BitmapText songArtistLabel, songSlashLabel;
        public BitmapText collectionLabel;
        public GameObject chapterShortcut;
        public Button selectionSettings;
        public BitmapText selectionSettingsLabel;
        public RawImage originalBadge;
        public BitmapText languageLabel;
        public BitmapText confirmTitle, confirmArtist, confirmDifficulty, confirmDesigner, confirmChapter;
        public BitmapText confirmNoteSounds, confirmTopDisplay, confirmSpeed, confirmDecrypt;
        public OriginalSelectionConfirmation selectionConfirmation;
        public AudioClip[] noteSounds;
        public RawImage[] packGradients;
        public BitmapText[] packStatistics;
        public OriginalPackSelectionAnimator packAnimation;
        public BitmapText settingsCategory, settingsDescription;
        public OriginalSystemOptions systemOptions;
        public Button[] packButtons;
        public BitmapText[] packLabels, packDescriptions;
        public RawImage jacket, gameDifficulty, gameLevel;
        public Texture2D[] difficultySprites, levelSprites;
        public ScrollRect scroll;
        public RectTransform content;
        public InputField search;
        public OriginalSongSearch songSearch;
        public SongRow[] rows;
        public Button play, confirmPlay, pauseButton, retry, resume, pauseRetry, pauseBack,
            resultRetry, resultBack, openSettings, closeSettings, confirmBack;
        public Button collectionButton;
        public Button languageButton;
        public Button[] difficultyButtons, keyButtons;
        public BitmapText[] difficultyTexts, keyTexts;
        public Slider speed, offset, volume;
        public Slider autoplayProgress;
        public BitmapText speedValue, offsetValue;
        public Toggle autoplay, mirror;
        public Playfield field;
        public EffectDirector director;
        public AudioSource music, preview, effects;
        public OriginalSongTransition songTransition;
        public OriginalDiamondTransition roomTransition;
        public OriginalMainMenu mainMenu;
        public OriginalMenuTransition menuTransition;
        public OriginalCredits credits;
        public OriginalWorldcross worldcross;
        public OriginalCourses courses;
        public OriginalShop shop;
        public OriginalCharacters characters;
        public OriginalRatingWindow ratingWindow;
        public OriginalProfile profile;
        public OriginalFlowchart flowchart;
        public OriginalSoundscan soundscan;
        public OriginalNarrative narrative;
        public BitmapText[] counters;
        public GameObject[] counterRows;
        public OriginalPauseAnimator pauseAnimator;
        public BitmapText[] resultJudgements, resultMetrics;
        public OriginalResults originalResults;
    }
    [Serializable] public sealed class NoteVisual
    {
        public RectTransform root;
        public RawImage head, body, tail;
    }
}
