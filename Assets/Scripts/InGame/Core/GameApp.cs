// Author : xuejie.guo
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MGame;
using MythMerge.Core;
using MythMerge.Save;
using UnityEngine.Scripting;
using YooAsset;

namespace MythMerge
{
    [Preserve]
    public partial class GameApp : Singleton<GameApp>
    {
        private readonly Dictionary<Type, IModule> _modules = new Dictionary<Type, IModule>();
        private readonly Dictionary<Type, LogicSys> _systems = new Dictionary<Type, LogicSys>();
        private bool _running;

        [Preserve]
        public static async Task Entrance(object[] objects)
        {
            var settings = (LauncherSettings)objects[0];
            var package = (ResourcePackage)objects[1];
            var token = (CancellationToken)objects[2];
            token.ThrowIfCancellationRequested();
            if (Instance._running)
            {
                return;
            }

            Instance._running = true;
            try
            {
                Instance.InitializeStorage(settings);
                AssetModule.Instance.SetDefaultPackage(package);
                Instance.RegisterModuleAndSystem();
                Instance.StartGameLogic();
                Get<GameFsm>().StartState<FsmStateLoading>();
                await Instance.StartChristmasAsync(token);
                token.ThrowIfCancellationRequested();
            }
            catch
            {
                await Exit();
                throw;
            }
        }

        [Preserve]
        public static async Task Exit()
        {
            var app = Instance;
            if (!app._running)
            {
                return;
            }

            app._running = false;
            await app.StopChristmasAsync();
            foreach (var system in app._systems.Values)
            {
                system.OnShutDown();
            }
            foreach (var module in app._modules.Values)
            {
                if (!ReferenceEquals(module, AssetModule.Instance))
                {
                    module.OnShutDown();
                }
            }
            EventBus.Reset();
            app._systems.Clear();
            app._modules.Clear();
            await AssetModule.Instance.ShutdownAsync();
            StorageManager.Instance.Release();
        }

        private void InitializeStorage(LauncherSettings settings)
        {
            var manager = StorageManager.Instance;
            var common = manager.Inited ? manager.GetStorage<StorageCommon>() : new StorageCommon();
            var storages = new List<StorageBase> { common };
            foreach (var type in typeof(GameApp).Assembly.GetTypes())
            {
                if (!type.IsAbstract && !type.ContainsGenericParameters && type.IsSubclassOf(typeof(StorageBase)))
                {
                    storages.Add((StorageBase)Activator.CreateInstance(type));
                }
            }
            manager.LocalInterval = settings.LocalSaveInterval;
            manager.Init(storages);
        }

        private void RegisterModuleAndSystem()
        {
            foreach (var type in typeof(GameApp).Assembly.GetTypes())
            {
                if (type.IsAbstract || type.ContainsGenericParameters)
                {
                    continue;
                }

                if (typeof(IModule).IsAssignableFrom(type))
                {
                    var property = type.BaseType?.GetProperty("Instance");
                    if (property == null)
                    {
                        continue;
                    }
                    var module = (IModule)property.GetValue(null);
                    _modules.Add(type, module);
                    module.InitializeModule();
                }
                else if (type.IsSubclassOf(typeof(LogicSys)))
                {
                    var system = (LogicSys)Activator.CreateInstance(type);
                    _systems.Add(type, system);
                    system.InitializeOnCreate();
                }
            }
        }

        private void StartGameLogic()
        {
            foreach (var system in _systems.Values)
            {
                system.OnStart();
            }
            foreach (var system in _systems.Values)
            {
                system.OnLogicStart();
            }
            foreach (var module in _modules.Values)
            {
                module.OnStartGameLogic();
            }
        }

        public static T Get<T>() where T : LogicSys
        {
            return Instance._systems.TryGetValue(typeof(T), out var system) ? (T)system : null;
        }
    }
}
