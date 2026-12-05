using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
#if UNITY_2D_SPRITE_AVAILABLE
using UnityEditor.U2D.Sprites;
#endif
using UnityEngine;

namespace LonesomeCipher.Kickstart2D.Editor
{
    /// <summary>
    /// Self-contained 2D Asset Studio &amp; Multi-Sheet Character Pipeline for Kickstart2D:
    /// - Imports external .png / .jpg / .jpeg sheets cleanly into Assets/Kickstart2D_Assets/Sprites/
    /// - Auto-keys solid white/black/solid corner backgrounds into crisp alpha-transparent PNGs with 1px de-fringing
    /// - Slices dynamically by Columns × Rows (default 5 × 5 = 25 frames, top-left Frame 0 to bottom-right Frame 24)
    /// - Auto-scales PPU to Hero Height (1.6u) and enforces FilterMode.Point + Uncompressed quality
    /// - Synthesizes multi-sheet AnimationClips and reactive AnimatorControllers into Assets/Kickstart2D_Assets/Animations/&lt;CharacterName&gt;/
    /// </summary>
    public static class KickstartAssetStudio
    {
        public const string AssetsRootFolder = "Assets/Kickstart2D_Assets";
        public const string SpritesRootFolder = "Assets/Kickstart2D_Assets/Sprites";
        public const string AnimationsRootFolder = "Assets/Kickstart2D_Assets/Animations";
        public const string PrefabsRootFolder = "Assets/Kickstart2D_Assets/Prefabs";

        public const float DefaultHeroWorldHeight = 1.6f;
        public const float DefaultBgKeyTolerance = 0.12f;

        public struct ImportOptions
        {
            public bool IsSingleSprite;
            public int Columns;
            public int Rows;
            public bool AutoRemoveSolidBg;
            public float BgTolerance;
            public bool AutoScaleHeroHeight;
            public int ManualPpu;
        }

        public struct ImportResult
        {
            public bool Success;
            public string Message;
            public string AssetPath;
            public Texture2D Texture;
            public Sprite MainSprite;
            public Sprite[] Frames;
            public int AppliedPpu;
            public bool RemovedBackground;
        }

        public struct AnimationStateSpec
        {
            public string StateName;
            public bool Enabled;
            public Texture2D SheetOverride;
            public int StartFrame;
            public int EndFrame;
            public int Fps;
            public float Speed;
            public bool Loop;
        }

        public struct InspectedStateInfo
        {
            public string StateName;
            public bool Exists;
            public Texture2D SourceSheet;
            public int StartFrame;
            public int EndFrame;
            public int Fps;
            public float Speed;
            public Sprite FirstSprite;
        }

        public struct AnimationBuildResult
        {
            public bool Success;
            public string Message;
            public string FolderPath;
            public AnimatorController Controller;
            public Sprite FirstIdleSprite;
            public int ClipCount;
        }

        [Serializable]
        public class ActionSheetSet
        {
            public UnityEngine.Object IdleAsset;
            public UnityEngine.Object RunAsset;
            public UnityEngine.Object JumpAsset;
            public UnityEngine.Object AttackAsset;

            public bool HasAnyAsset =>
                IdleAsset != null || RunAsset != null || JumpAsset != null || AttackAsset != null;
        }

        public static ImportOptions CreateDefaultCharacterSheetOptions(int ppu = 32)
        {
            return new ImportOptions
            {
                IsSingleSprite = false,
                Columns = 5,
                Rows = 5,
                AutoRemoveSolidBg = true,
                BgTolerance = DefaultBgKeyTolerance,
                AutoScaleHeroHeight = true,
                ManualPpu = ppu
            };
        }

        public static void EnsureSpritesFolder()
        {
            if (!Directory.Exists(AssetsRootFolder)) Directory.CreateDirectory(AssetsRootFolder);
            if (!Directory.Exists(SpritesRootFolder)) Directory.CreateDirectory(SpritesRootFolder);
        }

        public static string EnsureAnimationFolderForCharacter(string characterName)
        {
            EnsureSpritesFolder();
            if (!Directory.Exists(AnimationsRootFolder)) Directory.CreateDirectory(AnimationsRootFolder);
            string safeName = SanitizeAssetName(characterName);
            string targetFolder = $"{AnimationsRootFolder}/{safeName}";
            if (!Directory.Exists(targetFolder)) Directory.CreateDirectory(targetFolder);
            return targetFolder;
        }

        public static string SanitizeAssetName(string rawName)
        {
            string name = string.IsNullOrWhiteSpace(rawName) ? "CustomCharacter" : rawName.Trim();
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }
            return name.Replace(' ', '_');
        }

        public static string InferCharacterNameFromAssetName(string assetBaseName)
        {
            if (string.IsNullOrWhiteSpace(assetBaseName)) return "CustomCharacter";
            string cleaned = assetBaseName.Trim();
            cleaned = Regex.Replace(cleaned, @"[-_\s]*(v\d+)$", "", RegexOptions.IgnoreCase);
            cleaned = Regex.Replace(cleaned, @"[-_\s]*(idle|run|attack|jump|walk|sheet)$", "", RegexOptions.IgnoreCase);
            cleaned = cleaned.Trim('_', '-', ' ');
            return string.IsNullOrEmpty(cleaned) ? SanitizeAssetName(assetBaseName) : SanitizeAssetName(cleaned);
        }

        public static ImportResult ImportExternalFile(string sourceFilePath, ImportOptions options)
        {
            if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
            {
                return new ImportResult { Success = false, Message = "Selected file does not exist on disk." };
            }

            string ext = Path.GetExtension(sourceFilePath).ToLowerInvariant();
            if (ext != ".png" && ext != ".jpg" && ext != ".jpeg")
            {
                return new ImportResult { Success = false, Message = "Only .png, .jpg, or .jpeg image files are supported." };
            }

            try
            {
                EnsureSpritesFolder();
                string fileName = Path.GetFileName(sourceFilePath);
                string cleanBase = SanitizeAssetName(Path.GetFileNameWithoutExtension(fileName));

                bool forcePngForAlpha = options.AutoRemoveSolidBg || ext == ".jpg" || ext == ".jpeg";
                string targetExt = forcePngForAlpha ? ".png" : ext;
                string destAssetPath = $"{SpritesRootFolder}/{cleanBase}{targetExt}";

                bool didRemoveBg = false;
                if (options.AutoRemoveSolidBg)
                {
                    didRemoveBg = CopyAndKeyBackgroundToPng(
                        sourceFilePath,
                        destAssetPath,
                        options.IsSingleSprite ? 1 : Mathf.Max(1, options.Columns),
                        options.IsSingleSprite ? 1 : Mathf.Max(1, options.Rows),
                        options.BgTolerance > 0.001f ? options.BgTolerance : DefaultBgKeyTolerance
                    );
                }
                else
                {
                    string fullSrc = Path.GetFullPath(sourceFilePath);
                    string fullDest = Path.GetFullPath(destAssetPath);
                    if (!string.Equals(fullSrc, fullDest, StringComparison.OrdinalIgnoreCase))
                    {
                        if (targetExt == ".png" && ext != ".png")
                        {
                            ConvertImageToPng(sourceFilePath, destAssetPath);
                        }
                        else
                        {
                            File.Copy(fullSrc, fullDest, true);
                        }
                    }
                }

                AssetDatabase.ImportAsset(destAssetPath, ImportAssetOptions.ForceUpdate);
                var result = ConfigureAndSliceAsset(destAssetPath, options);
                result.RemovedBackground = didRemoveBg;
                if (result.Success && didRemoveBg)
                {
                    result.Message += " (BG removed)";
                }
                return result;
            }
            catch (Exception ex)
            {
                return new ImportResult { Success = false, Message = $"Import failed: {ex.Message}" };
            }
        }

