using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using HarmonyLib;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.TextCore.LowLevel;

namespace RTLC.Flick
{
    [BepInPlugin("ru.rtlc.flick", "Flick Russian Translation", "0.1.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private static Plugin instance;
        private readonly Dictionary<string, string> translations = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<int, WeakReference<Texture2D>> processedTextures = new Dictionary<int, WeakReference<Texture2D>>();
        private readonly Dictionary<string, string> texturePaths = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, TMP_FontAsset> fallbackFonts = new Dictionary<string, TMP_FontAsset>(StringComparer.OrdinalIgnoreCase);
        private string textureDirectory;
        private float nextScan;
        private float nextTextureScan;
        private float nextFontScan;

        private void Awake()
        {
            instance = this;
            string root = Path.GetDirectoryName(Info.Location);
            string translationDirectory = Path.Combine(root, "translations");
            textureDirectory = Path.Combine(root, "textures");
            if (Directory.Exists(textureDirectory))
                foreach (string file in Directory.GetFiles(textureDirectory, "*.png"))
                    texturePaths[Path.GetFileNameWithoutExtension(file)] = file;
            if (Directory.Exists(translationDirectory))
                foreach (string file in SortedFiles(translationDirectory))
                    try
                    {
                        var entries = JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(file));
                        if (entries != null) foreach (var pair in entries) translations[pair.Key] = pair.Value;
                    }
                    catch (Exception e) { Logger.LogError("Cannot load " + file + ": " + e.Message); }
            LoadFallback(root, "OldNewspaperTypes", "OldNewspaperTypes-Cyrillic.ttf");
            LoadFallback(root, "EBGaramond", "EBGaramond-variable.ttf");
            LoadFallback(root, "LiberationSans", "LiberationSans-Regular.ttf");
            LoadOriginalFontFallbacks();
            try
            {
                var original = AccessTools.Method(typeof(LoadingScreen), "SetProgress");
                var postfix = AccessTools.Method(typeof(Plugin), nameof(TranslateLoading));
                var harmony = new Harmony("ru.rtlc.flick");
                harmony.Patch(AccessTools.Method(typeof(InspectPointPanel), nameof(InspectPointPanel.Show)),
                    prefix: new HarmonyMethod(AccessTools.Method(typeof(Plugin), nameof(TranslateInspectDescription))));
                harmony.Patch(AccessTools.Method(typeof(SettingsMenuUI), "Start"),
                    postfix: new HarmonyMethod(AccessTools.Method(typeof(Plugin), nameof(TranslateSettings))));
                if (original != null && postfix != null) harmony.Patch(original, postfix: new HarmonyMethod(postfix));
                else Logger.LogWarning("Loading screen method was not found; progress will remain in English.");
                var doorType = AccessTools.TypeByName("NOTLonely_Door.DoorScript");
                var doorMethod = doorType == null ? null : AccessTools.Method(doorType, "ShowText");
                var doorPrefix = AccessTools.Method(typeof(Plugin), nameof(TranslateDoor));
                if (doorMethod != null && doorPrefix != null) harmony.Patch(doorMethod, prefix: new HarmonyMethod(doorPrefix));
                var guiLabel = AccessTools.Method(typeof(GUI), nameof(GUI.Label), new[] { typeof(Rect), typeof(string) });
                var guiLabelWithStyle = AccessTools.Method(typeof(GUI), nameof(GUI.Label), new[] { typeof(Rect), typeof(string), typeof(GUIStyle) });
                var guiLabelPrefix = AccessTools.Method(typeof(Plugin), nameof(TranslateGuiLabel));
                var guiLabelWithStylePrefix = AccessTools.Method(typeof(Plugin), nameof(TranslateGuiLabelWithStyle));
                if (guiLabel != null && guiLabelPrefix != null) harmony.Patch(guiLabel, prefix: new HarmonyMethod(guiLabelPrefix));
                if (guiLabelWithStyle != null && guiLabelWithStylePrefix != null) harmony.Patch(guiLabelWithStyle, prefix: new HarmonyMethod(guiLabelWithStylePrefix));
                if (guiLabel == null || guiLabelWithStyle == null) Logger.LogWarning("One or more IMGUI label overloads were not found.");
            }
            catch (Exception e) { Logger.LogWarning("Cannot patch UI text hooks: " + e.Message); }
            Logger.LogInfo("Loaded " + translations.Count + " translations.");
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextFontScan)
            {
                nextFontScan = Time.unscaledTime + 2f;
                LoadOriginalFontFallbacks();
            }
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 0.5f;
            foreach (var prompt in Resources.FindObjectsOfTypeAll<InputPromptText>())
                if (prompt != null && prompt.gameObject.scene.IsValid() && translations.TryGetValue(prompt.Template ?? "", out string value))
                {
                    AddFallback(prompt.GetComponent<TMP_Text>());
                    if (CanRender(prompt.GetComponent<TMP_Text>(), value)) prompt.SetTemplate(value);
                }
            foreach (var label in Resources.FindObjectsOfTypeAll<TMP_Text>())
            {
                if (label == null || !label.gameObject.scene.IsValid()) continue;
                if (translations.TryGetValue(label.text ?? "", out string value))
                {
                    AddFallback(label);
                    if (CanRender(label, value)) label.text = value;
                }
            }
            foreach (var label in Resources.FindObjectsOfTypeAll<Text>())
            {
                if (label == null || !label.gameObject.scene.IsValid()) continue;
                if (translations.TryGetValue(label.text ?? "", out string value))
                {
                    if (CanRender(label, value)) label.text = value;
                }
            }
            if (texturePaths.Count != 0 && Time.unscaledTime >= nextTextureScan)
            {
                nextTextureScan = Time.unscaledTime + 2f;
                ReplaceTextures();
            }
        }

