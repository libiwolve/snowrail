using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using Snowrail.Map.Presentation;

namespace Snowrail.ArtTools
{
    public static class MapForestWriter
    {
        public static long Write(IReadOnlyList<PcgForestTree> trees, string revision, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write(MapForestFile.Magic); writer.Write(revision); writer.Write(trees.Count);
                foreach (var tree in trees)
                {
                    writer.Write(tree.cellId);
                    writer.Write(tree.position.x); writer.Write(tree.position.y); writer.Write(tree.position.z);
                    writer.Write(tree.height); writer.Write(tree.variant); writer.Write(tree.palette);
                    writer.Write(tree.colorJitter.x); writer.Write(tree.colorJitter.y);
                }
            }
            var saved = MapForestFile.Read(path, trees.Count * 144L, revision);
            Verify(trees, saved);
            return saved.Bytes;
        }

        public static void Verify(IReadOnlyList<PcgForestTree> expected, MapForestFile actual)
        {
            if (expected.Count != actual.trees.Length) throw new InvalidDataException("Forest record count mismatch");
            for (int i = 0; i < expected.Count; i++)
            {
                var a = expected[i]; var b = actual.trees[i];
                if (a.cellId != b.cellId || a.position != b.position || a.height != b.height || a.variant != b.variant ||
                    a.palette != b.palette || a.colorJitter != b.colorJitter)
                    throw new InvalidDataException("Forest record roundtrip mismatch at " + i);
            }
        }
    }
}
