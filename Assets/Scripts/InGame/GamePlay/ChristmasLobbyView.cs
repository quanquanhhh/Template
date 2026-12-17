using UnityEngine;
using UnityEngine.UI;

namespace MythMerge
{
    public sealed class ChristmasLobbyView : MonoBehaviour
    {
        public Button PlayButton;
        public Button SettingsButton;
        public Text LevelLabel;
        public Text CountdownLabel;
        public GameObject SettingsPanel;
        public Button SettingsCloseButton;
        public Toggle MusicToggle;
        public Toggle SoundToggle;
        public Button LevelsButton;
        public GameObject LevelsPanel;
        public Button LevelsCloseButton;
        public Button[] LevelButtons;
        public AudioSource MusicSource;
        public AudioSource EffectSource;
    }
}
