using System;
using UnityEngine;

namespace Snowrail.Map.Presentation
{
    [CreateAssetMenu(menuName = "Snowrail/沙盘表现/已烘焙森林模型组")]
    public sealed class MapForestInstanceSet : ScriptableObject
    {
        [Tooltip("生成时固定的模型版本，与森林分块文件配对。修改树模板后生成新模型组。")]
        public string revision;
        [Min(.01f)] public float referenceHeight = 4;
        [Tooltip("按 palette × 3 + variant 排列；第零组保留基础三树。")]
        public Mesh[] models = new Mesh[0];
        public Material material;

        public Mesh Model(int palette, int variant)
        {
            int index = palette * 3 + variant;
            if (palette < 0 || variant < 0 || variant > 2 || index >= models.Length || !models[index])
                throw new InvalidOperationException("森林实例引用了缺失的树模型。");
            return models[index];
        }

        public void Validate()
        {
            if (string.IsNullOrEmpty(revision) || referenceHeight <= 0 || models == null || models.Length == 0 ||
                models.Length % 3 != 0 || !material || !material.enableInstancing ||
                material.shader.name != "Snowrail/Journey Art" || material.GetFloat("_TreeInstancesEnabled") < .5f)
                throw new InvalidOperationException("已烘焙森林模型组配置不完整：" + name);
            foreach (var model in models) if (!model || model.subMeshCount != 1)
                throw new InvalidOperationException("森林实例模型需要一个已合并的子网格：" + name);
        }
    }
}
