// Author : xuejie.guo
using System;
using MythMerge.LauncherEngine;
using YooAsset;

namespace MythMerge
{
    public class MMFsmStateCheckAndUpdateManifest : MMFsmStateBase
    {
        protected override void OnInit(IFsm<MMLauncherFsm> procedureOwner)
        {
            stepDeltaProgress = 0.25f;
            base.OnInit(procedureOwner);
        }

        protected override async void OnEnter(IFsm<MMLauncherFsm> procedureOwner)
        {
            base.OnEnter(procedureOwner);
            var launcher = procedureOwner.Owner;
            var token = launcher.Token;
            try
            {
                token.ThrowIfCancellationRequested();
                var package = launcher.Package;
                string version;
                if (GlobalSetting.PlayMode == EPlayMode.HostPlayMode && launcher.IsFetchVersionInfoSucceed)
                {
                    version = GlobalSetting.ResourceVersion;
                }
                else
                {
                    var request = package.RequestPackageVersionAsync();
                    await request;
                    token.ThrowIfCancellationRequested();
                    if (request.Status != EOperationStatus.Succeeded)
                    {
                        throw new GameFrameworkException(request.Error);
                    }
                    version = request.PackageVersion;
                }

                var load = package.LoadPackageManifestAsync(new LoadPackageManifestOptions(version, 30));
                await load;
                token.ThrowIfCancellationRequested();
                if (load.Status != EOperationStatus.Succeeded)
                {
                    throw new GameFrameworkException(load.Error);
                }
                GlobalSetting.ResourceVersion = version;
                if (GlobalSetting.PlayMode == EPlayMode.HostPlayMode)
                {
                    UnityEngine.PlayerPrefs.SetString("MM1.ResourceVersion", version);
                }
                ChangeState<MMFsmStateLoadAssembly>(procedureOwner);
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
