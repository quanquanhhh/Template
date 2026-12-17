using System;
using System.Linq;
using UnityEditor;
using YooAsset.Editor;

namespace MythMerge.Editor
{
    public static class AppBuilder
    {
        [MenuItem("Tools/MythMerge/Configure Christmas Collectors")]
        public static void ConfigureChristmasCollectors()
        {
            var setting = BundleCollectorSettingData.Setting;
            var package = setting.Packages.Single(item => item.PackageName == LauncherSettings.Instance.PackageName);
            var config = package.Groups.Single(group => group.GroupName == "Config").Collectors.Single();
            const string configPath = "Assets/AssetInApp/Config";
            var folderGuid = AssetDatabase.AssetPathToGUID(configPath);
            if (string.IsNullOrEmpty(folderGuid))
            {
                throw new InvalidOperationException($"Missing {configPath}.");
            }

            config.CollectPath = configPath;
            config.CollectorGUID = folderGuid;
            EditorUtility.SetDirty(setting);
            AssetDatabase.SaveAssets();
        }
    }
}
