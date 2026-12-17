// Author : xuejie.guo
using System;
using System.Reflection;
using HybridCLR;
using MythMerge.LauncherEngine;
using UnityEngine;
using YooAsset;

namespace MythMerge
{
    public class MMFsmStateLoadAssembly : MMFsmStateBase
    {
        [Serializable]
        public class AotAssemblyList
        {
            public string[] assemblies;
        }

        protected override void OnInit(IFsm<MMLauncherFsm> procedureOwner)
        {
            stepDeltaProgress = 0.18f;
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
                foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (assembly.GetName().Name == LauncherSettings.HotAssemblyName)
                    {
                        launcher.HotAssembly = assembly;
                        break;
                    }
                }
#if !UNITY_EDITOR
                if (launcher.HotAssembly == null)
                {
#if ENABLE_IL2CPP
                    LoadAotMetadata();
#endif
                    var handle = launcher.Package.LoadAssetAsync<TextAsset>(LauncherSettings.HotAssemblyName + ".dll");
                    try
                    {
                        await handle;
                        token.ThrowIfCancellationRequested();
                        if (handle.Status != EOperationStatus.Succeeded || !(handle.AssetObject is TextAsset asset))
                        {
                            throw new GameFrameworkException($"Unable to load {LauncherSettings.HotAssemblyName}.dll. {handle.Error}");
                        }
                        launcher.HotAssembly = Assembly.Load(asset.bytes);
                    }
                    finally
                    {
                        handle.Release();
                    }
                }
#endif
                await Cysharp.Threading.Tasks.UniTask.NextFrame(cancellationToken: token);
                if (launcher.HotAssembly == null)
                {
                    throw new GameFrameworkException($"Missing gameplay assembly {LauncherSettings.HotAssemblyName}.");
                }
                ChangeState<MMFsmStateLaunchGame>(procedureOwner);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception error)
            {
                launcher.Fail(error);
            }
        }

        private static void LoadAotMetadata()
        {
            var listAsset = Resources.Load<TextAsset>("AOTMeta/AssemblyList");
            var list = listAsset == null ? null : JsonUtility.FromJson<AotAssemblyList>(listAsset.text);
            if (list?.assemblies == null)
            {
                throw new GameFrameworkException("Missing Resources/AOTMeta/AssemblyList.json for the Player build.");
            }

            foreach (var assembly in list.assemblies)
            {
                var asset = Resources.Load<TextAsset>("AOTMeta/" + assembly);
                if (asset == null)
                {
                    throw new GameFrameworkException($"Missing AOT metadata for {assembly}.");
                }

                var result = RuntimeApi.LoadMetadataForAOTAssembly(asset.bytes, HomologousImageMode.SuperSet);
                if ((LoadImageErrorCode)result != LoadImageErrorCode.OK)
                {
                    throw new GameFrameworkException($"AOT metadata for {assembly} failed to load. {result}");
                }
            }
        }
    }
}
