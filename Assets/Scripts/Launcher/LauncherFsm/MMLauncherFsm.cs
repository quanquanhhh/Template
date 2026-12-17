// **********************************************
// 
// Author : xuejie.guo
// Date : 2023/06/25/10:38
// Ver : 1.0.0
// Description : LauncherFsm.cs
// ChangeLog :
// **********************************************
using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using YooAsset;
using MythMerge.LauncherEngine;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MythMerge
{
    public class MMLauncherFsm
    {
        private IFsmManager _fsmManager;
        private IFsm<MMLauncherFsm> _fsm;
        private bool _failed;

        public TextMeshProUGUI debugText;

        public float accumulateProgress = 0.0f;
        public float displayProgress = 0.0f;

        public bool IsFetchVersionInfoSucceed = false;

        public GameObject LoadingView;

        public ResourcePackage Package { get; set; }
        public Assembly HotAssembly { get; set; }
        public Func<Task> ExitGame { get; set; }
        public CancellationToken Token { get; private set; }

        public Type[] fsmStateTypes =
        {
            typeof(MMFsmStateSetUpViewResolution),
            typeof(MMFsmStateShowSplash),
            typeof(MMFsmStateFetchVersionInfo),
            typeof(MMFsmStateInitializeResources),
            typeof(MMFsmStateCheckAndUpdateManifest),
            typeof(MMFsmStateLoadAssembly),
            typeof(MMFsmStateLaunchGame)
        };
 
        public void ShowInitializeText(float initializeProgress)
        {
            if (LoadingView == null)
            {
                return;
            }

            var slider = LoadingView.transform.Find("ProgressSlider")?.GetComponent<Slider>();
            var label = LoadingView.transform.Find("ProgressSlider/ProgressText")?.GetComponent<TextMeshProUGUI>();
            float progress = Mathf.Clamp01(initializeProgress);
            if (slider != null)
            {
                slider.value = progress;
            }
            if (label != null)
            {
                label.text = $"{Mathf.RoundToInt(progress * 100)}%";
            }
        }

        public void Fail(Exception error)
        {
            _failed = true;
            Debug.LogException(error);
            if (LoadingView == null)
            {
                return;
            }

            var label = LoadingView.transform.Find("ProgressSlider/ProgressText")?.GetComponent<TextMeshProUGUI>();
            if (label != null)
            {
                label.text = "Unable to load";
            }
        }
 
        public void Initialize(CancellationToken token)
        {
            Token = token;
            _fsmManager = new FsmManager();

            var fsmStates = new FsmState<MMLauncherFsm>[fsmStateTypes.Length];

            for (var i = 0; i < fsmStateTypes.Length; i++)
            {
                fsmStates[i] = (FsmState<MMLauncherFsm>) Activator.CreateInstance(fsmStateTypes[i]);
            }

            _fsm = _fsmManager.CreateFsm("Launcher", this, fsmStates);
        }

        public async Task ShutdownAsync()
        {
            try
            {
                if (ExitGame != null)
                {
                    await ExitGame();
                    ExitGame = null;
                }
            }
            finally
            {
                if (LoadingView != null)
                {
                    UnityEngine.Object.Destroy(LoadingView);
                    LoadingView = null;
                }
                if (_fsm != null)
                {
                    _fsmManager.DestroyFsm(_fsm);
                    _fsm = null;
                }
                if (Package != null && YooAssets.IsInitialized)
                {
                    await Package.DestroyPackageAsync();
                    YooAssets.RemovePackage(Package.PackageName);
                    Package = null;
                }
            }
        }
      
        public void Start() 
        {
            if (_fsm == null)
            {
                throw new GameFrameworkException("You must initialize procedure first.");
            }
            
            _fsm.Start<MMFsmStateSetUpViewResolution>();
        }

        public void Update()
        {
            if (_fsm != null && !_failed)
            {
                 if (LoadingView != null && !(_fsm.CurrentState is MMFsmStateLaunchGame))
                 {
                     if (displayProgress < accumulateProgress)
                     {
                         displayProgress = displayProgress + (accumulateProgress - displayProgress) * 0.1f;
                     }
                     
                     ShowInitializeText(displayProgress);
                 }
                 
                _fsmManager.Update(Time.deltaTime, Time.unscaledDeltaTime);
            }
        }
    }
}
