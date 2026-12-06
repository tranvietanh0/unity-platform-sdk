using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>The settings that are not a single PlayerSettings value: graphics APIs, always-included shaders, the quality ladder.</summary>
    internal static class OptimizeSpecials
    {
        const string GraphicsAsset = "ProjectSettings/GraphicsSettings.asset";
        const string QualityAsset = "ProjectSettings/QualitySettings.asset";
        const string QualityTarget = "1 level, shadows/AA/lights/reflections off";
        static readonly string[] ShaderNames = { "UI/Default", "Sprites/Default" };

        public static OptimizeSetting GraphicsApis(string why) => new OptimizeSetting
        {
            Id = "graphicsApi", Group = OptimizeGroup.Extras, Label = "Graphics API", Why = why,
            Target = "OpenGLES3",
            Read = () => string.Join(",", PlayerSettings.GetGraphicsAPIs(BuildTarget.WebGL)),
            Apply = () =>
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { GraphicsDeviceType.OpenGLES3 });
            },
            Capture = () => PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.WebGL) + ";" + string.Join(",", PlayerSettings.GetGraphicsAPIs(BuildTarget.WebGL)),
            Restore = text =>
            {
                var parts = text.Split(';');
                var useDefault = bool.Parse(parts[0]);
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, useDefault);
                if (!useDefault)
                {
                    PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, parts[1].Split(',').Select(n => (GraphicsDeviceType)System.Enum.Parse(typeof(GraphicsDeviceType), n)).ToArray());
                }
            },
        };

        /// <summary>Always-included shaders ship in every build; keep only what uGUI and sprites need (shaders used by materials are included anyway).</summary>
        public static OptimizeSetting AlwaysIncludedShaders(string why) => new OptimizeSetting
        {
            Id = "alwaysShaders", Group = OptimizeGroup.Extras, Label = "Always-included shaders", Why = why,
            Target = string.Join(", ", ShaderNames),
            Read = () => IsTrimmed() ? string.Join(", ", ShaderNames) : $"{ReadShaderCount()} shader(s)",
            Apply = TrimShaders,
            Capture = () => Snapshot(GraphicsAsset),
            Restore = text => Overwrite(GraphicsAsset, text),
        };

        /// <summary>One quality level, everything expensive off (the web has no use for a quality ladder).</summary>
        public static OptimizeSetting QualityLadder(string why) => new OptimizeSetting
        {
            Id = "quality", Group = OptimizeGroup.Extras, Label = "Quality levels", Why = why,
            Target = QualityTarget,
            Read = () => IsSingleLevel() ? QualityTarget : $"{QualitySettings.names.Length} level(s)",
            Apply = ConfigureQuality,
            Capture = () => Snapshot(QualityAsset),
            Restore = text => Overwrite(QualityAsset, text),
        };

        static Object Load(string path)
        {
            var all = AssetDatabase.LoadAllAssetsAtPath(path);
            return all.Length > 0 ? all[0] : null;
        }

        static string Snapshot(string path) => EditorJsonUtility.ToJson(Load(path));

        static void Overwrite(string path, string json)
        {
            var asset = Load(path);
            EditorJsonUtility.FromJsonOverwrite(json, asset);
            EditorUtility.SetDirty(asset);
        }

        static int ReadShaderCount() => new SerializedObject(Load(GraphicsAsset)).FindProperty("m_AlwaysIncludedShaders").arraySize;

        static bool IsTrimmed()
        {
            var list = new SerializedObject(Load(GraphicsAsset)).FindProperty("m_AlwaysIncludedShaders");
            return list.arraySize == ShaderNames.Length
                && Enumerable.Range(0, list.arraySize).All(i => list.GetArrayElementAtIndex(i).objectReferenceValue is Shader s && s.name == ShaderNames[i]);
        }

        static void TrimShaders()
        {
            var so = new SerializedObject(Load(GraphicsAsset));
            var list = so.FindProperty("m_AlwaysIncludedShaders");
            list.arraySize = ShaderNames.Length;
            for (var i = 0; i < ShaderNames.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = Shader.Find(ShaderNames[i]);
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static readonly string[] ZeroFields = { "pixelLightCount", "shadows", "antiAliasing", "softParticles", "realtimeReflectionProbes", "skinWeights" };

        static bool IsSingleLevel()
        {
            var so = new SerializedObject(Load(QualityAsset));
            var levels = so.FindProperty("m_QualitySettings");
            if (levels.arraySize != 1)
            {
                return false;
            }

            var level = levels.GetArrayElementAtIndex(0);
            return level.FindPropertyRelative("name").stringValue == "H5"
                && level.FindPropertyRelative("vSyncCount").intValue == 1
                && ZeroFields.All(f => IsOff(level.FindPropertyRelative(f)));
        }

        // Quality fields are bool, int or enum depending on the field and Unity version; reading one with the wrong accessor logs an error and sets nothing.
        static bool IsOff(SerializedProperty property) => property.propertyType == SerializedPropertyType.Boolean ? !property.boolValue : property.intValue == 0;

        static void TurnOff(SerializedProperty property)
        {
            if (property.propertyType == SerializedPropertyType.Boolean)
            {
                property.boolValue = false;
            }
            else
            {
                property.intValue = 0;
            }
        }

        static void ConfigureQuality()
        {
            var so = new SerializedObject(Load(QualityAsset));
            var levels = so.FindProperty("m_QualitySettings");
            while (levels.arraySize > 1)
            {
                levels.DeleteArrayElementAtIndex(levels.arraySize - 1);
            }

            var level = levels.GetArrayElementAtIndex(0);
            level.FindPropertyRelative("name").stringValue = "H5";
            foreach (var field in ZeroFields)
            {
                TurnOff(level.FindPropertyRelative(field));
            }

            level.FindPropertyRelative("vSyncCount").intValue = 1; // WebGL: 1 = requestAnimationFrame (0 falls back to setTimeout)
            so.FindProperty("m_CurrentQuality").intValue = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