        public static ImportResult ConfigureAndSliceExistingObject(UnityEngine.Object assetObj, ImportOptions options)
        {
            if (assetObj == null)
            {
                return new ImportResult { Success = false, Message = "Assign or import a Sprite or Texture2D first." };
            }

            string path = AssetDatabase.GetAssetPath(assetObj);
            if (string.IsNullOrEmpty(path))
            {
                return new ImportResult { Success = false, Message = "Selected object is not a persisted Project asset." };
            }

            if (path.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
            {
                return new ImportResult { Success = false, Message = "Cannot modify read-only Package textures. Import artwork into Assets/Kickstart2D_Assets/Sprites/." };
            }

            bool didRemoveBg = false;
            string workingPath = path;
            if (options.AutoRemoveSolidBg)
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext == ".jpg" || ext == ".jpeg")
                {
                    EnsureSpritesFolder();
                    string cleanBase = SanitizeAssetName(Path.GetFileNameWithoutExtension(path));
                    workingPath = $"{SpritesRootFolder}/{cleanBase}.png";
                }

                didRemoveBg = CopyAndKeyBackgroundToPng(
                    path,
                    workingPath,
                    options.IsSingleSprite ? 1 : Mathf.Max(1, options.Columns),
                    options.IsSingleSprite ? 1 : Mathf.Max(1, options.Rows),
                    options.BgTolerance > 0.001f ? options.BgTolerance : DefaultBgKeyTolerance
                );
                if (didRemoveBg || workingPath != path)
                {
                    AssetDatabase.ImportAsset(workingPath, ImportAssetOptions.ForceUpdate);
                }
            }

