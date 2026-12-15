#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Подготовка проекта «Aq-Tozaq» к тестовой сборке Android APK:
/// - гарантирует импорт Assets/UI-Button's/GeneratedSprites/AqTozaqSplashLogo.png как Sprite;
/// - настраивает Splash Screen (Light on Dark, Unity Logo Below, цвет #0F2942, логотип AQ-TOZAQ 2.5 сек);
/// - обновляет EditorBuildSettings.scenes, оставляя только сцену AQ-Tozaq.unity.
/// Доступно в меню Tools/Aq-Tozaq/10. Prepare Android Build &amp; Splash Screen.
/// </summary>
[InitializeOnLoad]
public static class AqTozaqAndroidBuildPrep
{
    private const string SplashLogoPath = "Assets/UI-Button's/GeneratedSprites/AqTozaqSplashLogo.png";
    private const string TargetScenePath = "Assets/Downloads/ЗемляАссет/Scene - set #1/Scenes/AQ-Tozaq.unity";
    private const float SplashLogoDuration = 2.5f;
    private static readonly Color SplashBgColor = new Color32(0x0F, 0x29, 0x42, 0xFF); // #0F2942

    static AqTozaqAndroidBuildPrep()
    {
        EditorApplication.delayCall += AutoApplyIfPending;
    }

    private static void AutoApplyIfPending()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            return;
        }

        if (!File.Exists(SplashLogoPath))
        {
            return;
        }

        bool needsSplashSync = PlayerSettings.SplashScreen.logos == null || PlayerSettings.SplashScreen.logos.Length == 0;
        bool needsSceneSync = !HasExactTargetBuildScene();

        if (needsSplashSync || needsSceneSync)
        {
            ApplyAndroidBuildPreparation(showDialog: false);
        }
    }

    [MenuItem("Tools/Aq-Tozaq/10. Prepare Android Build & Splash Screen", priority = 11)]
    public static void PrepareAndroidBuildAndSplashScreenMenu()
    {
        ApplyAndroidBuildPreparation(showDialog: true);
    }

    public static void PrepareAndroidBuildAndSplashScreenBatch()
    {
        ApplyAndroidBuildPreparation(showDialog: false);
    }

    public static void ApplyAndroidBuildPreparation(bool showDialog)
    {
        try
        {
            Sprite splashSprite = EnsureSplashLogoSprite();
            if (splashSprite == null)
            {
                string err = $"Не удалось загрузить Sprite заставки по пути: {SplashLogoPath}";
                Debug.LogError("[AqTozaqAndroidBuildPrep] " + err);
                if (showDialog)
                {
                    EditorUtility.DisplayDialog("Aq-Tozaq Android Prep — Ошибка", err, "OK");
                }
                return;
            }

            ConfigureSplashScreen(splashSprite);
            bool scenesUpdated = ConfigureBuildScenes();

            AssetDatabase.SaveAssets();

            string summary =
                "Проект «Aq-Tozaq» подготовлен к тестовой сборке Android APK!\n\n" +
                "1. Splash Screen (PlayerSettings):\n" +
                $"   • Логотип: {SplashLogoPath} ({SplashLogoDuration:0.0} сек)\n" +
                "   • Splash Style: Light on Dark\n" +
                "   • Draw Mode: Unity Logo Below\n" +
                "   • Цвет фона: #0F2942\n\n" +
                "2. Build Settings (EditorBuildSettings.scenes):\n" +
                $"   • Активная сцена [0]: {TargetScenePath}" +
                (scenesUpdated ? " (обновлено)" : " (актуально)");

            Debug.Log("[AqTozaqAndroidBuildPrep] " + summary.Replace("\n", " | "));
            if (showDialog)
            {
                EditorUtility.DisplayDialog("Aq-Tozaq — Android Build Prep", summary, "Отлично!");
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[AqTozaqAndroidBuildPrep] Ошибка подготовки Android-сборки: {ex}");
            if (showDialog)
            {
                EditorUtility.DisplayDialog("Aq-Tozaq Android Prep — Ошибка", ex.Message, "OK");
            }
        }
    }

    private static Sprite EnsureSplashLogoSprite()
    {
        if (!File.Exists(SplashLogoPath))
        {
            return null;
        }

        TextureImporter importer = AssetImporter.GetAtPath(SplashLogoPath) as TextureImporter;
        if (importer == null)
        {
            AssetDatabase.ImportAsset(SplashLogoPath, ImportAssetOptions.ForceSynchronousImport);
            importer = AssetImporter.GetAtPath(SplashLogoPath) as TextureImporter;
        }

        if (importer != null)
        {
            bool dirty = false;

            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                dirty = true;
            }

            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                dirty = true;
            }

            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                dirty = true;
            }

            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                dirty = true;
            }

            if (importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                dirty = true;
            }

            if (importer.maxTextureSize < 2048)
            {
                importer.maxTextureSize = 2048;
                dirty = true;
            }

            if (importer.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(SplashLogoPath);
    }

    private static void ConfigureSplashScreen(Sprite splashSprite)
    {
        PlayerSettings.SplashScreen.show = true;
        PlayerSettings.SplashScreen.showUnityLogo = true;
        PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
        PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.UnityLogoBelow;
        PlayerSettings.SplashScreen.backgroundColor = SplashBgColor;
        PlayerSettings.SplashScreen.background = null;
        PlayerSettings.SplashScreen.backgroundPortrait = null;
        PlayerSettings.SplashScreen.logos = new[]
        {
            PlayerSettings.SplashScreenLogo.Create(SplashLogoDuration, splashSprite)
        };
    }

    private static bool HasExactTargetBuildScene()
    {
        EditorBuildSettingsScene[] current = EditorBuildSettings.scenes;
        if (current == null || current.Length != 1)
        {
            return false;
        }

        return current[0] != null &&
               current[0].enabled &&
               string.Equals(current[0].path, TargetScenePath, StringComparison.Ordinal);
    }

    private static bool ConfigureBuildScenes()
    {
        if (!File.Exists(TargetScenePath))
        {
            throw new FileNotFoundException($"Рабочая сцена не найдена: {TargetScenePath}");
        }

        if (HasExactTargetBuildScene())
        {
            return false;
        }

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(TargetScenePath, true)
        };
        return true;
    }
}
#endif
