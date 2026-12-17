using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using MGame;
using MythMerge.ChristmasSort;
using MythMerge.LauncherEngine;
using Newtonsoft.Json;
using UnityEngine;
using YooAsset;

namespace MythMerge
{
    public partial class GameApp
    {
        private const int ChristmasLevelCount = 35;
        private const string ChristmasPrefs = "MM1.Christmas.";
        private readonly List<PetLevel> christmasLevels = new List<PetLevel>();
        private readonly List<AssetHandle> christmasPrefabHandles = new List<AssetHandle>(2);
        private readonly List<PetMove> christmasHintRoute = new List<PetMove>();
        private readonly PetApplicationSuspension christmasSuspension = new PetApplicationSuspension();
        private CancellationTokenSource christmasLifetime;
        private ChristmasLobbyView christmasLobby;
        private ChristmasGameView christmasGame;
        private PetLevel christmasLevel;
        private PetState christmasState;
        private PetInteraction christmasInput;
        private PetMove christmasVisibleHint;
        private int christmasLevelIndex;
        private int christmasRouteIndex;
        private int christmasTutorialStep;
        private int christmasSession;
        private int christmasResumedFrame;
        private bool christmasTeaching;
        private bool christmasPlaying;
        private bool christmasSearching;
        private bool christmasSuspended;
        private float christmasRemaining;
        private float christmasToastUntil;

        private async UniTask StartChristmasAsync(CancellationToken launcherToken)
        {
            christmasLifetime = CancellationTokenSource.CreateLinkedTokenSource(launcherToken);
            var token = christmasLifetime.Token;
            var canvas = GameObject.Find("Root/UIRoot/UICanvas");
            if (canvas == null)
            {
                throw new InvalidOperationException("Christmas requires Root/UIRoot/UICanvas.");
            }

            await LoadChristmasLevels(token);
            christmasLobby = await LoadChristmasView<ChristmasLobbyView>("ChristmasLobby", canvas.transform, token);
            christmasGame = await LoadChristmasView<ChristmasGameView>("ChristmasGame", canvas.transform, token);
            ConfigureChristmasViews();
            PrepareChristmasAudio();
            UpdateScheduler.HookUpdate(TickChristmas);
            Utility.Unity.AddOnApplicationPauseListener(PauseChristmasForApplication);
            Application.focusChanged += FocusChristmasForApplication;
            ShowChristmasLobby();
        }

        private async UniTask LoadChristmasLevels(CancellationToken token)
        {
            for (int id = 1; id <= ChristmasLevelCount; id++)
            {
                var address = $"level-{id:00}";
                var handle = AssetModule.Instance.LoadAssetAsyncHandle<TextAsset>(address);
                try
                {
                    await handle.ToUniTask(token);
                    var asset = (TextAsset)handle.AssetObject;
                    var level = JsonConvert.DeserializeObject<PetLevel>(asset.text);
                    var errors = PetLayout.Validate(level);
                    if (level == null || level.id != id || errors.Count != 0)
                    {
                        throw new InvalidOperationException($"{address}: invalid campaign data. {string.Join(" ", errors)}");
                    }

                    christmasLevels.Add(level);
                }
                finally
                {
                    handle.Release();
                }
            }
        }

        private async UniTask<T> LoadChristmasView<T>(string address, Transform parent, CancellationToken token)
            where T : MonoBehaviour
        {
            var handle = AssetModule.Instance.LoadAssetAsyncHandle<GameObject>(address);
            try
            {
                await handle.ToUniTask(token);
                var prefab = (GameObject)handle.AssetObject;
                if (!prefab.TryGetComponent<T>(out var view))
                {
                    throw new InvalidOperationException($"{address}: missing {typeof(T).Name} on the prefab root.");
                }

                var instance = UnityEngine.Object.Instantiate(view, parent, false);
                christmasPrefabHandles.Add(handle);
                return instance;
            }
            catch
            {
                handle.Release();
                throw;
            }
        }

