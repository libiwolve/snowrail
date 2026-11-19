using System;
using System.IO;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    // Logical tree records only; shared model geometry is owned by MapForestInstanceSet.
    public sealed class MapForestFile
    {
        public const int Magic = 0x534E5431;
        public const int RecordBytes = 36;
        public string revision;
        public PcgForestTree[] trees;
        // Local/world matrices + tint; shared models, transient IO and engine overhead are separate.
        public long Bytes => trees.Length * 144L;

        public static MapForestFile Read(string path, long maxBytes, string expectedRevision)
        {
            using (var reader = new BinaryReader(MapStreamFile.OpenRead(path)))
            {
                if (reader.ReadInt32() != Magic) throw new InvalidDataException("Invalid forest instance format");
                string revision = reader.ReadString();
                int count = reader.ReadInt32();
                if (revision != expectedRevision || count <= 0 || count > 1000000 || count * 144L > maxBytes ||
                    reader.BaseStream.Length - reader.BaseStream.Position != count * (long)RecordBytes)
                    throw new InvalidDataException("Forest model revision or record length mismatch");
                var data = new MapForestFile { revision = revision, trees = new PcgForestTree[count] };
                for (int i = 0; i < count; i++)
                {
                    var tree = new PcgForestTree { cellId = reader.ReadInt32(),
                        position = new Vector3(Number(reader), Number(reader), Number(reader)),
                        height = Number(reader), variant = reader.ReadInt32(), palette = reader.ReadInt32(),
                        colorJitter = new Vector2(Number(reader), Number(reader)) };
                    if (tree.cellId < 0 || tree.height <= 0 || tree.variant < 0 || tree.variant > 2 || tree.palette < 0)
                        throw new InvalidDataException("Invalid forest tree record");
                    data.trees[i] = tree;
                }
                return data;
            }
        }

        static float Number(BinaryReader reader)
        {
            float value = reader.ReadSingle();
            if (float.IsNaN(value) || float.IsInfinity(value)) throw new InvalidDataException("Nonfinite forest record");
            return value;
        }
    }
}
