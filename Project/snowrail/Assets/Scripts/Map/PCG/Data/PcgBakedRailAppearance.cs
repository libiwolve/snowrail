using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;

namespace Snowrail.Map.PCG
{
    [CreateAssetMenu(menuName = "Snowrail/PCG/铁路/已验收地图外观")]
    public sealed class PcgBakedRailAppearance : PcgRailAppearance
    {
        public GameObject prefab;
        [HideInInspector] public string sourceSignature;

        public override GameObject Build(PcgContext context)
        {
            if (!prefab || sourceSignature != Signature(context.Data))
                throw new InvalidOperationException(name + ": 地图或路网已改变，需要重新制作铁路外观，旧外观不能套在新线路上。");
            var instance = Instantiate(prefab, context.Root);
            instance.name = "[PCG铁轨-河湾样式]";
            return instance;
        }

        public static string Signature(MapData data)
        {
            if (data.Layout == null) throw new InvalidOperationException("铁路需要统一布局。");
            using (var stream = new MemoryStream())
            {
                using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
                {
                    writer.Write(data.Cols); writer.Write(data.Rows); writer.Write(data.CellW);
                    foreach (var c in data.Cells.OrderBy(c => c.Index))
                    { writer.Write(c.Index); writer.Write(c.X); writer.Write(c.Z); writer.Write(c.Height); }
                    writer.Write(JsonUtility.ToJson(data.Layout.Railway));
                }
                using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(stream.ToArray())).Replace("-", "");
            }
        }
    }
}