            var result = ConfigureAndSliceAsset(workingPath, options);
            result.RemovedBackground = didRemoveBg;
            if (result.Success && didRemoveBg)
            {
                result.Message += " (BG removed)";
            }
            return result;
        }

        private static void ConvertImageToPng(string sourcePath, string destPngPath)
        {
            Texture2D temp = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                byte[] raw = File.ReadAllBytes(sourcePath);
                if (ImageConversion.LoadImage(temp, raw))
                {
                    File.WriteAllBytes(destPngPath, ImageConversion.EncodeToPNG(temp));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
            }
        }

        /// <summary>
        /// Samples top-left corner (0, height - 1) and flood-fills connected solid background
        /// pixels (white, black, green, or gray) within color tolerance + 1px anti-aliased de-fringing.
        /// </summary>
        private static bool CopyAndKeyBackgroundToPng(string sourcePath, string destPngPath, int cols, int rows, float tolerance)
        {
            byte[] rawBytes = File.ReadAllBytes(sourcePath);
            Texture2D tempTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(tempTex, rawBytes))
                {
                    return false;
                }

                int w = tempTex.width;
                int h = tempTex.height;
                if (w < 2 || h < 2) return false;

                Color32[] pixels = tempTex.GetPixels32();
                Color32 topLeft = pixels[(h - 1) * w]; // (0, height - 1)

                // Already transparent corner? Leave clean PNG untouched unless saving to a new path.
                if (topLeft.a <= 12)
                {
                    if (!string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(destPngPath), StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(Path.GetFullPath(sourcePath), Path.GetFullPath(destPngPath), true);
                    }
                    return false;
                }

                float bgR = topLeft.r / 255f;
                float bgG = topLeft.g / 255f;
                float bgB = topLeft.b / 255f;

                bool[] isBg = new bool[pixels.Length];
                var queue = new Queue<int>(Mathf.Min(pixels.Length, (w + h) * 4));

                void TryEnqueue(int px, int py)
                {
                    if (px < 0 || px >= w || py < 0 || py >= h) return;
                    int idx = py * w + px;
                    if (isBg[idx]) return;
                    if (ColorDistanceNormalized(pixels[idx], bgR, bgG, bgB) <= tolerance)
                    {
                        isBg[idx] = true;
                        queue.Enqueue(idx);
                    }
                }

                // Seed outer image border edges
                for (int x = 0; x < w; x++)
                {
                    TryEnqueue(x, 0);
                    TryEnqueue(x, h - 1);
                }
                for (int y = 0; y < h; y++)
                {
                    TryEnqueue(0, y);
                    TryEnqueue(w - 1, y);
                }

                // Also seed each grid cell's corners cleanly (handles enclosed background pockets per tile)
                int safeCols = Mathf.Max(1, cols);
                int safeRows = Mathf.Max(1, rows);
                for (int r = 0; r < safeRows; r++)
                {
                    int yTop = h - 1 - Mathf.RoundToInt(r * (h / (float)safeRows));
                    int yBot = Mathf.Max(0, h - Mathf.RoundToInt((r + 1) * (h / (float)safeRows)));
                    for (int c = 0; c < safeCols; c++)
                    {
                        int x0 = Mathf.RoundToInt(c * (w / (float)safeCols));
                        int x1 = Mathf.Max(0, Mathf.RoundToInt((c + 1) * (w / (float)safeCols)) - 1);
                        TryEnqueue(x0, yTop);
                        TryEnqueue(x1, yTop);
                        TryEnqueue(x0, yBot);
                        TryEnqueue(x1, yBot);
                    }
                }

                while (queue.Count > 0)
                {
                    int curr = queue.Dequeue();
                    int cx = curr % w;
                    int cy = curr / w;
                    TryEnqueue(cx - 1, cy);
                    TryEnqueue(cx + 1, cy);
                    TryEnqueue(cx, cy - 1);
                    TryEnqueue(cx, cy + 1);
                }

                // Clear connected background pixels
                int removedCount = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (isBg[i])
                    {
                        pixels[i] = new Color32(0, 0, 0, 0);
                        removedCount++;
                    }
                }

                // 1px smooth anti-aliased edge feathering + color de-fringing so dark cloaks keep clean silhouettes
                float featherMax = tolerance * 1.9f;
                for (int y = 0; y < h; y++)
                {
                    int rowIdx = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        int i = rowIdx + x;
                        if (isBg[i] || pixels[i].a == 0) continue;

                        bool touchesBg =
                            (x > 0 && isBg[i - 1]) ||
                            (x < w - 1 && isBg[i + 1]) ||
                            (y > 0 && isBg[i - w]) ||
                            (y < h - 1 && isBg[i + w]);
                        if (!touchesBg) continue;

                        float dist = ColorDistanceNormalized(pixels[i], bgR, bgG, bgB);
                        if (dist < featherMax)
                        {
                            float alphaScale = Mathf.Clamp01((dist - tolerance) / Mathf.Max(0.01f, featherMax - tolerance));
                            float prevA = pixels[i].a / 255f;
                            float newA = Mathf.Clamp01(prevA * alphaScale);

                            float r = pixels[i].r / 255f;
                            float g = pixels[i].g / 255f;
                            float b = pixels[i].b / 255f;
                            if (alphaScale > 0.08f && alphaScale < 0.99f)
                            {
                                float inv = 1f / Mathf.Max(0.25f, alphaScale);
                                r = Mathf.Clamp01((r - bgR * (1f - alphaScale)) * inv);
                                g = Mathf.Clamp01((g - bgG * (1f - alphaScale)) * inv);
                                b = Mathf.Clamp01((b - bgB * (1f - alphaScale)) * inv);
                            }

                            pixels[i] = new Color32(
                                (byte)Mathf.RoundToInt(r * 255f),
                                (byte)Mathf.RoundToInt(g * 255f),
                                (byte)Mathf.RoundToInt(b * 255f),
                                (byte)Mathf.RoundToInt(newA * 255f)
                            );
                        }
                    }
                }

                var outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                try
                {
                    outTex.SetPixels32(pixels);
                    outTex.Apply(false, false);
                    File.WriteAllBytes(destPngPath, ImageConversion.EncodeToPNG(outTex));
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(outTex);
                }
                return removedCount > 0;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempTex);
            }
        }

        private static float ColorDistanceNormalized(Color32 px, float bgR, float bgG, float bgB)
        {
            if (px.a <= 12) return 0f;
            float dr = (px.r / 255f) - bgR;
            float dg = (px.g / 255f) - bgG;
            float db = (px.b / 255f) - bgB;
            return Mathf.Sqrt((dr * dr + dg * dg + db * db) / 3f);
        }

        public static ImportResult ConfigureAndSliceAsset(string assetPath, ImportOptions options)
        {
            if (string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath))
            {
                return new ImportResult { Success = false, Message = $"Asset not found at '{assetPath}'." };
            }

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                return new ImportResult { Success = false, Message = $"'{Path.GetFileName(assetPath)}' does not use a TextureImporter." };
            }

            Texture2D tempTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                byte[] bytes = File.ReadAllBytes(assetPath);
                if (!ImageConversion.LoadImage(tempTex, bytes))
                {
                    return new ImportResult { Success = false, Message = $"Failed to decode image '{Path.GetFileName(assetPath)}'." };
                }

                int texW = tempTex.width;
                int texH = tempTex.height;

                int cols = options.IsSingleSprite ? 1 : Mathf.Clamp(options.Columns, 1, 64);
                int rows = options.IsSingleSprite ? 1 : Mathf.Clamp(options.Rows, 1, 64);
                float cellWExact = (float)texW / cols;
                float cellHExact = (float)texH / rows;

                int appliedPpu = (!options.IsSingleSprite && options.AutoScaleHeroHeight && cellHExact >= 16f)
                    ? Mathf.Max(8, Mathf.RoundToInt(cellHExact / DefaultHeroWorldHeight))
                    : Mathf.Clamp(options.ManualPpu, 4, 512);

                bool isSmallPixelArt = cellWExact <= 64f && cellHExact <= 64f;

                importer.textureType = TextureImporterType.Sprite;
                importer.filterMode = isSmallPixelArt ? FilterMode.Point : FilterMode.Bilinear;
                importer.mipmapEnabled = false;
                importer.isReadable = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.spritePixelsPerUnit = appliedPpu;

                TextureImporterPlatformSettings plat = importer.GetDefaultPlatformTextureSettings();
                plat.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SetPlatformTextureSettings(plat);

                if (options.IsSingleSprite || (cols == 1 && rows == 1))
                {
                    importer.spriteImportMode = SpriteImportMode.Single;
                    EditorUtility.SetDirty(importer);
                    importer.SaveAndReimport();

                    Sprite[] singleFrames = LoadOrderedSpritesFromPath(assetPath);
                    Texture2D loadedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                    Sprite main = singleFrames.Length > 0 ? singleFrames[0] : AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                    return new ImportResult
                    {
                        Success = main != null,
                        Message = main != null
                            ? $"\u2713 Imported Single Sprite '{Path.GetFileName(assetPath)}' ({appliedPpu} PPU)"
                            : "Sprite reimported, but no Sprite sub-asset was found.",
                        AssetPath = assetPath,
                        Texture = loadedTex,
                        MainSprite = main,
                        Frames = singleFrames,
                        AppliedPpu = appliedPpu
                    };
                }

                Color32[] pixels = tempTex.GetPixels32();
                string baseName = SanitizeAssetName(Path.GetFileNameWithoutExtension(assetPath));
                var slicedSpecs = new List<(string name, Rect rect, Vector2 pivot)>(cols * rows);
                int frameIdx = 0;

                // Top-to-bottom (Frame 0 top-left -> bottom-right in Unity y-up rect space)
                for (int r = 0; r < rows; r++)
                {
                    int yTop = texH - Mathf.RoundToInt(r * cellHExact);
                    int yBottom = texH - Mathf.RoundToInt((r + 1) * cellHExact);
                    int cellH = yTop - yBottom;
                    if (cellH < 1) continue;

                    for (int c = 0; c < cols; c++)
                    {
                        int x0 = Mathf.RoundToInt(c * cellWExact);
                        int x1 = Mathf.RoundToInt((c + 1) * cellWExact);
                        int cellW = x1 - x0;
                        if (cellW < 1) continue;

                        if (!HasOpaquePixel(pixels, texW, x0, yBottom, cellW, cellH))
                        {
                            continue;
                        }

                        slicedSpecs.Add(($"{baseName}_{frameIdx}", new Rect(x0, yBottom, cellW, cellH), new Vector2(0.5f, 0.5f)));
                        frameIdx++;
                    }
                }

                if (slicedSpecs.Count == 0)
                {
                    return new ImportResult { Success = false, Message = "No opaque pixels found in any grid cell." };
                }

                importer.spriteImportMode = SpriteImportMode.Multiple;
                ApplySpriteRectsPreservingIds(importer, slicedSpecs);
                EditorUtility.SetDirty(importer);
                importer.SaveAndReimport();

                Sprite[] sliced = LoadOrderedSpritesFromPath(assetPath);
                Texture2D loaded = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                return new ImportResult
                {
                    Success = sliced.Length > 0,
                    Message = $"\u2713 Sliced '{Path.GetFileName(assetPath)}' ({cols}\u00d7{rows} \u2192 {sliced.Length}f, {appliedPpu} PPU)",
                    AssetPath = assetPath,
                    Texture = loaded,
                    MainSprite = sliced.Length > 0 ? sliced[0] : null,
                    Frames = sliced,
                    AppliedPpu = appliedPpu
                };
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempTex);
            }
        }

        private static void ApplySpriteRectsPreservingIds(
            TextureImporter importer,
            List<(string name, Rect rect, Vector2 pivot)> slicedSpecs)
        {
#if UNITY_2D_SPRITE_AVAILABLE
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (dataProvider != null)
            {
                dataProvider.InitSpriteEditorDataProvider();
                SpriteRect[] existing = dataProvider.GetSpriteRects();
                var idByName = new Dictionary<string, GUID>(StringComparer.Ordinal);
                if (existing != null)
                {
                    for (int i = 0; i < existing.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(existing[i].name) && !idByName.ContainsKey(existing[i].name))
                        {
                            idByName.Add(existing[i].name, existing[i].spriteID);
                        }
                    }
                }

                var rects = new SpriteRect[slicedSpecs.Count];
                for (int i = 0; i < slicedSpecs.Count; i++)
                {
                    var spec = slicedSpecs[i];
                    GUID preservedId = idByName.TryGetValue(spec.name, out GUID existingId)
                        ? existingId
                        : (existing != null && i < existing.Length ? existing[i].spriteID : GUID.Generate());

                    rects[i] = new SpriteRect
                    {
                        name = spec.name,
                        rect = spec.rect,
                        alignment = SpriteAlignment.Center,
                        pivot = spec.pivot,
                        spriteID = preservedId
                    };
                }

                dataProvider.SetSpriteRects(rects);
                dataProvider.Apply();
                return;
            }
