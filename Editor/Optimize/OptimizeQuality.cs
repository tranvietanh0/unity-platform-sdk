using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>
    /// Lightens the ONE quality level WebGL starts on. It never deletes, renames or adds a level. Only built-in-pipeline fields:
    /// under URP shadows and anti-aliasing live in the pipeline asset, which this does not touch.
    /// </summary>
    internal static class OptimizeQuality
    {
        const string Asset = "ProjectSettings/QualitySettings.asset";
        const string Target = "WebGL level: shadows, AA, pixel lights, soft particles, reflection probes off; 2-bone skinning; vSync on";

        // field -> target (bools as 0/1). skinWeights must be a valid SkinWeights value (1, 2, 4, 255); 2 = TwoBones.
        static readonly KeyValuePair<string, int>[] Fields =
        {
            new KeyValuePair<string, int>("pixelLightCount", 0), new KeyValuePair<string, int>("shadows", 0),
            new KeyValuePair<string, int>("antiAliasing", 0), new KeyValuePair<string, int>("softParticles", 0),
            new KeyValuePair<string, int>("realtimeReflectionProbes", 0), new KeyValuePair<string, int>("skinWeights", 2),
            new KeyValuePair<string, int>("vSyncCount", 1), // WebGL: 1 = requestAnimationFrame (0 falls back to setTimeout)
        };

        public static OptimizeSetting Row(string why, string warning) => new OptimizeSetting
        {
            Id = "quality", Tier = OptimizeTier.Aggressive, Label = "Quality (WebGL level)", Why = why, Warning = warning,
            Target = Target,
            Read = Read,
            Apply = () => Edit(level => { foreach (var f in Fields) { Set(level.FindPropertyRelative(f.Key), f.Value); } }),
            Capture = Capture,
            Restore = Restore,
        };

        static string Read() => Look(level =>
        {
            var off = Fields.Where(f => Get(level.FindPropertyRelative(f.Key)) != f.Value).Select(f => f.Key + " " + Get(level.FindPropertyRelative(f.Key))).ToList();
            return off.Count == 0 ? Target : string.Join(", ", off);
        });

        static string Capture() => Look(level => OptimizeRules.EncodeLevel(LevelIndex, level.FindPropertyRelative("name").stringValue,
            Fields.Select(f => new KeyValuePair<string, int>(f.Key, Get(level.FindPropertyRelative(f.Key))))));

        static void Restore(string text)
        {
            if (!OptimizeRules.TryDecodeLevel(text, out var index, out var name, out var fields))
            {
                throw new System.FormatException("Unreadable quality snapshot: " + text);
            }

            var so = new SerializedObject(Load());
            var levels = so.FindProperty("m_QualitySettings");
            if (index >= levels.arraySize || levels.GetArrayElementAtIndex(index).FindPropertyRelative("name").stringValue != name)
            {
                Debug.LogWarning($"[PlatformSdk] Quality level {index} '{name}' no longer exists at that index; its fields were not restored.");
                return;
            }

            var level = levels.GetArrayElementAtIndex(index);
            foreach (var pair in fields)
            {
                Set(level.FindPropertyRelative(pair.Key), pair.Value);
            }

            Save(so);
        }

        static int LevelIndex => Index(new SerializedObject(Load()));

        /// <summary>The level WebGL starts on (m_PerPlatformDefaultQuality), else the editor's current level; always inside the ladder.</summary>
        internal static int Index(SerializedObject so)
        {
            var count = so.FindProperty("m_QualitySettings").arraySize;
            var map = so.FindProperty("m_PerPlatformDefaultQuality");
            if (map != null && map.isArray)
            {
                for (var i = 0; i < map.arraySize; i++)
                {
                    var first = map.GetArrayElementAtIndex(i).FindPropertyRelative("first");
                    var second = map.GetArrayElementAtIndex(i).FindPropertyRelative("second");
                    if (first != null && second != null && first.stringValue == "WebGL")
                    {
                        return Mathf.Clamp(second.intValue, 0, count - 1);
                    }
                }
            }

            return Mathf.Clamp(so.FindProperty("m_CurrentQuality").intValue, 0, count - 1);
        }

        static T Look<T>(System.Func<SerializedProperty, T> read)
        {
            var so = new SerializedObject(Load());
            return read(so.FindProperty("m_QualitySettings").GetArrayElementAtIndex(Index(so)));
        }

        static void Edit(System.Action<SerializedProperty> change)
        {
            var so = new SerializedObject(Load());
            change(so.FindProperty("m_QualitySettings").GetArrayElementAtIndex(Index(so)));
            Save(so);
        }

        static void Save(SerializedObject so)
        {
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(so.targetObject);
        }

        static Object Load() => AssetDatabase.LoadAllAssetsAtPath(Asset)[0];

        // Quality fields are bool, int or enum depending on the field; the wrong accessor logs an error and sets nothing.
        static int Get(SerializedProperty p) => p.propertyType == SerializedPropertyType.Boolean ? (p.boolValue ? 1 : 0) : p.intValue;

        static void Set(SerializedProperty p, int value)
        {
            if (p.propertyType == SerializedPropertyType.Boolean)
            {
                p.boolValue = value != 0;
            }
            else
            {
                p.intValue = value;
            }
        }
    }
}