        private void ConfigureChristmasViews()
        {
            christmasLobby.PlayButton.onClick.AddListener(PlayChristmasFromLobby);
            christmasLobby.SettingsButton.onClick.AddListener(OpenChristmasSettings);
            christmasLobby.SettingsCloseButton.onClick.AddListener(CloseChristmasSettings);
            christmasLobby.MusicToggle.onValueChanged.AddListener(EnableChristmasMusic);
            christmasLobby.SoundToggle.onValueChanged.AddListener(EnableChristmasSound);
            christmasLobby.LevelsButton.onClick.AddListener(OpenChristmasLevels);
            christmasLobby.LevelsCloseButton.onClick.AddListener(CloseChristmasLevels);
            for (int index = 0; index < christmasLobby.LevelButtons.Length; index++)
            {
                int capturedIndex = index;
                christmasLobby.LevelButtons[index].onClick.AddListener(() => StartChristmasLevel(capturedIndex));
            }

            christmasGame.HomeButton.onClick.AddListener(ShowChristmasLobby);
            christmasGame.RestartButton.onClick.AddListener(RetryChristmasLevel);
            christmasGame.BlankButton.onClick.AddListener(CancelChristmasSelection);
            christmasGame.AdButton.onClick.AddListener(ExplainChristmasStorage);
            christmasGame.HintButton.onClick.AddListener(RequestChristmasHint);
            christmasGame.ResultNextButton.onClick.AddListener(AdvanceChristmasLevel);
            christmasGame.ResultRetryButton.onClick.AddListener(RetryChristmasLevel);
            christmasGame.ResultHomeButton.onClick.AddListener(ShowChristmasLobby);
        }

        private async UniTask StopChristmasAsync()
        {
            bool started = christmasLifetime != null;
            christmasLifetime?.Cancel();
            christmasLifetime?.Dispose();
            christmasLifetime = null;
            UpdateScheduler.UnhookUpdate(TickChristmas);
            Utility.Unity.RemoveOnApplicationPauseListener(PauseChristmasForApplication);
            Application.focusChanged -= FocusChristmasForApplication;
            christmasSuspension.SetPaused(false);
            christmasSuspension.SetFocused(true);
            christmasSuspended = false;
            EndChristmasBoard();
            ReleaseChristmasAudio();

            if (christmasGame != null)
            {
                christmasGame.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(christmasGame.gameObject);
                christmasGame = null;
            }

            if (christmasLobby != null)
            {
                christmasLobby.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(christmasLobby.gameObject);
                christmasLobby = null;
            }

            var handles = christmasPrefabHandles.ToArray();
            christmasPrefabHandles.Clear();
            christmasLevels.Clear();
            if (started && Application.isPlaying)
            {
                await UniTask.NextFrame();
            }

            foreach (var handle in handles)
            {
                handle.Release();
            }
        }

        private void PlayChristmasFromLobby()
        {
            StartChristmasLevel(PlayerPrefs.GetInt(ChristmasPrefs + "NextLevel", 1) - 1);
        }

        private void ShowChristmasLobby()
        {
            EndChristmasBoard();
            christmasGame.gameObject.SetActive(false);
            christmasLobby.SettingsPanel.SetActive(false);
            christmasLobby.LevelsPanel.SetActive(false);
            christmasLobby.gameObject.SetActive(true);
            int next = Mathf.Clamp(PlayerPrefs.GetInt(ChristmasPrefs + "NextLevel", 1), 1, christmasLevels.Count);
            christmasLobby.LevelLabel.text = $"LEVEL {next}";
            var today = DateTime.Today;
            var christmas = new DateTime(today.Year, 12, 25);
            if (today > christmas)
            {
                christmas = christmas.AddYears(1);
            }

            int days = (christmas - today).Days;
            christmasLobby.CountdownLabel.text = days == 0 ? "MERRY CHRISTMAS!" : $"{days} DAYS TO CHRISTMAS";
            var gameFsm = Get<GameFsm>();
            if (!(gameFsm.currentState is FsmStateLobby))
            {
                gameFsm.ToState<FsmStateLobby>();
            }
            RefreshChristmasMusic();
        }

