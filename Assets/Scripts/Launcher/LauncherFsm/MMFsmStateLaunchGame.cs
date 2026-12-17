// Author : xuejie.guo
using System;
using System.Reflection;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using MythMerge.LauncherEngine;
using UnityEngine;

namespace MythMerge
{
    public class MMFsmStateLaunchGame : MMFsmStateBase
    {
        protected override void OnInit(IFsm<MMLauncherFsm> procedureOwner)
        {
            stepDeltaProgress = 0.16f;
            base.OnInit(procedureOwner);
        }

        protected override async void OnEnter(IFsm<MMLauncherFsm> procedureOwner)
        {
            base.OnEnter(procedureOwner);
            var launcher = procedureOwner.Owner;
            var token = launcher.Token;
            try
            {
                var type = launcher.HotAssembly.GetType("MythMerge.GameApp", true);
                var entrance = type.GetMethod("Entrance", BindingFlags.Public | BindingFlags.Static);
                var exit = type.GetMethod("Exit", BindingFlags.Public | BindingFlags.Static);
                if (entrance == null || exit == null)
                {
                    throw new GameFrameworkException("The game assembly must provide GameApp.Entrance and GameApp.Exit.");
                }

                launcher.ExitGame = (Func<Task>)Delegate.CreateDelegate(typeof(Func<Task>), exit);
                var startGame = (Func<object[], Task>)Delegate.CreateDelegate(typeof(Func<object[], Task>), entrance);
                launcher.ShowInitializeText(0.92f);
                await startGame(new object[] { LauncherSettings.Instance, launcher.Package, token });
                token.ThrowIfCancellationRequested();
                launcher.ShowInitializeText(1f);
                await UniTask.Delay(350, ignoreTimeScale: true, cancellationToken: token);
                if (launcher.LoadingView != null)
                {
                    UnityEngine.Object.Destroy(launcher.LoadingView);
                    launcher.LoadingView = null;
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception error)
            {
                launcher.Fail(error);
            }
        }
    }
}
