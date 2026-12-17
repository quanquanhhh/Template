using UnityEngine;
using UnityEngine.UI;

namespace MythMerge
{
    public sealed class ChristmasGameView : MonoBehaviour
    {
        public Button HomeButton;
        public Button RestartButton;
        public Button AdButton;
        public Button HintButton;
        public Button BlankButton;
        public AudioSource MusicSource;
        public AudioSource EffectSource;
        public Text LevelLabel;
        public Text TimerLabel;
        public Text MovesLabel;
        public Text ToastLabel;
        public Text GoalLabel;
        public RectTransform BoardFrame;
        public RectTransform Board;
        public RectTransform Tray;
        public RectTransform Effects;
        public ChristmasColumnView ColumnPrefab;
        public ChristmasSlotView SlotPrefab;
        public ChristmasTileView TilePrefab;
        public GameObject ResultPanel;
        public Text ResultTitle;
        public Text ResultMessage;
        public Button ResultNextButton;
        public Button ResultRetryButton;
        public Button ResultHomeButton;
        public Sprite[] TileSprites;
    }
}