        private void OpenChristmasSettings()
        {
            PlayChristmasClick();
            christmasLobby.MusicToggle.SetIsOnWithoutNotify(PlayerPrefs.GetInt(ChristmasPrefs + "Music", 1) != 0);
            christmasLobby.SoundToggle.SetIsOnWithoutNotify(PlayerPrefs.GetInt(ChristmasPrefs + "Sound", 1) != 0);
            christmasLobby.SettingsPanel.SetActive(true);
        }

        private void CloseChristmasSettings()
        {
            PlayChristmasClick();
            christmasLobby.SettingsPanel.SetActive(false);
            PlayerPrefs.Save();
        }

        private void OpenChristmasLevels()
        {
            PlayChristmasClick();
            christmasLobby.LevelsPanel.SetActive(true);
        }

        private void CloseChristmasLevels()
        {
            PlayChristmasClick();
            christmasLobby.LevelsPanel.SetActive(false);
        }

        private void StartChristmasLevel(int index)
        {
            EndChristmasBoard();
            christmasLevelIndex = Mathf.Clamp(index, 0, christmasLevels.Count - 1);
            christmasLevel = christmasLevels[christmasLevelIndex];
            christmasState = PetRules.CreateState(christmasLevel);
            christmasInput = new PetInteraction(christmasState, true);
            christmasRemaining = christmasLevel.seconds;
            christmasTeaching = christmasLevel.tutorial;
            christmasTutorialStep = 0;
            christmasRouteIndex = 0;
            christmasHintRoute.AddRange(christmasLevel.solution);
            christmasPlaying = true;
            var gameFsm = Get<GameFsm>();
            if (!(gameFsm.currentState is FsmStateMerge))
            {
                gameFsm.ToState<FsmStateMerge>();
            }

            christmasLobby.gameObject.SetActive(false);
            christmasGame.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            christmasGame.ResultPanel.SetActive(false);
            christmasGame.LevelLabel.text = $"LEVEL {christmasLevel.id}";
            christmasGame.ToastLabel.text = string.Empty;
            Canvas.ForceUpdateCanvases();
            BuildChristmasBoard();
            RefreshChristmasHud();
            RefreshChristmasSelection();
            RefreshChristmasMusic();
            PlayChristmasClick();

            PlayerPrefs.SetInt(ChristmasPrefs + "NextLevel", christmasLevelIndex + 1);
            PlayerPrefs.Save();
        }

        private void RetryChristmasLevel()
        {
            StartChristmasLevel(christmasLevelIndex);
        }

        private void AdvanceChristmasLevel()
        {
            if (christmasLevelIndex + 1 < christmasLevels.Count)
            {
                StartChristmasLevel(christmasLevelIndex + 1);
            }
            else
            {
                ShowChristmasLobby();
                OpenChristmasLevels();
            }
        }

        private void ShowChristmasResult(bool complete)
        {
            christmasPlaying = false;
            christmasGame.ResultTitle.text = complete ? "ALL SORTED!" : "TIME'S UP!";
            christmasGame.ResultMessage.text = complete ? $"LEVEL {christmasLevel.id}  ·  {christmasState.moves} MOVES" : "Give Santa's workshop another try.";
            christmasGame.ResultNextButton.gameObject.SetActive(complete);
            christmasGame.ResultRetryButton.gameObject.SetActive(!complete);
            christmasGame.ResultPanel.SetActive(true);
            if (complete)
            {
                PlayChristmasComplete();
            }
        }

        private void TickChristmas()
        {
            if (!christmasPlaying || christmasSuspended || Time.frameCount == christmasResumedFrame)
            {
                return;
            }

            StepChristmasLifts(Mathf.Min(Time.unscaledDeltaTime, .05f));
            if (!christmasInput.Moves.HasPending && !christmasSearching && !ChristmasTutorialActive())
            {
                christmasRemaining = Mathf.Max(0f, christmasRemaining - Time.unscaledDeltaTime);
                UpdateChristmasTimer();
                if (christmasRemaining <= 0 && christmasState.rules.timeoutFails)
                {
                    ShowChristmasResult(false);
                }
            }

            if (christmasToastUntil != 0f && Time.unscaledTime >= christmasToastUntil)
            {
                christmasToastUntil = 0f;
                christmasGame.ToastLabel.text = string.Empty;
                RefreshChristmasSelection();
            }
        }

