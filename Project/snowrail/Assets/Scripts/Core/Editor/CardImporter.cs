// =============================================================================
//  CardImporter.cs — Import card templates from CardList.md (Editor-only tool)
//  Owner: Core/Editor.
//
//  Usage: Snowrail → Import Cards From CardList.md.
//  Updates assets in place; preserves Icon, Cost, Value, and AllowDisembark.
//  New assets keep CardData defaults for fields not supplied by the markdown.
// =============================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Snowrail.Core.EditorTools
{
    public static class CardImporter
    {
        private const string SourcePath = "Assets/Docs/CardList.md";
        private const string CardsFolder = "Assets/Data/Cards";
        private const int ExpectedCardCount = 100;

        [MenuItem("Snowrail/Import Cards From CardList.md")]
        public static void Import()
        {
            var sourcePath = Path.Combine(Application.dataPath, "Docs/CardList.md");
            string[] lines;
            try
            {
                lines = File.ReadAllLines(sourcePath);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Cards] Cannot read {SourcePath}: {exception.Message}");
                return;
            }

            if (!AssetDatabase.IsValidFolder("Assets/Data"))
                AssetDatabase.CreateFolder("Assets", "Data");
            if (!AssetDatabase.IsValidFolder(CardsFolder))
                AssetDatabase.CreateFolder("Assets/Data", "Cards");

            int created = 0, updated = 0, skipped = 0;
            CardKind? kind = null;
            var sourceIds = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < lines.Length; index++)
            {
                var line = lines[index].Trim();
                if (line.StartsWith("## ", StringComparison.Ordinal))
                {
                    var heading = Regex.Match(line, @"^## (\w+) \(\d+\)");
                    kind = heading.Success &&
                           Enum.TryParse(heading.Groups[1].Value, out CardKind parsedKind) &&
                           Enum.IsDefined(typeof(CardKind), heading.Groups[1].Value)
                        ? parsedKind : (CardKind?)null;
                    continue;
                }

                if (!line.StartsWith("|", StringComparison.Ordinal)) continue;
                if (Regex.IsMatch(line, @"^\|(?:\s*:?-+:?\s*\|)+$")) continue;

                try
                {
                    if (!line.EndsWith("|", StringComparison.Ordinal))
                        throw new FormatException("Table row must end with '|'.");

                    var columns = line.Substring(1, line.Length - 2).Split('|');
                    for (int column = 0; column < columns.Length; column++)
                        columns[column] = columns[column].Trim();
                    if (columns[0] == "Id") continue;

                    if (!kind.HasValue)
                        throw new FormatException("Missing or unknown CardKind heading.");
                    if (columns.Length != (kind.Value == CardKind.Event ? 4 : 3))
                        throw new FormatException("Unexpected number of table columns.");
                    if (!Regex.IsMatch(columns[0], @"^[a-z][a-z0-9_]*$") ||
                        string.IsNullOrWhiteSpace(columns[1]) || string.IsNullOrWhiteSpace(columns[2]))
                        throw new FormatException("Expected a safe lowercase ID, name, and description.");

                    var regions = new List<RegionType>();
                    var terrains = new List<TerrainType>();
                    if (kind.Value == CardKind.Event)
                        ParseRestrictions(columns[3], regions, terrains);

                    if (!sourceIds.Add(columns[0]))
                        throw new FormatException($"Duplicate ID '{columns[0]}'.");

                    var assetPath = $"{CardsFolder}/Card_{columns[0]}.asset";
                    var card = AssetDatabase.LoadAssetAtPath<CardData>(assetPath);
                    bool isNew = card == null;
                    if (isNew && File.Exists(Path.Combine(Application.dataPath, "Data/Cards", $"Card_{columns[0]}.asset")))
                        throw new InvalidOperationException($"{assetPath} exists but is not a loadable CardData asset.");
                    if (isNew) card = ScriptableObject.CreateInstance<CardData>();

                    card.Id = columns[0];
                    card.DisplayName = columns[1];
                    card.Description = columns[2];
                    card.Kind = kind.Value;
                    card.AllowedRegions = regions.ToArray();
                    card.AllowedTerrains = terrains.ToArray();

                    if (isNew)
                    {
                        AssetDatabase.CreateAsset(card, assetPath);
                        created++;
                    }
                    else
                    {
                        EditorUtility.SetDirty(card);
                        updated++;
                    }
                }
                catch (Exception exception)
                {
                    skipped++;
                    Debug.LogError($"[Cards] {SourcePath}:{index + 1}: {exception.Message}\n{line}");
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Cards] Import complete: {created} created / {updated} updated / {skipped} skipped.");
            if (sourceIds.Count != ExpectedCardCount)
                Debug.LogError($"[Cards] Expected {ExpectedCardCount} unique source cards; parsed {sourceIds.Count}.");
            ValidateAssets();
        }

        private static void ParseRestrictions(string text, List<RegionType> regions, List<TerrainType> terrains)
        {
            // shortcut: weather in parentheses is ignored until CardData has a weather field.
            text = Regex.Replace(text, @"\([^)]*\)", "");
            foreach (var part in text.Split('/'))
            {
                var token = part.Trim();
                if (token == "Any") continue;

                bool mapped = false;
                if (token != nameof(RegionType.Unassigned) && Enum.IsDefined(typeof(RegionType), token))
                {
                    var region = (RegionType)Enum.Parse(typeof(RegionType), token);
                    if (!regions.Contains(region)) regions.Add(region);
                    mapped = true;
                }
                if (Enum.IsDefined(typeof(TerrainType), token))
                {
                    var terrain = (TerrainType)Enum.Parse(typeof(TerrainType), token);
                    if (!terrains.Contains(terrain)) terrains.Add(terrain);
                    mapped = true;
                }
                if (!mapped)
                    throw new FormatException($"Unknown region or terrain '{token}'.");
            }
        }

        private static void ValidateAssets()
        {
            var guids = AssetDatabase.FindAssets("t:CardData", new[] { CardsFolder });
            if (guids.Length != ExpectedCardCount)
                Debug.LogError($"[Cards] Expected exactly {ExpectedCardCount} CardData assets in {CardsFolder}; found {guids.Length}.");

            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var card = AssetDatabase.LoadAssetAtPath<CardData>(path);
                if (card == null || !card.IsValid)
                    Debug.LogError($"[Cards] Missing or empty card ID: {path}");
                else if (!ids.Add(card.Id))
                    Debug.LogError($"[Cards] Duplicate card ID '{card.Id}': {path}");
            }
        }
    }
}