        private static void TranslateInspectDescription(ref string description, TMP_Text ___label)
        {
            if (instance == null || description == null || !instance.translations.TryGetValue(description, out var translated)) return;
            instance.AddFallback(___label);
            if (CanRender(___label, translated)) description = translated;
        }

        private static void TranslateSettings(SettingsMenuUI __instance, TMP_Dropdown ___resolutionDropdown,
            TMP_Dropdown ___displayModeDropdown, TMP_Dropdown ___framerateDropdown, TMP_Dropdown ___shadowQualityDropdown)
        {
            if (instance == null) return;
            foreach (var dropdown in new[] { ___displayModeDropdown, ___framerateDropdown, ___shadowQualityDropdown })
            {
                if (dropdown == null) continue;
                instance.AddFallback(dropdown.captionText);
                instance.AddFallback(dropdown.itemText);
                foreach (var option in dropdown.options)
                    if (instance.translations.TryGetValue(option.text ?? "", out var translated)
                        && CanRender(dropdown.captionText, translated) && CanRender(dropdown.itemText, translated))
                        option.text = translated;
                dropdown.RefreshShownValue();
            }
            foreach (var label in __instance.GetComponentsInChildren<TMP_Text>(true))
            {
                if ((label.text == "Shadows" || label.text == "Framerate" || label.text == "Тени" || label.text == "Частота кадров")
                    && ___resolutionDropdown?.captionText?.font != null)
                {
                    label.font = ___resolutionDropdown.captionText.font;
                    instance.AddFallback(label);
                }
                if ((label.text == "Close" || label.text == "Закрыть") && label.GetComponentInParent<Button>() != null)
                {
                    var color = label.color;
                    label.color = new Color(0.12f, 0.12f, 0.12f, color.a);
                }
            }
        }

        private static void TranslateLoading(TMP_Text ___progressLabel, float normalizedProgress)
        {
            if (instance == null || ___progressLabel == null) return;
            instance.AddFallback(___progressLabel);
            string text = "Загрузка... " + Mathf.RoundToInt(normalizedProgress * 100f) + "%";
            if (CanRender(___progressLabel, text)) ___progressLabel.text = text;
        }

        private static void TranslateDoor(ref string txt, Text ___theText)
        {
            if (instance == null || ___theText == null || txt == null ||
                !instance.translations.TryGetValue(txt, out string translated) || !CanRender(___theText, translated)) return;
            txt = translated;
        }

        private static void TranslateGuiLabel(ref string __1)
        {
            var style = GUI.skin == null ? null : GUI.skin.label;
            TranslateGuiLabelText(ref __1, style == null ? null : style.font);
        }

        private static void TranslateGuiLabelWithStyle(ref string __1, GUIStyle __2)
        {
            TranslateGuiLabelText(ref __1, __2 == null ? null : __2.font);
        }

        private static void TranslateGuiLabelText(ref string text, Font font)
        {
            if (instance == null || text == null || !instance.translations.TryGetValue(text, out string translated) || !CanRender(font, translated)) return;
            text = translated;
        }

        private static string[] SortedFiles(string directory)
        {
            var files = Directory.GetFiles(directory, "*.json");
            Array.Sort(files, StringComparer.Ordinal);
            return files;
        }

