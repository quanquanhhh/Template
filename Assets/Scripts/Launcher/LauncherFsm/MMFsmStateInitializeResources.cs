// Author : xuejie.guo
using System;
using System.Collections.Generic;
using MythMerge.LauncherEngine;
using YooAsset;

namespace MythMerge
{
    public sealed class MMRemoteServices : IRemoteService
    {
        private readonly string _primary;
        private readonly string _fallback;

        public MMRemoteServices(string primary, string fallback)
        {
            _primary = primary?.TrimEnd('/');
            _fallback = fallback?.TrimEnd('/');
        }

        public IReadOnlyList<string> GetRemoteUrls(string fileName)
        {
            if (string.IsNullOrWhiteSpace(_fallback) || _primary == _fallback)
            {
                return new[] { $"{_primary}/{fileName}" };
            }
            return new[] { $"{_primary}/{fileName}", $"{_fallback}/{fileName}" };
        }
    }

    public class MMFsmStateInitializeResources : MMFsmStateBase
    {
        protected override void OnInit(IFsm<MMLauncherFsm> procedureOwner)
        {
            stepDeltaProgress = 0.36f;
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
                if (!YooAssets.IsInitialized)
                {
                    YooAssets.Initialize();
                }
                var settings = LauncherSettings.Instance;
                var package = YooAssets.CreatePackage(settings.PackageName);
                launcher.Package = package;
                InitializePackageOptions options;
#if UNITY_EDITOR
                var result = EditorSimulateBuildInvoker.Build(settings.PackageName, (int)EBundleType.VirtualAssetBundle);
                options = new EditorSimulateModeOptions
                {
                    EditorFileSystemParameters =
                        FileSystemParameters.CreateDefaultEditorFileSystemParameters(result.PackageRootDirectory)
                };
#else
                if (GlobalSetting.PlayMode == EPlayMode.HostPlayMode)
                {
                    if (string.IsNullOrWhiteSpace(settings.ResServerURL))
                    {
                        throw new GameFrameworkException("Host mode requires a resource server URL.");
                    }
                    options = HotResourceServices.CreateHostOptions(
                        new MMRemoteServices(settings.ResServerURL, settings.ResServerFallbackURL), settings._AesKey);
                }
                else
                {
                    options = HotResourceServices.CreateOfflineOptions(settings._AesKey);
                }
#endif
                var initialize = package.InitializePackageAsync(options);
                await initialize;
                token.ThrowIfCancellationRequested();
                if (initialize.Status != EOperationStatus.Succeeded)
                {
                    throw new GameFrameworkException(initialize.Error);
                }
                ChangeState<MMFsmStateCheckAndUpdateManifest>(procedureOwner);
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
