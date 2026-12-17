using System;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MythMerge.Editor
{
    public static class ChristmasPrefabBuilder
    {
        private const string ArtDirectory = "Assets/AssetInApp/Merge/Texture/Christmas";
        private const string TileDirectory = "Assets/AssetInApp/Merge/Texture/Tiles";
        private const string PrefabDirectory = "Assets/AssetInApp/Merge/Prefab";
        private const string LauncherDirectory = "Assets/Resources/Launcher";
        private const string TextSettingsPath = "Assets/Resources/TMP Settings.asset";
        private const string TextSettingsVersion = "2";
        private const float LobbyWidth = 941;
        private const float LobbyHeight = 1672;
        private const float LoadingWidth = 540;
        private const float LoadingHeight = 960;
        private static readonly int UiLayer = LayerMask.NameToLayer("UI");
        private static readonly Color Cream = new Color(1f, .94f, .78f);
        private static readonly Color Ink = new Color(.16f, .09f, .025f);
        private static readonly Color Selection = new Color(.82f, 1f, .83f);

        [MenuItem("Tools/MythMerge/Build Christmas Prefabs")]
        public static void Build()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ConfigureSpriteImports(ArtDirectory);
            ConfigureSpriteImports(LauncherDirectory);
            var font = Require<TMP_FontAsset>(LauncherDirectory + "/Fonts/LiberationSans SDF.asset");
            EnsureTextSettings(font);
            BuildLoading(font);

            BuildLobby();
            ConfigureSpriteImports(TileDirectory);
            var art = LoadTiles();
            var column = BuildColumn();
            var slot = BuildSlot();
            var tile = BuildTile();
            BuildGame(column, slot, tile, art);

            AssetDatabase.SaveAssets();
            Validate();
            Debug.Log("[Christmas] Authored and validated seven prefabs.");
        }

        public static void Validate()
        {
            var splash = Require<GameObject>(LauncherDirectory + "/UILoading.prefab");
            var progress = splash.transform.Find("ProgressSlider");
            var progressText = progress?.Find("ProgressText")?.GetComponent<TextMeshProUGUI>();
            if (!progress || !progress.GetComponent<Slider>() || !progressText || !progressText.font)
            {
                throw new InvalidOperationException("UILoading is missing its Launcher progress binding.");
            }

            var lobby = Require<GameObject>(PrefabDirectory + "/ChristmasLobby.prefab").GetComponent<ChristmasLobbyView>();
            if (!lobby || !lobby.PlayButton || !lobby.SettingsPanel || !lobby.LevelsPanel ||
                lobby.LevelButtons.Length != 35 || Array.Exists(lobby.LevelButtons, b => !b))
            {
                throw new InvalidOperationException("ChristmasLobby prefab has incomplete control bindings.");
            }

            var game = Require<GameObject>(PrefabDirectory + "/ChristmasGame.prefab").GetComponent<ChristmasGameView>();
            if (!game || !game.BoardFrame || !game.Board || game.Board.parent != game.BoardFrame ||
                game.BoardFrame.GetComponent<Image>()?.type != Image.Type.Sliced ||
                !game.Tray || !game.Effects || !game.ResultPanel ||
                !game.ColumnPrefab || !game.ColumnPrefab.TileRoot || !game.ColumnPrefab.Button ||
                !game.SlotPrefab || !game.SlotPrefab.TileRoot || !game.SlotPrefab.Button ||
                !game.SlotPrefab.OpenSprite || !game.SlotPrefab.LockedSprite ||
                !game.TilePrefab || !game.TilePrefab.Rect || !game.TilePrefab.Icon ||
                game.TileSprites.Length != 10 || Array.Exists(game.TileSprites, sprite => !sprite))
            {
                throw new InvalidOperationException("ChristmasGame prefab has incomplete board, prefab, or sprite bindings.");
            }

            ValidatePrefab(splash);
            ValidatePrefab(lobby.gameObject);
            ValidatePrefab(game.gameObject);
            ValidatePrefab(game.ColumnPrefab.gameObject);
            ValidatePrefab(game.SlotPrefab.gameObject);
            ValidatePrefab(game.TilePrefab.gameObject);
            ValidatePrefab(Require<GameObject>(PrefabDirectory + "/ChristmasResult.prefab"));
            ValidatePreview(splash);
            ValidatePreview(lobby.gameObject);
            ValidatePreview(game.gameObject);
        }

        private static void ValidatePrefab(GameObject prefab)
        {
            ValidateGeometry(prefab);
            var path = AssetDatabase.GetAssetPath(prefab);
            var serialized = File.ReadAllText(path);
            if (Regex.IsMatch(serialized, @"(?i)[:{,][ \t]*[+-]?(NaN|Infinity|\.nan|\.inf)\b"))
            {
                throw new InvalidOperationException(path + " contains a non-finite serialized value.");
            }
        }

        private static void ValidateGeometry(GameObject root)
        {
            foreach (var item in root.GetComponentsInChildren<RectTransform>(true))
            {
                if (item.gameObject.layer != UiLayer)
                {
                    throw new InvalidOperationException(root.name + " uses an incorrect layer on " + item.name);
                }

                if (!IsFinite(item.anchorMin) || !IsFinite(item.anchorMax) || !IsFinite(item.anchoredPosition) ||
                    !IsFinite(item.sizeDelta) || !IsFinite(item.pivot) || !IsFinite(item.rect.size))
                {
                    throw new InvalidOperationException(root.name + " has a non-finite RectTransform on " + item.name);
                }

                var fitter = item.GetComponent<AspectRatioFitter>();
                if (fitter && (!IsFinite(fitter.aspectRatio) || fitter.aspectRatio <= 0))
                {
                    throw new InvalidOperationException(root.name + " has an invalid aspect ratio on " + item.name);
                }
            }
        }

        private static void ValidatePreview(GameObject prefab)
        {
            var preview = Rect(null, "Aspect Preview");
            try
            {
                preview.sizeDelta = new Vector2(1080, 1920);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, preview);
                foreach (var size in new[] { new Vector2(1080, 1920), new Vector2(1080, 2340), new Vector2(1440, 1920) })
                {
                    preview.sizeDelta = size;
                    preview.ForceUpdateRectTransforms();
                    ValidateGeometry(instance);

                    var design = (RectTransform)instance.transform.Find("Design");
                    if (design.rect.width <= 0 || design.rect.height <= 0 ||
                        design.rect.width > size.x + .01f || design.rect.height > size.y + .01f)
                    {
                        throw new InvalidOperationException(prefab.name + " does not fit inside a " + size + " view.");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(preview.gameObject);
            }
        }

        private static bool IsFinite(Vector2 value)
        {
            return IsFinite(value.x) && IsFinite(value.y);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static void ConfigureSpriteImports(string directory)
        {
            if (!Directory.Exists(directory))
            {
                return;
            }

            foreach (var filename in Directory.GetFiles(directory, "*.png"))
            {
                string path = filename.Replace('\\', '/');
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                var border = Border(Path.GetFileNameWithoutExtension(path));
                if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single &&
                    importer.alphaIsTransparency && !importer.mipmapEnabled && importer.spritePixelsPerUnit == 100f &&
                    importer.textureCompression == TextureImporterCompression.Uncompressed && importer.spriteBorder == border)
                {
                    continue;
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.spritePixelsPerUnit = 100f;
                importer.maxTextureSize = 2048;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.spriteBorder = border;
                importer.SaveAndReimport();
            }
        }

        private static Vector4 Border(string name)
        {
            switch (name)
            {
                case "game-boardColumn":
                    return new Vector4(28, 49, 28, 47);
                case "game-boardPanel":
                    return new Vector4(264, 150, 219, 192);
                case "pop-dialogFrame":
                    return new Vector4(68, 72, 68, 72);
                case "loading-loadingSliderFill":
                    return new Vector4(15, 0, 15, 0);
                default:
                    return Vector4.zero;
            }
        }

        private static Sprite[] LoadTiles()
        {
            var sprites = new Sprite[10];
            for (int index = 0; index < 9; index++)
            {
                sprites[index] = Require<Sprite>(TileDirectory + "/tile-" + index + ".png");
            }

            sprites[9] = Require<Sprite>(TileDirectory + "/tile-mystery.png");
            return sprites;
        }

        private static void EnsureTextSettings(TMP_FontAsset font)
        {
            var existing = Resources.Load<TMP_Settings>("TMP Settings");
            if (existing)
            {
                var source = new SerializedObject(existing);
                var version = source.FindProperty("assetVersion");
                if (AssetDatabase.GetAssetPath(existing) == TextSettingsPath &&
                    string.IsNullOrEmpty(version.stringValue) &&
                    source.FindProperty("m_defaultFontAsset").objectReferenceValue == font)
                {
                    version.stringValue = TextSettingsVersion;
                    source.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.SaveAssetIfDirty(existing);
                }

                return;
            }

            var settings = ScriptableObject.CreateInstance<TMP_Settings>();
            var serialized = new SerializedObject(settings);
            serialized.FindProperty("assetVersion").stringValue = TextSettingsVersion;
            serialized.FindProperty("m_defaultFontAsset").objectReferenceValue = font;
            serialized.FindProperty("m_defaultFontAssetPath").stringValue = "Launcher/Fonts/";
            serialized.FindProperty("m_defaultFontSize").floatValue = 36f;
            serialized.FindProperty("m_defaultAutoSizeMinRatio").floatValue = .5f;
            serialized.FindProperty("m_defaultAutoSizeMaxRatio").floatValue = 2f;
            serialized.FindProperty("m_defaultTextMeshProTextContainerSize").vector2Value = new Vector2(20, 5);
            serialized.FindProperty("m_defaultTextMeshProUITextContainerSize").vector2Value = new Vector2(200, 50);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(settings, TextSettingsPath);
        }

        private static void BuildLoading(TMP_FontAsset font)
        {
            var root = Rect(null, "UILoading");
            Stretch(root);
            Background(root, Loading("bg"), LoadingWidth / LoadingHeight, true);
            var design = AspectSurface(root, LoadingWidth, LoadingHeight);
            Art(design, "TitleLine1", Loading("title1"), 13, 46, 355, 77, LoadingWidth, LoadingHeight);
            Art(design, "TitleLine2", Loading("title2"), 19, 111, 292, 60, LoadingWidth, LoadingHeight);
            Art(design, "Santa", Loading("santa"), 2, 388, 223, 350, LoadingWidth, LoadingHeight);
            var holder = Place(root, "ProgressSlider", 0, 0, LoadingWidth, LoadingHeight, LoadingWidth, LoadingHeight);
            FitAspect(holder, LoadingWidth / LoadingHeight, AspectRatioFitter.AspectMode.FitInParent);

            Art(holder, "Track", Loading("loadingSliderbg"), 48, 855, 444, 36, LoadingWidth, LoadingHeight);
            var fillArea = Place(holder, "FillArea", 53, 859, 436, 30, LoadingWidth, LoadingHeight);
            var fill = Art(fillArea, "Fill", Loading("loadingSliderFill"), 0, 0, 436, 30, 436, 30, true);
            fill.pixelsPerUnitMultiplier = .5f;
            Art(holder, "SliderFrame", Loading("loadingSliderBoard"), 26, 851, 488, 52, LoadingWidth, LoadingHeight);
            Art(holder, "LoadingCaption", Loading("LoadingText"), 192, 896, 161, 40, LoadingWidth, LoadingHeight);
            var value = Place(holder, "ProgressText", 390, 897, 87, 38, LoadingWidth, LoadingHeight).gameObject
                .AddComponent<TextMeshProUGUI>();
            value.font = font;
            value.text = "0%";
            value.fontSize = 34;
            value.color = Cream;
            value.alignment = TextAlignmentOptions.MidlineRight;
            value.raycastTarget = false;

            var slider = holder.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0;
            slider.maxValue = 1;
            slider.value = 0;
            slider.interactable = false;
            slider.transition = Selectable.Transition.None;
            Save(root, LauncherDirectory + "/UILoading.prefab");
        }

        private static void BuildLobby()
        {
            var root = Rect(null, "ChristmasLobby");
            Stretch(root);
            var view = root.gameObject.AddComponent<ChristmasLobbyView>();
            view.MusicSource = AddAudio(root, true);
            view.EffectSource = AddAudio(root, false);
            Background(root, ArtSprite("game-bg"), 1080f / 1920f, true);
            var design = AspectSurface(root, LobbyWidth, LobbyHeight);
            LobbyArt(design, "SnowyVillage", "board-base", -72, 550, 1086, 503);
            LobbyArt(design, "Carpet", "red-carpet", 176, 649, 638, 332);
            LobbyArt(design, "Door", "double-door", 665, 460, 249, 243);
            LobbyArt(design, "Cottage", "cottage", 20, 678, 295, 304);
            LobbyArt(design, "Sleigh", "reindeer-and-sleigh", 373, 774, 165, 148);
            LobbyArt(design, "RoadMarker", "gold-road-marker", 328, 906, 49, 38);
            LobbyArt(design, "Hoofprint", "hoofprint", 587, 704, 40, 29);
            LobbyArt(design, "Title", "title", 112, 205, 747, 127);
            view.SettingsButton = AddButton(LobbyArt(design, "Settings", "settings-button", 783, 36, 132, 130));

            LobbyArt(design, "CountdownFrame", "countdown-frame", 75, 1048, 790, 177);
            var left = LobbyArt(design, "LeftPine", "pine-and-berries", 0, 1054, 80, 204);
            var right = LobbyArt(design, "RightPine", "pine-and-berries", 861, 1054, 80, 204);
            right.rectTransform.localScale = new Vector3(-left.rectTransform.localScale.x, 1, 1);
            view.CountdownLabel = Label(design, "Countdown", "Christmas countdown", 131, 1061, 679, 145, 57, Cream,
                LobbyWidth, LobbyHeight);

            view.PlayButton = AddButton(LobbyArt(design, "Play", "play-button", 96, 1303, 749, 197));
            view.LevelLabel = Label(design, "Level", "Level 1", 291, 1236, 360, 57, 40, Cream, LobbyWidth, LobbyHeight);
            view.LevelsButton = AddButton(LobbyArt(design, "SelectLevel", "green-bottom-plate", 221, 1517, 500, 106));
            Label(design, "SelectLevelCaption", "Select Level", 239, 1532, 464, 76, 44, Cream, LobbyWidth, LobbyHeight);

            var settings = Panel(root, "SettingsPanel");
            PanelFrame(settings, 135, 503, 810, 914);
            Label(settings, "Title", "Settings", 240, 583, 600, 130, 78, Ink);
            Label(settings, "Music", "Music", 249, 782, 336, 102, 54, Ink);
            Label(settings, "Sound", "Sound", 249, 956, 336, 102, 54, Ink);
            view.MusicToggle = AddToggle(settings, "MusicToggle", 612, 788);
            view.SoundToggle = AddToggle(settings, "SoundToggle", 612, 962);
            view.SettingsCloseButton = TextButton(settings, "Done", "Done", 312, 1192, 456, 116, 52, true);
            view.SettingsPanel = settings.parent.gameObject;
            view.SettingsPanel.SetActive(false);

            var levels = Panel(root, "LevelsPanel");
            PanelFrame(levels, 63, 289, 954, 1470);
            Label(levels, "Title", "Select Level", 188, 360, 704, 124, 72, Ink);
            view.LevelButtons = new Button[35];
            for (int index = 0; index < view.LevelButtons.Length; index++)
            {
                var x = 148 + index % 5 * 160;
                var y = 552 + index / 5 * 133;
                view.LevelButtons[index] = TextButton(levels, "Level" + (index + 1), (index + 1).ToString(), x, y, 144, 105, 45, true);
            }

            view.LevelsCloseButton = TextButton(levels, "Back", "Back", 324, 1525, 432, 113, 50, false);
            view.LevelsPanel = levels.parent.gameObject;
            view.LevelsPanel.SetActive(false);
            Save(root, PrefabDirectory + "/ChristmasLobby.prefab");
        }

        private static ChristmasColumnView BuildColumn()
        {
            var root = Rect(null, "ChristmasColumn");
            root.sizeDelta = new Vector2(141, 1180);
            var skin = Art(root, "Skin", ArtSprite("game-boardColumn"), 0, 0, 141, 1180, 141, 1180, true);
            skin.rectTransform.offsetMin = new Vector2(0f, -24f);
            skin.rectTransform.offsetMax = new Vector2(0f, 25f);
            var view = root.gameObject.AddComponent<ChristmasColumnView>();
            view.Button = AddButton(skin);
            view.Button.transition = Selectable.Transition.None;
            view.TileRoot = Rect(root, "Tiles");
            Stretch(view.TileRoot);
            return Save(root, PrefabDirectory + "/ChristmasColumn.prefab").GetComponent<ChristmasColumnView>();
        }

        private static ChristmasSlotView BuildSlot()
        {
            var root = Rect(null, "ChristmasSlot");
            root.sizeDelta = new Vector2(119, 121);
            var view = root.gameObject.AddComponent<ChristmasSlotView>();
            view.OpenSprite = ArtSprite("game-slotOpen");
            view.LockedSprite = ArtSprite("game-slotLocked");
            view.Skin = root.gameObject.AddComponent<Image>();
            view.Skin.sprite = view.OpenSprite;
            view.Button = AddButton(view.Skin);
            view.TileRoot = Rect(root, "Tile");
            Stretch(view.TileRoot);
            return Save(root, PrefabDirectory + "/ChristmasSlot.prefab").GetComponent<ChristmasSlotView>();
        }

        private static ChristmasTileView BuildTile()
        {
            var root = Rect(null, "ChristmasTile");
            root.sizeDelta = new Vector2(100, 100);
            var view = root.gameObject.AddComponent<ChristmasTileView>();
            view.Rect = root;
            view.Icon = Art(root, "Icon", null, 0, 0, 100, 100, 100, 100);
            view.Icon.preserveAspect = true;
            return Save(root, PrefabDirectory + "/ChristmasTile.prefab").GetComponent<ChristmasTileView>();
        }

        private static void BuildGame(ChristmasColumnView column, ChristmasSlotView slot, ChristmasTileView tile, Sprite[] art)
        {
            var root = Rect(null, "ChristmasGame");
            Stretch(root);
            var view = root.gameObject.AddComponent<ChristmasGameView>();
            view.MusicSource = AddAudio(root, true);
            view.EffectSource = AddAudio(root, false);
            view.ColumnPrefab = column;
            view.SlotPrefab = slot;
            view.TilePrefab = tile;
            view.TileSprites = art;
            view.BlankButton = AddButton(Background(root, ArtSprite("game-bg"), 1080f / 1920f, true));
            view.BlankButton.transition = Selectable.Transition.None;
            var design = AspectSurface(root, 1080, 1920);
            view.BoardFrame = Art(design, "BoardPanel", ArtSprite("game-boardPanel"), 5, 158, 1070, 1441, sliced: true).rectTransform;
            view.Board = Rect(view.BoardFrame, "Board");
            Stretch(view.Board);
            view.Board.offsetMin = new Vector2(46f, 112f);
            view.Board.offsetMax = new Vector2(-48f, -149f);
            Art(design, "HUDPanel", ArtSprite("game-hudPanel"), 31, 10, 1018, 174);
            view.HomeButton = AddButton(Art(design, "Home", ArtSprite("game-homeButton"), 58, 20, 106, 100));
            view.LevelLabel = Label(design, "Level", "Level 1", 191, 29, 362, 66, 54, Cream);
            view.TimerLabel = Label(design, "Timer", "03:00", 492, 25, 276, 72, 55, Cream);
            view.MovesLabel = Label(design, "Moves", "Moves 0", 486, 100, 292, 46, 32, Cream);
            view.RestartButton = TextButton(design, "Restart", "Restart", 793, 35, 202, 106, 39, false);
            view.GoalLabel = Label(design, "Goal", "Sort matching decorations", 150, 194, 635, 65, 40, Cream);
            view.HintButton = TextButton(design, "Hint", "Hint", 811, 187, 191, 83, 40, true);

            Art(design, "TrayPanel", ArtSprite("game-trayPanel"), 24, 1627, 1032, 223);
            view.Tray = Place(design, "Tray", 79, 1693, 747, 121);
            view.AdButton = AddButton(Art(design, "Video", ArtSprite("game-adButton"), 889, 1692, 132, 132));
            view.ToastLabel = Label(design, "Toast", string.Empty, 67, 1534, 946, 86, 38, Cream);
            view.Effects = Rect(design, "Effects");
            Stretch(view.Effects);
            AttachResult(root, view);
            Save(root, PrefabDirectory + "/ChristmasGame.prefab");
        }

        private static void AttachResult(RectTransform root, ChristmasGameView view)
        {
            var frame = Panel(null, "ChristmasResult");
            PanelFrame(frame, 101, 444, 878, 1050);
            Art(frame, "Sleigh", ArtSprite("pop-winSleigh"), 336, 506, 408, 285);
            Label(frame, "Title", "Level Complete", 185, 798, 710, 120, 67, Ink);
            Label(frame, "Message", "All decorations sorted", 201, 925, 678, 139, 45, Ink);
            TextButton(frame, "Next", "Next Level", 271, 1082, 538, 122, 52, true);
            TextButton(frame, "Retry", "Retry", 172, 1255, 347, 105, 46, false);
            TextButton(frame, "Home", "Home", 561, 1255, 347, 105, 46, false);
            var resultRoot = (RectTransform)frame.parent;
            resultRoot.gameObject.SetActive(false);
            var result = Save(resultRoot, PrefabDirectory + "/ChristmasResult.prefab");

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(result, root);
            var surface = instance.transform.Find("Design");
            view.ResultPanel = instance;
            view.ResultTitle = surface.Find("Title").GetComponent<Text>();
            view.ResultMessage = surface.Find("Message").GetComponent<Text>();
            view.ResultNextButton = surface.Find("Next").GetComponent<Button>();
            view.ResultRetryButton = surface.Find("Retry").GetComponent<Button>();
            view.ResultHomeButton = surface.Find("Home").GetComponent<Button>();
        }

        private static RectTransform Panel(RectTransform parent, string name)
        {
            var panel = Rect(parent, name);
            Stretch(panel);
            var scrim = panel.gameObject.AddComponent<Image>();
            scrim.color = new Color(.015f, .04f, .025f, .77f);
            return AspectSurface(panel, 1080, 1920);
        }

        private static void PanelFrame(RectTransform parent, float x, float y, float width, float height)
        {
            Art(parent, "Frame", ArtSprite("pop-dialogFrame"), x, y, width, height, sliced: true);
        }

        private static Toggle AddToggle(RectTransform parent, string name, float x, float y)
        {
            var background = Art(parent, name, ArtSprite("pop-buttonPrimary"), x, y, 213, 88);
            var on = Label(background.rectTransform, "On", "On", 0, 0, 213, 88, 44, Cream, 213, 88);
            background.raycastTarget = true;
            var toggle = background.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = background;
            toggle.graphic = on;
            toggle.transition = Selectable.Transition.None;
            toggle.toggleTransition = Toggle.ToggleTransition.None;
            toggle.isOn = true;
            return toggle;
        }

        private static AudioSource AddAudio(RectTransform root, bool loop)
        {
            var source = root.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            return source;
        }

        private static Button TextButton(RectTransform parent, string name, string caption, float x, float y,
            float width, float height, int size, bool primary)
        {
            var sprite = ArtSprite(primary ? "pop-buttonPrimary" : "pop-buttonSecondary");
            var image = Art(parent, name, sprite, x, y, width, height);
            Label(image.rectTransform, "Caption", caption, 10, 7, width - 20, height - 19, size, Cream, width, height);
            return AddButton(image);
        }

        private static Button AddButton(Image image)
        {
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = Selection;
            colors.pressedColor = new Color(.77f, .82f, .68f);
            colors.selectedColor = Color.white;
            colors.fadeDuration = .1f;
            button.colors = colors;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            return button;
        }

        private static Image Background(RectTransform parent, Sprite sprite, float aspect, bool blocksRaycasts)
        {
            var image = Art(parent, "Background", sprite, 0, 0, 1080, 1920);
            image.raycastTarget = blocksRaycasts;
            FitAspect(image.rectTransform, aspect, AspectRatioFitter.AspectMode.EnvelopeParent);
            return image;
        }

        private static RectTransform AspectSurface(RectTransform parent, float width, float height)
        {
            var design = Rect(parent, "Design");
            FitAspect(design, width / height, AspectRatioFitter.AspectMode.FitInParent);
            return design;
        }

        private static void FitAspect(RectTransform rect, float aspect, AspectRatioFitter.AspectMode mode)
        {
            Stretch(rect);
            var fitter = rect.gameObject.AddComponent<AspectRatioFitter>();
            // In Editor mode None recalculates the ratio from the rect, which may still be 0 by 0.
            var properties = new SerializedObject(fitter);
            properties.FindProperty("m_AspectMode").enumValueIndex = (int)mode;
            properties.FindProperty("m_AspectRatio").floatValue = aspect;
            properties.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Image LobbyArt(RectTransform parent, string name, string filename, float x, float y, float width, float height)
        {
            return Art(parent, name, ArtSprite("lobby-" + filename), x, y, width, height, LobbyWidth, LobbyHeight);
        }

        private static Image Art(RectTransform parent, string name, Sprite sprite, float x, float y, float width,
            float height, float spaceWidth = 1080, float spaceHeight = 1920, bool sliced = false)
        {
            var image = Place(parent, name, x, y, width, height, spaceWidth, spaceHeight).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.raycastTarget = false;
            return image;
        }

        private static Text Label(RectTransform parent, string name, string text, float x, float y, float width,
            float height, int size, Color color, float spaceWidth = 1080, float spaceHeight = 1920)
        {
            var label = Place(parent, name, x, y, width, height, spaceWidth, spaceHeight).gameObject.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontStyle = FontStyle.Bold;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.text = text;
            label.color = color;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Max(12, size / 2);
            label.resizeTextMaxSize = size;
            label.raycastTarget = false;
            if (color == Cream)
            {
                var outline = label.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(.08f, .045f, .015f, .7f);
                outline.effectDistance = new Vector2(2, -2);
            }

            return label;
        }

        private static RectTransform Place(RectTransform parent, string name, float x, float y, float width,
            float height, float spaceWidth = 1080, float spaceHeight = 1920)
        {
            var rect = Rect(parent, name);
            rect.anchorMin = new Vector2(x / spaceWidth, 1f - (y + height) / spaceHeight);
            rect.anchorMax = new Vector2((x + width) / spaceWidth, 1f - y / spaceHeight);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static RectTransform Rect(RectTransform parent, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.gameObject.layer = UiLayer;
            if (parent)
            {
                rect.SetParent(parent, false);
            }

            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Sprite ArtSprite(string name)
        {
            return Require<Sprite>(ArtDirectory + "/" + name + ".png");
        }

        private static Sprite Loading(string name)
        {
            return Require<Sprite>(LauncherDirectory + "/loading-" + name + ".png");
        }

        private static T Require<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset)
            {
                throw new InvalidOperationException("Missing " + typeof(T).Name + ": " + path);
            }

            return asset;
        }

        private static GameObject Save(RectTransform root, string path)
        {
            try
            {
                var prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, path);
                if (!prefab)
                {
                    throw new InvalidOperationException("Unable to save prefab: " + path);
                }

                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root.gameObject);
            }
        }
    }
}