        private void LoadFallback(string root, string family, string fileName)
        {
            try
            {
                string path = Path.Combine(root, "fonts", fileName);
                if (!File.Exists(path)) { Logger.LogWarning("Font not found: " + path); return; }
                var asset = TMP_FontAsset.CreateFontAsset(path, 0, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
                if (asset == null) { Logger.LogWarning("Cannot create font: " + path); return; }
                DontDestroyOnLoad(asset);
                fallbackFonts[family] = asset;
            }
            catch (Exception e) { Logger.LogWarning("Cannot create font " + fileName + ": " + e.Message); }
        }

        private void AddFallback(TMP_Text label)
        {
            if (label == null || label.font == null) return;
            foreach (var pair in fallbackFonts)
            {
                if (!label.font.name.StartsWith(pair.Key, StringComparison.OrdinalIgnoreCase)) continue;
                if (label.font.fallbackFontAssetTable == null) label.font.fallbackFontAssetTable = new List<TMP_FontAsset>();
                if (!label.font.fallbackFontAssetTable.Contains(pair.Value)) label.font.fallbackFontAssetTable.Add(pair.Value);
                return;
            }
        }

        private void LoadOriginalFontFallbacks()
        {
            foreach (var font in Resources.FindObjectsOfTypeAll<Font>())
            {
                if (font == null) continue;
                string family = OriginalFallbackFamily(font.name);
                if (family == null || fallbackFonts.ContainsKey(family)) continue;
                try
                {
                    var asset = TMP_FontAsset.CreateFontAsset(font);
                    if (asset == null) { Logger.LogWarning("Cannot create fallback from game font: " + font.name); continue; }
                    asset.name = family + " Cyrillic Fallback";
                    DontDestroyOnLoad(asset);
                    fallbackFonts[family] = asset;
                    Logger.LogInfo("Created Cyrillic fallback from original game font: " + font.name);
                }
                catch (Exception e) { Logger.LogWarning("Cannot create fallback from game font " + font.name + ": " + e.Message); }
            }
        }

        private static string OriginalFallbackFamily(string name)
        {
            if (string.Equals(name, "Roboto-Regular", StringComparison.OrdinalIgnoreCase)) return "Roboto-Regular";
            if (string.Equals(name, "Roboto-Bold", StringComparison.OrdinalIgnoreCase)) return "Roboto-Bold";
            if (string.Equals(name, "Lato-Semibold", StringComparison.OrdinalIgnoreCase)) return "Lato-Semibold";
            return null;
        }

        private static bool IsCyrillic(char c) => (c >= '\u0400' && c <= '\u04ff');

        private static bool CanRender(TMP_Text label, string text)
        {
            if (label == null || label.font == null) return false;
            foreach (char c in text)
                if (IsCyrillic(c) && !label.font.HasCharacter(c, true, true)) return false;
            return true;
        }

        private static bool CanRender(Text label, string text)
        {
            if (label == null || label.font == null) return false;
            foreach (char c in text)
                if (IsCyrillic(c) && !label.font.HasCharacter(c)) return false;
            return true;
        }

        private static bool CanRender(Font font, string text)
        {
            if (font == null) return false;
            foreach (char c in text)
                if (c > 127 && !font.HasCharacter(c)) return false;
            return true;
        }

        private void ReplaceTextures()
        {
            foreach (var texture in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                if (texture == null || !texturePaths.TryGetValue(texture.name ?? "", out string path)) continue;
                int id = texture.GetInstanceID();
                if (processedTextures.TryGetValue(id, out var reference) && reference.TryGetTarget(out var previous) && previous != null)
                    continue;
                processedTextures[id] = new WeakReference<Texture2D>(texture);
                string name = texture.name;
                try
                {
                    byte[] data = File.ReadAllBytes(path);
                    var check = new Texture2D(2, 2);
                    try
                    {
                        if (!ImageConversion.LoadImage(check, data) || check.width != texture.width || check.height != texture.height)
                        { Logger.LogWarning("Texture dimensions differ: " + name); continue; }
                    }
                    finally { Destroy(check); }
                    if (!ImageConversion.LoadImage(texture, data)) Logger.LogWarning("Cannot replace texture: " + name);
                    else Logger.LogInfo("Replaced texture: " + name);
                }
                catch (Exception e) { Logger.LogWarning("Cannot replace texture " + name + ": " + e.Message); }
            }
        }
    }
}