        private bool ChristmasTutorialActive()
        {
            return christmasTeaching && christmasTutorialStep < christmasLevel.solution.Count;
        }

        private void UpdateChristmasTimer()
        {
            int seconds = Mathf.CeilToInt(christmasRemaining);
            christmasGame.TimerLabel.text = $"{seconds / 60:00}:{seconds % 60:00}";
        }

        private void RefreshChristmasHud()
        {
            UpdateChristmasTimer();
            int completed = 0;
            foreach (bool isComplete in christmasState.completed)
            {
                if (isComplete)
                {
                    completed++;
                }
            }

            christmasGame.MovesLabel.text = $"{christmasState.moves} MOVES";
            christmasGame.GoalLabel.text = $"{completed}/{christmasState.ColumnCount - 1} SORTED";
        }

        private void PauseChristmasForApplication(bool paused)
        {
            christmasSuspension.SetPaused(paused);
            RefreshChristmasSuspension();
        }

        private void FocusChristmasForApplication(bool focused)
        {
            if (!Application.isBatchMode)
            {
                christmasSuspension.SetFocused(focused);
                RefreshChristmasSuspension();
            }
        }

        private void RefreshChristmasSuspension()
        {
            bool wasSuspended = christmasSuspended;
            christmasSuspended = christmasSuspension.IsSuspended;
            if (christmasSuspended)
            {
                PlayerPrefs.Save();
            }
            else if (wasSuspended)
            {
                christmasResumedFrame = Time.frameCount;
            }

            RefreshChristmasMusic();
        }

        private void ExplainChristmasStorage()
        {
            ShowChristmasToast("This tray slot is locked.");
        }

        private void ShowChristmasToast(string message, float seconds = 2.5f)
        {
            christmasGame.ToastLabel.text = message;
            christmasToastUntil = Time.unscaledTime + seconds;
        }

        private async void RequestChristmasHint()
        {
            if (!christmasPlaying || christmasSearching || christmasInput.Moves.HasPending)
            {
                return;
            }

            if (christmasInput.Selection != null)
            {
                ShowChristmasToast("Tap an empty area to set the group down.");
                return;
            }

            if (christmasRouteIndex < christmasHintRoute.Count)
            {
                ShowChristmasHint(christmasHintRoute[christmasRouteIndex]);
                return;
            }

            christmasSearching = true;
            int session = christmasSession;
            var snapshot = christmasState.Clone();
            ShowChristmasToast("Finding a move…", 6f);
            try
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                await UniTask.Yield();
                var solution = PetSolver.SolveState(snapshot, 8000, 150).solution;
#else
                var token = christmasLifetime.Token;
                var solution = (await Task.Run(() => PetSolver.SolveState(snapshot, 150000, 4500, token), token)).solution;
#endif
                if (session != christmasSession)
                {
                    return;
                }

                if (solution == null || solution.Count == 0)
                {
                    ShowChristmasToast("No route found. Try restarting the level.");
                    return;
                }

                christmasHintRoute.Clear();
                christmasHintRoute.AddRange(solution);
                christmasRouteIndex = 0;
                ShowChristmasHint(christmasHintRoute[0]);
            }
            catch (Exception error)
            {
                if (session == christmasSession)
                {
                    Debug.LogWarning(error.Message);
                    ShowChristmasToast("A hint is unavailable right now.");
                }
            }
            finally
            {
                if (session == christmasSession)
                {
                    christmasSearching = false;
                }
            }
        }

        private void ShowChristmasHint(PetMove move)
        {
            var preview = PetRules.PreviewTransfer(christmasState, move.from, move.to);
            if (!preview.allowed)
            {
                ShowChristmasToast("This move is no longer available.");
                return;
            }

            christmasVisibleHint = move;
            RefreshChristmasSelection();
            ShowChristmasToast($"Tap {ChristmasEndpointName(move.from)}, then {ChristmasEndpointName(move.to)}.", 3.5f);
        }

        private string ChristmasEndpointName(int endpoint)
        {
            return endpoint < christmasState.ColumnCount ? $"column {endpoint + 1}" : $"tray slot {endpoint - christmasState.ColumnCount + 1}";
        }
    }
}