#endif
#pragma warning disable CS0618
            var metas = new SpriteMetaData[slicedSpecs.Count];
            for (int i = 0; i < slicedSpecs.Count; i++)
            {
                metas[i] = new SpriteMetaData
                {
                    name = slicedSpecs[i].name,
                    rect = slicedSpecs[i].rect,
                    alignment = (int)SpriteAlignment.Center,
                    pivot = slicedSpecs[i].pivot
                };
            }
            importer.spritesheet = metas;
#pragma warning restore CS0618
        }

        private static bool HasOpaquePixel(Color32[] pixels, int texWidth, int startX, int startY, int cellW, int cellH)
        {
            int maxY = startY + cellH;
            int maxX = startX + cellW;
            for (int py = startY; py < maxY; py++)
            {
                int rowOffset = py * texWidth;
                for (int px = startX; px < maxX; px++)
                {
                    if (pixels[rowOffset + px].a > 4) return true;
                }
            }
            return false;
        }

        public static Sprite[] LoadOrderedSpritesFromObject(UnityEngine.Object assetObj, out string assetPath)
        {
            assetPath = assetObj != null ? AssetDatabase.GetAssetPath(assetObj) : string.Empty;
            if (string.IsNullOrEmpty(assetPath)) return Array.Empty<Sprite>();
            return LoadOrderedSpritesFromPath(assetPath);
        }

        public static Sprite[] LoadOrderedSpritesFromPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return Array.Empty<Sprite>();
            UnityEngine.Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            if (allAssets == null || allAssets.Length == 0) return Array.Empty<Sprite>();

            var list = new List<Sprite>();
            foreach (var obj in allAssets)
            {
                if (obj is Sprite sp) list.Add(sp);
            }

            list.Sort(CompareSpritesByNaturalIndex);
            return list.ToArray();
        }

        public static int RecommendedFpsForFrameCount(int frameCount)
        {
            if (frameCount >= 16) return 24;
            if (frameCount >= 5) return 12;
            return 10;
        }

        public static float RecommendedSpeedForState(string stateName, int frameCount)
        {
            if (stateName == "Run") return 1.2f;
            if (stateName == "Attack") return frameCount >= 18 ? 2.0f : 1.2f;
            return 1.0f;
        }

        public static float ComputeEffectiveStateDuration(RuntimeAnimatorController controller, string stateName)
        {
            if (controller is AnimatorController ac && ac.layers != null && ac.layers.Length > 0)
            {
                var sm = ac.layers[0].stateMachine;
                if (sm != null && sm.states != null)
                {
                    foreach (var child in sm.states)
                    {
                        if (child.state != null && child.state.name == stateName && child.state.motion is AnimationClip clip)
                        {
                            float spd = Mathf.Clamp(Mathf.Abs(child.state.speed), 0.25f, 4.0f);
                            return clip.length / spd;
                        }
                    }
                }
            }
            return 0f;
        }

        private static int CompareSpritesByNaturalIndex(Sprite a, Sprite b)
        {
            if (a == null && b == null) return 0;
            if (a == null) return -1;
            if (b == null) return 1;

            int idxA = ExtractTrailingIndex(a.name);
            int idxB = ExtractTrailingIndex(b.name);
            if (idxA >= 0 && idxB >= 0 && idxA != idxB)
            {
                return idxA.CompareTo(idxB);
            }
            return EditorUtility.NaturalCompare(a.name, b.name);
        }

        private static int ExtractTrailingIndex(string name)
        {
            if (string.IsNullOrEmpty(name)) return -1;
            Match m = Regex.Match(name, @"(\d+)$");
            if (m.Success && int.TryParse(m.Groups[1].Value, out int val))
            {
                return val;
            }
            return -1;
        }

        public static List<InspectedStateInfo> InspectAnimatorController(RuntimeAnimatorController controller)
        {
            var results = new List<InspectedStateInfo>(4);
            string[] stateOrder = { "Idle", "Run", "Attack", "Jump" };
            AnimatorController ac = controller as AnimatorController;
            var sm = (ac != null && ac.layers != null && ac.layers.Length > 0) ? ac.layers[0].stateMachine : null;

            for (int i = 0; i < stateOrder.Length; i++)
            {
                string stateName = stateOrder[i];
                var info = new InspectedStateInfo
                {
                    StateName = stateName,
                    Exists = false,
                    SourceSheet = null,
                    StartFrame = 0,
                    EndFrame = 0,
                    Fps = 24,
                    Speed = RecommendedSpeedForState(stateName, 24),
                    FirstSprite = null
                };

                AnimatorState matchedState = FindStateIgnoreCase(sm, stateName);
                if (matchedState != null && matchedState.motion is AnimationClip clip)
                {
                    info.Exists = true;
                    info.Speed = Mathf.Clamp(matchedState.speed, 0.25f, 4.0f);
                    info.Fps = Mathf.Clamp(Mathf.RoundToInt(clip.frameRate), 1, 60);

                    var clipSprites = new List<Sprite>();
                    foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                    {
                        if (binding.propertyName != "m_Sprite") continue;
                        var keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                        if (keys == null) continue;
                        for (int k = 0; k < keys.Length; k++)
                        {
                            if (keys[k].value is Sprite sp) clipSprites.Add(sp);
                        }
                        if (clipSprites.Count > 0) break;
                    }

                    if (clipSprites.Count > 0)
                    {
                        info.FirstSprite = clipSprites[0];
                        string texPath = AssetDatabase.GetAssetPath(clipSprites[0]);
                        if (!string.IsNullOrEmpty(texPath))
                        {
                            info.SourceSheet = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                            Sprite[] ordered = LoadOrderedSpritesFromPath(texPath);
                            if (ordered.Length > 0)
                            {
                                int sIdx = FindSpriteIndex(ordered, clipSprites[0]);
                                int eIdx = FindSpriteIndex(ordered, clipSprites[clipSprites.Count - 1]);
                                info.StartFrame = sIdx >= 0 ? sIdx : 0;
                                info.EndFrame = eIdx >= info.StartFrame ? eIdx : Mathf.Min(ordered.Length - 1, info.StartFrame + clipSprites.Count - 1);
                            }
                            else
                            {
                                info.StartFrame = 0;
                                info.EndFrame = clipSprites.Count - 1;
                            }
                        }
                        else
                        {
                            info.StartFrame = 0;
                            info.EndFrame = clipSprites.Count - 1;
                        }
                    }
                }

                results.Add(info);
            }

            return results;
        }

        public static Sprite ExtractIdleSpriteFromController(RuntimeAnimatorController controller)
        {
            if (controller == null) return null;
            if (controller is AnimatorController ac && ac.layers != null && ac.layers.Length > 0)
            {
                var sm = ac.layers[0].stateMachine;
                AnimatorState idle = FindStateIgnoreCase(sm, "Idle") ?? sm?.defaultState;
                if (idle != null && idle.motion is AnimationClip clip)
                {
                    Sprite sp = ExtractFirstSpriteFromClip(clip);
                    if (sp != null) return sp;
                }
            }

            var clips = controller.animationClips;
            if (clips != null)
            {
                for (int i = 0; i < clips.Length; i++)
                {
                    if (clips[i] != null && clips[i].name.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        Sprite sp = ExtractFirstSpriteFromClip(clips[i]);
                        if (sp != null) return sp;
                    }
                }
                if (clips.Length > 0 && clips[0] != null)
                {
                    return ExtractFirstSpriteFromClip(clips[0]);
                }
            }
            return null;
        }

        private static AnimatorState FindStateIgnoreCase(AnimatorStateMachine sm, string stateName)
        {
            if (sm == null || string.IsNullOrEmpty(stateName)) return null;
            var states = sm.states;
            for (int i = 0; i < states.Length; i++)
            {
                var st = states[i].state;
                if (st != null && string.Equals(st.name, stateName, StringComparison.OrdinalIgnoreCase))
                {
                    return st;
                }
            }
            return null;
        }

        private static int FindSpriteIndex(Sprite[] ordered, Sprite target)
        {
            if (ordered == null || target == null) return -1;
            for (int i = 0; i < ordered.Length; i++)
            {
                if (ordered[i] == target) return i;
            }
            for (int i = 0; i < ordered.Length; i++)
            {
                if (ordered[i] != null && string.Equals(ordered[i].name, target.name, StringComparison.Ordinal)) return i;
            }
            return -1;
        }

        public static AnimationBuildResult BuildCharacterAnimatorAndClips(
            string characterName,
            Texture2D fallbackMainTexture,
            AnimationStateSpec[] specs,
            AnimatorController targetExistingController = null)
        {
            if (specs == null || specs.Length == 0)
            {
                return new AnimationBuildResult { Success = false, Message = "No animation state definitions provided." };
            }

            bool isUpdate = targetExistingController != null;
            string existingCtrlPath = isUpdate ? AssetDatabase.GetAssetPath(targetExistingController) : string.Empty;
            string charFolderName = SanitizeAssetName(
                isUpdate && !string.IsNullOrEmpty(existingCtrlPath)
                    ? Path.GetFileNameWithoutExtension(existingCtrlPath)
                    : characterName);
            string animFolder = (isUpdate && !string.IsNullOrEmpty(existingCtrlPath))
                ? Path.GetDirectoryName(existingCtrlPath).Replace('\\', '/')
                : EnsureAnimationFolderForCharacter(charFolderName);

            var existingSm = (targetExistingController != null &&
                              targetExistingController.layers != null &&
                              targetExistingController.layers.Length > 0)
                ? targetExistingController.layers[0].stateMachine
                : null;

            var builtClips = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            var stateSpeeds = new Dictionary<string, float>(StringComparer.Ordinal);
            Sprite firstIdleSprite = null;

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var spec in specs)
                {
                    if (!spec.Enabled) continue;

                    Texture2D sheetTex = spec.SheetOverride != null ? spec.SheetOverride : fallbackMainTexture;
                    if (sheetTex == null) continue;

                    Sprite[] sheetFrames = LoadOrderedSpritesFromObject(sheetTex, out _);
                    if (sheetFrames.Length == 0) continue;

                    int start = Mathf.Clamp(spec.StartFrame, 0, sheetFrames.Length - 1);
                    int end = Mathf.Clamp(spec.EndFrame, start, sheetFrames.Length - 1);
                    int fps = Mathf.Clamp(spec.Fps, 1, 60);
                    float speed = spec.Speed > 0f
                        ? Mathf.Clamp(spec.Speed, 0.25f, 4.0f)
                        : RecommendedSpeedForState(spec.StateName, (end - start) + 1);

                    var clipFrames = new Sprite[(end - start) + 1];
                    for (int i = 0; i < clipFrames.Length; i++)
                    {
                        clipFrames[i] = sheetFrames[start + i];
                    }

                    if (spec.StateName == "Idle" && clipFrames.Length > 0 && firstIdleSprite == null)
                    {
                        firstIdleSprite = clipFrames[0];
                    }
                    else if (firstIdleSprite == null && clipFrames.Length > 0)
                    {
                        firstIdleSprite = clipFrames[0];
                    }

                    AnimationClip clipToReuse = null;
                    if (isUpdate)
                    {
                        AnimatorState prevState = FindStateIgnoreCase(existingSm, spec.StateName);
                        if (prevState != null && prevState.motion is AnimationClip stateClip && AssetDatabase.Contains(stateClip))
                        {
                            clipToReuse = stateClip;
                        }
                    }

                    string clipPath = $"{animFolder}/{charFolderName}_{spec.StateName}.anim";
                    if (clipToReuse == null)
                    {
                        clipToReuse = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                    }

                    AnimationClip clip = clipToReuse != null
                        ? UpdateSpriteSwapClipInPlace(clipToReuse, clipFrames, fps)
                        : CreateOrReplaceSpriteSwapClip(clipFrames, fps, clipPath, spec.Loop);
                    builtClips[spec.StateName] = clip;
                    stateSpeeds[spec.StateName] = speed;
                }

                if (builtClips.Count == 0)
                {
                    return new AnimationBuildResult
                    {
                        Success = false,
                        Message = "No valid enabled sheets/frames found. Import or assign a sprite sheet for at least one state."
                    };
                }

                return FinalizeControllerFromClips(animFolder, charFolderName, builtClips, firstIdleSprite, stateSpeeds, targetExistingController);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        public static AnimationBuildResult BuildControllerFromActionSheetSet(string characterName, ActionSheetSet set)
        {
            if (set == null || !set.HasAnyAsset)
            {
                return new AnimationBuildResult { Success = false, Message = "No action sheets assigned." };
            }

            string charFolderName = SanitizeAssetName(characterName);
            string animFolder = EnsureAnimationFolderForCharacter(charFolderName);

            var builtClips = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            var stateSpeeds = new Dictionary<string, float>(StringComparer.Ordinal);
            Sprite firstIdleSprite = null;

            ProcessActionSlot("Idle", set.IdleAsset, true, animFolder, charFolderName, builtClips, stateSpeeds, ref firstIdleSprite);
            ProcessActionSlot("Run", set.RunAsset, true, animFolder, charFolderName, builtClips, stateSpeeds, ref firstIdleSprite);
            ProcessActionSlot("Jump", set.JumpAsset, false, animFolder, charFolderName, builtClips, stateSpeeds, ref firstIdleSprite);
            ProcessActionSlot("Attack", set.AttackAsset, false, animFolder, charFolderName, builtClips, stateSpeeds, ref firstIdleSprite);

            // Smart Fallback: if Idle provided and Run is empty, reuse Idle for movement cleanly
            if (builtClips.TryGetValue("Idle", out AnimationClip idleClip) && !builtClips.ContainsKey("Run"))
            {
                builtClips["Run"] = idleClip;
                stateSpeeds["Run"] = 1.2f;
            }
            else if (!builtClips.ContainsKey("Idle") && builtClips.TryGetValue("Run", out AnimationClip runClip))
            {
                builtClips["Idle"] = runClip;
                stateSpeeds["Idle"] = 1.0f;
            }

            if (builtClips.Count == 0)
            {
                return new AnimationBuildResult
                {
                    Success = false,
                    Message = "Could not extract valid sprites or AnimationClips from the assigned action slots."
                };
            }

            return FinalizeControllerFromClips(animFolder, charFolderName, builtClips, firstIdleSprite, stateSpeeds);
        }

        private static void ProcessActionSlot(
            string stateName,
            UnityEngine.Object asset,
            bool loop,
            string animFolder,
            string charFolderName,
            Dictionary<string, AnimationClip> builtClips,
            Dictionary<string, float> stateSpeeds,
            ref Sprite firstIdleSprite)
        {
            if (asset == null) return;

            if (asset is AnimationClip existingClip)
            {
                builtClips[stateName] = existingClip;
                stateSpeeds[stateName] = RecommendedSpeedForState(stateName, Mathf.RoundToInt(existingClip.length * existingClip.frameRate));
                if (firstIdleSprite == null || stateName == "Idle")
                {
                    Sprite clipSprite = ExtractFirstSpriteFromClip(existingClip);
                    if (clipSprite != null && (stateName == "Idle" || firstIdleSprite == null))
                    {
                        firstIdleSprite = clipSprite;
                    }
                }
                return;
            }

            Sprite[] frames = LoadOrderedSpritesFromObject(asset, out _);
            if (frames.Length == 0 && asset is Sprite singleSp)
            {
                frames = new[] { singleSp };
            }
            if (frames.Length == 0) return;

            if (stateName == "Idle" && frames[0] != null)
            {
                firstIdleSprite = frames[0];
            }
            else if (firstIdleSprite == null && frames[0] != null)
            {
                firstIdleSprite = frames[0];
            }

            int fps = RecommendedFpsForFrameCount(frames.Length);
            string clipPath = $"{animFolder}/{charFolderName}_{stateName}.anim";
            builtClips[stateName] = CreateSpriteSwapClip(frames, fps, clipPath, loop);
            stateSpeeds[stateName] = RecommendedSpeedForState(stateName, frames.Length);
        }

        private static Sprite ExtractFirstSpriteFromClip(AnimationClip clip)
        {
            if (clip == null) return null;
            foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            {
                if (binding.propertyName != "m_Sprite") continue;
                var keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                if (keys != null && keys.Length > 0 && keys[0].value is Sprite sp)
                {
                    return sp;
                }
            }
            return null;
        }

        private static AnimationBuildResult FinalizeControllerFromClips(
            string animFolder,
            string charFolderName,
            Dictionary<string, AnimationClip> builtClips,
            Sprite firstIdleSprite,
            Dictionary<string, float> stateSpeeds = null,
            AnimatorController existingController = null)
        {
            bool isUpdate = existingController != null;
            string controllerPath = isUpdate ? AssetDatabase.GetAssetPath(existingController) : $"{animFolder}/{charFolderName}.controller";
            AnimatorController controller = existingController;
            if (controller == null && File.Exists(controllerPath))
            {
                controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
                isUpdate = controller != null;
            }
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            }
            EnsureControllerParameter(controller, "Speed", AnimatorControllerParameterType.Float, false);
            EnsureControllerParameter(controller, "IsGrounded", AnimatorControllerParameterType.Bool, true);
            EnsureControllerParameter(controller, "Attack", AnimatorControllerParameterType.Trigger, false);
            EnsureControllerParameter(controller, "Jump", AnimatorControllerParameterType.Trigger, false);

            var sm = controller.layers[0].stateMachine;
            AnimatorState idleState = null;
            AnimatorState runState = null;
            AnimatorState attackState = null;
            AnimatorState jumpState = null;
            AnimatorState firstState = null;

            string[] stateOrder = { "Idle", "Run", "Jump", "Attack" };
            foreach (string stateName in stateOrder)
            {
                if (!builtClips.TryGetValue(stateName, out AnimationClip clip) || clip == null)
                {
                    if (isUpdate)
                    {
                        AnimatorState removed = FindStateIgnoreCase(sm, stateName);
                        if (removed != null) sm.RemoveState(removed);
                    }
                    continue;
                }

                AnimatorState state = isUpdate ? (FindStateIgnoreCase(sm, stateName) ?? sm.AddState(stateName)) : sm.AddState(stateName);
                state.motion = clip;
                if (stateSpeeds != null && stateSpeeds.TryGetValue(stateName, out float speed))
                {
                    state.speed = Mathf.Clamp(speed, 0.25f, 4.0f);
                }
                EditorUtility.SetDirty(state);

                if (firstState == null) firstState = state;
                if (stateName == "Idle") idleState = state;
                else if (stateName == "Run") runState = state;
                else if (stateName == "Attack") attackState = state;
                else if (stateName == "Jump") jumpState = state;
            }

            AnimatorState baseState = idleState ?? firstState;
            if (baseState != null && (!isUpdate || sm.defaultState == null || sm.defaultState == baseState))
            {
                sm.defaultState = baseState;
            }
            else if (baseState != null && FindStateIgnoreCase(sm, sm.defaultState.name) == null)
            {
                sm.defaultState = baseState;
            }

            // Idle <-> Run (reactive, Has Exit Time = false)
            if (idleState != null && runState != null)
            {
                EnsureTransition(idleState, runState, false, 0f, 0f, AnimatorConditionMode.Greater, 0.1f, "Speed");
                EnsureTransition(runState, idleState, false, 0f, 0f, AnimatorConditionMode.Less, 0.1f, "Speed");
            }

            // AnyState -> Attack (Has Exit Time = false) -> Attack -> Idle (Has Exit Time = true, exitTime = 0.92f)
            if (attackState != null)
            {
                EnsureAnyStateTransition(sm, attackState, "Attack", AnimatorConditionMode.If, 0f);
                if (baseState != null && baseState != attackState)
                {
                    EnsureTransition(attackState, baseState, true, 0.92f, 0f, default, 0f, null);
                }
            }

            // AnyState -> Jump (!IsGrounded, Has Exit Time = false) -> Jump -> Idle (IsGrounded == true, Has Exit Time = false)
            if (jumpState != null)
            {
                EnsureAnyStateTransition(sm, jumpState, "IsGrounded", AnimatorConditionMode.IfNot, 0f);
                if (baseState != null && baseState != jumpState)
                {
                    EnsureTransition(jumpState, baseState, false, 0f, 0f, AnimatorConditionMode.If, 0f, "IsGrounded");
                }
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return new AnimationBuildResult
            {
                Success = true,
                Message = isUpdate
                    ? $"\u2713 Updated '{controller.name}' & {builtClips.Count} clip(s) in-place"
                    : $"\u2713 Built Animator & {builtClips.Count} clip(s) in {animFolder}/",
                FolderPath = animFolder,
                Controller = controller,
                FirstIdleSprite = firstIdleSprite,
                ClipCount = builtClips.Count
            };
        }

        private static void EnsureControllerParameter(AnimatorController controller, string name, AnimatorControllerParameterType type, bool defaultBool)
        {
            foreach (var p in controller.parameters)
            {
                if (string.Equals(p.name, name, StringComparison.Ordinal)) return;
            }
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = name,
                type = type,
                defaultBool = defaultBool
            });
        }

        private static void EnsureTransition(
            AnimatorState from,
            AnimatorState to,
            bool hasExitTime,
            float exitTime,
            float duration,
            AnimatorConditionMode condMode,
            float threshold,
            string condParam)
        {
            foreach (var existing in from.transitions)
            {
                if (existing.destinationState == to)
                {
                    existing.hasExitTime = hasExitTime;
                    if (hasExitTime) existing.exitTime = exitTime;
                    existing.duration = duration;
                    return;
                }
            }

            var t = from.AddTransition(to);
            t.hasExitTime = hasExitTime;
            if (hasExitTime) t.exitTime = exitTime;
            t.duration = duration;
            if (!string.IsNullOrEmpty(condParam))
            {
                t.AddCondition(condMode, threshold, condParam);
            }
        }

        private static void EnsureAnyStateTransition(
            AnimatorStateMachine sm,
            AnimatorState target,
            string condParam,
            AnimatorConditionMode mode,
            float threshold)
        {
            foreach (var existing in sm.anyStateTransitions)
            {
                if (existing.destinationState == target) return;
            }

            var t = sm.AddAnyStateTransition(target);
            t.hasExitTime = false;
            t.duration = 0f;
            t.canTransitionToSelf = false;
            t.AddCondition(mode, threshold, condParam);
        }

        public static bool DeployCharacterRig(
            GameObject targetGo,
            string characterName,
            ActionSheetSet set,
            bool isPlayer,
            out string summary)
        {
            summary = string.Empty;
            if (targetGo == null || set == null || !set.HasAnyAsset) return false;

            string safeCharName = string.IsNullOrWhiteSpace(characterName) ? targetGo.name : characterName.Trim();
            AnimationBuildResult build = BuildControllerFromActionSheetSet(safeCharName, set);
            if (!build.Success || build.Controller == null)
            {
                summary = build.Message;
                return false;
            }

            ApplyBuildResultToGameObject(targetGo, build, isPlayer);
            summary = $"\u2713 Rigged '{targetGo.name}' with {build.ClipCount} clip(s) & '{build.Controller.name}'";
            return true;
        }

        public static void ApplyBuildResultToGameObject(GameObject targetGo, AnimationBuildResult build, bool isPlayer)
        {
            if (targetGo == null || build.Controller == null) return;

            Undo.IncrementCurrentGroup();
            int grp = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName($"Deploy 4-Action Rig on {targetGo.name}");

            SpriteRenderer sr = targetGo.GetComponent<SpriteRenderer>();
            if (sr == null) sr = targetGo.GetComponentInChildren<SpriteRenderer>();
            if (sr == null) sr = Undo.AddComponent<SpriteRenderer>(targetGo);
            if (build.FirstIdleSprite != null)
            {
                Undo.RecordObject(sr, "Assign Idle Sprite");
                sr.sprite = build.FirstIdleSprite;
                EditorUtility.SetDirty(sr);
            }

            Animator anim = targetGo.GetComponent<Animator>();
            if (anim == null) anim = Undo.AddComponent<Animator>(targetGo);
            Undo.RecordObject(anim, "Assign Character AnimatorController");
            anim.runtimeAnimatorController = build.Controller;
            anim.enabled = true;
            EditorUtility.SetDirty(anim);

            var driver = targetGo.GetComponent<LonesomeCipher.Kickstart2D.Runtime.KickstartCharacterAnimatorDriver>();
            if (driver == null) driver = Undo.AddComponent<LonesomeCipher.Kickstart2D.Runtime.KickstartCharacterAnimatorDriver>(targetGo);
            Undo.RecordObject(driver, "Configure Character Animator Driver");
            driver.Configure(isPlayer);
            EditorUtility.SetDirty(driver);

            var kpc = targetGo.GetComponent<LonesomeCipher.Kickstart2D.Runtime.KickstartPlayerController2D>();
            if (kpc != null)
            {
                Undo.RecordObject(kpc, "Enable Custom Animator Mode");
                float attackDur = ComputeEffectiveStateDuration(build.Controller, "Attack");
                kpc.SetCustomAnimator(build.Controller, build.FirstIdleSprite, attackDur);
                EditorUtility.SetDirty(kpc);
            }

            var enemy = targetGo.GetComponent<LonesomeCipher.Kickstart2D.Runtime.KickstartPatrolEnemy2D>();
            if (enemy != null)
            {
                Undo.RecordObject(enemy, "Enable Custom Enemy Animator Mode");
                enemy.SetCustomAnimator(build.Controller, build.FirstIdleSprite);
                EditorUtility.SetDirty(enemy);
            }

            var swordChild = targetGo.transform.Find("Sword_TorsoPivot/Sword_Procedural");
            if (swordChild != null)
            {
                Undo.RecordObject(swordChild.gameObject, "Hide Procedural Sword");
                swordChild.gameObject.SetActive(false);
            }

            KickstartEnvironmentBuilder.AutoFitSelectionCollider2D(new[] { targetGo }, out _);
            Undo.CollapseUndoOperations(grp);
        }

        public static GameObject SaveCharacterPrefab(
            string characterName,
            Sprite idleSprite,
            RuntimeAnimatorController controller,
            out string prefabPath)
        {
            EnsureSpritesFolder();
            if (!Directory.Exists(PrefabsRootFolder)) Directory.CreateDirectory(PrefabsRootFolder);

            string safeName = SanitizeAssetName(characterName);
            prefabPath = $"{PrefabsRootFolder}/{safeName}.prefab";

            var settings = LonesomeCipher.Kickstart2D.Runtime.Kickstart2DSettings.GetOrCreateSettings();
            GameObject tempGo = new GameObject(safeName);
            try
            {
                try { tempGo.tag = settings != null && !string.IsNullOrEmpty(settings.playerTag) ? settings.playerTag : "Player"; } catch { }
                int playerLayer = LayerMask.NameToLayer("Player");
                if (playerLayer != -1) tempGo.layer = playerLayer;

                SpriteRenderer sr = tempGo.AddComponent<SpriteRenderer>();
                sr.sprite = idleSprite;
                sr.sortingLayerName = "Gameplay";
                sr.sortingOrder = 10;

                Rigidbody2D rb = tempGo.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Dynamic;
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                rb.freezeRotation = true;
                rb.gravityScale = settings != null ? settings.defaultGravityScale : 3.6f;

                BoxCollider2D col = tempGo.AddComponent<BoxCollider2D>();
                if (idleSprite != null)
                {
                    Bounds tight = KickstartSpriteTools.ComputeTightSpriteBounds(idleSprite);
                    Vector2 colSize = new Vector2(Mathf.Max(0.16f, tight.size.x), Mathf.Max(0.24f, tight.size.y));
                    Vector2 colOffset = tight.center;
                    KickstartEnvironmentBuilder.ApplyCharacterBootPlantInset(ref colSize, ref colOffset, tight.size.y);
                    col.size = colSize;
                    col.offset = colOffset;
                }
                else
                {
                    col.size = new Vector2(0.75f, 1.4f);
                }
                if (settings != null) col.sharedMaterial = settings.GetOrCreateFrictionlessMaterial();

                Animator anim = tempGo.AddComponent<Animator>();
                if (controller != null)
                {
                    anim.runtimeAnimatorController = controller;
                    anim.enabled = true;
                }

                var driver = tempGo.AddComponent<LonesomeCipher.Kickstart2D.Runtime.KickstartCharacterAnimatorDriver>();
                driver.Configure(true);

                var kpc = tempGo.AddComponent<LonesomeCipher.Kickstart2D.Runtime.KickstartPlayerController2D>();
                kpc.ConfigurePhysicsDefaults();
                if (controller != null) kpc.SetCustomAnimator(controller, idleSprite);
                else if (idleSprite != null) kpc.SetCustomSprite(idleSprite);

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempGo, prefabPath, out bool success);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                if (success && savedPrefab != null)
                {
                    EditorGUIUtility.PingObject(savedPrefab);
                    return savedPrefab;
                }
                return null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempGo);
            }
        }

        private static AnimationClip CreateOrReplaceSpriteSwapClip(Sprite[] sprites, int frameRate, string savePath, bool loop)
        {
            AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(savePath);
            if (existing != null)
            {
                return UpdateSpriteSwapClipInPlace(existing, sprites, frameRate);
            }

            AnimationClip clip = new AnimationClip();
            PopulateSpriteSwapClip(clip, sprites, frameRate, loop, preserveExistingSettings: false);
            AssetDatabase.CreateAsset(clip, savePath);
            return clip;
        }

        private static AnimationClip UpdateSpriteSwapClipInPlace(AnimationClip clip, Sprite[] sprites, int frameRate)
        {
            PopulateSpriteSwapClip(clip, sprites, frameRate, loop: false, preserveExistingSettings: true);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimationClip CreateSpriteSwapClip(Sprite[] sprites, int frameRate, string savePath, bool loop)
        {
            return CreateOrReplaceSpriteSwapClip(sprites, frameRate, savePath, loop);
        }

        private static void PopulateSpriteSwapClip(AnimationClip clip, Sprite[] sprites, int frameRate, bool loop, bool preserveExistingSettings)
        {
            int safeFps = Mathf.Clamp(frameRate, 1, 120);
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            AnimationEvent[] preservedEvents = preserveExistingSettings ? AnimationUtility.GetAnimationEvents(clip) : null;

            clip.frameRate = safeFps;
            if (!preserveExistingSettings)
            {
                clip.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
                settings.loopTime = loop;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
            }
            else
            {
                // Preserve existing loopTime explicitly
                AnimationUtility.SetAnimationClipSettings(clip, settings);
            }

            EditorCurveBinding binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
            if (sprites != null && sprites.Length > 0)
            {
                var keyframes = new ObjectReferenceKeyframe[sprites.Length + 1];
                float frameDuration = 1f / safeFps;
                for (int i = 0; i < sprites.Length; i++)
                {
                    keyframes[i] = new ObjectReferenceKeyframe
                    {
                        time = i * frameDuration,
                        value = sprites[i]
                    };
                }
                // Trailing keyframe at frameCount / fps so the last frame shows for its full duration
                keyframes[sprites.Length] = new ObjectReferenceKeyframe
                {
                    time = (float)sprites.Length / safeFps,
                    value = sprites[sprites.Length - 1]
                };

                AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes);
            }

            if (preservedEvents != null && preservedEvents.Length > 0)
            {
                AnimationUtility.SetAnimationEvents(clip, preservedEvents);
            }
        }
    }
}
